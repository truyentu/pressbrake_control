(* PRG_CommTask_10ms — 10ms (Prio 10) Modbus TCP, Atomic DDS Telemetry & RS485 *)
(* Runs Task_EtherNet_ModbusTCPIP, CRC32 Recipe/Config commits & Y1/Y2 RS485. *)

PROGRAM PRG_CommTask_10ms
VAR
    fbRs485Open         : RS485_Open;
    fbRs485Write        : RS485_Write;
    fbRs485Read         : RS485_Read;
    fbRs485Close        : RS485_Close;
    hRs485Com           : __XWORD := 0;
    iRs485State         : INT := 0;
    bRs485TargetY2      : BOOL := FALSE;
    abyRs485Tx          : ARRAY[0..7] OF BYTE;
    abyRs485Rx          : ARRAY[0..31] OF BYTE;
    uiReadBytes         : UINT := 0;
    adiRecipeBuf        : ARRAY[0..30] OF DINT;
    diLastHostCmdSeq    : DINT := 0;
    diLastRecipeSeq     : DINT := 0;
    diLastConfigSeq     : DINT := 0;
    diLastSimRobotReg   : DINT := 0;
    diSimRobotReg       : DINT := 0;
    diCmdSeq, diRecSeq  : DINT := 0;
    diCfgSeq, diRev     : DINT := 0;
    diCnt, i, diBase    : DINT := 0;
    diTorqVal           : DINT := 0;
    udiCalcCrc          : UDINT := 0;
    udiExpCrc           : UDINT := 0;
    wRtuCrc             : WORD := 16#FFFF;
    j, k                : INT := 0;
END_VAR

(* 1. Service Leadshine SMC_Communication Modbus TCP Server *)
Task_EtherNet_ModbusTCPIP(
    IpAddr := GVL_PressbrakeRuntime.sModbusIpAddr,
    ModBusSlaveID := 1,
    TimeOut := T#5000MS,
    m_ConnectNo := 1,
    m_bActive => GVL_PressbrakeRuntime.bModbusTcpActive);

(* 2. Mirror host heartbeat, simulation overrides and command handoff *)
GVL_PressbrakeRuntime.diCoreHeartbeatSeqRx := DDS[GVL_Smc606RegisterMap.DDS_CORE_HEARTBEAT_SEQ];
IF (DDS[GVL_Smc606RegisterMap.DDS_HOST_SIM_PEDAL_CODE] >= GVL_Smc606RegisterMap.PEDAL_RELEASED)
    AND (DDS[GVL_Smc606RegisterMap.DDS_HOST_SIM_PEDAL_CODE] <= GVL_Smc606RegisterMap.PEDAL_EMERGENCY_STOP) THEN
    GVL_PressbrakeRuntime.diSimPedalCode := DDS[GVL_Smc606RegisterMap.DDS_HOST_SIM_PEDAL_CODE];
END_IF
diSimRobotReg := DDS[GVL_Smc606RegisterMap.DDS_HOST_SIM_ROBOT_BITS];
IF diSimRobotReg <> diLastSimRobotReg THEN
    diLastSimRobotReg := diSimRobotReg;
    GVL_PressbrakeRuntime.udiSimRobotBits := DINT_TO_UDINT(diSimRobotReg);
END_IF
GVL_PressbrakeRuntime.udiRobotInBits := GVL_PressbrakeRuntime.udiSimRobotBits;

diCmdSeq := DDS[GVL_Smc606RegisterMap.DDS_HOST_CMD_SEQ];
IF (diCmdSeq <> 0) AND (diCmdSeq <> diLastHostCmdSeq) AND (NOT GVL_PressbrakeRuntime.bCommCmdPending) THEN
    diLastHostCmdSeq := diCmdSeq;
    GVL_PressbrakeRuntime.diPendingHostCmdCode := DDS[GVL_Smc606RegisterMap.DDS_HOST_CMD_CODE];
    GVL_PressbrakeRuntime.diPendingHostCmdSeq := diCmdSeq;
    GVL_PressbrakeRuntime.diPendingHostCmdParam0 := DDS[GVL_Smc606RegisterMap.DDS_HOST_CMD_PARAM0];
    GVL_PressbrakeRuntime.diPendingHostCmdParam1 := DDS[GVL_Smc606RegisterMap.DDS_HOST_CMD_PARAM1];
    GVL_PressbrakeRuntime.bCommCmdPending := TRUE;
