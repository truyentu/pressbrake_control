(* POU_03_BackgaugeAux — Safe-X-First Anti-Collision, Backlash Comp, H2 Retract & CAN0 Crown *)
(* Manages Slots 2..8: X, R, Z1, Z2, CROWN (CAN0 PDO or 5-axis DB25), X2, R2.               *)

PROGRAM POU_03_BackgaugeAux
VAR
    iBgState, iRetractState : INT := 0;
    bNeedSafeX, bNeedBacklash, bAllDone, bCrownReady, bAnyMoveErr : BOOL := FALSE;
    diTgtX, diTgtX2, diTgtCrown, diPreX, diPreX2, diRetractX, diRetractX2 : DINT := 0;
    fbMoveX, fbMoveR, fbMoveZ1, fbMoveZ2 : MC_MoveAbsolute;
    fbMoveCrownDb25, fbMoveX2, fbMoveR2 : MC_MoveAbsolute;
    pX, pR, pZ1, pZ2, pCrown, pX2, pR2 : POINTER TO AXIS_REF_SM3 := 0;
END_VAR

pX := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_X];
pR := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_R];
pZ1 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_Z1];
pZ2 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_Z2];
pCrown := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_CROWN];
pX2 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_X2];
pR2 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_R2];

(* 1. Safety abort guard: reset all move blocks immediately on bForceStopAll *)
IF GVL_PressbrakeRuntime.stSafety.bForceStopAll OR (NOT GVL_PressbrakeRuntime.stSafety.bAllAxesHomed) THEN
    IF pX <> 0 THEN fbMoveX(Axis := pX^, Execute := FALSE); END_IF
    IF pR <> 0 THEN fbMoveR(Axis := pR^, Execute := FALSE); END_IF
    IF pZ1 <> 0 THEN fbMoveZ1(Axis := pZ1^, Execute := FALSE); END_IF
    IF pZ2 <> 0 THEN fbMoveZ2(Axis := pZ2^, Execute := FALSE); END_IF
    IF pCrown <> 0 THEN fbMoveCrownDb25(Axis := pCrown^, Execute := FALSE); END_IF
    IF pX2 <> 0 THEN fbMoveX2(Axis := pX2^, Execute := FALSE); END_IF
    IF pR2 <> 0 THEN fbMoveR2(Axis := pR2^, Execute := FALSE); END_IF
    iBgState := 0; iRetractState := 0;
    GVL_PressbrakeRuntime.bBgPositionDone := FALSE; GVL_PressbrakeRuntime.bPinchRetractDone := FALSE;
    RETURN;
END_IF

