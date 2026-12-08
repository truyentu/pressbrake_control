# Danh Mục Tài Liệu Bổ Sung & Sổ Tay Công Thức Cho 6 Mảng Khuyết Của Máy Chấn CNC (Pressbrake CAPP & Simulation)

**Ngày lập:** 2026-12-06  
**Thư mục lưu trữ:** `docs/step-sheet-metal-papers/`  
**Phạm vi:** Bổ sung 6 mảng công nghệ máy chấn CNC mà bộ 17 bài báo ban đầu (thiên về nhận diện `.STEP` & trải phẳng 2D) chưa bao phủ sâu:
1. **Gap 1:** Lập kế hoạch cữ sau (`Backgauge / Finger-Stop Positioning` — trục `X, R, Z1, Z2`) & chuyển đổi dung sai.
2. **Gap 2:** Chọn dao tự động (`C-Feature`, `Set Covering`), ghép đoạn dao (`Tool Segmentation`) & bố trí đa trạm (`Multi-Station Layout`).
3. **Gap 3:** Tối ưu trình tự chấn đa tiêu chí (`Optimal Bend Sequencing` — `Branch-and-Bound`, `A*`, `Fuzzy`, luật gá phôi).
4. **Gap 4:** Phát hiện va chạm nhanh 2D/3D, `BVH` (`AABB/OBB`), thể tích quét động (`Swept-Volume`) & rút phôi (`Part Extraction`).
5. **Gap 5:** Cơ học chấn tự do (`Air Bending Mechanics`), chiều sâu xuống chày trục `Y`, đàn hồi ngược (`Springback`), lực chấn (`Tonnage`), bảng trừ tôn (`BDT`) & bù võng bàn máy (`Crowning`).
6. **Gap 6:** Quy hoạch chấn cung bán kính lớn / chấn nhiều bước (`Large-Radius / Bump / Step Bending`) & gập gấu 2 bước (`2-Stage Hemming`).

> [!NOTE]
> Toàn bộ **18 file PDF** trong Phần 1 đều được tải hợp pháp từ các kho **Open Access** (KU Leuven Lirias, University of Twente RIS, Springer Hybrid OA, MDPI Gold OA, IOP Diamond OA, IntechOpen, J-STAGE, AGH CMMS) và đã được xác thực `%PDF` + số trang bằng `PyMuPDF`. Các bài báo bản quyền đóng (`Closed Access`) hoặc chặn tải tự động được liệt kê đầy đủ **DOI đã xác thực qua OpenAlex** trong Phần 2.
>
> **Cập nhật tổ chức Kho Tri Thức (2026-12-07):** Toàn bộ `38/38` PDF trong `docs/step-sheet-metal-papers/` đã được phân cụm vào `7` thư mục chủ đề (`01_step_brep_aag/` .. `07_bump_hemming_ml_dfm/`) và chuẩn hóa thành bộ đặc tả sẵn sàng lập trình tại [`MASTER_INDEX.md`](./MASTER_INDEX.md), [`INDEX.json`](./INDEX.json) và [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md) .. [`kb/07-bump-hemming-ml-dfm.md`](./kb/07-bump-hemming-ml-dfm.md). Toàn bộ đường dẫn PDF bên dưới đã được cập nhật theo cấu trúc thư mục mới; khi triển khai code, ưu tiên dùng ký hiệu thống nhất tại [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md) (đặc biệt các đính chính an toàn `P34 Eq. 2`, `P35 Eq. 15`, `P31 BA < 0`).

---

## Phần 1 — 18 File PDF Open-Access Đã Tải Về & Xác Thực

