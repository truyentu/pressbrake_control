"""Render the task roadmap from the structured list. Never writes approvals."""
from pathlib import Path
from collections import Counter
import hashlib,json,re
ROOT=Path(__file__).resolve().parents[2]
DOCS=ROOT/"docs"
plan=json.loads((DOCS/"MANUAL_GAP_TASKS.json").read_text(encoding="utf-8"))
audit=json.loads((ROOT/plan["audit"]).read_text(encoding="utf-8"))
registry=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\s*\x60{3}",(DOCS/"APPROVALS.md").read_text(encoding="utf-8"),re.S)[1])
tasks=plan["tasks"]
ids={t["id"] for t in tasks}
assert len(tasks)==len(ids)==42
assert [t["order"] for t in tasks]==list(range(1,43))
known_groups={g["id"] for g in audit["source_groups"]}
known_gaps={g["id"] for g in audit["gaps"]}
assert {g for t in tasks for g in t["source_group_ids"]}==known_groups
assert {g for t in tasks for g in t["gap_ids"]}==known_gaps
for t in tasks:
    assert all(dep in ids and int(dep.rsplit("-",1)[1])<t["order"] for dep in t["depends_on"])
    assert t["scope"] and t["actions"] and t["deliverables"] and t["acceptance"]
    assert set(t["source_group_ids"])<=known_groups and set(t["gap_ids"])<=known_gaps
    assert all(1<=p<=96 for p in t["pdf_pages"])
