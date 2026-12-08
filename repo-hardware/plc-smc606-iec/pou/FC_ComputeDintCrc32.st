(* IEEE 802.3 CRC32 over Little-Endian DINT array (Polynomial 16#EDB88320) *)
(* Bit-for-bit parity with DintRegisterCodec.ComputeDintCrc32 on Pressbrake.Core *)

FUNCTION FC_ComputeDintCrc32 : UDINT
VAR_INPUT
    pDints   : POINTER TO DINT;
    diCount  : DINT;
END_VAR
VAR
    udiCrc   : UDINT := 16#FFFFFFFF;
    udiWord  : UDINT := 0;
    udiByte  : UDINT := 0;
    diIdx    : DINT := 0;
    diByte   : DINT := 0;
    diBit    : DINT := 0;
    pCur     : POINTER TO DINT := 0;
END_VAR

IF (pDints = 0) OR (diCount <= 0) THEN
    FC_ComputeDintCrc32 := 0;
    RETURN;
END_IF

udiCrc := 16#FFFFFFFF;
FOR diIdx := 0 TO (diCount - 1) DO
    pCur := pDints + (DINT_TO_UDINT(diIdx) * 4);
    udiWord := DINT_TO_UDINT(pCur^);
    FOR diByte := 0 TO 3 DO
        udiByte := SHR(udiWord, DINT_TO_INT(diByte * 8)) AND 16#FF;
        udiCrc := udiCrc XOR udiByte;
        FOR diBit := 0 TO 7 DO
            IF (udiCrc AND 16#1) <> 0 THEN
                udiCrc := SHR(udiCrc, 1) XOR 16#EDB88320;
            ELSE
                udiCrc := SHR(udiCrc, 1);
            END_IF
        END_FOR
    END_FOR
END_FOR

FC_ComputeDintCrc32 := udiCrc XOR 16#FFFFFFFF;
END_FUNCTION