| STT | Mảng | Tên tệp đã lưu trong `docs/step-sheet-metal-papers/` | Năm | Tác giả & Nguồn OA | Trang / Cỡ | DOI | Trọng tâm ứng dụng cho Pressbrake |
| :-: | :---: | :--- | :-: | :--- | :-: | :--- | :--- |
| 1 | `G1 / G3` | [1994_DeVin_Generation_Bending_Sequences_CAPP.pdf](./04_bend_sequence_backgauge/1994_DeVin_Generation_Bending_Sequences_CAPP.pdf) | 1994 | **De Vin, de Vries, Streppel, Klaassen, Kals** (*JMPT*, U. Twente RIS) | 9p / 476 KB | `10.1016/0924-0136(94)90169-4` | **Candidate Positioning Features (CPF)** cho ngón cữ sau, chuyển đổi chuỗi dung sai (`Tolerance Conversion`), 7 luật gá `PART-S`, luật va chạm `FTU-rule`. |
| 2 | `G1 / G3` | [1997_Ong_DeVin_Nee_Kals_Fuzzy_Set_Bend_Sequencing.pdf](./04_bend_sequence_backgauge/1997_Ong_DeVin_Nee_Kals_Fuzzy_Set_Bend_Sequencing.pdf) | 1997 | **Ong, De Vin, Nee, Kals** (*JMPT*, U. Twente RIS) | 8p / 2.0 MB | `10.1016/S0924-0136(96)00035-0` | Hàm đánh giá mờ (`Fuzzy Set`) chấm điểm độ ổn định tỳ cữ, thao tác xoay/lật phôi và chi phí trình tự chấn. |
| 3 | `G2 / G3` | [2005_Duflou_Nguyen_Kruth_Cattrysse_Automated_Tool_Selection_CAPP_CIRP.pdf](./05_tooling_segmentation_stations/2005_Duflou_Nguyen_Kruth_Cattrysse_Automated_Tool_Selection_CAPP_CIRP.pdf) | 2005 | **Duflou, Thị Hồng Minh Nguyễn, Kruth, Cattrysse** (*CIRP Annals*, KU Leuven Lirias) | 4p / 186 KB | `10.1016/S0007-8506(07)60142-5` | Chọn dao 2 pha (`Preselection` + `Refined Selection`), 5 mẫu va chạm cục bộ (`Z, U, Ω, Inner, Hidden corner`), đặc trưng hốc dao **`C-Feature`**, bài toán phủ tập **`SCP`**, và `Branch-and-Bound` tích hợp phạt đổi trạm. |
| 4 | `G2 / G4` | [2005_Nguyen_Duflou_Kruth_Framework_Automatic_Tool_Selection_CAPP.pdf](./05_tooling_segmentation_stations/2005_Nguyen_Duflou_Kruth_Framework_Automatic_Tool_Selection_CAPP.pdf) | 2005 | **Thị Hồng Minh Nguyễn, Duflou, Kruth** (*AMR*, KU Leuven Lirias) | 9p / 398 KB | `10.4028/www.scientific.net/AMR.6-8.287` | Khung cài đặt phần mềm hoàn chỉnh: `Hard/Soft Constraints`, vector nhị phân khả thi của dao, khoảng cách Euclid gộp dao tương đồng. |
| 5 | `G2 / G3` | [2007_Verlinden_Cattrysse_Duflou_Sequencing_Scheduling_Sheet_Metal.pdf](./05_tooling_segmentation_stations/2007_Verlinden_Cattrysse_Duflou_Sequencing_Scheduling_Sheet_Metal.pdf) | 2007 | **Verlinden, Cattrysse, Crauwels, Duflou, Van Oudheusden** (*IntechOpen*, KU Leuven) | 38p / 461 KB | `10.5772/5231` | **Mục 3 (tr. 353–357):** Bài toán **bố trí tọa độ `z_i` đa trạm dao trên bàn máy** có khoảng hở trái/phải (`l_i, r_i`), đặt trạm dài nhất vào tâm để cân bằng võng dầm, và tối ưu quãng đường thao tác (`INS/GPI/API`). |
| 6 | `G4 / G2` | [2017_Salem_Automatic_Tool_Selection_V_Bending_Collision_Detection.pdf](./03_foil_kinematics_collision/2017_Salem_Automatic_Tool_Selection_V_Bending_Collision_Detection.pdf) | 2017 | **Amr A. Salem** (*IOP Conf. Ser. MSE*, Diamond OA) | 6p / 811 KB | `10.1088/1757-899X/239/1/012002` | Thuật toán phát hiện va chạm lai 2 chế độ: tự phân loại chi tiết song song (chiếu **2D** line–line/line–arc siêu nhanh) và chi tiết 3D đa hướng (giao đoạn thẳng – mặt phẳng/mặt trụ tham số). |
| 7 | `G5` | [1996_DeVin_Streppel_Singh_Kals_Process_Model_Air_Bending.pdf](./06_air_bending_mechanics_crowning/1996_DeVin_Streppel_Singh_Kals_Process_Model_Air_Bending.pdf) | 1996 | **De Vin, Streppel, Singh, Kals** (*JMPT*, U. Twente RIS) | 7p / 484 KB | `10.1016/0924-0136(95)02043-8` | **Mô hình giải tích "Three-Section" kinh điển cho Air Bending:** biến dạng phẳng, quy luật hóa bền Swift, suy giảm mô-đun Young $E'(\varepsilon)$ tới 16%, tính chiều sâu chày (`Y-axis`) và đo springback nội tuyến bằng rút chày từng phần. |
| 8 | `G5` | [2005_Wang_Verma_Alexander_Springback_Control_Air_Bending_JSME.pdf](./06_air_bending_mechanics_crowning/2005_Wang_Verma_Alexander_Springback_Control_Air_Bending_JSME.pdf) | 2005 | **Wang, Verma, Alexander** (*JSME M&P*, J-STAGE OA — tóm tắt hội nghị) | 1p / 199 KB | `10.1299/jsmeintmp.2005.40_5` | Tóm tắt điều khiển đàn hồi ngược trên máy chấn tự do (bản đầy đủ 7 trang là DOI đóng `10.1016/j.manpro.2007.09.001` ở Phần 2). |
| 9 | `G5` | [2018_Domitner_Modeling_Contact_Zones_Air_Bending.pdf](./06_air_bending_mechanics_crowning/2018_Domitner_Modeling_Contact_Zones_Air_Bending.pdf) | 2018 | **Domitner, Eckhard, Schweinzer, Leumüller** (*IOP JPCS*, Diamond OA) | 7p / 6.6 MB | `10.1088/1742-6596/1063/1/012141` | Động học trượt vùng tiếp xúc giữa tôn – vai cối $R_d$ và tôn – mũi chày $R_p$ trong chấn tự do. |
| 10 | `G5` | [2018_Alhammadi_Experimental_Springback_Air_Bending.pdf](./06_air_bending_mechanics_crowning/2018_Alhammadi_Experimental_Springback_Air_Bending.pdf) | 2018 | **Alhammadi, Rafique, Alkaabi, Abu Qudeiri** (*IOP MSE*, Diamond OA) | 10p / 438 KB | `10.1088/1757-899X/323/1/012021` | Khảo sát thực nghiệm ảnh hưởng của chiều dày $t$, miệng cối $V$ và góc chấn đến springback. |
| 11 | `G5` | [2018_Zhang_Tian_Equivalent_Calculation_Press_Braking_Integral_Panels.pdf](./06_air_bending_mechanics_crowning/2018_Zhang_Tian_Equivalent_Calculation_Press_Braking_Integral_Panels.pdf) | 2018 | **Zhang, Tian, Li, Shi** (*MDPI Metals*, Gold OA) | 18p / 6.6 MB | `10.3390/met8050364` | Phương pháp tính tương đương độ cứng uốn, trục trung hòa và springback cho tấm có gân / panel hàng không trên máy chấn. |
| 12 | `G5` | [2021_Cruz_Barbosa_Santos_Miranda_ML_Bending_Material_Identification.pdf](./07_bump_hemming_ml_dfm/2021_Cruz_Barbosa_Santos_Miranda_ML_Bending_Material_Identification.pdf) | 2021 | **Cruz, Barbosa, Santos, Miranda, Amaral** (*MDPI Metals*, Gold OA) | 24p / 4.0 MB | `10.3390/met11091418` | Nhận dạng đặc tính vật liệu + dự đoán chiều sâu chày (`punch penetration`) và springback bằng ANN (47 trích dẫn). |
| 13 | `G5` | [2021_Yu_Guan_Punch_Stroke_Correction_Model_V_Bending.pdf](./07_bump_hemming_ml_dfm/2021_Yu_Guan_Punch_Stroke_Correction_Model_V_Bending.pdf) | 2021 | **Yu, Guan, Ren, Song, Ma, Jia** (*MDPI Materials*, Gold OA) | 16p / 4.0 MB | `10.3390/ma14174790` | Mô hình **hiệu chỉnh hành trình chày $\Delta Y$ (`Punch Stroke Correction`)** sau 1 nhát chấn thử bằng phân tích thứ nguyên Buckingham-$\pi$ và `GA-BPNN`. |
| 14 | `G5` | [2023_Molitor_Inline_ClosedLoop_Bending_Angle_Springback_Compensation.pdf](./07_bump_hemming_ml_dfm/2023_Molitor_Inline_ClosedLoop_Bending_Angle_Springback_Compensation.pdf) | 2023 | **Molitor, Arne, Kubik, Noemark, Groche** (*IJMF*, Springer Hybrid OA) | 16p / 1.8 MB | `10.1007/s12289-023-01802-y` | Điều khiển vòng kín nội tuyến (`Inline Closed-Loop Angle Control`) bù springback theo biến thiên chiều dày phôi thực tế. |
| 15 | `G5` | [2026_Schmid_Hagenah_Calculation_Bend_Deduction_Air_Bending.pdf](./02_unfolding_flat_pattern/2026_Schmid_Hagenah_Calculation_Bend_Deduction_Air_Bending.pdf) | 2026 | **Daniel Schmid, Hinnerk Hagenah** (*Production Engineering*, Springer Hybrid OA) | 11p / 1.7 MB | `10.1007/s11740-026-01457-z` | Phương pháp xây dựng **Bảng trừ tôn thực nghiệm (`Bend Deduction Table - BDT`)** theo góc 45°–135°, giảm sai số phôi tới `0.38 mm` so với `DIN 6935`. |
| 16 | `G6 / G5` | [Analytical Prediction of Large Radius Bending by Circular Approximation.pdf](./06_air_bending_mechanics_crowning/Analytical%20Prediction%20of%20Large%20Radius%20Bending%20by%20Circular%20Approximation.pdf) | 2018 | **Vorkov, Aerens, Vandepitte, Duflou** (*ASME JMSE*, bản Publisher 12 trang) | 12p / 2.2 MB | `10.1115/1.4041496` | **Mô hình giải tích hoàn chỉnh (Circular Approximation)** cho chấn bán kính lớn (thép cường độ cao Strenx, Inox 304/316L, St-37): công thức tường minh **lực chấn $F_b$ có ma sát Coulomb, springback $\Delta\beta$, mô-men đơn vị $\sigma_A^*$ (Linear/Swift/Aerens), và Bend Allowance**. |
| 17 | `G6 / G5` | [Two regression approaches for prediction of large radius air bending.pdf](./06_air_bending_mechanics_crowning/Two%20regression%20approaches%20for%20prediction%20of%20large%20radius%20air%20bending.pdf) | 2018 | **Vorkov, Aerens, Vandepitte, Duflou** (*IJMF*, bản Publisher 12 trang) | 12p / 1.3 MB | `10.1007/s12289-018-1422-7` | Mô hình hồi quy dự đoán lực, góc đàn hồi ngược và hiện tượng chuyển từ uốn 3 điểm sang 4 điểm (`multi-breakage`) khi chấn bán kính lớn. |
| 18 | `G6` | [2013_Swillo_Experimental_Apparatus_Sheet_Metal_Hemming.pdf](./07_bump_hemming_ml_dfm/2013_Swillo_Experimental_Apparatus_Sheet_Metal_Hemming.pdf) | 2013 | **Sławomir Świłło** (*CMMS*, AGH Open Access) | 7p / 4.5 MB | `10.7494/cmms.2013.2.0449` | Quy trình thực nghiệm 3 bước `Flanging → Pre-hemming → Flat Hemming` và kiểm tra biên dạng mép gập. |