status_labels={"READY":"Sẵn sàng bắt đầu","IN_PROGRESS":"Đang thực hiện","REVIEW_READY":"Bản bổ sung sẵn sàng duyệt","DONE":"Hoàn tất","PLANNED":"Đã lập task","DEFERRED":"Để sau / cần chọn capability","SEPARATE_PHASE":"Giai đoạn riêng"}
kinds={"DESIGN":"Thiết kế bổ sung","RESEARCH":"Nghiên cứu","VALIDATION":"Kiểm chứng","PLATFORM":"Lựa chọn nền tảng","IMPLEMENTATION":"Triển khai","EXTENSION":"Nhánh mở rộng","AUDIT":"Rà soát","HARDWARE_PLAN":"Lập procedure hardware"}
def tasklink(tid):return "["+tid+"](#"+tid.lower()+")"
def cell(s):return s.replace("|","/").replace("\n"," ")
def pdf_links(ns):return " · ".join("[PDF "+str(n)+"](references/manuals/cybtouch-v16.pdf#page="+str(n)+")" for n in ns)
def titlelink(t):return tasklink(t["id"])+" "+t["title"]
bt=chr(96)
current_state=("PB-GAP-01 đã có dossier và bản mẫu được kiểm, đang REVIEW_READY chờ duyệt delta. PB07-B01/C20 vẫn active, task 02 chưa bắt đầu." if tasks[0]["status"]=="REVIEW_READY" else "Đã lập task, chưa bắt đầu bổ sung UI hoặc viết sản phẩm trong lượt lập kế hoạch này. Task tiếp theo là PB-GAP-01 — PB07 Materials CRUD.")
if tasks[0]["status"]=="DONE":current_state="PB-GAP-01 đã hoàn tất theo quyết định được ghi trong checkpoint. Công việc hiện hành theo "+plan["next_task"]+" và baseline do APPROVALS.md chọn."
if tasks[1]["status"]=="REVIEW_READY":current_state="PB-GAP-01 đã duyệt C29/PB07-B02 và DONE. PB-GAP-02 đã REVIEW_READY, chờ quyết định cho delta Custom; PB07-CUSTOM-B01/C20 vẫn active. Task 03 chưa bắt đầu."
elif tasks[0]["status"]=="IN_PROGRESS":current_state="Đang thực hiện PB-GAP-01 trong draft. Active baseline và các task còn lại giữ phạm vi riêng."
active_task=next(t for t in tasks if t['id']==plan['next_task'])
if active_task['status']=='REVIEW_READY':current_state=str(sum(t['status']=='DONE' for t in tasks))+" task thiết kế đã duyệt/DONE. "+active_task['id']+" đã REVIEW_READY chờ duyệt delta; active baseline theo APPROVALS.md, task sau chưa bắt đầu."
elif active_task['status']=='IN_PROGRESS':current_state=str(sum(t['status']=='DONE' for t in tasks))+" task thiết kế đã duyệt/DONE. "+active_task['id']+" đang thực hiện; active baseline theo APPROVALS.md. GAP07 đã chốt C37/PB01-B03; không còn dependency07 chờ duyệt."
elif active_task['status']=='PLANNED':current_state=str(sum(t['status']=='DONE' for t in tasks))+" task thiết kế đã duyệt/DONE. "+active_task['id']+" là draft kế tiếp theo kế hoạch, chưa bắt đầu; active baseline theo APPROVALS.md. GAP10 đã chốt C38/PB12-B02."
lines=[
"# Kế hoạch task bổ sung sau rà soát manual","",
"> Dành cho phiên thực hiện: dùng superpowers:executing-plans để làm tuần tự theo task. Các task viết sản phẩm phải có implementation plan cụ thể từ PB-GAP-24 trước khi sửa source app. Không tự chia agent hoặc mở rộng scope đã để sau.","",
"**Ngày lập/cập nhật:** "+plan["date"]+" · Asia/Saigon. Đầu vào là audit ngày 09/11/2026.","",
"**Mục tiêu:** bổ sung các khoảng thiếu đã xác định, ưu tiên hoàn thiện Numerical/air bending, rồi mở rộng các nhánh manual theo cấu hình được chọn.","",
"**Cách tổ chức:** 42 task có thứ tự, dependency, đầu ra và điều kiện hoàn tất. Thiết kế bổ sung đi trong draft, sau đó nghiên cứu/kiểm chứng bộ tính, chọn HMI và triển khai ứng dụng. Các extension giữ backlog riêng.","",
"**Công cụ hiện có:** Markdown/JSON, HTML/CSS/JavaScript offline, Python cho hồ sơ và Playwright cho kiểm bản mẫu. Hãng/model/runtime HMI và framework sản phẩm chưa chọn, task 24 phải quyết định trước khi lập đường dẫn source/build/test sản phẩm.","",
"**Trạng thái:** "+current_state+" Task 29–40 đang để sau, task 42 thuộc giai đoạn hardware riêng.","",
"[Báo cáo audit và so ảnh](drafts/v0.1/APPROVED_MANUAL_AUDIT.html) · [Dữ liệu task](MANUAL_GAP_TASKS.json) · [Sổ baseline active](APPROVALS.md) · [Checkpoint](PROJECT_STATUS.md)","",
"## Phạm vi và cách thực hiện","",
"- Kế thừa mọi quyết định C12–C34 còn hiệu lực. Chỉ trình duyệt các delta mới, không hỏi lại rule đã chốt chỉ vì chưa có engine hoặc storage.",
"- Giữ Numerical, Y hoặc Y1/Y2, X/R/Z1/Z2, VI/EN, mm và air bending là cấu hình đầu. Viewport 1280 × 800 là khung review tạm, không phải model panel đã mua.",
"- Góc–độ sâu và bù thật là yêu cầu bản đầu. Lực/crowning, bend allowance và flange-X có phạm vi riêng, chỉ thành dependency cứng khi có căn cứ và quyết định tương ứng.",
"- Số thứ tự là hàng đợi mặc định. Dependency là điều kiện bắt buộc, không ép task nghiên cứu 19–23 chờ toàn bộ các trang Service nếu đầu vào cần thiết đã đủ. Ghi lại thay đổi thứ tự trong checkpoint khi gặp nguồn/dữ liệu còn thiếu.",
"- Hoàn thiện và kiểm một dossier cụ thể trước khi trình phần mới cần duyệt. User approval cho từng scope được ghi ngay khi có, không phải đợi task 18 mới được freeze.",
"- Khi được duyệt thay đổi, tạo baseline kế tiếp, giữ package trước bất biến, cập nhật APPROVALS.md và chạy build_drafts_index.py. Draft delta đang trình được theo dõi bằng draft_reviews trong cùng sổ, active approvals chỉ đổi sau user approval thật.",
"- Danh sách này quản lý công việc. Danh sách UI đang trình duyệt duy nhất vẫn là docs/drafts/INDEX.html, không coi 42 task là 42 trang UI đang chờ duyệt.",
"- Không dùng nguồn controller đã bị AGENTS.md loại trừ, không mua/chọn thiết bị từ screenshot và không phát lệnh hardware trong các task hồ sơ/offline.","",
"## Hàng đợi tổng thể","",
"| Đợt | Task | Kết quả |","| --- | --- | --- |"]
for p in plan["phases"]:lines.append("| "+p["id"]+" | "+p["range"]+" | "+p["title"]+" |")
lines+=["","| Thứ tự | Task | Loại | Sau task | Trạng thái |","| --- | --- | --- | --- | --- |"]
for t in tasks:
    deps=" · ".join(tasklink(x) for x in t["depends_on"]) or "Bắt đầu"
    lines.append("| "+str(t["order"])+" | "+cell(titlelink(t))+" | "+kinds[t["kind"]]+" | "+deps+" | "+status_labels[t["status"]]+" |")
