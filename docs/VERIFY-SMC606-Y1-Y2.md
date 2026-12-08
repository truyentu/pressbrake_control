# Xác minh SMC606 điều khiển Y1-Y2 theo hai thước quang

- Ngày: 08/11/2026.
- Project: E:\DEV_CONTEXT_PROJECTs\pressbrake.
- Trạng thái: phương pháp đánh giá đề xuất; chưa nghiệm thu controller, chưa có procedure chạy máy thật.
- Phạm vi: máy chấn servo điện dùng hai vít me/servo độc lập. Không sử dụng tài liệu trong dmc_motion/606bas/docs.

## Định hướng phát triển đã được người dùng làm rõ

Người dùng dự định tự phát triển chức năng máy chấn bằng các motion primitive/lệnh sẵn của SMC606. Không đặt điều kiện controller phải có sẵn chức năng press-brake hoặc gantry chuyên dụng. Câu hỏi đánh giá chính là: các primitive, cơ chế cập nhật lệnh và môi trường thực thi có đủ để lập trình và kiểm chứng vòng ngoài theo thước/phối hợp Y1-Y2 hay không?

Thiếu một hàm Y1-Y2 chuyên dụng không phải bằng chứng nền tảng không phù hợp. Ngược lại, có các primitive cần thiết là cơ sở để thiết kế/thử nghiệm, chưa tự chứng minh đủ hiệu năng cho máy thực. Vị trí thực thi thuật toán trên PC/controller/drive và cấu trúc vòng điều khiển chưa được chốt.

## 1. Cần chứng minh điều gì?

Có ba kết luận riêng, không gộp làm một:

1. **Thu nhận vị trí:** controller đọc được hai thước với đúng đơn vị, chiều và tần số tín hiệu.
2. **Điều khiển theo vị trí đo:** sai lệch giữa vị trí đặt và vị trí đầu dầm đo bằng thước được sử dụng để hiệu chỉnh chuyển động. Cần biết vòng này nằm trong controller, drive hay chương trình tự viết.
3. **Phối hợp và phản ứng lỗi Y1-Y2:** hệ thống duy trì quan hệ vị trí yêu cầu của hai đầu dầm và xử lý sai lệch/lỗi trong các giới hạn đã xác định cho cơ khí thực tế.

Khả năng thứ nhất có bằng chứng trong manual. Manual cũng cung cấp các primitive có thể dùng để nghiên cứu xây dựng hai khả năng sau; mức đáp ứng của thuật toán do mình phát triển trên board/firmware/drive thực tế chưa được xác nhận. “Chưa xác nhận” là trạng thái bằng chứng về hệ điều khiển, không phải yêu cầu phải tìm một hàm Y1-Y2 làm sẵn.

Một hệ thống có thể đóng vòng theo thước tại drive, nếu đúng model drive hỗ trợ. Khi đó không nhất thiết controller phải tự đóng vòng vị trí từng trục, nhưng vẫn phải xác minh cách phối hợp hai phía và giám sát lỗi. Không yêu cầu tên thuật toán cố định như PID hay cross-coupled; yêu cầu chức năng, giới hạn và bằng chứng cụ thể.

## 2. Bằng chứng hiện có và khoảng trống

| Nguồn | Điều đã xác nhận | Điều chưa chứng minh |
| --- | --- | --- |
| R03 mục 2.3.4, PDF 22-23; mục 4.4.1, PDF 57 | Kênh encoder incremental, AB/Z, ví dụ minh họa thước quang | Vòng điều khiển vị trí theo thước |
| R05 PDF/in 90 | Đọc số đếm thước và đổi sang mm | Chu kỳ điều khiển, tự hiệu chỉnh và đồng bộ |
| R05 mục 4.7, PDF/in 193-195; phần tổng quan PDF/in 24 | SMCChangeSpeedUnit, SMCResetTargetPositionUnit và SMCUpdateTargetPositionUnit cho phép cập nhật motion theo điều kiện trong manual | Tần suất gọi lặp bảo đảm, độ trễ áp dụng, chất lượng quỹ đạo và độ lệch thời điểm cập nhật hai trục |
| R05 mục 4.1.5-4.1.6, PDF/in 174-176 | Timer có tham số ms, ngắt timer/I/O/limit/alarm; chương trình BASIC có cơ chế thực thi logic | Chu kỳ thực thi và jitter tối đa của toàn bộ thuật toán với tải chương trình thực tế |
| R04 mục 2.2.6, PDF/in 52; R05 mục 4.18, PDF/in 224 | Cam điện tử có thể lấy vị trí lệnh hoặc phản hồi trục chủ | Phản hồi thước của trục tớ có tham gia hiệu chỉnh; giới hạn sai lệch dầm và phản ứng lỗi |
| Header LTSMC.h, bộ 20210514 | Có smc_get_encoder_unit và nhóm smc_cam_* | Chưa tìm được bằng chứng cấu hình vòng kín theo thước/gantry trong phần đã kiểm tra |