---

## Phần 2 — Danh Mục 18 Bài Báo Nền Tảng Bản Quyền Đóng / Chặn Tải Tự Động (Kèm DOI Đã Xác Thực)

*(Các bài dưới đây là Closed Access hoặc trang xuất bản chặn truy cập tự động; không vượt tường phí — cung cấp DOI chính xác đã xác thực qua OpenAlex để bạn tra cứu/tải qua tài khoản thư viện nếu cần)*

| STT | Mảng | Năm | Tác giả & Tiêu đề | Tạp chí / Hội nghị | Trích dẫn | DOI chính xác | Lý do giá trị |
| :-: | :---: | :-: | :--- | :--- | :-: | :--- | :--- |
| 1 | `G1` | 1998 | **Gupta, Bourne, Kim, Krishnan** — [Automated Process Planning for Sheet Metal Bending Operations.pdf](./04_bend_sequence_backgauge/Automated%20Process%20Planning%20for%20Sheet%20Metal%20Bending%20Operations.pdf) *(Đã có file 23p)* | *Journal of Manufacturing Systems* | 105 | `10.1016/S0278-6125(98)80002-2` | Kiến trúc phân tán CMU gồm **Gauge/Backgauge Planner** + Tool + Gripper + A\* Operation Sequencer. |
| 2 | `G1 / G3` | 2010 | **Kontolatis & Vosniakos** — *Optimisation of press-brake bending operations in 3D space* | *Journal of Intelligent Manufacturing* | 10 | `10.1007/s10845-010-0384-5` | Tối ưu đồng thời trình tự chấn 3D, chọn dao và vị trí **cữ chặn sau (`stopper/backgauge`)**. |
| 3 | `G1` | 2026 | **Bayar, Soe, Joubert, Duflou** — *Evaluating design factors influencing sheet metal bending effort* | *Manufacturing Letters* *(Hybrid OA, SD chặn script)* | — | `10.1016/j.mfglet.2026.07.023` | Phân tích ràng buộc rút cữ sau (`backgauge retraction`) & độ ổn định tỳ phôi trên máy LVD PPEB 50T. |
| 4 | `G2` | 2001 | **Alva & Gupta** — [Automated design of sheet metal punches for bending multiple parts in a single setup.pdf](./05_tooling_segmentation_stations/Automated%20design%20of%20sheet%20metal%20punches%20for%20bending%20multiple%20parts%20in%20a%20single%20setup.pdf) *(Đã có file 15p)* | *Robotics & CIM* | 24 | `10.1016/S0736-5845(00)00035-1` | Thiết kế & **ghép đoạn chày (`punch segmentation`)** tránh thành hộp khi chấn nhiều chi tiết trên 1 setup. |
| 5 | `G2` | 1999 | **Gupta & Bourne** — *Sheet Metal Bending: Generating Shared Setups* | *ASME J. Manuf. Sci. Eng.* | 20 | `10.1115/1.2833107` | Gom họ chi tiết để sinh **Multi-Station Shared Setups** giảm thời gian thay dao. |
| 6 | `G2` | 2001 | **Gupta & Rajagopal** — *A Mixed Integer Programming Formulation for Generating Shared Press-Brake Setups* | *ASME IDETC/CIE* | — | `10.1115/DETC2001/DFM-21203` | Mô hình quy hoạch nguyên hỗn hợp (**MIP**) cho bài toán phân bổ trạm & ghép đoạn dao. |
| 7 | `G2 / G3` | 2014 | **Lin & Chen** — *Sequence Planning and Tool Selection for Bending Processes of 2.5D Sheet Metals* | *Advances in Mechanical Engineering* *(Gold OA, SAGE chặn script)* | 13 | `10.1155/2014/204930` | Quy hoạch đồng thời trình tự chấn và chọn dao 2.5D. |
| 8 | `G3` | 1999 | **Duflou, Van Oudheusden, Kruth, Cattrysse** — *Methods for the sequencing of sheet metal bending operations* | *Int. J. Production Research* | 36 | `10.1080/002075499190239` | Bài nền tảng về **TSP + Branch-and-Bound + Dynamic Penalty Functions** cho trình tự chấn. |
| 9 | `G3` | 1994 | **Shpitalni & Saddan** — *Automatic Determination of Bending Sequence in Sheet Metal Products* | *CIRP Annals* | 34 | `10.1016/S0007-8506(07)62155-6` | Tỉa không gian tìm kiếm trạng thái chấn theo ràng buộc hình học. |
| 10 | `G3` | 2003 | **Rico, González, Mateos, Cuesta, Valiño** — *Automatic determination of bending sequences for sheet metal parts with parallel bends* | *Int. J. Production Research* | 23 | `10.1080/0020754031000095158` | Luật ưu tiên trình tự chấn tối ưu cho cụm đường chấn song song. |
| 11 | `G3` | 2011 | **Lichao, Yi, Qiang, Fafu** — *Robust sheet metal bend sequencing method based on A-star algorithm* | *IEEE CSAE* | 2 | `10.1109/CSAE.2011.5952603` | Tìm kiếm **A\*** tối ưu trình tự chấn có hàm heuristic ổn định. |
| 12 | `G4` | 2018 | **D. Raj Prasanth & M. S. Shunmugam** — [Collision detection during planning for sheet metal bending by bounding volume hierarchy approaches.pdf](./03_foil_kinematics_collision/Collision%20detection%20during%20planning%20for%20sheet%20metal%20bending%20by%20bounding%20volume%20hierarchy%20approaches.pdf) *(Đã có file 15p)* | *Int. J. Computer Integrated Manufacturing* | 18 | `10.1080/0951192X.2018.1466394` | Đối sánh hiệu năng **AABB-BVH vs OBB-BVH** trên lưới STL trong kiểm tra va chạm từng bước chấn. |
| 13 | `G5` | 2000 | **Leo J. De Vin** — *Curvature prediction in air bending of metal sheet* | *J. Materials Processing Technology* | 46 | `10.1016/S0924-0136(99)00489-6` | Dự đoán bán kính cong tự nhiên trong chấn tự do (cơ sở tính chính xác trục `Y` & độ bù góc). |
| 14 | `G5` | 2008 | **Wang, Verma, Alexander, Gau** — *Springback control of sheet metal air bending process* | *J. Manufacturing Processes* | 88 | `10.1016/j.manpro.2007.09.001` | Mô hình quan hệ góc có tải – không tải, đo dịch chuyển chày bằng cảm biến và bù springback. |
| 15 | `G5` | 2007 | **García-Romeu, Ciurana, Ferrer** — *Springback determination of sheet metals in an air bending process based on an experimental work* | *JMPT* *(Green OA UdG trả HTML)* | 121 | `10.1016/j.jmatprotec.2007.03.019` | Cơ sở dữ liệu thực nghiệm kinh điển về hệ số springback theo góc và bán kính cối/chày. |
| 16 | `G5` | 2011 | **Li, Liu, Qian, Han** — *Investigation on Slider Structure Deformation and Crowning System of Large-Scale Press Brake* | *Advanced Materials Research* | — | `10.4028/www.scientific.net/AMR.201-203.1500` | Mô hình biến dạng dầm trên/bàn máy và thiết kế đường cong **bù võng (`Crowning`)** theo tải trọng. |
| 17 | `G6` | 2009 | **Fu, Mo, Chen, Chen** — *Using GA-BPNN prediction and FEM simulation to optimize the process of multiple-step incremental air-bending forming of sheet metal* | *Materials & Design* | 100 | `10.1016/j.matdes.2009.06.019` | Tối ưu **chấn cung nhiều bước (`Multiple-Step / Bump Air Bending`)** bằng mô hình đàn hồi ngược + GA-BPNN. |
| 18 | `G6` | 2015 | **Vorkov, Aerens, Vandepitte, Duflou** — *Influence of a Single Bend in the Bumping Process of Large Radius Air Bending* | *Key Engineering Materials* | 6 | `10.4028/www.scientific.net/KEM.651-653.1090` | Phân tích ảnh hưởng của từng nhát chấn đơn lẻ đến sai số biên dạng cung trong **quy trình Bump Bending**. |

