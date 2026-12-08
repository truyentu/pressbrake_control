(* POU_02_ScaleAndLatch — 4 MHz Linear Scale / Servo OA-OB Feedback & FPGA Latch Homing *)
(* Playbook Rules #6 (bReferenceSwitch := NOT Axis_Org[n], NEVER read floating Axis_EZ) *)
(* Uses 64-bit LINT scaling (no 2.14m DINT overflow) & FPGA latch deceleration offset.  *)

PROGRAM POU_02_ScaleAndLatch
VAR
    bEncInitDone, bEncErr, bLatchErr, bLatchDone, bAllEnabledHomed : BOOL := FALSE;
    i, diHomeSlot, diLatchPos, diEncCounts : DINT := 0;
    diMotorNm, diScaleNm, diActiveResNm, diCalibPosUm : DINT := 0;
    siCh, siHomeAxis : SINT := 0;
    iHomeState : INT := 0;
    fbHoming : SMC_Homing;
    fbSetPos : MC_SetPosition;
    pHomeAxis : POINTER TO AXIS_REF_SM3 := 0;
    lrCalibPosMm : LREAL := 0.0;
END_VAR

(* 1. One-time Encoder_SetWorkMode init for DB25 feedback channels 0..5 (0 = AB 4x) *)
IF NOT bEncInitDone THEN
    FOR siCh := 0 TO 5 DO
        Encoder_SetWorkMode(EncoderNum := siCh, SetWorkMode := 0);
    END_FOR
    bEncInitDone := TRUE;
END_IF

(* 2. Deterministic 2ms 16-slot feedback update (handles 5-axis DB25 CROWN on Slot 6!) *)
FOR i := 0 TO (GVL_Smc606RegisterMap.SLOT_COUNT - 1) DO
    IF GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled AND GVL_PressbrakeRuntime.astSlotCfg[i].bIsDb25Axis THEN
        siCh := GVL_PressbrakeRuntime.astSlotCfg[i].siDb25AxisNum;
        IF (siCh >= 0) AND (siCh <= 5) THEN
            diMotorNm := GVL_PressbrakeRuntime.astSlotCfg[i].diMotorNmPerPulse;
            IF diMotorNm <= 0 THEN diMotorNm := 160; END_IF
            GVL_PressbrakeRuntime.astSlotRt[i].diMotorEquivUm :=
                LINT_TO_DINT((DINT_TO_LINT(Axis_Pos[siCh]) * DINT_TO_LINT(diMotorNm)) / 1000);

            IF (GVL_PersistentConfig.diLinearScaleActiveFlag <> 0) AND GVL_PressbrakeRuntime.astSlotCfg[i].bHasLinearScale THEN
                diScaleNm := GVL_PressbrakeRuntime.astSlotCfg[i].diScaleNmPerCount;
                IF diScaleNm <= 0 THEN diScaleNm := 1000; END_IF
                diActiveResNm := diScaleNm;
            ELSE
                (* WithoutLinearScaleServoOaOb or non-scale axis: Servo OA/OB encoder fallback *)
                diActiveResNm := diMotorNm;
            END_IF
            GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm :=
                LINT_TO_DINT((DINT_TO_LINT(Axis_Encoder[siCh]) * DINT_TO_LINT(diActiveResNm)) / 1000);
            GVL_PressbrakeRuntime.astSlotRt[i].lrActPosMm :=
                DINT_TO_LREAL(GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm) / 1000.0;
        END_IF
    END_IF
END_FOR

(* Refresh live Y1-Y2 Gantry skew in nm for POU_01_SafetyGuard cross-check *)
GVL_PressbrakeRuntime.stSafety.diY1Y2SkewNm :=
    ((GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].diActPosUm
    - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y2].diActPosUm) * 1000)
    - GVL_PressbrakeRuntime.stSafety.diTargetTiltNm;

(* 3. Safety abort guard: cancel active Homing immediately on bForceStopAll *)
IF GVL_PressbrakeRuntime.stSafety.bForceStopAll THEN
    IF pHomeAxis <> 0 THEN
        fbHoming(Axis := pHomeAxis^, bExecute := FALSE);
        fbSetPos(Axis := pHomeAxis^, Execute := FALSE);
    END_IF
    iHomeState := 0;
    GVL_PressbrakeRuntime.bHomingActive := FALSE;
    GVL_PressbrakeRuntime.bHomingReq := FALSE;
    RETURN;
END_IF

