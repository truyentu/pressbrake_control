(* POU_05_RamCycleAndCell — 10-Phase Ram Cycle FSM, Dual-Screw Gear, H1-H3 & I2t *)
(* Unified OperatorPedal + RobotAutoCell, ISO 12622 10 mm/s cap, 2 mm/s scale trim *)

PROGRAM POU_05_RamCycleAndCell
VAR
    fbGearInY2 : MC_GearIn; fbGearOutY2 : MC_GearOut; fbHaltY1 : MC_Halt;
    fbRamAbs, fbJogMove : MC_MoveAbsolute;
    fbRamChangeVel : LT_MoveAbsChangePosVel;
    fbScaleCorrY1, fbScaleCorrY2 : MC_MoveSuperImposed;
    pY1, pY2, pJog : POINTER TO AXIS_REF_SM3 := 0;
    bY2Geared, bGearInReq, bGearOutExec, bHaltExec : BOOL := FALSE;
    bRamAbsReq, bChgVelReq, bScaleY1Req, bScaleY2Req, bJogExec : BOOL := FALSE;
    bRobotMode, bPedalMode, bPinchReleased, bRetractSent : BOOL := FALSE;
    bNeedRetract, bTiltApplied, bPauseDown, bAnyRamErr : BOOL := FALSE;
    diPhase, diSub, diPedal, diY1Pos, diInPosWin : DINT := 0;
    diResumeSubPhase, diEffPressUmS, diTargetY1Um, diDecompTargetUm : DINT := 0;
    diDwellElapsedMs, diScaleErrUm, diTiltOffsetUm, diPeakTorque, diJogIdx : DINT := 0;
    udiRobotIn, udiH1Mask, udiOpts : UDINT := 0;
    liTorqueSq : LINT := 0;
    lrAbsPosMm, lrAbsVelMmS, lrChgPosMm, lrChgVelMmS : LREAL := 0.0;
    lrScaleY1Mm, lrScaleY2Mm, lrJogPosMm : LREAL := 0.0;
END_VAR

pY1 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_Y1];
pY2 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_Y2];
diPhase := GVL_PressbrakeRuntime.diCyclePhaseCode; diSub := GVL_PressbrakeRuntime.diSubPhaseCode;
diPedal := GVL_PressbrakeRuntime.stSafety.diPedalStateCode; diInPosWin := GVL_PressbrakeRuntime.diInPosWindowUm;
diY1Pos := GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].diActPosUm;
udiRobotIn := GVL_PressbrakeRuntime.udiRobotInBits; udiOpts := GVL_PressbrakeRuntime.stRecipe.udiOptionFlags;
bRobotMode := (GVL_PressbrakeRuntime.stRecipe.diTriggerMode = GVL_Smc606RegisterMap.TRIGGER_ROBOT_AUTO_CELL);
bPedalMode := (GVL_PressbrakeRuntime.stRecipe.diTriggerMode = GVL_Smc606RegisterMap.TRIGGER_OPERATOR_PEDAL) OR (NOT bRobotMode);
udiH1Mask := GVL_Smc606RegisterMap.HS_BIT_PART_SEATED OR GVL_Smc606RegisterMap.HS_BIT_ROBOT_PERMIT_APPROACH;
bGearInReq := FALSE; bRamAbsReq := FALSE; bChgVelReq := FALSE; bScaleY1Req := FALSE; bScaleY2Req := FALSE; bJogExec := FALSE;

