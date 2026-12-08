# Khảo sát ban đầu bộ tài liệu và SDK SMC606/BASIC

- Ngày: 08/11/2026.
- Project sử dụng kết quả: E:\DEV_CONTEXT_PROJECTs\pressbrake.
- Thư mục nguồn: E:\DEV_CONTEXT_PROJECTs\dmc_motion\606bas.
- Phạm vi: đọc tài liệu và code mẫu; chưa kết nối, chạy thử hoặc kiểm chứng trên controller.
- Loại trừ theo yêu cầu người dùng: toàn bộ E:\DEV_CONTEXT_PROJECTs\dmc_motion\606bas\docs. Không sử dụng architecture, checkpoint hoặc quyết định dự án trong thư mục này làm baseline máy chấn.
- Các file nguồn, chương trình ví dụ, DLL và bộ cài được giữ nguyên.

## 1. Kết quả chính

Bộ nguồn có đủ ba lớp đầu vào để bắt đầu nghiên cứu tích hợp: manual phần cứng SMC600 BASIC, manual API cho phần mềm máy tính, manual BASIC cho chương trình chạy trong controller. Còn có manual IDE, manual hệ teaching, catalog chọn sản phẩm và nhiều ví dụ lập trình.

Manual phần cứng xác định SMC606 là cấu hình 6 trục phát xung, có đầu vào encoder, nội suy và các giao tiếp máy tính. API/BASIC có chức năng cam điện tử dùng vị trí lệnh hoặc phản hồi encoder của trục chủ. Những chức năng này là cơ sở nghiên cứu phối hợp trục; chưa đủ để kết luận đã đáp ứng đồng bộ dầm chấn Y1-Y2 khi có tải.

Cần phân biệt tên SMC606 trong tài liệu họ SMC600, tên SMC606S do người dùng nêu, phiên bản phần cứng/firmware thực tế và tên gói SDK SMC608-BAS_DLL. Chưa xác minh chúng tương ứng đầy đủ với nhau; tên thư mục và danh sách hàm của DLL không tự chứng minh khả năng của một board cụ thể.

## 2. Các manual đã tìm thấy

Các bản sao dưới đây giữ nguyên byte của nguồn; số trang là số trang vật lý của PDF. Phần lớn nội dung manual là tiếng Trung dù tên file được đặt bằng tiếng Anh.

| Mã | Bản sao tham chiếu | Nhận diện phiên bản | Trang | Vai trò |
| --- | --- | --- | --- | --- |
| R03 | [smc600-basic-hardware-v1.0.pdf](references/manuals/leadshine/smc600-basic-hardware-v1.0.pdf) | SMC600 BASIC User Manual V1.0, 27/10/2015 | 95 | Model, thông số, cổng và đấu nối |
| R04 | [smc-api-v1.5.pdf](references/manuals/leadshine/smc-api-v1.5.pdf) | API V1.5, 09/05/2017 | 215 | Giao tiếp và API phần mềm máy tính |
| R05 | [smc-basic-v1.5.pdf](references/manuals/leadshine/smc-basic-v1.5.pdf) | BASIC V1.5, 07/04/2017 | 344 | Ngôn ngữ và chức năng chương trình controller |
| R06 | [smc-basic-studio-v1.0.pdf](references/manuals/leadshine/smc-basic-studio-v1.0.pdf) | SMC Basic Studio V1.0, 28/12/2016 | 250 | Môi trường phát triển và công cụ kiểm tra |
| R07 | [smc-teaching-v1.0.pdf](references/manuals/leadshine/smc-teaching-v1.0.pdf) | Basic Universal Teaching System V1.0 | 43 | Tham khảo một hệ ứng dụng có HMI |
| R08 | [leadshine-selection-2017-2018.pdf](references/manuals/leadshine/leadshine-selection-2017-2018.pdf) | Catalog 2017-2018, bìa ghi bản tháng 12/2017 | 40 | Phân biệt các họ sản phẩm; PDF ảnh quét |