(* 4. High-precision 16-Slot FPGA Latch Homing FSM (SMC_Homing + ZeroLatch/EzLatch + MC_SetPosition) *)
CASE iHomeState OF
    0:
        IF GVL_PressbrakeRuntime.bHomingReq AND GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN
            diHomeSlot := 0; bLatchErr := FALSE; bEncErr := FALSE; bLatchDone := FALSE;
            GVL_PressbrakeRuntime.bHomingActive := TRUE;
            GVL_PressbrakeRuntime.bHomingDone := FALSE;
            GVL_PressbrakeRuntime.diHomingErrorId := 0;
            GVL_PressbrakeRuntime.diSubPhaseCode := GVL_Smc606RegisterMap.SUBPHASE_HOMING;
            iHomeState := 10;
        END_IF

    10:
        (* Iterate all 16 logical slots 0..15; fieldbus slots mark homed, DB25 slots run FPGA latch *)
        IF diHomeSlot >= GVL_Smc606RegisterMap.SLOT_COUNT THEN
            iHomeState := 90;
        ELSIF NOT GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].bEnabled THEN
            diHomeSlot := diHomeSlot + 1;
        ELSIF (NOT GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].bIsDb25Axis) THEN
            GVL_PressbrakeRuntime.astSlotRt[diHomeSlot].bHomed := TRUE;
            diHomeSlot := diHomeSlot + 1;
        ELSIF (GVL_PressbrakeRuntime.apAxisRef[diHomeSlot] = 0)
            OR (GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].siDb25AxisNum < 0)
            OR (GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].siDb25AxisNum > 5) THEN
            GVL_PressbrakeRuntime.diHomingErrorId := 9905;
            GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE;
            iHomeState := 0;
        ELSE
            pHomeAxis := GVL_PressbrakeRuntime.apAxisRef[diHomeSlot];
            siHomeAxis := GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].siDb25AxisNum;
            (* Scan N: Clear FPGA latch before arming on Scan N+1 *)
            IF GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].bUseEzLatch THEN
                EzLatch_SetPara(AxisNum := siHomeAxis, Enable := FALSE, SelFollow := 1, SelLatchPos := 1, bError => bLatchErr);
            ELSE
                ZeroLatch_SetPara(AxisNum := siHomeAxis, Enable := FALSE, SelFollow := 1, SelLatchPos := 1, bError => bLatchErr);
            END_IF
            bLatchDone := FALSE; diLatchPos := 0;
            fbHoming(Axis := pHomeAxis^, bExecute := FALSE);
            IF bLatchErr THEN
                GVL_PressbrakeRuntime.diHomingErrorId := 9906;
                GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE; iHomeState := 0;
            ELSE
                iHomeState := 15;
            END_IF
        END_IF

    15:
        (* Scan N+1: Arm FPGA hardware latch — never poll floating Axis_EZ *)
        IF GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].bUseEzLatch THEN
            EzLatch_SetPara(AxisNum := siHomeAxis, Enable := TRUE, SelFollow := 1, SelLatchPos := 1, bError => bLatchErr);
        ELSE
            ZeroLatch_SetPara(AxisNum := siHomeAxis, Enable := TRUE, SelFollow := 1, SelLatchPos := 1, bError => bLatchErr);
        END_IF
        IF bLatchErr THEN
            GVL_PressbrakeRuntime.diHomingErrorId := 9906;
            GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE; iHomeState := 0;
        ELSE
            iHomeState := 20;
        END_IF

    20:
        (* Playbook Rule #6: MANDATORY inverted bReferenceSwitch := NOT Axis_Org[n] *)
        lrCalibPosMm := DINT_TO_LREAL(GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].diRefPosUm) / 1000.0;
        fbHoming(
            Axis := pHomeAxis^, bExecute := TRUE, fHomePosition := lrCalibPosMm,
            fVelocitySlow := 5.0, fVelocityFast := 25.0, fAcceleration := 200.0, fDeceleration := 200.0, fJerk := 1000.0,
            nDirection := MC_Direction.positive, bReferenceSwitch := NOT Axis_Org[siHomeAxis], fSignalDelay := 0.0,
            nHomingMode := SMC_HOMING_MODE.FAST_BSLOW_S_STOP, bReturnToZero := FALSE,
            bIndexOccured := bLatchDone, fIndexPosition := lrCalibPosMm, bIgnoreHWLimit := FALSE);

        IF GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].bUseEzLatch THEN
            EzLatch_GetState(AxisNum := siHomeAxis, bError => bLatchErr, State => bLatchDone);
            IF bLatchDone THEN diLatchPos := EzLatch_Axis_Pos[siHomeAxis]; END_IF
        ELSE
            ZeroLatch_GetState(AxisNum := siHomeAxis, bError => bLatchErr, State => bLatchDone);
            IF bLatchDone THEN diLatchPos := ZeroLatch_Axis_Pos[siHomeAxis]; END_IF
        END_IF

        IF fbHoming.bError OR bLatchErr THEN
            IF fbHoming.bError THEN GVL_PressbrakeRuntime.diHomingErrorId := TO_DINT(fbHoming.nErrorID);
            ELSE GVL_PressbrakeRuntime.diHomingErrorId := 9906; END_IF
            fbHoming(Axis := pHomeAxis^, bExecute := FALSE);
            GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE; iHomeState := 0;
        ELSIF fbHoming.bDone THEN
            fbHoming(Axis := pHomeAxis^, bExecute := FALSE);
            fbSetPos(Axis := pHomeAxis^, Execute := FALSE);
            iHomeState := 40;
        END_IF

    40:
        (* Compute active resolution & FPGA latch deceleration offset via 64-bit LINT *)
        diMotorNm := GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].diMotorNmPerPulse;
        IF diMotorNm <= 0 THEN diMotorNm := 160; END_IF
        IF (GVL_PersistentConfig.diLinearScaleActiveFlag <> 0) AND GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].bHasLinearScale THEN
            diScaleNm := GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].diScaleNmPerCount;
            IF diScaleNm <= 0 THEN diScaleNm := 1000; END_IF
            diActiveResNm := diScaleNm;
        ELSE
            diActiveResNm := diMotorNm;
        END_IF
        IF bLatchDone THEN
            diCalibPosUm := GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].diRefPosUm
                + LINT_TO_DINT((DINT_TO_LINT(Axis_Encoder[siHomeAxis] - diLatchPos) * DINT_TO_LINT(diActiveResNm)) / 1000);
        ELSE
            diCalibPosUm := GVL_PressbrakeRuntime.astSlotCfg[diHomeSlot].diRefPosUm;
        END_IF
        lrCalibPosMm := DINT_TO_LREAL(diCalibPosUm) / 1000.0;
        fbSetPos(Axis := pHomeAxis^, Execute := TRUE, Position := lrCalibPosMm, Mode := FALSE);
        IF fbSetPos.Error THEN
            GVL_PressbrakeRuntime.diHomingErrorId := TO_DINT(fbSetPos.ErrorID);
            fbSetPos(Axis := pHomeAxis^, Execute := FALSE);
            GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE; iHomeState := 0;
        ELSIF fbSetPos.Done THEN
            diEncCounts := LINT_TO_DINT((DINT_TO_LINT(diCalibPosUm) * 1000) / DINT_TO_LINT(diActiveResNm));
            Encoder_SetVal(EncoderNum := siHomeAxis, Enable := TRUE, SetEncoderVal := diEncCounts, bError => bEncErr);
            fbSetPos(Axis := pHomeAxis^, Execute := FALSE);
            IF bEncErr THEN
                GVL_PressbrakeRuntime.diHomingErrorId := 9906;
                GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE; iHomeState := 0;
            ELSE
                iHomeState := 45;
            END_IF
        END_IF

    45:
        (* Deassert Encoder_SetVal on Scan N+1 after FPGA commits calibrated preset *)
        Encoder_SetVal(EncoderNum := siHomeAxis, Enable := FALSE, SetEncoderVal := diEncCounts, bError => bEncErr);
        IF bEncErr THEN
            GVL_PressbrakeRuntime.diHomingErrorId := 9906;
            GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingReq := FALSE; iHomeState := 0;
        ELSE
            GVL_PressbrakeRuntime.astSlotRt[diHomeSlot].bHomed := TRUE;
            diHomeSlot := diHomeSlot + 1;
            iHomeState := 10;
        END_IF

    90:
        bAllEnabledHomed := TRUE;
        FOR i := 0 TO (GVL_Smc606RegisterMap.SLOT_COUNT - 1) DO
            IF GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled AND (NOT GVL_PressbrakeRuntime.astSlotRt[i].bHomed) THEN
                bAllEnabledHomed := FALSE;
            END_IF
        END_FOR
        IF bAllEnabledHomed THEN
            GVL_PersistentConfig.diRehomeRequiredFlag := 0;
            GVL_PressbrakeRuntime.stSafety.bAllAxesHomed := TRUE;
            GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_RETAIN_VERIFIED;
        END_IF
        GVL_PressbrakeRuntime.bHomingActive := FALSE; GVL_PressbrakeRuntime.bHomingDone := TRUE;
        GVL_PressbrakeRuntime.bHomingReq := FALSE;
        GVL_PressbrakeRuntime.diSubPhaseCode := GVL_Smc606RegisterMap.SUBPHASE_NONE;
        iHomeState := 0;
END_CASE
END_PROGRAM