---

## Phần 3 — Sổ Tay Công Thức & Thuật Toán Ứng Dụng Trực Tiếp Cho Pressbrake CNC (`Sidecar` + `repo-core`)

Các công thức dưới đây đã được chuẩn hóa theo hệ đơn vị `mm`, `rad`/`deg`, `MPa`, `N` (`kN`), sẵn sàng cài đặt vào Python Sidecar (`127.0.0.1:8000`) và tầng tính toán `.NET 10`.

---

### Mảng 1: Backgauge / Finger-Stop Positioning & Chuyển Đổi Dung Sai (`X, R, Z1, Z2`)

#### 1.1. Điều kiện tỳ cữ ổn định 2 điểm (`2-Point Gauging Stability`, theo De Vin 1994 & Gupta 1998)
Với mặt bích tham chiếu đặt nằm trên cối, cạnh tỳ ứng viên (`Candidate Positioning Feature — CPF`) dọc theo phương $z$ có đoạn chiếu hợp lệ $[z_{\min}, z_{\max}]$ (sau khi loại trừ lỗ khoét, vát mép, vùng che khuất bởi bích đã gập). Hai ngón cữ đặt tại $Z_1, Z_2$:
- **Tọa độ lùi cữ `X`:** khoảng cách hình chiếu ngang từ tâm rãnh cối V đến cạnh tỳ $e_{\text{gauge}}$, có trừ bán kính lượn/độ rút tôn tùy vị trí mặt tỳ (`lay-on` vs `edge-stop`).
- **Ràng buộc ổn định chống xoay phôi:**
  $$|Z_2 - Z_1| \ge \max\left(0.45 \cdot L_{\text{bend}},\; 60\text{ mm}\right), \quad Z_1, Z_2 \in [z_{\min} + c_f,\; z_{\max} - c_f]$$
  với $c_f$ là nửa bề rộng đầu ngón cữ (thường $10\text{–}15\text{ mm}$).
