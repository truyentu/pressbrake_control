(* POU_04_SheetFollowerCam — Dynamic Electronic Cam for Sheet Followers SF1/SF2 *)
(* Follows Leadshine CAMOrder pattern (DUT_CAMTABLE + MC_CAM_REF + MC_CamIn/Out). *)
(* Tracks Y1->SF1 (Slot 9) and Y2->SF2 (Slot 10) based on thickness & Die V-opening. *)

PROGRAM POU_04_SheetFollowerCam
VAR
    stCamTable          : DUT_CAMTABLE;
    stCamRef            : MC_CAM_REF;
    fbCamSel1           : MC_CamTableSelect;
    fbCamSel2           : MC_CamTableSelect;
    fbCamIn1            : MC_CamIn;
    fbCamIn2            : MC_CamIn;
    fbCamOut1           : MC_CamOut;
    fbCamOut2           : MC_CamOut;
    pY1, pY2            : POINTER TO AXIS_REF_SM3 := 0;
    pSf1, pSf2          : POINTER TO AXIS_REF_SM3 := 0;
    iCamState           : INT := 0;
    k                   : INT := 0;
    diLastRecipeSeq     : DINT := -1;
    bOptEnabled         : BOOL := FALSE;
    bSf1Active          : BOOL := FALSE;
    bSf2Active          : BOOL := FALSE;
    bDisengageReq       : BOOL := FALSE;
    bSf1Engaged         : BOOL := FALSE;
    bSf2Engaged         : BOOL := FALSE;
    bCamOut1Exec        : BOOL := FALSE;
    bCamOut2Exec        : BOOL := FALSE;
    bSelectExec         : BOOL := FALSE;
    bCamInExec          : BOOL := FALSE;
    bAnyCamErr          : BOOL := FALSE;
    lrMinY, lrMaxY      : LREAL := 0.0;
    lrHalfV, lrThick    : LREAL := 0.0;
    lrLever, lrFrac     : LREAL := 0.0;
    lrMasterMm, lrPen   : LREAL := 0.0;
    lrAngleDeg, lrMaxDeg: LREAL := 0.0;
END_VAR

pY1 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_Y1];
pY2 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_Y2];
pSf1 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_SF1];
pSf2 := GVL_PressbrakeRuntime.apAxisRef[GVL_Smc606RegisterMap.SLOT_IDX_SF2];

bOptEnabled := (GVL_PressbrakeRuntime.stRecipe.udiOptionFlags
    AND GVL_Smc606RegisterMap.RECIPE_OPT_SHEET_FOLLOWER_ENABLE) <> 0;
bSf1Active := GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_SF1].bEnabled
    AND (pY1 <> 0) AND (pSf1 <> 0);
bSf2Active := GVL_PressbrakeRuntime.astSlotCfg[GVL_Smc606RegisterMap.SLOT_IDX_SF2].bEnabled
    AND (pY2 <> 0) AND (pSf2 <> 0);

bDisengageReq := GVL_PressbrakeRuntime.stSafety.bForceGearOutAll
    OR GVL_PressbrakeRuntime.stSafety.bForceStopAll
    OR (NOT bOptEnabled)
    OR (NOT GVL_PressbrakeRuntime.bCamEngageReq);

(* 1. Outer-level MC_CamOut management: always execute & release Execute := FALSE on Done *)
IF bDisengageReq THEN
    IF bSf1Engaged THEN bCamOut1Exec := TRUE; END_IF
    IF bSf2Engaged THEN bCamOut2Exec := TRUE; END_IF
    bSelectExec := FALSE;
    bCamInExec := FALSE;
    iCamState := 0;
END_IF

IF pSf1 <> 0 THEN
    fbCamOut1(Slave := pSf1^, Execute := bCamOut1Exec);
END_IF
IF fbCamOut1.Done OR fbCamOut1.Error THEN
    bCamOut1Exec := FALSE;
    bSf1Engaged := FALSE;
END_IF

IF pSf2 <> 0 THEN
    fbCamOut2(Slave := pSf2^, Execute := bCamOut2Exec);