Đọc lại header với đúng mã hóa Trung Quốc và tìm từ khóa không thay thế việc hãng xác nhận tính năng/phiên bản. Không dùng hàm bus của API dùng chung để suy ra khả năng của board phát xung này.

Các giới hạn quan trọng của primitive: đổi vị trí đích áp dụng cho point-to-point; SMCResetTargetPositionUnit cần chuyển động chưa dừng, còn SMCUpdateTargetPositionUnit có mô tả thay đổi cưỡng bức trong các trạng thái của point-to-point. Đích mới là tọa độ tuyệt đối. SMCChangeSpeedUnit áp dụng cho point-to-point hoặc constant-velocity và có tham số thời gian tăng/giảm tốc. Manual tổng quan nói có tính lại profile khi đổi tốc độ. Không coi những hàm này là giao diện truyền setpoint từng chu kỳ với độ trễ bằng 0; không mặc định có thể hiệu chỉnh độc lập trục đang thuộc cam/nội suy.

Timer khai báo bằng ms không tự chứng minh interrupt chạy chính xác mỗi 1 ms. R05 PDF 175 nói các xử lý ngắt cùng tính là một task và không khuyến khích viết quá nhiều code trong ngắt. Phải đánh giá tổng thời gian đọc hai encoder, tính toán và cập nhật cả hai trục.

R03 có thông số chu kỳ lập kế hoạch 500 us và thời gian một lệnh BASIC khoảng 50 us. Hai số này không phải bằng chứng về chu kỳ và độ trễ tối đa của vòng đọc hai thước -> tính sai lệch -> cập nhật chuyển động -> drive phản ứng.

## 3. Xác minh primitive và môi trường thực thi với hãng

Chốt tên trên nhãn board, revision phần cứng, firmware, biến thể BASIC/IEC, phiên bản DLL/header và model drive/thước. Không chỉ gửi tên “SMC600”.

Yêu cầu hãng trả lời và dẫn đến manual, tham số/hàm hoặc chương trình mẫu đúng phiên bản:

| Câu hỏi | Bằng chứng cần nhận |
| --- | --- |
| Đọc hai encoder ngoài trong chương trình người dùng được cập nhật thế nào? | Chu kỳ số đếm phần cứng, thời gian đọc, độ lệch lấy mẫu hai kênh và cách đổi đơn vị |
| Logic chu kỳ nên tổ chức bằng task, timer hay cơ chế nào? | Chu kỳ/jitter/độ trễ tối đa có bằng chứng dưới tải chương trình; các hạn chế của ngắt |
| Gọi lặp đổi tốc độ/đích trong khi chạy có giới hạn gì? | Tần suất được hỗ trợ, thời điểm áp dụng, tái lập profile, buffering/ghi đè và điều kiện của từng motion mode |
| Có cách cập nhật hiệu chỉnh hai trục trong cùng chu kỳ không? | Primitive nhóm trục nếu có, hoặc giới hạn độ lệch thời gian nếu phải gọi tuần tự |
| Có thể sửa trục khi đang thuộc cam/nội suy không? | Điều kiện/mode tương thích được hãng xác nhận; không suy từ hàm đơn trục |
| Người dùng tự giám sát sai lệch và phối hợp dừng bằng cơ chế nào? | Motion status, alarm, primitive dừng phù hợp, độ trễ và cách xử lý khi một lệnh thất bại |
| Nếu có chức năng firmware hoặc drive hỗ trợ thêm thì dùng ra sao? | Đây là khả năng bổ sung: cấu hình, phạm vi, phiên bản và sơ đồ vòng điều khiển |
| Có ứng dụng dầm hai vít me hoặc máy chấn điện tương tự không? | Đúng cấu hình, phạm vi tải/tốc độ, log hoặc tài liệu thử nghiệm; video chỉ là bằng chứng bổ sung |

