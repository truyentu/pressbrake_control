# CT-HANDWHEEL-001 - Handwheel, Teach và Bend No Axis

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Thao tác MPG/teach theo cấu hình nguồn; chưa là procedure máy đích.

**Khả dụng nguồn:** Tùy chọn MPG/OEM; chỉ tham khảo hoặc mô phỏng

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png), [PDF 82 / in 83/97](../assets/pages/R01/pdf-082.png), [PDF 83 / in 84/97](../assets/pages/R01/pdf-083.png), [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png), [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=81). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-HANDWHEEL-001-S01 | Thiết bị và selectors | Ảnh ví dụ, không sơ đồ đấu nối. | [Ảnh X00904](../assets/embedded/R01/xref-00904.png) |
| CT-HANDWHEEL-001-S02 | Handwheel states | Unavailable/available/active; text nêu green blinking khi wheel effective. | [Ảnh X00913](../assets/embedded/R01/xref-00913.png) |
| CT-HANDWHEEL-001-S03 | Bend No Axis | Cữ xám, cảnh báo; pedal không đưa cữ về target. | [Ảnh X00923](../assets/embedded/R01/xref-00923.png) |
| CT-HANDWHEEL-001-S04 | Teach beam | Popup vị trí lưu. | [Ảnh X00927](../assets/embedded/R01/xref-00927.png) |
| CT-HANDWHEEL-001-S05 | Teach axes | Popup vị trí cữ lưu. | [Ảnh X00935](../assets/embedded/R01/xref-00935.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00904](../assets/embedded/R01/xref-00904.png)

X00904: 385 x 1007 px; [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png).

![R01 X00901](../assets/embedded/R01/xref-00901.png)

X00901: 330 x 941 px; [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png).

![R01 X00913](../assets/embedded/R01/xref-00913.png)

X00913: 865 x 486 px; [PDF 82 / in 83/97](../assets/pages/R01/pdf-082.png).

![R01 X00923](../assets/embedded/R01/xref-00923.png)

X00923: 865 x 486 px; [PDF 83 / in 84/97](../assets/pages/R01/pdf-083.png).

![R01 X00926](../assets/embedded/R01/xref-00926.png)

X00926: 236 x 166 px; [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png).

![R01 X00927](../assets/embedded/R01/xref-00927.png)

X00927: 185 x 160 px; [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png).

![R01 X00928](../assets/embedded/R01/xref-00928.png)

X00928: 260 x 184 px; [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png).

![R01 X00934](../assets/embedded/R01/xref-00934.png)

X00934: 751 x 290 px; [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png).

![R01 X00935](../assets/embedded/R01/xref-00935.png)

X00935: 759 x 169 px; [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| wheel.selection | Axis/group selector | OEM config | enum | 5 vị trí và Z1/Z2 chỉ là ví dụ. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png), [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png) |
| wheel.resolution | Resolution switch | hardware/config | length per increment | Ví dụ 1/10 và 1/100 mm, không setting đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png) |
| wheel.state | Unavailable / available / active / effective | runtime | enum | Nguồn phân biệt TDC để bật và PP/pedal để beam wheel hiệu lực. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 82 / in 83/97](../assets/pages/R01/pdf-082.png), [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png) |
| wheel.teach | Vị trí teach | bend/axis | length | Lưu vị trí hiện tại; phạm vi target/correction cần xác minh. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png), [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png), [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png) |
| wheel.no_axis | Bend No Axis | runtime | bool | Tắt handwheel; pedal down không đưa cữ điện về programmed position. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 83 / in 84/97](../assets/pages/R01/pdf-083.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-HANDWHEEL-001-A01 | Semi-auto > hold wheel 1 s hoặc Teach >2 s | Điều kiện nguồn; beam bật ở TDC | Bật/tắt và đổi indicator | Khác duration hold để vào semi-auto. | manual-text | [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png), [PDF 82 / in 83/97](../assets/pages/R01/pdf-082.png), [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png) |
| CT-HANDWHEEL-001-A02 | Beam > pedal tới PP > giữ pedal > quay wheel | Chu trình nguồn | Beam theo wheel; thả pedal khóa wheel | Chưa là procedure vít me. | manual-text | [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png) |
| CT-HANDWHEEL-001-A03 | Teach; có thể di chuyển và teach lại | Trục/mode hợp lệ | Popup target | Ghi vị trí theo nguồn. | manual-text | [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png), [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png) |
| CT-HANDWHEEL-001-A04 | Electrical axes > chọn > quay > Teach | Đã index | Di chuyển/teach cữ | Không suy cùng pedal handshake với beam. | manual-text | [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png) |
| CT-HANDWHEEL-001-A05 | Selector giữ >2 s | Handwheel context | Chuyển bend tiếp | Nhấn ngắn đổi axis/group. | manual-text | [PDF 81 / in 82/97](../assets/pages/R01/pdf-081.png), [PDF 84 / in 85/97](../assets/pages/R01/pdf-084.png), [PDF 85 / in 86/97](../assets/pages/R01/pdf-085.png) |

## Lưu ý chuyển sang máy đích

- Chớp xanh được text PDF82 mô tả; không suy mọi indicator khác đều chớp.
- Motion task riêng xác định quyền lệnh, giới hạn, hold-to-run và phối hợp Y1-Y2.

## Còn mở

- USR-01/USR-02: có MPG/teach ở bản đầu không?
- TECH-04: phần cứng MPG và nghĩa teach chưa chốt.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