- **Ràng buộc tránh va chạm ngón cữ (`R`-axis & `Retract`):** Nếu phía sau cạnh tỳ có bích đã gập xuống dưới cao độ bàn cối $z_{\text{die}}$, phải kiểm tra hộp va chạm của cụm ngón cữ ở cao độ `R`; nếu phôi vung xuống/lùi khi dập phải kích hoạt **`X-Retract`** (lùi cữ sau tại điểm kẹp tôn `Pinch Point`!).

#### 1.2. Chuyển đổi & kiểm tra tích lũy dung sai ngược (`Worst-Case Tolerance Conversion`, trích trực tiếp từ De Vin 1994, tr. 336)
Gọi 3 nguồn sai số mỗi nguyên công chấn là: sai số góc $\Delta\alpha$ (`rad`), sai số định vị cữ sau $\Delta P$ (`mm`), và sai số chiều dài triển khai vùng uốn $\Delta L$ (`mm`).
- **Điều kiện khả thi cho kích thước mặt bích tỳ cữ $L_3 \pm \text{tol}_3$:**
  $$\text{tol}_3 \ge \frac{1}{2}\Delta L + \Delta P$$
  *(Nếu vi phạm, phương án đặt cữ `CPF` này bị loại ngay trong cây tìm kiếm!)*
- **Dung sai còn lại truyền ngược cho các kích thước $L_1, L_2$ ở trạng thái trước khi chấn:**
  $$\text{tol}_{1,\text{prev}} = \text{tol}_1 - \left(\frac{1}{2}\Delta L + \Delta P + \frac{1}{2}\Delta\alpha \cdot L_3\right)$$
  Nếu bất kỳ $\text{tol}_{k,\text{prev}} \le 0$, nhánh trình tự chấn đó vi phạm dung sai thiết kế và bị cắt tỉa.

---

### Mảng 2: Chọn Dao Tự Động (`C-Feature` + `SCP`), Ghép Đoạn Dao & Bố Trí Đa Trạm

#### 2.1. Chọn dao 2 pha & Mô hình Phủ Tập (`SCP`, theo Duflou–Nguyễn 2005 *CIRP Annals*)
1. **Nhận diện 5 mẫu va chạm cục bộ (`Local Collision Patterns`)** ngay từ đồ thị góc giữa các cặp đường chấn kề $(\alpha, \beta)$:
   - Hình **Z** ($\alpha\cdot\beta < 0$): nguy cơ chạm **cối / bàn máy** *trước khi chấn*.
   - Hình **U** ($\alpha\cdot\beta > 0$): nguy cơ chạm **chày / dầm trên** *sau khi chấn* $\rightarrow$ yêu cầu chày cổ ngỗng (`Gooseneck`) có thông số hốc lõm **`C-Feature`** `(C-high, C-low, C-depth, C-direction)` đủ lớn chứa bích quay ngược.
   - **Inner face** (đường chấn nằm trong lỗ khoét kín), hình **$\Omega$**, và **Hidden corner** ($\alpha_1 \wedge \alpha_2 \le \pi/2$): yêu cầu dao tai sừng (`Horn Punch`) hoặc chày cao cổ hẹp.
2. **Tối thiểu hóa số bộ dao (`Set Covering Problem — SCP`):** Với ma trận nhị phân khả thi $a_{ij} \in \{0, 1\}$ (dao $j$ chấn được đường $i$ không va chạm) và trọng số ưu tiên $c_j$:
   $$\min \sum_{j \in \mathcal{T}} c_j x_j \quad \text{s.t.} \quad \sum_{j \in \mathcal{T}} a_{ij} x_j \ge 1 \;\; \forall i \in \mathcal{B}, \quad x_j \in \{0,1\}$$

