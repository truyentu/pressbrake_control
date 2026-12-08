#!/usr/bin/env python3
"""Deterministic C# & CODESYS IEC ST codegen from docs/contracts/smc606_register_map.json."""
from __future__ import annotations

import argparse
import json
import pathlib
import sys
import zlib

FINGERPRINT_KEYS = {"schema_fingerprint_crc32", "schema_fingerprint_crc32_hex"}
SLOT_CS_NAMES = {
    "Y1": "Y1", "Y2": "Y2", "X": "X", "R": "R", "Z1": "Z1", "Z2": "Z2",
    "CROWN": "Crown", "X2": "X2", "R2": "R2", "SF1": "Sf1", "SF2": "Sf2",
    "Y3": "Y3", "Y4": "Y4", "AUX1": "Aux1", "AUX2": "Aux2", "AUX3": "Aux3",
}

CS_HELPERS = """    public static int DdsToModbusWordOffset0(int ddsIndex)
    {
        if (ddsIndex < DdsMinIndex || ddsIndex > DdsMaxIndex)
            throw new ArgumentOutOfRangeException(nameof(ddsIndex), ddsIndex, "DDS index out of [0, 4999].");
        return ModbusWordBase0 + checked(ddsIndex * DdsStrideWords);
    }

    public static int AxisTelemetryDdsIndex(int slotIndex, int fieldOffset)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
            throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Slot index out of [0, 15].");
        if (fieldOffset < 0 || fieldOffset >= AxisTelemetryStrideDints)
            throw new ArgumentOutOfRangeException(nameof(fieldOffset), fieldOffset, "Field offset out of [0, 7].");
        return AxisTelemetryStartDds + (slotIndex * AxisTelemetryStrideDints) + fieldOffset;
    }

    public static int AxisTelemetryModbusWordOffset0(int slotIndex, int fieldOffset)
        => DdsToModbusWordOffset0(AxisTelemetryDdsIndex(slotIndex, fieldOffset));

    public static int RecipeTargetPosDdsIndex(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= RecipeTargetPosCount)
            throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "Slot index out of [0, 15].");
        return DdsRecipeTargetPosUmBase + slotIndex;
    }

    public static int ConfigPayloadDdsIndex(int payloadIndex)
    {
        if (payloadIndex < 0 || payloadIndex >= ConfigPayloadMaxDints)
            throw new ArgumentOutOfRangeException(nameof(payloadIndex), payloadIndex, "Payload index out of range.");
        return DdsConfigPayloadDintsBase + payloadIndex;
    }

    public static bool TryGetSlotIndex(string? axisId, out int slotIndex)
    {
        for (int i = 0; i < CanonicalSlotIds.Count; i++)
            if (string.Equals(CanonicalSlotIds[i], axisId, StringComparison.Ordinal)) { slotIndex = i; return true; }
        slotIndex = -1;
        return false;
    }"""


def compute_fingerprint(data: dict) -> int:
    payload = {k: v for k, v in data.items() if k not in FINGERPRINT_KEYS}
    raw = json.dumps(payload, sort_keys=True, separators=(",", ":"), ensure_ascii=True)
    return zlib.crc32(raw.encode("utf-8")) & 0xFFFFFFFF


def _region(data: dict, name: str) -> dict:
    return next(r for r in data["regions"] if r["name"] == name)


def _field_count(data: dict, region_name: str, field_name: str) -> int:
    return next(int(f["count"]) for f in _region(data, region_name)["fields"] if f["name"] == field_name)


