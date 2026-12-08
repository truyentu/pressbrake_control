# Hướng dẫn người dùng bổ sung dữ liệu cho Codex

- Phiên bản: v0.1, ngày 08/11/2026.
- Project: E:\DEV_CONTEXT_PROJECTs\pressbrake.
- Mục đích: xác định phần có thể lấy từ manual và phần cần bổ sung để xây dựng UI/đặc tả cho máy servo điện dự kiến.
- Đọc cùng [bản thảo dự án](DRAFT-CNC-PRESS-BRAKE.md).
- Đây là hướng dẫn thu thập yêu cầu, chưa phải danh sách thông số vận hành hoặc đặc tả motion đã được kiểm chứng.

## 1. Anh cần góp sức ở đâu?

Anh không cần mô tả lại mọi chữ, icon hay screenshot có trong PDF. Codex cần tự trích chữ, mở xem hình và đọc phần mô tả đi kèm trước khi hỏi anh.

Thông tin cần anh bổ sung chủ yếu thuộc bốn loại: quyết định về sản phẩm, dữ liệu riêng của máy, kinh nghiệm thao tác và bằng chứng thực tế để kiểm chứng. Những phần chưa biết có thể ghi “chưa xác định”; không điền giá trị thử thành thông số thật.

Một số khoảng trống có thể được Codex nghiên cứu tiếp từ manual/SDK, catalog hoặc bản vẽ khác khi được cung cấp. Chúng không phải tất cả đều buộc người dùng tự tính hoặc tự mô tả bằng chữ.

## 2. Nguồn và phạm vi đã rà soát

| Mã | Tài liệu | Phạm vi rà soát phục vụ hướng dẫn này |
| --- | --- | --- |
| R01 | [CybTouch 15PS Win / VisiTouch V1.6](references/manuals/cybtouch-v16.pdf) | Mục lục; các phần nhập liệu, vật liệu, dao cối, tùy chọn UI, chế độ lập trình, hiệu chỉnh; xem hình tiêu biểu |
| R02 | [Delem DA-66T V3.3, manual V0716](references/manuals/delem-da66t-v33.pdf) | Mục lục; các phần dữ liệu sản phẩm, tùy biến OEM, hiệu chỉnh, thiết lập và phương pháp tính |

Đã trích văn bản theo trang của cả hai PDF để tìm kiếm. Đây là đọc khảo sát theo chủ đề, chưa phải kiểm kê hình ảnh hoặc kiểm thử toàn bộ 364 trang và mọi trạng thái UI.

Các ví dụ dưới đây dùng nhãn trang in của manual; cột trang PDF dùng thứ tự 1-based.

| Ví dụ từ nguồn | Nhãn trang in / trang PDF | Codex có thể tự đọc | Phần còn cần cho sản phẩm dự kiến |
| --- | --- | --- | --- |
| R01: chế độ Y và X | 31 / 30 | Phân biệt dữ liệu lập trình theo chế độ | Chế độ được chọn và quy ước máy thật |
| R01: vật liệu, BDC | 16-17 / 15-16 | Nhận diện trường và loại hiệu chỉnh | Giá trị có nguồn, dữ liệu đo và cách áp dụng |
| R01: chỉnh sửa dao | 40 / 39 | Nhận diện dữ liệu dao và giới hạn quyền nguồn | Catalog dao thực và quyền của sản phẩm mới |
| R01: hiệu chỉnh | 63-64 / 62-63 | Ý nghĩa giao diện nhập kết quả đo | Dữ liệu đo, mô hình tính và phạm vi lưu |
| R01: tùy biến/Station | 22, 33, 74 / 21, 32, 73 | Phát hiện ghi chú loại trừ CybTouch | Phạm vi chức năng mong muốn; xác minh biến thể |
| R02: thiết lập hiệu chỉnh | 9.14 / 174 | Phân biệt các lựa chọn cấu hình nguồn | Lựa chọn và yêu cầu áp dụng cho máy dự kiến |
| R02: phương pháp tính | 9.18 / 178 | Nhận biết lựa chọn tính hoặc dùng bảng | Cơ sở tính, bảng dữ liệu và kiểm chứng |