Hướng tự lập trình là chủ đích dự án, không phải phương án dự phòng. Phần cần hãng cung cấp là hợp đồng thực thi của các primitive: thời gian, điều kiện gọi và phản ứng khi lỗi. Thuật toán, ngưỡng giám sát và kết quả thử nghiệm của phần mềm máy chấn sẽ do dự án thiết kế và kiểm chứng.

### Mẫu câu hỏi gửi kỹ thuật hãng

用途为双伺服、双丝杠电动折弯机，两侧分别安装直线光栅尺。我们计划自行编写Y1/Y2外环控制、同步监控和工艺逻辑，不要求已有折弯机专用指令。请针对实际SMC606/SMC606S硬件、BASIC固件及SDK版本确认：

1. BASIC任务/定时中断中读取两路SMCGetEncoderUnit、计算并更新两轴运动时，能保证的循环周期、最大延迟和抖动是多少？两路编码器采样是否同步？
2. SMCChangeSpeedUnit、SMCResetTargetPositionUnit和SMCUpdateTargetPositionUnit能否周期性连续调用？允许频率、指令生效时间、轨迹重新规划及缓冲/覆盖规则是什么？
3. 是否能在同一运动周期更新两轴修正量？若顺序调用，两轴指令生效的最大时间差是多少？上述单轴指令在电子凸轮/插补模式下能否使用？
4. 用户程序检测到位置偏差或一轴驱动报警后，应如何协调停止两轴？请提供相关指令的限制、时序及类似控制示例。若有可选的固件闭环/龙门功能，也请另外说明。

Mẫu trên chưa được gửi. Cần bổ sung nhận diện board/drive/thước thực tế khi liên hệ.

## 4. Bàn thử: phân biệt đọc số với dùng số để điều khiển

Đây là mục tiêu thử nghiệm, không phải hướng dẫn đấu dây hay phát lệnh. Bắt đầu bằng bộ mô phỏng phản hồi hoặc bàn thử tách khỏi dầm chấn do người commissioning thiết kế, giới hạn và duyệt.

| Mục tiêu | Quan sát cần có |
| --- | --- |
| Kiểm tra thu nhận hai thước | Hai số đo độc lập; đúng chiều/tỉ lệ; xác nhận khả năng đo ở tốc độ dự kiến |
| Kiểm tra phản hồi thực sự tham gia vòng điều khiển | Khi tạo sai lệch phản hồi có kiểm soát trên mô hình/bàn thử, lệnh điều khiển hiệu chỉnh đúng chiều và sai lệch giảm theo hành vi đã thiết kế |
| Kiểm tra phối hợp hai phía | Sai lệch một phía được thể hiện trong điều khiển hoặc giám sát hai trục theo thiết kế; không chỉ thấy hai bộ đếm lệnh bằng nhau |
| Kiểm tra độ trễ | Đo được thời điểm sai lệch xuất hiện, được phát hiện, lệnh thay đổi và cơ cấu phản ứng |

Nếu chỉ có số hiển thị thay đổi thì mới xác nhận khâu đo. Nếu lệnh thay đổi, cần truy nguyên thành phần tạo hiệu chỉnh: firmware, drive hay chương trình người dùng. Phép thử mô phỏng chứng minh đường tín hiệu/logic trong điều kiện thử, chưa chứng minh ổn định khi có tải và độ mềm cơ khí.

Không cố tình chặn một vít me, kéo lệch dầm, rút thước, ngắt drive hoặc cắt nguồn trên dầm đang hoạt động để thử nhanh. Các tình huống lỗi phải bắt đầu bằng mô phỏng và có procedure commissioning riêng. Với encoder incremental thông thường, khả năng nhận biết mất tín hiệu không được mặc nhiên giả định; phải xác minh từng kiểu lỗi.

## 5. Log và tiêu chí trước khi thử tải

Sau khi chuẩn hóa datum, chiều và đơn vị:

