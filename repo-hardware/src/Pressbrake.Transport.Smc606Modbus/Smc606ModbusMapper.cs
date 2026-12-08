using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;
using static Pressbrake.Contracts.Transport.Smc606RegisterMap;

namespace Pressbrake.Transport.Smc606Modbus;

internal static class Smc606ModbusMapper
{
    public static TelemetryFrame MapTelemetryFrame(
        Smc606AtomicSnapshot snap, long receiveMonoMs, MachineProfileKind profile, bool hardwareAuthorized)
    {
        int[] hdr = snap.SystemHeaderDints;
        int[] ax = snap.AxisTelemetryDints;
        uint safe = unchecked((uint)hdr[DdsSafetyFlags]);
        uint hs = unchecked((uint)hdr[DdsAutomationHandshakeBits]);
        uint faultMask = unchecked((uint)hdr[DdsActiveFaultBitmask]);
        string quality = hardwareAuthorized ? "VALID_LIVE" : "VALID_SIM";

        var axes = new AxisFeedbackDto[SlotCount];
        for (int s = 0; s < SlotCount; s++)
        {
            int b = s * AxisTelemetryStrideDints;
            uint slotFlags = unchecked((uint)ax[b + AxisOffsetSlotFlags]);
            bool mapped = (slotFlags & (SlotFlags.Enabled | SlotFlags.Mapped)) != 0
                && !(profile == MachineProfileKind.SingleY && s == SlotIndexY2);
            axes[s] = mapped
                ? new AxisFeedbackDto(CanonicalSlotIds[s], ax[b + AxisOffsetCmdPosUm] / 1000.0, ax[b + AxisOffsetActPosUm] / 1000.0, quality)
                : new AxisFeedbackDto(CanonicalSlotIds[s], null, null, "UNMAPPED");
        }

        var handshake = new AutomationHandshakeDto(
            ReadyToLoad: (hs & HandshakeBits.ReadyToLoad) != 0,
            PartSeatedOnFingers: (hs & HandshakeBits.PartSeated) != 0,
            AtPinchPointClamped: (hs & HandshakeBits.AtPinchPoint) != 0,
            AtBdcWaitRobotGrip: (hs & HandshakeBits.AtBdcWaitGrip) != 0,
            RobotPermitMotion: (hs & HandshakeBits.RobotPermitApproach) != 0);

        return new TelemetryFrame(
            BootCounter: hdr[DdsBootCounter],
            Sequence: snap.FrameSequence,
            SourceMonoMs: hdr[DdsPlcMonoMs],
            ReceiveMonoMs: receiveMonoMs,
            ClockQuality: quality,
            CyclePhase: MapCyclePhase(hdr[DdsCyclePhaseCode]),
            StoppedEvidence: (safe & SafetyFlags.StoppedEvidence) != 0,
            Axes: axes,
            SubPhase: MapSubPhase(hdr[DdsSubPhaseCode]),
            TriggerMode: hdr[DdsTriggerModeCode] == TriggerMode.RobotAutoCell
                ? TriggerModeKind.RobotAutoCell : TriggerModeKind.OperatorPedal,
            Pedal: MapPedal(hdr[DdsPedalStateCode]),
            SafetyStoLatched: (safe & SafetyFlags.SafetyStoLatched) != 0,
            Y1Y2SkewMm: hdr[DdsY1Y2SkewNm] / 1_000_000.0,
            AutomationHandshake: handshake,
            ActiveFaultCodes: DecodeFaultCodes(faultMask));
    }

    public static string? MapHostCmdResult(int code) => code switch
    {
        HostCmdResult.Ok => null,
        HostCmdResult.UnknownCommand => "SMC606_UNKNOWN_OPERATION",
        HostCmdResult.InvalidParameters => "SMC606_INVALID_PARAMETERS",
        HostCmdResult.StoLatched => "SMC606_STO_LATCHED",
        HostCmdResult.AxesNotHomed => "SMC606_AXES_NOT_HOMED",
        HostCmdResult.AxisMoving => "SMC606_AXIS_MOVING",
        HostCmdResult.CycleBusy => "SMC606_CYCLE_BUSY",
        HostCmdResult.IndependentYJogForbidden => "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN",
        HostCmdResult.ResetPreconditionFailed => "SMC606_RESET_PRECONDITION_FAILED",
        HostCmdResult.ConfigCrcMismatch => "SMC606_CFG_CRC32_MISMATCH",
        HostCmdResult.RecipeCrcMismatch => "SMC606_RECIPE_CRC32_MISMATCH",
        HostCmdResult.ConfigLengthInvalid => "SMC606_CFG_LEN_INVALID",
        _ => $"SMC606_CMD_ERROR_{code}"
    };