Manual R01 dùng chung cho nhiều dòng; có những chức năng ghi không có trên CybTouch hoặc phụ thuộc cấu hình. Cần giữ các ghi chú này trong bảng yêu cầu. Tên dòng trên bìa chưa đủ để khẳng định mọi màn hình trong sách thuộc đúng cấu hình sẽ làm.

Thông tin về việc controller nguồn có thể tính một kết quả chưa đồng nghĩa đã thu được toàn bộ thuật toán hoặc dữ liệu hiệu chuẩn bên trong. Cần nghiên cứu và kiểm chứng phần tính riêng.

## 3. Những gì đã được anh cung cấp

- Máy servo điện hoàn toàn, servo truyền động vít me.
- Dòng dưới 6 tấn: một servo, một vít me giữa, trục Y.
- Dòng 6-12 tấn: hai servo/vít me độc lập hai bên, Y1-Y2.
- Leadshine SMC606S là lựa chọn dự kiến; mã và phiên bản chính xác còn cần xác minh.
- CybTouch 15PS Win V1.6 là mẫu UI chính; Delem là nguồn bổ sung về chức năng.

Codex cần giữ lại những điểm này, tập trung hỏi phần còn thiếu thay vì yêu cầu anh nhập lại toàn bộ.

## 4. Các nhóm dữ liệu anh có thể bổ sung

### A. Phạm vi và quyết định sản phẩm

Anh chọn chức năng cần dùng và thứ tự ưu tiên: lập trình dạng số, vẽ 2D, tự tính thứ tự chấn, thư viện dao, quản lý sản phẩm, thống kê, kết nối mạng hoặc các tùy chọn khác.

Với mỗi chức năng, mô tả: cần ở bản đầu / để sau / chưa quyết định; dùng cho dòng Y, Y1-Y2 hay cả hai. Những phần của máy nguồn gắn với thủy lực cần có quyết định áp dụng riêng cho máy điện.

Codex không nên biến mọi tính năng trong manual thành phạm vi bắt buộc.

### B. Cách thao tác anh muốn người vận hành thực hiện

Mô tả một tình huống theo thứ tự: đang ở màn hình nào, làm việc gì, nhập gì, xác nhận thế nào và muốn thấy kết quả gì.

Những ví dụ cần làm rõ khi tới chức năng tương ứng: mở chương trình cũ, sửa độ dày, thay dao, hiệu chỉnh sau chấn thử, áp dụng bù cho một bước hay nhiều bước, xác nhận lưu và phân quyền sửa dữ liệu.

Nếu có máy hoặc phần mềm mẫu để quan sát, có thể cung cấp video kèm lời giải thích. Ghi rõ đó là hành vi quan sát từ máy nào hay là mong muốn cho sản phẩm mới. Đối với phản ứng liên quan chuyển động/an toàn, cần tài liệu thiết kế và kiểm chứng riêng, không chỉ mô tả mong muốn.

### C. Ý nghĩa dữ liệu theo máy của anh

Với dữ liệu có thể gây nhầm, ghi rõ ý nghĩa và điểm tham chiếu: kích thước trong/ngoài của sản phẩm, chiều dài cạnh hay vị trí trục, vị trí đặt hay phản hồi thực, gốc tọa độ và chiều dương.

Đơn vị, số chữ số thập phân và giới hạn nhập cần có căn cứ hoặc được ghi là lựa chọn hiển thị còn chờ xác nhận. Các giới hạn phần cứng phải lấy từ thiết kế/tài liệu đã xác minh.

