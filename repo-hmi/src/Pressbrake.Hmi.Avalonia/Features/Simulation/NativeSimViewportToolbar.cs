using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Simulation;

/// <summary>
/// Compact embedded 3D Pressbrake control strip (camera presets, XRAY toggle, offline
/// playback controls, and SubPhase / H1-H3 / collision / VRAM HUD). Hidden by default when
/// ExternalSimStudioConfig is disabled so all 56/56 PNG baselines remain pixel-identical.
/// </summary>
public sealed class NativeSimViewportToolbar : Border
{
    private static readonly IBrush BarBg = new ImmutableSolidColorBrush(Color.FromArgb(0xDC, 0x11, 0x16, 0x1D));
    private static readonly IBrush BarBorder = new ImmutableSolidColorBrush(Color.FromRgb(0x36, 0x46, 0x56));
    private static readonly IBrush CritFg = new ImmutableSolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B));
    private static readonly IBrush WarnFg = new ImmutableSolidColorBrush(Color.FromRgb(0xFF, 0xCA, 0x57));
    private static readonly IBrush ClearFg = new ImmutableSolidColorBrush(Color.FromRgb(0x73, 0xE6, 0xC8));

    private readonly Button _isoBtn, _frontBtn, _sideBtn, _topBtn, _xrayBtn;
    private readonly Button _playBtn, _pauseBtn, _stepBtn, _resetBtn;
    private readonly TextBlock _hudPhaseText, _hudCollisionText, _hudVramText;

    public NativeSimViewportToolbar(INameScope scope, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(scope);
        Name = "NativeSim_Toolbar";
        Background = BarBg;
        BorderBrush = BarBorder;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);
        Padding = new Thickness(8, 5);
        Margin = new Thickness(10, 0, 148, 12);
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Bottom;
        IsVisible = enabled;

        var font = new FontFamily(Pal.DefaultFontFamily);
        _isoBtn = MakeBtn(scope, "NativeSim_CamIsoBtn", "ISO", () => PresetRequested?.Invoke("ISO_FRONT_RIGHT"));
        _frontBtn = MakeBtn(scope, "NativeSim_CamFrontBtn", "FRONT", () => PresetRequested?.Invoke("FRONT"));
        _sideBtn = MakeBtn(scope, "NativeSim_CamSideBtn", "SIDE", () => PresetRequested?.Invoke("SIDE"));
        _topBtn = MakeBtn(scope, "NativeSim_CamTopBtn", "TOP", () => PresetRequested?.Invoke("TOP"));
        _xrayBtn = MakeBtn(scope, "NativeSim_XrayBtn", "XRAY", () => XrayToggleRequested?.Invoke());

        _playBtn = MakeBtn(scope, "NativeSim_PlayBtn", "PLAY", () => CommandRequested?.Invoke("play"));
        _pauseBtn = MakeBtn(scope, "NativeSim_PauseBtn", "PAUSE", () => CommandRequested?.Invoke("pause"));
        _stepBtn = MakeBtn(scope, "NativeSim_StepBtn", "STEP", () => CommandRequested?.Invoke("step"));
        _resetBtn = MakeBtn(scope, "NativeSim_ResetBtn", "RESET", () => CommandRequested?.Invoke("reset"));

        _hudPhaseText = MakeHud(scope, "NativeSim_HudPhaseText", font, Pal.WhiteBrush, "IDLE | H0 | Bend 0");
        _hudCollisionText = MakeHud(scope, "NativeSim_HudCollisionText", font, ClearFg, "CLEAR");
        _hudVramText = MakeHud(scope, "NativeSim_HudVramText", font, Pal.WhiteBrush, "0.0 / 128 MB");

        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children = { _isoBtn, _frontBtn, _sideBtn, _topBtn, _xrayBtn, _playBtn, _pauseBtn, _stepBtn, _resetBtn },
        };
        var hudRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { _hudPhaseText, _hudCollisionText, _hudVramText },
        };
        Child = new StackPanel { Children = { btnRow, hudRow } };
        DesignNameScope.Register(scope, this);
    }

    public event Action<string>? PresetRequested;
    public event Action? XrayToggleRequested;
    public event Action<string>? CommandRequested;

    public string HudPhaseDisplay => _hudPhaseText.Text ?? string.Empty;
    public string HudCollisionDisplay => _hudCollisionText.Text ?? string.Empty;
    public string HudVramDisplay => _hudVramText.Text ?? string.Empty;

    public void SyncFromSnapshot(NativeSceneSnapshot snap, long allocatedGpuBytes)
    {
        var st = snap.State;
        _hudPhaseText.Text = $"{st.SubPhase} | {st.AutomationHandshake} | Bend {st.ActiveBendIndex} ({st.CommittedBends} done)";
        _hudCollisionText.Text = st.GuardTripped ? $"AOPD TRIP | {st.CollisionSummary}" : st.CollisionSummary;
        _hudCollisionText.Foreground = st.MaxCollision == CollisionSeverityKind.Critical || st.GuardTripped
            ? CritFg
            : st.MaxCollision == CollisionSeverityKind.Warning ? WarnFg : ClearFg;

        double mb = Math.Max(0.0, allocatedGpuBytes) / (1024.0 * 1024.0);
        _hudVramText.Text = string.Format(CultureInfo.InvariantCulture, "VRAM {0:F1} / 128 MB", mb);
        _xrayBtn.Content = snap.XrayVisible ? "XRAY ON" : "XRAY OFF";
        _xrayBtn.Background = snap.XrayVisible ? Pal.SkyPrimaryBtnTealBrush : Pal.BottomTileTealBrush;

        HighlightPreset(_isoBtn, snap.CameraPreset == "ISO_FRONT_RIGHT");
        HighlightPreset(_frontBtn, snap.CameraPreset == "FRONT");
        HighlightPreset(_sideBtn, snap.CameraPreset == "SIDE");
        HighlightPreset(_topBtn, snap.CameraPreset == "TOP");
    }

    private static void HighlightPreset(Button btn, bool active)
    {
        btn.Background = active ? Pal.ConfirmButtonBackgroundBrush : Pal.BottomTileTealBrush;
        btn.Foreground = active ? Pal.ConfirmButtonInkBrush : Pal.WhiteBrush;
    }

    private static Button MakeBtn(INameScope scope, string name, string text, Action click)
    {
        var b = new Button
        {
            Name = name,
            Theme = IndustrialControlThemes.TileButton,
            Background = Pal.BottomTileTealBrush,
            Foreground = Pal.WhiteBrush,
            Height = 28,
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            Padding = new Thickness(8, 0),
            Content = text,
        };
        b.Click += (_, _) => click();
        return DesignNameScope.Register(scope, b);
    }

    private static TextBlock MakeHud(INameScope scope, string name, FontFamily font, IBrush fg, string text) =>
        DesignNameScope.Register(scope, new TextBlock
        {
            Name = name,
            FontFamily = font,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = fg,
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
        });
}
