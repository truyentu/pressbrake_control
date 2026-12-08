namespace Pressbrake.Transport.Smc606Modbus;

public sealed class ModbusTcpException : Exception
{
    public const string HardwareNotAuthorized = "SMC606_HARDWARE_NOT_AUTHORIZED";
    public const string MalformedFrame = "SMC606_MODBUS_MALFORMED_FRAME";
    public const string TransactionMismatch = "SMC606_MODBUS_TXID_MISMATCH";
    public const string ProtocolIdMismatch = "SMC606_MODBUS_PROTOCOL_ID_MISMATCH";
    public const string UnitIdMismatch = "SMC606_MODBUS_UNIT_ID_MISMATCH";
    public const string FunctionCodeMismatch = "SMC606_MODBUS_FC_MISMATCH";
    public const string Timeout = "SMC606_MODBUS_TIMEOUT";
    public const string Disconnected = "SMC606_MODBUS_DISCONNECTED";
    public const string TelemetryTornFrame = "SMC606_TELEMETRY_TORN_FRAME";
    public const string MagicHeaderMismatch = "SMC606_MAGIC_HEADER_MISMATCH";
    public const string SchemaFingerprintMismatch = "SMC606_SCHEMA_FINGERPRINT_MISMATCH";

    public ModbusTcpException(
        string errorCode,
        string message,
        byte? modbusExceptionCodeByte = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ErrorCode = errorCode;
        ModbusExceptionCodeByte = modbusExceptionCodeByte;
    }

    public string ErrorCode { get; }
    public byte? ModbusExceptionCodeByte { get; }

    public static string ForModbusException(byte exceptionCode)
        => $"SMC606_MODBUS_EXCEPTION_{exceptionCode:X2}";
}
