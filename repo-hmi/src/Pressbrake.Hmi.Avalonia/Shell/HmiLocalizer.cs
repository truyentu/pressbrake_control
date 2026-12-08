using System.ComponentModel;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed class HmiLocalizer : INotifyPropertyChanged
{
    private static readonly Dictionary<string, (string Vi, string En)> Table = new(StringComparer.Ordinal)
    {
        ["banner.disconnected"] = ("MẤT KẾT NỐI CORE — KHÓA LỆNH GHI", "CORE DISCONNECTED — WRITE LOCKED"),
        ["banner.unknown"] = ("ĐANG ĐỐI SOÁT LỆNH UNKNOWN", "RECONCILING UNKNOWN OPERATION"),
        ["banner.ready"] = ("SẴN SÀNG MÔ PHỎNG", "SIMULATION READY"),
        ["clean.title"] = ("KHÓA CẢM ỨNG LAU MÀN HÌNH", "SCREEN CLEANING TOUCH LOCK"),

        ["kp.reset"] = ("Khôi phục", "Reset"),
        ["kp.copy"] = ("Sao chép", "Copy"),
        ["kp.save"] = ("Lưu", "Save"),
        ["pb01.discard"] = ("Bỏ thay đổi", "Discard"),
        ["kp.cancel"] = ("Hủy", "Cancel"),
        ["kp.confirm"] = ("Xác nhận", "Confirm"),
        ["kp.clear"] = ("Xóa", "Clear"),
        ["kp.filter.angle"] = ("Cùng góc", "Same Angle"),
        ["kp.filter.punch"] = ("Cùng chày", "Same Punch"),
        ["kp.filter.die"] = ("Cùng cối", "Same Die"),
        ["kp.filter.length"] = ("Cùng dài", "Same Length"),
        ["kp.filter.reset"] = ("Mặc định lọc", "Reset Filters"),
        ["kp.copy.confirm"] = ("Áp dụng Sao chép", "Confirm Copy"),
        ["kp.copy.back"] = ("Quay lại Keypad", "Back to Keypad"),

        ["field.thickness"] = ("Chiều dày (mm)", "Thickness (mm)"),
        ["field.angle"] = ("Góc chấn (°)", "Angle (°)"),
        ["field.x"] = ("Cữ X (mm)", "Backgauge X (mm)"),
        ["field.r"] = ("Trục R (mm)", "Axis R (mm)"),
        ["field.z1"] = ("Ngón Z1 (mm)", "Finger Z1 (mm)"),
        ["field.z2"] = ("Ngón Z2 (mm)", "Finger Z2 (mm)"),
        ["field.cx"] = ("Bù CX (mm)", "Corr CX (mm)"),
        ["field.cr"] = ("Bù CR (mm)", "Corr CR (mm)"),
        ["field.cz1"] = ("Bù CZ1 (mm)", "Corr CZ1 (mm)"),
        ["field.cz2"] = ("Bù CZ2 (mm)", "Corr CZ2 (mm)"),
        ["field.length"] = ("Chiều dài chấn (mm)", "Bend Length (mm)"),
        ["field.offset"] = ("Độ lệch (mm)", "Offset (mm)"),
        ["field.y"] = ("Độ sâu Y", "Depth Y"),
        ["field.y1"] = ("Độ sâu Y1", "Depth Y1"),
        ["field.y2"] = ("Độ sâu Y2", "Depth Y2"),
        ["field.name"] = ("Tên chương trình", "Part Name"),
        ["field.sigma"] = ("Giới hạn bền σ (N/mm²)", "Sigma UTS (N/mm²)"),
        ["field.opening"] = ("Độ mở TDC (mm)", "Opening (mm)"),
        ["field.speed"] = ("Tốc độ chấn (mm/s)", "Bend Speed (mm/s)"),
        ["field.force"] = ("Lực chấn ghi đè (kN)", "Force Override (kN)"),
        ["field.dwell"] = ("Giữ đáy (ms)", "Dwell (ms)"),
        ["field.retract"] = ("Lùi cữ DX (mm)", "Rear Retract (mm)"),
        ["field.slow_dist"] = ("Khoảng đổi tốc (mm)", "Speed Change Dist (mm)"),

        ["pm.save"] = ("Lưu chương trình", "Save part"),
        ["pm.save_as"] = ("Lưu chương trình thành...", "Save part as..."),
        ["pm.new"] = ("Tạo chương trình mới", "New part"),
        ["pm.load"] = ("Mở chương trình...", "Load part..."),
        ["pm.delete"] = ("Xóa chương trình...", "Delete part..."),
        ["pm.group"] = ("Nhóm chương trình ...", "Group ..."),
        ["pm.batch"] = ("Lô chương trình...", "Batch..."),

        ["pb01.unnamed"] = ("Chưa đặt tên", "Unnamed"),
        ["pb01.next_add"] = ("Tiếp / Thêm", "Next / Add"),
        ["pb01.prev"] = ("Bước trước", "Previous"),
        ["pb01.preview3d"] = ("Xem trước 2D/3D", "2D/3D Preview"),
        ["pb02.title"] = ("Danh sách Chương trình", "Programs"),
        ["pb02.sort_az"] = ("Tên A→Z", "Name A→Z"),
        ["pb02.sort_za"] = ("Tên Z→A", "Name Z→A"),
        ["pb02.del_empty"] = ("Xóa thư mục rỗng", "Delete Empty Folder"),
        ["pb02.file_mgr"] = ("Quản lý Tệp", "File Management"),
        ["pb03.title"] = ("Danh sách Bước chấn", "Bend List"),
        ["pb03.comp_strip"] = ("Chi tiết bù góc & độ sâu", "Compensation & Depth Detail"),
        ["pb03.undo"] = ("Hoàn tác", "Undo"),
        ["pb04.title"] = ("Thuộc tính Chấn", "Bending Attributes"),
        ["pb04.auto_force"] = ("Trở lại Tự động", "Return to Auto"),
        ["pb04.step_expand"] = ("Tách cung tròn", "Step / Expand"),
        ["pb05.title"] = ("Thư viện Chày", "Punches"),
        ["pb05.use_bend"] = ("Dùng cho bước", "Use for Bend"),
        ["pb05.replace"] = ("Thay thế...", "Replace By..."),
        ["pb06.title"] = ("Thư viện Cối", "Dies"),
        ["pb06.more"] = ("Chi tiết L/An toàn", "More"),
        ["tool.dxf_import"] = ("Nhập DXF...", "Import DXF..."),
        ["pb07.title"] = ("Thư viện Vật liệu", "Materials"),
        ["pb07.add"] = ("Thêm vật liệu", "Add Material"),
        ["pb07.clone"] = ("Nhân bản Custom", "Clone to Custom"),
        ["pb07.custom"] = ("Cấu hình Custom", "Custom..."),
        ["pb07c.title"] = ("Cấu hình Vật liệu Custom", "Material Custom"),
        ["pb07c.presets"] = ("Chiều dày mẫu", "Thickness Presets"),
        ["pb07c.springback"] = ("Bù đàn hồi (°)", "Springback (°)"),
        ["pb07c.factor"] = ("Hệ số chiều dày thô", "Raw Thickness Factor"),
        ["pb07c.default_tpl"] = ("Dùng mẫu mặc định", "Use Default Template"),
        ["pb08.title"] = ("Hiệu chỉnh sau chấn", "Bend Corrections"),
        ["pb08.preview"] = ("Xem trước bù góc", "Preview Angle"),
        ["pb08.apply"] = ("Áp dụng", "Apply"),
        ["pb08.reset"] = ("Đặt lại bù góc", "Reset Angle"),
        ["pb08.copy"] = ("Sao chép bù góc...", "Copy Angle..."),
        ["pb08.common_y"] = ("Y Chung", "Common Y"),
        ["pb08.indep_y1y2"] = ("Riêng Y1/Y2", "Indep Y1/Y2"),
        ["pb08.crowning"] = ("Y1/Y2 + Bù vồng", "Y1/Y2 + Crowning"),
        ["pb09.title"] = ("Di chuyển Thủ công", "Manual Movement"),
        ["pb09.menu"] = ("Trình đơn", "Menu"),
        ["pb09.return"] = ("Về trang gọi", "Return to Caller"),
        ["pb09.status"] = ("Trạng thái máy", "Machine Status"),
        ["pb09.close"] = ("Đóng", "Close"),
        ["pb09.up"] = ("Nâng dầm ▲", "Beam Up ▲"),
        ["pb09.stop"] = ("DỪNG", "STOP"),
        ["pb10.title"] = ("Trạng thái Máy", "Machine Status"),
        ["pb10.set"] = ("Đặt", "Set"),
        ["pb10.actual"] = ("Thực", "Actual"),
        ["pb10.tol"] = ("ĐẠT", "TOL"),
        ["pb10.moving"] = ("CHẠY", "MOVING"),
        ["pb10.out"] = ("NGOÀI", "OUT"),
        ["pb10.sim_ready"] = ("MÔ PHỎNG · DỮ LIỆU MẪU", "SIMULATION · SAMPLE DATA"),
        ["pb10.sim_nodata"] = ("MÔ PHỎNG · CHƯA CÓ DỮ LIỆU", "SIMULATION · NO DATA"),
        ["pb12.title"] = ("Thông báo & Lịch sử", "Messages & History"),
        ["pb12.active"] = ("Hiện hành", "Active"),
        ["pb12.history"] = ("Lịch sử phiên", "Session History"),
        ["pb12.ack"] = ("Đã đọc (ACK)", "Mark Read (ACK)"),
        ["pb12.reset"] = ("Đặt lại (Reset)", "Reset Latch"),
        ["pb12.wizard"] = ("Hỗ trợ chuẩn", "Index Wizard"),
        ["pb12.policy"] = ("Lưu trữ", "Retention"),
        ["pb12.delete"] = ("Xóa lịch sử", "Delete History"),
        ["pb12.export"] = ("Xuất JSON", "Export JSON"),
        ["pb01p.title"] = ("Xem trước 2D / 3D", "2D / 3D Simulation Preview"),
        ["pb01p.toggle"] = ("Chuyển 2D ↔ 3D", "Toggle 2D ↔ 3D"),
        ["pb01p.reset_cam"] = ("Đặt lại góc nhìn", "Reset Camera"),
        ["pb01p.fallback_gl"] = ("Chế độ 2D-only: Không có ngữ cảnh OpenGL 3D", "2D-only fallback: OpenGL 3D context unavailable"),
        ["pb01p.fallback_gpu"] = ("Chế độ 2D-only: Vượt trần bộ nhớ GPU 128 MB", "2D-only fallback: 128 MB GPU memory budget exceeded"),

        ["nav.root"] = ("Trình đơn Hệ thống", "System Menu"),
        ["nav.more_tier"] = ("Trình đơn → …", "Menu → …"),
        ["nav.service_tier"] = ("Trình đơn → … → Dịch vụ", "Menu → … → Service"),
        ["nav.manual"] = ("Di chuyển thủ công", "Manual movement"),
        ["nav.more"] = ("…", "…"),
        ["nav.quit"] = ("Thoát (Quit)", "Quit"),
        ["nav.prefs"] = ("Tùy chọn người dùng", "User preferences"),
        ["nav.service"] = ("Dịch vụ (Service)", "Service"),
        ["nav.transfer"] = ("Chuyển gói (Transfer)", "Transfer"),
        ["nav.params"] = ("Tham số (Parameters)", "Parameters"),
        ["nav.info"] = ("Thông tin (Information)", "Information"),
        ["nav.stats"] = ("Thống kê (Statistics)", "Statistics"),
        ["nav.logs"] = ("Nhật ký (Logs)", "Logs"),
        ["nav.backup"] = ("Sao lưu & Khôi phục", "Backup and Restore"),
        ["nav.back_close"] = ("Quay lại / Đóng", "Back / Close"),

        ["pb11.p1"] = ("Tùy chọn 1 — Chung & Phân quyền", "Preferences 1 — General & Auth"),
        ["pb11.p2"] = ("Tùy chọn 2 — Máy & Lùi cữ", "Preferences 2 — Machine & Retract"),
        ["pb11.p3"] = ("Tùy chọn 3 — Đếm & Tính lại", "Preferences 3 — Counter & Recalc"),
        ["pb11.p4"] = ("Tùy chọn 4 — Thư mục Alias", "Preferences 4 — Directory Aliases"),
        ["pb11.p5"] = ("Tùy chọn 5 — Cấu hình Cột Danh sách", "Preferences 5 — Bend List Columns"),
        ["pb11.p6"] = ("Tùy chọn 6 — Cấu hình Nút Số hóa", "Preferences 6 — Numerical Buttons"),
        ["pb11.clock"] = ("Đặt Ngày Giờ Hiển thị", "Set Display Clock"),
        ["pb11.prov"] = ("MÔ PHỎNG · SIM · DEMO PREFERENCES", "SIM · DEMO PREFERENCES"),
        ["pb11.next"] = ("Trang tiếp ▶", "Next ▶"),
        ["pb11.prev"] = ("◀ Trang trước", "◀ Previous"),
        ["pb11.clean"] = ("▲ Lau màn hình (10s)", "▲ Clean Screen (10s)"),

        ["tr.title"] = ("Chuyển gói dữ liệu", "Package Transfer"),
        ["tr.export"] = ("Xuất gói", "Export"),
        ["tr.import"] = ("Nhập gói", "Import"),
        ["tr.stage"] = ("Chuẩn bị (Stage)", "Stage"),
        ["tr.inspect"] = ("Kiểm tra gói", "Inspect"),
        ["tr.dep_consent"] = ("Kèm chày/cối/vật liệu", "Include dependencies"),

        ["info.title"] = ("Thông tin Hệ thống", "System Information"),
        ["info.refresh"] = ("Làm mới", "Refresh"),
        ["info.app"] = ("Ứng dụng HMI", "HMI Application"),
        ["info.contracts"] = ("Giao thức IPC", "IPC Contracts"),
        ["info.model"] = ("Định danh máy", "Machine Model"),
        ["info.profile"] = ("Hồ sơ trục", "Machine Profile"),
        ["info.schema"] = ("Lược đồ cấu hình", "Definition Schema"),
        ["info.calib"] = ("Nguồn hiệu chuẩn", "Calibration Provenance"),
        ["info.axes_decl"] = ("Trục khai báo", "Declared Axes"),
        ["info.ctrl"] = ("Chế độ bộ điều khiển", "Controller Mode"),
        ["info.ctrl_ver"] = ("Phiên bản điều khiển", "Controller Version"),
        ["info.axis_fw"] = ("Firmware trục", "Axis Firmware"),
        ["info.boot"] = ("Phiên khởi động", "Boot Session"),
        ["info.axes_rep"] = ("Trục báo về", "Reported Axes"),
        ["info.cap_mode"] = ("Chế độ vận hành", "Execution Capability"),
        ["info.cap_force"] = ("Tính lực chấn", "Force Capability"),
        ["info.cap_coll"] = ("Kiểm va chạm", "Collision Capability"),
        ["info.cap_params"] = ("Tham số máy", "Parameters Schema"),
        ["info.cap3d"] = ("Chấn 3D", "3D Bending"),
        ["info.os"] = ("Nền tảng hệ điều hành", "OS Platform"),
        ["info.disk"] = ("Bảo vệ ghi đĩa", "Disk Protection"),
        ["info.alias"] = ("Bí danh dữ liệu", "Data Alias"),

        ["br.create"] = ("Tạo sao lưu", "Create Backup"),
        ["br.dry_run"] = ("Kiểm thử (Dry-Run)", "Dry-Run Diff"),
        ["br.preimage"] = ("Lưu bản phục hồi", "Save Preimage"),
        ["br.apply"] = ("Áp dụng Khôi phục", "Apply Restore"),
        ["br.rollback"] = ("Hoàn tác (Rollback)", "Rollback"),
        ["br.post_verify"] = ("Xác minh sau khởi động", "Post-Verify"),
        ["br.delete"] = ("Xóa sao lưu", "Delete Backup"),
        ["br.scope_ack"] = ("Xác nhận phạm vi & khởi động lại", "Acknowledge scope & restart"),

        ["stat.title"] = ("Thống kê Máy", "Machine Statistics"),
        ["stat.prov"] = ("DEMO · BỘ ĐẾM MÁY (TÁCH BIỆT PB04/PB12)", "DEMO · MACHINE COUNTERS (ISOLATED FROM PB04/PB12)"),
        ["stat.bends"] = ("Chu kỳ chấn hoàn tất", "Completed Bends"),
        ["stat.powered"] = ("Thời gian cấp nguồn", "Powered Hours"),
        ["stat.pump"] = ("Giờ chạy bơm (Servo: N/A)", "Pump Hours (Servo: N/A)"),
        ["stat.running"] = ("Thời gian chạy chu trình", "Running Hours"),
        ["stat.alarm"] = ("Thời gian cảnh báo", "Alarm Hours"),
        ["stat.manual"] = ("Chế độ Thủ công", "Manual Mode Hours"),
        ["stat.program"] = ("Chế độ Lập trình", "Program Mode Hours"),
        ["stat.auto"] = ("Chế độ Tự động", "Auto Mode Hours"),
        ["stat.reset_period"] = ("Đặt lại Kỳ (Reset Period)", "Reset Period"),
        ["stat.incomplete_warn"] = ("CẢNH BÁO: Dữ liệu thiếu đoạn / mất nguồn (PARTIAL)", "WARNING: Incomplete / power-loss gap detected (PARTIAL)"),
        ["stat.pump_note"] = (
            "Thích nghi máy chấn servo điện: không có bơm thủy lực (N/A, không phải 0.00 h, không đặt lại).",
            "Servo-electric press brake adaptation: no hydraulic pump (N/A, never 0.00 h, excluded from reset)."),

        ["sl.title"] = ("Nhật ký Dịch vụ", "Service Diagnostic Logs"),
        ["sl.restricted"] = (
            "CHỈ DÀNH CHO DỊCH VỤ (SERVICE) — Mở khóa quyền Service tại Tùy chọn.",
            "SERVICE ROLE REQUIRED — Unlock Service role in Preferences."),
        ["sl.search_hint"] = ("Tìm ID/mã/nguồn...", "Search ID/code/src..."),
        ["sl.src_hint"] = ("Nguồn (Source)...", "Source filter..."),
        ["sl.detail"] = ("Chi tiết", "Detail"),
        ["sl.pb12_proxy"] = ("Ngữ cảnh PB12 (Chỉ đọc)", "PB12 Context (Read-Only)"),
        ["sl.del_sel"] = ("Xóa mục chọn...", "Delete Selected..."),
        ["sl.rotate"] = ("Xoay vòng lưu trữ...", "Rotate Retention..."),
        ["sl.export"] = ("Xuất JSON (RAM)", "Export JSON (RAM)"),

        ["pq.params_title"] = ("Tham số Dịch vụ (Parameters)", "Service Parameters"),
        ["pq.quit_title"] = ("Thoát Phiên HMI (Quit)", "Orderly HMI Quit"),
        ["pq.real_locked"] = ("THAM SỐ MÁY THẬT KHÓA CHỈ ĐỌC", "REAL MACHINE PARAMETERS LOCKED"),
        ["pq.try_real"] = ("Thử ghi tham số thật", "Try Real Write"),
        ["pq.restricted"] = (
            "CHỈ DỊCH VỤ (SERVICE) — Mở khóa Service tại Tùy chọn để sửa DEMO_EDITOR/1.",
            "SERVICE ROLE REQUIRED — Unlock Service in Preferences to edit DEMO_EDITOR/1."),
        ["pq.preview"] = ("Xem trước khác biệt", "Preview Diff"),
        ["pq.verify"] = ("Đối chiếu Runtime", "Verify Readback"),
        ["pq.dirty_guard"] = (
            "Bản nháp DEMO_EDITOR/1 chưa lưu. Tiếp tục sửa hoặc bỏ thay đổi riêng?",
            "Unsaved DEMO_EDITOR/1 draft. Keep editing or discard own draft?"),
        ["pq.keep_edit"] = ("Tiếp tục sửa", "Keep Editing"),
        ["pq.discard_back"] = ("Bỏ nháp & Quay lại", "Discard Own & Back"),
        ["pq.quit_cap"] = (
            "ĐỀ XUẤT HMI_CLOSE (MÔ PHỎNG — KHÔNG DỪNG MÁY, KHÔNG ĐÓNG OS)",
            "HMI_CLOSE PROPOSAL (SIMULATION — NO STOP, NO OS EXIT)"),
        ["pq.owners_clean"] = ("Tất cả chủ sở hữu dữ liệu sạch (0 bản nháp bẩn).", "All data owners clean (0 dirty owners)."),
        ["pq.quit_prep"] = ("Chuẩn bị Thoát", "Prepare Quit"),
        ["pq.quit_confirm"] = ("Xác nhận Đóng HMI (SIM)", "Confirm HMI Close (SIM)"),
        ["pq.reconnect"] = ("Kết nối lại phiên", "Reconnect Session"),
    };

    private string _lang = "VI";

    public string CurrentLanguage => Volatile.Read(ref _lang);

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action? LanguageChanged;

    public string this[string key] =>
        Table.TryGetValue(key, out var pair)
            ? (Volatile.Read(ref _lang) == "EN" ? pair.En : pair.Vi)
            : key;

    public void SetLanguage(string languageCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(languageCode);
        string normalized = languageCode.Trim().ToUpperInvariant();
        if (normalized is not ("VI" or "EN"))
        {
            throw new ArgumentException($"Unsupported language '{languageCode}'.", nameof(languageCode));
        }

        if (Volatile.Read(ref _lang) != normalized)
        {
            Volatile.Write(ref _lang, normalized);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            LanguageChanged?.Invoke();
        }
    }
}