R03-R05 đã được trích chữ theo trang và đọc các phần liên quan trực tiếp. Đã mở xem bảng thông số và một số trang API để kiểm tra bố cục/nội dung. R06-R07 mới khảo sát phần đầu/mục lục; R08 mới xem bìa và các trang mẫu. Chưa đọc, dịch hoặc kiểm tra hình ảnh toàn bộ 987 trang của sáu PDF.

Thứ tự đọc đề xuất cho máy chấn: R03 -> các chức năng cần thiết trong R05 -> giao tiếp tương ứng trong R04; sử dụng R06 khi thiết lập môi trường. R07/R08 là nguồn phụ.

## 3. Phần cứng theo tài liệu R03

Đã xem trực tiếp bảng 1.1, mục 1.3: trang PDF 9, nhãn in -4-. Trang PDF 10 tiếp tục bảng; trang PDF 10-11 mô tả cách lập trình; trang PDF 12 có bảng model đặt hàng.

Những mục liên quan đã nhận diện: SMC606 có 6 trục phát xung, 6 đầu vào encoder, nội suy nhiều trục và giao tiếp Ethernet/serial/CAN theo phiên bản tài liệu này. Các thông số định lượng và đấu nối cần tiếp tục đối chiếu đúng board trước sử dụng.

Bảng có thời gian lập kế hoạch chuyển động; đó không phải bằng chứng thời gian chạy vòng lặp BASIC hoặc độ trễ phát hiện lệch hai đầu dầm. Cũng không suy Ethernet là EtherCAT chỉ từ hình dạng cổng hoặc những hàm bus có trong API dùng chung.

Đối với máy chấn một servo Y, các chức năng chuyển động vị trí, homing, encoder và I/O là nhóm nền tảng để nghiên cứu. Tải, cơ cấu, phản hồi và chức năng an toàn của máy vẫn cần được xác định riêng.

## 4. API máy tính và chương trình BASIC

Tài liệu R03 mục 1.4 mô tả cả điều khiển qua API và chương trình BASIC chạy trong controller. R05 có các phần nhiệm vụ, timer và ngắt. Cần xác minh giới hạn theo phiên bản; chẳng hạn mô tả tổng số nhiệm vụ và tham số RUN trong manual chưa nên được gộp thành một giả định duy nhất.

Định hướng để thảo luận cho phần mềm máy chấn:

- Máy tính/HMI: quản lý sản phẩm, dao cối, vật liệu, nhập chương trình, tính công nghệ và hiển thị.
- Controller: thực thi phần chu trình/motion được thiết kế, kiểm tra trạng thái và phản hồi theo khả năng đã xác minh.
- Giao tiếp: trao đổi yêu cầu, tham số, trạng thái và kết quả qua cơ chế có tài liệu; cần thiết kế quyền sở hữu chuyển động để HMI và BASIC không phát lệnh xung đột.
- Hệ thống an toàn máy: thiết kế và đánh giá riêng theo cơ cấu, drive và thiết bị thực tế.

Đây là đề xuất phân chia trách nhiệm, chưa chốt nền tảng HMI, giao thức, sơ đồ task hoặc thuật toán thời gian thực.

## 5. SDK và ví dụ đã kiểm tra

Thư mục SDK gốc:

    E:\DEV_CONTEXT_PROJECTs\dmc_motion\606bas\SMC608-BAS_DLL

Có DLL/lib cho 32 và 64 bit trong các thư mục mang ngày 20210514. Hai DLL đọc được FileVersion/ProductVersion 2.0.1.2. Thư mục header có binding cho các ngôn ngữ; readme yêu cầu dùng header cùng thư viện động.

Đã đọc một phần header sau để đối chiếu tên hàm:

    E:\DEV_CONTEXT_PROJECTs\dmc_motion\606bas\SMC608-BAS_DLL\LTSMC_头文件_20210514\VC.NET\LTSMC.h

