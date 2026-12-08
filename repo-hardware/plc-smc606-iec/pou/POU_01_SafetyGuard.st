(* POU_01_SafetyGuard — MainTask (2ms, Prio 0) First-Scan Safety Interlock POU *)
(* Enforces Playbook Rules #4 (Cross-Axis Hard Limits/Alarms), #6 (Active-Low IN[]), *)
(* #7 (32-bit Retain CRC32 Boot Audit), Gantry Skew, Belt Slip, AOPD & Watchdog.     *)

PROGRAM POU_01_SafetyGuard
VAR
    i               : DINT := 0;
    udiCalcCrc      : UDINT := 0;
    udiLiveFaults   : UDINT := 0;
    udiSafeFlags    : UDINT := 0;
    diSlipY1Um      : DINT := 0;
    diSlipY2Um      : DINT := 0;
    bAopdWindow     : BOOL := FALSE;
    bIsMoving       : BOOL := FALSE;
    bResetAllowed   : BOOL := FALSE;
END_VAR

(* 1. First-scan Boot Counter & Persistent Retain 32-bit CRC32 Audit *)
IF NOT GVL_PressbrakeRuntime.stSafety.bBootChecked THEN
    GVL_PersistentConfig.diPersistedBootCounter := GVL_PersistentConfig.diPersistedBootCounter + 1;
    GVL_PressbrakeRuntime.stSafety.diCriticalSkewTripNm := GVL_PersistentConfig.diCriticalSkewTripNm;
    GVL_PressbrakeRuntime.stSafety.diMaxBeltSlipUm := GVL_PersistentConfig.diMaxBeltSlipUm;
    GVL_PressbrakeRuntime.stSafety.diWatchdogTimeoutMs := GVL_PersistentConfig.diWatchdogTimeoutMs;

    IF GVL_PersistentConfig.diRetainMagic = GVL_Smc606RegisterMap.MAGIC_HEADER_VALUE THEN
        IF (GVL_PersistentConfig.diPayloadCount >= 1)
            AND (GVL_PersistentConfig.diPayloadCount <= GVL_Smc606RegisterMap.CONFIG_PAYLOAD_MAX_DINTS) THEN
            udiCalcCrc := FC_ComputeDintCrc32(
                pDints := ADR(GVL_PersistentConfig.adiConfigPayload[0]),
                diCount := GVL_PersistentConfig.diPayloadCount);
            IF udiCalcCrc = GVL_PersistentConfig.udiActiveConfigCrc32 THEN
                GVL_PressbrakeRuntime.stSafety.bRetainValid := TRUE;
                GVL_PressbrakeRuntime.stSafety.bAllAxesHomed := (GVL_PersistentConfig.diRehomeRequiredFlag = 0);
                IF GVL_PressbrakeRuntime.stSafety.bAllAxesHomed THEN
                    GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_RETAIN_VERIFIED;
                ELSE
                    GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REHOME_PENDING;
                END_IF
            ELSE
                GVL_PressbrakeRuntime.stSafety.bRetainValid := FALSE;
                GVL_PressbrakeRuntime.stSafety.bAllAxesHomed := FALSE;
                GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REJECTED_CRC;
                GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask :=
                    GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask OR GVL_Smc606RegisterMap.FAULT_BIT_CONFIG_CRC_FAULT;
            END_IF
        ELSE
            GVL_PressbrakeRuntime.stSafety.bRetainValid := FALSE;
            GVL_PressbrakeRuntime.stSafety.bAllAxesHomed := FALSE;
            GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_REJECTED_INVALID;
            GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask :=
                GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask OR GVL_Smc606RegisterMap.FAULT_BIT_CONFIG_CRC_FAULT;
        END_IF
    ELSE
        GVL_PressbrakeRuntime.stSafety.bRetainValid := FALSE;
        GVL_PressbrakeRuntime.stSafety.bAllAxesHomed := FALSE;
        GVL_PressbrakeRuntime.diConfigSyncState := GVL_Smc606RegisterMap.CFGSYNC_DEFAULT_BOOT;
    END_IF

    GVL_PressbrakeRuntime.stSafety.bBootChecked := TRUE;
END_IF

(* 2. Active-Low IN[0..23] Decoding (Playbook Rule #6: TRUE = Active Low) *)
(* IN[0]: E-Stop NC, IN[1]: STO FB NC, IN[2]: AOPD OSSD NC, IN[3]: GuardDoor NC *)
(* IN[4]: Pedal ReadyMid NO, IN[5]: Pedal DownBend NO, IN[6]: Pedal AntiPanic NC *)
GVL_PressbrakeRuntime.stSafety.bEStopActive := NOT IN[0];
GVL_PressbrakeRuntime.stSafety.bStoFeedbackOk := IN[1];
GVL_PressbrakeRuntime.stSafety.bAopdBlocked := NOT IN[2];
GVL_PressbrakeRuntime.stSafety.bGuardDoorOpen := NOT IN[3];
GVL_PressbrakeRuntime.stSafety.bPedalReadyMid := IN[4];
GVL_PressbrakeRuntime.stSafety.bPedalDownBend := IN[5];
GVL_PressbrakeRuntime.stSafety.bPedalAntiPanic := NOT IN[6];

IF (GVL_PressbrakeRuntime.diSimPedalCode >= GVL_Smc606RegisterMap.PEDAL_RELEASED)
    AND (GVL_PressbrakeRuntime.diSimPedalCode <= GVL_Smc606RegisterMap.PEDAL_EMERGENCY_STOP) THEN
    GVL_PressbrakeRuntime.stSafety.diPedalStateCode := GVL_PressbrakeRuntime.diSimPedalCode;
ELSIF GVL_PressbrakeRuntime.stSafety.bPedalAntiPanic THEN
    GVL_PressbrakeRuntime.stSafety.diPedalStateCode := GVL_Smc606RegisterMap.PEDAL_EMERGENCY_STOP;
ELSIF GVL_PressbrakeRuntime.stSafety.bPedalDownBend THEN
    GVL_PressbrakeRuntime.stSafety.diPedalStateCode := GVL_Smc606RegisterMap.PEDAL_DOWN_BEND;
ELSIF GVL_PressbrakeRuntime.stSafety.bPedalReadyMid THEN
    GVL_PressbrakeRuntime.stSafety.diPedalStateCode := GVL_Smc606RegisterMap.PEDAL_READY_MID;
ELSE
    GVL_PressbrakeRuntime.stSafety.diPedalStateCode := GVL_Smc606RegisterMap.PEDAL_RELEASED;
END_IF

(* 3. Cross-Axis Hardware Fault Scan (Playbook Rule #4: ALM, EL+, EL-) *)
GVL_PressbrakeRuntime.stSafety.bAnyDriveAlarm := FALSE;
GVL_PressbrakeRuntime.stSafety.bAnyHardLimit := FALSE;
FOR i := 0 TO 5 DO
    IF GVL_PressbrakeRuntime.astSlotCfg[i].bEnabled THEN
        IF Axis_Alrm[i] THEN
            GVL_PressbrakeRuntime.stSafety.bAnyDriveAlarm := TRUE;
        END_IF
        IF Axis_ElP[i] OR Axis_ElN[i] THEN
            GVL_PressbrakeRuntime.stSafety.bAnyHardLimit := TRUE;
        END_IF
    END_IF
END_FOR

(* 4. Gantry Y1-Y2 Skew, Timing-Belt Slip & Heartbeat Watchdog *)
GVL_PressbrakeRuntime.stSafety.diY1Y2SkewNm :=
    ((GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].diActPosUm
    - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y2].diActPosUm) * 1000)
    - GVL_PressbrakeRuntime.stSafety.diTargetTiltNm;

GVL_PressbrakeRuntime.stSafety.bSkewTripped :=
    (GVL_PersistentConfig.diDualScrewModeFlag <> 0)
    AND (ABS(GVL_PressbrakeRuntime.stSafety.diY1Y2SkewNm) > GVL_PressbrakeRuntime.stSafety.diCriticalSkewTripNm);

diSlipY1Um := ABS(
    GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].diMotorEquivUm
    - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y1].diActPosUm);
diSlipY2Um := ABS(
    GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y2].diMotorEquivUm
    - GVL_PressbrakeRuntime.astSlotRt[GVL_Smc606RegisterMap.SLOT_IDX_Y2].diActPosUm);

GVL_PressbrakeRuntime.stSafety.bBeltSlipTripped :=
    (GVL_PersistentConfig.diLinearScaleActiveFlag <> 0)
    AND ((diSlipY1Um > GVL_PressbrakeRuntime.stSafety.diMaxBeltSlipUm)
        OR ((GVL_PersistentConfig.diDualScrewModeFlag <> 0) AND (diSlipY2Um > GVL_PressbrakeRuntime.stSafety.diMaxBeltSlipUm)));

bIsMoving := NOT GVL_PressbrakeRuntime.stSafety.bStoppedEvidence;
IF GVL_PressbrakeRuntime.diCoreHeartbeatSeqRx <> GVL_PressbrakeRuntime.stSafety.diLastHeartbeatSeq THEN
    GVL_PressbrakeRuntime.stSafety.diLastHeartbeatSeq := GVL_PressbrakeRuntime.diCoreHeartbeatSeqRx;
    GVL_PressbrakeRuntime.stSafety.diHeartbeatStaleMs := 0;
    GVL_PressbrakeRuntime.stSafety.bHeartbeatHealthy := TRUE;
    GVL_PressbrakeRuntime.stSafety.bWatchdogTripped := FALSE;
ELSIF bIsMoving THEN
    GVL_PressbrakeRuntime.stSafety.diHeartbeatStaleMs := GVL_PressbrakeRuntime.stSafety.diHeartbeatStaleMs + 2;
    IF GVL_PressbrakeRuntime.stSafety.diHeartbeatStaleMs > GVL_PressbrakeRuntime.stSafety.diWatchdogTimeoutMs THEN
        GVL_PressbrakeRuntime.stSafety.bHeartbeatHealthy := FALSE;
        GVL_PressbrakeRuntime.stSafety.bWatchdogTripped := TRUE;
    END_IF
END_IF

(* 5. Aggregate Live Faults & Latch Simultaneous 16-Slot Emergency Interlock *)
udiLiveFaults := 0;
IF GVL_PressbrakeRuntime.stSafety.bEStopActive OR (NOT GVL_PressbrakeRuntime.stSafety.bStoFeedbackOk) THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.diPedalStateCode = GVL_Smc606RegisterMap.PEDAL_EMERGENCY_STOP THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_PEDAL_EMERGENCY_STOP OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.bGuardDoorOpen THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_GUARD_DOOR_FAULT OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.bAnyDriveAlarm THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_DRIVE_ALARM OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.bAnyHardLimit THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_HARD_LIMIT_TRIPPED OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.bSkewTripped THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_Y1Y2_SKEW_FAULT OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.bBeltSlipTripped THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_BELT_SLIP_FAULT OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF
IF GVL_PressbrakeRuntime.stSafety.bWatchdogTripped THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_HEARTBEAT_TIMEOUT OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF

bAopdWindow := (GVL_PressbrakeRuntime.diCyclePhaseCode = GVL_Smc606RegisterMap.PHASE_BENDING)
    AND ((GVL_PressbrakeRuntime.diSubPhaseCode = GVL_Smc606RegisterMap.SUBPHASE_FAST_APPROACH)
        OR (GVL_PressbrakeRuntime.diSubPhaseCode = GVL_Smc606RegisterMap.SUBPHASE_MUTE_TRANSITION));
IF GVL_PressbrakeRuntime.stSafety.bAopdBlocked AND bAopdWindow THEN
    udiLiveFaults := udiLiveFaults OR GVL_Smc606RegisterMap.FAULT_BIT_AOPD_VIOLATION OR GVL_Smc606RegisterMap.FAULT_BIT_SAFETY_STO;
END_IF

IF udiLiveFaults <> 0 THEN
    GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask :=
        GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask OR udiLiveFaults;
    GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched := TRUE;
    GVL_PressbrakeRuntime.stSafety.bForceGearOutAll := TRUE;
    GVL_PressbrakeRuntime.stSafety.bForceStopAll := TRUE;
    GVL_PressbrakeRuntime.diCyclePhaseCode := GVL_Smc606RegisterMap.PHASE_FAULT_STOPPED;
    GVL_PressbrakeRuntime.diSubPhaseCode := GVL_Smc606RegisterMap.SUBPHASE_NONE;
    GVL_PressbrakeRuntime.udiHandshakeOutBits := 0;
END_IF

(* 6. Fail-Closed ResetFaults Preconditions *)
IF GVL_PressbrakeRuntime.bResetFaultsReq THEN
    bResetAllowed := GVL_PressbrakeRuntime.stSafety.bStoppedEvidence
        AND (GVL_PressbrakeRuntime.stSafety.diPedalStateCode = GVL_Smc606RegisterMap.PEDAL_RELEASED)
        AND (udiLiveFaults = 0)
        AND (NOT GVL_PressbrakeRuntime.stSafety.bAopdBlocked);
    IF bResetAllowed THEN
        GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched := FALSE;
        GVL_PressbrakeRuntime.stSafety.bForceGearOutAll := FALSE;
        GVL_PressbrakeRuntime.stSafety.bForceStopAll := FALSE;
        GVL_PressbrakeRuntime.stSafety.udiActiveFaultBitmask := 0;
        GVL_PressbrakeRuntime.stSafety.diHeartbeatStaleMs := 0;
        GVL_PressbrakeRuntime.stSafety.bHeartbeatHealthy := TRUE;
        GVL_PressbrakeRuntime.diCyclePhaseCode := GVL_Smc606RegisterMap.PHASE_IDLE;
        GVL_PressbrakeRuntime.diSubPhaseCode := GVL_Smc606RegisterMap.SUBPHASE_NONE;
        GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_OK;
    ELSE
        GVL_PressbrakeRuntime.diHostCmdResultCode := GVL_Smc606RegisterMap.CMDRES_RESET_PRECONDITION_FAILED;
    END_IF
    GVL_PressbrakeRuntime.bResetFaultsReq := FALSE;
END_IF

(* 7. Compose Canonical SafetyFlags Bitmask *)
udiSafeFlags := 0;
IF GVL_PressbrakeRuntime.stSafety.bStoppedEvidence THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_STOPPED_EVIDENCE; END_IF
IF GVL_PressbrakeRuntime.stSafety.bAllAxesHomed THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_ALL_AXES_HOMED; END_IF
IF GVL_PressbrakeRuntime.stSafety.bHeartbeatHealthy THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_HEARTBEAT_HEALTHY; END_IF
IF GVL_PressbrakeRuntime.stSafety.bSafetyStoLatched THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_SAFETY_STO_LATCHED; END_IF
IF GVL_PressbrakeRuntime.stSafety.bEStopActive THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_ESTOP_ACTIVE; END_IF
IF GVL_PressbrakeRuntime.stSafety.bAopdBlocked THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_AOPD_BEAM_BLOCKED; END_IF
IF GVL_PressbrakeRuntime.stSafety.bGuardDoorOpen THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_GUARD_DOOR_OPEN; END_IF
IF GVL_PersistentConfig.diLinearScaleActiveFlag <> 0 THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_LINEAR_SCALE_ACTIVE; END_IF
IF GVL_PersistentConfig.diDualScrewModeFlag <> 0 THEN udiSafeFlags := udiSafeFlags OR GVL_Smc606RegisterMap.SAFE_BIT_DUAL_SCREW_MODE; END_IF
GVL_PressbrakeRuntime.stSafety.udiSafetyFlags := udiSafeFlags;
END_PROGRAM