Anh không cần tự đặt tên biến trong code. Có thể chỉ vào ô trên ảnh và mô tả bằng ngôn ngữ vận hành; Codex sẽ chuẩn hóa thành từ điển dữ liệu.

### D. Dữ liệu dao, cối, vật liệu và cơ cấu thực tế

Cung cấp các nguồn đã có: catalog dao/cối, bản vẽ kích thước, mã dụng cụ, dữ liệu tải cho phép của nhà sản xuất, tên/mác vật liệu, độ dày và chứng chỉ hoặc dữ liệu vật liệu nếu có.

Đối với máy: bản vẽ bố trí trục, chiều dài chấn, hành trình, truyền động, bước vít me và tỉ số truyền khi đã chọn. Số lượng/cấu hình cữ sau hiện chưa được xác nhận chỉ từ các quyết định Y/Y1-Y2.

Codex có thể trích dữ liệu từ tài liệu đó và chỉ hỏi lại phần mờ, thiếu hoặc mâu thuẫn. Ảnh chụp dao không có thước chuẩn hoặc thông tin tải không đủ để suy ra kích thước chính xác và tải cho phép.

### E. Bộ phận điều khiển và kết nối

Cung cấp mã đầy đủ hoặc thông tin nhãn thiết bị; manual và ví dụ SDK của controller; model drive/motor/encoder; sơ đồ I/O, giao tiếp và tín hiệu phản hồi nếu đã có.

Codex cần tự đọc tài liệu kỹ thuật phù hợp trước. Anh không cần tự chuyển sơ đồ thành danh sách API hoặc đoán địa chỉ thanh ghi.

Nếu thông số đang là dự kiến, ghi rõ. Không suy ra cơ chế đồng bộ Y1-Y2, phản hồi lực hoặc khả năng an toàn chỉ từ screenshot controller nguồn.

### F. Sản phẩm mẫu và kết quả mong đợi

Chọn một vài sản phẩm đại diện, cung cấp bản vẽ hoặc file CAD, đơn vị, cách đo kích thước, góc và dung sai khi đã xác định, vật liệu/độ dày và bộ dao dự kiến.

Nếu đã có quy trình làm được sản phẩm, ghi thêm thứ tự chấn và cách đặt/cữ phôi. Phân biệt quy trình đã dùng thành công với phương án mới chưa thử.

Đây là dữ liệu để Codex kiểm tra việc nhập chương trình và diễn giải kích thước, rồi xây dựng các trường hợp kiểm chứng tính toán về sau.

### G. Dữ liệu hiệu chỉnh và đo kiểm

Khi đã có dữ liệu thử nghiệm hợp lệ, mỗi bản ghi nên nối được: cấu hình máy, mã vật liệu/lô nếu có, độ dày, bộ dao, chiều dài và vị trí chấn, giá trị đặt, kết quả đo, điểm đo, dụng cụ đo và hiệu chỉnh đã áp dụng.

Ghi ngày đo và điều kiện có ảnh hưởng mà anh biết. Đánh dấu dữ liệu là đo thực, tính thử, số liệu nhà sản xuất hay ví dụ minh họa.

Các con số trong screenshot/manual không phải bảng hiệu chuẩn của máy anh. Hướng dẫn này không yêu cầu chạy thử máy chưa sẵn sàng hoặc tự chọn ngưỡng motion/an toàn.

### H. Mức độ bám mẫu và tiêu chí chấp nhận UI

Anh giúp quyết định: độ phân giải/kích thước màn hình dự kiến, ngôn ngữ, đơn vị hiển thị, thao tác chạm, thành phần cần nhìn rõ nhất và những phần cho phép điều chỉnh so với mẫu.

Ảnh manual hỗ trợ ước lượng hình thức; font gốc, bộ icon đầy đủ và các trạng thái không chụp trong sách có thể cần nguồn bổ sung. Nếu có ảnh/video rõ hơn thì cung cấp, còn chưa có thì ghi rõ giới hạn để dùng bản gần đúng cho prototype và rà soát sau.