(* 1. ISO 12622 working press speed lock (<= 10000 um/s = 10 mm/s without active AOPD) *)
diEffPressUmS := MAX(500, GVL_PressbrakeRuntime.stRecipe.diPressSpeedUmS);
IF (NOT GVL_PressbrakeRuntime.bAopdEnabled) AND (diEffPressUmS > 10000) THEN diEffPressUmS := 10000; END_IF
(* 2. Safety abort or active 10-Phase Cycle & Automation Cell FSM *)
IF GVL_PressbrakeRuntime.stSafety.bForceStopAll OR (diPhase = GVL_Smc606RegisterMap.PHASE_FAULT_STOPPED) THEN
    IF bY2Geared THEN bGearOutExec := TRUE; END_IF
    GVL_PressbrakeRuntime.bCamEngageReq := FALSE; GVL_PressbrakeRuntime.bStartCycleReq := FALSE;
    GVL_PressbrakeRuntime.bStopCycleReq := FALSE; GVL_PressbrakeRuntime.bJogReq := FALSE;
    GVL_PressbrakeRuntime.udiHandshakeOutBits := 0; diResumeSubPhase := GVL_Smc606RegisterMap.SUBPHASE_NONE;
ELSE
    IF GVL_PressbrakeRuntime.stSafety.bForceGearOutAll AND bY2Geared THEN bGearOutExec := TRUE; END_IF
    IF (diSub <> GVL_Smc606RegisterMap.SUBPHASE_DWELL) AND (GVL_PressbrakeRuntime.diThermalI2tAccum > 0) THEN
        GVL_PressbrakeRuntime.diThermalI2tAccum := MAX(0, GVL_PressbrakeRuntime.diThermalI2tAccum - 50);
    END_IF
    IF GVL_PressbrakeRuntime.bStopCycleReq AND (diPhase <> GVL_Smc606RegisterMap.PHASE_STOP_REQUESTED) THEN
        GVL_PressbrakeRuntime.bBgPositionReq := FALSE; GVL_PressbrakeRuntime.bPinchRetractReq := FALSE;
        GVL_PressbrakeRuntime.bCamEngageReq := FALSE; GVL_PressbrakeRuntime.bJogReq := FALSE;
        GVL_PressbrakeRuntime.udiHandshakeOutBits := 0; GVL_PressbrakeRuntime.bStopCycleReq := FALSE;
        IF (diPhase = GVL_Smc606RegisterMap.PHASE_PREPARING) OR (diPhase = GVL_Smc606RegisterMap.PHASE_POSITIONING)
            OR (diPhase = GVL_Smc606RegisterMap.PHASE_BENDING) OR (diPhase = GVL_Smc606RegisterMap.PHASE_RETURNING) THEN
            IF diPhase = GVL_Smc606RegisterMap.PHASE_BENDING THEN diResumeSubPhase := diSub; ELSE diResumeSubPhase := GVL_Smc606RegisterMap.SUBPHASE_NONE; END_IF
            bHaltExec := (pY1 <> 0); diPhase := GVL_Smc606RegisterMap.PHASE_STOP_REQUESTED;
        END_IF
    END_IF
    CASE diPhase OF
        GVL_Smc606RegisterMap.PHASE_IDLE, GVL_Smc606RegisterMap.PHASE_COMPLETED:
            IF diPhase = GVL_Smc606RegisterMap.PHASE_COMPLETED THEN
                diPhase := GVL_Smc606RegisterMap.PHASE_IDLE; diSub := GVL_Smc606RegisterMap.SUBPHASE_NONE;
            END_IF
            IF GVL_PressbrakeRuntime.bStartCycleReq THEN
                GVL_PressbrakeRuntime.bStartCycleReq := FALSE; GVL_PressbrakeRuntime.udiHandshakeOutBits := 0;
                bPinchReleased := FALSE; bRetractSent := FALSE; bTiltApplied := FALSE;
                diResumeSubPhase := GVL_Smc606RegisterMap.SUBPHASE_NONE;
                diPhase := GVL_Smc606RegisterMap.PHASE_PREPARING; diSub := GVL_Smc606RegisterMap.SUBPHASE_NONE;
            ELSIF GVL_PressbrakeRuntime.bJogReq AND (GVL_PressbrakeRuntime.diJogSlotIdx = -1) THEN
                diSub := GVL_Smc606RegisterMap.SUBPHASE_JOGGING;
                IF (GVL_PersistentConfig.diDualScrewModeFlag <> 0) AND (NOT bY2Geared) THEN bGearInReq := TRUE;
                ELSE
                    lrAbsPosMm := DINT_TO_LREAL(GVL_PressbrakeRuntime.diJogTargetUm) / 1000.0; lrAbsVelMmS := 10.0;
                    bRamAbsReq := NOT fbRamAbs.Done;
                    IF fbRamAbs.Done THEN GVL_PressbrakeRuntime.bJogReq := FALSE; diSub := GVL_Smc606RegisterMap.SUBPHASE_NONE; END_IF
                END_IF
            ELSIF GVL_PressbrakeRuntime.bJogReq AND (GVL_PressbrakeRuntime.diJogSlotIdx >= 2)
                AND (GVL_PressbrakeRuntime.diJogSlotIdx < GVL_Smc606RegisterMap.SLOT_COUNT) THEN
                pJog := GVL_PressbrakeRuntime.apAxisRef[GVL_PressbrakeRuntime.diJogSlotIdx];
                IF pJog <> 0 THEN
                    diSub := GVL_Smc606RegisterMap.SUBPHASE_JOGGING;
                    lrJogPosMm := DINT_TO_LREAL(GVL_PressbrakeRuntime.diJogTargetUm) / 1000.0; bJogExec := NOT fbJogMove.Done;
                    IF fbJogMove.Done THEN GVL_PressbrakeRuntime.bJogReq := FALSE; diSub := GVL_Smc606RegisterMap.SUBPHASE_NONE; END_IF
                ELSE GVL_PressbrakeRuntime.bJogReq := FALSE; END_IF
            END_IF
        GVL_Smc606RegisterMap.PHASE_PREPARING:
            IF (GVL_PersistentConfig.diDualScrewModeFlag <> 0) AND (NOT bY2Geared) THEN bGearInReq := TRUE;
            ELSE
                diTiltOffsetUm := LINT_TO_DINT(DINT_TO_LINT(GVL_PressbrakeRuntime.stSafety.diTargetTiltNm) / 1000);
                IF (GVL_PersistentConfig.diDualScrewModeFlag <> 0) AND (NOT bTiltApplied) AND (ABS(diTiltOffsetUm) > diInPosWin) THEN
                    lrScaleY2Mm := DINT_TO_LREAL(diTiltOffsetUm) / 1000.0; bScaleY2Req := NOT fbScaleCorrY2.Done;
                    IF fbScaleCorrY2.Done THEN bTiltApplied := TRUE; END_IF
                ELSE
                    GVL_PressbrakeRuntime.bBgPositionReq := TRUE; diPhase := GVL_Smc606RegisterMap.PHASE_POSITIONING;
                END_IF
            END_IF
        GVL_Smc606RegisterMap.PHASE_POSITIONING:
            IF GVL_PressbrakeRuntime.bBgFault THEN
                GVL_PressbrakeRuntime.stSafety.bForceGearOutAll := TRUE; GVL_PressbrakeRuntime.stSafety.bForceStopAll := TRUE;
                diPhase := GVL_Smc606RegisterMap.PHASE_FAULT_STOPPED;
            ELSIF GVL_PressbrakeRuntime.bBgPositionDone THEN
                diPhase := GVL_Smc606RegisterMap.PHASE_BENDING; diSub := GVL_Smc606RegisterMap.SUBPHASE_WAIT_LOAD_AND_TRIGGER;
                GVL_PressbrakeRuntime.udiHandshakeOutBits := GVL_Smc606RegisterMap.HS_BIT_READY_TO_LOAD;
            END_IF
        GVL_Smc606RegisterMap.PHASE_BENDING:
            bPauseDown := ((diSub = GVL_Smc606RegisterMap.SUBPHASE_FAST_APPROACH)
                OR (diSub = GVL_Smc606RegisterMap.SUBPHASE_MUTE_TRANSITION)
                OR (diSub = GVL_Smc606RegisterMap.SUBPHASE_BENDING_PRESS))
                AND ((bPedalMode AND (diPedal <> GVL_Smc606RegisterMap.PEDAL_DOWN_BEND))
                    OR (bRobotMode AND (diSub <> GVL_Smc606RegisterMap.SUBPHASE_BENDING_PRESS)
                        AND ((udiRobotIn AND GVL_Smc606RegisterMap.HS_BIT_ROBOT_PERMIT_APPROACH) = 0)));
            IF bPauseDown THEN
                diResumeSubPhase := diSub; bHaltExec := TRUE; diPhase := GVL_Smc606RegisterMap.PHASE_STOP_REQUESTED;
            ELSE
                CASE diSub OF
                    GVL_Smc606RegisterMap.SUBPHASE_WAIT_LOAD_AND_TRIGGER:
                        IF (bRobotMode AND ((udiRobotIn AND udiH1Mask) = udiH1Mask))
                            OR (bPedalMode AND (diPedal = GVL_Smc606RegisterMap.PEDAL_DOWN_BEND)) THEN
                            GVL_PressbrakeRuntime.udiHandshakeOutBits := 0; diSub := GVL_Smc606RegisterMap.SUBPHASE_FAST_APPROACH;
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_FAST_APPROACH:
                        lrAbsPosMm := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.diPinchPointYUm) / 1000.0; lrAbsVelMmS := 100.0; bRamAbsReq := TRUE;
                        IF fbRamAbs.Done OR (diY1Pos <= (GVL_PressbrakeRuntime.stRecipe.diMuteYUm + diInPosWin)) THEN
                            diSub := GVL_Smc606RegisterMap.SUBPHASE_MUTE_TRANSITION;
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_MUTE_TRANSITION:
                        lrChgPosMm := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.diPinchPointYUm) / 1000.0;
                        lrChgVelMmS := DINT_TO_LREAL(diEffPressUmS) / 1000.0; bChgVelReq := NOT fbRamChangeVel.Done;
                        IF fbRamChangeVel.Done THEN
                            GVL_PressbrakeRuntime.udiHandshakeOutBits := GVL_Smc606RegisterMap.HS_BIT_AT_PINCH_POINT;
                            bRetractSent := FALSE; bPinchReleased := FALSE; diSub := GVL_Smc606RegisterMap.SUBPHASE_PINCH_POINT_CLAMP;
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_PINCH_POINT_CLAMP:
                        bNeedRetract := (GVL_PressbrakeRuntime.stRecipe.diBackgaugeRetractXUm > 0)
                            OR ((udiOpts AND GVL_Smc606RegisterMap.RECIPE_OPT_BACKGAUGE_RETRACT_ENABLE) <> 0);
                        IF bNeedRetract AND (NOT bRetractSent) THEN GVL_PressbrakeRuntime.bPinchRetractReq := TRUE; bRetractSent := TRUE; END_IF
                        GVL_PressbrakeRuntime.bCamEngageReq := ((udiOpts AND GVL_Smc606RegisterMap.RECIPE_OPT_SHEET_FOLLOWER_ENABLE) <> 0);
                        IF ((NOT bNeedRetract) OR GVL_PressbrakeRuntime.bPinchRetractDone)
                            AND ((NOT GVL_PressbrakeRuntime.bCamEngageReq) OR GVL_PressbrakeRuntime.bCamInSync) THEN
                            IF (bRobotMode AND ((udiRobotIn AND GVL_Smc606RegisterMap.HS_BIT_ROBOT_READY_TO_BEND) <> 0))
                                OR (bPedalMode AND ((NOT GVL_PressbrakeRuntime.stRecipe.bPinchPauseEnable)
                                    OR (bPinchReleased AND (diPedal = GVL_Smc606RegisterMap.PEDAL_DOWN_BEND)))) THEN
                                GVL_PressbrakeRuntime.udiHandshakeOutBits := 0;
                                diTargetY1Um := GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_Y1];
                                diSub := GVL_Smc606RegisterMap.SUBPHASE_BENDING_PRESS;
                            ELSIF bPedalMode AND (diPedal <> GVL_Smc606RegisterMap.PEDAL_DOWN_BEND) THEN bPinchReleased := TRUE; END_IF
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_BENDING_PRESS:
                        lrChgPosMm := DINT_TO_LREAL(diTargetY1Um) / 1000.0; lrChgVelMmS := DINT_TO_LREAL(diEffPressUmS) / 1000.0; bChgVelReq := TRUE;
                        IF fbRamChangeVel.Done THEN
                            diScaleErrUm := diTargetY1Um - diY1Pos;
                            IF ABS(diScaleErrUm) > diInPosWin THEN lrScaleY1Mm := DINT_TO_LREAL(diScaleErrUm) / 1000.0; bScaleY1Req := NOT fbScaleCorrY1.Done;
                            ELSIF NOT fbScaleCorrY1.Busy THEN bChgVelReq := FALSE; diDwellElapsedMs := 0; diSub := GVL_Smc606RegisterMap.SUBPHASE_DWELL; END_IF
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_DWELL:
                        diScaleErrUm := diTargetY1Um - diY1Pos;
                        IF ABS(diScaleErrUm) > diInPosWin THEN lrScaleY1Mm := DINT_TO_LREAL(diScaleErrUm) / 1000.0; bScaleY1Req := NOT fbScaleCorrY1.Done; END_IF
                        diPeakTorque := MAX(ABS(GVL_PressbrakeRuntime.astSlotRt[0].diActTorquePermille), ABS(GVL_PressbrakeRuntime.astSlotRt[1].diActTorquePermille));
                        liTorqueSq := DINT_TO_LINT(diPeakTorque) * DINT_TO_LINT(diPeakTorque);
                        GVL_PressbrakeRuntime.diThermalI2tAccum := GVL_PressbrakeRuntime.diThermalI2tAccum + LINT_TO_DINT(liTorqueSq / 1000);
                        IF GVL_PressbrakeRuntime.diThermalI2tAccum > GVL_PressbrakeRuntime.diThermalI2tTripLimit THEN
                            GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask := GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask
                                OR GVL_Smc606RegisterMap.FAULT_BIT_THERMAL_I2T_FAULT OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
                            GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched := TRUE; GVL_PressbrakeRuntime.stSafety.bForceGearOutAll := TRUE;
                            GVL_PressbrakeRuntime.stSafety.bForceStopAll := TRUE; diPhase := GVL_Smc606RegisterMap.PHASE_FAULT_STOPPED;
                        ELSE
                            diDwellElapsedMs := diDwellElapsedMs + 2;
                            IF diDwellElapsedMs >= GVL_PressbrakeRuntime.stRecipe.diDwellMs THEN
                                IF (udiOpts AND GVL_Smc606RegisterMap.RECIPE_OPT_ANGLE_CHECK_REHIT_ENABLE) <> 0 THEN
                                    diSub := GVL_Smc606RegisterMap.SUBPHASE_ANGLE_CHECK_REHIT;
                                ELSE
                                    GVL_PressbrakeRuntime.udiHandshakeOutBits := GVL_Smc606RegisterMap.HS_BIT_AT_BDC_WAIT_GRIP;
                                    diSub := GVL_Smc606RegisterMap.SUBPHASE_WAIT_UNLOAD_HOLD;
                                END_IF
                            END_IF
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_ANGLE_CHECK_REHIT:
                        IF GVL_PressbrakeRuntime.bAngleCheckPass THEN
                            GVL_PressbrakeRuntime.bAngleCheckPass := FALSE;
                            GVL_PressbrakeRuntime.udiHandshakeOutBits := GVL_Smc606RegisterMap.HS_BIT_AT_BDC_WAIT_GRIP;
                            diSub := GVL_Smc606RegisterMap.SUBPHASE_WAIT_UNLOAD_HOLD;
                        ELSIF GVL_PressbrakeRuntime.diAngleReHitDeltaUm <> 0 THEN
                            diTargetY1Um := diTargetY1Um - GVL_PressbrakeRuntime.diAngleReHitDeltaUm;
                            GVL_PressbrakeRuntime.diAngleReHitDeltaUm := 0; diSub := GVL_Smc606RegisterMap.SUBPHASE_BENDING_PRESS;
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_WAIT_UNLOAD_HOLD:
                        IF bPedalMode OR ((udiRobotIn AND GVL_Smc606RegisterMap.HS_BIT_ROBOT_HOLDING_PART) <> 0) THEN
                            GVL_PressbrakeRuntime.udiHandshakeOutBits := 0;
                            diDecompTargetUm := diY1Pos + MAX(0, GVL_PressbrakeRuntime.stRecipe.diDecompDistUm);
                            diSub := GVL_Smc606RegisterMap.SUBPHASE_DECOMPRESSION;
                        END_IF
                    GVL_Smc606RegisterMap.SUBPHASE_DECOMPRESSION:
                        lrAbsPosMm := DINT_TO_LREAL(diDecompTargetUm) / 1000.0;
                        lrAbsVelMmS := MAX(0.5, DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.diDecompSpeedUmS) / 1000.0);
                        bRamAbsReq := NOT fbRamAbs.Done;
                        IF fbRamAbs.Done THEN
                            GVL_PressbrakeRuntime.bCamEngageReq := FALSE;
                            diPhase := GVL_Smc606RegisterMap.PHASE_RETURNING; diSub := GVL_Smc606RegisterMap.SUBPHASE_FAST_RETURN;
                        END_IF
                END_CASE
            END_IF
        GVL_Smc606RegisterMap.PHASE_RETURNING:
            lrAbsPosMm := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.diReturnYUm) / 1000.0; lrAbsVelMmS := 110.0; bRamAbsReq := NOT fbRamAbs.Done;
            IF fbRamAbs.Done THEN
                diResumeSubPhase := GVL_Smc606RegisterMap.SUBPHASE_NONE;
                diPhase := GVL_Smc606RegisterMap.PHASE_COMPLETED; diSub := GVL_Smc606RegisterMap.SUBPHASE_NONE;
            END_IF
        GVL_Smc606RegisterMap.PHASE_STOP_REQUESTED:
            IF NOT bHaltExec THEN GVL_PressbrakeRuntime.bStopCycleReq := FALSE; diPhase := GVL_Smc606RegisterMap.PHASE_STOPPED; END_IF
        GVL_Smc606RegisterMap.PHASE_STOPPED:
            IF GVL_PressbrakeRuntime.bStartCycleReq THEN diPhase := GVL_Smc606RegisterMap.PHASE_IDLE;
            ELSIF (diResumeSubPhase <> GVL_Smc606RegisterMap.SUBPHASE_NONE)
                AND ((bRobotMode AND ((udiRobotIn AND GVL_Smc606RegisterMap.HS_BIT_ROBOT_PERMIT_APPROACH) <> 0))
                    OR (bPedalMode AND (diPedal = GVL_Smc606RegisterMap.PEDAL_DOWN_BEND))) THEN
                diPhase := GVL_Smc606RegisterMap.PHASE_BENDING; diSub := diResumeSubPhase;
            END_IF
    END_CASE