Ví dụ tham khảo có các nhóm BASIC, BASIC/HMI, C#, VC6, VB6, VB.NET, Delphi và LabVIEW. Một số mẫu đã đọc:

| File tương đối bên trong 606bas | Nội dung đối chiếu |
| --- | --- |
| SMC600_CodeExample/Basic用例（功能）/编码器设置.bas | Thiết lập cách đếm và đọc encoder |
| SMC600_CodeExample/Basic用例（功能）/多任务.bas | Ví dụ task chạy đồng thời và chương trình khởi động |
| SMC600_CodeExample/Basic用例（功能）/IO减速停止.bas | Ví dụ ngõ vào và giảm tốc dừng |
| SMC600_CodeExample/Basic用例（功能）/中断功能应用.bas | Timer và các ngắt tín hiệu |
| SMC600_CodeExample/C#用例/例9_Basic变量读写/Basic变量读写/Form1.cs | Kết nối và đọc biến BASIC từ ứng dụng |
| SMC600_CodeExample/C#用例/例4_插补运动/直线插补/直线插补/Form1.cs | Tham số nội suy và phát lệnh nhóm trục |

Mẫu C# có thể kết nối ngay trong Form_Load, một số phần của mẫu phát lệnh enable/motion hoặc ghi I/O. Chỉ dùng làm nguồn đọc; chưa mở chạy chúng trong khảo sát này. Các giá trị mẫu về địa chỉ, tỉ lệ encoder, polarity, tốc độ hoặc thời gian không phải cấu hình máy chấn.

SDK có ngày thư mục mới hơn các manual API/BASIC. Khi coding cần khóa đúng bộ DLL/header, kiến trúc tiến trình 32/64 bit, kiểu dữ liệu và firmware; các hàm mới trong header cần kiểm tra tài liệu/hỗ trợ thực tế.

## 6. Điểm cần nghiên cứu kỹ cho Y1-Y2

R04 mục 2.2.6, trang PDF/in 52, mô tả cam điện tử; R05 mục 4.18, trang PDF/in 224, mô tả tham số nguồn vị trí lệnh hoặc phản hồi. Header cũng có tên hàm tương ứng. Đây là sự đối chiếu giữa manual API, manual BASIC và binding.

R04 mục 2.4.1, trang 55-56, mô tả đọc encoder. Việc đặt hoặc đọc bộ đếm encoder không mặc nhiên là cấu hình vòng điều khiển kín vị trí đầu dầm.

Trong phạm vi đã đọc và tìm kiếm, chưa xác nhận được chức năng chuyên dụng đảm bảo song song dầm chấn với giới hạn lệch, cơ chế hiệu chỉnh và phản ứng lỗi phù hợp tải thực. Cam điện tử hoặc nội suy cùng quỹ đạo là các khả năng cần đánh giá; chưa phải kết luận đáp ứng yêu cầu này.

Các câu hỏi kỹ thuật tiếp theo:

1. Y1/Y2 được đo ở motor hay trực tiếp trên đầu dầm; cơ khí truyền động và độ biến dạng được xác định thế nào?
2. Motion ownership, homing/cân chỉnh ban đầu và phối hợp hai phía được thiết kế ra sao?
3. Sai lệch thực giữa hai phía được phát hiện ở đâu, với thời gian đáp ứng nào có bằng chứng?
4. Phản ứng khi một drive lỗi, mất tín hiệu, mất giao tiếp hoặc mất nguồn; giữ đầu dầm và các chức năng an toàn được thiết kế thế nào?
5. Cách giám sát/giới hạn lực hoặc mô-men với đúng drive, cảm biến và cơ cấu được chọn?

Chưa có thông số giới hạn hay procedure chạy máy được chốt trong báo cáo này.

## 7. Bằng chứng và việc cần xác minh

