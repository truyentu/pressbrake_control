using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Smc606Modbus;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class VirtualPlcModbusTwinTests
{
    private static int[] BuildRecipeBlock(
        int seqId, int triggerMode, int yTargetUm = 148_000, bool pinchPause = false,
        int retractXUm = 10_000, int dwellMs = 20, int xTargetUm = 120_000)
    {
        int[] block = new int[32];
        block[0] = seqId;
        block[2] = triggerMode;
        block[3] = 160_000; block[4] = 152_000; block[5] = pinchPause ? 1 : 0;
        block[6] = retractXUm; block[7] = 10_000; block[8] = dwellMs;
        block[9] = 600; block[10] = 4_000; block[11] = 200_000;
        block[12] = 1200; block[13] = 3_000; block[14] = 24_000;
        block[16] = yTargetUm; block[17] = yTargetUm; block[18] = xTargetUm;
        block[19] = 25_000; block[20] = 300_000; block[21] = 2_100_000; block[22] = 450;

        int[] noCrc = new int[31];
        noCrc[0] = block[0];
        Array.Copy(block, 2, noCrc, 1, 30);
        block[1] = unchecked((int)DintRegisterCodec.ComputeDintCrc32(noCrc));
        return block;
    }

    private static Task SendHostCmdAsync(ModbusTcpClient client, int cmd, int seq, int p0 = 0, int p1 = 0)
        => client.WriteDintsAsync(Smc606RegisterMap.DdsHostCmdCode, new[] { cmd, seq, p0, p1 });

    private static void TickUntil(VirtualPlcStateEngine engine, Func<int[], bool> predicate, int maxTicks = 2000, int dtMs = 10)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            if (predicate(engine.ReadDdsRange(0, ModbusTcpClient.AtomicHeaderDintCount))) return;
            engine.StepTick(dtMs);
        }
        int[] hdr = engine.ReadDdsRange(0, ModbusTcpClient.AtomicHeaderDintCount);
        Assert.Fail($"Condition not met after {maxTicks} ticks (phase={hdr[5]}, sub={hdr[6]}, faults=0x{hdr[11]:X8}).");
    }

    private static async Task<byte> SendRawFc03AndReadExceptionAsync(IPEndPoint ep, ushort startWord, ushort wordCount)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(ep.Address, ep.Port);
        using var stream = tcp.GetStream();
        byte[] req = new byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(req.AsSpan(0, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(req.AsSpan(4, 2), 6);
        req[6] = 1; req[7] = DintRegisterCodec.FcReadHoldingRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(req.AsSpan(8, 2), startWord);
        BinaryPrimitives.WriteUInt16BigEndian(req.AsSpan(10, 2), wordCount);
        await stream.WriteAsync(req);
        byte[] resp = new byte[9];
        await stream.ReadExactlyAsync(resp);
        Assert.Equal((byte)(DintRegisterCodec.FcReadHoldingRegisters | DintRegisterCodec.ExceptionFlag), resp[7]);
        return resp[8];
    }

    [Fact]
    public async Task Twin_RejectsNonLoopbackBind_AndReturnsException02ForOddOrOutOfRangeWords()
    {
        var ex1 = Assert.Throws<ModbusTcpException>(() => new VirtualPlcModbusTwin(IPAddress.Any, 0));
        Assert.Equal(ModbusTcpException.HardwareNotAuthorized, ex1.ErrorCode);
        var ex2 = Assert.Throws<ModbusTcpException>(() => new VirtualPlcModbusTwin(IPAddress.Parse("192.168.1.3"), 502));
        Assert.Equal(ModbusTcpException.HardwareNotAuthorized, ex2.ErrorCode);

        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        Assert.Equal((byte)0x02, await SendRawFc03AndReadExceptionAsync(twin.EndPoint, 10000, 1)); // odd word count
        Assert.Equal((byte)0x02, await SendRawFc03AndReadExceptionAsync(twin.EndPoint, 10001, 2)); // odd start word
        Assert.Equal((byte)0x02, await SendRawFc03AndReadExceptionAsync(twin.EndPoint, 9998, 2));  // below DDS[0]
        Assert.Equal((byte)0x02, await SendRawFc03AndReadExceptionAsync(twin.EndPoint, 19998, 4)); // past DDS[4999]
    }

    [Fact]
    public async Task OperatorPedalCycle_Executes10Phases_RetractsXAtPinch_PausesOnRelease_AndCompletes()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var client = new ModbusTcpClient(new ModbusTcpClientOptions(twin.EndPoint));
        await client.ConnectAsync();

        int[] recipe = BuildRecipeBlock(seqId: 1, triggerMode: Smc606RegisterMap.TriggerMode.OperatorPedal, retractXUm: 15_000);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeSeqId, recipe);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeCommitCmdSeq, new[] { 1 });

        var snap0 = await client.ReadAtomicSnapshotAsync();
        Assert.Equal(Smc606RegisterMap.HostCmdResult.Ok, snap0.SystemHeaderDints[Smc606RegisterMap.DdsHostCmdResultCode]);

        await SendHostCmdAsync(client, Smc606RegisterMap.HostCmd.StartCycle, seq: 1);
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.WaitLoadAndTrigger);
        var h1Snap = await client.ReadAtomicSnapshotAsync();
        Assert.NotEqual(0u, unchecked((uint)h1Snap.SystemHeaderDints[Smc606RegisterMap.DdsAutomationHandshakeBits])
            & Smc606RegisterMap.HandshakeBits.ReadyToLoad);

        // Press DownBend -> FastApproach, release mid-approach -> Stopped, resume -> full 10-phase completion
        await client.WriteDintsAsync(Smc606RegisterMap.DdsHostSimPedalCode, new[] { Smc606RegisterMap.PedalCode.DownBend });
        twin.Engine.StepTick(10);
        Assert.Equal(Smc606RegisterMap.SubPhase.FastApproach, twin.Engine.ReadDdsRange(Smc606RegisterMap.DdsSubPhaseCode, 1)[0]);

        await client.WriteDintsAsync(Smc606RegisterMap.DdsHostSimPedalCode, new[] { Smc606RegisterMap.PedalCode.Released });
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsCyclePhaseCode] == Smc606RegisterMap.CyclePhase.Stopped);

        await client.WriteDintsAsync(Smc606RegisterMap.DdsHostSimPedalCode, new[] { Smc606RegisterMap.PedalCode.DownBend });
        bool sawDecomp = false, sawCompleted = false;
        int xAtBending = 0;
        for (int i = 0; i < 600; i++)
        {
            twin.Engine.StepTick(10);
            int[] hdr = twin.Engine.ReadDdsRange(0, ModbusTcpClient.AtomicHeaderDintCount);
            if (hdr[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.BendingPress)
                xAtBending = twin.Engine.ReadDdsRange(Smc606RegisterMap.AxisTelemetryDdsIndex(2, Smc606RegisterMap.AxisOffsetActPosUm), 1)[0];
            if (hdr[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.Decompression) sawDecomp = true;
            if (hdr[Smc606RegisterMap.DdsCyclePhaseCode] == Smc606RegisterMap.CyclePhase.Completed) sawCompleted = true;
            if (sawCompleted && hdr[Smc606RegisterMap.DdsCyclePhaseCode] == Smc606RegisterMap.CyclePhase.Idle) break;
        }

        Assert.Equal(135_000, xAtBending);
        Assert.True(sawDecomp);
        Assert.True(sawCompleted);
        var finalSnap = await client.ReadAtomicSnapshotAsync();
        Assert.Equal(Smc606RegisterMap.CyclePhase.Idle, finalSnap.SystemHeaderDints[Smc606RegisterMap.DdsCyclePhaseCode]);
        Assert.Equal(200_000, finalSnap.AxisTelemetryDints[Smc606RegisterMap.AxisOffsetActPosUm]);
    }

    [Fact]
    public async Task RobotAutoCellCycle_EnforcesAllThreeHandshakeGatesH1H2H3()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var client = new ModbusTcpClient(new ModbusTcpClientOptions(twin.EndPoint));
        await client.ConnectAsync();

        int[] recipe = BuildRecipeBlock(seqId: 2, triggerMode: Smc606RegisterMap.TriggerMode.RobotAutoCell, dwellMs: 10);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeSeqId, recipe);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeCommitCmdSeq, new[] { 1 });
        await SendHostCmdAsync(client, Smc606RegisterMap.HostCmd.StartCycle, seq: 1);

        // H1: WaitLoadAndTrigger waits for PartSeated + RobotPermitApproach
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.WaitLoadAndTrigger);
        twin.Engine.StepTick(50);
        Assert.Equal(Smc606RegisterMap.SubPhase.WaitLoadAndTrigger, twin.Engine.ReadDdsRange(Smc606RegisterMap.DdsSubPhaseCode, 1)[0]);

        twin.Faults.SetRobotSignals(partSeated: true, permitApproach: true);
        // H2: Stops at PinchPointClamp with AtPinchPoint bit until RobotReadyToBend=true
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.PinchPointClamp);
        twin.Engine.StepTick(50);
        var h2Snap = await client.ReadAtomicSnapshotAsync();
        Assert.Equal(Smc606RegisterMap.SubPhase.PinchPointClamp, h2Snap.SystemHeaderDints[Smc606RegisterMap.DdsSubPhaseCode]);
        Assert.NotEqual(0u, unchecked((uint)h2Snap.SystemHeaderDints[Smc606RegisterMap.DdsAutomationHandshakeBits])
            & Smc606RegisterMap.HandshakeBits.AtPinchPoint);

        twin.Faults.SetRobotSignals(readyToBend: true);
        // H3: Holds at BDC (WaitUnloadHold) with AtBdcWaitGrip bit until RobotHoldingPart=true
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.WaitUnloadHold);
        twin.Engine.StepTick(50);
        var h3Snap = await client.ReadAtomicSnapshotAsync();
        Assert.Equal(Smc606RegisterMap.SubPhase.WaitUnloadHold, h3Snap.SystemHeaderDints[Smc606RegisterMap.DdsSubPhaseCode]);
        Assert.NotEqual(0u, unchecked((uint)h3Snap.SystemHeaderDints[Smc606RegisterMap.DdsAutomationHandshakeBits])
            & Smc606RegisterMap.HandshakeBits.AtBdcWaitGrip);

        twin.Faults.SetRobotSignals(holdingPart: true);
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsCyclePhaseCode] == Smc606RegisterMap.CyclePhase.Completed);
        twin.Engine.StepTick(10);
        Assert.Equal(Smc606RegisterMap.CyclePhase.Idle, twin.Engine.ReadDdsRange(Smc606RegisterMap.DdsCyclePhaseCode, 1)[0]);
    }

    [Fact]
    public async Task FaultInjector_EnforcesBadCrc_Skew_BeltSlip_AntiPanic_DropReconnect_WarmReboot_AndResetGuards()
    {
        await using var twin = VirtualPlcModbusTwin.StartLoopback();
        await using var client = new ModbusTcpClient(new ModbusTcpClientOptions(twin.EndPoint));
        await client.ConnectAsync();

        // 1. Bad Recipe CRC32 rejected fail-closed
        int[] badRecipe = BuildRecipeBlock(seqId: 3, triggerMode: Smc606RegisterMap.TriggerMode.OperatorPedal);
        badRecipe[1] ^= 0x55;
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeSeqId, badRecipe);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeCommitCmdSeq, new[] { 1 });
        Assert.Equal(Smc606RegisterMap.HostCmdResult.RecipeCrcMismatch,
            (await client.ReadDintsAsync(Smc606RegisterMap.DdsHostCmdResultCode, 1))[0]);

        // 2. Valid Config Staging -> CorruptNextStagedCrc rejects -> Clean commit persists across Warm Reboot
        int[] cfgPayload = [10000, 1, 500, 777];
        uint cfgCrc = DintRegisterCodec.ComputeDintCrc32(cfgPayload);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsConfigRevision, new[] { 5, unchecked((int)cfgCrc), 0, cfgPayload.Length });
        await client.WriteDintsAsync(Smc606RegisterMap.DdsConfigPayloadDintsBase, cfgPayload);
        twin.Faults.CorruptNextStagedCrc = true;
        await client.WriteDintsAsync(Smc606RegisterMap.DdsConfigCommitCmdSeq, new[] { 1 });
        Assert.Equal(Smc606RegisterMap.ConfigSyncState.RejectedCrc,
            (await client.ReadDintsAsync(Smc606RegisterMap.DdsConfigReadbackSyncState, 1))[0]);

        await client.WriteDintsAsync(Smc606RegisterMap.DdsConfigCommitCmdSeq, new[] { 2 });
        int[] rb = await client.ReadDintsAsync(Smc606RegisterMap.DdsConfigReadbackActiveRevision, 3);
        Assert.Equal((5, unchecked((int)cfgCrc), Smc606RegisterMap.ConfigSyncState.RetainVerified), (rb[0], rb[1], rb[2]));

        twin.Faults.SimulateWarmReboot();
        int[] afterBoot = await client.ReadDintsAsync(Smc606RegisterMap.DdsBootCounter, 1);
        int[] rbAfter = await client.ReadDintsAsync(Smc606RegisterMap.DdsConfigReadbackActiveRevision, 3);
        Assert.Equal(2, afterBoot[0]);
        Assert.Equal((5, unchecked((int)cfgCrc), Smc606RegisterMap.ConfigSyncState.RetainVerified), (rbAfter[0], rbAfter[1], rbAfter[2]));

        // 3. Skew trip (> 1.0 mm), BeltSlip (> 1500 um), Anti-Panic EmergencyStop (+ SafetyStoLatched)
        twin.Faults.InjectedSkewNm = 1_250_000;
        twin.Faults.InjectedBeltSlipUm = 1_800;
        twin.Faults.PedalEmergencyStop = true;
        twin.Engine.StepTick(2);
        var fSnap = await client.ReadAtomicSnapshotAsync();
        Assert.Equal(Smc606RegisterMap.CyclePhase.FaultStopped, fSnap.SystemHeaderDints[Smc606RegisterMap.DdsCyclePhaseCode]);
        uint fMask = unchecked((uint)fSnap.SystemHeaderDints[Smc606RegisterMap.DdsActiveFaultBitmask]);
        uint sFlags = unchecked((uint)fSnap.SystemHeaderDints[Smc606RegisterMap.DdsSafetyFlags]);
        Assert.NotEqual(0u, fMask & Smc606RegisterMap.FaultBits.Y1Y2SkewFault);
        Assert.NotEqual(0u, fMask & Smc606RegisterMap.FaultBits.BeltSlipFault);
        Assert.NotEqual(0u, fMask & Smc606RegisterMap.FaultBits.PedalEmergencyStop);
        Assert.NotEqual(0u, sFlags & Smc606RegisterMap.SafetyFlags.SafetyStoLatched);

        // ResetFaults rejected while fault active or pedal not Released
        await SendHostCmdAsync(client, Smc606RegisterMap.HostCmd.ResetFaults, seq: 1);
        Assert.Equal(Smc606RegisterMap.HostCmdResult.ResetPreconditionFailed,
            (await client.ReadDintsAsync(Smc606RegisterMap.DdsHostCmdResultCode, 1))[0]);

        twin.Faults.ResetAll();
        twin.Faults.OverridePedalCode = Smc606RegisterMap.PedalCode.DownBend;
        twin.Engine.StepTick(2);
        await SendHostCmdAsync(client, Smc606RegisterMap.HostCmd.ResetFaults, seq: 2);
        Assert.Equal(Smc606RegisterMap.HostCmdResult.ResetPreconditionFailed,
            (await client.ReadDintsAsync(Smc606RegisterMap.DdsHostCmdResultCode, 1))[0]);

        twin.Faults.OverridePedalCode = Smc606RegisterMap.PedalCode.Released;
        twin.Engine.StepTick(2);
        await SendHostCmdAsync(client, Smc606RegisterMap.HostCmd.ResetFaults, seq: 3);
        Assert.Equal(Smc606RegisterMap.HostCmdResult.Ok,
            (await client.ReadDintsAsync(Smc606RegisterMap.DdsHostCmdResultCode, 1))[0]);
        Assert.Equal(Smc606RegisterMap.CyclePhase.Idle,
            (await client.ReadDintsAsync(Smc606RegisterMap.DdsCyclePhaseCode, 1))[0]);

        // 4. DropNextClientFrame closes socket -> reconnect succeeds; Torn read retry succeeds
        twin.Faults.DropNextClientFrame = true;
        var dropEx = await Assert.ThrowsAsync<ModbusTcpException>(() => client.ReadDintsAsync(0, 1));
        Assert.Equal(ModbusTcpException.Disconnected, dropEx.ErrorCode);
        await client.ConnectAsync();

        twin.Faults.RemainingTornReads = 1;
        var retried = await client.ReadAtomicSnapshotAsync(maxAttempts: 3);
        Assert.Equal(Smc606RegisterMap.MagicHeaderValue, retried.SystemHeaderDints[Smc606RegisterMap.DdsMagicHeader]);

        // 5. AOPD beam blocked during FastApproach trips FaultStopped + AopdViolation
        int[] aopdRecipe = BuildRecipeBlock(seqId: 4, triggerMode: Smc606RegisterMap.TriggerMode.OperatorPedal);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeSeqId, aopdRecipe);
        await client.WriteDintsAsync(Smc606RegisterMap.DdsRecipeCommitCmdSeq, new[] { 2 });
        await SendHostCmdAsync(client, Smc606RegisterMap.HostCmd.StartCycle, seq: 4);
        TickUntil(twin.Engine, h => h[Smc606RegisterMap.DdsSubPhaseCode] == Smc606RegisterMap.SubPhase.WaitLoadAndTrigger);
        twin.Faults.OverridePedalCode = Smc606RegisterMap.PedalCode.DownBend;
        twin.Engine.StepTick(10);
        twin.Faults.AopdBeamBlocked = true;
        twin.Engine.StepTick(2);
        var aopdSnap = await client.ReadAtomicSnapshotAsync();
        Assert.Equal(Smc606RegisterMap.CyclePhase.FaultStopped, aopdSnap.SystemHeaderDints[Smc606RegisterMap.DdsCyclePhaseCode]);
        Assert.NotEqual(0u, unchecked((uint)aopdSnap.SystemHeaderDints[Smc606RegisterMap.DdsActiveFaultBitmask])
            & Smc606RegisterMap.FaultBits.AopdViolation);
    }
}