(* 2. Safe-X-First Backgauge & Crowning Positioning FSM *)
CASE iBgState OF
    0:
        IF GVL_PressbrakeRuntime.bBgPositionReq THEN
            GVL_PressbrakeRuntime.bBgPositionDone := FALSE; GVL_PressbrakeRuntime.bBgFault := FALSE;
            diTgtX := GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_X];
            diTgtX2 := GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_X2];
            diTgtCrown := GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_CROWN];

            (* Delta-X mechanical skew guard when 6-axis X2 is enabled *)
            IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].bEnabled
                AND (ABS(diTgtX - diTgtX2) > GVL_PressbrakeRuntime.diMaxDeltaXUm) THEN
                GVL_PressbrakeRuntime.bBgFault := TRUE;
                GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_INVALID_PARAMETERS;
                GVL_PressbrakeRuntime.bBgPositionReq := FALSE;
                RETURN;
            END_IF

            (* Check if R/R2 or Z1/Z2 target changes while X is inside die collision zone *)
            bNeedSafeX :=
                (GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X].diActPosUm < GVL_PressbrakeRuntime.diSafeZoneXUm)
                AND ((ABS(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_R]
                        - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_R].diActPosUm) > GVL_PressbrakeRuntime.diInPosWindowUm)
                    OR (ABS(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_Z1]
                        - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Z1].diActPosUm) > GVL_PressbrakeRuntime.diInPosWindowUm)
                    OR (ABS(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_Z2]
                        - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Z2].diActPosUm) > GVL_PressbrakeRuntime.diInPosWindowUm)
                    OR (GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_R2].bEnabled
                        AND (ABS(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_R2]
                            - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_R2].diActPosUm) > GVL_PressbrakeRuntime.diInPosWindowUm)));
            IF bNeedSafeX THEN iBgState := 10; ELSE iBgState := 20; END_IF
        END_IF
    10:
        (* Step 1 (Safe-X-First): retract X & X2 out of die zone before moving R/Z *)
        bAllDone := TRUE;
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].bEnabled AND (pX <> 0) THEN
            fbMoveX(Axis := pX^, Execute := TRUE, Position := DINT_TO_LREAL(GVL_PressbrakeRuntime.diSafeZoneXUm) / 1000.0,
                Velocity := 250.0, Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].bEnabled AND (pX2 <> 0) THEN
            fbMoveX2(Axis := pX2^, Execute := TRUE, Position := DINT_TO_LREAL(GVL_PressbrakeRuntime.diSafeZoneXUm) / 1000.0,
                Velocity := 250.0, Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX2.Done;
        END_IF
        IF bAllDone THEN
            IF pX <> 0 THEN fbMoveX(Axis := pX^, Execute := FALSE); END_IF
            IF pX2 <> 0 THEN fbMoveX2(Axis := pX2^, Execute := FALSE); END_IF
            iBgState := 20;
        END_IF
    20:
        (* Step 2: Move R, R2, Z1, Z2 and dual-mode 7th-axis CROWN (CAN0 PDO or DB25) *)
        bAllDone := TRUE;
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_R].bEnabled AND (pR <> 0) THEN
            fbMoveR(Axis := pR^, Execute := TRUE, Position := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_R]) / 1000.0,
                Velocity := 120.0, Acceleration := 600.0, Deceleration := 600.0, Jerk := 2000.0);
            bAllDone := bAllDone AND fbMoveR.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_R2].bEnabled AND (pR2 <> 0) THEN
            fbMoveR2(Axis := pR2^, Execute := TRUE, Position := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_R2]) / 1000.0,
                Velocity := 120.0, Acceleration := 600.0, Deceleration := 600.0, Jerk := 2000.0);
            bAllDone := bAllDone AND fbMoveR2.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_Z1].bEnabled AND (pZ1 <> 0) THEN
            fbMoveZ1(Axis := pZ1^, Execute := TRUE, Position := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_Z1]) / 1000.0,
                Velocity := 300.0, Acceleration := 1200.0, Deceleration := 1200.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveZ1.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_Z2].bEnabled AND (pZ2 <> 0) THEN
            fbMoveZ2(Axis := pZ2^, Execute := TRUE, Position := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_Z2]) / 1000.0,
                Velocity := 300.0, Acceleration := 1200.0, Deceleration := 1200.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveZ2.Done;
        END_IF
        bCrownReady := TRUE;
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_CROWN].bEnabled THEN
            IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_CROWN].bIsDb25Axis AND (pCrown <> 0) THEN
                fbMoveCrownDb25(Axis := pCrown^, Execute := TRUE, Position := DINT_TO_LREAL(diTgtCrown) / 1000.0,
                    Velocity := 20.0, Acceleration := 100.0, Deceleration := 100.0, Jerk := 500.0);
                bCrownReady := fbMoveCrownDb25.Done;
            ELSE
                GVL_PressbrakeRuntime.diCrownCanTargetPosUm := diTgtCrown;
                GVL_PressbrakeRuntime.wCrownCanControlWord := 16#003F;
                GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_CROWN].diCmdPosUm := diTgtCrown;
                GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_CROWN].diActPosUm := GVL_PressbrakeRuntime.diCrownCanActualPosUm;
                bCrownReady := ((GVL_PressbrakeRuntime.wCrownCanStatusWord AND 16#0400) <> 0)
                    AND (ABS(GVL_PressbrakeRuntime.diCrownCanActualPosUm - diTgtCrown) <= GVL_PressbrakeRuntime.diInPosWindowUm);
            END_IF
        END_IF
        IF bAllDone AND bCrownReady THEN
            IF pR <> 0 THEN fbMoveR(Axis := pR^, Execute := FALSE); END_IF
            IF pR2 <> 0 THEN fbMoveR2(Axis := pR2^, Execute := FALSE); END_IF
            IF pZ1 <> 0 THEN fbMoveZ1(Axis := pZ1^, Execute := FALSE); END_IF
            IF pZ2 <> 0 THEN fbMoveZ2(Axis := pZ2^, Execute := FALSE); END_IF
            IF pCrown <> 0 THEN fbMoveCrownDb25(Axis := pCrown^, Execute := FALSE); END_IF
            bNeedBacklash :=
                ((GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diBacklashCompUm > 0)
                    AND (diTgtX < GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X].diActPosUm))
                OR (GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].bEnabled
                    AND (GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diBacklashCompUm > 0)
                    AND (diTgtX2 < GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X2].diActPosUm));
            IF bNeedBacklash THEN iBgState := 30; ELSE iBgState := 40; END_IF
        END_IF
    30:
        (* Step 3a: Unidirectional backlash pre-approach clamped >= diSoftLimitMinUm *)
        diPreX := diTgtX - GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diBacklashCompUm;
        IF diPreX < GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diSoftLimitMinUm THEN
            diPreX := GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diSoftLimitMinUm;
        END_IF
        diPreX2 := diTgtX2 - GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diBacklashCompUm;
        IF diPreX2 < GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diSoftLimitMinUm THEN
            diPreX2 := GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diSoftLimitMinUm;
        END_IF
        bAllDone := TRUE;
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].bEnabled AND (pX <> 0) THEN
            fbMoveX(Axis := pX^, Execute := TRUE, Position := DINT_TO_LREAL(diPreX) / 1000.0,
                Velocity := 250.0, Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].bEnabled AND (pX2 <> 0) THEN
            fbMoveX2(Axis := pX2^, Execute := TRUE, Position := DINT_TO_LREAL(diPreX2) / 1000.0,
                Velocity := 250.0, Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX2.Done;
        END_IF
        IF bAllDone THEN
            IF pX <> 0 THEN fbMoveX(Axis := pX^, Execute := FALSE); END_IF
            IF pX2 <> 0 THEN fbMoveX2(Axis := pX2^, Execute := FALSE); END_IF
            iBgState := 40;
        END_IF
    40:
        (* Step 3b: Final approach of X & X2 to recipe target *)
        bAllDone := TRUE;
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].bEnabled AND (pX <> 0) THEN
            fbMoveX(Axis := pX^, Execute := TRUE, Position := DINT_TO_LREAL(diTgtX) / 1000.0,
                Velocity := 250.0, Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].bEnabled AND (pX2 <> 0) THEN
            fbMoveX2(Axis := pX2^, Execute := TRUE, Position := DINT_TO_LREAL(diTgtX2) / 1000.0,
                Velocity := 250.0, Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX2.Done;
        END_IF
        IF bAllDone THEN
            IF pX <> 0 THEN fbMoveX(Axis := pX^, Execute := FALSE); END_IF
            IF pX2 <> 0 THEN fbMoveX2(Axis := pX2^, Execute := FALSE); END_IF
            GVL_PressbrakeRuntime.bBgPositionDone := TRUE; GVL_PressbrakeRuntime.bBgPositionReq := FALSE; iBgState := 0;
        END_IF
END_CASE

(* 3. H2 PinchPoint Backgauge Retract (+diBackgaugeRetractXUm clamped <= diSoftLimitMaxUm) *)
CASE iRetractState OF
    0:
        IF GVL_PressbrakeRuntime.bPinchRetractReq AND (iBgState = 0) THEN
            GVL_PressbrakeRuntime.bPinchRetractDone := FALSE;
            IF GVL_PressbrakeRuntime.stRecipe.diBackgaugeRetractXUm <= 0 THEN
                GVL_PressbrakeRuntime.bPinchRetractDone := TRUE; GVL_PressbrakeRuntime.bPinchRetractReq := FALSE;
            ELSE
                diRetractX := GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X].diActPosUm + GVL_PressbrakeRuntime.stRecipe.diBackgaugeRetractXUm;
                IF (GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diSoftLimitMaxUm > 0)
                    AND (diRetractX > GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diSoftLimitMaxUm) THEN
                    diRetractX := GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].diSoftLimitMaxUm;
                END_IF
                diRetractX2 := GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X2].diActPosUm + GVL_PressbrakeRuntime.stRecipe.diBackgaugeRetractXUm;
                IF (GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diSoftLimitMaxUm > 0)
                    AND (diRetractX2 > GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diSoftLimitMaxUm) THEN
                    diRetractX2 := GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].diSoftLimitMaxUm;
                END_IF
                iRetractState := 10;
            END_IF
        END_IF
    10:
        bAllDone := TRUE;
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X].bEnabled AND (pX <> 0) THEN
            fbMoveX(Axis := pX^, Execute := TRUE, Position := DINT_TO_LREAL(diRetractX) / 1000.0,
                Velocity := 250.0, Acceleration := 1200.0, Deceleration := 1200.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX.Done;
        END_IF
        IF GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_X2].bEnabled AND (pX2 <> 0) THEN
            fbMoveX2(Axis := pX2^, Execute := TRUE, Position := DINT_TO_LREAL(diRetractX2) / 1000.0,
                Velocity := 250.0, Acceleration := 1200.0, Deceleration := 1200.0, Jerk := 4000.0);
            bAllDone := bAllDone AND fbMoveX2.Done;
        END_IF
        IF bAllDone THEN
            IF pX <> 0 THEN fbMoveX(Axis := pX^, Execute := FALSE); END_IF
            IF pX2 <> 0 THEN fbMoveX2(Axis := pX2^, Execute := FALSE); END_IF
            GVL_PressbrakeRuntime.bPinchRetractDone := TRUE; GVL_PressbrakeRuntime.bPinchRetractReq := FALSE; iRetractState := 0;
        END_IF
