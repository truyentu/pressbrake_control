(* POU_06_HardwareCommit — MainTask (2ms, Prio 0) Final Hardware Commit POU *)
(* Playbook Rules #1 & #15: Init Axis_0..5, run 16-slot FB_AxisSlotWrapper,  *)
(* and ALWAYS finish the scan with PD606_IO_Cmd(..., LimtAxisSpeedJump := ..) *)

PROGRAM POU_06_HardwareCommit
VAR
    afbSlots            : ARRAY[0..15] OF FB_AxisSlotWrapper;
    i                   : DINT := 0;
    siCh                : SINT := 0;
    bIoInitErr          : BOOL := FALSE;
    bAllStopped         : BOOL := TRUE;
    bSlotEnable         : BOOL := FALSE;
    bHwResetActive      : BOOL := FALSE;
    bCanCrownSlot       : BOOL := FALSE;
    bCanCrownFault      : BOOL := FALSE;
    bCanCrownReady      : BOOL := FALSE;
    bPdErr              : BOOL := FALSE;
    bPdLimitFlag        : BOOL := FALSE;
    nPdErrId            : UINT := 0;
    udiFlags            : UDINT := 0;
    lrStopDec           : LREAL := 500.0;
    lrStopJerk          : LREAL := 2000.0;
    pAx                 : POINTER TO AXIS_REF_SM3 := 0;
END_VAR

(* 1. One-time hardware pulse/special-IO/limit/ratio initialization for Axis_0..5 *)
IF NOT GVL_PressbrakeRuntime.bHardwareInitDone THEN
    IF GVL_PressbrakeRuntime.apAxisRef[0] = 0 THEN GVL_PressbrakeRuntime.apAxisRef[0] := ADR(Axis_0); END_IF
    IF GVL_PressbrakeRuntime.apAxisRef[1] = 0 THEN GVL_PressbrakeRuntime.apAxisRef[1] := ADR(Axis_1); END_IF
    IF GVL_PressbrakeRuntime.apAxisRef[2] = 0 THEN GVL_PressbrakeRuntime.apAxisRef[2] := ADR(Axis_2); END_IF
    IF GVL_PressbrakeRuntime.apAxisRef[3] = 0 THEN GVL_PressbrakeRuntime.apAxisRef[3] := ADR(Axis_3); END_IF
    IF GVL_PressbrakeRuntime.apAxisRef[4] = 0 THEN GVL_PressbrakeRuntime.apAxisRef[4] := ADR(Axis_4); END_IF
    IF GVL_PressbrakeRuntime.apAxisRef[5] = 0 THEN GVL_PressbrakeRuntime.apAxisRef[5] := ADR(Axis_5); END_IF

    FOR siCh := 0 TO 5 DO
        Axis_SetPulseMode(AxisNum := siCh, PulseMode := 0);
        Axis_SetSpecialIOState(
            AxisNum := siCh, SetElP := 0, SetElN := 0, SetOrg := 0, SetAlrm := 0,
            bError => bIoInitErr);
        IF bIoInitErr THEN
            GVL_PressbrakeRuntime.bPd606Error := TRUE;
            GVL_PressbrakeRuntime.diPd606ErrorId := 9902;
        END_IF
        Axis_SetHardLimit[siCh] := 1;
        Axis_Ratio_Nume[siCh] := 1;
        Axis_Ratio_Denom[siCh] := 1;
    END_FOR

    FOR i := 0 TO (GVL_Smc606RegisterMap.SLOT_COUNT - 1) DO
        pAx := GVL_PressbrakeRuntime.apAxisRef[i];
        IF (pAx <> 0) AND GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled
            AND (GVL_PressbrakeRuntime.astSlotCfg[i].diSoftLimitMaxUm > GVL_PressbrakeRuntime.astSlotCfg[i].diSoftLimitMinUm) THEN
            pAx^.bSWLimitEnable := TRUE;
            pAx^.fSWLimitNegative := DINT_TO_LREAL(GVL_PressbrakeRuntime.astSlotCfg[i].diSoftLimitMinUm) / 1000.0;
            pAx^.fSWLimitPositive := DINT_TO_LREAL(GVL_PressbrakeRuntime.astSlotCfg[i].diSoftLimitMaxUm) / 1000.0;
        END_IF
    END_FOR

    GVL_PressbrakeRuntime.bHardwareInitDone := TRUE;
END_IF

(* 2. Execute 16-slot FB_AxisSlotWrapper array (2-step ServoOn, Brake, Depth-0 MC_Stop) *)
bHwResetActive := (GVL_PressbrakeRuntime.diHwResetPulseMs > 0) AND GVL_PressbrakeRuntime.stSafety.bStoppedEvidence;
bAllStopped := TRUE;
FOR i := 0 TO (GVL_Smc606RegisterMap.SLOT_COUNT - 1) DO
    bSlotEnable := GVL_PressbrakeRuntime.bServoEnableMasterReq
        AND GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled
        AND (NOT GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched);
    lrStopDec := MAX(100.0, GVL_PressbrakeRuntime.astSlotCfg[i].lrEStopDecUmS2 / 1000.0);
    lrStopJerk := MAX(500.0, GVL_PressbrakeRuntime.astSlotCfg[i].lrJerkUmS3 / 1000.0);

    afbSlots[i](
        pAxis := GVL_PressbrakeRuntime.apAxisRef[i],
        stCfg := GVL_PressbrakeRuntime.astSlotCfg[i],
        bEnableServo := bSlotEnable,
        bStopReq := GVL_PressbrakeRuntime.stSafety.bForceStopAll,
        bResetReq := bHwResetActive,
        lrStopDec := lrStopDec,
        lrStopJerk := lrStopJerk);

    GVL_PressbrakeRuntime.astSlotRt[i].bPowerReady := afbSlots[i].bPowerReady;
    GVL_PressbrakeRuntime.astSlotRt[i].bBrakeReleased := afbSlots[i].bBrakeReleased;
    GVL_PressbrakeRuntime.astSlotRt[i].bErrorStop := afbSlots[i].bError;
    GVL_PressbrakeRuntime.astSlotRt[i].diAxisStateCode := afbSlots[i].diAxisStateCode;
    IF afbSlots[i].bError THEN
        GVL_PressbrakeRuntime.astSlotRt[i].diAxisErrorCode := afbSlots[i].diErrorId;
    END_IF

    GVL_PressbrakeRuntime.astSlotRt[i].lrActVelMmS := afbSlots[i].lrActVelMmS;
    GVL_PressbrakeRuntime.astSlotRt[i].diActVelUmS := LREAL_TO_DINT(afbSlots[i].lrActVelMmS * 1000.0);
    GVL_PressbrakeRuntime.astSlotRt[i].bMoving := (NOT afbSlots[i].bStopped) OR afbSlots[i].bBusy;

    pAx := GVL_PressbrakeRuntime.apAxisRef[i];
    IF (pAx <> 0) THEN
        GVL_PressbrakeRuntime.astSlotRt[i].lrCmdPosMm := pAx^.fSetPosition;
        GVL_PressbrakeRuntime.astSlotRt[i].diCmdPosUm := LREAL_TO_DINT(pAx^.fSetPosition * 1000.0);
    END_IF
    IF (NOT GVL_PressbrakeRuntime.astSlotCfg[i].bIsDb25Axis) AND afbSlots[i].bValidPointer THEN
        GVL_PressbrakeRuntime.astSlotRt[i].lrActPosMm := afbSlots[i].lrActPosMm;
        GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm := LREAL_TO_DINT(afbSlots[i].lrActPosMm * 1000.0);
        GVL_PressbrakeRuntime.astSlotRt[i].diMotorEquivUm := GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm;
    END_IF
    GVL_PressbrakeRuntime.astSlotRt[i].bInPosition := afbSlots[i].bStopped
        AND (ABS(GVL_PressbrakeRuntime.astSlotRt[i].diCmdPosUm - GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm)
            <= GVL_PressbrakeRuntime.diInPosWindowUm);

    bCanCrownSlot := (i = GVL_Smc606RegisterMap.SLOT_IDX_CROWN)
        AND GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled
        AND (NOT GVL_PressbrakeRuntime.astSlotCfg[i].bIsDb25Axis)
        AND (GVL_PressbrakeRuntime.astSlotCfg[i].diChannelKind <> 0);
    bCanCrownFault := FALSE;
    bCanCrownReady := FALSE;
    IF bCanCrownSlot THEN
        bCanCrownFault := (GVL_PressbrakeRuntime.wCrownCanStatusWord AND 16#0008) <> 0;
        bCanCrownReady := bSlotEnable AND (NOT bCanCrownFault);
        GVL_PressbrakeRuntime.astSlotRt[i].bPowerReady := bCanCrownReady;
        GVL_PressbrakeRuntime.astSlotRt[i].bErrorStop := bCanCrownFault;
        GVL_PressbrakeRuntime.astSlotRt[i].diCmdPosUm := GVL_PressbrakeRuntime.diCrownCanTargetPosUm;
        GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm := GVL_PressbrakeRuntime.diCrownCanActualPosUm;
        GVL_PressbrakeRuntime.astSlotRt[i].diMotorEquivUm := GVL_PressbrakeRuntime.diCrownCanActualPosUm;
        GVL_PressbrakeRuntime.astSlotRt[i].bInPosition := ((GVL_PressbrakeRuntime.wCrownCanStatusWord AND 16#0400) <> 0)
            AND (ABS(GVL_PressbrakeRuntime.diCrownCanTargetPosUm - GVL_PressbrakeRuntime.diCrownCanActualPosUm)
                <= GVL_PressbrakeRuntime.diInPosWindowUm);
        IF bCanCrownFault THEN
            GVL_PressbrakeRuntime.astSlotRt[i].diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_ERROR_STOP;
        ELSIF bCanCrownReady AND GVL_PressbrakeRuntime.astSlotRt[i].bInPosition THEN
            GVL_PressbrakeRuntime.astSlotRt[i].diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_STANDSTILL;
        ELSIF bCanCrownReady THEN
            GVL_PressbrakeRuntime.astSlotRt[i].diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_DISCRETE_MOTION;
            bAllStopped := FALSE;
        ELSE
            GVL_PressbrakeRuntime.astSlotRt[i].diAxisStateCode := GVL_Smc606RegisterMap.AXIS_STATE_DISABLED;
        END_IF
    END_IF

    IF GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled AND (NOT afbSlots[i].bStopped) THEN
        bAllStopped := FALSE;
    END_IF

    udiFlags := 0;
    IF GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_ENABLED; END_IF
    IF afbSlots[i].bValidPointer OR bCanCrownSlot THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_MAPPED; END_IF
    IF afbSlots[i].bPowerReady OR bCanCrownReady THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_SERVO_ON; END_IF
    IF GVL_PressbrakeRuntime.astSlotRt[i].bHomed THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_HOMED; END_IF
    IF GVL_PressbrakeRuntime.astSlotRt[i].bInPosition THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_IN_POSITION; END_IF
    IF GVL_PressbrakeRuntime.astSlotRt[i].bMoving THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_MOVING; END_IF
    IF afbSlots[i].bError OR bCanCrownFault THEN udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_FAULT; END_IF
    IF (GVL_PersistentConfig.diLinearScaleActiveFlag <> 0) AND GVL_PressbrakeRuntime.astSlotCfg[i].bHasLinearScale THEN
        udiFlags := udiFlags OR GVL_Smc606RegisterMap.SLOT_BIT_SCALE_FEEDBACK_ACTIVE;
    END_IF
    GVL_PressbrakeRuntime.astSlotRt[i].udiSlotFlags := udiFlags;
END_FOR

GVL_PressbrakeRuntime.stSafety.bStoppedEvidence := bAllStopped;

(* 3. Drive holding brake outputs (active-low OUT[]) and front-panel status LEDs *)
OUT[0] := GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].bBrakeReleased;
OUT[1] := GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y2].bBrakeReleased;
LED_Alarm(Led_On := GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched
    OR (GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask <> 0));
LED_Run(Led_On := GVL_PressbrakeRuntime.bModbusTcpActive
    AND (NOT GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched));

(* 4. MANDATORY PLAYBOOK RULES #1 & #15: Final PD606_IO_Cmd with LimtAxisSpeedJump *)
PD606_IO_Cmd(
    Axis0 := Axis_0,
    Axis1 := Axis_1,
    Axis2 := Axis_2,
    Axis3 := Axis_3,
    Axis4 := Axis_4,
    Axis5 := Axis_5,
    ClearErr := bHwResetActive,
    LimtAxisSpeedJump := FALSE,
    bError => bPdErr,
    nErrorID => nPdErrId,
    LimitAxisMoveFlag => bPdLimitFlag);

GVL_PressbrakeRuntime.bPd606Error := bPdErr;
IF bPdErr THEN
    GVL_PressbrakeRuntime.diPd606ErrorId := TO_DINT(nPdErrId);
ELSE
    GVL_PressbrakeRuntime.diPd606ErrorId := 0;
END_IF

(* Decrement 250ms hardware reset pulse and trigger POU_01 STO unlatch on completion *)
IF NOT GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN
    GVL_PressbrakeRuntime.diHwResetPulseMs := 0;
ELSIF GVL_PressbrakeRuntime.diHwResetPulseMs > 0 THEN
    GVL_PressbrakeRuntime.diHwResetPulseMs := GVL_PressbrakeRuntime.diHwResetPulseMs - 2;
    IF GVL_PressbrakeRuntime.diHwResetPulseMs <= 0 THEN
        GVL_PressbrakeRuntime.diHwResetPulseMs := 0;
        GVL_PressbrakeRuntime.bResetFaultsReq := TRUE;
    END_IF
END_IF
END_PROGRAM
