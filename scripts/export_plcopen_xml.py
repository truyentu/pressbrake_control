#!/usr/bin/env python3
"""Deterministic CODESYS V3.5 / Leadshine SMC IEC Studio PLCopen TC6 XML exporter."""
from __future__ import annotations

import argparse
import json
import pathlib
import re
import sys
import uuid
import xml.etree.ElementTree as ET

TC6_NS = "http://www.plcopen.org/xml/tc6_0200"
XHTML_NS = "http://www.w3.org/1999/xhtml"
CODESYS_PREFIX = "http://www.3s-software.com/plcopenxml"
FIXED_TS = "2026-11-25T00:00:00"

EXPECTED_GVLS = ("GVL_Smc606RegisterMap.g.st", "GVL_PersistentConfig.st", "GVL_PressbrakeRuntime.st")
EXPECTED_POUS = (
    "pou/FC_ComputeDintCrc32.st", "pou/FB_AxisSlotWrapper.st",
    "pou/POU_01_SafetyGuard.st", "pou/POU_02_ScaleAndLatch.st",
    "pou/POU_03_BackgaugeAux.st", "pou/POU_04_SheetFollowerCam.st",
    "pou/POU_05_RamCycleAndCell.st", "pou/POU_06_HardwareCommit.st",
    "task/PRG_MainTask_2ms.st", "task/PRG_CommTask_10ms.st", "task/PRG_StorageTask_250ms.st",
)
TASKS = (
    ("MainTask", "PT0.002S", "t#2ms", "0", "PRG_MainTask_2ms"),
    ("CommTask", "PT0.010S", "t#10ms", "10", "PRG_CommTask_10ms"),
    ("StorageTask", "PT0.250S", "t#250ms", "20", "PRG_StorageTask_250ms"),
)
PRIMITIVES = {
    "BOOL", "BYTE", "SINT", "USINT", "INT", "UINT", "DINT", "UDINT",
    "LINT", "ULINT", "REAL", "LREAL", "WORD", "DWORD", "LWORD", "TIME",
}
VAR_SEC_MAP = {
    "VAR_INPUT": "inputVars", "VAR_OUTPUT": "outputVars",
    "VAR_IN_OUT": "inOutVars", "VAR_TEMP": "tempVars", "VAR": "localVars",
}
POU_KIND_MAP = {"PROGRAM": "program", "FUNCTION_BLOCK": "functionBlock", "FUNCTION": "function"}


def det_uuid(kind: str, name: str) -> str:
    return str(uuid.uuid5(uuid.NAMESPACE_DNS, f"pressbrake.smc606.{kind}.{name}"))


def strip_comments(text: str) -> str:
    return re.sub(r"//[^\r\n]*", " ", re.sub(r"\(\*[\s\S]*?\*\)", " ", text))


def xhtml_el(text: str) -> ET.Element:
    el = ET.Element("xhtml", {"xmlns": XHTML_NS})
    el.text = text
    return el


def add_plain_interface_and_id(parent: ET.Element, kind: str, name: str, plain_text: str) -> None:
    add = ET.SubElement(parent, "addData")
    d_plain = ET.SubElement(add, "data", {"name": f"{CODESYS_PREFIX}/interfaceasplaintext", "handleUnknown": "implementation"})
    ET.SubElement(d_plain, "InterfaceAsPlainText").append(xhtml_el(plain_text))
    d_id = ET.SubElement(add, "data", {"name": f"{CODESYS_PREFIX}/objectid", "handleUnknown": "discard"})
    ET.SubElement(d_id, "ObjectId").text = det_uuid(kind, name)


def build_type_el(raw_type: str) -> ET.Element:
    t = re.sub(r"\s+", " ", raw_type.strip())
    m_arr = re.match(r"^ARRAY\s*\[\s*(-?\d+)\s*\.\.\s*(-?\d+)\s*\]\s+OF\s+(.+)$", t, re.IGNORECASE)
    if m_arr:
        arr = ET.Element("array")
        ET.SubElement(arr, "dimension", {"lower": m_arr.group(1), "upper": m_arr.group(2)})
        ET.SubElement(arr, "baseType").append(build_type_el(m_arr.group(3)))
        return arr
    m_ptr = re.match(r"^POINTER\s+TO\s+(.+)$", t, re.IGNORECASE)
    if m_ptr:
        ptr = ET.Element("pointer")
        ET.SubElement(ptr, "baseType").append(build_type_el(m_ptr.group(1)))
        return ptr
    m_str = re.match(r"^STRING(?:\s*\(\s*(\d+)\s*\))?$", t, re.IGNORECASE)
    if m_str:
        return ET.Element("string", {"length": m_str.group(1)} if m_str.group(1) else {})
    up = t.upper()
    return ET.Element(up) if up in PRIMITIVES else ET.Element("derived", {"name": t})