| Hạng mục | Trạng thái hiện tại |
| --- | --- |
| Có bộ manual/SDK/code mẫu phù hợp để bắt đầu nghiên cứu họ SMC606 BASIC | Đã kiểm kê và đọc một phần |
| HMI máy tính và BASIC là hai cơ chế có tài liệu | Đã nhận diện trong nguồn; cách phối hợp cho máy chấn còn cần thiết kế |
| Nội suy, cam điện tử và encoder | Có mô tả/hàm; chưa chạy thử trên board |
| Mã SMC606S và revision phần cứng/firmware cụ thể | Cần xác minh từ thiết bị và bộ tài liệu đúng revision |
| EtherCAT/CANopen theo đúng board | Chưa xác minh; manual API dùng chung có phần bus không đủ để kết luận |
| Đồng bộ Y1-Y2 có tải và kiểm soát lực | Chưa có kết luận đáp ứng; cần thiết kế, mô phỏng và bằng chứng kiểm thử |
| Khởi chạy phần mềm mẫu, DLL, bộ cài hoặc điều khiển hardware | Chưa thực hiện |

Không chuyển quyết định hoặc trạng thái triển khai của project dmc_motion sang project máy chấn. Bước kế tiếp của cuộc thảo luận nên là chốt đúng controller/drive/phản hồi và yêu cầu cho Y/Y1-Y2, rồi mới thiết kế giao tiếp và chu trình chi tiết.

## 8. Nhận diện nguồn

Các bản sao trong references/manuals/leadshine được kiểm tra SHA-256 trùng file gốc. [SOURCE_INDEX.json](references/manuals/leadshine/SOURCE_INDEX.json) ghi tên gốc, đường dẫn nguồn, tên bản sao, kích thước, số trang và checksum. Tài liệu mã nguồn/SDK vẫn tham chiếu tại thư mục gốc; không sao chép hoặc sửa project cũ.

## 9. Bổ sung: đầu vào hai thước quang cho Y1-Y2

Đối chiếu ngày 08/11/2026, đã đọc trọn và mở ảnh các trang liên quan:

- R03 mục 2.3.4, PDF 22-23 (nhãn in -17- và -18-): mỗi trục có một bộ đầu vào encoder; sáu cổng nhận encoder incremental, tín hiệu AB hoặc pulse/direction. Manual ghi tần số tối đa 4 MHz; AB dùng đếm vị trí, Z có thể dùng làm tín hiệu gốc. Trang 23, hình 2-14 minh họa các cặp vi sai A+/A-, B+/B-, Z+/Z-.
- R03 mục 4.4.1, PDF 57 (nhãn in -52-): mô tả đo dịch chuyển bàn hoặc góc quay motor; hình 4-27 minh họa cả encoder quay và thước quang (光栅尺).
- R05 PDF/in 90: ví dụ đọc thước quang qua SMCGetEncoderUnit, đổi số đếm sang mm. Độ phân giải 0,005 mm và delay(500) là các giá trị của ví dụ hiển thị; không phải độ phân giải bắt buộc, chu kỳ điều khiển hay cấu hình máy chấn. Hệ số đổi đơn vị phải xác định theo thước và chế độ đếm thực tế.

Kết luận ở mức giao tiếp: SMC606 theo manual có đủ kênh để đọc hai thước quang incremental có tín hiệu tương thích. Phân bổ minh họa: đầu ra chuyển động Axis0 điều khiển Y1 và đầu vào encoder của Axis0 đọc thước bên Y1; Axis1 tương tự cho Y2. Hai kênh encoder này không chiếm thêm hai đầu ra chuyển động. Đây là sơ đồ chức năng dự kiến, chưa phải sơ đồ đấu dây hay xác nhận board SMC606S thực tế.

Mỗi kênh nhận một nguồn encoder; không mặc nhiên đọc riêng đồng thời cả encoder motor và thước quang trên cùng một kênh. Việc đưa thước vào controller cũng không tự cấu hình drive sử dụng thước làm phản hồi vị trí. Cần đối chiếu riêng manual drive nếu muốn đóng vòng tại drive.

