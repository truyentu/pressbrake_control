using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

/// <summary>
/// <c>DM10-HELP</c> (<c>B01</c>): Messages &amp; Alarm Centre with explicit <c>ACKED</c> vs
/// <c>ACTIVE_SOURCE / CLEARED</c> separation (<c>HP-F01</c> / <c>HP-A01</c>), Context-Sensitive
/// Operator Help Reader, and System &amp; Provenance Info (<c>HP-F02</c>).
/// </summary>
public sealed class Dm10HelpModeView : UserControl
{
    private readonly DelemShellViewModel _vm;

    public Dm10HelpModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm10HelpView";
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        Content = _vm.HelpTab switch
        {
            "manual" => BuildManualReaderTab(m, loc),
            "sysinfo" => BuildSystemInfoTab(m, loc),
            _ => BuildAlarmsTab(m, loc),
        };
    }

    private Control BuildAlarmsTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"), Background = Pal.WorkspaceBg };
        var main = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new(14, 10) };

        var title = DelemV2Widgets.MakeGroupTitle(
            isVi ? "Trung tâm Cảnh báo & Thông điệp PLC/3D (Ch.1.6.8 + PB12: Tách biệt ACK và Xóa Nguồn Lỗi)"
                 : "PLC & 3D Messages Centre (Ch.1.6.8 + PB12: Explicit ACK vs Source-Clear)", m);

        var rows = new StackPanel();
        var hdr = new Grid { ColumnDefinitions = new ColumnDefinitions("110,90,140,*,110,120"), Background = Pal.TableHeaderBg };
        string[] hs = ["Code", "Time", "Source", "Message", "ACK State", "Source State"];
        for (int i = 0; i < hs.Length; i++)
        {
            var tb = new TextBlock { Text = hs[i], FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary, Margin = new(8, 6) };
            Grid.SetColumn(tb, i); hdr.Children.Add(tb);
        }
        rows.Children.Add(hdr);

        for (int i = 0; i < _vm.Alarms.Count; i++)
        {
            int cap = i;
            var a = _vm.Alarms[i];
            bool sel = i == _vm.SelectedAlarmIndex;
            var bg = sel ? Pal.DelemBlue : (a.Severity == "crit" && !a.Acked ? Pal.CollisionRowBg : (a.Severity == "warn" ? Pal.WarnBannerBg : Pal.WorkspaceBg));
            var fg = sel ? Pal.TextWhite : (a.Severity == "crit" && !a.Acked ? Pal.TextCollisionDark : (a.Severity == "warn" ? Pal.TextWarnDark : Pal.TextPrimary));

            var rg = new Grid { ColumnDefinitions = new ColumnDefinitions("110,90,140,*,110,120") };
            string[] cs =
            [
                a.Code, a.TimeText, a.Source, isVi ? a.MessageVi : a.MessageEn,
                a.Acked ? "ACKED ✓" : "UNACKED !", a.SourceCleared ? "CLEARED" : "ACTIVE_SOURCE"
            ];
            for (int c = 0; c < cs.Length; c++)
            {
                var tb = new TextBlock
                {
                    Text = cs[c], FontSize = m.SmallFontSize,
                    FontWeight = c is 0 or 4 || sel ? FontWeight.Bold : FontWeight.Normal,
                    Foreground = fg, Margin = new(8, 6), TextTrimming = TextTrimming.CharacterEllipsis,
                };
                Grid.SetColumn(tb, c); rg.Children.Add(tb);
            }

            var btn = new Button
            {
                Name = $"DelemV2_AlarmRow_{i}", Theme = IndustrialControlThemes.TileButton, MinHeight = m.MinTouchPx - 8,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = bg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = rg,
            };
            btn.Click += (_, _) => { _vm.SelectedAlarmIndex = cap; _vm.RaiseChanged(); };
            rows.Children.Add(btn);
        }

        var tblBox = new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Margin = new(0, 4, 0, 8), Child = new ScrollViewer { Content = rows } };
        var ruleBar = new Border
        {
            Background = Pal.WarnBannerBg, BorderBrush = Pal.BorderWarn, BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 7),
            Child = new TextBlock { Text = loc["hlp.pb12Rule"], FontSize = m.SmallFontSize, Foreground = Pal.TextWarnDark, TextWrapping = TextWrapping.Wrap },
        };

        Grid.SetRow(title, 0); Grid.SetRow(tblBox, 1); Grid.SetRow(ruleBar, 2);
        main.Children.Add(title); main.Children.Add(tblBox); main.Children.Add(ruleBar);

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_HelpAckBtn", isVi ? "Xác nhận (ACK)" : "ACK selected", SoftkeyTone.Upgrade, _vm.AckSelectedAlarm),
            ("DelemV2_HelpJumpSeqBtn", isVi ? "Mở Thứ tự chấn" : "go bend seq.", SoftkeyTone.Primary, () => _vm.RequestNavigateMode("DM04-BEND-SEQ")),
            ("DelemV2_HelpGoManBtn", isVi ? "Tra cứu Mã lỗi" : "context help", SoftkeyTone.Secondary, () => _vm.SetSubTab("manual")),
            ("DelemV2_HelpGoSysBtn", isVi ? "Thông tin Hệ" : "system info", SoftkeyTone.Secondary, () => _vm.SetSubTab("sysinfo")));

        Grid.SetColumn(main, 0); Grid.SetColumn(sk, 1);
        root.Children.Add(main); root.Children.Add(sk);
        return root;
    }

    private Control BuildManualReaderTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        (string Title, string Body)[] topics = isVi
            ? [
                ("1. Giao diện 3-Zone DA-69S & Responsive 5 Độ phân giải",
                    "Ở 1920×1080, 1600×900 và 1366×768, màn hình Tự động & Chương trình hiển thị đồng thời 3 cột (Tab phụ, Thông số, Khung 3D + Sơ đồ dao). Ở 1280×800 và " +
                        "1280×1024, hệ thống xếp dải 3D lên trên (Compact Stack) với 0 Viewbox blur và nút >= 44 px."),
                ("2. Nhập trực tiếp Phôi 3D .STEP & Trải phẳng (UP-01)",
                    "Từ Sản phẩm (Products), bấm 'Nhập 3D .STEP' để kiểm tra độ dày tấm đồng nhất (từ chối khối đặc bằng ERR_NON_SHEET_METAL) và trải phẳng theo BA = " +
                        "θ·(Ri + K·t)."),
                ("3. Xử lý Va chạm bằng Tổng quan Lưới 3D (UP-02)",
                    "Khi bước chấn báo cờ đỏ (!), nút START bị khóa an toàn. Mở Thứ tự chấn -> Tổng quan lưới để Đảo bước (Swap 5↔6) hoặc Lật phôi xóa va chạm."),
                ("4. Khóa An toàn Phần cứng SMC606 (Safety Gate)",
                    "Mọi phiên chạy giữ cứng hardware_authorized = false. Bấm Xác nhận (ACK) không bao giờ tự kích hoạt máy khi ACTIVE_SOURCE chưa CLEARED.")
              ]
            : [
                ("1. DA-69S 3-Zone & 5-Resolution Responsive Architecture",
                    "At 1920×1080, 1600×900, and 1366×768, Auto and Program render 3 simultaneous zones. At 1280×800 and 1280×1024, the 3D + 2D Tool Dock moves into a " +
                        "top Compact Stack band with 0 Viewbox blur and >= 44 px touch targets."),
                ("2. On-Controller 3D .STEP Unfolding (UP-01)",
                    "From Products, open 'Import 3D .STEP' to validate uniform sheet-metal wall thickness (rejecting solid blocks with ERR_NON_SHEET_METAL) and unfold " +
                        "via BA = θ·(Ri + K·t)."),
                ("3. Resolving Collisions via Sequence Mosaic (UP-02)",
                    "Red (!) step flags interlock Cycle START. Open Bend sequence -> show bendseq. to Swap 5↔6 or Flip Part and clear all collisions."),
                ("4. SMC606 Hardware Safety Gate",
                    "All sessions enforce hardware_authorized = false. Acknowledging an alarm (ACK) never unblocks motion while ACTIVE_SOURCE remains un-cleared.")
              ];

        int idx = Math.Clamp(_vm.SelectedHelpTopic, 0, topics.Length - 1);
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"), Background = Pal.WorkspaceBg };
        var split = new Grid { ColumnDefinitions = new ColumnDefinitions($"{(m.IsCompactStack ? 230 : 280)},*"), Margin = new(14, 10) };

        var toc = new StackPanel();
        for (int i = 0; i < topics.Length; i++)
        {
            int cap = i;
            bool act = i == idx;
            var b = new Button
            {
                Name = $"DelemV2_HelpTopic_{i}", Theme = IndustrialControlThemes.TileButton, MinHeight = m.MinTouchPx,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = act ? Pal.DelemBlue : Pal.SettingBarBg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(10, 6),
                Content = new TextBlock { Text = topics[i].Title, FontSize = m.SmallFontSize, FontWeight = FontWeight.SemiBold,
                    Foreground = act ? Pal.TextWhite : Pal.TextPrimary, TextWrapping = TextWrapping.Wrap },
            };
            b.Click += (_, _) => { _vm.SelectedHelpTopic = cap; _vm.RaiseChanged(); };
            toc.Children.Add(b);
        }

        var tocBox = new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Margin = new(0, 0, 10, 0), Child = new ScrollViewer { Content = toc } };
        var artBox = new Border
        {
            BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Padding = new(16), Background = Pal.WorkspaceBg,
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = topics[idx].Title, FontSize = m.BaseFontSize + 2, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
                        TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = topics[idx].Body, FontSize = m.BaseFontSize, Foreground = Pal.TextPrimary, TextWrapping = TextWrapping.Wrap, LineHeight = 22 },
                    new Border
                    {
                        Background = Pal.OkBannerBg, BorderBrush = Pal.Brush(0x86, 0xEF, 0xAC), BorderThickness = new(1), Padding = new(10), CornerRadius = new(3),
                        Child = new TextBlock { Text = "Reference: Delem DA-69T V3.4 (8076-9119A) + DA-69S Full HD (8097-910A) + SMC606-IEC Twin.",
                            FontSize = m.SmallFontSize, FontWeight = FontWeight.SemiBold, Foreground = Pal.TextOkDark, TextWrapping = TextWrapping.Wrap },
                    },
                },
            },
        };

        Grid.SetColumn(tocBox, 0); Grid.SetColumn(artBox, 1);
        split.Children.Add(tocBox); split.Children.Add(artBox);

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_HelpBackAlarmsBtn", isVi ? $"Cảnh báo ({_vm.UnackedAlarmCount})" : $"messages ({_vm.UnackedAlarmCount})", SoftkeyTone.Primary,
                () => _vm.SetSubTab("alarms")),
            ("DelemV2_HelpSysBtn2", isVi ? "Phiên bản" : "versions", SoftkeyTone.Secondary, () => _vm.SetSubTab("sysinfo")));

        Grid.SetColumn(split, 0); Grid.SetColumn(sk, 1);
        root.Children.Add(split); root.Children.Add(sk);
        return root;
    }

    private Control BuildSystemInfoTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"), Background = Pal.WorkspaceBg };
        var left = new StackPanel
        {
            Spacing = 6, Margin = new(14, 10),
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(isVi ? "Thông tin Phiên bản, Kiến trúc 5-Repo & Khóa An toàn (INFORMATION)" : "System Software & Provenance Information", m),
                DelemV2Widgets.MakeSettingBar("DelemV2_InfoUiRow", "Control UI Generation", "= UI-V2 Delem DA-69S Inspired (1920×1080 Responsive)", true, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_InfoVerRow", "Application & Contracts Version", "= v0.3.0 · Pressbrake.Contracts v1.3.1 (16-Slot)", false, m,
                    () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_InfoSimRow", "3D Simulation Engine", "= Embedded OpenGL + Pressbrake Sidecar (127.0.0.1:8000)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_InfoCasRow", "Persistence & Flywheel", "= SQLite Content-Addressable Store (ADR-005)", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_InfoV1Row", "V1 Legacy Baselines Integrity", "= 29/29 PASS · V2 Baselines = 11/11 B01 PASS", false, m, () => { }),
                DelemV2Widgets.MakeSettingBar("DelemV2_InfoSafeRow", "Hardware Authorization State", "= FALSE (Physical Motion Interlocked)", false, m, () => { }),
            },
        };
        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_InfoGoAlarmsBtn", isVi ? "Trung tâm Lỗi" : "alarms", SoftkeyTone.Primary, () => _vm.SetSubTab("alarms")),
            ("DelemV2_InfoGoManBtn", isVi ? "Sổ tay" : "help manual", SoftkeyTone.Secondary, () => _vm.SetSubTab("manual")));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(sk, 1);
        root.Children.Add(sc); root.Children.Add(sk);
        return root;
    }
}