def validate_schema(data: dict, expect_stamped: bool) -> int:
    if data.get("hardware_authorized") is not False:
        raise ValueError("hardware_authorized must remain false")
    proto = data["protocol"]
    d_min, d_max = int(proto["dds_min_index"]), int(proto["dds_max_index"])
    if (d_min, d_max, int(proto["modbus_word_base_0"]), int(proto["dds_stride_words"])) != (0, 4999, 10000, 2):
        raise ValueError("Leadshine DDS[0..4999] / Modbus base 10000 / stride 2 contract violated")
    slots = data["slots"]
    if len(slots) != 16 or len(set(slots)) != 16 or any(s not in SLOT_CS_NAMES for s in slots):
        raise ValueError("Canonical slots must contain 16 unique recognized axis IDs")

    reg_owner, fld_owner, seen_cs, seen_st, by_name = {}, {}, set(), set(), {}
    for reg in data["regions"]:
        rname, r0, r1 = reg["name"], int(reg["start_dds"]), int(reg["end_dds"])
        if not (d_min <= r0 <= r1 <= d_max):
            raise ValueError(f"Region {rname} bounds [{r0}..{r1}] out of range")
        for idx in range(r0, r1 + 1):
            if idx in reg_owner:
                raise ValueError(f"Region overlap at DDS[{idx}]: {reg_owner[idx]} vs {rname}")
            reg_owner[idx] = rname
        for fld in reg["fields"]:
            fname, f0, cnt, fst = fld["name"], int(fld["dds"]), int(fld["count"]), fld["st"]
            if cnt < 1 or fname in seen_cs or fst in seen_st:
                raise ValueError(f"Invalid or duplicate field {rname}.{fname} / {fst}")
            seen_cs.add(fname)
            seen_st.add(fst)
            by_name[fname] = f0
            for idx in range(f0, f0 + cnt):
                if reg_owner.get(idx) != rname:
                    raise ValueError(f"Field {rname}.{fname} DDS[{idx}] outside region")
                if idx in fld_owner:
                    raise ValueError(f"Field overlap at DDS[{idx}]: {fld_owner[idx]} vs {fname}")
                fld_owner[idx] = fname
        if "slot_fields" in reg:
            stride = int(reg["slot_stride_dints"])
            if sorted(int(sf["offset"]) for sf in reg["slot_fields"]) != list(range(stride)):
                raise ValueError(f"Region {rname} slot_fields must cover 0..{stride - 1}")
            if int(reg["slots_end_dds"]) != int(reg["slots_start_dds"]) + 16 * stride - 1:
                raise ValueError(f"Region {rname} slots_end_dds mismatch")

    axis_reg = _region(data, "AxisTelemetry")
    if by_name["TelemetryFrameSeqHead"] >= int(axis_reg["slots_start_dds"]):
        raise ValueError("TelemetryFrameSeqHead must precede AxisTelemetry slots")
    if by_name["TelemetryFrameSeqTail"] != int(axis_reg["slots_end_dds"]) + 1:
        raise ValueError("TelemetryFrameSeqTail must immediately follow AxisTelemetry slots")
    for grp in data["code_groups"]:
        vals = [int(it["value"]) for it in grp["values"]]
        if len(vals) != len(set(vals)):
            raise ValueError(f"Duplicate code values in group {grp['name']}")
    for grp in data["bitmask_groups"]:
        bits = [int(it["bit"]) for it in grp["bits"]]
        if len(bits) != len(set(bits)) or any(b < 0 or b > 30 for b in bits):
            raise ValueError(f"Invalid/duplicate bit positions in group {grp['name']}")

    crc = compute_fingerprint(data)
    if expect_stamped:
        exp_hex = f"0x{crc:08X}"
        if int(data.get("schema_fingerprint_crc32", -1)) != crc or data.get("schema_fingerprint_crc32_hex") != exp_hex:
            raise ValueError(f"JSON schema_fingerprint_crc32 mismatch: expected {exp_hex}")
    return crc