END_IF
IF fbCamOut2.Done OR fbCamOut2.Error THEN
    bCamOut2Exec := FALSE;
    bSf2Engaged := FALSE;
END_IF

(* 2. Rebuild dynamic DUT_CAMTABLE whenever active recipe changes *)
IF GVL_PressbrakeRuntime.stRecipe.bValid
    AND (GVL_PressbrakeRuntime.stRecipe.diSeqId <> diLastRecipeSeq) THEN
    lrMinY := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[GVL_Smc606RegisterMap.SLOT_IDX_Y1]) / 1000.0;
    lrMaxY := DINT_TO_LREAL(GVL_PressbrakeRuntime.stRecipe.diPinchPointYUm) / 1000.0;
    IF lrMaxY <= (lrMinY + 0.5) THEN
        lrMaxY := lrMinY + 10.0;
    END_IF

    lrHalfV := LINT_TO_LREAL(DINT_TO_LINT(GVL_PressbrakeRuntime.stRecipe.diDieVOpeningUm)) / 2000.0;
    IF lrHalfV < 4.0 THEN lrHalfV := 4.0; END_IF
    lrThick := LINT_TO_LREAL(DINT_TO_LINT(GVL_PressbrakeRuntime.stRecipe.diSheetThicknessUm)) / 1000.0;
    IF lrThick < 0.5 THEN lrThick := 0.5; END_IF
    lrLever := lrHalfV + (0.5 * lrThick);
    lrMaxDeg := 0.0;

    FOR k := 0 TO 8 DO
        lrFrac := INT_TO_LREAL(k) / 8.0;
        lrMasterMm := lrMinY + ((lrMaxY - lrMinY) * lrFrac);
        lrPen := lrMaxY - lrMasterMm;
        IF lrPen < 0.0 THEN lrPen := 0.0; END_IF
        lrAngleDeg := ATAN(lrPen / lrLever) * 57.2957795;
        IF lrAngleDeg > 85.0 THEN lrAngleDeg := 85.0; END_IF
        IF lrAngleDeg > lrMaxDeg THEN lrMaxDeg := lrAngleDeg; END_IF
        stCamTable.Table[k][0] := LREAL_TO_REAL(lrMasterMm);
        stCamTable.Table[k][1] := LREAL_TO_REAL(lrAngleDeg);
    END_FOR

    IF lrMaxDeg < 1.0 THEN lrMaxDeg := 1.0; END_IF
    stCamTable.fEditorMasterMin := LREAL_TO_REAL(lrMinY);
    stCamTable.fEditorMasterMax := LREAL_TO_REAL(lrMaxY);
    stCamTable.fTableMasterMin := LREAL_TO_REAL(lrMinY);
    stCamTable.fTableMasterMax := LREAL_TO_REAL(lrMaxY);
    stCamTable.fEditorSlaveMin := 0.0;
    stCamTable.fEditorSlaveMax := LREAL_TO_REAL(lrMaxDeg);
    stCamTable.fTableSlaveMin := 0.0;
    stCamTable.fTableSlaveMax := LREAL_TO_REAL(lrMaxDeg);

    stCamRef.byType := 2;
    stCamRef.byVarType := 5;
    stCamRef.nTappets := 0;
    stCamRef.strCAMName := 'SF_CAM';
    stCamRef.pce := ADR(stCamTable);
    stCamRef.nElements := 9;
    stCamRef.xStart := LREAL_TO_REAL(lrMinY);
    stCamRef.xEnd := LREAL_TO_REAL(lrMaxY);
    diLastRecipeSeq := GVL_PressbrakeRuntime.stRecipe.diSeqId;
END_IF

(* 3. Sheet Follower Cam Select & Engage FSM *)
IF (NOT bDisengageReq) AND (bSf1Active OR bSf2Active) THEN
    CASE iCamState OF
        0:
            GVL_PressbrakeRuntime.bCamFault := FALSE;
            GVL_PressbrakeRuntime.diCamErrorId := 0;
            bSelectExec := TRUE;
            bCamInExec := FALSE;
            iCamState := 10;
        10:
            IF ((NOT bSf1Active) OR fbCamSel1.Done) AND ((NOT bSf2Active) OR fbCamSel2.Done) THEN
                bCamInExec := TRUE;
                iCamState := 20;
            END_IF
        20:
            IF bSf1Active AND fbCamIn1.InSync THEN bSf1Engaged := TRUE; END_IF
            IF bSf2Active AND fbCamIn2.InSync THEN bSf2Engaged := TRUE; END_IF
    END_CASE