#### 2.2. Ghép đoạn dao chuẩn cho chấn hộp (`Tool Segmentation`)
Với đường chấn hộp có chiều dài thực $L_b$, khoảng cách lọt lòng giữa hai thành bên $W_{\text{box}}$ và khe hở an toàn mỗi bên $c_{\text{side}}$ (thường $2\text{–}5\text{ mm}$), chiều dài đoạn dao mục tiêu nằm trong $[L_b - 2t,\; W_{\text{box}} - 2c_{\text{side}}]$. Giải bài toán **Subset-Sum / Quy hoạch động** trên tập đoạn chuẩn trong kho xưởng $\mathcal{S} = \{10, 15, 20, 40, 50, 100, 200, 415, \text{LeftHorn}, \text{RightHorn}\}$:
$$\min \sum_{k} n_k \quad \text{s.t.} \quad L_{\min} \le \sum_{k} n_k s_k \le L_{\max}, \quad 0 \le n_k \le N_{k,\text{stock}}$$
Ưu tiên **ít mối ghép nhất** và đặt hai đoạn có tai sừng (`Left/Right Horn`) ra hai đầu ngoài cùng để ôm sâu vào hộp kín 4 cạnh.

#### 2.3. Bố trí tọa độ `z_i` đa trạm dọc bàn máy (trích trực tiếp từ Verlinden–Duflou 2007, tr. 353–354)
Cho $n$ trạm dao cần lắp trên dầm máy dài $L_{\text{bed}}$ (cùng chiều cao đóng `Common Shut-Height` $H_{\text{shut}}$), mỗi trạm $i$ có bề rộng $w_i$ và khoảng không gian tự do cần thiết bên trái/phải $l_i, r_i$ (tính từ hình bao phôi ở mọi bước dùng trạm $i$). Với thứ tự từ trái sang phải, tọa độ tâm $z_i$ phải thỏa mãn:
$$z_j \ge z_i + \frac{w_i + w_j}{2} + \max(r_i, l_j) \quad (\text{với mọi trạm } i \text{ đứng bên trái } j)$$
$$z_{\text{leftmost}} - \frac{w_{\text{leftmost}}}{2} - l_{\text{leftmost}} \ge 0, \qquad z_{\text{rightmost}} + \frac{w_{\text{rightmost}}}{2} + r_{\text{rightmost}} \le L_{\text{bed}}$$
- **Hàm mục tiêu tối ưu (giảm di chuyển công nhân theo trình tự trạm $S = [s_1, \dots, s_m]$):**
  $$\min D_{\text{walk}} = \sum_{k=1}^{m-1} \left|z_{s_{k+1}} - z_{s_k}\right|$$
- **Quy tắc cân bằng lực dầm (`EnumC`):** Trạm dài nhất / lực chấn lớn nhất được ưu tiên neo gần tâm máy $L_{\text{bed}}/2$ để giảm lệch tâm trục `Y1–Y2`.

---

### Mảng 3: Tối Ưu Trình Tự Chấn Đa Tiêu Chí (`Branch-and-Bound` / `A*`)

Kết hợp tìm kiếm **mở ngược từ 3D về phẳng** (`Slyadnev 2026` + `Duflou 2005` + `De Vin 1994`) với hàm đánh giá tổng hợp $f(s) = g(s) + h(s)$ thay vì dừng ở chuỗi khả thi đầu tiên:
$$\Delta g(s \rightarrow s') = w_{\text{tool}} \cdot \mathbb{I}_{\text{new\_station}} + w_{\text{flip}} \cdot N_{\text{flip}} + w_{\text{rot}} \cdot N_{\text{rot180}} + w_{\text{move}} \cdot |z_{s'} - z_s| + w_{\text{tol}} \cdot P_{\text{tol}} + w_{\text{ergo}} \cdot P_{\text{heavy\_back}}$$
Trong đó:
- Nếu trạng thái có va chạm không thể giải quyết bằng đổi dao (`Refined Selection`) hoặc không có `CPF` tỳ cữ đạt dung sai $\rightarrow$ gán $\Delta g = +\infty$ để **cắt tỉa toàn bộ nhánh con (`Branch-and-Bound pruning`)**.
- **7 luật ưu tiên xưởng (`PART-S`, De Vin 1994, tr. 337):** (1) Không tách cụm đường chấn đồng trục (`collinear compound bends`), (2) Giảm số lần xoay/lật phôi, (3) Giữ phần phôi lớn/nặng về phía người vận hành, (4) Chấn bích nhỏ trước – bích lớn sau, (5) Với cặp chữ U gần mép, chấn mép ngoài trước, (6) Hạn chế dùng dao cổ ngỗng đặc biệt nếu dao thẳng chấn được, (7) Kiểm tra sớm va chạm `FTU-rule`.

---

### Mảng 4: Phát Hiện Va Chạm Nhanh 2D/3D, `BVH` & Thể Tích Quét Động (`Swept-Angle`) + Rút Phôi

1. **Phân luồng lai 2D/3D (`Salem 2017`):**
   - Nếu toàn bộ đường chấn song song (`2D part`): chiếu mặt cắt sang mặt phẳng $(X, Y)$ và chỉ kiểm tra giao đoạn thẳng–đoạn thẳng & đoạn thẳng–cung tròn (nhanh gấp 20–50×).
   - Nếu có đường chấn chéo/vuông góc (`3D box/chassis`): dùng phân cấp **`AABB / OBB-BVH`** (`Prasanth & Shunmugam 2018`) kết hợp lưới bản lề `Foil Mesh` (`Slyadnev 2026`).
2. **Kiểm tra va chạm động theo quỹ đạo gập (`Swept-Angle Sampling`):**
   - Thay vì chỉ kiểm tra tại góc đầu ($0^\circ$) và góc cuối ($\theta_k$), lấy mẫu góc quét trung gian $\alpha_m \in \{0,\; 0.25\theta_k,\; 0.5\theta_k,\; 0.75\theta_k,\; \theta_k\}$ (cộng thêm góc **overbend** $\theta_k + \Delta\beta_{\text{springback}}$!) và kiểm tra va chạm với đủ 6 nhóm vật thể: **(1) Chày + tai kẹp dao, (2) Cối + đế cối, (3) Dầm trên `Upper Beam`, (4) Bàn dưới `Lower Table`, (5) Khung chữ C / Họng máy `Side Frames`, (6) Ngón cữ sau `Backgauge Fingers` + tự va chạm phôi**.
