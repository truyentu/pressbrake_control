using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Features.DelemCad;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

/// <summary>
/// <c>DM04-BEND-SEQ</c> (<c>B01</c> / <c>STEP-3D-U3</c>): Persistent OpenGL 3D Foil Hinge Tree
/// viewport with Tooling Focus + CAD black outline edges, smooth 60 fps Unbend/Bend &amp; sequential
/// <c>Step 1 → N</c> Re-index simulation, and exact swept-angle red collision highlighting.
/// </summary>
public sealed class Dm04BendSeqModeView : UserControl
{
    private readonly DelemShellViewModel _vm;
    private readonly OpenGlScene3DControl _gl3d;
    private readonly Grid _glStageHost = new() { ClipToBounds = true, Background = Pal.Canvas3dBg };
    private readonly ContentControl _fallbackHost = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly TextBlock _angleHudTb = new()
    {
        Name = "DelemV2_SeqAngleHudText", FontFamily = Pal.MonoFont, FontSize = 11.5,
        FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
    };
    private Point? _dragPt;
    private double _orbitYawDelta, _orbitPitchDelta, _zoomFactor = 1.0;
    private bool _lastFocusState, _softwareSnapshotActive;
    private long _lastHudTickMs;

    public Dm04BendSeqModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm04BendSeqView";
        _gl3d = new OpenGlScene3DControl(_vm.GpuBudget);
        _gl3d.AttachNativeStore(_vm.SceneStore);

        var hudBadge = new Border
        {
            Background = Pal.Brush(0x1E, 0x29, 0x3B), Opacity = 0.88, CornerRadius = new(3),
            Padding = new(8, 3), Margin = new(10),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Child = _angleHudTb,
        };
        _glStageHost.Children.Add(_fallbackHost);
        _glStageHost.Children.Add(_gl3d);
        _glStageHost.Children.Add(hudBadge);
        WireInteractiveCamera();