END_IF

IF bSf1Active THEN
    fbCamSel1(Master := pY1^, Slave := pSf1^, CamTable := stCamRef, Execute := bSelectExec,
        Periodic := FALSE, MasterAbsolute := TRUE, SlaveAbsolute := TRUE);
    fbCamIn1(Master := pY1^, Slave := pSf1^, Execute := bCamInExec,
        MasterOffset := 0.0, SlaveOffset := 0.0, MasterScaling := 1.0, SlaveScaling := 1.0,
        CamTableID := fbCamSel1.CamTableID, VelocityDiff := 150.0,
        Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
END_IF
IF bSf2Active THEN
    fbCamSel2(Master := pY2^, Slave := pSf2^, CamTable := stCamRef, Execute := bSelectExec,
        Periodic := FALSE, MasterAbsolute := TRUE, SlaveAbsolute := TRUE);
    fbCamIn2(Master := pY2^, Slave := pSf2^, Execute := bCamInExec,
        MasterOffset := 0.0, SlaveOffset := 0.0, MasterScaling := 1.0, SlaveScaling := 1.0,
        CamTableID := fbCamSel2.CamTableID, VelocityDiff := 150.0,
        Acceleration := 1000.0, Deceleration := 1000.0, Jerk := 4000.0);
END_IF

GVL_PressbrakeRuntime.bCamInSync := ((NOT bSf1Active) OR bSf1Engaged)
    AND ((NOT bSf2Active) OR bSf2Engaged) AND (NOT bDisengageReq);

(* 4. Fail-closed error capture across all Cam FBs via TO_DINT *)
bAnyCamErr := fbCamSel1.Error OR fbCamSel2.Error OR fbCamIn1.Error OR fbCamIn2.Error
    OR fbCamOut1.Error OR fbCamOut2.Error;
IF bAnyCamErr THEN
    GVL_PressbrakeRuntime.bCamFault := TRUE;
    IF fbCamSel1.Error THEN
        GVL_PressbrakeRuntime.diCamErrorId := TO_DINT(fbCamSel1.ErrorID);
        GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_SF1].diAxisErrorCode := TO_DINT(fbCamSel1.ErrorID);
    ELSIF fbCamIn1.Error THEN
        GVL_PressbrakeRuntime.diCamErrorId := TO_DINT(fbCamIn1.ErrorID);
        GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_SF1].diAxisErrorCode := TO_DINT(fbCamIn1.ErrorID);
    ELSIF fbCamOut1.Error THEN
        GVL_PressbrakeRuntime.diCamErrorId := TO_DINT(fbCamOut1.ErrorID);
        GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_SF1].diAxisErrorCode := TO_DINT(fbCamOut1.ErrorID);
    ELSIF fbCamSel2.Error THEN
        GVL_PressbrakeRuntime.diCamErrorId := TO_DINT(fbCamSel2.ErrorID);
        GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_SF2].diAxisErrorCode := TO_DINT(fbCamSel2.ErrorID);
    ELSIF fbCamIn2.Error THEN
        GVL_PressbrakeRuntime.diCamErrorId := TO_DINT(fbCamIn2.ErrorID);
        GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_SF2].diAxisErrorCode := TO_DINT(fbCamIn2.ErrorID);
    ELSIF fbCamOut2.Error THEN
        GVL_PressbrakeRuntime.diCamErrorId := TO_DINT(fbCamOut2.ErrorID);
        GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_SF2].diAxisErrorCode := TO_DINT(fbCamOut2.ErrorID);
    END_IF
    bSelectExec := FALSE;
    bCamInExec := FALSE;
    iCamState := 0;
    GVL_PressbrakeRuntime.bCamEngageReq := FALSE;
END_IF
END_PROGRAM