Chỉ xác nhận trực tiếp loại đầu vào đã có bằng chứng trong các trang trên. Chưa xác minh khả năng nối trực tiếp thước 1 Vpp sin/cos, SSI, EnDat, BiSS hoặc các kiểu tuyệt đối khác trên board cụ thể; một đoạn giới thiệu chung về encoder tuyệt đối không đủ để chốt giao thức. Cần model thước, loại ngõ ra, mức điện, độ phân giải và tần số ở tốc độ làm việc trước khi chọn/đấu.

Phân biệt bắt buộc cho Y1-Y2: đọc được vị trí hai thước là khả năng thu nhận phản hồi. Tài liệu đã kiểm tra chưa xác nhận vòng kín hai đầu dầm bằng thước, hiệu chỉnh sai lệch khi có tải hoặc thời gian phản ứng lỗi phù hợp. Không dùng vòng đọc từ PC hay chu kỳ in số liệu của ví dụ làm bằng chứng cho vòng điều khiển đó.

Lưu ý chất lượng nguồn: tại R03 PDF 23, hình 2-15 có các nhãn pulse/direction không thống nhất với phần chữ giới thiệu AB/open-collector. Phải đối chiếu lại sơ đồ chính thức của đúng revision trước khi áp dụng đấu dây. Khảo sát này không kết nối hay điều khiển phần cứng.

## 10. Cách xác minh vòng điều khiển và phối hợp Y1-Y2

[VERIFY-SMC606-Y1-Y2.md](VERIFY-SMC606-Y1-Y2.md) ghi bộ câu hỏi cho hãng, phân biệt vị trí vòng điều khiển ở controller/drive/chương trình tự viết, mục tiêu bàn thử, dữ liệu cần log và các tiêu chí cần chốt trước nghiệm thu. Đây là phương pháp đánh giá đề xuất, chưa phải procedure chạy máy hoặc kết quả xác nhận SMC606 đáp ứng máy chấn.

## 11. Làm rõ hướng tự phát triển bằng motion primitive

Người dùng xác nhận SMC606 được chọn làm nền tảng cung cấp motion/lệnh; phần chức năng máy chấn dự kiến do người dùng và Codex tự lập trình. Vì vậy không lấy việc thiếu hàm Y1-Y2 hoặc press-brake chuyên dụng làm điều kiện loại controller. Đánh giá phải tập trung vào mức đủ của primitive và môi trường thực thi.

Đã đọc thêm R05 trọn các trang PDF/in 24, 174-176, 193-195 và 229, mở ảnh trang 174/194 để đối chiếu:

- SMCGetEncoderUnit đọc encoder theo trục.
- SMCChangeSpeedUnit đổi tốc độ online cho point-to-point/constant-velocity, với điều kiện và tham số tăng/giảm tốc trong manual.
- SMCResetTargetPositionUnit và SMCUpdateTargetPositionUnit cập nhật đích tuyệt đối của point-to-point theo trạng thái được phép.
- BASIC có timer tham số ms và ngắt timer/I/O/limit/alarm; các ngắt cùng tính là một task theo trang 175.

Đây là các building block có cơ sở để nghiên cứu tự viết vòng ngoài theo thước/phối hợp Y1-Y2. Chưa suy ra đủ hiệu năng chỉ từ sự tồn tại của các lệnh. Cần xác minh chu kỳ/jitter thực tế, lấy mẫu hai encoder, độ trễ/độ lệch cập nhật hai trục, tác động tái lập profile khi gọi lặp và tương thích cam/nội suy. Manual không tự cho phép suy rằng hàm đơn trục áp dụng cho trục đang trong nhóm motion.

[Tài liệu xác minh](VERIFY-SMC606-Y1-Y2.md) đã điều chỉnh câu hỏi cho hãng theo hướng tự lập trình, không yêu cầu phải có vòng kín làm sẵn. Ngôn ngữ HMI, vị trí triển khai thuật toán và cấu trúc điều khiển chi tiết vẫn chưa chốt; chưa viết hoặc chạy code điều khiển phần cứng.