- r1, r2: vị trí yêu cầu của hai đầu dầm.
- y1, y2: vị trí thực từ hai thước.
- e1 = r1 - y1; e2 = r2 - y2: sai lệch từng trục.
- eg = (y1 - y2) - (r1 - r2): sai lệch quan hệ hai phía. Không mặc định y1 - y2 luôn phải bằng 0 nếu thiết kế có offset/correction có chủ ý.
- Log thêm lệnh chuyển động/hiệu chỉnh thực tế, trạng thái drive, lỗi và thông tin tải/mô-men nếu drive cung cấp có tài liệu.

Dữ liệu cần cùng cơ sở thời gian hoặc có sai số lấy mẫu đã xác định. Đọc lần lượt qua PC với tốc độ làm mới HMI không đủ để kết luận sai lệch và thời gian phản ứng ở mức chu kỳ điều khiển. Nếu không có trace thích hợp trong controller, cần thiết bị thu nhận ngoài hoặc trace drive với cách đồng bộ đã kiểm chứng.

Trước khi chạy, phải chốt theo cơ khí và yêu cầu máy: sai số vị trí cho phép, sai lệch hai đầu cho phép trong từng pha, overshoot/thời gian ổn định, thời gian phát hiện/phản ứng lỗi và độ lệch phát sinh trong quá trình dừng. Không lấy giá trị ví dụ trên manual làm giới hạn máy chấn.

Thứ tự đánh giá đề xuất: mô phỏng/khâu tín hiệu -> bàn thử không gắn dầm -> cơ cấu không tải có biện pháp giữ/bảo vệ -> tải tăng dần, có xét tải lệch -> tình huống lỗi theo procedure đã duyệt. Thử tải phải dựa trên thiết kế cơ khí, drive, phanh/giữ dầm và hệ an toàn thực tế. Không mặc định tắt enable hai servo là trạng thái giữ dầm an toàn.

Một lần chạy song song không tải hoặc kết quả đúng ở cuối hành trình không chứng minh hành vi trong toàn bộ chu trình chấn có tải. Kết luận nghiệm thu chỉ có giá trị trong phạm vi cấu hình và điều kiện đã kiểm tra.

## 6. Kết quả quyết định

| Kết quả thu được | Cách ghi kết luận |
| --- | --- |
| Có tài liệu và thử nghiệm xác nhận chức năng firmware | Có chức năng phù hợp trong đúng phiên bản; tiếp tục nghiệm thu hệ máy theo giới hạn đã chốt |
| Vòng theo thước nằm trong drive | Đánh giá tổ hợp SMC606 + drive + cơ khí; tiếp tục xác minh phối hợp/giám sát Y1-Y2 |
| Tự viết vòng điều khiển trên các primitive | Đúng hướng người dùng dự kiến; đánh giá đủ điều kiện khi timing, cập nhật hai trục, ổn định và xử lý lỗi có bằng chứng |
| Chỉ có đọc encoder/cam, chưa có dữ liệu thêm | Giữ trạng thái chưa xác minh cho Y1-Y2; không suy là đã đạt hoặc chắc chắn không hỗ trợ |

## 7. Nguồn tham khảo

- [Báo cáo khảo sát SMC606](RESEARCH-SMC606-BAS.md).
- [R03 - hardware](references/manuals/leadshine/smc600-basic-hardware-v1.0.pdf).
- [R04 - API](references/manuals/leadshine/smc-api-v1.5.pdf).
- [R05 - BASIC](references/manuals/leadshine/smc-basic-v1.5.pdf).
- Header gốc: E:\DEV_CONTEXT_PROJECTs\dmc_motion\606bas\SMC608-BAS_DLL\LTSMC_头文件_20210514\VC.NET\LTSMC.h, chỉ đọc tham khảo.
- [Beckhoff - Soft gantry](https://infosys.beckhoff.com/content/1033/tf5200_programming_manual/207126155.html): ví dụ của hãng khác mô tả rõ giám sát chênh lệch và phản ứng khi vượt giới hạn. Chỉ tham khảo mức độ cụ thể cần yêu cầu tài liệu; không chuyển lệnh, giới hạn hoặc khả năng sang SMC606 và không coi đó là toàn bộ yêu cầu an toàn máy chấn.

Chưa thực hiện phép thử phần cứng, tải DLL, gửi lệnh, thay đổi cấu hình hoặc liên hệ hãng.
