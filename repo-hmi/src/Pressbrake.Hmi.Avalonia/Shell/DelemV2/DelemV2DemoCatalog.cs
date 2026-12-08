namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

public sealed class DelemBendRow
{
    public int Step { get; set; }
    public int OrigCrease { get; set; }
    public double LenMm { get; set; }
    public double PosMm { get; set; }
    public double AngleDeg { get; set; }
    public double YMm { get; set; }
    public double X1Mm { get; set; }
    public double X2Mm { get; set; }
    public double R1Mm { get; set; }
    public double Z1Mm { get; set; }
    public double Z2Mm { get; set; }
    public int ForceKn { get; set; }
    public double OpeningMm { get; set; }
    public double CorrA1Deg { get; set; }
    public double CorrA2Deg { get; set; }
    public double CorrXMm { get; set; }
    public double RetractMm { get; set; }
    public bool RetractEnabled { get; set; }
    public int Station { get; set; }
    public bool FlipPart { get; set; }
    public bool HasCollision { get; set; }
    public string HorizontalMirrorTag => FlipPart ? "*2" : "*1";
    public string? CpfStopKind { get; set; }
    public string? PunchLabel { get; set; }
    public string? DieLabel { get; set; }
    public string? CollisionDetail { get; set; }
}

public sealed record DelemProductItem(
    string Id, string Desc, int Bends, string TypeCode, string ThickMm, string LenMm, string DateText, string ThumbKind);

public sealed record DelemToolStationItem(
    int Station, string Role, string ToolId, double LenMm, double PosMm, string Orient, string Heel, double HeightMm, double AngleDeg, double RadiusMm);

public sealed record DelemSegmentItem(
    string SegNo, string ToolId, double LenMm, double PosMm, string Orient, string Heel, double HeightMm, double AngleDeg, double RadiusMm);

public sealed record DelemMaterialItem(
    int SlotId, string Name, int SigmaMpa, int EModMpa, double NExp, double KFactor, int CasHits);

public sealed record DelemPunchItem(
    string ToolId, string Shape, string AngleText, string HeightText, string RadiusText, string MaxLoadText, string SegsText);

public sealed record DelemSmcSlotItem(
    string Slot, string AxisName, string ActualMm, string SetpointMm, string SpeedText, string PlcState, string BusChannel);

public sealed class DelemAlarmItem
{
    public required string Code { get; init; }
    public required string Severity { get; init; }
    public required string TimeText { get; init; }
    public required string Source { get; init; }
    public required string MessageVi { get; init; }
    public required string MessageEn { get; init; }
    public bool Acked { get; set; }
    public bool SourceCleared { get; set; }
}

/// <summary>
/// Canonical UI-V2 working catalog aligned 1:1 with frozen <c>B01</c> baselines
/// (<c>6000_Cage</c>, 8 products, 3 segmented stations, 99-slot materials, 16-slot SMC606, PB12 alarms).
/// </summary>
public static class DelemV2DemoCatalog
{
    public static List<DelemBendRow> CreateDefaultBends() =>
    [
        Make(1, 92.0, 1020.0, 90.0, 883.12, 35.00, 12.0, 960, 1080, 8, 1.00, 0.30, 2.0, 1, false),
        Make(2, 92.0, 1020.0, 90.0, 883.12, 35.00, 12.0, 960, 1080, 8, 1.00, 0.30, 2.0, 1, false),
        Make(3, 124.0, 1476.0, 90.0, 883.05, 61.00, 12.0, 1410, 1540, 11, 0.80, 0.20, 4.0, 2, false),
        Make(4, 60.0, 1476.0, 135.0, 886.40, 20.00, 15.0, 1440, 1510, 4, 0.50, 0.00, 0.0, 2, false),
        Make(5, 30.0, 1476.0, 90.0, 883.00, 127.80, 0.0, 1455, 1495, 3, 1.00, 0.30, 0.0, 2, false),
        Make(6, 84.0, 1476.0, 90.0, 883.00, 42.50, 18.0, 1430, 1520, 7, 0.00, 0.00, 5.0, 2, true),
        Make(7, 92.0, 1922.5, 90.0, 883.00, 84.20, 10.0, 1875, 1970, 8, 1.00, 0.30, 3.0, 3, false),
        Make(8, 92.0, 1922.5, 90.0, 883.00, 84.20, 10.0, 1875, 1970, 8, 1.00, 0.30, 3.0, 3, false),
        Make(9, 110.0, 1476.0, 90.0, 882.95, 58.00, 14.0, 1420, 1530, 10, 0.90, 0.15, 4.0, 2, false),
        Make(10, 45.0, 1020.0, 90.0, 883.10, 24.00, 8.0, 995, 1045, 4, 1.00, 0.10, 2.0, 1, false),
        Make(11, 124.0, 1922.5, 90.0, 882.90, 112.00, 16.0, 1860, 1985, 11, 1.10, 0.25, 6.0, 3, false),
    ];

