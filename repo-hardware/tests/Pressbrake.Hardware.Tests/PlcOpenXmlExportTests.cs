using System.Text.RegularExpressions;
using System.Xml.Linq;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class PlcOpenXmlExportTests
{
    private static readonly XNamespace Tc6 = "http://www.plcopen.org/xml/tc6_0200";
    private static readonly XNamespace Xhtml = "http://www.w3.org/1999/xhtml";

    private static string ResolvePlcRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string c = Path.Combine(dir.FullName, "plc-smc606-iec");
            if (Directory.Exists(c)) return c;
            string s = Path.Combine(dir.FullName, "repo-hardware", "plc-smc606-iec");
            if (Directory.Exists(s)) return s;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo-hardware/plc-smc606-iec.");
    }

    private static string ResolveXmlPath()
        => Path.Combine(ResolvePlcRoot(), "dist", "Pressbrake_SMC606_IEC_v1.plcopen.xml");

    [Fact]
    public void M3U4_PlcOpenXml_ValidatesTc6Schema_5Structs_3Gvls_11Pous_And3Tasks()
    {
        string xmlPath = ResolveXmlPath();
        Assert.True(File.Exists(xmlPath), $"Missing exported PLCopen XML: {xmlPath}");
        string raw = File.ReadAllText(xmlPath);
        Assert.DoesNotContain("192.168.1.3", raw, StringComparison.Ordinal);

        XDocument doc = XDocument.Parse(raw);
        Assert.NotNull(doc.Root);
        Assert.Equal(Tc6 + "project", doc.Root!.Name);
        Assert.NotNull(doc.Root.Element(Tc6 + "fileHeader"));
        Assert.NotNull(doc.Root.Element(Tc6 + "contentHeader"));

        // 5 STRUCT dataTypes
        string[] expectedStructs =
        [
            "ST_SlotConfig", "ST_SlotRuntime", "ST_StepRecipeRuntime",
            "ST_SafetyInterlockState", "DUT_CAMTABLE"
        ];
        var dataTypes = doc.Descendants(Tc6 + "dataType").ToList();
        Assert.Equal(5, dataTypes.Count);
        foreach (string sName in expectedStructs)
        {
            XElement dt = Assert.Single(dataTypes, e => (string?)e.Attribute("name") == sName);
            Assert.NotNull(dt.Element(Tc6 + "baseType")?.Element(Tc6 + "struct"));
            Assert.Contains($"TYPE {sName}", dt.ToString(), StringComparison.Ordinal);
        }

        // 3 GVLs with exact constant / persistent+retain attributes & strictly 32-bit retain types
        var gvls = doc.Descendants(Tc6 + "globalVars").ToList();
        Assert.Equal(3, gvls.Count);

        XElement regGvl = Assert.Single(gvls, e => (string?)e.Attribute("name") == "GVL_Smc606RegisterMap");
        Assert.Equal("true", (string?)regGvl.Attribute("constant"));

        XElement retGvl = Assert.Single(gvls, e => (string?)e.Attribute("name") == "GVL_PersistentConfig");
        Assert.Equal("true", (string?)retGvl.Attribute("persistent"));
        Assert.Equal("true", (string?)retGvl.Attribute("retain"));
        string[] forbiddenRetainTags = ["BOOL", "BYTE", "SINT", "USINT", "INT", "UINT", "WORD", "string", "wstring"];
        foreach (XElement v in retGvl.Elements(Tc6 + "variable"))
        {
            XElement typeEl = v.Element(Tc6 + "type")!;
            foreach (string bad in forbiddenRetainTags)
                Assert.Empty(typeEl.Descendants(Tc6 + bad));
        }

        XElement rtGvl = Assert.Single(gvls, e => (string?)e.Attribute("name") == "GVL_PressbrakeRuntime");
        Assert.True(rtGvl.Elements(Tc6 + "variable").Count() >= 30);

        // 11 code units (1 function + 1 functionBlock + 9 programs)
        (string Name, string PouType)[] expectedPous =
        [
            ("FC_ComputeDintCrc32", "function"),
            ("FB_AxisSlotWrapper", "functionBlock"),
            ("POU_01_SafetyGuard", "program"),
            ("POU_02_ScaleAndLatch", "program"),
            ("POU_03_BackgaugeAux", "program"),
            ("POU_04_SheetFollowerCam", "program"),
            ("POU_05_RamCycleAndCell", "program"),
            ("POU_06_HardwareCommit", "program"),
            ("PRG_MainTask_2ms", "program"),
            ("PRG_CommTask_10ms", "program"),
            ("PRG_StorageTask_250ms", "program")
        ];
        var pous = doc.Descendants(Tc6 + "pou").ToList();
        Assert.Equal(11, pous.Count);
        foreach (var (name, pouType) in expectedPous)
        {
            XElement pou = Assert.Single(pous, e => (string?)e.Attribute("name") == name);
            Assert.Equal(pouType, (string?)pou.Attribute("pouType"));
            Assert.NotNull(pou.Element(Tc6 + "interface"));
            Assert.NotNull(pou.Element(Tc6 + "body")?.Element(Tc6 + "ST")?.Element(Xhtml + "xhtml"));
            Assert.Contains("http://www.3s-software.com/plcopenxml/interfaceasplaintext", pou.ToString(), StringComparison.Ordinal);
        }

        // 3 cyclic tasks (MainTask 2ms/0, CommTask 10ms/10, StorageTask 250ms/20)
        (string TaskName, string IsoInterval, string StInterval, string Priority, string Prg)[] expectedTasks =
        [
            ("MainTask", "PT0.002S", "t#2ms", "0", "PRG_MainTask_2ms"),
            ("CommTask", "PT0.010S", "t#10ms", "10", "PRG_CommTask_10ms"),
            ("StorageTask", "PT0.250S", "t#250ms", "20", "PRG_StorageTask_250ms")
        ];
        var tasks = doc.Descendants(Tc6 + "task").ToList();
        Assert.Equal(3, tasks.Count);
        foreach (var (tName, iso, stInt, prio, prg) in expectedTasks)
        {
            XElement t = Assert.Single(tasks, e => (string?)e.Attribute("name") == tName);
            Assert.Equal(iso, (string?)t.Attribute("interval"));
            Assert.Equal(prio, (string?)t.Attribute("priority"));
            Assert.Equal(prg, (string?)t.Element(Tc6 + "pouInstance")?.Attribute("name"));
            XElement ts = Assert.Single(t.Descendants(Tc6 + "TaskSettings"));
            Assert.Equal("Cyclic", (string?)ts.Attribute("KindOfTask"));
            Assert.Equal(stInt, (string?)ts.Attribute("Interval"));
        }
    }

    [Fact]
    public void M3U4_PlcOpenXml_SeparatesInterfaceFromStBody_AndPreservesCriticalSafetyCalls()
    {
        XDocument doc = XDocument.Load(ResolveXmlPath());
        var pouBodies = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] forbiddenInBody = ["END_PROGRAM", "END_FUNCTION_BLOCK", "END_FUNCTION", "VAR_INPUT", "VAR_OUTPUT", "VAR_GLOBAL"];

        foreach (XElement pou in doc.Descendants(Tc6 + "pou"))
        {
            string name = (string)pou.Attribute("name")!;
            string body = pou.Element(Tc6 + "body")!.Element(Tc6 + "ST")!.Element(Xhtml + "xhtml")!.Value;
            Assert.False(string.IsNullOrWhiteSpace(body), $"Empty ST body for {name}.");

            string stripped = Regex.Replace(body, @"\(\*[\s\S]*?\*\)", " ");
            foreach (string bad in forbiddenInBody)
                Assert.False(Regex.IsMatch(stripped, $@"\b{bad}\b", RegexOptions.IgnoreCase),
                    $"Declaration/closing token '{bad}' leaked into ST body of {name}.");

            string plainIf = pou.Descendants(Tc6 + "InterfaceAsPlainText").Single().Element(Xhtml + "xhtml")!.Value;
            Assert.Contains(name, plainIf, StringComparison.Ordinal);
            Assert.Contains("END_VAR", plainIf, StringComparison.Ordinal);
            pouBodies[name] = stripped;
        }

        Assert.Contains("fbStop(", pouBodies["FB_AxisSlotWrapper"], StringComparison.Ordinal);
        Assert.Contains("NOT Axis_Org[", pouBodies["POU_02_ScaleAndLatch"], StringComparison.Ordinal);
        Assert.Contains("fbCamOut1(", pouBodies["POU_04_SheetFollowerCam"], StringComparison.Ordinal);
        Assert.Contains("fbGearOutY2(", pouBodies["POU_05_RamCycleAndCell"], StringComparison.Ordinal);
        Assert.Contains("PD606_IO_Cmd(", pouBodies["POU_06_HardwareCommit"], StringComparison.Ordinal);
        Assert.Contains("LimtAxisSpeedJump", pouBodies["POU_06_HardwareCommit"], StringComparison.Ordinal);
        Assert.DoesNotContain("LimitAxisSpeedJump", pouBodies["POU_06_HardwareCommit"], StringComparison.Ordinal);
        Assert.Contains("POU_06_HardwareCommit()", pouBodies["PRG_MainTask_2ms"], StringComparison.Ordinal);
        Assert.Contains("Task_EtherNet_ModbusTCPIP(", pouBodies["PRG_CommTask_10ms"], StringComparison.Ordinal);
        Assert.Contains("fbCfgWrite(", pouBodies["PRG_StorageTask_250ms"], StringComparison.Ordinal);
        Assert.Contains("fbCfgRead(", pouBodies["PRG_StorageTask_250ms"], StringComparison.Ordinal);
        XElement storagePou = Assert.Single(doc.Descendants(Tc6 + "pou"), e => (string?)e.Attribute("name") == "PRG_StorageTask_250ms");
        Assert.Contains("ConfigFile_Write", storagePou.Descendants(Tc6 + "InterfaceAsPlainText").Single().Value, StringComparison.Ordinal);
        Assert.Contains("ConfigFile_Read", storagePou.Descendants(Tc6 + "InterfaceAsPlainText").Single().Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task M3U4_CampaignExitCriterion3_SchemaFingerprintCrc32_MatchesAcrossContractsTwinStAndPlcOpenXml()
    {
        uint contractsCrc = Smc606RegisterMap.SchemaFingerprintCrc32;
        Assert.Equal(0xE7FE7A80u, contractsCrc);
        string expectedStHex = $"16#{contractsCrc:X8}";

        // 1. Live VirtualPlcModbusTwin over loopback Modbus TCP FC03 DDS[14]
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var client = new ModbusTcpClient(new ModbusTcpClientOptions(twin.EndPoint, HardwareAuthorized: false));
        await client.ConnectAsync();
        int[] reg = await client.ReadDintsAsync(Smc606RegisterMap.DdsSchemaFingerprintCrc32, 1);
        Assert.Equal(contractsCrc, unchecked((uint)reg[0]));

        // 2. Generated GVL_Smc606RegisterMap.g.st
        string gvlSt = File.ReadAllText(Path.Combine(ResolvePlcRoot(), "gvl", "GVL_Smc606RegisterMap.g.st"));
        Assert.Contains($"MAP_SCHEMA_CRC32 : UDINT := {expectedStHex};", gvlSt, StringComparison.Ordinal);
        Assert.Contains($"SCHEMA_FINGERPRINT_CRC32 : UDINT := {expectedStHex};", gvlSt, StringComparison.Ordinal);

        // 3. Exported Pressbrake_SMC606_IEC_v1.plcopen.xml
        XDocument doc = XDocument.Load(ResolveXmlPath());
        XElement regGvl = Assert.Single(doc.Descendants(Tc6 + "globalVars"),
            e => (string?)e.Attribute("name") == "GVL_Smc606RegisterMap");
        XElement mapCrcVar = Assert.Single(regGvl.Elements(Tc6 + "variable"),
            e => (string?)e.Attribute("name") == "MAP_SCHEMA_CRC32");
        XElement fpCrcVar = Assert.Single(regGvl.Elements(Tc6 + "variable"),
            e => (string?)e.Attribute("name") == "SCHEMA_FINGERPRINT_CRC32");

        Assert.Equal(expectedStHex, (string?)mapCrcVar.Element(Tc6 + "initialValue")?.Element(Tc6 + "simpleValue")?.Attribute("value"));
        Assert.Equal(expectedStHex, (string?)fpCrcVar.Element(Tc6 + "initialValue")?.Element(Tc6 + "simpleValue")?.Attribute("value"));
        string plainGvl = regGvl.Descendants(Tc6 + "InterfaceAsPlainText").Single().Element(Xhtml + "xhtml")!.Value;
        Assert.Contains(expectedStHex, plainGvl, StringComparison.Ordinal);
    }
}