    public static int[] PackStepRecipe(Smc606StepRecipeDto r)
    {
        int[] block = new int[32];
        block[0] = checked((int)r.RecipeSeqId);
        block[1] = unchecked((int)r.ExpectedCrc32);
        block[2] = (int)r.TriggerMode;
        block[3] = r.MuteYUm;
        block[4] = r.PinchPointYUm;
        block[5] = r.PinchPauseEnable ? 1 : 0;
        block[6] = r.BackgaugeRetractXUm;
        block[7] = r.PressSpeedUmS;
        block[8] = r.DwellMs;
        block[9] = r.DecompDistUm;
        block[10] = r.DecompSpeedUmS;
        block[11] = r.ReturnYUm;
        block[12] = r.TorqueLimitPermille;
        block[13] = r.SheetThicknessUm;
        block[14] = r.DieVOpeningUm;
        block[15] = 0;
        for (int i = 0; i < SlotCount; i++) block[16 + i] = r.SlotTargetPosUm[i];
        return block;
    }

    public static int[]? TryBuildFallbackStartCycleRecipe(JsonElement? root, int seqId)
    {
        if (root is not { } r || !TryGetFinite(r, "targetDepthMm", out double targetY)) return null;
        double returnY = TryGetFinite(r, "returnMm", out double ry) ? ry : Math.Max(targetY + 20.0, 200.0);
        double xMm = TryGetFinite(r, "backgaugeXMm", out double xv) ? xv : 100.0;
        double rMm = TryGetFinite(r, "backgaugeRMm", out double rv) ? rv : 20.0;
        double z1Mm = TryGetFinite(r, "z1Mm", out double z1v) ? z1v : 300.0;
        double z2Mm = TryGetFinite(r, "z2Mm", out double z2v) ? z2v : 2100.0;
        int yUm = MmToUm(targetY);
        int[] block = new int[32];
        block[0] = seqId; block[2] = TriggerMode.OperatorPedal;
        block[3] = yUm + 12_000; block[4] = yUm + 4_000; block[7] = 10_000; block[8] = 20;
        block[9] = 600; block[10] = 4_000; block[11] = MmToUm(returnY); block[12] = 1000; block[13] = 3_000; block[14] = 24_000;
        block[16] = yUm; block[17] = yUm; block[18] = MmToUm(xMm); block[19] = MmToUm(rMm); block[20] = MmToUm(z1Mm); block[21] = MmToUm(z2Mm);
        int[] noCrc = new int[31]; noCrc[0] = block[0]; Array.Copy(block, 2, noCrc, 1, 30);
        block[1] = unchecked((int)DintRegisterCodec.ComputeDintCrc32(noCrc));
        return block;
    }

    public static bool TryParsePedalCode(JsonElement? root, out int code)
    {
        code = PedalCode.Unknown;
        if (root is not { } r || !r.TryGetProperty("pedal", out var el) || el.ValueKind != JsonValueKind.String) return false;
        code = el.GetString() switch
        {
            "Released" => PedalCode.Released, "ReadyMid" => PedalCode.ReadyMid,
            "DownBend" => PedalCode.DownBend, "EmergencyStop" => PedalCode.EmergencyStop,
            _ => PedalCode.Unknown
        };
        return code != PedalCode.Unknown;
    }

    public static bool TryParseRobotBits(JsonElement? root, out uint bits)
    {
        bits = 0u;
        if (root is not { } r) return false;
        if (ReadBool(r, "partSeated")) bits |= HandshakeBits.PartSeated;
        if (ReadBool(r, "permitApproach")) bits |= HandshakeBits.RobotPermitApproach;
        if (ReadBool(r, "readyToBend")) bits |= HandshakeBits.RobotReadyToBend;
        if (ReadBool(r, "holdingPart")) bits |= HandshakeBits.RobotHoldingPart;
        return true;
    }

