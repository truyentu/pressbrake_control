using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.Simulation;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

public enum KeypadUnitKind
{
    Scalar = 0,
    LengthMm = 1,
    ForceKn = 2,
}

public sealed partial class DelemShellViewModel
{
    private static readonly HttpClient LoopbackHttp = new() { Timeout = TimeSpan.FromSeconds(2) };

    public void OpenKeypad(string fieldKey, string label, double initialVal, Action<double> onCommit,
        KeypadUnitKind unitKind = KeypadUnitKind.Scalar)
    {
        if (Keylocked && fieldKey != "calc") return;
        KeypadFieldKey = fieldKey;
        KeypadBaseLabel = label;
        KeypadUnit = unitKind;
        KeypadLabel = unitKind switch
        {
            KeypadUnitKind.LengthMm => $"{label} ({UnitLen})",
            KeypadUnitKind.ForceKn => $"{label} ({UnitForce})",
            _ => label,
        };
        double disp = unitKind switch
        {
            KeypadUnitKind.LengthMm when UnitLen == "inch" => Math.Round(initialVal / 25.4, 3),
            KeypadUnitKind.ForceKn when UnitForce == "Ton" => Math.Round(initialVal / 9.80665, 2),
            _ => initialVal,
        };
        KeypadBuffer = disp.ToString(unitKind == KeypadUnitKind.LengthMm && UnitLen == "inch" ? "0.###" : "0.##", CultureInfo.InvariantCulture);
        _keypadCommit = onCommit;
        IsKeypadOpen = true;
        RaiseChanged();
    }

    public void OpenLengthKeypad(string fieldKey, string baseLabel, double initialMm, Action<double> onCommitMm) =>
        OpenKeypad(fieldKey, baseLabel, initialMm, onCommitMm, KeypadUnitKind.LengthMm);

    public void InputKeypadToken(string token) => DelemKeypadEvaluator.ApplyToken(this, token);
    internal void SetKeypadState(string buf, double mem) { KeypadBuffer = buf; KeypadMemory = mem; RaiseChanged(); }
    public void CancelKeypad() { IsKeypadOpen = false; KeypadUnit = KeypadUnitKind.Scalar; _keypadCommit = null; RaiseChanged(); }

    public void CommitKeypad()
    {
        if (DelemKeypadEvaluator.TryEvaluate(KeypadBuffer, out double val) && double.IsFinite(val))
        {
            double canonical = KeypadUnit switch
            {
                KeypadUnitKind.LengthMm when UnitLen == "inch" => val * 25.4,
                KeypadUnitKind.ForceKn when UnitForce == "Ton" => val * 9.80665,
                _ => val,
            };
            _keypadCommit?.Invoke(canonical);
        }
        IsKeypadOpen = false;
        KeypadUnit = KeypadUnitKind.Scalar;
        _keypadCommit = null;
        RaiseChanged();
    }

    public void SetCrowningMm(double mm)
    {
        CrowningMm = Math.Clamp(Math.Round(mm, 3), 0.0, 5.0);
        RaiseChanged();
    }

    public void ApplyCasAngleHint() => ApplyOneTrialJacobianCorrection();

    public void UpdateStepGeometry(double? newLenMm = null, double? newAngleDeg = null)
    {
        var b = CurrentBend;
        if (newLenMm is double l) b.LenMm = Math.Clamp(Math.Round(l, 2), 10.0, 3000.0);
        if (newAngleDeg is double a) b.AngleDeg = Math.Clamp(Math.Round(a, 2), 25.0, 179.0);
        b.ForceKn = Math.Max(1, (int)Math.Round(0.088 * b.LenMm * (180.0 - b.AngleDeg) / 90.0));
        b.YMm = Math.Round(880.0 + (b.AngleDeg - 90.0) * 0.072, 2);
        ClearTrialHistory();
        _ = RefreshCncPhysicsFromCoreAsync(forceSavePart: true);
        RaiseChanged();
    }

    public void JogSelectedAxis(double deltaMm)
    {
        switch (ActiveJogAxis)
        {
            case "Y-axis": ManualY = Math.Clamp(Math.Round(ManualY + deltaMm, 2), 20.0, 920.0); break;
            case "X1-axis": ManualX1 = Math.Clamp(Math.Round(ManualX1 + deltaMm, 2), 5.0, 850.0); break;
            case "X2-axis": ManualX2 = Math.Clamp(Math.Round(ManualX2 + deltaMm, 2), 5.0, 850.0); break;
            case "R1-axis": ManualR1 = Math.Clamp(Math.Round(ManualR1 + deltaMm, 2), 0.0, 220.0); break;
            case "R2-axis": ManualR2 = Math.Clamp(Math.Round(ManualR2 + deltaMm, 2), 0.0, 220.0); break;
        }
        string pj = JsonSerializer.Serialize(new { axis = ActiveJogAxis, deltaMm });
        _ = SendIpcFireAndForgetAsync("TransportCommand", new { operation = "JogAxis", parametersJson = pj });
        RaiseChanged();
    }

    public void OpenModal(string? modalKind)
    {
        ActiveModal = modalKind; StepUnfoldSummary = null; StepUnfoldIsError = false; MosaicSwapSourceIndex = null;
        RaiseChanged();
    }

    internal void SetStepSummary(string msg, bool isErr) { StepUnfoldSummary = msg; StepUnfoldIsError = isErr; RaiseChanged(); }

    public void AckSelectedAlarm()
    {
        var al = Alarms[Math.Clamp(SelectedAlarmIndex, 0, Alarms.Count - 1)];
        al.Acked = true;
        _ = SendIpcFireAndForgetAsync("AcknowledgeMessage", new { messageId = al.Code });
        RaiseChanged();
    }

