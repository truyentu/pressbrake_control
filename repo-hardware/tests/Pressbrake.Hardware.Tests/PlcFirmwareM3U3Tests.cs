using System.Text.RegularExpressions;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class PlcFirmwareM3U3Tests
{
    private static readonly (string RelPath, int MaxLines)[] AllPlcStFiles =
    [
        ("dut/DUT_PressbrakeTypes.st", 160),
        ("gvl/GVL_PersistentConfig.st", 140),
        ("gvl/GVL_PressbrakeRuntime.st", 180),
        ("pou/FC_ComputeDintCrc32.st", 90),
        ("pou/FB_AxisSlotWrapper.st", 240),
        ("pou/POU_01_SafetyGuard.st", 250),
        ("pou/POU_02_ScaleAndLatch.st", 250),
        ("pou/POU_03_BackgaugeAux.st", 250),
        ("pou/POU_04_SheetFollowerCam.st", 240),
        ("pou/POU_05_RamCycleAndCell.st", 260),
        ("pou/POU_06_HardwareCommit.st", 220),
        ("task/PRG_MainTask_2ms.st", 250),
        ("task/PRG_CommTask_10ms.st", 250),
        ("task/PRG_StorageTask_250ms.st", 250)
    ];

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

    private static string StripSt(string raw)
    {
        string noBlock = Regex.Replace(raw, @"\(\*[\s\S]*?\*\)", " ");
        string noLine = Regex.Replace(noBlock, @"//[^\r\n]*", " ");
        return Regex.Replace(noLine, @"'[^']*'", "''");
    }

    private static int CountWord(string text, string pattern)
        => Regex.Matches(text, pattern, RegexOptions.IgnoreCase).Count;

    private static int CheckDepthAtCall(string code, string callPattern)
    {
        int lastEndVar = code.LastIndexOf("END_VAR", StringComparison.OrdinalIgnoreCase);
        Assert.True(lastEndVar > 0);
        string body = code[(lastEndVar + "END_VAR".Length)..];
        int depth = 0, minDepth = int.MaxValue;
        foreach (string rawLine in body.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            int closes = CountWord(line, @"\bEND_(?:IF|CASE)\b");
            int opens = CountWord(line, @"(?<!END_)\b(?:IF|CASE)\b");
            if (Regex.IsMatch(line, @"^END_(?:IF|CASE)\b", RegexOptions.IgnoreCase))
            {
                depth -= closes;
                closes = 0;
            }
            if (Regex.IsMatch(line, callPattern, RegexOptions.IgnoreCase))
                minDepth = Math.Min(minDepth, depth);
            depth += opens - closes;
        }
        Assert.Equal(0, depth);
        return minDepth;
    }

    [Fact]
    public void M3U3_All14StFiles_RespectBudgets_BalanceKeywords_ResolveRegisterMap_AndAvoidTraps()
    {
        string plcRoot = ResolvePlcRoot();
        string regMapText = StripSt(File.ReadAllText(Path.Combine(plcRoot, "gvl", "GVL_Smc606RegisterMap.g.st")));
        var defined = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(regMapText, @"^\s*([A-Z][A-Z0-9_]+)\s*:", RegexOptions.Multiline))
            defined.Add(m.Groups[1].Value);

        string[] forbiddenVoid =
        [
            "Axis_SetServOn", "Axis_ClearWarning", "Axis_SetPulseMode", "Axis_SetSpecialIOState",
            "Encoder_SetWorkMode", "Encoder_SetVal", "ZeroLatch_SetPara", "ZeroLatch_GetState",
            "EzLatch_SetPara", "EzLatch_GetState", "PD606_IO_Cmd", "Task_EtherNet_ModbusTCPIP"
        ];
        string[] forbiddenGCode = ["SMC_ReadNCFile", "SMC_NCInterpreter", "LT_3AxisGCode", "LT_4AxisGCode", "LT_6AxisGCode", "SM3_CNC"];

        int refCount = 0;
        foreach (var (rel, maxLines) in AllPlcStFiles)
        {
            string path = Path.Combine(plcRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(path), $"Missing PLC ST file: {rel}");
            string[] lines = File.ReadAllLines(path);
            Assert.True(lines.Length <= maxLines, $"{rel} has {lines.Length} lines > {maxLines}.");
            Assert.True(lines.Max(l => l.Length) <= 180, $"{rel} exceeds 180 chars on a single line.");

            string raw = string.Join('\n', lines);
            Assert.DoesNotContain("192.168.1.3", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("LimitAxisSpeedJump", raw, StringComparison.Ordinal);

            string code = StripSt(raw);
            foreach (string bad in forbiddenGCode)
                Assert.DoesNotContain(bad, code, StringComparison.OrdinalIgnoreCase);
            foreach (string fn in forbiddenVoid)
                Assert.False(Regex.IsMatch(code, $@":=\s*{fn}\s*\(", RegexOptions.IgnoreCase),
                    $"Invalid VOID assignment ':= {fn}(' in {rel}.");
            Assert.False(Regex.IsMatch(code, @"WORD_TO_DINT\s*\([^)]*(?:ErrorID|nErrorID)", RegexOptions.IgnoreCase),
                $"Invalid WORD_TO_DINT on SMC_ERROR in {rel}; use TO_DINT.");

            Assert.Equal(CountWord(code, @"(?<!END_)\bIF\b"), CountWord(code, @"\bEND_IF\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bFOR\b"), CountWord(code, @"\bEND_FOR\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bWHILE\b"), CountWord(code, @"\bEND_WHILE\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bCASE\b"), CountWord(code, @"\bEND_CASE\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bSTRUCT\b"), CountWord(code, @"\bEND_STRUCT\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bTYPE\b"), CountWord(code, @"\bEND_TYPE\b"));
            Assert.Equal(CountWord(code, @"\bVAR(?:_GLOBAL|_INPUT|_OUTPUT|_IN_OUT|_TEMP|_STAT)?\b"), CountWord(code, @"\bEND_VAR\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bFUNCTION_BLOCK\b"), CountWord(code, @"\bEND_FUNCTION_BLOCK\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bFUNCTION\b(?!_BLOCK)"), CountWord(code, @"\bEND_FUNCTION\b(?!_BLOCK)"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bPROGRAM\b"), CountWord(code, @"\bEND_PROGRAM\b"));

            foreach (Match m in Regex.Matches(code, @"\bGVL_Smc606RegisterMap\.([A-Za-z0-9_]+)\b"))
            {
                refCount++;
                Assert.True(defined.Contains(m.Groups[1].Value),
                    $"Unresolved GVL_Smc606RegisterMap.{m.Groups[1].Value} in {rel}.");
            }
        }
        Assert.True(refCount >= 80, $"Expected >= 80 register map refs across all 14 ST files, found {refCount}.");
    }

    [Fact]
    public void M3U3_MainTask_CallsPou01ToPou06InOrder_AndHardwareCommitEndsWithPd606IoCmd()
    {
        string plcRoot = ResolvePlcRoot();
        string mainCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "task", "PRG_MainTask_2ms.st")));
        Assert.Contains("diPlcMonoMs", mainCode, StringComparison.Ordinal);

        string[] orderedPous =
        [
            "POU_01_SafetyGuard()", "POU_02_ScaleAndLatch()", "POU_03_BackgaugeAux()",
            "POU_04_SheetFollowerCam()", "POU_05_RamCycleAndCell()", "POU_06_HardwareCommit()"
        ];
        int prevIdx = -1;
        foreach (string call in orderedPous)
        {
            int idx = mainCode.IndexOf(call, StringComparison.Ordinal);
            Assert.True(idx > prevIdx, $"PRG_MainTask_2ms must call {call} in strict order.");
            prevIdx = idx;
        }

        string hwCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "pou", "POU_06_HardwareCommit.st")));
        Assert.Contains("Axis_SetPulseMode(", hwCode, StringComparison.Ordinal);
        Assert.Contains("Axis_SetSpecialIOState(", hwCode, StringComparison.Ordinal);
        Assert.Contains("Axis_SetHardLimit[", hwCode, StringComparison.Ordinal);
        Assert.Contains("Axis_Ratio_Nume[", hwCode, StringComparison.Ordinal);
        Assert.Contains("Axis_Ratio_Denom[", hwCode, StringComparison.Ordinal);
        Assert.Contains("ARRAY[0..15] OF FB_AxisSlotWrapper", hwCode, StringComparison.Ordinal);

        int pdIdx = hwCode.LastIndexOf("PD606_IO_Cmd(", StringComparison.Ordinal);
        int wrapperIdx = hwCode.LastIndexOf("afbSlots[", StringComparison.Ordinal);
        Assert.True(pdIdx > wrapperIdx, "PD606_IO_Cmd must be called AFTER executing afbSlots[0..15].");
        Assert.Contains("LimtAxisSpeedJump", hwCode[pdIdx..], StringComparison.Ordinal);
        Assert.Contains("Axis0 := Axis_0", hwCode[pdIdx..], StringComparison.Ordinal);
        Assert.Contains("Axis5 := Axis_5", hwCode[pdIdx..], StringComparison.Ordinal);

        // Regression guards (#59): 250ms hardware reset pulse surviving POU_01 + 7-axis CAN0 CROWN slot telemetry
        string gvlCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "gvl", "GVL_PressbrakeRuntime.st")));
        Assert.Contains("diHwResetPulseMs", gvlCode, StringComparison.Ordinal);
        Assert.Contains("diHwResetPulseMs := 250", mainCode, StringComparison.Ordinal);
        Assert.Contains("diHwResetPulseMs", hwCode, StringComparison.Ordinal);
        Assert.Contains("bResetReq := bHwResetActive", hwCode, StringComparison.Ordinal);
        Assert.Contains("ClearErr := bHwResetActive", hwCode, StringComparison.Ordinal);
        Assert.Contains("bResetFaultsReq := TRUE", hwCode, StringComparison.Ordinal);
        Assert.Contains("SLOT_IDX_CROWN", hwCode, StringComparison.Ordinal);
        Assert.Contains("wCrownCanStatusWord", hwCode, StringComparison.Ordinal);
        Assert.Contains("bCanCrownSlot", hwCode, StringComparison.Ordinal);
    }

    [Fact]
    public void M3U3_Pou04Cam_And_Pou05RamCycle_EnforceCamGearSuperImposed_10Phases_H1H3_AndThermalI2t()
    {
        string plcRoot = ResolvePlcRoot();
        string dutCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "dut", "DUT_PressbrakeTypes.st")));
        Assert.Contains("TYPE DUT_CAMTABLE", dutCode, StringComparison.Ordinal);

        string camCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "pou", "POU_04_SheetFollowerCam.st")));
        string[] camReq =
        [
            "DUT_CAMTABLE", "MC_CAM_REF", "MC_CamTableSelect", "MC_CamIn", "MC_CamOut",
            "diSheetThicknessUm", "diDieVOpeningUm", "SLOT_IDX_SF1", "SLOT_IDX_SF2",
            "RECIPE_OPT_SHEET_FOLLOWER_ENABLE", "bForceGearOutAll", "TO_DINT("
        ];
        foreach (string tok in camReq) Assert.Contains(tok, camCode, StringComparison.Ordinal);
        Assert.True(CheckDepthAtCall(camCode, @"\bfbCamOut1\s*\(") <= 1, "fbCamOut1 must be scanned at outer level.");
        Assert.True(CheckDepthAtCall(camCode, @"\bfbCamOut2\s*\(") <= 1, "fbCamOut2 must be scanned at outer level.");

        string ramCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "pou", "POU_05_RamCycleAndCell.st")));
        string[] ramReq =
        [
            "MC_GearIn", "MC_GearOut", "LT_MoveAbsChangePosVel", "MC_MoveSuperImposed", "MC_Halt",
            "TRIGGER_OPERATOR_PEDAL", "TRIGGER_ROBOT_AUTO_CELL",
            "SUBPHASE_WAIT_LOAD_AND_TRIGGER", "SUBPHASE_FAST_APPROACH", "SUBPHASE_MUTE_TRANSITION",
            "SUBPHASE_PINCH_POINT_CLAMP", "SUBPHASE_BENDING_PRESS", "SUBPHASE_DWELL",
            "SUBPHASE_ANGLE_CHECK_REHIT", "SUBPHASE_WAIT_UNLOAD_HOLD", "SUBPHASE_DECOMPRESSION", "SUBPHASE_FAST_RETURN",
            "HS_BIT_READY_TO_LOAD", "HS_BIT_PART_SEATED", "HS_BIT_ROBOT_PERMIT_APPROACH",
            "HS_BIT_AT_PINCH_POINT", "HS_BIT_ROBOT_READY_TO_BEND", "HS_BIT_AT_BDC_WAIT_GRIP", "HS_BIT_ROBOT_HOLDING_PART",
            "bPinchRetractReq", "bPinchPauseEnable", "10000", "2.0", "FAULT_BIT_THERMAL_I2T_FAULT",
            "DINT_TO_LINT(", "TO_DINT("
        ];
        foreach (string tok in ramReq) Assert.Contains(tok, ramCode, StringComparison.Ordinal);
        Assert.True(CheckDepthAtCall(ramCode, @"\bfbGearOutY2\s*\(") <= 1,
            "fbGearOutY2 must be scanned at outer level outside the cycle FSM CASE.");

        // Regression guards (#59): universal bStopCycleReq across all active phases & bCamInSync pinch-point gate
        Assert.Contains("IF GVL_PressbrakeRuntime.bStopCycleReq", ramCode, StringComparison.Ordinal);
        Assert.Contains("PHASE_RETURNING", ramCode, StringComparison.Ordinal);
        Assert.Contains("OR GVL_PressbrakeRuntime.bCamInSync", ramCode, StringComparison.Ordinal);
        Assert.Contains("AND ((NOT bSf2Active) OR bSf2Engaged) AND (NOT bDisengageReq)", camCode, StringComparison.Ordinal);
    }

    [Fact]
    public void M3U3_CommTask_EnforcesModbusCrc32TornFrameRs485_AndFileManageIsStrictlyIsolatedToStorageTask()
    {
        string plcRoot = ResolvePlcRoot();
        string commCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "task", "PRG_CommTask_10ms.st")));
        string[] commReq =
        [
            "Task_EtherNet_ModbusTCPIP(", "FC_ComputeDintCrc32(", "bStoppedEvidence",
            "DDS_TELEMETRY_FRAME_SEQ_HEAD", "DDS_TELEMETRY_FRAME_SEQ_TAIL",
            "DDS_RECIPE_COMMIT_CMD_SEQ", "DDS_CONFIG_COMMIT_CMD_SEQ",
            "RS485_Open", "RS485_Write", "RS485_Read", "bStorageSaveRequest", "diLastSimRobotReg"
        ];
        foreach (string tok in commReq) Assert.Contains(tok, commCode, StringComparison.Ordinal);

        int headIdx = commCode.IndexOf("DDS_TELEMETRY_FRAME_SEQ_HEAD", StringComparison.Ordinal);
        int tailIdx = commCode.LastIndexOf("DDS_TELEMETRY_FRAME_SEQ_TAIL", StringComparison.Ordinal);
        Assert.True(headIdx > 0 && tailIdx > headIdx, "Telemetry sequence head must be written before tail.");

        string storageCode = StripSt(File.ReadAllText(Path.Combine(plcRoot, "task", "PRG_StorageTask_250ms.st")));
        Assert.Contains("bStorageSaveRequest", storageCode, StringComparison.Ordinal);
        Assert.Contains("FC_ComputeDintCrc32(", storageCode, StringComparison.Ordinal);
        Assert.Contains("udiActiveConfigCrc32", storageCode, StringComparison.Ordinal);
        Assert.Contains("ConfigFile_Write", storageCode, StringComparison.Ordinal);

        string[] fileManageTokens = ["ConfigFile_Write", "ConfigFile_Read", "FileWrite", "FileRead", "UDisk_", "CreatDir"];
        foreach (var (rel, _) in AllPlcStFiles)
        {
            if (rel.EndsWith("PRG_StorageTask_250ms.st", StringComparison.OrdinalIgnoreCase)) continue;
            string code = StripSt(File.ReadAllText(Path.Combine(plcRoot, rel.Replace('/', Path.DirectorySeparatorChar))));
            foreach (string fm in fileManageTokens)
                Assert.DoesNotContain(fm, code, StringComparison.OrdinalIgnoreCase);
        }
    }
}