    public static bool TryParseJog(JsonElement? root, out int slotIndex, out int targetUm, out string? errorCode)
    {
        slotIndex = 0; targetUm = 0; errorCode = null;
        if (root is not { } r || !r.TryGetProperty("axis", out var axEl) || axEl.ValueKind != JsonValueKind.String
            || !TryGetFinite(r, "targetMm", out double targetMm))
        { errorCode = "SMC606_INVALID_PARAMETERS"; return false; }

        string axis = axEl.GetString()!;
        if (axis is "Y1" or "Y2") { errorCode = "SMC606_INDEPENDENT_Y_JOG_FORBIDDEN"; return false; }
        targetUm = MmToUm(targetMm);
        if (axis is "Y" or "Y_GROUP") { slotIndex = -1; return true; }
        if (!TryGetSlotIndex(axis, out slotIndex) || slotIndex < 2) { errorCode = "SMC606_INVALID_PARAMETERS"; return false; }
        return true;
    }

    private static string MapCyclePhase(int code) => code switch
    {
        CyclePhase.Idle => "Idle", CyclePhase.Preparing => "Preparing", CyclePhase.Positioning => "Positioning",
        CyclePhase.Bending => "Bending", CyclePhase.Returning => "Returning", CyclePhase.Completed => "Completed",
        CyclePhase.StopRequested => "StopRequested", CyclePhase.Stopped => "Stopped", CyclePhase.FaultStopped => "FaultStopped",
        _ => "Unknown"
    };

    private static string? MapSubPhase(int code) => code switch
    {
        SubPhase.None => null, SubPhase.WaitLoadAndTrigger => "WaitLoadAndTrigger", SubPhase.FastApproach => "FastApproach",
        SubPhase.MuteTransition => "MuteTransition", SubPhase.PinchPointClamp => "PinchPointClamp",
        SubPhase.BendingPress => "BendingPress", SubPhase.Dwell => "Dwell", SubPhase.AngleCheckReHit => "AngleCheckReHit",
        SubPhase.WaitUnloadHold => "WaitUnloadHold", SubPhase.Decompression => "Decompression", SubPhase.FastReturn => "FastReturn",
        SubPhase.Homing => "Homing", SubPhase.Jogging => "Jogging",
        _ => null
    };

    private static string MapPedal(int code) => code switch
    {
        PedalCode.Released => "Released", PedalCode.ReadyMid => "ReadyMid",
        PedalCode.DownBend => "DownBend", PedalCode.EmergencyStop => "EmergencyStop",
        _ => "Unknown"
    };

    private static string[] DecodeFaultCodes(uint mask)
    {
        if (mask == 0u) return [];
        var list = new List<string>(6);
        if ((mask & FaultBits.SafetySto) != 0) list.Add("SMC606_SAFETY_STO");
        if ((mask & FaultBits.Y1Y2SkewFault) != 0) list.Add("SMC606_Y1_Y2_SKEW_FAULT");
        if ((mask & FaultBits.BeltSlipFault) != 0) list.Add("SMC606_BELT_SLIP");
        if ((mask & FaultBits.AopdViolation) != 0) list.Add("SMC606_AOPD_VIOLATION");
        if ((mask & FaultBits.PedalEmergencyStop) != 0) list.Add("SMC606_PEDAL_EMERGENCY_STOP");
        if ((mask & FaultBits.GuardDoorFault) != 0) list.Add("SMC606_GUARD_DOOR_FAULT");
        if ((mask & FaultBits.HeartbeatTimeout) != 0) list.Add("SMC606_HEARTBEAT_TIMEOUT");
        if ((mask & FaultBits.HardLimitTripped) != 0) list.Add("SMC606_HARD_LIMIT_TRIPPED");
        if ((mask & FaultBits.DriveAlarm) != 0) list.Add("SMC606_DRIVE_ALARM");
        if ((mask & FaultBits.ThermalI2tFault) != 0) list.Add("SMC606_THERMAL_I2T_FAULT");
        if ((mask & FaultBits.ConfigCrcFault) != 0) list.Add("SMC606_CFG_CRC32_MISMATCH");
        if ((mask & FaultBits.RecipeCrcFault) != 0) list.Add("SMC606_RECIPE_CRC32_MISMATCH");
        return [.. list];
    }

    private static bool TryGetFinite(JsonElement obj, string name, out double value)
    {
        value = 0.0;
        return obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number
            && el.TryGetDouble(out value) && double.IsFinite(value);
    }

    private static bool ReadBool(JsonElement obj, string name)
        => obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.True;

    private static int MmToUm(double mm)
        => (int)Math.Clamp(Math.Round(mm * 1000.0, MidpointRounding.AwayFromZero), int.MinValue, int.MaxValue);
}