def parse_var_decls(block_body: str) -> list[ET.Element]:
    out: list[ET.Element] = []
    for stmt in strip_comments(block_body).split(";"):
        s = stmt.strip()
        if not s or ":" not in s:
            continue
        names_part, rhs = s.split(":", 1)
        type_part, init_val = (rhs.split(":=", 1)[0], rhs.split(":=", 1)[1].strip()) if ":=" in rhs else (rhs, None)
        for raw_name in names_part.split(","):
            vname = raw_name.strip()
            if not vname:
                continue
            v = ET.Element("variable", {"name": vname})
            ET.SubElement(v, "type").append(build_type_el(type_part))
            if init_val:
                ET.SubElement(ET.SubElement(v, "initialValue"), "simpleValue", {"value": init_val})
            out.append(v)
    return out


def parse_duts(text: str) -> list[ET.Element]:
    dts: list[ET.Element] = []
    pat = re.compile(r"TYPE\s+(\w+)\s*:\s*STRUCT\b([\s\S]*?)END_STRUCT\s*END_TYPE", re.IGNORECASE)
    for m in pat.finditer(text):
        dt = ET.Element("dataType", {"name": m.group(1)})
        st = ET.SubElement(ET.SubElement(dt, "baseType"), "struct")
        for v in parse_var_decls(m.group(2)):
            st.append(v)
        add_plain_interface_and_id(dt, "dut", m.group(1), m.group(0).strip())
        dts.append(dt)
    return dts


def parse_gvl(filename: str, text: str) -> ET.Element:
    name = filename.removesuffix(".g.st").removesuffix(".st")
    m = re.search(r"VAR_GLOBAL(?P<qual>(?:\s+(?:CONSTANT|PERSISTENT|RETAIN))*)\b(?P<body>[\s\S]*?)END_VAR", text, re.IGNORECASE)
    if not m:
        raise ValueError(f"Missing VAR_GLOBAL..END_VAR in {filename}")
    quals = {q.upper() for q in m.group("qual").split()}
    attrs = {"name": name}
    for flag, key in (("CONSTANT", "constant"), ("PERSISTENT", "persistent"), ("RETAIN", "retain")):
        if flag in quals:
            attrs[key] = "true"
    gvl = ET.Element("globalVars", attrs)
    for v in parse_var_decls(m.group("body")):
        gvl.append(v)
    plain = text[text.find("{attribute") if "{attribute" in text else m.start():m.end()].strip()
    add_plain_interface_and_id(gvl, "gvl", name, plain)
    return gvl


def parse_pou(rel_path: str, text: str) -> ET.Element:
    m_hdr = re.search(r"^\s*(PROGRAM|FUNCTION_BLOCK|FUNCTION)\s+(\w+)(?:\s*:\s*(\w+))?\s*$", text, re.IGNORECASE | re.MULTILINE)
    if not m_hdr:
        raise ValueError(f"Missing POU header in {rel_path}")
    kind_kw, name, ret_type = m_hdr.group(1).upper(), m_hdr.group(2), m_hdr.group(3)
    var_pat = re.compile(r"(?:\s|\(\*[\s\S]*?\*\))*(VAR(?:_INPUT|_OUTPUT|_IN_OUT|_TEMP)?)\b([\s\S]*?)END_VAR", re.IGNORECASE)
    iface = ET.Element("interface")
    if ret_type:
        ET.SubElement(iface, "returnType").append(build_type_el(ret_type))
    pos = m_hdr.end()
    while (mv := var_pat.match(text, pos)):
        sec = ET.SubElement(iface, VAR_SEC_MAP[mv.group(1).upper()])
        for v in parse_var_decls(mv.group(2)):
            sec.append(v)
        pos = mv.end()

    m_end = re.search(rf"\bEND_{kind_kw}\b\s*$", text, re.IGNORECASE)
    if not m_end:
        raise ValueError(f"Missing closing END_{kind_kw} in {rel_path}")
    body_st = text[pos:m_end.start()].strip()
    if not body_st:
        raise ValueError(f"Empty ST body in {rel_path}")
    pou = ET.Element("pou", {"name": name, "pouType": POU_KIND_MAP[kind_kw]})
    pou.append(iface)
    ET.SubElement(ET.SubElement(pou, "body"), "ST").append(xhtml_el(body_st))
    add_plain_interface_and_id(pou, "pou", name, text[m_hdr.start():pos].strip())
    return pou


def build_task_el(name: str, iso_int: str, st_int: str, prio: str, prg: str) -> ET.Element:
    t = ET.Element("task", {"name": name, "interval": iso_int, "priority": prio})
    ET.SubElement(ET.SubElement(t, "pouInstance", {"name": prg, "typeName": ""}), "documentation").append(xhtml_el(""))
    add = ET.SubElement(t, "addData")
    d_set = ET.SubElement(add, "data", {"name": f"{CODESYS_PREFIX}/tasksettings", "handleUnknown": "implementation"})
    ts = ET.SubElement(d_set, "TaskSettings", {"KindOfTask": "Cyclic", "Interval": st_int, "IntervalUnit": "ms", "WithinSPSTimeSlicing": "true"})
    ET.SubElement(ts, "Watchdog", {"Enabled": "true", "Time": "t#5000ms", "TimeUnit": "ms", "Sensitivity": "1"})
    ET.SubElement(ET.SubElement(add, "data", {"name": f"{CODESYS_PREFIX}/objectid", "handleUnknown": "discard"}), "ObjectId").text = det_uuid("task", name)
    return t


