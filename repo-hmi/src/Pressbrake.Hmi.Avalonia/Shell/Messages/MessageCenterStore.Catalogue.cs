namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class MessageCenterStore
{
    private sealed record CatDef(
        string Family,
        string Sev,
        string Owner,
        string Effect,
        string Recov,
        string Ref,
        bool Cond,
        bool Latch,
        string Popup,
        string Vi,
        string En,
        string? Axis = null,
        string? DetVi = null,
        string? DetEn = null);

    private static readonly Dictionary<string, CatDef> Presets = new(StringComparer.Ordinal)
    {
        ["SIM-CONTROL"] = new(
            "CONTROLLER:13", "WARNING", "SIM_SOURCE", "NONE", "NONE", "R01 Controller / 13",
            true, false, "NONE", "Lệnh chu trình chưa được nhận", "Cycle command not accepted"),
        ["SIM-PINCH"] = new(
            "BEAM:13", "ALARM", "SIM_SOURCE", "NONE", "NONE", "R01 Beam / 13",
            true, false, "NONE", "Từ chối dữ liệu điểm kẹp", "Pinch-point data rejected"),
        ["SIM-SOFTLIMIT"] = new(
            "SIM_MACHINE", "ALARM", "SIM_SOURCE", "LATCH_CYCLE", "SIM_VERIFIED", "R01 Controller / 30-31",
            true, true, "NONE", "Lỗi giới hạn mềm", "Software-limit error"),
        ["SIM-INTERLOCK"] = new(
            "SIM_MACHINE", "ALARM", "SIM_SOURCE", "LATCH_CYCLE", "SIM_VERIFIED", "C28 target",
            true, true, "NONE", "Liên động chu trình mô phỏng", "Simulated cycle interlock"),
        ["SIM-FATAL"] = new(
            "SIM_MACHINE", "FATAL", "SIM_SOURCE", "LATCH_CYCLE", "UNVERIFIED_LOCKED", "R01 Controller / 60-63",
            true, true, "NONE", "Lỗi nghiêm trọng từ nguồn", "Fatal source error"),
        ["CALC-LENGTH"] = new(
            "APP_CORRECTIONS", "WARNING", "PB08", "BLOCK_CORRECTION", "NONE", "PB08-B01",
            true, false, "NONE", "Thiếu chiều dài chấn", "Bend length missing"),
        ["APP-INPUT"] = new(
            "APP_CORRECTIONS", "WARNING", "PB08", "BLOCK_CORRECTION", "NONE", "PB08-B01",
            true, false, "NONE", "Giá trị bù không hợp lệ", "Invalid correction input"),
        ["CALC-MODEL"] = new(
            "APP_CORRECTIONS", "WARNING", "PB08", "BLOCK_CORRECTION", "NONE", "PB08-B01",
            true, false, "NONE", "Chưa có kết quả tính bù", "Correction result unavailable"),
        ["CALC-SYNC"] = new(
            "APP_CORRECTIONS", "ALARM", "PB08", "BLOCK_CORRECTION", "NONE", "PB08-B01",
            true, false, "NONE", "Bù Y1/Y2 vượt đồng bộ", "Y1/Y2 sync exceeded", "DUAL"),
        ["APP-REV"] = new(
            "APP_CORRECTIONS", "WARNING", "PB08", "BLOCK_CORRECTION", "NONE", "PB08-B01",
            true, false, "NONE", "Phạm vi Copy đã thay đổi", "Copy scope changed"),
        ["APP-ACCESS"] = new(
            "APP_CORRECTIONS", "WARNING", "PB08", "BLOCK_CORRECTION", "NONE", "PB08-B01",
            true, false, "NONE", "Thao tác hiệu chỉnh bị khóa", "Correction edit blocked"),
        ["APP-SEQUENCE"] = new(
            "APP_OPERATOR", "WARNING", "SIM_SOURCE", "NONE", "NONE", "R01 PDF 37,52",
            true, false, "NONE", "Chưa tìm được thứ tự chấn", "Bend sequence not found"),
        ["APP-GRAPHIC"] = new(
            "APP_OPERATOR", "INFO", "SIM_SOURCE", "NONE", "NONE", "R01 PDF 30",
            true, false, "NONE", "Chương trình tạo ở chế độ đồ họa", "Program created in graphical mode"),
        ["APP-STATION"] = new(
            "APP_OPERATOR", "WARNING", "SIM_SOURCE", "NONE", "NONE", "R01 PDF 74",
            true, false, "NONE", "Chương trình dùng trạm dao", "Program uses tool stations"),
        ["SIM-NOAXIS"] = new(
            "SIM_MACHINE", "WARNING", "SIM_SOURCE", "NONE", "NONE", "R01 PDF 83",
            true, false, "NONE", "Chế độ không định vị cữ", "Backgauge disabled by mode"),
        ["STORE-SAVE"] = new(
            "APP_OPERATOR", "ALARM", "PB02", "NONE", "NONE", "C28 target",
            true, false, "NONE", "Chưa lưu được chương trình", "Program could not be saved"),
        ["APP-QTY"] = new(
            "APP_OPERATOR", "INFO", "PB04", "NONE", "NONE", "PDF36",
            false, false, "QUANTITY", "Đã đủ sản lượng", "Quantity reached"),
        ["SIM-INDEX"] = new(
            "SIM_MACHINE", "WARNING", "SIM_SOURCE", "NONE", "NONE", "PDF19",
            true, false, "INDEXATION", "Dầm chưa xác nhận vị trí chuẩn.", "Beam reference unconfirmed.",
            null, "Chờ trạng thái tham chiếu từ bộ mô phỏng.", "Wait for reference status from the simulator."),
        ["APP-BATCH"] = new(
            "APP_BATCH", "INFO", "SIM_SOURCE", "NONE", "NONE", "PDF71",
            false, false, "BATCH", "Đã nạp chương trình", "Part loaded"),
        ["APP-BATCH-QTY"] = new(
            "APP_BATCH", "INFO", "SIM_SOURCE", "NONE", "NONE", "PDF71",
            false, false, "BATCH", "Đã đủ sản lượng lô", "Batch quantity reached"),
        ["PB12_ESTOP"] = new(
            "SIM_MACHINE", "ALARM", "SIM_SOURCE", "LATCH_CYCLE", "SIM_VERIFIED", "PB12_ESTOP",
            true, true, "NONE", "Dừng khẩn cấp", "Emergency stop latched")
    };
}