3. **Kiểm tra rút phôi (`Part Extraction / Unloading`):**
   - Với chi tiết dạng hộp chữ C / $\Omega$ ôm quanh thân chày sau bước chấn cuối, kiểm tra xem phôi có thể **trượt tịnh tiến dọc trục $Z$** ra khỏi đầu đoạn dao (hoặc lọt khe `Open Height / Daylight` khi dầm nâng lên `TDC`) hay không; nếu bị "khóa kín" quanh chày $\rightarrow$ bắt buộc tách đoạn dao hoặc đảo thứ tự chấn.

---

### Mảng 5: Cơ Học Chấn Tự Do (`Air Bending`), Tọa Độ Trục `Y`, Springback, Lực Chấn & Bù Võng (`Crowning`)

#### 5.1. Hình học miệng cối & chiều sâu xuống chày sơ cấp (Vorkov 2018 Eqs. 1–3 & De Vin 1996)
Với bề rộng miệng cối danh nghĩa $w_0$ (tức $V$), bán kính vai cối $R_d$, góc cối $\alpha_d$, bán kính mũi chày $R_p$, chiều dày tôn $t$, và nửa góc uốn có tải $\theta = (\pi - \beta_{\text{load}})/2$:
- **Khoảng cách tâm hai vai cối:**
  $$w = w_0 + 2 R_d \tan\!\left(45^\circ - \frac{\alpha_d}{4}\right)$$
- **Bán kính trục trung hòa & chiều dài đoạn cong/thẳng:**
  $$R_A = R_p + \frac{t}{2}, \qquad l_a = \theta R_A, \qquad l_d = \frac{w}{2\cos\theta} - \left(R_d + \frac{t}{2} + R_A\right)\tan\theta$$
