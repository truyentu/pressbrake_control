(* PRG_StorageTask_250ms — Low-Priority 250ms (Prio 20) Non-Blocking Storage Task *)
(* Playbook Rule #10: FileManage Flash I/O MUST remain isolated from MainTask!    *)

PROGRAM PRG_StorageTask_250ms
VAR
    fbCfgWrite          : ConfigFile_Write;
    fbCfgRead           : ConfigFile_Read;
    sCfgFileName        : STRING(32) := 'pressbrake_cfg.bin';
    adiImageBuf         : ARRAY[0..244] OF DINT;
    adiVerifyBuf        : ARRAY[0..4] OF DINT;
    udiWriteErr         : UDINT := 0;
    udiReadErr          : UDINT := 0;
    dwReadBytes         : DWORD := 0;
    udiCalcCrc          : UDINT := 0;
    diPayloadCnt        : DINT := 0;
    diTotalBytes        : DINT := 0;
    i                   : DINT := 0;
END_VAR

IF NOT GVL_PressbrakeRuntime.bStorageSaveRequest THEN
    RETURN;
END_IF

GVL_PressbrakeRuntime.bStorageSaveBusy := TRUE;
GVL_PressbrakeRuntime.bStorageSaveDone := FALSE;
GVL_PressbrakeRuntime.diStorageSaveError := 0;

diPayloadCnt := GVL_PersistentConfig.diPayloadCount;
IF (diPayloadCnt < 1) OR (diPayloadCnt > GVL_Smc606RegisterMap.CONFIG_PAYLOAD_MAX_DINTS) THEN
    GVL_PressbrakeRuntime.diStorageSaveError := GVL_Smc606RegisterMap.CMDRES_CONFIG_LENGTH_INVALID;
    GVL_PressbrakeRuntime.bStorageSaveBusy := FALSE;
    GVL_PressbrakeRuntime.bStorageSaveRequest := FALSE;
    RETURN;
END_IF

(* 1. Recompute canonical 32-bit IEEE 802.3 CRC32 over Persistent Retain payload *)
udiCalcCrc := FC_ComputeDintCrc32(
    pDints := ADR(GVL_PersistentConfig.adiConfigPayload[0]),
    diCount := diPayloadCnt);
GVL_PersistentConfig.udiActiveConfigCrc32 := udiCalcCrc;
GVL_PersistentConfig.diRetainMagic := GVL_Smc606RegisterMap.MAGIC_HEADER_VALUE;

(* 2. Pack 5-DINT header + payload into contiguous 32-bit image buffer *)
adiImageBuf[0] := GVL_PersistentConfig.diRetainMagic;
adiImageBuf[1] := GVL_PersistentConfig.diActiveConfigRevision;
adiImageBuf[2] := UDINT_TO_DINT(GVL_PersistentConfig.udiActiveConfigCrc32);
adiImageBuf[3] := diPayloadCnt;
adiImageBuf[4] := GVL_PersistentConfig.diRehomeRequiredFlag;
FOR i := 0 TO (diPayloadCnt - 1) DO
    adiImageBuf[5 + i] := GVL_PersistentConfig.adiConfigPayload[i];
END_FOR

diTotalBytes := LINT_TO_DINT(DINT_TO_LINT(5 + diPayloadCnt) * 4);

(* 3. Write configuration backup to Flash UsrConfig directory via Leadshine FileManage *)
udiWriteErr := 0;
fbCfgWrite(
    FileName := sCfgFileName,
    WriteDataPointer := ADR(adiImageBuf[0]),
    DataSize := DINT_TO_DWORD(diTotalBytes),
    ErrorCode => udiWriteErr);

IF udiWriteErr <> 0 THEN
    GVL_PressbrakeRuntime.diStorageSaveError := UDINT_TO_DINT(udiWriteErr);
    GVL_PressbrakeRuntime.bStorageSaveBusy := FALSE;
    GVL_PressbrakeRuntime.bStorageSaveRequest := FALSE;
    RETURN;
END_IF

(* 4. Verify persisted file header readback via ConfigFile_Read *)
udiReadErr := 0;
dwReadBytes := 0;
fbCfgRead(
    FileName := sCfgFileName,
    ReadDataPointer := ADR(adiVerifyBuf[0]),
    DataSize := 20,
    OffSetPosition := 0,
    readfileSize => dwReadBytes,
    ErrorCode => udiReadErr);

IF udiReadErr <> 0 THEN
    GVL_PressbrakeRuntime.diStorageSaveError := UDINT_TO_DINT(udiReadErr);
ELSIF (dwReadBytes < 20) OR (adiVerifyBuf[0] <> GVL_Smc606RegisterMap.MAGIC_HEADER_VALUE)
    OR (adiVerifyBuf[2] <> UDINT_TO_DINT(udiCalcCrc)) THEN
    GVL_PressbrakeRuntime.diStorageSaveError := GVL_Smc606RegisterMap.CMDRES_CONFIG_CRC_MISMATCH;
ELSE
    GVL_PressbrakeRuntime.bStorageSaveDone := TRUE;
END_IF

GVL_PressbrakeRuntime.bStorageSaveBusy := FALSE;
GVL_PressbrakeRuntime.bStorageSaveRequest := FALSE;
END_PROGRAM