def _header_scalars(data: dict) -> list[tuple[str, str, int]]:
    proto = data["protocol"]
    axis_reg = _region(data, "AxisTelemetry")
    return [
        ("MapSchemaVersion", "MAP_SCHEMA_VERSION", int(data["schema_version"])),
        ("ModbusWordBase0", "MODBUS_WORD_BASE_0", int(proto["modbus_word_base_0"])),
        ("DdsStrideWords", "DDS_STRIDE_WORDS", int(proto["dds_stride_words"])),
        ("DdsMinIndex", "DDS_MIN_INDEX", int(proto["dds_min_index"])),
        ("DdsMaxIndex", "DDS_MAX_INDEX", int(proto["dds_max_index"])),
        ("MaxModbusWordsPerFrame", "MAX_MODBUS_WORDS_PER_FRAME", int(proto["max_modbus_words_per_frame"])),
        ("MaxDintsPerFrame", "MAX_DINTS_PER_FRAME", int(proto["max_dints_per_frame"])),
        ("SlotCount", "SLOT_COUNT", len(data["slots"])),
        ("AxisTelemetryStrideDints", "AXIS_TELEM_STRIDE_DINTS", int(axis_reg["slot_stride_dints"])),
        ("AxisTelemetrySlotsEndDds", "AXIS_TELEM_SLOTS_END_DDS", int(axis_reg["slots_end_dds"])),
        ("RecipeTargetPosCount", "RECIPE_TARGET_POS_COUNT", _field_count(data, "ActiveStepRecipe", "RecipeTargetPosUmBase")),
        ("ConfigPayloadMaxDints", "CONFIG_PAYLOAD_MAX_DINTS", _field_count(data, "MachineConfigStaging", "ConfigPayloadDintsBase")),
    ]


def render_cs(data: dict, crc: int) -> str:
    magic = int(data["protocol"]["magic_header"])
    slots = data["slots"]
    axis_reg = _region(data, "AxisTelemetry")
    slot_lits = ", ".join(f'"{s}"' for s in slots)
    lines = [
        "// <auto-generated>",
        "// Generated from docs/contracts/smc606_register_map.json by scripts/gen_smc606_registers.py.",
        "// DO NOT EDIT MANUALLY. Run: python -B scripts/gen_smc606_registers.py --check",
        "// </auto-generated>",
        "#nullable enable",
        "",
        "namespace Pressbrake.Contracts.Transport;",
        "",
        "public readonly record struct RegisterRegionSpec(string Name, int StartDds, int EndDds, string Direction);",
        "public readonly record struct RegisterFieldSpec(string Region, string Name, int StartDds, int Count);",
        "",
        "public static class Smc606RegisterMap",
        "{",
        f"    public const int MagicHeaderValue = 0x{magic:08X};",
        f"    public const uint SchemaFingerprintCrc32 = 0x{crc:08X}u;",
        "    public const uint MapCrc32 = SchemaFingerprintCrc32;",
        *[f"    public const int {cs} = {val};" for cs, _, val in _header_scalars(data)],
        "",
        *[f"    public const int SlotIndex{SLOT_CS_NAMES[s]} = {i};" for i, s in enumerate(slots)],
        f"    public static IReadOnlyList<string> CanonicalSlotIds {{ get; }} = Array.AsReadOnly(new[] {{ {slot_lits} }});",
        "",
    ]
    for r in data["regions"]:
        lines.append(f"    public const int {r['name']}StartDds = {int(r['start_dds'])};")
        lines.append(f"    public const int {r['name']}EndDds = {int(r['end_dds'])};")
    lines.append("")
    lines.extend(f"    public const int Dds{f['name']} = {int(f['dds'])};" for r in data["regions"] for f in r["fields"])
    lines.append("")
    lines.extend(f"    public const int AxisOffset{sf['name']} = {int(sf['offset'])};" for sf in axis_reg["slot_fields"])
    lines.extend(["", "    public static IReadOnlyList<RegisterRegionSpec> Regions { get; } = Array.AsReadOnly(new RegisterRegionSpec[]", "    {"])
    lines.extend(f'        new("{r["name"]}", {int(r["start_dds"])}, {int(r["end_dds"])}, "{r["direction"]}"),' for r in data["regions"])
    lines.extend(["    });", "", "    public static IReadOnlyList<RegisterFieldSpec> Fields { get; } = Array.AsReadOnly(new RegisterFieldSpec[]", "    {"])
    lines.extend(f'        new("{r["name"]}", "{f["name"]}", {int(f["dds"])}, {int(f["count"])}),' for r in data["regions"] for f in r["fields"])
    lines.extend(["    });", "", CS_HELPERS])
    for grp in data["code_groups"]:
        lines.extend(["", f"    public static class {grp['name']}", "    {"])
        lines.extend(f"        public const int {it['name']} = {int(it['value'])};" for it in grp["values"])
        lines.append("    }")
    for grp in data["bitmask_groups"]:
        lines.extend(["", f"    public static class {grp['name']}", "    {"])
        lines.extend(f"        public const uint {it['name']} = 0x{1 << int(it['bit']):08X}u;" for it in grp["bits"])
        lines.append("    }")
    lines.append("}")
    return "\n".join(lines) + "\n"