END_CASE

(* 4. Surface ALL 7 MC_MoveAbsolute errors via TO_DINT and unwind FSM cleanly *)
bAnyMoveErr := fbMoveX.Error OR fbMoveR.Error OR fbMoveZ1.Error OR fbMoveZ2.Error OR fbMoveCrownDb25.Error OR fbMoveX2.Error OR fbMoveR2.Error;
IF bAnyMoveErr THEN
    GVL_PressbrakeRuntime.bBgFault := TRUE;
    IF fbMoveX.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X].diAxisErrorCode := TO_DINT(fbMoveX.ErrorID); END_IF
    IF fbMoveR.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_R].diAxisErrorCode := TO_DINT(fbMoveR.ErrorID); END_IF
    IF fbMoveZ1.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Z1].diAxisErrorCode := TO_DINT(fbMoveZ1.ErrorID); END_IF
    IF fbMoveZ2.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Z2].diAxisErrorCode := TO_DINT(fbMoveZ2.ErrorID); END_IF
    IF fbMoveCrownDb25.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_CROWN].diAxisErrorCode := TO_DINT(fbMoveCrownDb25.ErrorID); END_IF
    IF fbMoveX2.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_X2].diAxisErrorCode := TO_DINT(fbMoveX2.ErrorID); END_IF
    IF fbMoveR2.Error THEN GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_R2].diAxisErrorCode := TO_DINT(fbMoveR2.ErrorID); END_IF
    IF pX <> 0 THEN fbMoveX(Axis := pX^, Execute := FALSE); END_IF
    IF pR <> 0 THEN fbMoveR(Axis := pR^, Execute := FALSE); END_IF
    IF pZ1 <> 0 THEN fbMoveZ1(Axis := pZ1^, Execute := FALSE); END_IF
    IF pZ2 <> 0 THEN fbMoveZ2(Axis := pZ2^, Execute := FALSE); END_IF
    IF pCrown <> 0 THEN fbMoveCrownDb25(Axis := pCrown^, Execute := FALSE); END_IF
    IF pX2 <> 0 THEN fbMoveX2(Axis := pX2^, Execute := FALSE); END_IF
    IF pR2 <> 0 THEN fbMoveR2(Axis := pR2^, Execute := FALSE); END_IF
    GVL_PressbrakeRuntime.bBgPositionReq := FALSE; GVL_PressbrakeRuntime.bPinchRetractReq := FALSE;
    iBgState := 0; iRetractState := 0;
END_IF
END_PROGRAM