END_IF

(* 3. Recipe Commit (DDS[300..331], 31-DINT CRC32) — strictly gated by bStoppedEvidence *)
diRecSeq := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_COMMIT_CMD_SEQ];
IF (diRecSeq <> 0) AND (diRecSeq <> diLastRecipeSeq) THEN
    diLastRecipeSeq := diRecSeq;
    IF NOT GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN
        GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_AXIS_MOVING;
    ELSE
        adiRecipeBuf[0] := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_SEQ_ID];
        FOR i := 0 TO 29 DO
            adiRecipeBuf[1 + i] := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_TRIGGER_MODE + i];
        END_FOR
        udiCalcCrc := FC_ComputeDintCrc32(pDints := ADR(adiRecipeBuf[0]), diCount := 31);
        udiExpCrc := DINT_TO_UDINT(DDS[GVL_Smc606RegisterMap.DDS_RECIPE_EXPECTED_CRC32]);
        IF udiCalcCrc <> udiExpCrc THEN
            GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask := GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask
                OR GVL_Smc606RegisterMap.FAULT_BIT_RECIPE_CRC_FAULT;
            GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_RECIPE_CRC_MISMATCH;
        ELSE
            GVL_PressbrakeRuntime.stRecipe.diSeqId := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_SEQ_ID];
            GVL_PressbrakeRuntime.stRecipe.diTriggerMode := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_TRIGGER_MODE];
            GVL_PressbrakeRuntime.stRecipe.diMuteYUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_MUTE_Y_UM];
            GVL_PressbrakeRuntime.stRecipe.diPinchPointYUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_PINCH_POINT_Y_UM];
            GVL_PressbrakeRuntime.stRecipe.bPinchPauseEnable := (DDS[GVL_Smc606RegisterMap.DDS_RECIPE_PINCH_PAUSE_ENABLE] <> 0);
            GVL_PressbrakeRuntime.stRecipe.diBackgaugeRetractXUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_BACKGAUGE_RETRACT_X_UM];
            GVL_PressbrakeRuntime.stRecipe.diPressSpeedUmS := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_PRESS_SPEED_UM_S];
            GVL_PressbrakeRuntime.stRecipe.diDwellMs := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_DWELL_MS];
            GVL_PressbrakeRuntime.stRecipe.diDecompDistUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_DECOMP_DIST_UM];
            GVL_PressbrakeRuntime.stRecipe.diDecompSpeedUmS := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_DECOMP_SPEED_UM_S];
            GVL_PressbrakeRuntime.stRecipe.diReturnYUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_RETURN_Y_UM];
            GVL_PressbrakeRuntime.stRecipe.diTorqueLimitPermille := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_TORQUE_LIMIT_PERMILLE];
            GVL_PressbrakeRuntime.stRecipe.diSheetThicknessUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_SHEET_THICKNESS_UM];
            GVL_PressbrakeRuntime.stRecipe.diDieVOpeningUm := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_DIE_V_OPENING_UM];
            GVL_PressbrakeRuntime.stRecipe.udiOptionFlags := DINT_TO_UDINT(DDS[GVL_Smc606RegisterMap.DDS_RECIPE_OPTION_FLAGS]);
            GVL_PressbrakeRuntime.stRecipe.udiVerifiedCrc32 := udiCalcCrc;
            FOR i := 0 TO (GVL_Smc606RegisterMap.SLOT_COUNT - 1) DO
                GVL_PressbrakeRuntime.stRecipe.adiTargetPosUm[i] := DDS[GVL_Smc606RegisterMap.DDS_RECIPE_TARGET_POS_UM_BASE + i];
            END_FOR
            GVL_PressbrakeRuntime.stRecipe.bValid := TRUE;
            GVL_PressbrakeRuntime.diTriggerModeCode := GVL_PressbrakeRuntime.stRecipe.diTriggerMode;
            GVL_PressbrakeRuntime.diRs485TorqueCmdPermille := GVL_PressbrakeRuntime.stRecipe.diTorqueLimitPermille;
            GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask := GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask
                AND (NOT GVL_Smc606RegisterMap.FAULT_BIT_RECIPE_CRC_FAULT);
            GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_OK;
            GVL_PressbrakeRuntime.diPlcAckSeq := diRecSeq;
        END_IF
    END_IF