    public void ToggleUnitLen()
    {
        string prev = UnitLen;
        UnitLen = prev == "mm" ? "inch" : "mm";
        if (IsKeypadOpen && KeypadUnit == KeypadUnitKind.LengthMm)
        {
            double factor = UnitLen == "inch" ? (1.0 / 25.4) : 25.4;
            string fmt = UnitLen == "inch" ? "0.###" : "0.##";
            if (DelemKeypadEvaluator.TryEvaluate(KeypadBuffer, out double v))
                KeypadBuffer = Math.Round(v * factor, UnitLen == "inch" ? 3 : 2).ToString(fmt, CultureInfo.InvariantCulture);
            KeypadMemory = Math.Round(KeypadMemory * factor, 4);
            KeypadLabel = $"{KeypadBaseLabel} ({UnitLen})";
        }
        RaiseChanged();
    }

    public void ToggleUnitForce()
    {
        string prev = UnitForce;
        UnitForce = prev == "kN" ? "Ton" : "kN";
        if (IsKeypadOpen && KeypadUnit == KeypadUnitKind.ForceKn)
        {
            double factor = UnitForce == "Ton" ? (1.0 / 9.80665) : 9.80665;
            if (DelemKeypadEvaluator.TryEvaluate(KeypadBuffer, out double v))
                KeypadBuffer = Math.Round(v * factor, 2).ToString("0.##", CultureInfo.InvariantCulture);
            KeypadMemory = Math.Round(KeypadMemory * factor, 4);
            KeypadLabel = $"{KeypadBaseLabel} ({UnitForce})";
        }
        RaiseChanged();
    }

    public void ToggleKeySound() { KeySound = KeySound == "on" ? "off" : "on"; RaiseChanged(); }
    public void ToggleCmdSide() { CommandPanelSide = CommandPanelSide == "right" ? "left" : "right"; RaiseChanged(); }
    public void ToggleFlightRecorder() { FlightRecorderActive = !FlightRecorderActive; RaiseChanged(); }

    public void TriggerStop()
    {
        StopSixPhaseAndFoil();
        CycleStatusText = "STOPPED";
        _ = StreamClient?.SendCommandAsync("pause");
        _ = SendIpcFireAndForgetAsync("TransportCommand", new { operation = "RequestStop", parametersJson = "{}" });
        RaiseChanged();
    }

    public void TriggerStartCycle() => TriggerStartCycle(useTimer: true);

    public void TriggerStartCycle(bool useTimer)
    {
        if (!IsStartPermitted) return;
        StartAutoAllBendsSixPhase(useTimer);
        _ = TriggerSidecarPlayCycleAsync();
        _ = SendIpcFireAndForgetAsync("TransportCommand", new { operation = "StartCycle", parametersJson = "{}" });
    }

    private async Task TriggerSidecarPlayCycleAsync()
    {
        if (SimConfig.Enabled && SimConfig.BaseUri is { } baseUri && ExternalSimStudioConfig.IsLoopbackHost(baseUri.Host))
        {
            try
            {
                string mid = Uri.EscapeDataString(ExternalSimStudioConfig.SanitizeMachineId(SimConfig.MachineVariantId));
                var b = CurrentBend;
                string progBody = JsonSerializer.Serialize(new
                {
                    part = new
                    {
                        partId = CurrentProduct.Id, thicknessMm = ResolveActiveThicknessMm(), blankWidthZMm = Math.Max(100.0, b.LenMm),
                        blankLengthXMm = 240.0, materialName = ResolveActiveMaterialCode(), punchId = "BIU-013", dieId = "OZU-013",
                        bends = Bends.Select(row => new
                        {
                            bendIndex = row.Step, targetAngleDeg = row.AngleDeg, bendLengthMm = row.LenMm,
                            backgaugeXMm = row.X1Mm, backgaugeRMm = row.R1Mm, fingerZ1Mm = row.Z1Mm, fingerZ2Mm = row.Z2Mm,
                            punchStation = row.Station, flipPart = row.FlipPart,
                        }).ToArray(),
                    }
                });
                using var content = new StringContent(progBody, Encoding.UTF8, "application/json");
                using var _ = await LoopbackHttp.PostAsync(new Uri(baseUri, $"/api/machines/{mid}/program"), content).ConfigureAwait(false);
            }
            catch { }
        }
        if (StreamClient is not null)
            _ = await StreamClient.SendCommandAsync("play").ConfigureAwait(false);
    }

    internal async Task SyncSidecarViewportFocusAsync()
    {
        if (!SimConfig.Enabled || SimConfig.BaseUri is not { } baseUri || !ExternalSimStudioConfig.IsLoopbackHost(baseUri.Host))
            return;
        try
        {
            string mid = Uri.EscapeDataString(ExternalSimStudioConfig.SanitizeMachineId(SimConfig.MachineVariantId));
            string preset = ToolingFocus ? "TOOLING_FOCUS" : "ISO_FRONT_RIGHT";
            string body = JsonSerializer.Serialize(new { ghost_upper_tool = GhostUpperTool, crease_highlight = true, camera_preset = preset }, ContractJson.DefaultOptions);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var _ = await LoopbackHttp.PostAsync(new Uri(baseUri, $"/api/pressbrake/machines/{mid}/viewport-focus"), content).ConfigureAwait(false);
        }
        catch { }
    }

    public async Task ExecuteSafeQuitAsync()
    {
        if (CycleStatusText != "STOPPED" || IsKeypadOpen) return;
        SafeQuitVerified = true;
        RaiseChanged();
        if (_ipc is { IsConnected: true })
            try { _ = await _ipc.SendCommandAsync("QuitPrepare", "{}"); } catch { }
        SafeQuitRequested?.Invoke();
    }
}