END_IF

(* 3. Single-point outer-level FB execution (guaranteed Execute := FALSE unwind) *)
IF pY2 <> 0 THEN fbGearOutY2(Slave := pY2^, Execute := bGearOutExec); END_IF
IF fbGearOutY2.Done OR fbGearOutY2.Error THEN bGearOutExec := FALSE; bY2Geared := FALSE; bTiltApplied := FALSE; END_IF
IF (pY1 <> 0) AND (pY2 <> 0) THEN
    fbGearInY2(Master := pY1^, Slave := pY2^, Execute := bGearInReq, RatioNumerator := 1, RatioDenominator := 1,
        Acceleration := 800.0, Deceleration := 800.0, Jerk := 3000.0);
    IF fbGearInY2.InGear THEN bY2Geared := TRUE; END_IF
END_IF
IF pY1 <> 0 THEN
    fbHaltY1(Axis := pY1^, Execute := bHaltExec, Deceleration := 800.0, Jerk := 4000.0);
    IF fbHaltY1.Done OR fbHaltY1.Error OR fbHaltY1.CommandAborted THEN bHaltExec := FALSE; END_IF
    fbRamAbs(Axis := pY1^, Execute := bRamAbsReq, Position := lrAbsPosMm, Velocity := lrAbsVelMmS, Acceleration := 600.0, Deceleration := 600.0, Jerk := 2500.0);
    fbRamChangeVel(Axis := pY1^, Execute := bChgVelReq, Position := lrChgPosMm, Velocity := lrChgVelMmS, Acceleration := 300.0, Deceleration := 300.0, Jerk := 1500.0);
    fbScaleCorrY1(Axis := pY1^, Execute := bScaleY1Req, Distance := lrScaleY1Mm, VelocityDiff := 2.0, Acceleration := 20.0, Deceleration := 20.0, Jerk := 100.0);