    public static List<DelemProductItem> CreateProducts() =>
    [
        new("5800_Arrow", "Customer B — Steel Bracket", 5, "P2D", "1.00", "600.0", "02-12-2026", "2d"),
        new("5900_Box", "Customer C — Deep Enclosure", 6, "P3D", "1.50", "250.0", "03-12-2026", "box"),
        new("6000_Cage", "Customer C — Aluminum Cage", 11, "P3D", "1.00", "124.0", "06-12-2026", "cage"),
        new("7100_Hemming", "Customer B — Door Edge Hem", 6, "P2D", "1.00", "1200.0", "01-12-2026", "hem"),
        new("7200_Bumping", "Customer B — R80 Hopper", 13, "P2D", "2.00", "500.0", "29-11-2026", "arc"),
        new("7300_Simple", "Customer B — Z-Channel", 3, "P2D", "3.00", "1000.0", "28-11-2026", "z"),
        new("7400_Numerical", "Customer A — Table Program", 6, "P--", "1.00", "600.0", "25-11-2026", "num"),
        new("8100_MotorCover", "Imported 3D .STEP Assembly", 8, "STEP", "2.00", "840.0", "06-12-2026", "step"),
    ];

    public static List<DelemToolStationItem> CreateStations() =>
    [
        new(1, "Punch", "Delem 05 H170-A28-R10", 600.0, 450.0, "normal", "left", 170.0, 28.0, 1.00),
        new(1, "Die", "Delem 04 H120-A30-V124", 600.0, 450.0, "normal", "—", 120.0, 30.0, 1.50),
        new(2, "Punch", "Delem 05 H170-A28-R10", 600.0, 1350.0, "normal", "both", 170.0, 28.0, 1.00),
        new(2, "Die", "Delem 04 H120-A30-V124", 600.0, 1350.0, "normal", "—", 120.0, 30.0, 1.50),
        new(3, "Punch", "Delem 03 H170-A86-R10", 500.0, 2250.0, "reversed", "right", 170.0, 86.0, 1.00),
        new(3, "Die", "Delem 01 H120-A30-V062", 500.0, 2250.0, "normal", "—", 120.0, 30.0, 1.00),
    ];

    public static List<DelemSegmentItem> CreateSegments() =>
    [
        new("S2-1 (Horn L)", "Delem 05 H170-A28-R10", 100.0, 1350.0, "normal", "left", 170.0, 28.0, 1.00),
        new("S2-2", "Delem 05 H170-A28-R10", 200.0, 1450.0, "normal", "none", 170.0, 28.0, 1.00),
        new("S2-3", "Delem 05 H170-A28-R10", 150.0, 1650.0, "normal", "none", 170.0, 28.0, 1.00),
        new("S2-4", "Delem 05 H170-A28-R10", 50.0, 1800.0, "normal", "none", 170.0, 28.0, 1.00),
        new("S2-5 (Horn R)", "Delem 05 H170-A28-R10", 100.0, 1850.0, "normal", "right", 170.0, 28.0, 1.00),
    ];

    public static List<DelemMaterialItem> CreateMaterials() =>
    [
        new(1, "STEEL (1.0037 / S235JR)", 420, 210000, 0.18, 0.42, 142),
        new(2, "ALUMINUM (5052-H32)", 210, 70000, 0.14, 0.38, 38),
        new(3, "ZINC TITANIUM", 200, 94000, 0.12, 0.40, 9),
        new(4, "STAINLESS (1.4301 / 304)", 680, 200000, 0.24, 0.45, 64),
        new(5, "HARDOX 450 ABRASION", 1200, 210000, 0.11, 0.47, 12),
        new(6, "COPPER C11000 (Custom)", 250, 117000, 0.21, 0.41, 5),
    ];

