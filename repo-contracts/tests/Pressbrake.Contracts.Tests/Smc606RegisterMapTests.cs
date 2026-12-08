using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class Smc606RegisterMapTests
{
    private static readonly string[] ExpectedSlots =
    [
        "Y1", "Y2", "X", "R", "Z1", "Z2", "CROWN",
        "X2", "R2", "SF1", "SF2", "Y3", "Y4",
        "AUX1", "AUX2", "AUX3"
    ];

    [Fact]
    public void CanonicalSlotIds_HasExact16SlotsInStandardOrderAndRejectsUnknown()
    {
        Assert.Equal(16, Smc606RegisterMap.SlotCount);
        Assert.Equal(ExpectedSlots, Smc606RegisterMap.CanonicalSlotIds);
        Assert.Equal(0, Smc606RegisterMap.SlotIndexY1);
        Assert.Equal(1, Smc606RegisterMap.SlotIndexY2);
        Assert.Equal(6, Smc606RegisterMap.SlotIndexCrown);
        Assert.Equal(15, Smc606RegisterMap.SlotIndexAux3);

        for (int i = 0; i < ExpectedSlots.Length; i++)
        {
            Assert.True(Smc606RegisterMap.TryGetSlotIndex(ExpectedSlots[i], out int idx));
            Assert.Equal(i, idx);
        }

        Assert.False(Smc606RegisterMap.TryGetSlotIndex(null, out _));
        Assert.False(Smc606RegisterMap.TryGetSlotIndex("", out _));
        Assert.False(Smc606RegisterMap.TryGetSlotIndex("y1", out _));
        Assert.False(Smc606RegisterMap.TryGetSlotIndex("UNKNOWN", out _));
    }

    [Fact]
    public void DdsToModbusWordOffset0_FollowsLeadshineStride2AndFailsClosedOutOfRange()
    {
        Assert.Equal(10000, Smc606RegisterMap.ModbusWordBase0);
        Assert.Equal(2, Smc606RegisterMap.DdsStrideWords);
        Assert.Equal(10000, Smc606RegisterMap.DdsToModbusWordOffset0(0));
        Assert.Equal(10128, Smc606RegisterMap.DdsToModbusWordOffset0(64));
        Assert.Equal(10384, Smc606RegisterMap.DdsToModbusWordOffset0(192));
        Assert.Equal(10600, Smc606RegisterMap.DdsToModbusWordOffset0(300));
        Assert.Equal(11000, Smc606RegisterMap.DdsToModbusWordOffset0(500));
        Assert.Equal(19998, Smc606RegisterMap.DdsToModbusWordOffset0(4999));

        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.DdsToModbusWordOffset0(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.DdsToModbusWordOffset0(5000));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.DdsToModbusWordOffset0(int.MinValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.DdsToModbusWordOffset0(int.MaxValue));
    }

    [Fact]
    public void IndexingHelpers_ComputeExactOffsetsAndFailClosedOutOfRange()
    {
        Assert.Equal(64, Smc606RegisterMap.AxisTelemetryDdsIndex(0, 0));
        Assert.Equal(71, Smc606RegisterMap.AxisTelemetryDdsIndex(0, 7));
        Assert.Equal(191, Smc606RegisterMap.AxisTelemetryDdsIndex(15, 7));
        Assert.Equal(10128, Smc606RegisterMap.AxisTelemetryModbusWordOffset0(0, 0));
        Assert.Equal(10382, Smc606RegisterMap.AxisTelemetryModbusWordOffset0(15, 7));

        Assert.Equal(316, Smc606RegisterMap.RecipeTargetPosDdsIndex(0));
        Assert.Equal(331, Smc606RegisterMap.RecipeTargetPosDdsIndex(15));
        Assert.Equal(504, Smc606RegisterMap.ConfigPayloadDdsIndex(0));
        Assert.Equal(743, Smc606RegisterMap.ConfigPayloadDdsIndex(239));

        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.AxisTelemetryDdsIndex(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.AxisTelemetryDdsIndex(16, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.AxisTelemetryDdsIndex(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.AxisTelemetryDdsIndex(0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.RecipeTargetPosDdsIndex(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.RecipeTargetPosDdsIndex(16));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.ConfigPayloadDdsIndex(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Smc606RegisterMap.ConfigPayloadDdsIndex(240));
    }

    [Fact]
    public void RegionsAndFields_HaveZeroOverlapAndBracketAxisTelemetryWithTornFrameSeqs()
    {
        Assert.Equal(0x50423630, Smc606RegisterMap.MagicHeaderValue);
        Assert.Equal(1, Smc606RegisterMap.MapSchemaVersion);
        Assert.Equal(0, Smc606RegisterMap.DdsMagicHeader);
        Assert.Equal(13, Smc606RegisterMap.DdsTelemetryFrameSeqHead);
        Assert.Equal(64, Smc606RegisterMap.AxisTelemetryStartDds);
        Assert.Equal(191, Smc606RegisterMap.AxisTelemetrySlotsEndDds);
        Assert.Equal(192, Smc606RegisterMap.DdsTelemetryFrameSeqTail);
        Assert.Equal(316, Smc606RegisterMap.DdsRecipeTargetPosUmBase);
        Assert.Equal(459, Smc606RegisterMap.DdsRecipeCommitCmdSeq);
        Assert.Equal(504, Smc606RegisterMap.DdsConfigPayloadDintsBase);
        Assert.Equal(744, Smc606RegisterMap.DdsConfigCommitCmdSeq);
        Assert.Equal(753, Smc606RegisterMap.DdsConfigReadbackActiveRevision);
        Assert.Equal(755, Smc606RegisterMap.DdsConfigReadbackSyncState);

        Assert.True(Smc606RegisterMap.DdsTelemetryFrameSeqHead < Smc606RegisterMap.AxisTelemetryStartDds);
        Assert.Equal(Smc606RegisterMap.AxisTelemetrySlotsEndDds + 1, Smc606RegisterMap.DdsTelemetryFrameSeqTail);

        Assert.Equal(4, Smc606RegisterMap.Regions.Count);
        var regionOwned = new Dictionary<int, string>();
        foreach (var r in Smc606RegisterMap.Regions)
        {
            Assert.True(r.StartDds >= Smc606RegisterMap.DdsMinIndex);
            Assert.True(r.EndDds <= Smc606RegisterMap.DdsMaxIndex);
            Assert.True(r.StartDds <= r.EndDds);
            for (int d = r.StartDds; d <= r.EndDds; d++)
            {
                Assert.True(regionOwned.TryAdd(d, r.Name), $"Region overlap at DDS[{d}] ({r.Name}).");
            }
        }

        var fieldOwned = new Dictionary<int, string>();
        foreach (var f in Smc606RegisterMap.Fields)
        {
            Assert.True(f.Count >= 1);
            for (int d = f.StartDds; d < f.StartDds + f.Count; d++)
            {
                Assert.True(regionOwned.TryGetValue(d, out string? owner) && owner == f.Region,
                    $"Field {f.Region}.{f.Name} at DDS[{d}] outside declared region.");
                Assert.True(fieldOwned.TryAdd(d, $"{f.Region}.{f.Name}"),
                    $"Field overlap at DDS[{d}] ({f.Region}.{f.Name}).");
            }
        }
    }

    [Fact]
    public void HandshakeBitmasksAndCanonicalCodes_MatchControlArchitectureContract()
    {
        Assert.Equal(1u << 0, Smc606RegisterMap.HandshakeBits.ReadyToLoad);
        Assert.Equal(1u << 1, Smc606RegisterMap.HandshakeBits.PartSeated);
        Assert.Equal(1u << 2, Smc606RegisterMap.HandshakeBits.AtPinchPoint);
        Assert.Equal(1u << 3, Smc606RegisterMap.HandshakeBits.AtBdcWaitGrip);
        Assert.Equal(1u << 8, Smc606RegisterMap.HandshakeBits.RobotPermitApproach);
        Assert.Equal(1u << 9, Smc606RegisterMap.HandshakeBits.RobotReadyToBend);
        Assert.Equal(1u << 10, Smc606RegisterMap.HandshakeBits.RobotHoldingPart);

        Assert.Equal((int)PedalState.Unknown, Smc606RegisterMap.PedalCode.Unknown);
        Assert.Equal((int)PedalState.Released, Smc606RegisterMap.PedalCode.Released);
        Assert.Equal((int)PedalState.ReadyMid, Smc606RegisterMap.PedalCode.ReadyMid);
        Assert.Equal((int)PedalState.DownBend, Smc606RegisterMap.PedalCode.DownBend);
        Assert.Equal((int)PedalState.EmergencyStop, Smc606RegisterMap.PedalCode.EmergencyStop);

        Assert.Equal(0, Smc606RegisterMap.TriggerMode.OperatorPedal);
        Assert.Equal(1, Smc606RegisterMap.TriggerMode.RobotAutoCell);
        Assert.Equal(0, Smc606RegisterMap.CyclePhase.Idle);
        Assert.Equal(8, Smc606RegisterMap.CyclePhase.FaultStopped);
        Assert.Equal(0, Smc606RegisterMap.HostCmd.None);
    }

    [Fact]
    public void SchemaFingerprintCrc32_MatchesAcrossJsonGeneratedCSharpAndGeneratedSt()
    {
        string root = FindWorkspaceRoot();
        string jsonPath = Path.Combine(root, "docs", "contracts", "smc606_register_map.json");
        string stPath = Path.Combine(root, "repo-hardware", "plc-smc606-iec", "gvl", "GVL_Smc606RegisterMap.g.st");

        Assert.True(File.Exists(jsonPath), $"Missing register map JSON: {jsonPath}");
        Assert.True(File.Exists(stPath), $"Missing generated GVL ST: {stPath}");

        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath, Encoding.UTF8));
        Assert.False(doc.RootElement.GetProperty("hardware_authorized").GetBoolean());
        uint jsonCrc = doc.RootElement.GetProperty("schema_fingerprint_crc32").GetUInt32();
        string jsonCrcHex = doc.RootElement.GetProperty("schema_fingerprint_crc32_hex").GetString()!;

        Assert.NotEqual(0u, jsonCrc);
        Assert.Equal($"0x{jsonCrc:X8}", jsonCrcHex);
        Assert.Equal(Smc606RegisterMap.SchemaFingerprintCrc32, jsonCrc);
        Assert.Equal(Smc606RegisterMap.MapCrc32, jsonCrc);

        string stText = File.ReadAllText(stPath, Encoding.UTF8);
        Match mMap = Regex.Match(stText, @"MAP_SCHEMA_CRC32\s*:\s*UDINT\s*:=\s*16#([0-9A-Fa-f]{8})\s*;");
        Match mFp = Regex.Match(stText, @"SCHEMA_FINGERPRINT_CRC32\s*:\s*UDINT\s*:=\s*16#([0-9A-Fa-f]{8})\s*;");
        Assert.True(mMap.Success, "MAP_SCHEMA_CRC32 missing in GVL_Smc606RegisterMap.g.st");
        Assert.True(mFp.Success, "SCHEMA_FINGERPRINT_CRC32 missing in GVL_Smc606RegisterMap.g.st");

        uint stMapCrc = Convert.ToUInt32(mMap.Groups[1].Value, 16);
        uint stFpCrc = Convert.ToUInt32(mFp.Groups[1].Value, 16);
        Assert.Equal(jsonCrc, stMapCrc);
        Assert.Equal(jsonCrc, stFpCrc);

        var csFieldByName = Smc606RegisterMap.Fields.ToDictionary(f => f.Name, StringComparer.Ordinal);
        int jsonFieldCount = 0;
        foreach (JsonElement reg in doc.RootElement.GetProperty("regions").EnumerateArray())
        {
            string regName = reg.GetProperty("name").GetString()!;
            foreach (JsonElement fld in reg.GetProperty("fields").EnumerateArray())
            {
                jsonFieldCount++;
                string name = fld.GetProperty("name").GetString()!;
                int dds = fld.GetProperty("dds").GetInt32();
                int count = fld.GetProperty("count").GetInt32();
                string stName = fld.GetProperty("st").GetString()!;
                Assert.True(csFieldByName.TryGetValue(name, out RegisterFieldSpec csFld), $"Missing CS field {name}");
                Assert.Equal(regName, csFld.Region);
                Assert.Equal(dds, csFld.StartDds);
                Assert.Equal(count, csFld.Count);
                Assert.Contains($"{stName} : DINT := {dds};", stText);
            }
        }
        Assert.Equal(jsonFieldCount, Smc606RegisterMap.Fields.Count);
    }

    private static string FindWorkspaceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "docs", "contracts", "smc606_register_map.json"))
                || File.Exists(Path.Combine(dir.FullName, "scripts", "gate_phase2.py")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate pressbrake workspace root.");
    }
}