        _vm.FoilSim.FrameUpdated += OnFoilFrameUpdated;
        _gl3d.GpuFrameRendered += OnGlStateChanged;
        _gl3d.FallbackTriggered += _ => OnGlStateChanged();
        DetachedFromVisualTree += (_, _) => _vm.FoilSim.StopAnimation();
        Refresh();
    }

    private void OnGlStateChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) UpdateFoilStageVisuals();
        else Dispatcher.UIThread.Post(UpdateFoilStageVisuals);
    }

    public OpenGlScene3DControl Viewport3D => _gl3d;

    public void SetSoftwareSnapshotMode(bool active)
    {
        _softwareSnapshotActive = active;
        UpdateFoilStageVisuals();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        if (_lastFocusState != _vm.ToolingFocus)
        {
            _lastFocusState = _vm.ToolingFocus;
            _orbitYawDelta = _orbitPitchDelta = 0.0;
            _zoomFactor = 1.0;
        }
        SyncCamera();
        UpdateFoilStageVisuals();

        // Detach persistent stage host from previous layout parent before re-embedding
        if (_glStageHost.Parent is Panel prevParent) prevParent.Children.Remove(_glStageHost);

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"{m.IconRailWidth},*,{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var rail = BuildLeftRail(m);
        var stage = BuildSimStage(m, loc);
        var softkeys = BuildSoftkeys(m, loc);
        Grid.SetColumn(rail, 0); Grid.SetColumn(stage, 1); Grid.SetColumn(softkeys, 2);
        root.Children.Add(rail); root.Children.Add(stage); root.Children.Add(softkeys);

        var host = new Grid { Children = { root } };
        if (_vm.ActiveModal == "mosaic") host.Children.Add(Dm04SequenceMosaicModalView.Build(_vm));
        else if (_vm.ActiveModal == "tool_picker") host.Children.Add(DmToolPickerModalView.Build(_vm));
        Content = host;
    }

    private void WireInteractiveCamera()
    {
        _glStageHost.PointerWheelChanged += (_, e) =>
        {
            if (e.Delta.Y == 0) return;
            _zoomFactor = Math.Clamp(_zoomFactor * (e.Delta.Y > 0 ? 1.14 : 1.0 / 1.14), 0.45, 3.8);
            SyncCamera();
            e.Handled = true;
        };
        _glStageHost.PointerPressed += (_, e) => _dragPt = e.GetPosition(_glStageHost);
        _glStageHost.PointerMoved += (_, e) =>
        {
            if (_dragPt is not { } p0) return;
            var p1 = e.GetPosition(_glStageHost); _dragPt = p1;
            _orbitYawDelta = Math.Clamp(_orbitYawDelta + (p1.X - p0.X) * 0.42, -165.0, 165.0);
            _orbitPitchDelta = Math.Clamp(_orbitPitchDelta - (p1.Y - p0.Y) * 0.35, -55.0, 55.0);
            SyncCamera();
        };
        _glStageHost.PointerReleased += (_, _) => _dragPt = null;
        _glStageHost.PointerCaptureLost += (_, _) => _dragPt = null;
    }

    private void SyncCamera()
    {
        var preset = NativePressbrakeSceneStore.GetCameraForPreset(_vm.ToolingFocus ? "TOOLING_FOCUS" : "ISO_FRONT_RIGHT");
        _gl3d.SetCamera(new SceneCameraState(
            preset.YawDeg + _orbitYawDelta, Math.Clamp(preset.PitchDeg + _orbitPitchDelta, -80.0, 80.0),
            Math.Clamp(preset.Zoom * _zoomFactor, 0.35, 6.0), preset.PanX, preset.PanY));
    }

    private void OnFoilFrameUpdated()
    {
        long now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastHudTickMs) < 32) return;
        Interlocked.Exchange(ref _lastHudTickMs, now);
        if (Dispatcher.UIThread.CheckAccess()) UpdateFoilStageVisuals();
        else Dispatcher.UIThread.Post(UpdateFoilStageVisuals);
    }

    private void UpdateFoilStageVisuals()
    {
        var f = _vm.FoilSim.LatestFrame;
        bool hasFoil = f is not null;
        _gl3d.IsVisible = !_softwareSnapshotActive && hasFoil;
        _fallbackHost.IsVisible = _softwareSnapshotActive || !hasFoil || !_gl3d.IsGlInitialized;
        if (f is not null)
        {
            string hitTag = f.HasCollision ? $" · ⚠ {f.CollidingGroup} STOP!" : " · CLEAR";
            _angleHudTb.Text = $"FOIL 3D · {f.PartName} · {f.ActiveBendId} θ={f.ActiveAngleThetaDeg:F1}°/{f.TargetAngleThetaDeg:F1}°{hitTag}";
            if (_softwareSnapshotActive || !_gl3d.IsGlInitialized)
                _fallbackHost.Content = Dm02FlatAnd3DCanvasRenderer.RenderFoilFrame2DProjection(f, _vm.GhostUpperTool, _vm.ToolingFocus, 860, 455);
        }
        else
            _angleHudTb.Text = "FOIL 3D · IDLE";
    }

    private Border BuildLeftRail(DelemViewportMetrics m)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,*,Auto") };
        Control[] items =
        [
            DelemV2Widgets.MakeRailToolBtn("DelemV2_SeqFitBtn", "zoom_fit", "Fit", false, m, () => { _orbitYawDelta = _orbitPitchDelta = 0; _zoomFactor = 1.0; SyncCamera(); }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_Seq2DBtn", "view_2d", "2D", false, m, () => { _vm.DrawingViewMode = "unfolded"; _vm.RequestNavigateMode("DM02-DRAWING"); }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_Seq3DBtn", "view_3d", "3D", true, m, () => { }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_SeqFingerBtn", "finger_rear", "Finger", false, m, () => { }),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_SeqGhostBtn", "ghost_tool", "Ghost", _vm.GhostUpperTool, m, _vm.ToggleGhostTool),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_SeqFocusBtn", "camera_focus", "Focus", _vm.ToolingFocus, m, _vm.ToggleToolingFocus),
            new Border(),
            DelemV2Widgets.MakeRailToolBtn("DelemV2_SeqOrbitBtn", "orbit_3d", "Orbit", false, m, () => { _orbitYawDelta += 25.0; SyncCamera(); }),
        ];
        for (int i = 0; i < items.Length; i++) { items[i].Margin = new(0, 2); Grid.SetRow(items[i], i); g.Children.Add(items[i]); }
        return new Border { Background = Pal.IconRailBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 1, 0), Padding = new(3, 4), Child = g };
    }

    private Grid BuildSimStage(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("*,44"), Background = Pal.Canvas3dBg };
        var viewport = new Grid { ClipToBounds = true };
        viewport.Children.Add(_glStageHost);

        var manip = new StackPanel
        {
            Spacing = 5, Margin = new(12),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Children =
            {
                MakeManipBtn("DelemV2_SeqMirrorBtn", "turn_part", _vm.CurrentBend.FlipPart, m, () => _vm.ToggleStepHorizontalMirror(_vm.SelectedBendIndex)),
                MakeManipBtn("DelemV2_SeqFlipBtn", "flip_part", _vm.PartFlipped, m, _vm.ToggleFlipPart),
                MakeManipBtn("DelemV2_SeqShiftGaugeBtn", "shift_gauge", false, m, () => { _vm.CurrentBend.X1Mm += 5.0; _vm.CurrentBend.X2Mm = _vm.CurrentBend.X1Mm; _vm.SyncFoilFrameToCurrentBend(); _vm.RaiseChanged(); }),
            },
        };
        viewport.Children.Add(manip);

        var diag = _vm.FoilSim.ActiveDiagnostic;
        bool anyCol = _vm.AnyStepCollision || diag is { HasCollision: true };
        var hitRow = _vm.Bends.FirstOrDefault(x => x.HasCollision);
        string colTxt = _vm.CamPlanIsError && !string.IsNullOrWhiteSpace(_vm.CamPlanStatusMessage)
            ? _vm.CamPlanStatusMessage!
            : (diag is { HasCollision: true } ? $"{diag.DiagnosticMessage} ({diag.ExtractionMode})"
                : (_vm.FoilSim.HasImportedRealStep && hitRow is not null
                    ? (loc.IsVi ? $"Bước {hitRow.Step}/{_vm.Bends.Count}: Phát hiện va chạm quét góc — Chọn bước {hitRow.Step} để xem chi tiết!"
                                : $"Step {hitRow.Step}/{_vm.Bends.Count}: Swept collision detected — Select Step {hitRow.Step} to inspect!")
                    : loc["seq.warn"]));
        string okTxt = !string.IsNullOrWhiteSpace(_vm.CamPlanStatusMessage) && !_vm.CamPlanIsError
            ? _vm.CamPlanStatusMessage!
            : (loc.IsVi
                ? $"Đã xử lý va chạm: Tất cả {_vm.Bends.Count}/{_vm.Bends.Count} bước chấn hợp lệ (✓) — Sẵn sàng chuyển sang Auto!"
                : $"Collision Resolved: All {_vm.Bends.Count}/{_vm.Bends.Count} bends verified collision-free (✓) — Ready for Auto!");

        var cb = _vm.CurrentBend;
        string bgMeta = $"X={_vm.FormatLen(cb.X1Mm, "F1")}/{_vm.FormatLen(cb.X2Mm, "F1")} R={_vm.FormatLen(cb.R1Mm, "F0")} Z={_vm.FormatLen(cb.Z1Mm, "F0")}-{_vm.FormatLen(cb.Z2Mm, "F0")}{(cb.RetractEnabled ? " X-RET" : "")} {cb.HorizontalMirrorTag}";
        var stripGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var warnTb = new TextBlock { Name = "DelemV2_SeqStatusText", Text = anyCol ? colTxt : okTxt, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = anyCol ? Pal.TextCollisionDark : Pal.TextOkDark, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var metaTb = new TextBlock { Name = "DelemV2_SeqMetaText", Text = $"S{cb.Station} · Step {cb.Step}/{_vm.Bends.Count} [{string.Join("→", _vm.Bends.Select(x => x.OrigCrease))}] · {bgMeta}", FontSize = 10.8, Foreground = anyCol ? Pal.TextCollisionDark : Pal.TextOkDark, VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0) };
        Grid.SetColumn(warnTb, 0); Grid.SetColumn(metaTb, 1); stripGrid.Children.Add(warnTb); stripGrid.Children.Add(metaTb);

        var bottomStrip = new Border
        {
            Background = anyCol ? Pal.CollisionRowBg : Pal.OkBannerBg,
            BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 1, 0, 0), Padding = new(12, 0), Child = stripGrid,
        };
        Grid.SetRow(viewport, 0); Grid.SetRow(bottomStrip, 1);
        g.Children.Add(viewport); g.Children.Add(bottomStrip);
        return g;
    }

    private Border BuildSoftkeys(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*,Auto,Auto,Auto,Auto") };
        bool playing = _vm.FoilSim.IsAnimating;
        Control[] btns =
        [
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqUnbendBtn", loc["seq.unbend"], m, _vm.TriggerFoilUnbendStep),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqBendBtn", loc["seq.bend"], m, _vm.TriggerFoilBendStep),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqPlayAllBtn", playing ? loc["seq.stopAnim"] : loc["seq.playAll"], m,
                () => { if (playing) _vm.FoilSim.StopAnimation(); else _vm.TriggerFoilPlayAllSequence(); },
                playing ? SoftkeyTone.Danger : SoftkeyTone.Primary),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqCompBtn", loc["seq.compSeq"], m, _vm.TriggerComputeCamSequence, SoftkeyTone.Upgrade),
            new Border(),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqPickToolBtn", loc.IsVi ? "Đổi dao bước này" : "Pick Step Tool", m, () => _ = _vm.OpenToolPickerAsync("PUNCH"), SoftkeyTone.Primary),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqAssignBtn", loc["seq.chgStation"], m, () => _vm.CycleStepStation(_vm.SelectedBendIndex), SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqMenuBtn", loc["seq.menu"], m, () => _vm.RequestNavigateMode("DM06-AUTO"), SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_SeqOpenMosaicBtn", loc["seq.mosaicBtn"], m, () => _vm.OpenModal("mosaic"), SoftkeyTone.Upgrade),
        ];
        for (int i = 0; i < btns.Length; i++) { btns[i].Margin = new(0, 0, 0, 4); Grid.SetRow(btns[i], i); g.Children.Add(btns[i]); }
        return new Border { Background = Pal.SoftkeyColBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(8), Child = g };
    }

    private static Button MakeManipBtn(string name, string icon, bool active, DelemViewportMetrics m, Action onClick)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            Width = m.MinTouchPx, Height = m.MinTouchPx,
            Background = active ? Pal.DelemBlue : Pal.SoftkeyProgramBg,
            BorderBrush = Pal.DelemDarkBlue, BorderThickness = new(1), CornerRadius = new(2),
            Content = DelemV2Icons.Create(icon, 20, active ? Pal.TextWhite : Pal.DelemDarkBlue),
        };
        b.Click += (_, _) => onClick();
        return b;
    }
}