END_IF
IF pY2 <> 0 THEN
    fbScaleCorrY2(Axis := pY2^, Execute := bScaleY2Req, Distance := lrScaleY2Mm, VelocityDiff := 2.0,
        Acceleration := 20.0, Deceleration := 20.0, Jerk := 100.0);
END_IF
IF pJog <> 0 THEN fbJogMove(Axis := pJog^, Execute := bJogExec, Position := lrJogPosMm, Velocity := 20.0, Acceleration := 100.0, Deceleration := 100.0, Jerk := 400.0); END_IF
(* 4. Fail-closed motion FB error check via TO_DINT & write back FSM state *)
bAnyRamErr := fbGearInY2.Error OR fbGearOutY2.Error OR fbRamAbs.Error OR fbRamChangeVel.Error
    OR fbScaleCorrY1.Error OR fbScaleCorrY2.Error OR fbHaltY1.Error OR fbJogMove.Error OR GVL_PressbrakeRuntime.bCamFault;
IF bAnyRamErr THEN
    diJogIdx := GVL_PressbrakeRuntime.diJogSlotIdx;
    IF fbRamAbs.Error THEN GVL_PressbrakeRuntime.astSlotRt[0].diAxisErrorCode := TO_DINT(fbRamAbs.ErrorID);
    ELSIF fbRamChangeVel.Error THEN GVL_PressbrakeRuntime.astSlotRt[0].diAxisErrorCode := TO_DINT(fbRamChangeVel.ErrorID);
    ELSIF fbScaleCorrY1.Error THEN GVL_PressbrakeRuntime.astSlotRt[0].diAxisErrorCode := TO_DINT(fbScaleCorrY1.ErrorID);
    ELSIF fbHaltY1.Error THEN GVL_PressbrakeRuntime.astSlotRt[0].diAxisErrorCode := TO_DINT(fbHaltY1.ErrorID);
    ELSIF fbGearInY2.Error THEN GVL_PressbrakeRuntime.astSlotRt[1].diAxisErrorCode := TO_DINT(fbGearInY2.ErrorID);
    ELSIF fbGearOutY2.Error THEN GVL_PressbrakeRuntime.astSlotRt[1].diAxisErrorCode := TO_DINT(fbGearOutY2.ErrorID);
    ELSIF fbScaleCorrY2.Error THEN GVL_PressbrakeRuntime.astSlotRt[1].diAxisErrorCode := TO_DINT(fbScaleCorrY2.ErrorID);
    ELSIF fbJogMove.Error AND (diJogIdx >= 0) THEN GVL_PressbrakeRuntime.astSlotRt[diJogIdx].diAxisErrorCode := TO_DINT(fbJogMove.ErrorID);
    END_IF
    GVL_PressbrakeRuntime.stSafety.bForceGearOutAll := TRUE; GVL_PressbrakeRuntime.stSafety.bForceStopAll := TRUE;
    diPhase := GVL_Smc606RegisterMap.PHASE_FAULT_STOPPED;
END_IF
GVL_PressbrakeRuntime.diCyclePhaseCode := diPhase; GVL_PressbrakeRuntime.diSubPhaseCode := diSub;
END_PROGRAM