END_IF

(* 4. Config Staging Commit (DDS[500..755], CRC32) — strictly gated by bStoppedEvidence *)
diCfgSeq := DDS[GVL_Smc606RegisterMap.DDS_CONFIG_COMMIT_CMD_SEQ];
IF (diCfgSeq <> 0) AND (diCfgSeq <> diLastConfigSeq) THEN
    diLastConfigSeq := diCfgSeq;
    IF NOT GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN
        GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REJECTED_MOVING;
        GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_AXIS_MOVING;
    ELSE
        diRev := DDS[GVL_Smc606RegisterMap.DDS_CONFIG_REVISION];
        diCnt := DDS[GVL_Smc606RegisterMap.DDS_CONFIG_PAYLOAD_DINT_COUNT];
        IF (diRev < 1) OR (diCnt < 1) OR (diCnt > GVL_Smc606RegisterMap.CONFIG_PAYLOAD_MAX_DINTS) THEN
            GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REJECTED_INVALID;
            GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_CONFIG_LENGTH_INVALID;
        ELSE
            udiCalcCrc := FC_ComputeDintCrc32(
                pDints := ADR(DDS[GVL_Smc606RegisterMap.DDS_CONFIG_PAYLOAD_DINTS_BASE]), diCount := diCnt);
            udiExpCrc := DINT_TO_UDINT(DDS[GVL_Smc606RegisterMap.DDS_CONFIG_EXPECTED_CRC32]);
            IF udiCalcCrc <> udiExpCrc THEN
                GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REJECTED_CRC;
                GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask := GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask
                    OR GVL_Smc606RegisterMap.FAULT_BIT_CONFIG_CRC_FAULT;
                GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_CONFIG_CRC_MISMATCH;
            ELSE
                FOR i := 0 TO (diCnt - 1) DO
                    GVL_PersistentConfig.adiConfigPayload[i] := DDS[GVL_Smc606RegisterMap.DDS_CONFIG_PAYLOAD_DINTS_BASE + i];
                END_FOR
                GVL_PersistentConfig.diRetainMagic := GVL_Smc606RegisterMap.MAGIC_HEADER_VALUE;
                GVL_PersistentConfig.diActiveConfigRevision := diRev;
                GVL_PersistentConfig.diPayloadCount := diCnt;
                GVL_PersistentConfig.udiActiveConfigCrc32 := udiCalcCrc;
                IF DDS[GVL_Smc606RegisterMap.DDS_CONFIG_REHOME_REQUIRED] <> 0 THEN
                    GVL_PersistentConfig.diRehomeRequiredFlag := 1;
                    GVL_PressbrakeRuntime.stSafety.bAllAxesHomed := FALSE;
                    GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REHOME_PENDING;
                ELSE
                    GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_RETAIN_VERIFIED;
                END_IF
                GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask := GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask
                    AND (NOT GVL_Smc606RegisterMap.FAULT_BIT_CONFIG_CRC_FAULT);
                GVL_PressbrakeRuntime.bStorageSaveRequest := TRUE;
                GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_OK;
                GVL_PressbrakeRuntime.diPlcAckSeq := diCfgSeq;
            END_IF
        END_IF
    END_IF
END_IF

