(* SMC606-IEC Press Brake Runtime GVL — 16-Slot Axis Pool & Multi-Task Bridge *)
(* Shared between MainTask (2ms, Prio 0), CommTask (10ms, Prio 10), StorageTask (250ms, Prio 20) *)

{attribute 'qualified_only'}
VAR_GLOBAL
    (* 16-Slot SoftMotion axis reference pointers — guard pAxis <> 0 before dereference *)
    apAxisRef               : ARRAY[0..15] OF POINTER TO AXIS_REF_SM3;
    astSlotCfg              : ARRAY[0..15] OF ST_SlotConfig;
    astSlotRt               : ARRAY[0..15] OF ST_SlotRuntime;

    (* Active recipe and safety interlock state *)
    stRecipe                : ST_StepRecipeRuntime;
    stSafety                : ST_SafetyInterlockState;

    (* Cycle FSM and Modbus telemetry header mirrors *)
    diCyclePhaseCode        : DINT := 0;
    diSubPhaseCode          : DINT := 0;
    diTriggerModeCode       : DINT := 0;
    diPlcMonoMs             : DINT := 0;
    diTelemetryFrameSeq     : DINT := 1;
    diPlcAckSeq             : DINT := 0;
    diHostCmdResultCode     : DINT := 0;
    diConfigSyncState       : DINT := 0;

    (* Robot / Automation Cell handshake registers *)
    udiHandshakeOutBits     : UDINT := 0;
    udiRobotInBits          : UDINT := 0;

    (* MainTask <-> CommTask (10ms) atomic command & telemetry bridge *)
    bCommCmdPending         : BOOL := FALSE;
    bMainCmdAckToggle       : BOOL := FALSE;
    diPendingHostCmdCode    : DINT := 0;
    diPendingHostCmdSeq     : DINT := 0;
    diPendingHostCmdParam0  : DINT := 0;
    diPendingHostCmdParam1  : DINT := 0;
    diCoreHeartbeatSeqRx    : DINT := 0;

    (* MainTask <-> StorageTask (250ms) persistent commit handshake *)
    bStorageSaveRequest     : BOOL := FALSE;
    bStorageSaveBusy        : BOOL := FALSE;
    bStorageSaveDone        : BOOL := FALSE;
    diStorageSaveError      : DINT := 0;

    (* Master control flags & offline simulation overrides *)
    bResetFaultsReq         : BOOL := FALSE;
    bServoEnableMasterReq   : BOOL := FALSE;
    bHardwareInitDone       : BOOL := FALSE;
    diSimPedalCode          : DINT := 0;
    udiSimRobotBits         : UDINT := 0;

    (* POU_02 Homing & Scale control flags *)
    bHomingReq              : BOOL := FALSE;
    bHomingActive           : BOOL := FALSE;
    bHomingDone             : BOOL := FALSE;
    diHomingErrorId         : DINT := 0;

    (* POU_03 Backgauge Safe-X-First, H2 Retract & CAN0 Crowning PDO bridge *)
    bBgPositionReq          : BOOL := FALSE;
    bBgPositionDone         : BOOL := FALSE;
    bBgFault                : BOOL := FALSE;
    bPinchRetractReq        : BOOL := FALSE;
    bPinchRetractDone       : BOOL := FALSE;
    diSafeZoneXUm           : DINT := 150000;
    diMaxDeltaXUm           : DINT := 50000;
    diInPosWindowUm         : DINT := 50;
    diCrownCanTargetPosUm   : DINT := 0;
    diCrownCanActualPosUm   : DINT := 0;
    wCrownCanControlWord    : WORD := 16#0006;
    wCrownCanStatusWord     : WORD := 16#0000;

    (* POU_04 Sheet Follower Cam bridge *)
    bCamEngageReq           : BOOL := FALSE;
    bCamInSync              : BOOL := FALSE;
    bCamFault               : BOOL := FALSE;
    diCamErrorId            : DINT := 0;

    (* POU_05 Cycle, Jog, ISO 12622 AOPD, AngleCheck & Thermal I2t bridge *)
    bStartCycleReq          : BOOL := FALSE;
    bStopCycleReq           : BOOL := FALSE;
    bJogReq                 : BOOL := FALSE;
    diJogSlotIdx            : DINT := -1;
    diJogTargetUm           : DINT := 0;
    bAopdEnabled            : BOOL := FALSE;
    bAngleCheckPass         : BOOL := FALSE;
    diAngleReHitDeltaUm     : DINT := 0;
    diThermalI2tAccum       : DINT := 0;
    diThermalI2tTripLimit   : DINT := 1000000;

    (* POU_06 & CommTask hardware / Modbus / RS485 torque bridge *)
    diRs485TorqueCmdPermille: DINT := 1000;
    diRs485TorqueActY1      : DINT := 0;
    diRs485TorqueActY2      : DINT := 0;
    bRs485CommOk            : BOOL := FALSE;
    bModbusTcpActive        : BOOL := FALSE;
    sModbusIpAddr           : STRING(31) := '127.0.0.1';
    bPd606Error             : BOOL := FALSE;
    diPd606ErrorId          : DINT := 0;
    diHwResetPulseMs        : DINT := 0;
END_VAR
