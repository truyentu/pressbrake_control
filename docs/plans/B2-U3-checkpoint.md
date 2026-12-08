# B2-U3 Checkpoint — `repo-hmi` (Màn hình Vận hành `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08` & Headless Tests)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — hoàn thành trọn vẹn 5/5 baseline của **`B2-U3`** trên `repo-hmi` nhánh `e2/u3-ops-tooling-materials-corr`; cả 3 sub-unit `B2-U3a`, `B2-U3b`, `B2-U3c` đều đạt `PASS` từ `brand-spec-reviewer` và `brand-code-reviewer`)
- **Commit Hashes (`repo-hmi`, nhánh `e2/u3-ops-tooling-materials-corr`):**
  - `B2-U3a`: `9152c7dabbb44e5ec11ebe4180d6b1bb211a925e` (`9 files, +790 / -17`; `790 <= 800` dòng viết tay — `PB05`, `PB06`, `ToolLibraryStore`)
  - `B2-U3b`: `9a3650cb542700f3bc78dc96706fe64502e5310b` (`12 files, +770 / -12`; `770 <= 800` dòng viết tay — `PB07`, `PB07-CUSTOM`, `MaterialLibraryStore`)
  - `B2-U3c`: `67598482f4c60ce57bdb5bb1df765c498df2a9fe` (`8 files, +723 / -11`; `723 <= 800` dòng viết tay — `PB08` Post-Bend Corrections `CR01–CR20`)
- **Ngày thực hiện:** 2026-11-23
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B2-U3a` + `B2-U3b` + `B2-U3c`)
- **`PB05` (`PB05-B04` Punches) & `PB06` (`PB06-B03` Dies) + `ToolLibraryStore`:** Quản lý danh sách chày/cối, siêu dữ liệu hình học & tải `MaxLoadTonPerMeter` (`null` hiển thị `TOOL_LIMIT_UNKNOWN`, tách 2 tải theo góc ở cối), bảo vệ `CALLER_PART_DIRTY` (`PC31`/`PC45`), dirty guard, Replace nguyên tử theo phạm vi (`PC40/41`, `PD48/49`), và khóa chọn sản xuất với bản nháp DXF `GeometryUsable = false`.
- **`PB07` (`PB07-B02` Materials) & `PB07-CUSTOM` (`PB07-CUSTOM-B02`) + `MaterialLibraryStore`:** Bảo vệ vật liệu mặc định hệ thống, `CloneToCustomAsync`, chuẩn hóa tên NFC & so trùng theo locale `vi-VN` phân biệt dấu (`ML05/06`), bảo toàn độ chính xác số thực không làm tròn theo format hiển thị (`ML10`), cô lập snapshot part đã lưu khi sửa thư viện (`ML12`), quét tham chiếu xóa đầy đủ (`ML16`), cấu hình `Default` vs `Own` kèm bộ đệm popup `CC10/CC25`, khóa nút xóa khi bảng rỗng (`CC20`), tra cứu chính xác góc `UNCONFIRMED_UNIT` không nội suy (`CC23/24`), và chống tạo bản ghi mồ côi (`CC16`).
- **`PB08` (`PB08-B01` Post-Bend Corrections `CR01–CR20`):** Chuyển bước dùng chung RAM với `PB01`/`PB03` (`CR01/20`), điều kiện chiều dài chấn dương từ Attributes (`CR02`), loại bỏ hoàn toàn công thức vật lý cục bộ trên HMI (`ADR-001`) kèm đối khớp chặt RAM–Server (`TryFindMatchingSavedBend`) & bảng mẫu `PB08-SAMPLE-01` (`CR05/06`), one-shot `ObservationId` ghi `Flywheel` + chặn áp lần hai, tách `COMMON_Y` vs `INDEP_Y1_Y2` (`MODEL_MISSING` khi tính 1 góc ở mode riêng, lưu lịch sử khi đổi mode/setup revision `CR07/08/17`), khóa bù chiều dày (`CR11`), khóa riêng `CZ1/CZ2` khi mất mapping Z (`CR12`), `Reset` bảo toàn trim tay & bước đã chép (`CR14`), và `Copy` kiểm tương thích công nghệ độc lập với 4 bộ lọc AND + giữ góc thực đo tại đích là `"—"` (`CR15/16`).

## 2. Kết quả Kiểm chứng
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`106/106` xUnit tests across 4 repos, `22/22` trong `repo-hmi` trên khung `1280×800` qua đủ tổ hợp `VI/EN × SingleY/DualY1Y2`, `0` warnings, `Zero-Leak Audit: PASS` `0` leaks, `0` chuỗi cấm `NO_CORE_IN_HMI`).
- **Dual Review:** `B2-U3a` đạt Spec `PASS (0/0/1)` & Code `PASS (0/0/0)`; `B2-U3b` đạt Spec `PASS (0/0/1)` & Code `PASS (0/0/0)`; `B2-U3c` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/0)`.