(* 5. Atomic DDS[0..192] Telemetry Publish with Torn-Frame Guard (DDS[13] == DDS[192]) *)
GVL_PressbrakeRuntime.diTelemetryFrameSeq := GVL_PressbrakeRuntime.diTelemetryFrameSeq + 1;
DDS[GVL_Smc606RegisterMap.DDS_TELEMETRY_FRAME_SEQ_HEAD] := GVL_PressbrakeRuntime.diTelemetryFrameSeq;
DDS[GVL_Smc606RegisterMap.DDS_MAGIC_HEADER] := GVL_Smc606RegisterMap.MAGIC_HEADER_VALUE;
DDS[GVL_Smc606RegisterMap.DDS_MAP_SCHEMA_VERSION] := GVL_Smc606RegisterMap.MAP_SCHEMA_VERSION;
DDS[GVL_Smc606RegisterMap.DDS_BOOT_COUNTER] := GVL_PersistentConfig.diPersistedBootCounter;
DDS[GVL_Smc606RegisterMap.DDS_PLC_ACK_SEQ] := GVL_PressbrakeRuntime.diPlcAckSeq;
DDS[GVL_Smc606RegisterMap.DDS_CYCLE_PHASE_CODE] := GVL_PressbrakeRuntime.diCyclePhaseCode;
DDS[GVL_Smc606RegisterMap.DDS_SUB_PHASE_CODE] := GVL_PressbrakeRuntime.diSubPhaseCode;
DDS[GVL_Smc606RegisterMap.DDS_TRIGGER_MODE_CODE] := GVL_PressbrakeRuntime.diTriggerModeCode;
DDS[GVL_Smc606RegisterMap.DDS_PEDAL_STATE_CODE] := GVL_PressbrakeRuntime.stSafety.diPedalStateCode;
DDS[GVL_Smc606RegisterMap.DDS_SAFETY_FLAGS] := UDINT_TO_DINT(GVL_PressbrakeRuntime.stSafety.udiSafetyFlags);
DDS[GVL_Smc606RegisterMap.DDS_AUTOMATION_HANDSHAKE_BITS] := UDINT_TO_DINT(
    GVL_PressbrakeRuntime.udiHandshakeOutBits OR GVL_PressbrakeRuntime.udiRobotInBits);
DDS[GVL_Smc606RegisterMap.DDS_ACTIVE_FAULT_BITMASK] := UDINT_TO_DINT(GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask);
DDS[GVL_Smc606RegisterMap.DDS_Y1Y2_SKEW_NM] := GVL_PressbrakeRuntime.stSafety.diY1Y2SkewNm;
DDS[GVL_Smc606RegisterMap.DDS_SCHEMA_FINGERPRINT_CRC32] := UDINT_TO_DINT(GVL_Smc606RegisterMap.SCHEMA_FINGERPRINT_CRC32);
DDS[GVL_Smc606RegisterMap.DDS_HOST_CMD_RESULT_CODE] := GVL_PressbrakeRuntime.diHostCmdResultCode;
DDS[GVL_Smc606RegisterMap.DDS_PLC_MONO_MS] := GVL_PressbrakeRuntime.diPlcMonoMs;

FOR i := 0 TO (GVL_Smc606RegisterMap.SLOT_COUNT - 1) DO
    diBase := GVL_Smc606RegisterMap.DDS_AXIS_TELEMETRY_BASE + (i * GVL_Smc606RegisterMap.AXIS_TELEM_STRIDE_DINTS);
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_CMD_POS_UM] := GVL_PressbrakeRuntime.astSlotRt[i].diCmdPosUm;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_ACT_POS_UM] := GVL_PressbrakeRuntime.astSlotRt[i].diActPosUm;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_MOTOR_EQUIV_UM] := GVL_PressbrakeRuntime.astSlotRt[i].diMotorEquivUm;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_ACT_VEL_UM_S] := GVL_PressbrakeRuntime.astSlotRt[i].diActVelUmS;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_ACT_TORQUE_PERMILLE] := GVL_PressbrakeRuntime.astSlotRt[i].diActTorquePermille;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_AXIS_STATE_CODE] := GVL_PressbrakeRuntime.astSlotRt[i].diAxisStateCode;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_AXIS_ERROR_CODE] := GVL_PressbrakeRuntime.astSlotRt[i].diAxisErrorCode;
    DDS[diBase + GVL_Smc606RegisterMap.AXIS_OFF_SLOT_FLAGS] := UDINT_TO_DINT(GVL_PressbrakeRuntime.astSlotRt[i].udiSlotFlags);
END_FOR

