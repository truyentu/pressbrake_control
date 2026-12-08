(* PRG_MainTask_2ms — Deterministic 2ms (Prio 0) Real-Time Motion & Safety Task *)
(* Strictly ZERO Flash/File I/O calls here (isolated in PRG_StorageTask_250ms). *)

PROGRAM PRG_MainTask_2ms
VAR
    diCmdCode           : DINT := 0;
    diCmdSeq            : DINT := 0;
    diP0                : DINT := 0;
    diP1                : DINT := 0;
    diRes               : DINT := 0;
END_VAR

(* 1. Monotonic 2ms PLC clock tick *)
GVL_PressbrakeRuntime.diPlcMonoMs := GVL_PressbrakeRuntime.diPlcMonoMs + 2;

(* 2. Decode pending HostCmd staged from PRG_CommTask_10ms *)
IF GVL_PressbrakeRuntime.bCommCmdPending THEN
    diCmdCode := GVL_PressbrakeRuntime.diPendingHostCmdCode;
    diCmdSeq := GVL_PressbrakeRuntime.diPendingHostCmdSeq;
    diP0 := GVL_PressbrakeRuntime.diPendingHostCmdParam0;
    diP1 := GVL_PressbrakeRuntime.diPendingHostCmdParam1;
    diRes := GVL_Smc606RegisterMap.CMDRES_OK;

    CASE diCmdCode OF
        GVL_Smc606RegisterMap.CMD_NONE,
        GVL_Smc606RegisterMap.CMD_HEARTBEAT:
            diRes := GVL_Smc606RegisterMap.CMDRES_OK;

        GVL_Smc606RegisterMap.CMD_START_CYCLE:
            IF GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_STO_LATCHED;
            ELSIF NOT GVL_PressbrakeRuntime.stSafety.bAllAxesHomed THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_AXES_NOT_HOMED;
            ELSIF NOT GVL_PressbrakeRuntime.stRecipe.bValid THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_INVALID_PARAMETERS;
            ELSIF (GVL_PressbrakeRuntime.diCyclePhaseCode <> GVL_Smc606RegisterMap.PHASE_IDLE)
                AND (GVL_PressbrakeRuntime.diCyclePhaseCode <> GVL_Smc606RegisterMap.PHASE_COMPLETED)
                AND (GVL_PressbrakeRuntime.diCyclePhaseCode <> GVL_Smc606RegisterMap.PHASE_STOPPED) THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_CYCLE_BUSY;
            ELSE
                GVL_PressbrakeRuntime.bServoEnableMasterReq := TRUE;
                GVL_PressbrakeRuntime.bStartCycleReq := TRUE;
            END_IF

        GVL_Smc606RegisterMap.CMD_REQUEST_STOP:
            GVL_PressbrakeRuntime.bStopCycleReq := TRUE;

        GVL_Smc606RegisterMap.CMD_RESET_FAULTS:
            IF GVL_PressbrakeRuntime.stSafety.bStoppedEvidence
                AND (GVL_PressbrakeRuntime.stSafety.diPedalStateCode = GVL_Smc606RegisterMap.PEDAL_RELEASED)
                AND (NOT GVL_PressbrakeRuntime.stSafety.bAopdBlocked) THEN
                GVL_PressbrakeRuntime.diHwResetPulseMs := 250;
                GVL_PressbrakeRuntime.bResetFaultsReq := TRUE;
            ELSE
                diRes := GVL_Smc606RegisterMap.CMDRES_RESET_PRECONDITION_FAILED;
            END_IF

        GVL_Smc606RegisterMap.CMD_HOME_ALL_AXES:
            IF NOT GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_AXIS_MOVING;
            ELSIF GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_STO_LATCHED;
            ELSE
                GVL_PressbrakeRuntime.bServoEnableMasterReq := TRUE;
                GVL_PressbrakeRuntime.bHomingReq := TRUE;
            END_IF

        GVL_Smc606RegisterMap.CMD_JOG_AXIS:
            IF NOT GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_AXIS_MOVING;
            ELSIF (diP0 = GVL_Smc606RegisterMap.SLOT_IDX_Y1)
                OR (diP0 = GVL_Smc606RegisterMap.SLOT_IDX_Y2) THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_INDEPENDENT_Y_JOG_FORBIDDEN;
            ELSIF (diP0 < -1) OR (diP0 >= GVL_Smc606RegisterMap.SLOT_COUNT) THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_INVALID_PARAMETERS;
            ELSIF (diP0 >= 0) AND (NOT GVL_PressbrakeRuntime.astSlotCfg[diP0].bEnabled) THEN
                diRes := GVL_Smc606RegisterMap.CMDRES_AXIS_UNMAPPED;
            ELSE
                GVL_PressbrakeRuntime.bServoEnableMasterReq := TRUE;
                GVL_PressbrakeRuntime.diJogSlotIdx := diP0;
                GVL_PressbrakeRuntime.diJogTargetUm := diP1;
                GVL_PressbrakeRuntime.bJogReq := TRUE;
            END_IF

        GVL_Smc606RegisterMap.CMD_SET_SIM_PEDAL:
            GVL_PressbrakeRuntime.diSimPedalCode := diP0;

        GVL_Smc606RegisterMap.CMD_SET_SIM_ROBOT_BITS:
            GVL_PressbrakeRuntime.udiSimRobotBits := DINT_TO_UDINT(diP0);

        ELSE
            diRes := GVL_Smc606RegisterMap.CMDRES_UNKNOWN_COMMAND;
    END_CASE

    GVL_PressbrakeRuntime.diHostCmdResultCode := diRes;
    IF diRes = GVL_Smc606RegisterMap.CMDRES_OK THEN
        GVL_PressbrakeRuntime.diPlcAckSeq := diCmdSeq;
    END_IF
    GVL_PressbrakeRuntime.bMainCmdAckToggle := NOT GVL_PressbrakeRuntime.bMainCmdAckToggle;
    GVL_PressbrakeRuntime.bCommCmdPending := FALSE;
END_IF

(* 3. Canonical 6-stage deterministic MainTask pipeline *)
POU_01_SafetyGuard();
POU_02_ScaleAndLatch();
POU_03_BackgaugeAux();
POU_04_SheetFollowerCam();
POU_05_RamCycleAndCell();
POU_06_HardwareCommit();
END_PROGRAM
