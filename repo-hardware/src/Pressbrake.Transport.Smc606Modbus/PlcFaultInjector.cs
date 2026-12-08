using Pressbrake.Contracts.Transport;

namespace Pressbrake.Transport.Smc606Modbus;

public readonly record struct PlcInjectorSnapshot(
    int InjectedSkewNm,
    int InjectedBeltSlipUm,
    bool PedalEmergencyStop,
    bool EStopActive,
    bool AopdBeamBlocked,
    bool GuardDoorOpen,
    uint RobotInputBits,
    int? OverridePedalCode)
{
    public const int CriticalSkewNm = 1_000_000;
    public const int MaxBeltSlipUm = 1_500;

    public uint EvaluateSafetyFaults(int pedal, bool checkAopd)
        => (EStopActive ? Smc606RegisterMap.FaultBits.SafetySto : 0u)
        | (pedal == Smc606RegisterMap.PedalCode.EmergencyStop
            ? Smc606RegisterMap.FaultBits.PedalEmergencyStop | Smc606RegisterMap.FaultBits.SafetySto : 0u)
        | (GuardDoorOpen ? Smc606RegisterMap.FaultBits.GuardDoorFault | Smc606RegisterMap.FaultBits.SafetySto : 0u)
        | (Math.Abs(InjectedSkewNm) > CriticalSkewNm
            ? Smc606RegisterMap.FaultBits.Y1Y2SkewFault | Smc606RegisterMap.FaultBits.SafetySto : 0u)
        | (Math.Abs(InjectedBeltSlipUm) > MaxBeltSlipUm
            ? Smc606RegisterMap.FaultBits.BeltSlipFault | Smc606RegisterMap.FaultBits.SafetySto : 0u)
        | (checkAopd && AopdBeamBlocked
            ? Smc606RegisterMap.FaultBits.AopdViolation | Smc606RegisterMap.FaultBits.SafetySto : 0u);
}

public sealed class PlcFaultInjector
{
    private readonly object _gate = new();
    private Action? _warmRebootHandler;
    private int _injectedSkewNm, _injectedBeltSlipUm, _remainingTornReads;
    private bool _pedalEmergencyStop, _eStopActive, _aopdBeamBlocked, _guardDoorOpen;
    private bool _dropNextClientFrame, _corruptNextStagedCrc;
    private uint _robotInputBits;
    private int? _overridePedalCode;

    public int InjectedSkewNm { get { lock (_gate) return _injectedSkewNm; } set { lock (_gate) _injectedSkewNm = value; } }
    public int InjectedBeltSlipUm { get { lock (_gate) return _injectedBeltSlipUm; } set { lock (_gate) _injectedBeltSlipUm = value; } }
    public bool PedalEmergencyStop { get { lock (_gate) return _pedalEmergencyStop; } set { lock (_gate) _pedalEmergencyStop = value; } }
    public bool EStopActive { get { lock (_gate) return _eStopActive; } set { lock (_gate) _eStopActive = value; } }
    public bool AopdBeamBlocked { get { lock (_gate) return _aopdBeamBlocked; } set { lock (_gate) _aopdBeamBlocked = value; } }
    public bool GuardDoorOpen { get { lock (_gate) return _guardDoorOpen; } set { lock (_gate) _guardDoorOpen = value; } }
    public bool DropNextClientFrame { get { lock (_gate) return _dropNextClientFrame; } set { lock (_gate) _dropNextClientFrame = value; } }
    public bool CorruptNextStagedCrc { get { lock (_gate) return _corruptNextStagedCrc; } set { lock (_gate) _corruptNextStagedCrc = value; } }
    public int RemainingTornReads { get { lock (_gate) return _remainingTornReads; } set { lock (_gate) _remainingTornReads = Math.Max(0, value); } }
    public uint RobotInputBits { get { lock (_gate) return _robotInputBits; } set { lock (_gate) _robotInputBits = value; } }
    public int? OverridePedalCode { get { lock (_gate) return _overridePedalCode; } set { lock (_gate) _overridePedalCode = value; } }

    internal void AttachWarmRebootHandler(Action handler)
    {
        lock (_gate) _warmRebootHandler = handler;
    }

    public void SimulateWarmReboot()
    {
        Action? handler;
        lock (_gate) handler = _warmRebootHandler;
        handler?.Invoke();
    }

    public void SetRobotSignals(
        bool? partSeated = null, bool? permitApproach = null,
        bool? readyToBend = null, bool? holdingPart = null)
    {
        lock (_gate)
        {
            ApplyBit(partSeated, Smc606RegisterMap.HandshakeBits.PartSeated);
            ApplyBit(permitApproach, Smc606RegisterMap.HandshakeBits.RobotPermitApproach);
            ApplyBit(readyToBend, Smc606RegisterMap.HandshakeBits.RobotReadyToBend);
            ApplyBit(holdingPart, Smc606RegisterMap.HandshakeBits.RobotHoldingPart);
        }
    }

    public bool ConsumeDropNextClientFrame()
    {
        lock (_gate) { if (!_dropNextClientFrame) return false; _dropNextClientFrame = false; return true; }
    }

    public bool ConsumeCorruptNextStagedCrc()
    {
        lock (_gate) { if (!_corruptNextStagedCrc) return false; _corruptNextStagedCrc = false; return true; }
    }

    public bool ConsumeTornRead()
    {
        lock (_gate) { if (_remainingTornReads <= 0) return false; _remainingTornReads--; return true; }
    }

    public PlcInjectorSnapshot Capture()
    {
        lock (_gate)
        {
            return new(_injectedSkewNm, _injectedBeltSlipUm, _pedalEmergencyStop, _eStopActive,
                _aopdBeamBlocked, _guardDoorOpen, _robotInputBits, _overridePedalCode);
        }
    }

    public void ResetAll()
    {
        lock (_gate)
        {
            _injectedSkewNm = _injectedBeltSlipUm = _remainingTornReads = 0;
            _pedalEmergencyStop = _eStopActive = _aopdBeamBlocked = _guardDoorOpen = false;
            _dropNextClientFrame = _corruptNextStagedCrc = false;
            _robotInputBits = 0u;
            _overridePedalCode = null;
        }
    }

    private void ApplyBit(bool? state, uint mask)
    {
        if (state is true) _robotInputBits |= mask;
        else if (state is false) _robotInputBits &= ~mask;
    }
}
