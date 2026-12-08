(* 16-Slot Axis Wrapper — 2-Step Servo Enable, Anti-Drop Brake & Anti-184 MC_Stop *)
(* PLAYBOOK RULES #2 & #5:                                                       *)
(*  1. Two-step servo enable: Axis_SetServOn (HW SRVON) + MC_Power (SoftMotion)  *)
(*  2. Unconditional top-level fbStop(...) outside all IF/CASE blocks            *)

FUNCTION_BLOCK FB_AxisSlotWrapper
VAR_INPUT
    pAxis               : POINTER TO AXIS_REF_SM3;
    stCfg               : ST_SlotConfig;
    bEnableServo        : BOOL := FALSE;
    bStopReq            : BOOL := FALSE;
    bResetReq           : BOOL := FALSE;
    lrStopDec           : LREAL := 500000.0;
    lrStopJerk          : LREAL := 2000000.0;
END_VAR
VAR_OUTPUT
    bValidPointer       : BOOL := FALSE;
    bPowerReady         : BOOL := FALSE;
    bBrakeReleased      : BOOL := FALSE;
    bStopped            : BOOL := TRUE;
    bBusy               : BOOL := FALSE;
    bError              : BOOL := FALSE;
    diErrorId           : DINT := 0;
    diAxisStateCode     : DINT := 0;
    lrActPosMm          : LREAL := 0.0;
    lrActVelMmS         : LREAL := 0.0;
END_VAR
VAR
    fbPower             : MC_Power;
    fbStop              : MC_Stop;
    fbReset             : MC_Reset;
    fbVirtualReset      : LT_ResetVirtualAxis;
    fbStatus            : MC_ReadStatus;
    tonBrakeRelease     : TON;
    tonBrakeEngage      : TON;
    tonVirtualReset     : TON;
    bStopExec           : BOOL := FALSE;
    bHwServoOn          : BOOL := FALSE;
    bPowerEnableReq     : BOOL := FALSE;
    bClearWarnErr       : BOOL := FALSE;
    bServOnErr          : BOOL := FALSE;
END_VAR

(* Guard null AXIS_REF_SM3 pointer before any dereference pAxis^ *)
bValidPointer := (pAxis <> 0);
IF NOT bValidPointer THEN
    bPowerReady := FALSE;
    bBrakeReleased := FALSE;
    bStopped := TRUE;
    bBusy := FALSE;
    bError := FALSE;
    diErrorId := 0;
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_DISABLED;
    RETURN;
END_IF

(* 1. Anti-drop brake sequence & 2-step servo enable *)
IF bEnableServo AND stCfg.bEnabled AND (NOT bStopReq) THEN
    bHwServoOn := TRUE;
    bPowerEnableReq := TRUE;
    tonBrakeEngage(IN := FALSE, PT := stCfg.tBrakeEngageDelay);
ELSE
    (* Drop brake first on vertical axes; hold motor torque during engage delay *)
    bBrakeReleased := FALSE;
    IF stCfg.bHasVerticalBrake AND fbPower.Status THEN
        tonBrakeEngage(IN := TRUE, PT := stCfg.tBrakeEngageDelay);
        IF tonBrakeEngage.Q THEN
            bPowerEnableReq := FALSE;
            bHwServoOn := FALSE;
        END_IF
    ELSE
        tonBrakeEngage(IN := FALSE, PT := stCfg.tBrakeEngageDelay);
        bPowerEnableReq := FALSE;
        bHwServoOn := FALSE;
    END_IF
END_IF

IF stCfg.bIsDb25Axis AND (stCfg.siDb25AxisNum >= 0) AND (stCfg.siDb25AxisNum <= 5) THEN
    Axis_SetServOn(AxisNum := stCfg.siDb25AxisNum, Enable := bHwServoOn, bError => bServOnErr);
    Axis_ClearWarning(AxisNum := stCfg.siDb25AxisNum, Enable := bResetReq, bError => bClearWarnErr);
END_IF

(* 2. SoftMotion MC_Power & status monitoring *)
fbPower(
    Axis := pAxis^,
    Enable := bPowerEnableReq,
    bRegulatorOn := bPowerEnableReq,
    bDriveStart := bPowerEnableReq);

fbStatus(Axis := pAxis^, Enable := TRUE);

(* Release vertical holding brake only after servo regulator holds torque *)
tonBrakeRelease(
    IN := bEnableServo AND fbPower.Status AND (NOT bStopReq),
    PT := stCfg.tBrakeReleaseDelay);

IF stCfg.bHasVerticalBrake THEN
    bBrakeReleased := tonBrakeRelease.Q;
    bPowerReady := fbPower.Status AND bBrakeReleased;
ELSE
    bBrakeReleased := fbPower.Status;
    bPowerReady := fbPower.Status;
END_IF

(* 3. Fault reset chain: MC_Reset + delayed LT_ResetVirtualAxis *)
fbReset(Axis := pAxis^, Execute := bResetReq);
tonVirtualReset(IN := bResetReq AND fbStatus.ErrorStop, PT := T#200MS);
fbVirtualReset(Axis := pAxis^, Execute := tonVirtualReset.Q);

(* 4. Anti-184 latch management: arm on bStopReq, release Execute := FALSE on Done *)
IF bStopReq THEN
    bStopExec := TRUE;
ELSIF fbStop.Done OR fbStop.Error OR fbStop.CommandAborted THEN
    bStopExec := FALSE;
END_IF

(* MANDATORY PLAYBOOK RULE #5: Top-level unconditional fbStop(...) at depth 0 *)
fbStop(
    Axis := pAxis^,
    Execute := bStopExec,
    Deceleration := lrStopDec,
    Jerk := lrStopJerk);

(* 5. Map PLCopen status to canonical AxisStateCode & outputs *)
lrActPosMm := pAxis^.fActPosition;
lrActVelMmS := pAxis^.fActVelocity;
bError := fbStatus.ErrorStop OR fbStatus.Error OR fbPower.Error OR fbStop.Error OR bServOnErr;
bBusy := fbStop.Busy OR fbReset.Busy OR fbVirtualReset.Busy;
bStopped := fbStatus.Standstill OR fbStatus.Disabled OR fbStatus.ErrorStop OR fbStop.Done;

IF fbStop.Error THEN
    diErrorId := TO_DINT(fbStop.ErrorID);
ELSIF fbPower.Error THEN
    diErrorId := TO_DINT(fbPower.ErrorID);
ELSIF fbStatus.Error THEN
    diErrorId := TO_DINT(fbStatus.ErrorID);
ELSIF bServOnErr THEN
    diErrorId := 9901;
ELSE
    diErrorId := 0;
END_IF

IF fbStatus.ErrorStop THEN
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_ERROR_STOP;
ELSIF fbStatus.Stopping THEN
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_STOPPING;
ELSIF fbStatus.Homing THEN
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_HOMING;
ELSIF fbStatus.SynchronizedMotion THEN
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_SYNCHRONIZED_MOTION;
ELSIF fbStatus.DiscreteMotion OR fbStatus.ContinuousMotion THEN
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_DISCRETE_MOTION;
ELSIF fbStatus.Standstill THEN
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_STANDSTILL;
ELSE
    diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_DISABLED;
END_IF
END_FUNCTION_BLOCK