## 5. Cách ghi để Codex ít hiểu nhầm

Mỗi thông tin nên có ba phần: nội dung, nguồn/mức chắc chắn và kết quả cần kiểm tra.

| Nhãn gợi ý | Ý nghĩa |
| --- | --- |
| QUYẾT ĐỊNH | Yêu cầu anh chọn cho sản phẩm mới |
| TÀI LIỆU | Có catalog, bản vẽ hoặc manual cụ thể làm nguồn |
| QUAN SÁT | Đã nhìn thấy hành vi trên máy/phần mềm được nêu rõ |
| ĐO THỰC | Có phép đo, đơn vị, điều kiện và dụng cụ được ghi lại |
| DỰ KIẾN | Phương án đang cân nhắc, chưa chọn hoặc chưa kiểm chứng |
| CHƯA RÕ | Cần nghiên cứu, đo hoặc hỏi lại; chưa được tự điền |

Ví dụ cần tránh là một giá trị rời như “X = 40”. Cần biết đó là chiều dài cạnh hay vị trí trục, đơn vị, điểm đo, cách xác định và trạng thái đang mô tả. Tương tự, “bù 1” thiếu cả loại bù, đơn vị và phạm vi áp dụng.

## 6. Mẫu mô tả một chức năng hoặc dữ liệu

Sao chép mẫu dưới đây để điền theo từng tình huống. Các ô trống là đầu vào cần bổ sung, không phải thông số kỹ thuật đã chốt.

    Mã mục / tên chức năng:
    Loại thông tin: QUYẾT ĐỊNH / TÀI LIỆU / QUAN SÁT / ĐO THỰC / DỰ KIẾN / CHƯA RÕ
    Áp dụng: máy Y / máy Y1-Y2 / cả hai / chưa xác định
    Màn hình hoặc trang manual liên quan, nếu biết:
    Người thao tác và trạng thái ban đầu:
    Tôi muốn thực hiện việc:
    Dữ liệu nhập/hiển thị và ý nghĩa:
    Đơn vị, điểm tham chiếu, quy ước dấu nếu liên quan:
    Thứ tự thao tác:
    Kết quả mong đợi:
    Cách lưu / phạm vi tác động, nếu liên quan:
    Trường hợp không hợp lệ cần xử lý:
    Nguồn kèm theo: file / ảnh / video / catalog / bản đo
    Phần tôi chưa biết:

Anh có thể mô tả bằng lời bình thường hoặc ghi âm/video kèm giải thích. Codex có nhiệm vụ hỏi lại những chỗ ảnh hưởng ý nghĩa, không yêu cầu anh trình bày sẵn theo ngôn ngữ lập trình.

## 7. Cách bắt đầu với ít công sức

1. Chọn một sản phẩm mẫu và một luồng thao tác quan trọng, chẳng hạn tạo chương trình dạng số rồi nhập kết quả đo để hiệu chỉnh.
2. Cung cấp các file/bản vẽ đã có; ghi rõ yêu cầu nào áp dụng cho máy Y hoặc Y1-Y2. Phần chưa chọn cứ đánh dấu chưa xác định.
3. Codex tự đọc phần manual liên quan, dựng bảng dữ liệu và liệt kê khoảng trống có nguồn tham chiếu.
4. Anh xác nhận ý nghĩa vận hành và những lựa chọn riêng của sản phẩm, đồng thời sửa các cách diễn giải chưa đúng.
5. Codex cập nhật catalogue/đặc tả và prototype mô phỏng; dữ liệu motion thực được xử lý ở bước kiểm chứng phần cứng phù hợp.

Các thông tin anh cung cấp chỉ trở thành yêu cầu đã chốt khi được ghi nhận đúng trạng thái. Các ví dụ và ô mẫu trong hướng dẫn này không bổ sung quyết định mới thay cho người dùng.
