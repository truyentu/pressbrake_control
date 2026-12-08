using System.Text.RegularExpressions;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class PlcFirmwareM3U1Tests
{
    private static readonly (string RelPath, int MaxLines)[] M3U1StFiles =
    [
        ("dut/DUT_PressbrakeTypes.st", 160),
        ("gvl/GVL_PersistentConfig.st", 140),
        ("gvl/GVL_PressbrakeRuntime.st", 180),
        ("pou/FC_ComputeDintCrc32.st", 90),
        ("pou/FB_AxisSlotWrapper.st", 240),
        ("pou/POU_01_SafetyGuard.st", 250)
    ];

    private static string ResolvePlcRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "plc-smc606-iec");
            if (Directory.Exists(candidate)) return candidate;
            string sibling = Path.Combine(dir.FullName, "repo-hardware", "plc-smc606-iec");
            if (Directory.Exists(sibling)) return sibling;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo-hardware/plc-smc606-iec.");
    }

    private static string StripStCommentsAndStrings(string raw)
    {
        string noBlock = Regex.Replace(raw, @"\(\*[\s\S]*?\*\)", " ");
        string noLine = Regex.Replace(noBlock, @"//[^\r\n]*", " ");
        return Regex.Replace(noLine, @"'[^']*'", "''");
    }

    private static int CountWord(string text, string pattern)
        => Regex.Matches(text, pattern, RegexOptions.IgnoreCase).Count;

    [Fact]
    public void M3U1_AllStFiles_Exist_RespectLineBudgets_BalanceBlockKeywords_AndForbidGCode()
    {
        string plcRoot = ResolvePlcRoot();
        string[] forbiddenGCode = ["SMC_ReadNCFile", "SMC_NCInterpreter", "LT_3AxisGCode", "LT_4AxisGCode", "LT_6AxisGCode", "SM3_CNC"];

        foreach (var (rel, maxLines) in M3U1StFiles)
        {
            string path = Path.Combine(plcRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(path), $"Missing PLC ST file: {rel}");

            string[] lines = File.ReadAllLines(path);
            Assert.True(lines.Length <= maxLines, $"{rel} has {lines.Length} lines > {maxLines}.");
            Assert.True(lines.Max(l => l.Length) <= 180, $"{rel} exceeds 180 chars on a single line.");

            string code = StripStCommentsAndStrings(string.Join('\n', lines));
            foreach (string bad in forbiddenGCode)
                Assert.DoesNotContain(bad, code, StringComparison.OrdinalIgnoreCase);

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
        }
    }

    [Fact]
    public void M3U1_PersistentRetainGvl_UsesStrictly32BitTypes_AndAllRegisterMapConstantsResolve()
    {
        string plcRoot = ResolvePlcRoot();
        string persistCode = StripStCommentsAndStrings(File.ReadAllText(Path.Combine(plcRoot, "gvl", "GVL_PersistentConfig.st")));

        var retainMatch = Regex.Match(persistCode, @"VAR_GLOBAL\s+PERSISTENT\s+RETAIN([\s\S]*?)END_VAR", RegexOptions.IgnoreCase);
        Assert.True(retainMatch.Success, "GVL_PersistentConfig.st must declare VAR_GLOBAL PERSISTENT RETAIN.");

        string retainBody = retainMatch.Groups[1].Value;
        string[] forbiddenSmallTypes = ["BOOL", "BYTE", "SINT", "USINT", "INT", "UINT", "WORD", "STRING", "WSTRING"];
        foreach (string t in forbiddenSmallTypes)
            Assert.False(Regex.IsMatch(retainBody, $@":\s*(?:ARRAY\[[^\]]+\]\s+OF\s+)?{t}\b", RegexOptions.IgnoreCase),
                $"Forbidden non-32-bit type '{t}' found inside VAR_GLOBAL PERSISTENT RETAIN.");

        string[] requiredRetainVars =
        [
            "diRetainMagic", "diActiveConfigRevision", "udiActiveConfigCrc32",
            "diPayloadCount", "adiConfigPayload", "diRehomeRequiredFlag", "diPersistedBootCounter"
        ];
        foreach (string v in requiredRetainVars)
            Assert.Contains(v, retainBody, StringComparison.Ordinal);

        // Verify every GVL_Smc606RegisterMap.<IDENT> reference resolves against generated GVL_Smc606RegisterMap.g.st
        string regMapText = StripStCommentsAndStrings(File.ReadAllText(Path.Combine(plcRoot, "gvl", "GVL_Smc606RegisterMap.g.st")));
        var definedSymbols = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(regMapText, @"^\s*([A-Z][A-Z0-9_]+)\s*:", RegexOptions.Multiline))
            definedSymbols.Add(m.Groups[1].Value);
        Assert.True(definedSymbols.Count > 100);

        int refCount = 0;
        foreach (var (rel, _) in M3U1StFiles)
        {
            string code = StripStCommentsAndStrings(File.ReadAllText(Path.Combine(plcRoot, rel.Replace('/', Path.DirectorySeparatorChar))));
            foreach (Match m in Regex.Matches(code, @"\bGVL_Smc606RegisterMap\.([A-Za-z0-9_]+)\b"))
            {
                refCount++;
                string sym = m.Groups[1].Value;
                Assert.True(definedSymbols.Contains(sym), $"Unresolved register map symbol GVL_Smc606RegisterMap.{sym} in {rel}.");
            }
        }
        Assert.True(refCount >= 20, $"Expected >= 20 GVL_Smc606RegisterMap symbol references across M3-U1, found {refCount}.");
    }

    [Fact]
    public void M3U1_AxisSlotWrapper_CallsMcStopAtZeroConditionDepth_AndUsesTwoStepServoAndBrakeSequence()
    {
        string plcRoot = ResolvePlcRoot();
        string code = StripStCommentsAndStrings(File.ReadAllText(Path.Combine(plcRoot, "pou", "FB_AxisSlotWrapper.st")));

        Assert.Contains("pAxis <> 0", code, StringComparison.Ordinal);
        Assert.Contains("Axis_SetServOn", code, StringComparison.Ordinal);
        Assert.Contains("MC_Power", code, StringComparison.Ordinal);
        Assert.Contains("tonBrakeRelease", code, StringComparison.Ordinal);
        Assert.Contains("tonBrakeEngage", code, StringComparison.Ordinal);
        Assert.Contains("MC_Reset", code, StringComparison.Ordinal);
        Assert.Contains("LT_ResetVirtualAxis", code, StringComparison.Ordinal);
        Assert.Contains("Axis_ClearWarning", code, StringComparison.Ordinal);
        Assert.Contains("fbStop.Done", code, StringComparison.Ordinal);

        // Enforce Leadshine SMC606 VAR_OUTPUT (bError =>) binding & SMC_ERROR TO_DINT conversion
        Assert.False(Regex.IsMatch(code, @":=\s*Axis_SetServOn\s*\(", RegexOptions.IgnoreCase));
        Assert.False(Regex.IsMatch(code, @":=\s*Axis_ClearWarning\s*\(", RegexOptions.IgnoreCase));
        Assert.False(Regex.IsMatch(code, @"WORD_TO_DINT\s*\([^)]*ErrorID", RegexOptions.IgnoreCase));
        Assert.Contains("bError => bServOnErr", code, StringComparison.Ordinal);
        Assert.Contains("bError => bClearWarnErr", code, StringComparison.Ordinal);
        Assert.Contains("TO_DINT(fbStop.ErrorID)", code, StringComparison.Ordinal);
        Assert.Contains("TO_DINT(fbPower.ErrorID)", code, StringComparison.Ordinal);
        Assert.Contains("TO_DINT(fbStatus.ErrorID)", code, StringComparison.Ordinal);

        int lastEndVar = code.LastIndexOf("END_VAR", StringComparison.OrdinalIgnoreCase);
        Assert.True(lastEndVar > 0);
        string body = code[(lastEndVar + "END_VAR".Length)..];

        int depth = 0;
        bool foundTopLevelFbStop = false;
        foreach (string rawLine in body.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            if (Regex.IsMatch(line, @"^END_(?:IF|CASE)\b", RegexOptions.IgnoreCase)) depth--;
            if (Regex.IsMatch(line, @"\bfbStop\s*\(", RegexOptions.IgnoreCase) && depth == 0)
                foundTopLevelFbStop = true;
            if (Regex.IsMatch(line, @"^(?:IF|CASE)\b", RegexOptions.IgnoreCase)) depth++;
            Assert.True(depth >= 0, $"Unbalanced IF/CASE nesting in FB_AxisSlotWrapper.st at line: {line}");
        }
        Assert.Equal(0, depth);
        Assert.True(foundTopLevelFbStop, "fbStop(...) MUST be called unconditionally at nesting depth 0 (outside all IF/CASE) to prevent SMC error 184.");
    }

    [Fact]
    public void M3U1_ComputeDintCrc32_MatchesDotNetAlgorithm_AndSafetyGuardEnforcesAllInterlocks()
    {
        string plcRoot = ResolvePlcRoot();
        string crcCode = StripStCommentsAndStrings(File.ReadAllText(Path.Combine(plcRoot, "pou", "FC_ComputeDintCrc32.st")));
        Assert.Contains("16#EDB88320", crcCode, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("16#FFFFFFFF", crcCode, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SHR(", crcCode, StringComparison.OrdinalIgnoreCase);

        // Mirror exact IEC ST bitwise algorithm from FC_ComputeDintCrc32 and prove bit-for-bit equality with DintRegisterCodec
        static uint StMirrorCrc32(ReadOnlySpan<int> dints)
        {
            uint udiCrc = 0xFFFF_FFFFu;
            for (int i = 0; i < dints.Length; i++)
            {
                uint udiWord = unchecked((uint)dints[i]);
                for (int b = 0; b < 4; b++)
                {
                    uint udiByte = (udiWord >> (b * 8)) & 0xFFu;
                    udiCrc ^= udiByte;
                    for (int bit = 0; bit < 8; bit++)
                        udiCrc = (udiCrc & 1u) != 0u ? (udiCrc >> 1) ^ 0xEDB8_8320u : (udiCrc >> 1);
                }
            }
            return udiCrc ^ 0xFFFF_FFFFu;
        }

        int[][] vectors =
        [
            [0],
            [1, 2, -1, 0x12345678, int.MinValue, int.MaxValue],
            Enumerable.Range(1, 31).Select(x => x * 1337 - 9999).ToArray(),
            Enumerable.Range(0, 190).Select(x => (x * 7919) ^ -123456).ToArray()
        ];
        foreach (int[] v in vectors)
            Assert.Equal(DintRegisterCodec.ComputeDintCrc32(v), StMirrorCrc32(v));

        string safetyCode = StripStCommentsAndStrings(File.ReadAllText(Path.Combine(plcRoot, "pou", "POU_01_SafetyGuard.st")));
        string[] requiredTokens =
        [
            "FC_ComputeDintCrc32", "diPersistedBootCounter", "IN[", "Axis_Alrm", "Axis_ElP", "Axis_ElN",
            "bForceGearOutAll", "bForceStopAll", "PHASE_FAULT_STOPPED", "PEDAL_RELEASED",
            "FAULT_BIT_Y1Y2_SKEW_FAULT", "FAULT_BIT_BELT_SLIP_FAULT", "FAULT_BIT_HEARTBEAT_TIMEOUT",
            "FAULT_BIT_AOPD_VIOLATION", "FAULT_BIT_PEDAL_EMERGENCY_STOP", "FAULT_BIT_CONFIG_CRC_FAULT",
            "FAULT_BIT_DRIVE_ALARM", "FAULT_BIT_HARD_LIMIT_TRIPPED", "FAULT_BIT_GUARD_DOOR_FAULT"
        ];
        foreach (string tok in requiredTokens)
            Assert.Contains(tok, safetyCode, StringComparison.Ordinal);
    }
}
