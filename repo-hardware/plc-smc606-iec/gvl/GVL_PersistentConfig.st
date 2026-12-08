(* SMC606-IEC Persistent Retain Configuration GVL *)
(* PLAYBOOK RULE #7: Strictly 32-bit DINT / UDINT ONLY inside PERSISTENT RETAIN *)
(* Never declare BOOL, BYTE, SINT, USINT, INT, UINT, WORD or STRING in Retain! *)

{attribute 'qualified_only'}
VAR_GLOBAL PERSISTENT RETAIN
    diRetainMagic           : DINT := 0;
    diActiveConfigRevision  : DINT := 1;
    udiActiveConfigCrc32    : UDINT := 0;
    diPayloadCount          : DINT := 0;
    adiConfigPayload        : ARRAY[0..239] OF DINT;
    diRehomeRequiredFlag    : DINT := 1;
    diPersistedBootCounter  : DINT := 0;
    diCriticalSkewTripNm    : DINT := 1000000;
    diMaxBeltSlipUm         : DINT := 1500;
    diDualScrewModeFlag     : DINT := 1;
    diLinearScaleActiveFlag : DINT := 1;
    diWatchdogTimeoutMs     : DINT := 500;
END_VAR