lines+=["","## Quy tắc hoàn tất chung","",
"Task thiết kế có hai mốc riêng. REVIEW_READY là hồ sơ/bản mẫu đã đủ để xem. DONE chỉ dùng khi scope bổ sung đã có quyết định tương ứng và việc đóng gói cần thiết đã hoàn tất. Task nghiên cứu có thể hoàn tất báo cáo mà chưa xác minh mô hình, khi đó gap tính toán vẫn mở. Task triển khai/kiểm chứng chỉ hoàn tất khi có kết quả chạy thực tế đúng phạm vi.","",
"- [ ] Xác minh lại registry và hash bằng python docs/tools/verify_approvals.py trước khi lấy baseline.",
"- [ ] Mở ảnh full-page liên quan và ảnh native thực sự, ghi PDF vật lý, printed label, SHA và vùng che/mờ. Không suy hành vi từ icon không đủ nguồn.",
"- [ ] Giữ ID function cũ, ghi delta cho từng thao tác, dữ liệu/đơn vị/source, caller/return, precondition, commit/cancel, lỗi và dependency.",
"- [ ] Với UI bổ sung, có bản thao tác VI/EN, các profile liên quan và so ảnh manual ↔ UI đặt ở vị trí dễ thấy. Nguồn thiếu ảnh được đánh dấu, không dựng ảnh giả làm OEM.",
"- [ ] Kiểm input/dirty/revision/reference/caller, nhánh hủy/lỗi và scope từng nút. Kiểm layout/link/ảnh tương ứng thay đổi. Không viết test hình thức lặp lại implementation.",
"- [ ] Kiểm guard authoring cũ trước khi sửa companion đã chốt. Làm delta trong draft hiện hành, không chạy script lịch sử để ghi lại approved hoặc refresh hash.",
"- [ ] Sau thay đổi, kiểm approved và registry bất biến trước khi có user approval mới, cập nhật checkpoint, lưu bằng chứng và task kế tiếp.","",
"## Chi tiết từng task",""]
for t in tasks:
    lines+=['<a id="'+t["id"].lower()+'"></a>',"","### "+t["id"]+" — "+t["title"],"",
        "**Đợt:** "+t["phase"]+" · **Loại:** "+kinds[t["kind"]]+" · **Trạng thái:** "+status_labels[t["status"]]+".","",
        "**Phụ thuộc:** "+(" · ".join(tasklink(x) for x in t["depends_on"]) or "Không có task trước, đọc registry và audit hiện hành")+".","",
        "**Phạm vi:** "+t["scope"],""]
    if t["condition"]:lines+=["**Điều kiện mở:** "+t["condition"],""]
    lines+=["**Thực hiện:**",""]
    for a in t["actions"]:lines.append("- [ ] "+a)
    lines+=["","**Đầu ra / file sẽ sửa hoặc tạo:**",""]
    for output in t["deliverables"]:
        if output.startswith("docs/"):
            state="Sửa" if (ROOT/output).is_file() else "Dùng thư mục" if (ROOT/output).is_dir() else "Tạo"
            lines.append("- "+state+" "+bt+output+bt+".")
        else:lines.append("- "+output+".")
    lines+=["","**Điều kiện hoàn tất phần việc:**",""]
    for a in t["acceptance"]:lines.append("- [ ] "+a)
    lines+=["","**Đối chiếu:** "+", ".join(t["gap_ids"])+" · "+
        " · ".join("["+g+"](ui-reference/screens/"+g+".md)" for g in t["source_group_ids"])+".","",
        "**Trang manual liên quan:** "+pdf_links(t["pdf_pages"])+".",""]