    public static List<DelemPunchItem> CreatePunches() =>
    [
        new("Delem 01 H170-A56-R10", "standard", "56.0°", "170.0", "1.00", "1000 kN/m", "8 segs"),
        new("Delem 02 H220-A86-R10", "gooseneck", "86.0°", "220.0", "1.00", "800 kN/m", "5 segs"),
        new("Delem 03 H170-A86-R10", "standard", "86.0°", "170.0", "1.00", "1100 kN/m", "5 segs"),
        new("Delem 05 H170-A28-R10", "gooseneck", "28.0°", "170.0", "1.00", "700 kN/m", "5 segs"),
        new("Delem 07 Air + Hemming", "air + hem", "28.0°", "170.0", "1.00", "650 kN/m", "4 segs"),
        new("Delem 08 Big Radius", "big radius", "—", "170.0", "20.00", "1200 kN/m", "1 solid"),
    ];

    public static List<DelemSmcSlotItem> CreateSmc606Slots() =>
    [
        new("S00", "Y1-Left", "883.00", "883.00", "0.0", "STANDSTILL (Ref OK)", "Pulse/Scale0 4MHz"),
        new("S01", "Y2-Right", "883.00", "883.00", "0.0", "STANDSTILL (Sync Δ=0.00)", "Pulse/Scale1 4MHz"),
        new("S02", "X1-Gauge", "84.20", "84.20", "100%", "IN_POSITION", "SMC606 Axis 2"),
        new("S03", "X2-Gauge", "84.20", "84.20", "100%", "IN_POSITION", "SMC606 Axis 3"),
        new("S04", "R1-Height", "10.00", "10.00", "80%", "IN_POSITION", "SMC606 Axis 4"),
        new("S05", "R2-Height", "10.00", "10.00", "80%", "IN_POSITION", "SMC606 Axis 5"),
        new("S06", "Z1-Finger", "1875.0", "1875.0", "100%", "IN_POSITION", "CANopen Node 6"),
        new("S07", "Z2-Finger", "1970.0", "1970.0", "100%", "IN_POSITION", "CANopen Node 7"),
        new("S08", "V-Crown", "0.10", "0.10", "50%", "COMPENSATED", "CAN0 Crowning"),
        new("S09", "SF1-Follow", "0.00", "0.00", "CAM", "IDLE_HOME", "Cam Slave Pou04"),
    ];

    public static List<DelemAlarmItem> CreateAlarms() =>
    [
        new() { Code = "AL-606-04", Severity = "crit", TimeText = "17:18:04", Source = "BendSeq / Step 6",
            MessageVi = "Phát hiện va chạm cánh hộp sau vào dầm trên tại Bước 6 — đã khóa nút START.",
                MessageEn = "Rear flange collision against upper beam at Step 6 — Cycle START interlocked.", Acked = false, SourceCleared = false },
        new() { Code = "WR-CAS-12", Severity = "warn", TimeText = "17:12:40", Source = "SQLite CAS",
            MessageVi = "Độ dày đo thực tế lệch +0.08 mm so với danh nghĩa; gợi ý cập nhật G-corr. thickness.",
                MessageEn = "Measured sheet thickness +0.08 mm above nominal; check G-corr. thickness.", Acked = true, SourceCleared = false },
        new() { Code = "IN-SIM-01", Severity = "info", TimeText = "16:50:00", Source = "SMC606 Twin",
            MessageVi = "Đang chạy chế độ Virtual-PLC nội bộ (hardware_authorized=false). Không phát xung ra máy thật.",
                MessageEn = "Running loopback Virtual-PLC Twin (hardware_authorized=false). Physical drives isolated.", Acked = true, SourceCleared = true },
    ];

    private static DelemBendRow Make(
        int step, double len, double pos, double ang, double y, double x, double r,
        double z1, double z2, int f, double ca, double cx, double ret, int st, bool col) => new()
        {
            Step = step, OrigCrease = step, LenMm = len, PosMm = pos, AngleDeg = ang, YMm = y,
            X1Mm = x, X2Mm = x, R1Mm = r, Z1Mm = z1, Z2Mm = z2, ForceKn = f, OpeningMm = 95.0,
            CorrA1Deg = ca, CorrA2Deg = ca, CorrXMm = cx, RetractMm = ret, Station = st, HasCollision = col,
        };
}