def render_plcopen_xml(root: pathlib.Path) -> str:
    reg_json = json.loads((root / "docs/contracts/smc606_register_map.json").read_text(encoding="utf-8"))
    if reg_json.get("hardware_authorized") is not False:
        raise ValueError("hardware_authorized must remain false")
    crc_hex = f"16#{int(reg_json['schema_fingerprint_crc32']):08X}"

    plc_dir = root / "repo-hardware/plc-smc606-iec"
    gvl_map_text = (plc_dir / "gvl/GVL_Smc606RegisterMap.g.st").read_text(encoding="utf-8")
    for sym in ("MAP_SCHEMA_CRC32", "SCHEMA_FINGERPRINT_CRC32"):
        if f"{sym} : UDINT := {crc_hex};" not in gvl_map_text:
            raise ValueError(f"GVL_Smc606RegisterMap.g.st {sym} does not match {crc_hex}")

    expected_all = {"dut/DUT_PressbrakeTypes.st", *(f"gvl/{g}" for g in EXPECTED_GVLS), *EXPECTED_POUS}
    actual_all = {p.relative_to(plc_dir).as_posix() for d in ("dut", "gvl", "pou", "task") for p in (plc_dir / d).glob("*.st")}
    if actual_all != expected_all:
        raise ValueError(f"ST file inventory mismatch: missing={sorted(expected_all - actual_all)} extra={sorted(actual_all - expected_all)}")

    proj = ET.Element("project", {"xmlns": TC6_NS})
    ET.SubElement(proj, "fileHeader", {
        "companyName": "Pressbrake Engineering", "productName": "Pressbrake SMC606-IEC Firmware",
        "productVersion": "1.0.0", "creationDateTime": FIXED_TS,
    })
    ch = ET.SubElement(proj, "contentHeader", {"name": "Pressbrake_SMC606_IEC_v1.project", "modificationDateTime": FIXED_TS})
    ci = ET.SubElement(ch, "coordinateInfo")
    for lang in ("fbd", "ld", "sfc"):
        ET.SubElement(ET.SubElement(ci, lang), "scaling", {"x": "1", "y": "1"})
    ET.SubElement(ET.SubElement(ET.SubElement(ch, "addData"), "data",
                                {"name": f"{CODESYS_PREFIX}/projectinformation", "handleUnknown": "implementation"}), "ProjectInformation")

    types_el = ET.SubElement(proj, "types")
    dts_el = ET.SubElement(types_el, "dataTypes")
    for dt in parse_duts((plc_dir / "dut/DUT_PressbrakeTypes.st").read_text(encoding="utf-8")):
        dts_el.append(dt)
    pous_el = ET.SubElement(types_el, "pous")
    for rel in EXPECTED_POUS:
        pous_el.append(parse_pou(rel, (plc_dir / rel).read_text(encoding="utf-8")))

    res = ET.SubElement(ET.SubElement(ET.SubElement(ET.SubElement(proj, "instances"), "configurations"),
                                      "configuration", {"name": "Device"}), "resource", {"name": "Application"})
    for t_spec in TASKS:
        res.append(build_task_el(*t_spec))
    for gname in EXPECTED_GVLS:
        res.append(parse_gvl(gname, (plc_dir / "gvl" / gname).read_text(encoding="utf-8")))
    ET.SubElement(ET.SubElement(ET.SubElement(res, "addData"), "data",
                                {"name": f"{CODESYS_PREFIX}/objectid", "handleUnknown": "discard"}), "ObjectId").text = det_uuid("resource", "Application")

    ET.indent(proj, space="  ")
    xml_out = '<?xml version="1.0" encoding="utf-8"?>\n' + ET.tostring(proj, encoding="unicode") + "\n"
    if "192.168.1.3" in xml_out:
        raise ValueError("Forbidden external hardware IP detected in exported PLCopen XML")
    return xml_out


def main() -> int:
    parser = argparse.ArgumentParser(description="Export deterministic CODESYS V3.5 PLCopen TC6 XML.")
    parser.add_argument("--check", action="store_true", help="Verify byte-for-byte parity without writing.")
    args = parser.parse_args()
    root = pathlib.Path(__file__).resolve().parent.parent
    out_path = root / "repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml"
    xml_text = render_plcopen_xml(root)
    if args.check:
        if not out_path.is_file() or out_path.read_text(encoding="utf-8") != xml_text:
            print(f"FAIL: PLCopen XML drift detected in {out_path.relative_to(root).as_posix()}", file=sys.stderr)
            return 1
        print(f"PLCopen XML Export Check: PASS ({len(xml_text.encode('utf-8'))} bytes, 5 DUTs, 3 GVLs, 11 POUs, 3 Tasks)")
        return 0
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(xml_text, encoding="utf-8", newline="\n")
    print(f"PLCopen XML Export: GENERATED {out_path.relative_to(root).as_posix()} ({len(xml_text.encode('utf-8'))} bytes)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