def render_st(data: dict, crc: int) -> str:
    magic = int(data["protocol"]["magic_header"])
    axis_reg = _region(data, "AxisTelemetry")
    lines = [
        "(* Auto-generated from docs/contracts/smc606_register_map.json by scripts/gen_smc606_registers.py *)",
        "(* DO NOT EDIT MANUALLY. Verify with: python -B scripts/gen_smc606_registers.py --check *)",
        "{attribute 'qualified_only'}",
        "VAR_GLOBAL CONSTANT",
        f"    MAGIC_HEADER_VALUE : DINT := 16#{magic:08X};",
        f"    MAP_SCHEMA_CRC32 : UDINT := 16#{crc:08X};",
        f"    SCHEMA_FINGERPRINT_CRC32 : UDINT := 16#{crc:08X};",
        *[f"    {st} : DINT := {val};" for _, st, val in _header_scalars(data)],
        "",
        *[f"    SLOT_IDX_{s} : DINT := {i};" for i, s in enumerate(data["slots"])],
        "",
    ]
    for r in data["regions"]:
        lines.append(f"    {r['st_prefix']}_START_DDS : DINT := {int(r['start_dds'])};")
        lines.append(f"    {r['st_prefix']}_END_DDS : DINT := {int(r['end_dds'])};")
    lines.append("")
    lines.extend(f"    {f['st']} : DINT := {int(f['dds'])};" for r in data["regions"] for f in r["fields"])
    lines.append("")
    lines.extend(f"    {sf['st']} : DINT := {int(sf['offset'])};" for sf in axis_reg["slot_fields"])
    for grp in data["code_groups"]:
        lines.append("")
        lines.extend(f"    {grp['st_prefix']}_{it['st']} : DINT := {int(it['value'])};" for it in grp["values"])
    for grp in data["bitmask_groups"]:
        lines.append("")
        lines.extend(f"    {grp['st_prefix']}_{it['st']} : UDINT := 16#{1 << int(it['bit']):08X};" for it in grp["bits"])
    lines.append("END_VAR")
    return "\n".join(lines) + "\n"


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate or verify SMC606-IEC C#/ST register maps.")
    parser.add_argument("--check", action="store_true", help="Verify byte-for-byte parity without writing.")
    parser.add_argument("--stamp-json", action="store_true", help="Recompute and stamp CRC32 in JSON.")
    args = parser.parse_args()
    if args.check and args.stamp_json:
        print("FAIL: --check and --stamp-json are mutually exclusive", file=sys.stderr)
        return 2
    root = pathlib.Path(__file__).resolve().parent.parent
    json_path = root / "docs/contracts/smc606_register_map.json"
    cs_path = root / "repo-contracts/src/Pressbrake.Contracts/Transport/Smc606RegisterMap.g.cs"
    st_path = root / "repo-hardware/plc-smc606-iec/gvl/GVL_Smc606RegisterMap.g.st"
    data = json.loads(json_path.read_text(encoding="utf-8"))
    crc = validate_schema(data, expect_stamped=not args.stamp_json)
    if args.stamp_json:
        data["schema_fingerprint_crc32"], data["schema_fingerprint_crc32_hex"] = crc, f"0x{crc:08X}"
        json_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8", newline="\n")
    cs_text, st_text = render_cs(data, crc), render_st(data, crc)
    if args.check:
        bad = [p.relative_to(root).as_posix() for p, exp in ((cs_path, cs_text), (st_path, st_text))
               if not p.is_file() or p.read_text(encoding="utf-8") != exp]
        if bad:
            print(f"FAIL: Register map drift detected in: {', '.join(bad)}", file=sys.stderr)
            return 1
        print(f"Register Map Codegen Check: PASS (crc32=0x{crc:08X}, 2 targets matched)")
        return 0
    for path, content in ((cs_path, cs_text), (st_path, st_text)):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8", newline="\n")
    print(f"Register Map Codegen: GENERATED (crc32=0x{crc:08X})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
