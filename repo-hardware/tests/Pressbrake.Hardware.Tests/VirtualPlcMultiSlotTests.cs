using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;
using static Pressbrake.Contracts.Transport.Smc606RegisterMap;

namespace Pressbrake.Hardware.Tests;

public sealed class VirtualPlcMultiSlotTests
{
    private static int[] BuildMultiSlotRecipe(int seqId, int[] slotTargetsUm)
    {
        int[] block = new int[32];
        block[0] = seqId;
        block[2] = TriggerMode.OperatorPedal;
        block[3] = 160_000;
        block[4] = 152_000;
        block[7] = 20_000;
        block[8] = 10;
        block[9] = 600;
        block[10] = 8_000;
        block[11] = 200_000;
        block[12] = 1000;
        block[13] = 3_000;
        block[14] = 24_000;
        for (int s = 0; s < Math.Min(SlotCount, slotTargetsUm.Length); s++)
            block[16 + s] = slotTargetsUm[s];

        int[] noCrc = new int[31];
        noCrc[0] = block[0];
        Array.Copy(block, 2, noCrc, 1, 30);
        block[1] = unchecked((int)DintRegisterCodec.ComputeDintCrc32(noCrc));
        return block;
    }

    [Fact]
    public void VariantConfig_ValidatesTopologyBitMasks_AndRejectsInvalidCombinations()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VirtualPlcVariantConfig(0x1_0001u, true));
        Assert.Throws<ArgumentException>(() => new VirtualPlcVariantConfig(0x000Eu, true));
        Assert.Throws<ArgumentException>(() => new VirtualPlcVariantConfig(0x000Du, dualScrewMode: true));
        Assert.Throws<ArgumentException>(() => new VirtualPlcVariantConfig(0x000Fu, dualScrewMode: false));

        var singleFromProf = VirtualPlcVariantConfig.FromProfile(MachineProfileKind.SingleY);
        Assert.False(singleFromProf.DualScrewMode);
        Assert.True(singleFromProf.IsSlotEnabled(SlotIndexY1));
        Assert.False(singleFromProf.IsSlotEnabled(SlotIndexY2));
    }

    [Theory]
    [InlineData("3axis", VirtualPlcVariantConfig.Mask3AxisSingleY, false, 3)]
    [InlineData("5axis", VirtualPlcVariantConfig.Mask5Axis, true, 5)]
    [InlineData("7axis", VirtualPlcVariantConfig.DefaultEnabledSlotsMask, true, 7)]
    [InlineData("8axis", VirtualPlcVariantConfig.Mask8Axis, true, 9)]
    [InlineData("12axis", VirtualPlcVariantConfig.Mask12Axis, true, 12)]
    public async Task MultiSlotVariants_ExposeExactSlotFlagsAndMappedTelemetry(
        string variantName, uint mask, bool dualScrew, int expectedMappedCount)
    {
        Assert.False(string.IsNullOrWhiteSpace(variantName));
        var cfg = new VirtualPlcVariantConfig(mask, dualScrewMode: dualScrew);
        await using var twin = VirtualPlcModbusTwin.StartLoopback(variantConfig: cfg);
        var profile = dualScrew ? MachineProfileKind.DualY1Y2 : MachineProfileKind.SingleY;
        await using var transport = new Smc606ModbusTransport(
            new Smc606ModbusOptions(twin.EndPoint, MachineId: $"PB-{variantName}", Profile: profile));

        TelemetryFrame frame = await transport.ReadTelemetryAsync(CancellationToken.None);
        Assert.Equal(SlotCount, frame.Axes.Count);

        int mappedCount = 0;
        for (int s = 0; s < SlotCount; s++)
        {
            var ax = frame.Axes[s];
            Assert.Equal(CanonicalSlotIds[s], ax.AxisId);
            if (cfg.IsSlotEnabled(s))
            {
                mappedCount++;
                Assert.Equal("VALID_SIM", ax.Quality);
                Assert.NotNull(ax.CommandMm);
                Assert.NotNull(ax.EncoderMm);
            }
            else
            {
                Assert.Equal("UNMAPPED", ax.Quality);
                Assert.Null(ax.CommandMm);
                Assert.Null(ax.EncoderMm);
            }
        }

        Assert.Equal(expectedMappedCount, mappedCount);
        uint safetyFlags = unchecked((uint)twin.Engine.ReadDdsRange(DdsSafetyFlags, 1)[0]);
        Assert.Equal(dualScrew, (safetyFlags & SafetyFlags.DualScrewMode) != 0u);
    }

    [Fact]
    public async Task SingleScrew3Axis_And12Axis_ExecuteCycleAndMoveOnlyEnabledSlots()
    {
        // 1. 3-axis SingleScrewY: Y2 remains unmapped and untouched during Y group jog and cycle
        var cfg3 = VirtualPlcVariantConfig.Preset3AxisSingleY;
        await using (var twin3 = VirtualPlcModbusTwin.StartLoopback(variantConfig: cfg3))
        await using (var client3 = new ModbusTcpClient(new ModbusTcpClientOptions(twin3.EndPoint)))
        {
            await client3.ConnectAsync();
            await client3.WriteDintsAsync(DdsHostCmdCode, new[] { HostCmd.JogAxis, 1, -1, 185_000 });
            int[] y1 = await client3.ReadDintsAsync(AxisTelemetryDdsIndex(SlotIndexY1, AxisOffsetActPosUm), 1);
            int[] y2Flags = await client3.ReadDintsAsync(AxisTelemetryDdsIndex(SlotIndexY2, AxisOffsetSlotFlags), 1);
            Assert.Equal(185_000, y1[0]);
            Assert.Equal(0, y2Flags[0]);

            // Jogging disabled slot Z1 is rejected fail-closed
            await client3.WriteDintsAsync(DdsHostCmdCode, new[] { HostCmd.JogAxis, 2, SlotIndexZ1, 400_000 });
            Assert.Equal(HostCmdResult.InvalidParameters, (await client3.ReadDintsAsync(DdsHostCmdResultCode, 1))[0]);
        }

        // 2. 12-axis DualScrewY1Y2: slots X2, R2, SF1, SF2, Y3 move to recipe targets; Y4..AUX3 stay unmapped
        var cfg12 = VirtualPlcVariantConfig.Preset12Axis;
        await using var twin12 = VirtualPlcModbusTwin.StartLoopback(variantConfig: cfg12);
        await using var client12 = new ModbusTcpClient(new ModbusTcpClientOptions(twin12.EndPoint));
        await client12.ConnectAsync();

        int[] targets = new int[SlotCount];
        targets[SlotIndexY1] = 148_000;
        targets[SlotIndexY2] = 148_000;
        targets[SlotIndexX] = 115_000;
        targets[SlotIndexR] = 35_000;
        targets[SlotIndexZ1] = 400_000;
        targets[SlotIndexZ2] = 1_900_000;
        targets[SlotIndexCrown] = 300;
        targets[SlotIndexX2] = 140_000;
        targets[SlotIndexR2] = 45_000;
        targets[SlotIndexSf1] = 30_000;
        targets[SlotIndexSf2] = 30_000;
        targets[SlotIndexY3] = 50_000;
        targets[SlotIndexY4] = 99_000;

        await client12.WriteDintsAsync(DdsRecipeSeqId, BuildMultiSlotRecipe(1, targets));
        await client12.WriteDintsAsync(DdsRecipeCommitCmdSeq, new[] { 1 });
        await client12.WriteDintsAsync(DdsHostCmdCode, new[] { HostCmd.StartCycle, 1, 0, 0 });
        for (int i = 0; i < 400; i++)
        {
            twin12.Engine.StepTick(10);
            if (twin12.Engine.ReadDdsRange(DdsSubPhaseCode, 1)[0] == SubPhase.WaitLoadAndTrigger) break;
        }

        var snap = await client12.ReadAtomicSnapshotAsync();
        Assert.Equal(SubPhase.WaitLoadAndTrigger, snap.SystemHeaderDints[DdsSubPhaseCode]);
        Assert.Equal(140_000, snap.AxisTelemetryDints[SlotIndexX2 * AxisTelemetryStrideDints + AxisOffsetActPosUm]);
        Assert.Equal(45_000, snap.AxisTelemetryDints[SlotIndexR2 * AxisTelemetryStrideDints + AxisOffsetActPosUm]);
        Assert.Equal(30_000, snap.AxisTelemetryDints[SlotIndexSf1 * AxisTelemetryStrideDints + AxisOffsetActPosUm]);
        Assert.Equal(50_000, snap.AxisTelemetryDints[SlotIndexY3 * AxisTelemetryStrideDints + AxisOffsetActPosUm]);
        Assert.Equal(0, snap.AxisTelemetryDints[SlotIndexY4 * AxisTelemetryStrideDints + AxisOffsetSlotFlags]);
        Assert.Equal(0, snap.AxisTelemetryDints[SlotIndexY4 * AxisTelemetryStrideDints + AxisOffsetActPosUm]);
    }
}
