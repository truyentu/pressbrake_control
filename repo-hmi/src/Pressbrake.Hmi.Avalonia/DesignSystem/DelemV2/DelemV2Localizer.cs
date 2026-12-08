namespace Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;

/// <summary>
/// Complete bilingual (<c>VI</c>/<c>EN</c>) dictionary for UI-V2 Delem DA-69S across all
/// <c>11/11</c> frozen <c>B01</c> baselines (<c>DM-SHELL</c> + <c>DM01..DM10</c>).
/// </summary>
public sealed class DelemV2Localizer
{
    private static readonly Dictionary<string, (string Vi, string En)> Table = new(StringComparer.Ordinal)
    {
        ["mode.DM01"] = ("Sản phẩm", "Products"),
        ["mode.DM02"] = ("Bản vẽ", "Drawing"),
        ["mode.DM03"] = ("Gá lắp dao", "Tool setup"),
        ["mode.DM04"] = ("Thứ tự chấn", "Bend sequence"),
        ["mode.DM05"] = ("Chương trình", "Program"),
        ["mode.DM06"] = ("Tự động", "Auto"),
        ["mode.DM07"] = ("Bằng tay", "Manual"),
        ["mode.DM08"] = ("Cài đặt", "Settings"),
        ["mode.DM09"] = ("Cấu hình máy", "Machine"),
        ["mode.DM10"] = ("Trợ giúp", "Help"),

        ["sub.main"] = ("Chính", "Main"),
        ["sub.all_bends"] = ("Tất cả bước", "All bends"),
        ["sub.graphical"] = ("Đồ họa 3D", "Graphical"),
        ["sub.macro"] = ("Phóng to số", "Macro"),
        ["sub.manual_pos"] = ("Định vị tay", "Manual positioning"),
        ["sub.corrections"] = ("Bù sai số", "Corrections"),
        ["sub.diagnostics"] = ("Chẩn đoán 16-Slot", "Diagnostics"),
        ["sub.properties"] = ("Thuộc tính phôi", "Properties"),
        ["sub.bend_params"] = ("Thông số chấn", "Bend parameters"),

        ["hdr.unlocked"] = ("Mở khóa", "Unlocked"),
        ["hdr.locked"] = ("Đã khóa sửa", "Locked"),
        ["ctx.product"] = ("Sản phẩm", "Product"),
        ["ctx.prefR"] = ("R mong muốn", "Preferred R"),
        ["ctx.compR"] = ("R tính toán", "Computed R"),
        ["ctx.cycle"] = ("Chu kỳ", "Cycle"),
        ["ctx.bends"] = ("Số bước", "Bends"),
        ["ctx.seqOk"] = ("Chuỗi chấn: 11/11 hợp lệ ✓", "Sequence: 11/11 Collision-Free ✓"),
        ["ctx.safeLock"] = ("SAFETY LOCK: hardware_authorized = false", "SAFETY LOCK: hardware_authorized = false"),

        ["auto.toolsHdr"] = ("Dụng cụ (Chày / Cối)", "Tools"),
        ["auto.punch"] = ("Chày trên", "Punch"),
        ["auto.die"] = ("Cối dưới", "Die"),
        ["auto.crown"] = ("Trục bù võng V", "Crowning V-axis"),
        ["auto.bendHdr"] = ("Thông số bước chấn", "Bend parameters"),
        ["auto.method"] = ("Phương pháp", "Method"),
        ["auto.airBend"] = ("Chấn không khí", "air bend"),
        ["auto.bendLen"] = ("Chiều dài chấn", "Bending length"),
        ["auto.effLen"] = ("Chiều dài hiệu dụng", "Effective bend length"),
        ["auto.prodPos"] = ("Vị trí phôi Z", "Product position"),
        ["auto.prefR"] = ("Bán kính trong", "Preferred radius"),
        ["auto.angle"] = ("Góc chấn", "Angle"),
        ["auto.parallel"] = ("Độ song song Y2", "Parallel"),
        ["auto.opening"] = ("Khoảng mở cối", "Opening"),
        ["auto.forceHdr"] = ("Lực & Giữ đáy", "Force & Timing"),
        ["auto.force"] = ("Lực chấn", "Force"),
        ["auto.dwell"] = ("Thời gian giữ", "Dwell time"),
        ["auto.decomp"] = ("Giải áp", "Decompression"),
        ["auto.corrHdr"] = ("Hiệu chỉnh bước chấn", "Corrections"),
        ["auto.genCorrHdr"] = ("Hiệu chỉnh tổng", "General corrections"),
        ["auto.auxHdr"] = ("Trục cử sau phụ", "Auxiliary axes"),
        ["auto.retract"] = ("Lùi cử (Retract)", "Retract"),
        ["auto.speed"] = ("Tốc độ trục", "Speed"),
        ["auto.casHint"] = ("Hiệu chỉnh 1 nhát thử (Analytical Jacobian → SQLite):", "1-Trial Angle Correction (Analytical Jacobian → SQLite):"),
        ["auto.casApply"] = ("Áp dụng Jacobian ✓", "Apply Jacobian ✓"),
        ["phys.hdr"] = ("Động cơ Vật lý CNC (Vorkov + De Vin + Crowning)", "CNC Air-Bending Physics (Vorkov + De Vin + Crowning)"),
        ["phys.regime"] = ("Chế độ uốn", "Bend regime"),
        ["auto.colBanner"] = ("CẢNH BÁO VA CHẠM BƯỚC 6: Cánh hộp chạm dầm trên — đã khóa nút START!",
            "STEP 6 COLLISION: Rear flange hits upper beam — Cycle START interlocked!"),
        ["auto.ghostBtn"] = ("Làm mờ chày", "Ghost Tool"),
        ["auto.focusBtn"] = ("Cận cảnh cối", "Tooling Focus"),

        ["prog.shiftProd"] = ("Dịch phôi", "shift product"),
        ["prog.shiftGauge"] = ("Dịch cữ", "shift gauge"),
        ["prog.notes"] = ("Ghi chú", "notes"),
        ["prog.addBend"] = ("Thêm bước", "add bend"),
        ["man.safety"] = ("KHÓA AN TOÀN SMC606: Mô phỏng nội bộ (hardware_authorized=false) · Chọn trục để nhích/Teach-in",
            "SMC606 SAFETY INTERLOCK: Offline Virtual-PLC (hardware_authorized=false) · Select axis to Jog/Teach"),

        ["kp.title"] = ("Bàn phím số & Máy tính Delem (Không che vùng 3D)", "Delem Desktop Calculator & Numeric Entry"),
        ["kp.confirm"] = ("Xác nhận ↵", "Enter ↵"),
        ["kp.cancel"] = ("Hủy", "Cancel"),
        ["dirty.title"] = ("Thông số chưa lưu — Chuyển chế độ?", "Unsaved Input — Switch Mode?"),
        ["dirty.discard"] = ("Bỏ thay đổi & Chuyển", "Discard & Switch"),
        ["dirty.stay"] = ("Ở lại trang", "Stay Here"),

        ["prod.workDir"] = ("Thư mục: \\User\\Delem\\Products (8 sản phẩm)", "Work dir.: \\User\\Delem\\Products (8 items)"),
        ["prod.viewGrid"] = ("Lưới hình 3D/2D", "Graphical View"),
        ["prod.viewList"] = ("Danh sách chi tiết", "Normal / List View"),
        ["prod.impStep"] = ("Nhập 3D .STEP (UP-01)", "Import 3D .STEP (UP-01)"),
        ["prod.impDxf"] = ("Nhập 2D .DXF", "Import 2D .DXF"),
        ["prod.newProd"] = ("Sản phẩm mới", "New product"),
        ["prod.newProg"] = ("Chương trình số", "New program"),
        ["prod.viewBtn"] = ("Chế độ xem +", "View +"),
        ["prod.editBtn"] = ("Sao chép / Xóa +", "Edit / Copy +"),
        ["prod.chgDir"] = ("Đổi thư mục", "Change directory"),
        ["prod.stepTitle"] = ("Nhập trực tiếp Phôi 3D .STEP & Tự động Trải phẳng Tấm (UP-01)", "On-Controller 3D .STEP Import & Sheet-Metal Unfolding (UP-01)"),
        ["prod.dxfTitle"] = ("Trình chuyển đổi 2D .DXF & Gán lớp Đường chấn (Layer Mapping)", "2D DXF Layer Mapping & Bendline Converter"),
        ["prod.convert"] = ("Chuyển đổi & Trải phẳng", "Convert & Unfold"),
        ["prod.cancel"] = ("Hủy bỏ", "Cancel"),
        ["prod.browseStep"] = ("Mở file .STEP từ đĩa / USB...", "Browse .STEP from Disk / USB..."),

        ["draw.delSurf"] = ("Xóa mặt bích", "delete surface"),
        ["draw.chgLen"] = ("Đổi chiều dài", "change length"),
        ["draw.marker"] = ("Đánh dấu +", "marker +"),
        ["draw.foil"] = ("Màng bảo vệ", "foil"),
        ["draw.props"] = ("Thuộc tính cạnh", "properties"),
        ["draw.prodProps"] = ("Thuộc tính phôi", "product properties"),
        ["draw.activeSeg"] = ("Cạnh đang chọn", "Selected Element"),
        ["draw.addFlange"] = ("+ Thêm mặt bích 90°", "+ Add 90° Flange"),

        ["tool.vMachine"] = ("Bàn máy", "Machine"),
        ["tool.vSeg"] = ("Đoạn dao", "Segments"),
        ["tool.delCfg"] = ("Xóa cấu hình", "delete config."),
        ["tool.autoSel"] = ("Chọn tự động", "auto select"),
        ["tool.compSeg"] = ("Tính chia đoạn", "compute segments"),
        ["tool.mergeSeg"] = ("Gộp đoạn", "merge segments"),
        ["tool.addTool"] = ("Thêm trạm +", "add +"),
        ["tool.flipTool"] = ("Đảo chiều dao", "flip tool"),
        ["tool.delTool"] = ("Xóa trạm", "delete"),
        ["tool.importProfile"] = ("Nạp JSON/DXF", "Import JSON/DXF"),
        ["tool.assignm"] = ("Ràng buộc", "assignm."),
        ["tool.segFound"] = ("D4851: Tìm thấy tổ hợp đoạn chính xác — sử dụng 5 đoạn tiêu chuẩn (Tổng = 600.0 mm)",
            "D4851: Exact solution found; 5 standard segments used (Total = 600.0 mm)"),

        ["seq.unbend"] = ("Mở phẳng bớt", "unbend"),
        ["seq.bend"] = ("Chấn bước kế", "bend"),
        ["seq.manSel"] = ("Chọn tay", "manual selection"),
        ["seq.compSeq"] = ("Tính tự động +", "compute sequence +"),
        ["seq.assignm"] = ("Ràng buộc", "assignm."),
        ["seq.menu"] = ("Chuỗi chấn +", "bend sequence +"),
        ["seq.mosaicBtn"] = ("Tổng quan lưới (UP-02)", "show bendseq. (UP-02)"),
        ["seq.playAll"] = ("Chạy 1→N tự động", "Play 1→N Auto"),
        ["seq.stopAnim"] = ("Dừng mô phỏng", "Stop Sim"),
        ["seq.mosaicTitle"] = ("Tổng quan Chuỗi chấn 3D — Đảo bước & Lật mặt Phôi (UP-02)", "Bend Sequence Overview — Direct Swap & Part Flip (UP-02)"),
        ["seq.swap56"] = ("Đảo bước 5 ↔ 6 (Xử lý va chạm)", "Swap Bends 5 ↔ 6 (Fix Collision)"),
        ["seq.flipPart"] = ("Lật mặt Trước/Sau (Flip)", "Flip Part Front/Back"),
        ["seq.mirror"] = ("Gương ngang (*1/*2)", "Horiz. Mirror (*1/*2)"),
        ["seq.chgStation"] = ("Đổi trạm / Dao", "Switch Station / Tool"),
        ["seq.closeModal"] = ("Đóng & Áp dụng", "Accept & Close"),
        ["seq.warn"] = ("Bước 6: Va chạm cánh hộp vào dầm trên — Bấm 'Tổng quan lưới' để Đảo bước 5↔6 hoặc Lật phôi!",
            "Step 6 Collision: Rear flange hits upper beam — Open 'show bendseq.' to Swap 5↔6 or Flip!"),
        ["seq.fixed"] = ("Đã xử lý va chạm: Tất cả 11/11 bước chấn hợp lệ (✓) — Sẵn sàng chuyển sang Auto!",
            "Collision Resolved: All 11/11 bends verified collision-free (✓) — Ready for Auto!"),

        ["set.general"] = ("Chung (Đơn vị & Ngôn ngữ)", "General"),
        ["set.materials"] = ("Vật liệu (99 ô)", "Materials"),
        ["set.backup"] = ("Sao lưu SP / Dao", "Backup / restore"),
        ["set.program_cfg"] = ("Tính toán & Chu kỳ", "Computation & Time"),
        ["set.shop_bdt"] = ("Shop BDT & Hiệu chuẩn", "Shop BDT & Calib"),

        ["mac.punches"] = ("Thư viện Chày", "Punches"),
        ["mac.dies"] = ("Thư viện Cối", "Bottom dies"),
        ["mac.frame_3d"] = ("Khung máy 3D (C-Frame)", "Machine 3D Frame"),
        ["mac.backgauge_3d"] = ("Cử sau 3D", "Backgauge 3D"),
        ["mac.smc606"] = ("SMC606 16-Slot (UP-05)", "SMC606 16-Slot (UP-05)"),
        ["mac.maintenance"] = ("Bảo trì, Nhật ký & Thoát", "Maintenance, Logs & Quit"),

        ["hlp.alarms"] = ("Trung tâm Cảnh báo & Lỗi (PB12)", "Messages & Alarm Centre"),
        ["hlp.manual"] = ("Sổ tay Hướng dẫn Ngữ cảnh", "Context Operator Help"),
        ["hlp.sysinfo"] = ("Thông tin Hệ thống & Provenance", "System & Provenance Info"),
        ["hlp.pb12Rule"] = ("Quy tắc An toàn PB12: Bấm Xác nhận đã đọc (ACK) chỉ ghi nhận người vận hành đã thấy cảnh báo, tuyệt đối không tự chuyển máy sang Ready/Run " +
            "nếu nguyên nhân gốc (ACTIVE_SOURCE) chưa được xử lý.",
                "PB12 Safety Rule: Pressing ACK only records operator awareness; it NEVER enables Cycle START while ACTIVE_SOURCE remains un-cleared."),
    };

    public string Language { get; private set; } = "VI";
    public bool IsVi => string.Equals(Language, "VI", StringComparison.OrdinalIgnoreCase);

    public void SetLanguage(string lang)
    {
        Language = string.Equals(lang, "EN", StringComparison.OrdinalIgnoreCase) ? "EN" : "VI";
    }

    public string this[string key] =>
        Table.TryGetValue(key, out var pair) ? (IsVi ? pair.Vi : pair.En) : key;
}