DDS[GVL_Smc606RegisterMap.DDS_CONFIG_READBACK_ACTIVE_REVISION] := GVL_PersistentConfig.diActiveConfigRevision;
DDS[GVL_Smc606RegisterMap.DDS_CONFIG_READBACK_ACTIVE_CRC32] := UDINT_TO_DINT(GVL_PersistentConfig.udiActiveConfigCrc32);
DDS[GVL_Smc606RegisterMap.DDS_CONFIG_READBACK_SYNC_STATE] := GVL_PressbrakeRuntime.diConfigSyncState;
DDS[GVL_Smc606RegisterMap.DDS_TELEMETRY_FRAME_SEQ_TAIL] := GVL_PressbrakeRuntime.diTelemetryFrameSeq;

(* 6. RS485 Servo Torque Limit Write/Read FSM for Y1 (Node 1) & Y2 (Node 2) *)
CASE iRs485State OF
    0:
        fbRs485Open(Baudrate := 38400, ByteSize := 8, StopBits := 0, Parity := 0,
            BufferSize := 128, Timeout := 100, hCom => hRs485Com);
        IF fbRs485Open.Done THEN iRs485State := 10;
        ELSIF fbRs485Open.Error THEN GVL_PressbrakeRuntime.bRs485CommOk := FALSE; END_IF
    10:
        IF bRs485TargetY2 THEN abyRs485Tx[0] := 2; ELSE abyRs485Tx[0] := 1; END_IF
        abyRs485Tx[1] := 16#06; abyRs485Tx[2] := 16#03; abyRs485Tx[3] := 16#0C;
        diTorqVal := LIMIT(100, GVL_PressbrakeRuntime.diRs485TorqueCmdPermille, 1000);
        abyRs485Tx[4] := DINT_TO_BYTE(SHR(diTorqVal, 8) AND 16#FF);
        abyRs485Tx[5] := DINT_TO_BYTE(diTorqVal AND 16#FF);
        wRtuCrc := 16#FFFF;
        FOR j := 0 TO 5 DO
            wRtuCrc := wRtuCrc XOR BYTE_TO_WORD(abyRs485Tx[j]);
            FOR k := 0 TO 7 DO
                IF (wRtuCrc AND 16#0001) <> 0 THEN wRtuCrc := SHR(wRtuCrc, 1) XOR 16#A001;
                ELSE wRtuCrc := SHR(wRtuCrc, 1); END_IF
            END_FOR
        END_FOR
        abyRs485Tx[6] := WORD_TO_BYTE(wRtuCrc AND 16#00FF);
        abyRs485Tx[7] := WORD_TO_BYTE(SHR(wRtuCrc, 8) AND 16#00FF);
        fbRs485Write(hCom := hRs485Com, Senddata := ADR(abyRs485Tx[0]), DataSize := 8);
        IF fbRs485Write.Done THEN iRs485State := 20;
        ELSIF fbRs485Write.Error THEN GVL_PressbrakeRuntime.bRs485CommOk := FALSE; iRs485State := 30; END_IF
    20:
        fbRs485Read(hCom := hRs485Com, Readdata := ADR(abyRs485Rx[0]), DataSize := 32, readSize => uiReadBytes);
        IF fbRs485Read.Done THEN
            IF uiReadBytes >= 6 THEN
                diTorqVal := SHL(BYTE_TO_DINT(abyRs485Rx[4]), 8) OR BYTE_TO_DINT(abyRs485Rx[5]);
                IF bRs485TargetY2 THEN
                    GVL_PressbrakeRuntime.diRs485TorqueActY2 := diTorqVal;
                    GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y2].diActTorquePermille := diTorqVal;
                ELSE
                    GVL_PressbrakeRuntime.diRs485TorqueActY1 := diTorqVal;
                    GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].diActTorquePermille := diTorqVal;
                END_IF
                GVL_PressbrakeRuntime.bRs485CommOk := TRUE;
            END_IF
            bRs485TargetY2 := NOT bRs485TargetY2;
            iRs485State := 10;
        ELSIF fbRs485Read.Error THEN
            GVL_PressbrakeRuntime.bRs485CommOk := FALSE;
            iRs485State := 30;
        END_IF
    30:
        fbRs485Close(hCom := hRs485Com);
        IF fbRs485Close.Done OR fbRs485Close.Error THEN iRs485State := 0; END_IF
END_CASE
END_PROGRAM