lines+=["## Ma trận gap → task","","| Gap audit | Task xử lý |","| --- | --- |"]
for g in audit["gaps"]:
    mapped=[t["id"] for t in tasks if g["id"] in t["gap_ids"]]
    lines.append("| "+g["id"]+" — "+cell(g["title"])+" | "+" · ".join(tasklink(x) for x in mapped)+" |")
lines+=["","## Kiểm đủ 30 nhóm manual","","| Nhóm nguồn | Task liên quan |","| --- | --- |"]
for g in audit["source_groups"]:
    mapped=[t["id"] for t in tasks if g["id"] in t["source_group_ids"]]
    lines.append("| ["+g["id"]+"](ui-reference/screens/"+g["id"]+".md) — "+cell(g["title"])+" | "+" · ".join(tasklink(x) for x in mapped)+" |")
lines+=["","## Baseline đầu vào được registry chọn khi cập nhật kế hoạch","",
"Đây là snapshot tham chiếu, không là registry thay thế. Mỗi lần bắt đầu task phải đọc APPROVALS.md để giải quyết thay đổi có thể xảy ra sau kế hoạch.","",
"| ID | Baseline | Mục function |","| --- | --- | --- |"]
for e in registry["screens"]:
    if not e.get("baseline"):
        assert e["layout"]!="APPROVED" and e["functions"]!="APPROVED", "Approved entry requires baseline"
        continue
    manifest=DOCS/e["baseline"]
    assert hashlib.sha256(manifest.read_bytes()).hexdigest().upper()==e["manifest_sha256"]
    active=json.loads(manifest.read_text(encoding="utf-8"))
    assert e["baseline_id"]==active["baseline_id"]
    specpath=str(Path(e["baseline"]).parent/"SPEC.md").replace("\\","/")
    lines.append("| "+e["id"]+" | ["+e["baseline_id"]+"]("+specpath+") | "+str(len(active["functions"]))+" |")
lines+=["","## Đọc tiếp cho từng nhóm","",
"- [Yêu cầu bộ tính](CALCULATION_REQUIREMENTS.md), [K01–K06](drafts/v0.1/CALC_RESEARCH_PLAN.md), [ca tham chiếu 3 mm](AIR_BENDING_3MM_REFERENCE.md).",
"- [Hợp đồng data/calc](drafts/v0.1/DATA_AND_CALC_CONTRACT.md), [tiêu chí HMI](drafts/v0.1/HMI_CRITERIA.md), [60 ca nghiệm thu ban đầu](drafts/v0.1/ACCEPTANCE.md).",
"- [Brief hiện hành cho task tiếp theo](NEXT_TASK_BRIEF.md), [quy tắc vị trí](PROJECT_LOCATION.md).","",
"## Kết luận mốc và điều kiện chuyển giai đoạn","",
"1. Task 01–18 hoàn thiện thiết kế Numerical và các trang dịch vụ được chọn. Các scope được chốt riêng theo từng dossier.",
"2. Task 19–23 chứng minh bộ tính trong miền được hỗ trợ, dữ liệu đo/nguồn còn thiếu được ghi cụ thể. Không yêu cầu chạy máy để hoàn tất tài liệu nghiên cứu.",
"3. Task 24–28 tạo nền tảng và ứng dụng tích hợp, nghiệm thu offline, khảo sát interface controller riêng. Chỉ cập nhật kết quả test khi đã chạy.",
"4. Task 29–40 chỉ mở theo yêu cầu/capability. Task 41 rà lại độ phủ sau mỗi mốc, task 42 chuẩn bị procedure hardware cho ủy quyền riêng.","",
"Trạng thái dossier, user approval và kết quả sản phẩm được ghi riêng. REVIEW_READY chưa là DONE hoặc triển khai đã được nghiệm thu. Không đặt ngày hoàn thành hoặc phần trăm OEM khi chưa có dữ liệu ước lượng và kết quả thực thi.",""]
output=ROOT/plan["plan_file"]
output.write_text("\n".join(lines),encoding="utf-8")
print(json.dumps(dict(status="PASS",tasks=len(tasks),gaps=len(known_gaps),source_groups=len(known_groups),
    baseline_entries=sum(bool(e.get("baseline")) for e in registry["screens"]),statuses=dict(Counter(t["status"] for t in tasks)),plan=output.relative_to(ROOT).as_posix()),ensure_ascii=False))