- **Chiều sâu xuống chày (`Y-axis Penetration Depth` $d_Y$ tính từ mặt trên cối tại điểm chạm tôn):**
  $$d_Y = \left(\frac{w}{2} - (R_d + t + R_p)\sin\theta\right)\tan\theta + (R_d + t + R_p)(1 - \cos\theta)$$
  *(Bù góc đàn hồi ngược bằng cách tính tại góc có tải $\beta_{\text{load}} = \beta_{\text{target}} - \Delta\beta$, tức $\theta = \theta' + \Delta\beta / 2$; sau 1 nhát chấn thử thực tế, áp dụng hiệu chỉnh đạo hàm $\Delta Y \approx \frac{\partial d_Y}{\partial \theta}\cdot\frac{\Delta\beta_{\text{meas}}}{2}$ hoặc mô hình hiệu chỉnh hành trình `Yu & Guan 2021`.)*

#### 5.2. Mô-men uốn đơn vị, Lực chấn có ma sát & Springback (Vorkov 2018 Eqs. 7–28, đã kiểm chứng 515 mẫu)
- **Biến dạng uốn lớn nhất & mô-men đơn vị $\sigma_A^*$ (theo quy luật Swift $\sigma = K_S(\varepsilon + \varepsilon_{0S})^{n_S}$ trong trạng thái biến dạng phẳng):**
  $$\varepsilon_b = \frac{t}{2 R_A}, \qquad \sigma_A^* = \left(\frac{2}{\sqrt{3}}\right)^{n_S + 1} \frac{K_S}{2(n_S + 2)}(\varepsilon_b + \varepsilon_d)^{n_S}, \quad \varepsilon_d = \varepsilon_{0S}\left(1 + \frac{n_S}{2}\right)^{1/n_S}$$
- **Lực chấn tự do $F_b$ (tính cả ma sát Coulomb $\mu \approx 0.2$ trên vai cối — sai số bảo thủ an toàn cho tải máy):**
  $$M_A = \sigma_A^* \cdot b \cdot t^2, \qquad F_n = \frac{M_A}{l_d + \mu\frac{t}{2}}, \qquad F_b = 2 F_n \cos\theta\,(1 + \mu\tan\theta)$$
  *(Công thức nhanh chuẩn xưởng đối chiếu tải giới hạn dao `kN/m`: $F_{\text{shop}} \approx \frac{1.33 \cdot \sigma_{\text{UTS}} \cdot b \cdot t^2}{V}$, kiểm tra $F_b / b \le F_{\max,\text{tool}}$ và $F_b \le F_{\max,\text{machine}}$.)*
- **Góc đàn hồi ngược (`Springback` $\Delta\beta$, rad) có tính suy giảm mô-đun Young cát tuyến $E'_{\text{sec}}$ (giảm ~10–16% sau biến dạng dẻo, trùng khớp với De Vin 1996):**
  $$\Delta\beta = \frac{12\,\sigma_A^*}{t}\left(\frac{2\,l_a}{E'_{\text{sec}}} + \frac{l_d}{E'}\right), \qquad E' = \frac{E}{1 - \nu^2}$$
- **Bán kính & lượng trải phẳng sau springback (Vorkov 2018 Eqs. 29–30 + hiệu chuẩn bảng `BDT` theo Schmid & Hagenah 2026):**
  $$R_{BA} = R_A \frac{\theta}{\theta'}, \qquad BA = 2\theta' R_{BA}, \qquad BD = 2\left(R_{BA} + \frac{t}{2}\right)\tan\theta' - BA$$

#### 5.3. Mô hình võng dầm & Bù võng bàn máy (`Crowning Compensation` $V_{\text{crown}}$)
Với tải chấn phân bố đều $q = F_b / b$ đặt đối xứng dài $b$ tại tâm khoảng cách hai xi-lanh $L_c$ (độ cứng uốn tương đương của dầm trên + bàn dưới $E I_{\text{eq}}$ cộng độ võng cắt Timoshenko):
$$\delta_{\max} = \frac{F_b}{48 E I_{\text{eq}}} \left(L_c^3 - \frac{L_c b^2}{2} + \frac{b^3}{8}\right) + \frac{F_b}{4 \kappa G A_{\text{eq}}}\left(L_c - \frac{b}{2}\right)$$
Độ võng $\delta(x)$ tạo sai lệch góc tại tâm dầm $\Delta\alpha_{\text{canoe}} \approx 2\,\delta_{\max} \cdot \frac{\partial \theta}{\partial d_Y}$. Bộ điều khiển CNC phát lệnh trục bù võng `V` (nêm cơ khí / xi-lanh thủy lực) theo hệ số cứng máy hiệu chuẩn $K_{\text{machine}}$ (`mm/kN`):
$$V_{\text{crown}} = K_{\text{machine}}(L_c, b)\cdot F_b \cdot \eta_{\text{pos}}(z_{\text{station}})$$

---

### Mảng 6: Chấn Cung Bán Kính Lớn (`Bump / Step Bending`) & Gập Gấu 2 Bước (`2-Stage Hemming`)

#### 6.1. Rã cung tròn bán kính lớn $R_{\text{in}} \gg t$ thành $N$ nhát chấn (`Bump / Step Bending`)
Cho cung tròn có bán kính trong $R_{\text{in}}$, bán kính trục trung hòa $R_n = R_{\text{in}} + K t$, góc cung tổng $\Theta$ (`rad`), miệng cối $V$ và dung sai gợn đa giác (`chordal / facet tolerance`) $\varepsilon_{\max}$:
1. **Bước nhảy lớn nhất theo dung sai bề mặt & miệng cối:**
   $$p_{\max,\text{chord}} = 2\sqrt{2 R_{\text{in}} \varepsilon_{\max} - \varepsilon_{\max}^2}, \qquad p_{\min,\text{die}} \approx 0.5\,V \text{ (tránh hẫng vai cối)}$$
2. **Số nhát chấn $N$, góc mỗi nhát $\Delta\theta_i$ và bước dịch cữ sau $\Delta X_i$:**
   $$N = \max\!\left(\left\lceil \frac{R_n \Theta}{\min(p_{\max,\text{chord}},\; 0.65\,V)} \right\rceil,\; 3\right), \qquad \Delta\theta_i = \frac{\Theta}{N}, \qquad \Delta X_i = \frac{R_n \Theta}{N}$$
3. **Bù springback tích lũy từng bước:** Mỗi nhát chấn nhỏ chịu springback gần như tuyến tính $\Delta\beta_i \approx f(\Delta\theta_i, V, t, E')$; hành trình $Y_i$ của nhát đầu và nhát cuối cần hiệu chỉnh nhỏ theo điều kiện biên vai cối (`Vorkov 2015`, `Fu et al. 2009`).

#### 6.2. Phân tách tính năng Gập Gấu (`2-Stage Hemming` $180^\circ$)
Khi nhận diện feature trong `.STEP` có góc uốn $\theta \approx 180^\circ$ và khe hở trong $g_{\text{hem}} \in [0, 2t]$:
1. **Tự động tách thành 2 bước CNC liên tiếp:**
   - **Bước `k` (Pre-bend / Acute Bend):** Chấn nhọn tới góc $\beta_{\text{pre}} = 30^\circ$ (góc gập $150^\circ$) dùng chày/cối nhọn `26°–30°` có cổ tránh va chạm.
   - **Bước `k+1` (Flattening / Hemming):** Ép phẳng bằng cối ép gấu (`Hemming Die` lò xo hoặc mặt phẳng ép) xuống cao độ đóng $h_{\text{close}} = 2t + g_{\text{hem}}$ (với `Closed Hem`: $g_{\text{hem}} = 0$; `Teardrop/Open Hem`: $g_{\text{hem}} > 0$).
2. **Kiểm tra lực ép gấu (`Hemming Tonnage`):** Lực ép phẳng gấu thường cao gấp **3–5× lực chấn V $90^\circ$** cùng chiều dày/chiều dài ($F_{\text{hem}} \approx 4 \cdot F_{90^\circ,\text{air}}$) — bắt buộc khóa liên động quá tải dao trước khi cho phép mô phỏng/chạy!
3. **Trải phẳng Hem:** Với khe hở trong $g_{\text{hem}} \ge 0$ ($R_o = t + g_{\text{hem}}/2$): $BA_{\text{hem}} = \pi(g_{\text{hem}}/2 + K_{\text{hem}}\,t) > 0$ và $BD_{\text{hem}} = 2 R_o - BA_{\text{hem}}$ (ở gập gấu kín $g_{\text{hem}} = 0, K_{\text{hem}} = 0.50$: $BA_{\text{hem}} = \frac{\pi}{2}t \approx 1.571\,t$, còn lượng trừ phủ bì **$BD_{\text{hem}} = 2t - \frac{\pi}{2}t \approx 0.43\,t$** — không nhầm `BD_hem` thành `BA_hem`!).

---

## Phần 4 — Mức Độ Phủ Tổng Thể Của Kho Tài Liệu Sau Đợt Bổ Sung

- **Tổng số PDF xác thực hiện có trong `docs/step-sheet-metal-papers/` (đã dọn trùng & bỏ CFD):** `17` bài gốc + `18` bài OA bổ sung + **`3` bài trụ cột mới thêm (`Gupta 1998`, `Alva & Gupta 2001`, `Prasanth & Shunmugam 2018`)** = **`38` file PDF sheet-metal độc nhất (`0` trùng, `0` lỗi)**.
- **Tổng số DOI nền tảng bản quyền đóng đã lập chỉ mục:** **`18` DOI đã xác thực**.
- **Kết luận sẵn sàng triển khai:** Toàn bộ 6 mảng khuyết đều đã có nền tảng thuật toán + công thức giải tích tường minh đủ để triển khai trực tiếp vào lộ trình **`STEP-3D-U1..U4`** và các bản nâng cấp tiếp theo của Pressbrake CNC Controller.
