using System.Text.RegularExpressions;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class PlcFirmwareM3U2Tests
{
    private static readonly (string RelPath, int MaxLines)[] M3U2StFiles =
    [
        ("dut/DUT_PressbrakeTypes.st", 160),
        ("gvl/GVL_PressbrakeRuntime.st", 180),
        ("pou/POU_02_ScaleAndLatch.st", 250),
        ("pou/POU_03_BackgaugeAux.st", 250)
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

    [Fact]
    public void M3U2_AllStFiles_RespectBudgets_BalanceKeywords_ResolveRegisterMap_AndAvoidStTraps()
    {
        string plcRoot = ResolvePlcRoot();
        string regMapText = StripSt(File.ReadAllText(Path.Combine(plcRoot, "gvl", "GVL_Smc606RegisterMap.g.st")));
        var defined = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(regMapText, @"^\s*([A-Z][A-Z0-9_]+)\s*:", RegexOptions.Multiline))
            defined.Add(m.Groups[1].Value);

        string[] forbiddenVoidCalls =
        [
            "Encoder_SetWorkMode", "Encoder_SetVal",
            "ZeroLatch_SetPara", "ZeroLatch_GetState",
            "EzLatch_SetPara", "EzLatch_GetState"
        ];
        string[] forbiddenGCode = ["SMC_ReadNCFile", "SMC_NCInterpreter", "LT_3AxisGCode", "LT_6AxisGCode", "SM3_CNC"];

        int refCount = 0;
        foreach (var (rel, maxLines) in M3U2StFiles)
        {
            string path = Path.Combine(plcRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(path), $"Missing PLC ST file: {rel}");
            string[] lines = File.ReadAllLines(path);
            Assert.True(lines.Length <= maxLines, $"{rel} has {lines.Length} lines > {maxLines}.");
            Assert.True(lines.Max(l => l.Length) <= 180, $"{rel} exceeds 180 chars on a single line.");

            string code = StripSt(string.Join('\n', lines));
            foreach (string bad in forbiddenGCode)
                Assert.DoesNotContain(bad, code, StringComparison.OrdinalIgnoreCase);
            foreach (string fn in forbiddenVoidCalls)
                Assert.False(Regex.IsMatch(code, $@":=\s*{fn}\s*\(", RegexOptions.IgnoreCase),
                    $"Invalid VOID return assignment ':= {fn}(' in {rel}; use statement call with 'bError =>'.");
            Assert.False(Regex.IsMatch(code, @"WORD_TO_DINT\s*\([^)]*(?:ErrorID|nErrorID)", RegexOptions.IgnoreCase),
                $"Invalid WORD_TO_DINT on SMC_ERROR in {rel}; use TO_DINT(...).");

            Assert.Equal(CountWord(code, @"(?<!END_)\bIF\b"), CountWord(code, @"\bEND_IF\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bFOR\b"), CountWord(code, @"\bEND_FOR\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bWHILE\b"), CountWord(code, @"\bEND_WHILE\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bCASE\b"), CountWord(code, @"\bEND_CASE\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bSTRUCT\b"), CountWord(code, @"\bEND_STRUCT\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bTYPE\b"), CountWord(code, @"\bEND_TYPE\b"));
            Assert.Equal(CountWord(code, @"\bVAR(?:_GLOBAL|_INPUT|_OUTPUT|_IN_OUT|_TEMP|_STAT)?\b"), CountWord(code, @"\bEND_VAR\b"));
            Assert.Equal(CountWord(code, @"(?<!END_)\bPROGRAM\b"), CountWord(code, @"\bEND_PROGRAM\b"));

            foreach (Match m in Regex.Matches(code, @"\bGVL_Smc606RegisterMap\.([A-Za-z0-9_]+)\b"))
            {
                refCount++;
                Assert.True(defined.Contains(m.Groups[1].Value),
                    $"Unresolved symbol GVL_Smc606RegisterMap.{m.Groups[1].Value} in {rel}.");
            }
        }
        Assert.True(refCount >= 12);
    }

    [Fact]
    public void M3U2_ScaleAndLatch_SupportsDualFeedback_InvertedOrg_FpgaLatch_NoFloatingEz_AndForceStopAbort()
    {
        string plcRoot = ResolvePlcRoot();
        string code = StripSt(File.ReadAllText(Path.Combine(plcRoot, "pou", "POU_02_ScaleAndLatch.st")));

        Assert.Contains("Encoder_SetWorkMode(", code, StringComparison.Ordinal);
        Assert.Contains("Encoder_SetVal(", code, StringComparison.Ordinal);
        Assert.Contains("Axis_Encoder[", code, StringComparison.Ordinal);
        Assert.Contains("Axis_Pos[", code, StringComparison.Ordinal);
        Assert.Contains("diLinearScaleActiveFlag", code, StringComparison.Ordinal);
        Assert.Contains("diActPosUm", code, StringComparison.Ordinal);
        Assert.Contains("diMotorEquivUm", code, StringComparison.Ordinal);
        Assert.Contains("diY1Y2SkewNm", code, StringComparison.Ordinal);

        Assert.Contains("SMC_Homing", code, StringComparison.Ordinal);
        Assert.Contains("bReferenceSwitch := NOT Axis_Org[", code, StringComparison.Ordinal);
        Assert.Contains("ZeroLatch_SetPara(", code, StringComparison.Ordinal);
        Assert.Contains("ZeroLatch_GetState(", code, StringComparison.Ordinal);
        Assert.Contains("EzLatch_SetPara(", code, StringComparison.Ordinal);
        Assert.Contains("EzLatch_GetState(", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Axis_EZ[", code, StringComparison.Ordinal);
        Assert.Contains("MC_SetPosition", code, StringComparison.Ordinal);
        Assert.Contains("bAllAxesHomed", code, StringComparison.Ordinal);
        Assert.Contains("bForceStopAll", code, StringComparison.Ordinal);

        // Regression guards (#52): 64-bit LINT scaling, 16-slot iteration, active resolution parity, non-dead diLatchPos & latch/enc error handling
        Assert.Contains("DINT_TO_LINT(", code, StringComparison.Ordinal);
        Assert.Contains("LINT_TO_DINT(", code, StringComparison.Ordinal);
        Assert.Contains("SLOT_COUNT - 1", code, StringComparison.Ordinal);
        Assert.Contains("diActiveResNm", code, StringComparison.Ordinal);
        Assert.Contains("- diLatchPos", code, StringComparison.Ordinal);
        Assert.Contains("IF bLatchErr THEN", code, StringComparison.Ordinal);
        Assert.Contains("IF bEncErr THEN", code, StringComparison.Ordinal);
    }

    [Fact]
    public void M3U2_BackgaugeAux_EnforcesSafeXFirst_BacklashComp_PinchRetract_DeltaXGuard_AndDualModeCrown()
    {
        string plcRoot = ResolvePlcRoot();
        string code = StripSt(File.ReadAllText(Path.Combine(plcRoot, "pou", "POU_03_BackgaugeAux.st")));

        Assert.Contains("diSafeZoneXUm", code, StringComparison.Ordinal);
        Assert.Contains("diBacklashCompUm", code, StringComparison.Ordinal);
        Assert.Contains("diSoftLimitMinUm", code, StringComparison.Ordinal);
        Assert.Contains("diSoftLimitMaxUm", code, StringComparison.Ordinal);
        Assert.Contains("diBackgaugeRetractXUm", code, StringComparison.Ordinal);
        Assert.Contains("bPinchRetractReq", code, StringComparison.Ordinal);
        Assert.Contains("bPinchRetractDone", code, StringComparison.Ordinal);
        Assert.Contains("diMaxDeltaXUm", code, StringComparison.Ordinal);
        Assert.Contains("SLOT_IDX_X2", code, StringComparison.Ordinal);
        Assert.Contains("SLOT_IDX_R2", code, StringComparison.Ordinal);
        Assert.Contains("SLOT_IDX_CROWN", code, StringComparison.Ordinal);
        Assert.Contains("diCrownCanTargetPosUm", code, StringComparison.Ordinal);
        Assert.Contains("wCrownCanControlWord", code, StringComparison.Ordinal);
        Assert.Contains("wCrownCanStatusWord", code, StringComparison.Ordinal);
        Assert.Contains("diCrownCanActualPosUm", code, StringComparison.Ordinal);
        Assert.Contains("MC_MoveAbsolute", code, StringComparison.Ordinal);
        Assert.Contains("fbMoveX2.Error", code, StringComparison.Ordinal);
        Assert.Contains("fbMoveR2.Error", code, StringComparison.Ordinal);
        Assert.Contains("bAnyMoveErr", code, StringComparison.Ordinal);
    }
}
