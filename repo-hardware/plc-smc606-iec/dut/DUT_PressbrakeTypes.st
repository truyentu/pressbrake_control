(* SMC606-IEC Press Brake Firmware — Canonical 16-Slot & Interlock Data Types *)
(* Units: integer um / nm / um/s / ms / permille on wire; LREAL for SoftMotion *)

TYPE ST_SlotConfig :
STRUCT
    bEnabled             : BOOL := FALSE;
    bIsDb25Axis          : BOOL := FALSE;
    bHasLinearScale      : BOOL := FALSE;
    bHasVerticalBrake    : BOOL := FALSE;
    bUseEzLatch          : BOOL := TRUE;
    siDb25AxisNum        : SINT := -1;
    diChannelKind        : DINT := 0;
    diNodeId             : DINT := 0;
    diScaleNmPerCount    : DINT := 1000;
    diMotorNmPerPulse    : DINT := 160;
    diSoftLimitMinUm     : DINT := 0;
    diSoftLimitMaxUm     : DINT := 0;
    diRefPosUm           : DINT := 0;
    diBacklashCompUm     : DINT := 0;
    lrUnitsPerMm         : LREAL := 1000.0;
    lrMaxVelUmS          : LREAL := 100000.0;
    lrMaxAccUmS2         : LREAL := 500000.0;
    lrEStopDecUmS2       : LREAL := 1000000.0;
    lrJerkUmS3           : LREAL := 2000000.0;
    tBrakeReleaseDelay   : TIME := T#80MS;
    tBrakeEngageDelay    : TIME := T#60MS;
END_STRUCT
END_TYPE

TYPE ST_SlotRuntime :
STRUCT
    diCmdPosUm           : DINT := 0;
    diActPosUm           : DINT := 0;
    diMotorEquivUm       : DINT := 0;
    diActVelUmS          : DINT := 0;
    diActTorquePermille  : DINT := 0;
    diAxisStateCode      : DINT := 0;
    diAxisErrorCode      : DINT := 0;
    udiSlotFlags         : UDINT := 0;
    bPowerReady          : BOOL := FALSE;
    bBrakeReleased       : BOOL := FALSE;
    bHomed               : BOOL := FALSE;
    bInPosition          : BOOL := FALSE;
    bMoving              : BOOL := FALSE;
    bErrorStop           : BOOL := FALSE;
    lrCmdPosMm           : LREAL := 0.0;
    lrActPosMm           : LREAL := 0.0;
    lrActVelMmS          : LREAL := 0.0;
END_STRUCT
END_TYPE

TYPE ST_StepRecipeRuntime :
STRUCT
    bValid               : BOOL := FALSE;
    diSeqId              : DINT := 0;
    diTriggerMode        : DINT := 0;
    diMuteYUm            : DINT := 0;
    diPinchPointYUm      : DINT := 0;
    bPinchPauseEnable    : BOOL := FALSE;
    diBackgaugeRetractXUm: DINT := 0;
    diPressSpeedUmS      : DINT := 10000;
    diDwellMs            : DINT := 0;
    diDecompDistUm       : DINT := 600;
    diDecompSpeedUmS     : DINT := 4000;
    diReturnYUm          : DINT := 200000;
    diTorqueLimitPermille: DINT := 1000;
    diSheetThicknessUm   : DINT := 3000;
    diDieVOpeningUm      : DINT := 24000;
    udiOptionFlags       : UDINT := 0;
    udiVerifiedCrc32     : UDINT := 0;
    adiTargetPosUm       : ARRAY[0..15] OF DINT;
END_STRUCT
END_TYPE

TYPE ST_SafetyInterlockState :
STRUCT
    bBootChecked         : BOOL := FALSE;
    bRetainValid         : BOOL := FALSE;
    bEStopActive         : BOOL := FALSE;
    bStoFeedbackOk       : BOOL := FALSE;
    bAopdBlocked         : BOOL := FALSE;
    bGuardDoorOpen       : BOOL := FALSE;
    bPedalReadyMid       : BOOL := FALSE;
    bPedalDownBend       : BOOL := FALSE;
    bPedalAntiPanic      : BOOL := FALSE;
    bAnyDriveAlarm       : BOOL := FALSE;
    bAnyHardLimit        : BOOL := FALSE;
    bSkewTripped         : BOOL := FALSE;
    bBeltSlipTripped     : BOOL := FALSE;
    bWatchdogTripped     : BOOL := FALSE;
    bSafetyStoLatched    : BOOL := FALSE;
    bStoppedEvidence     : BOOL := TRUE;
    bAllAxesHomed        : BOOL := FALSE;
    bHeartbeatHealthy    : BOOL := TRUE;
    bForceGearOutAll     : BOOL := FALSE;
    bForceStopAll        : BOOL := FALSE;
    diPedalStateCode     : DINT := 1;
    diY1Y2SkewNm         : DINT := 0;
    diTargetTiltNm       : DINT := 0;
    diCriticalSkewTripNm : DINT := 1000000;
    diMaxBeltSlipUm      : DINT := 1500;
    udiSafetyFlags       : UDINT := 0;
    udiActiveFaultBitmask: UDINT := 0;
    diLastHeartbeatSeq   : DINT := 0;
    diHeartbeatStaleMs   : DINT := 0;
    diWatchdogTimeoutMs  : DINT := 500;
END_STRUCT
END_TYPE

(* Dynamic Electronic Cam Table matching Leadshine CAMOrder MC_CAM_REF layout *)
TYPE DUT_CAMTABLE :
STRUCT
    Table                : ARRAY[0..8] OF ARRAY[0..1] OF REAL;
    fEditorMasterMin     : REAL := 0.0;
    fEditorMasterMax     : REAL := 1.0;
    fEditorSlaveMin      : REAL := 0.0;
    fEditorSlaveMax      : REAL := 1.0;
    fTableMasterMin      : REAL := 0.0;
    fTableMasterMax      : REAL := 1.0;
    fTableSlaveMin       : REAL := 0.0;
    fTableSlaveMax       : REAL := 1.0;
END_STRUCT
END_TYPE
