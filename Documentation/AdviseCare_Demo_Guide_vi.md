# AdviseCare — Hướng dẫn demo giao diện (Frontend) từ đầu đến cuối

> Mục đích: giúp bạn **demo lướt qua toàn bộ chức năng** của app trên giao diện web.
> Mỗi bước ghi rõ: **ai đăng nhập → vào đâu → nhập gì vào ô nào → kết quả mong đợi**.
>
> Nguồn: đã đối chiếu với giao diện thật (chạy tại máy, chỉ đọc), mã nguồn frontend/backend và hai file tài liệu workflow trong thư mục `Documentation`.
> Các chỗ **chưa chạy thử thật** được ghi chú rõ ở mục "Lưu ý & rủi ro khi demo" (mục 10).

---

## Mục lục

1. [Chuẩn bị trước khi demo](#1-chuẩn-bị-trước-khi-demo)
2. [Sáu luồng chính & thứ tự demo](#2-sáu-luồng-chính--thứ-tự-demo)
3. [Phần A — Quản trị viên (Admin): dựng dữ liệu nền](#3-phần-a--quản-trị-viên-admin-dựng-dữ-liệu-nền)
4. [Phần B — Cán bộ bảo vệ dữ liệu (Steward): thiết lập quy tắc truy cập](#4-phần-b--cán-bộ-bảo-vệ-dữ-liệu-steward-thiết-lập-quy-tắc-truy-cập)
5. [Phần C — Luồng chính WF3–WF4: Sinh viên xin hỗ trợ → Trưởng chương trình ghép → Cố vấn xử lý](#5-phần-c--luồng-chính-wf3wf4)
6. [Phần D — Các tình huống mở rộng](#6-phần-d--các-tình-huống-mở-rộng)
7. [Phần E — Quyền riêng tư của sinh viên](#7-phần-e--quyền-riêng-tư-của-sinh-viên)
8. [Phần F — Steward giám sát](#8-phần-f--steward-giám-sát)
9. [Phần G/H — Báo cáo của Trưởng chương trình, Thông báo & Cài đặt](#9-phần-gh--báo-cáo-thông-báo--cài-đặt)
10. [Lưu ý & rủi ro khi demo](#10-lưu-ý--rủi-ro-khi-demo)
11. [Phụ lục: bảng GUID, dữ liệu mẫu, từ điển trạng thái](#11-phụ-lục)

---

## 1. Chuẩn bị trước khi demo

### 1.1. Khởi động hệ thống

| Thành phần    | Lệnh                                                                                                           | Địa chỉ                                      |
| ------------- | -------------------------------------------------------------------------------------------------------------- | -------------------------------------------- |
| Database      | Có sẵn `AdviseCareDB` trong SQL Server (nếu cần dựng lại: chạy `Documentation\AdviseCare_Database_Script.sql`) | —                                            |
| API (.NET)    | Trong thư mục `AdviseCare_API\AdviseCare.API`: `dotnet run --launch-profile https`                             | https://localhost:7286 (Swagger: `/swagger`) |
| Web (Next.js) | Trong thư mục `AdviseCare_Webapp\advise-care`: `pnpm dev:local-api`                                            | http://localhost:3000                        |

Mở trình duyệt: **http://localhost:3000/vi/sign-in** (đuôi `/vi` = giao diện tiếng Việt, đổi thành `/en` để xem tiếng Anh).

> Trang đăng nhập **không có nút "Đăng nhập bằng Google"** (chưa cấu hình `NEXT_PUBLIC_GOOGLE_CLIENT_ID`). Hãy đăng nhập bằng email + mật khẩu như bên dưới.

### 1.2. Tài khoản demo (mật khẩu chung: `123456`)

| Vai trò                             | Email đăng nhập                  | Sau khi đăng nhập vào trang |
| ----------------------------------- | -------------------------------- | --------------------------- |
| Quản trị viên hệ thống              | `admin@gmail.com` (hoặc `admin`) | `/vi/admin/m01`             |
| Cán bộ bảo vệ dữ liệu (Steward)     | `steward@gmail.com`              | trang Steward               |
| Cố vấn học tập                      | `academicadvisor@gmail.com`      | `/vi/advisor/caseload`      |
| Cố vấn wellbeing                    | `wellbeingadvisor@gmail.com`     | `/vi/advisor/caseload`      |
| Cán bộ công tác sinh viên (Welfare) | `welfareofficer@gmail.com`       | `/vi/welfare/referrals`     |
| Sinh viên (SE180001)                | `student@gmail.com`              | `/vi/me/profile`            |
| Trưởng chương trình                 | `programmehead@gmail.com`        | `/vi/head`                  |

> **Mẹo demo hai vai trò cùng lúc:** mở thêm **một cửa sổ ẩn danh** (hoặc profile trình duyệt thứ hai) — cửa sổ 1 là Sinh viên, cửa sổ 2 là Cố vấn/Trưởng chương trình. Không cần đăng xuất qua lại. Muốn đăng xuất: bấm **"Đăng xuất"** ở góc trên.

### 1.3. File mẫu để import (thư mục [`AdviseCare_Mock_Data`](./AdviseCare_Mock_Data))

Thư mục `demo-samples` cũ đã được thay bằng `AdviseCare_Mock_Data` (09/11/2026). Kết quả mong đợi chi tiết của từng file nằm trong [`AdviseCare_Mock_Data_Guide.txt`](./AdviseCare_Mock_Data/AdviseCare_Mock_Data_Guide.txt).

| File | Dùng ở đâu | Kết quả mong đợi |
| ---- | ---------- | ---------------- |
| [`account_import.xlsx`](./AdviseCare_Mock_Data/account_import.xlsx) (hoặc `.csv`) | Admin → "Tài khoản" → "Nhập từ Excel" | 2 tài khoản sinh viên Google thật của nhóm (`ngophanthanhcong123456@gmail.com`, `t3nt3nyulie@gmail.com`). **Lần đầu bị từ chối** vì ô `academicStatus` dòng 3 là `eenrolled` → sửa thành `enrolled` rồi nhập lại → tạo 2 tài khoản |
| [`mock_data_sum2026.xlsx`](./AdviseCare_Mock_Data/mock_data_sum2026.xlsx) (hoặc `.csv`) | Admin → "Nhập dữ liệu sinh viên" | 56 dòng Summer 2026 cho 2 sinh viên trên. **Lần đầu bị từ chối** vì `Financial difficulty` của Công là `no` → sửa thành `false` → nhập 56 dòng |
| [`mock_data_fall2026.xlsx`](./AdviseCare_Mock_Data/mock_data_fall2026.xlsx) (hoặc `.csv`) | cùng chỗ trên | 48 dòng Fall 2026 (mỗi sinh viên thiếu 4 mục để thấy "thiếu dữ liệu"). **Lần đầu bị từ chối** vì GPA của Công là `4,6` → sửa thành `4.6` → nhập 48 dòng; cả hai sinh viên đều trượt 2 môn kỳ Fall 2026 (Công: PRN212 3.8, SWP391 4.2; Thành: DBI202 4.5, CSD201 4.1) nên cả hai bị cờ hỗ trợ sớm (điểm danh thấp, GPA thấp, trượt 2 môn); riêng Thành thêm cờ nợ học phí |
| [`Transcripts/`](./AdviseCare_Mock_Data/Transcripts) (5 file PDF) | Admin → "Nhập kết quả học tập" | Bảng điểm (`Transcript_…`) và file điểm danh (`Attendance_…`) của 2 sinh viên trên, cùng điểm môn và tỉ lệ điểm danh như 2 file trên. Tải cả 5 file cùng lúc: **`Transcript_SE182739_invalid.pdf` bị lỗi** (DBI202 ghi `45`) nên cả đợt không nhập được → gỡ file đó → nhập 4 file → 16 giá trị |

> Dữ liệu mẫu trong script SQL (các tài khoản giả, các ca, đồng ý...) vẫn giữ nguyên để hệ thống trông như thật; các file import chỉ dùng 2 tài khoản Google thật để demo liên kết và đăng nhập. Cột `Subject` (mã môn, ví dụ `PRN212`) chỉ điền cho các mục theo môn: Attendance rate, Absent slots, Late submissions, Subject mark.

### 1.4. Đặt lại dữ liệu (nếu demo bị "bẩn")

Tài khoản `student@gmail.com` hiện **đã có dữ liệu thử** (2 yêu cầu: "Accommodation" – Đã liên hệ, "Money" – Đã ghép cố vấn, và một số đồng ý). Có 2 cách:

- **Không reset:** cứ tạo yêu cầu mới từ `student@gmail.com` — vẫn demo bình thường.
- **Reset sạch:** chạy lại `Documentation\AdviseCare_Database_Script.sql` (xóa toàn bộ bảng, tạo lại, nạp dữ liệu mẫu). Lưu ý: sau khi reset, sinh viên **chưa có giá trị dữ liệu nào** → phải làm lại bước import ở Phần A.5.

---

## 2. Sáu luồng chính & thứ tự demo

### 2.1. Sáu luồng chính (chính thức từ 03/12/2026, giống `AdviseCare_Workflow_List.txt` WF1–WF6)

> Dữ liệu vào (WF1) → hệ thống và nhân viên phát hiện sinh viên cần giúp (WF2) → sinh viên xin hỗ trợ và tự chọn dữ liệu chia sẻ (WF3) → ca được ghép và tư vấn trong phạm vi đồng ý (WF4) → sinh viên dùng quyền riêng tư (WF5) → AI hỗ trợ ca đơn giản và Trưởng chương trình báo cáo (WF6).

Chuẩn bị (không thuộc luồng chính): Admin dựng danh mục (EX11, mục A.3, A.4, A.6) và Steward thiết lập dữ liệu, mục đích, chính sách (EX26, Phần B).

| Luồng | Ai | Làm gì | Mục |
| --- | --- | --- | --- |
| WF1 | Admin | Import tài khoản (sửa ô lỗi rồi import), gửi email liên kết, import dữ liệu Hè + Thu 2026 (sửa ô lỗi), tuỳ chọn: bảng điểm PDF; sau import hệ thống chạy kiểm tra cờ | A.1, A.5, A.5b |
| WF2 | Trưởng CT, Cố vấn | "Sinh viên cần hỗ trợ": cố vấn xin nhận cờ của Thành, Trưởng CT duyệt → ca mở cho cố vấn; Trưởng CT "Mở ca" trực tiếp trên cờ của Công; cố vấn tự "Mở ca cho sinh viên" (outreach) | D.1 + tab "Sinh viên cần hỗ trợ" |
| WF3 | Sinh viên | Gửi yêu cầu hỗ trợ học tập, chia sẻ Attendance rate + Subject mark kèm ghi chú; xem "Dữ liệu riêng tư" theo kỳ | C.1 |
| WF4 | Trưởng CT, Cố vấn, Sinh viên | Đặt mức nghiêm trọng, ghép cố vấn; cố vấn chỉ thấy dữ liệu được chia sẻ (có ghi log), nhắn tin với "Gợi ý trả lời" bằng AI, chuyển "Đã liên hệ", hẹn gặp (chấp nhận → "Đang theo dõi"), ghi chú, đóng ca | C.2, C.3 |
| WF5 | Sinh viên, Steward | "Lịch sử xem", rút đồng ý một thuộc tính, cố vấn thấy "không được chia sẻ", Steward thực hiện xoá mật mã | E, F |
| WF6 | Trưởng CT, Sinh viên | Kiểm tra 11 điều kiện AI, giao ca cho AI, sinh viên hỏi, "Gặp người thật" → ca về hàng chờ; xuất báo cáo Excel | G |

Vòng đời một ca hỗ trợ:

```
Sinh viên ── gửi yêu cầu (+ chọn dữ liệu chia sẻ) ──► [Chờ ghép]
Trưởng CT ── ghép cố vấn / duyệt xin nhận / mở ca từ cờ ─► [Đã ghép]   (cố vấn tự mở ca: vào thẳng [Đã ghép])
Cố vấn ── liên hệ SV ────────────────────────────► [Đã liên hệ]
Hai bên ── chấp nhận lịch hẹn ───────────────────► [Đang theo dõi]
Cố vấn ── đóng ca ───────────────────────────────► [Đã đóng]   (có thể "Mở lại")
          └─ nhánh: chuyển tuyến sang Welfare (EX25) ─► [Đã chuyển tuyến] ─ Welfare xử lý xong ─► quay về cố vấn
```

### 2.2. Thứ tự demo

**Bản Review 3 (~18 phút):** chạy WF1 → WF6 theo bảng trên (kịch bản bấm từng bước nằm trong kịch bản thuyết trình chi tiết).

**Bản đầy đủ (30+ phút):** sáu luồng chính + Phần D (yêu cầu đồng ý, chuyển tuyến Welfare EX25, đổi cố vấn, chuyển cấp, truy cập khẩn cấp) + Phần F (giám sát) + "cỗ máy thời gian" và yêu cầu sửa dữ liệu.

---

## 3. Phần A — Quản trị viên (Admin): dựng dữ liệu nền

Đăng nhập `admin@gmail.com`. Menu bên trái (nhóm "Quản trị hệ thống"):
**Tài khoản và vai trò · Danh mục học thuật · Nhập dữ liệu sinh viên · Nhập kết quả học tập · Danh mục hỗ trợ · Lịch sử hoạt động · Thông báo · Cài đặt tài khoản · Phân vai trò · Phiên đăng nhập · Chuyên môn cố vấn.**

### A.1. Tài khoản (`/vi/admin/m01` — "Tài khoản và vai trò")

Trang hiện có 69 tài khoản (thêm 2 tài khoản demo sau khi nhập `account_import`), các cột: Họ và tên / Email / Tên đăng nhập / Vai trò / Trạng thái / Trạng thái liên kết; có bộ lọc.

**Cách 1 — Nhập hàng loạt từ Excel/CSV:** bấm **"Nhập từ Excel"** → chọn [`account_import.xlsx`](./AdviseCare_Mock_Data/account_import.xlsx).

File gồm 7 cột: `email, fullName, userName, facultyCode, role, studentCode, academicStatus`.

- Dòng **sinh viên** điền thêm mã sinh viên và trạng thái học tập (ví dụ `ngophanthanhcong123456@gmail.com | Ngô Phan Thành Công | ngophanthanhcong123456 | SE | Student | SE180099 | enrolled`; để trống `academicStatus` nghĩa là `enrolled`).
- Dòng **nhân sự** chỉ điền 5 cột đầu (không có mã sinh viên); mỗi tài khoản chỉ có đúng **một** vai trò.
- Chỉ cần **1 dòng lỗi thì không tạo gì cả**, lỗi được báo theo từng dòng → chính file này minh họa: dòng 3 có `academicStatus` là `eenrolled`; sửa ô đó trong bảng xem trước rồi nhập lại.

**Cách 2 — Tạo từng tài khoản:** bấm **"Tạo"**, điền:

| Ô                  | Ví dụ                 | Ghi chú                                    |
| ------------------ | --------------------- | ------------------------------------------ |
| Email\*            | `sv.demo@example.com` |                                            |
| Họ và tên\*        | `Nguyễn Văn Demo`     |                                            |
| Tên đăng nhập\*    | `sv_demo`             |                                            |
| Khoa               | `SE`                  | chọn trong danh sách                       |
| Tên vai trò\*      | `Student`             | mỗi vai trò một dòng                       |
| Mã sinh viên       | `SE189999`            | **chỉ khi là Student**                     |
| Trạng thái học tập | `enrolled`            | enrolled / onLeave / withdrawn / graduated |

> Quy tắc: tài khoản sinh viên **bắt buộc** có mã sinh viên + trạng thái học tập; tài khoản nhân sự thì **không được** có mã sinh viên.

**Thao tác trên từng dòng:** Gửi liên kết tài khoản (email hiệu lực 7 ngày — trạng thái chuyển _chưa liên kết → đã gửi email → đã liên kết_), Đổi vai trò, Kích hoạt / Tắt hoạt động, **Cấm tài khoản** (chặn đăng nhập, kết thúc mọi phiên) / Gỡ cấm.

### A.2. Phân công vai trò (`/vi/admin/m06` — "Phân vai trò")

Trả lời câu hỏi "một người có thể có nhiều vai trò không?" — **không**: mỗi tài khoản có đúng **một** vai trò (69 dòng cho 69 tài khoản). Bảng vẫn là quan hệ nhiều–nhiều để sau này mở rộng; người cần 2 vai trò sẽ có 2 tài khoản (ví dụ `aa.khoavd` là cố vấn học tập và `ph.khoavd` là Programme Head của SE). Cột: _Mã tài khoản / Tài khoản / Mã vai trò_.

Bấm **"Thêm vai trò"**:

- **Tài khoản**: gõ tên hoặc email để tìm.
- **Vai trò**: chọn một trong 7 vai trò.
- **Mã sinh viên / Trạng thái học tập**: **chỉ hiện khi vai trò là Student** (vì chỉ sinh viên mới có hồ sơ sinh viên).
- Chỉ dùng được cho tài khoản **chưa có vai trò**; tài khoản đã có vai trò sẽ báo lỗi 409 — hãy **đổi vai trò** thay vì thêm.

> 💡 Mẹo: ở bảng này có **biểu tượng copy** cạnh "Mã tài khoản" → dùng để lấy GUID khi cần điền vào các form chưa có ô chọn (xem mục 10).

### A.3. Danh mục học thuật (`/vi/admin/m02`)

4 tab, mỗi tab có nút **"Tạo"**:

| Tab          | Các ô                                        | Ví dụ                                              |
| ------------ | -------------------------------------------- | -------------------------------------------------- |
| Khoa         | Mã khoa, Tên khoa                            | `AI` / `Artificial Intelligence`                   |
| Chương trình | Mã, Tên, Khoa                                | `AIE` / `AI Engineering` / chọn khoa               |
| Học kỳ       | Tên, Ngày bắt đầu, Ngày kết thúc, Trạng thái | `Winter 2027`, 2027-01-01 → 2027-04-30, `upcoming` |
| Môn học      | Khoa, Mã môn, Tên môn                        | `SE` / `PRN999` / `Demo Subject`                   |

Dữ liệu có sẵn: khoa SE, BA, SA; học kỳ Spring 2026 (đã qua), Summer 2026 (đã qua), **Fall 2026 (hiện tại)**, Spring 2027 (sắp tới).

### A.4. Phân công môn học cho cố vấn (`/vi/admin/m08` — "Chuyên môn cố vấn")

Gán **cố vấn ↔ môn học** để hệ thống **gợi ý đúng cố vấn** khi Trưởng CT ghép. Chọn **Cố vấn** (gõ tên để tìm) + **Môn học** → Lưu.

### A.5. Nhập dữ liệu sinh viên (`/vi/admin/m03`) — ⭐ BƯỚC QUAN TRỌNG

> **Tại sao quan trọng:** sinh viên **không thể tự gõ** GPA, thu nhập… vào app. Dữ liệu này chỉ vào hệ thống qua file import của Admin. Nếu **không import**, ở bước sau cố vấn sẽ chỉ thấy "có tồn tại nhưng không có giá trị".

Thao tác (file `.xlsx` hoặc `.csv`):

1. Bấm chọn file → [`mock_data_fall2026.xlsx`](./AdviseCare_Mock_Data/mock_data_fall2026.xlsx) (nhập [`mock_data_sum2026.xlsx`](./AdviseCare_Mock_Data/mock_data_sum2026.xlsx) trước theo cùng cách) → **"Xem trước"** (chỉ hiện tiêu đề + vài dòng mẫu, **chưa ghi gì**).
2. **Ghép cột** (6 ô dropdown):

   | Ô                       | Chọn                                                                 |
   | ----------------------- | -------------------------------------------------------------------- |
   | Cột định danh sinh viên | `Student` _(chấp nhận email, tên đăng nhập hoặc mã sinh viên)_       |
   | Mục dữ liệu             | `Data attribute`                                                     |
   | Cột giá trị             | `Value`                                                              |
   | Học kỳ                  | `Term`                                                               |
   | Có hiệu lực từ          | `Valid from`                                                         |
   | Cột môn học             | `Subject` _(chỉ cần cho dữ liệu theo môn)_                           |

3. Bấm **"Kiểm tra dữ liệu"** (chạy thử) → lần đầu báo **1 lỗi**: GPA của Công là `4,6` (dấu phẩy không phải số). Sửa thành `4.6` trong bảng xem trước rồi kiểm tra lại → **48 dòng hợp lệ**.
4. Bấm **"Nhập dữ liệu"** (chỉ bấm được sau khi kiểm tra thành công).
5. Cuộn xuống **"Sổ dữ liệu sinh viên"** → thấy 48 giá trị vừa nhập và các dòng "thiếu" của những mục bị bỏ trống.

Khi còn lỗi, nút "Nhập dữ liệu" vẫn bị khóa: chỉ cần một ô sai là không có dòng nào được nhập.

> Nhập lại cùng một file chỉ **thêm dòng mới**, không ghi đè/cập nhật dòng cũ.

### A.5b. Nhập kết quả học tập từ bảng điểm PDF (`/vi/admin/m09`)

Cách thứ hai để có **Subject mark** và **Attendance rate** theo từng môn: tải bảng điểm PDF (mỗi file một sinh viên). File bảng điểm (cột Grade) → Subject mark; file điểm danh cùng bố cục (cột Attendance) → Attendance rate.

1. Kéo thả cả 5 file trong [`Transcripts/`](./AdviseCare_Mock_Data/Transcripts) → **"Đọc và kiểm tra"**. Mỗi file được đọc và kiểm tra riêng (mã sinh viên, kỳ học và mã môn phải có sẵn trong AdviseCare, điểm 0–10, điểm danh 0–100). Dòng SWE201 (chưa học) được bỏ qua kèm cảnh báo.
2. `Transcript_SE182739_invalid.pdf` báo lỗi *"Row 3 (DBI202): grade 45 is not between 0 and 10."* → nút **Nhập** bị khóa (tất cả hoặc không). Bấm **"Gỡ"** ở file đó.
3. Bấm **"Nhập 4 file"** → 16 giá trị được ghi vào dữ liệu sinh viên (mã hóa, mỗi môn một dòng). Nếu đã nhập 2 file Excel ở A.5, cả 16 giá trị là bản mới thay cho giá trị hiện tại (giá trị cũ vẫn còn trong lịch sử).
4. Đăng nhập bằng tài khoản Google của Công hoặc Thành → tab **"Dữ liệu riêng tư"** → thẻ **"Kết quả học tập"** hiện điểm và điểm danh theo môn, theo kỳ.

### A.6. Danh mục hỗ trợ (`/vi/admin/m04`)

Gồm 2 phần: **Danh mục hỗ trợ** (8 mục: Academic warning, Course content question, Exam preparation, Study plan, Thesis topic _(đã lưu trữ)_, Accommodation, Money, Stress and balance) và **Thuộc tính dữ liệu** (26 mục; 4 mục ghi theo môn).

Bấm **"Tạo"** ở _Danh mục hỗ trợ_:

| Ô                 | Ví dụ                                            |
| ----------------- | ------------------------------------------------ |
| Tên danh mục\*    | `Career guidance`                                |
| Mô tả             | `Định hướng nghề nghiệp`                         |
| Loại hỗ trợ\*     | `academic` (Học tập) hoặc `wellbeing` (Đời sống) |
| Mục đích đồng ý\* | chọn trong danh sách (ví dụ _Academic advising_) |

> ⚠️ **Không demo "Thuộc tính dữ liệu → Tạo" bằng tài khoản Admin** — API trả **403** vì quyền tạo thuộc tính chỉ dành cho Steward (chi tiết mục 10). Hãy dùng 25 thuộc tính có sẵn.

### A.7. Các trang theo dõi

- **Lịch sử hoạt động** (`m05`, ~1.200 bản ghi): nhật ký mọi hành động trong hệ thống.
- **Phiên đăng nhập** (`m07`, ~150 bản ghi): các phiên đang/đã đăng nhập.

---

## 4. Phần B — Cán bộ bảo vệ dữ liệu (Steward): thiết lập quy tắc truy cập

Đăng nhập `steward@gmail.com`. Menu: **Mục đích đồng ý · Chính sách truy cập · Nhật ký truy cập và xử lý · Hàng đợi xóa dữ liệu · Duyệt truy cập khẩn cấp · Thuộc tính dữ liệu · Lịch sử đồng ý · Trạng thái khóa mã hóa.**

**Ý tưởng cốt lõi:** _Mục đích đồng ý_ (vì sao cần dữ liệu) ↔ _Thuộc tính dữ liệu_ (dữ liệu nào) ↔ _Chính sách truy cập_ (vai trò nào được xem theo mục đích nào).

Dữ liệu seed đã có sẵn **5 mục đích** và **8 chính sách**, ví dụ:

- _Academic advising_ → Cố vấn học tập
- _Wellbeing support_ → Cố vấn wellbeing
- _Financial support_ → Cố vấn wellbeing và Cán bộ công tác sinh viên

Nếu muốn demo việc **tạo mới** (thứ tự đúng: mục đích → gắn thuộc tính → kích hoạt → chính sách → kích hoạt → kiểm tra):

| Bước | Trang                                            | Thao tác & ví dụ                                                                                                                                                          |
| ---- | ------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| B.1  | Mục đích đồng ý → **Tạo**                        | Tên mục đích\*: `Career support`; Mô tả\*: `Hỗ trợ định hướng nghề nghiệp`. Mục đích mới ở trạng thái **chưa hoạt động**.                                                 |
| B.2  | Cùng trang, mục _purposeAttributes_ → **Tạo**    | Chọn **Mục đích đồng ý** = `Career support`, rồi chọn **Mục đích dữ liệu** (thuộc tính) = `GPA` _(danh sách chỉ hiện sau khi chọn mục đích)_                              |
| B.3  | Mục đích → dòng `Career support` → **Kích hoạt** | Cũng có Vô hiệu, Lưu trữ                                                                                                                                                  |
| B.4  | Chính sách truy cập → **Tạo**                    | Vai trò = `Academic Advisor`, Mục đích = `Career support` (tạo ra bản **nháp**)                                                                                           |
| B.5  | Chính sách → **Kích hoạt**                       | Cũng có **Thu hồi**                                                                                                                                                       |
| B.6  | Chính sách → **Kiểm tra**                        | Chọn một sinh viên → hệ thống trả từng thuộc tính: `allowed` (được xem) / `allowedOnceActive` / `notShared` (sinh viên chưa chia sẻ). Bước này **không ghi log truy cập** |

> ⚠️ Trang **"Thuộc tính dữ liệu"** của Steward hiện chỉ có danh sách (25 mục), **không có nút "Tạo"** dù API cho phép Steward tạo. Vì vậy khi demo hãy dùng thuộc tính có sẵn.

---

## 5. Phần C — Luồng chính WF3–WF4

> Đây là phần nên demo kỹ nhất. Điều kiện: đã làm **A.5** (import dữ liệu sinh viên).

API cần đọc
StudentDataController
CorrectionRequestsController
ExternalReferralOverdueService

Đoạn code cần đọc
StudentDataService.CreateAsync
CorrectionRequestService
InterventionService
ExternalReferralService
EscalationService

Lý thuyết của bài
AesGcmDataEncryptor.cs
AttributeKeyService.cs
EncryptionSettings.cs, Program.cs (lines ~95–101)
ErasureRequestService.cs (line ~159)
StudentDataService.cs (encrypts on import, decrypts on read) and CorrectionRequestService.cs (encrypts the current and proposed values)
Studentdata.cs; mapping, default sysutcdatetime() and the time index in AdviseCareContext.cs (lines ~1439–1496)
CreateAsync in StudentDataService.cs
ApproveAsync in CorrectionRequestService.cs
BuildSnapshotAsync (line ~426) in StudentDataService, behind GET students/{id}/as-of and /compare

### C.1. Sinh viên gửi yêu cầu hỗ trợ

Đăng nhập `student@gmail.com` → menu **"Gửi yêu cầu hỗ trợ"** (`/vi/me/support-request`). Form gồm 4 bước:

| Bước                   | Ô                                                                            | Điền gì (ví dụ học tập)                                                                                                 |
| ---------------------- | ---------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------- |
| **1. Loại hỗ trợ**     | Học tập / Đời sống                                                           | Chọn **Học tập**                                                                                                        |
| **2. Danh mục**        | Danh mục + Môn học (tùy chọn)                                                | Danh mục: `Course content question`; Môn học: `PRN212`                                                                  |
| **3. Chia sẻ dữ liệu** | Tick các thuộc tính cho phép cố vấn xem                                      | Tick **GPA** và **Attendance rate**. **Mỗi ô tick sẽ sinh ra một ô ghi chú riêng** (để sinh viên giải thích số liệu đó) |
| **4. Lý do**           | "Hãy cho cố vấn biết chuyện gì đang xảy ra" (tối đa 4000 ký tự, tự lưu nháp) | `I don't understand dependency injection in PRN212 and failed the progress test. I need help before the final exam.`    |

Ghi chú theo từng mục tick (gợi ý):

- _GPA_: `GPA học kỳ này giảm còn 6.8 vì trượt bài kiểm tra tiến độ.`
- _Attendance rate_: `Tôi nghỉ nhiều buổi vì đi làm thêm, tỉ lệ đi học khoảng 72%.`

Bấm **"Gửi yêu cầu"** → xuất hiện **hộp thoại "Mọi thứ đã đúng chưa?"** tóm tắt lại loại hỗ trợ, danh mục, dữ liệu sẽ chia sẻ và nội dung. Chọn **"Quay lại chỉnh sửa"** hoặc **"Gửi yêu cầu"** để xác nhận.

> Vì sao có hộp thoại xác nhận: sau khi gửi, **sinh viên không thể sửa hay hủy** yêu cầu (backend chưa có chức năng này).
>
> Những thuộc tính đã tick sẽ **tự tạo đồng ý chia sẻ** khi gửi — không tick gì thì cố vấn **không** xem được dữ liệu nào.

**Kịch bản "Đời sống" (để demo chuyển tuyến ở D.3):** chọn _Đời sống_ → danh mục `Money` → tick **Financial difficulty** → lý do: `My family can no longer pay my tuition this term and I may have to drop out.`

Sau khi gửi, vào **"Yêu cầu"** (`/vi/me/cases`) → mở ca vừa tạo: thấy thanh tiến độ **Chờ ghép → Đã ghép → Đã liên hệ → Đang theo dõi → Đã đóng**, khung **"Nội dung bạn đã gửi"**, bảng **"Lịch sử"**.

### C.2. Trưởng chương trình ghép cố vấn

Đăng nhập `programmehead@gmail.com` → **"Hàng đợi ghép cố vấn"** (`/vi/head/matching`).

1. Cột trái là danh sách **"Chờ ghép cố vấn"**, mỗi dòng ghi mức ưu tiên, danh mục, mã sinh viên, thời gian chờ ("Quá hạn · N ngày"). Chọn dòng có mã **SE180001** (yêu cầu vừa gửi). Hàng đợi còn ~6 yêu cầu mẫu của sinh viên khác.
2. Cột phải hiện **nội dung sinh viên viết** và **"Cố vấn được gợi ý"**. Thứ tự gợi ý: _đang cố vấn cho sinh viên này → chuyên môn đúng môn → cùng khoa → ít ca đang mở nhất_; mỗi người có nhãn lý do ("Specialised in PRN212", "Same faculty as the student", "3 open case(s)").
3. Bấm **"Ghép"** cạnh cố vấn muốn chọn → hộp thoại: có thể nhập **lý do (không bắt buộc)** → xác nhận.
   - Để đăng nhập tiếp bằng tài khoản có sẵn, chọn cố vấn có tên **"Academic Advisor"** (= `academicadvisor@gmail.com`) cho yêu cầu học tập; yêu cầu "Đời sống" chọn **"Wellbeing Advisor"** (= `wellbeingadvisor@gmail.com`).
4. Trạng thái ca chuyển **Chờ ghép → Đã ghép**; cố vấn và sinh viên được thông báo.

### C.3. Cố vấn xử lý ca

Đăng nhập `academicadvisor@gmail.com` → **"Danh sách phụ trách"** (`/vi/advisor/caseload`) → mở ca của SE180001 (`/vi/advisor/cases/{id}`).

**(a) Xem dữ liệu sinh viên đã chia sẻ** — khung **"Dữ liệu sinh viên chia sẻ với bạn"** (trong "Thao tác khác"):

- GPA = 6.8, Attendance rate = 72 (kèm ghi chú nguồn) → vì sinh viên **đã tick**.
- Các thuộc tính khác hiển thị **"có tồn tại nhưng không chia sẻ"** (không lộ giá trị).
- ⚠️ **Mỗi giá trị hiển thị đều bị ghi vào nhật ký truy cập** (để sinh viên thấy ở bước C.4).

**(b) Chuyển giai đoạn** — khung **"Chuyển giai đoạn"**:

| Thao tác   | Chọn                                | Ô "Điều đã diễn ra" (bắt buộc)                                                   |
| ---------- | ----------------------------------- | -------------------------------------------------------------------------------- |
| Đã liên hệ | `Đã liên hệ`                        | `Đã gọi điện cho sinh viên, hẹn gặp 14h thứ Năm tại phòng cố vấn.`               |
| Theo dõi   | `Đang theo dõi`                     | `Sinh viên đã đi học đều 2 tuần; tiếp tục theo dõi điểm bài kiểm tra tiếp theo.` |
| Đóng ca    | `Đã đóng` _(có hộp thoại xác nhận)_ | `Sinh viên đã vượt qua bài kiểm tra tiến độ, không cần hỗ trợ thêm.`             |

Ca đã đóng sẽ có nút **"Mở lại"**.

**(c) Ghi chú ca** — khung **"Ghi chú case"** (chỉ nhân sự thấy, **sinh viên không thấy**): **"Thêm ghi chú"** → nhập nội dung → **"Lưu nháp"** → khi chắc chắn bấm **"Chốt"** (sau khi chốt **không sửa được**).

**(d) Lịch sử giai đoạn:** bảng ghi lại mỗi lần chuyển (ai, lúc nào, lý do).

**(e) Mức ưu tiên:** đổi trong "Thao tác khác".

### C.4. Sinh viên theo dõi

Quay lại `student@gmail.com`:

- **"Yêu cầu" → mở ca:** thanh tiến độ đã nhảy theo từng giai đoạn; bảng **"Lịch sử"** có các dòng mới; thấy khung **"Cố vấn của bạn"**.
- **"Lịch sử xem"** (`/vi/me/access-history`): thấy **cố vấn nào đã xem dữ liệu nào, lúc nào, vì mục đích gì**. Lọc theo ngày / vai trò. Bấm **"Đánh dấu"** (flag) nếu thấy truy cập đáng ngờ — Steward sẽ xem xét (Phần F).

> Hạn chế đã biết (nên nói trước khi giảng viên hỏi): sinh viên **không được thông báo** khi ca chuyển _Đã liên hệ/Đang theo dõi_; giai đoạn _Đang theo dõi_ **không có ngày hẹn hay nhắc nhở**; sinh viên **không có nút "xác nhận đã giải quyết"** hay "yêu cầu mở lại".

---

## 6. Phần D — Các tình huống mở rộng

### D.1. Cố vấn chủ động mở ca cho sinh viên (outreach)

Cố vấn (`academicadvisor@gmail.com`) → **"Danh sách phụ trách"** → nút **"Mở case cho sinh viên"** → form 4 bước:

1. **Tìm sinh viên** (gõ tên hoặc mã): `SE180001`.
2. **Danh mục**: ví dụ `Study plan`.
3. **Môn học** (tùy chọn): `SWP391`.
4. **Lý do**: `Điểm danh giảm còn 72% và GPA 6.8 học kỳ này. Muốn cùng em lập kế hoạch học cho SWP391.`

Bấm **"Mở case"** → ca được tạo **ở trạng thái "Đã ghép" luôn** (bỏ qua hàng đợi) và **sinh viên nhận thông báo**.

### D.2. Cố vấn xin sinh viên cấp thêm quyền xem dữ liệu ("Yêu cầu đồng ý")

Cố vấn học tập hoặc wellbeing → menu **"Yêu cầu đồng ý"** → **"Tạo"**:

| Ô                            | Ví dụ                                                                                                           |
| ---------------------------- | --------------------------------------------------------------------------------------------------------------- |
| Mục đích đồng ý              | `Academic advising`                                                                                             |
| Thuộc tính dữ liệu           | chọn các thuộc tính (danh sách phụ thuộc vào mục đích đã chọn), ví dụ `Attendance rate`, `Accommodation status` |
| Sinh viên                    | `SE180001`                                                                                                      |
| Lý do hiển thị cho sinh viên | `Để cố vấn hiểu hoàn cảnh học tập và nơi ở của em.`                                                             |

Sau đó sinh viên vào **"Yêu cầu dữ liệu"** (`/vi/me/consent/requests`) → chọn **"Đồng ý chia sẻ"** hoặc **"Từ chối yêu cầu"**. Nếu từ chối, cố vấn vẫn chỉ thấy "có tồn tại nhưng không chia sẻ". Yêu cầu còn **đang chờ** có thể được cố vấn **cập nhật / rút lại**.

### D.3. Chuyển tuyến sang Welfare (vấn đề tài chính)

> Kịch bản: yêu cầu "Money" đã được ghép cho `wellbeingadvisor@gmail.com`.

**1) Cố vấn wellbeing** → mở ca → "Thao tác khác" → **"Chuyển tuyến cho người khác"**:

| Ô                       | Điền                                                                                                  |
| ----------------------- | ----------------------------------------------------------------------------------------------------- |
| ID tài khoản người nhận | **GUID của Welfare:** `0CAA0436-8CFC-5AB5-B05E-025D8C0280C5` _(form này chưa có ô chọn — xem mục 10)_ |
| Lý do                   | `Gia đình sinh viên gặp khó khăn học phí, cần phương án vay/hỗ trợ tài chính.`                        |
| Mức ưu tiên             | `Cao`                                                                                                 |

Bấm **"Gửi chuyển tuyến"** → ca sang giai đoạn **"Đã chuyển tuyến"**.

**2) Cán bộ Welfare** (`welfareofficer@gmail.com`) → **"Yêu cầu được chuyển đến"** (`/vi/welfare/referrals`):

- **"Chấp nhận"**; hoặc **"Đổi mức ưu tiên"**; hoặc **"Trả lại"** (kèm lý do); hoặc **"Chuyển lên Trưởng chương trình"** (xem D.5).

**3) Tạo can thiệp** — menu **"Xử lý công tác sinh viên"** (`/vi/welfare/cases`) → **"Tạo"**:

| Ô                | Ví dụ                                                                      |
| ---------------- | -------------------------------------------------------------------------- |
| Mã ca hỗ trợ\*   | dán **ID ca** (lấy ở danh sách, bấm biểu tượng copy cạnh ID)               |
| Loại can thiệp\* | `Thỏa thuận khoản vay` / `Hỗ trợ tài chính` / `Thủ tục ngân hàng` / `Khác` |
| Ngày can thiệp\* | ngày hôm nay                                                               |
| Ghi chú          | `Hẹn tư vấn gói hỗ trợ học phí.`                                           |
| Trạng thái\*     | `Đã lên lịch` hoặc `Đang thực hiện`                                        |

Trên dòng đã tạo: **Cập nhật** (có thêm ô _Kết quả_), **Đóng** (**bắt buộc** nhập _Kết quả_, ví dụ `Đã được giảm 30% học phí`). **Khi Welfare đóng can thiệp, ca quay lại cho cố vấn** để tiếp tục.

**4) Giới thiệu ra ngoài** — menu **"Giới thiệu ra ngoài"** → **"Tạo"**:

| Ô                   | Ví dụ                                        |
| ------------------- | -------------------------------------------- |
| Mã ca hỗ trợ\*      | dán ID ca                                    |
| Dịch vụ bên ngoài\* | chọn 1 trong **6 dịch vụ có sẵn**            |
| Lý do\*             | `Cần tư vấn tâm lý chuyên sâu ngoài trường.` |
| Hạn theo dõi        | một ngày trong tương lai                     |

Dòng có thể **Cập nhật** (Hạn theo dõi / Kết quả theo dõi / Trạng thái) hoặc **Đóng**. Cờ **quá hạn** do tác vụ nền kiểm tra tự động.

> ⚠️ Nút **"Tạo"** ở trang _Dịch vụ bên ngoài_ của Welfare trả **403** — đừng demo, hãy dùng 6 dịch vụ sẵn có (mục 10).

### D.4. Cố vấn xin đổi cố vấn khác

Cố vấn → ca → "Thao tác khác" → **"Đề nghị đổi cố vấn"**:

| Ô                           | Điền                                                           |
| --------------------------- | -------------------------------------------------------------- |
| ID tài khoản cố vấn đề xuất | ví dụ **Đỗ Thanh Mai**: `E7101E7D-9CD9-553E-B5D9-2F0C7DC19032` |
| Lý do                       | `Sinh viên thuộc khoa BA, cố vấn Mai phù hợp hơn.`             |

Bấm **"Gửi đề nghị"**. Trưởng CT vào **"Yêu cầu đổi cố vấn"** (`/vi/head/assignment-changes`) → **"Chấp thuận"** (ghi chú tùy chọn) hoặc **"Từ chối"** (**bắt buộc** nhập lý do).

Ngoài ra Trưởng CT có thể chủ động **"Phân công lại"** ở **"Tất cả case"** (`/vi/head/cases`).

### D.5. Chuyển cấp lên Trưởng chương trình (escalation)

Welfare → "Yêu cầu được chuyển đến" → **"Chuyển lên Trưởng chương trình"**:

| Ô                                | Điền                                                        |
| -------------------------------- | ----------------------------------------------------------- |
| ID tài khoản Trưởng chương trình | `3978D886-B5A9-5108-89A0-5DD87AA154B4`                      |
| Lý do                            | `Cần quyết định miễn giảm học phí vượt thẩm quyền Welfare.` |

Trưởng CT → **"Yêu cầu chuyển cấp"** (`/vi/head/escalations`) → **"Phản hồi"** (**bắt buộc** nhập nội dung phản hồi).

### D.6. Truy cập khẩn cấp (break-glass)

Cố vấn cần xem dữ liệu **mà sinh viên chưa cho phép** trong tình huống khẩn:

1. Cố vấn → **"Truy cập khẩn cấp"** → **"Tạo"** → chọn **Sinh viên**, nhập **"Lý do yêu cầu"** (`Sinh viên có dấu hiệu khủng hoảng, cần xem thông tin liên quan gấp.`).
2. **Steward** → **"Duyệt truy cập khẩn cấp"** → **"Chấp thuận"** (chọn _Thời điểm hết hạn truy cập_) hoặc **"Từ chối"** (nhập _Lý do từ chối_).
3. Truy cập khẩn cấp **tự hết hạn** và được ghi log.

---

## 7. Phần E — Quyền riêng tư của sinh viên

Đăng nhập `student@gmail.com`.

| Trang                                           | Làm gì                                                                                                                                                                                                                      |
| ----------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Đồng ý** (`/vi/me/consent`)                   | Danh sách ~26 dòng (mục đích × thuộc tính). Mở một dòng → **"Đồng ý chia sẻ"** (có thể đặt **"Ngày hết hạn đồng ý (không bắt buộc)"**). Dòng đã đồng ý có nút **"Rút"** để thu hồi — cố vấn lập tức không còn thấy giá trị. |
| **Yêu cầu dữ liệu** (`/vi/me/consent/requests`) | Các yêu cầu từ cố vấn (xem D.2) → **Đồng ý chia sẻ / Từ chối yêu cầu**                                                                                                                                                      |
| **Lịch sử xem** (`/vi/me/access-history`)       | Ai đã xem dữ liệu của mình; lọc theo ngày/vai trò; **"Đánh dấu"** để báo nghi vấn                                                                                                                                           |
| **Hồ sơ** (`/vi/me/profile`)                    | Thông tin cá nhân, dữ liệu học tập đã import                                                                                                                                                                                |
| **Yêu cầu đính chính** (`/vi/me/corrections`)   | Xem bên dưới                                                                                                                                                                                                                |
| **Xuất dữ liệu của tôi**                        | **"Tải xuống"** file JSON chứa toàn bộ dữ liệu cá nhân (quyền "data portability")                                                                                                                                           |

**Yêu cầu đính chính dữ liệu** — bấm **"Tạo"**:

| Ô                      | Ví dụ                                                           |
| ---------------------- | --------------------------------------------------------------- |
| Giá trị cần điều chỉnh | chọn trong danh sách các giá trị đã import, ví dụ `GPA = 6.3`   |
| Mục đích đồng ý\*      | mục đích có chứa thuộc tính đó, ví dụ `Academic advising`        |
| Giải thích\*           | `GPA của tôi sau khi phúc khảo là 7.2, hệ thống chưa cập nhật.` |
| Giá trị đề xuất\*      | `7.2`                                                           |

Sinh viên có thể **"Rút"** yêu cầu khi chưa được xử lý.

Gửi yêu cầu đồng thời là **đồng ý chia sẻ đúng thuộc tính đó** theo mục đích đã chọn; **không cần mở ca** (QC-214).

**Cố vấn xử lý đính chính:** mọi cố vấn có vai trò được chính sách truy cập của mục đích đó cho phép (ví dụ mọi Academic Advisor với `Academic advising`) đều thấy yêu cầu trong menu **"Đính chính"** (tách riêng khỏi danh sách ca) → **"Chấp thuận"** hoặc **"Từ chối"**, mỗi lựa chọn **bắt buộc** nhập _Ghi chú quyết định_. Người quyết định đầu tiên được ghi lại; người sau sẽ nhận lỗi 409.

---

## 8. Phần F — Steward giám sát

Đăng nhập `steward@gmail.com`:

| Trang                         | Dùng để demo                                                                                                                                                                                |
| ----------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Lịch sử đồng ý**            | Toàn bộ lịch sử cấp/rút đồng ý của sinh viên (~600 dòng) + các yêu cầu đã nhận                                                                                                              |
| **Nhật ký truy cập và xử lý** | Mỗi lần ai xem dữ liệu gì. Có bộ lọc. **"Đánh dấu"** để gắn cờ; **"Xem xét"** → chọn `Đã xác nhận hợp lệ` hoặc `Đã xác nhận sự cố`; **"Tải xuống"** để xuất hồ sơ xử lý (phục vụ kiểm toán) |
| **Hàng đợi xóa dữ liệu**      | Yêu cầu xóa; **"Thực hiện xóa"** (sau khi xóa, khóa mã hóa của thuộc tính bị hủy — không khôi phục được)                                                                                    |
| **Duyệt truy cập khẩn cấp**   | Xem D.6                                                                                                                                                                                     |
| **Trạng thái khóa mã hóa**    | Tình trạng khóa của từng thuộc tính; **"Mã hóa lại khóa"** (rewrap)                                                                                                                         |

> Đừng bấm "Thực hiện xóa" khi demo trên dữ liệu bạn còn cần — thao tác này **không hoàn tác được**.

---

## 9. Phần G/H — Báo cáo, Thông báo & Cài đặt

### G. Trưởng chương trình

- **"Khối lượng cố vấn"** (`/vi/head/advisor-workload`): chọn **Từ\*** / **Đến\*** (ngày) → xem số ca mỗi cố vấn.
- **"Báo cáo ca hỗ trợ"** (`/vi/head/reports`): chọn **Từ\*** / **Đến\*** → xem thống kê, có thể **xuất Excel hoặc PDF**.
- **"Tất cả case"**: lọc, **"Phân công lại"**.

### H. Chung cho mọi vai trò

- **Thông báo** (`/vi/notifications`): đánh dấu đã đọc, đánh dấu tất cả, xóa, xóa tất cả đã đọc. Chuông thông báo hiện ở thanh trên.
- **Cài đặt** (`/vi/settings`): bật/tắt thông báo qua email / trong app, đổi **ngôn ngữ**, đổi mật khẩu, ảnh đại diện.

---

## 10. Lưu ý & rủi ro khi demo

### 10.1. Bốn điểm "lệch" giữa giao diện và backend (nên tránh hoặc dùng cách vòng)

| #   | Hiện tượng                                                                                                                                                              | Cách xử lý khi demo                                                                                                               |
| --- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| 1   | Form **"Chuyển tuyến cho người khác"** và **"Đề nghị đổi cố vấn"** (trang ca của cố vấn) **vẫn bắt gõ GUID** ("ID tài khoản người nhận", "ID tài khoản cố vấn đề xuất") | Dán GUID từ [Phụ lục 11.1](#111-guid-các-tài-khoản-mẫu), hoặc copy ở Admin → "Phân vai trò" (biểu tượng copy cạnh "Mã tài khoản") |
| 2   | Các form của **Welfare** vẫn gõ ID: "Mã ca hỗ trợ" (Can thiệp, Giới thiệu ra ngoài), "ID tài khoản Trưởng chương trình" (Chuyển cấp)                                    | Copy ID ca ở danh sách (biểu tượng copy); GUID Trưởng CT ở Phụ lục                                                                |
| 3   | Admin → "Danh mục hỗ trợ" → **Thuộc tính dữ liệu → Tạo** trả **403** (API chỉ cho **Steward**), còn trang của Steward lại **không có nút Tạo**                          | Dùng 25 thuộc tính có sẵn; không demo tạo thuộc tính                                                                              |
| 4   | Welfare → **Dịch vụ bên ngoài → Tạo** trả **403** (API chỉ cho **System Administrator**), mà Admin lại **không có trang** dịch vụ bên ngoài                             | Chỉ chọn trong 6 dịch vụ có sẵn                                                                                                   |

### 10.2. Các hạn chế khác

- Sinh viên **không sửa/hủy** được yêu cầu sau khi gửi.
- Không có thông báo cho sinh viên khi ca chuyển _Đã liên hệ / Đang theo dõi_; _Đang theo dõi_ không có ngày hẹn/nhắc việc.
- Sinh viên không thể xác nhận "đã giải quyết" hoặc xin mở lại ca.
- Giới hạn 4000 ký tự của lý do chỉ có ở **frontend**.
- Tài khoản tạo bằng Excel/biểu mẫu có trạng thái **"chưa liên kết"** và **không có mật khẩu** → chưa đăng nhập được (cần email liên kết). Vì vậy demo đăng nhập chỉ dùng **7 tài khoản có sẵn**.
- Trang đầu của Welfare (`/welfare/referrals`) và "Chuyển cấp trên" có thể **trống** nếu chưa có ca nào được chuyển tuyến — hãy làm D.3 trước.
- Không có nút đăng nhập Google.

### 10.3. Khi gặp sự cố

| Triệu chứng                                         | Nguyên nhân & cách xử lý                                                                                  |
| --------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| Cố vấn mở ca nhưng **không thấy giá trị GPA**       | Chưa import dữ liệu (làm A.5) hoặc sinh viên chưa tick chia sẻ                                            |
| Trưởng CT không thấy yêu cầu mới trong hàng đợi     | Bấm **"Làm mới"**; tìm theo mã **SE180001** (hàng đợi có sẵn ~6 yêu cầu mẫu)                              |
| Không thấy "Academic Advisor" trong danh sách gợi ý | Chọn một cố vấn khác để ghép; muốn dùng tài khoản demo thì sau đó dùng "Phân công lại" ở `/vi/head/cases` |
| Lỗi 403 ở một nút                                   | Xem 10.1 (#3, #4) hoặc bạn đang đăng nhập sai vai trò                                                     |
| Trang trắng / lỗi mạng                              | Kiểm tra API đang chạy ở https://localhost:7286 và đã chấp nhận chứng chỉ HTTPS dev                       |
| Dữ liệu demo rối                                    | Reset DB (mục 1.4)                                                                                        |

---

## 11. Phụ lục

### 11.1. GUID các tài khoản mẫu

| Tài khoản                      | Vai trò                   | accountId                              |
| ------------------------------ | ------------------------- | -------------------------------------- |
| `admin@gmail.com`              | Quản trị viên hệ thống    | `D2AA2929-437D-50E2-A61D-40EA2B09010E` |
| `steward@gmail.com`            | Cán bộ bảo vệ dữ liệu     | `4FA71983-548F-5C26-BEFE-0E089DF4956F` |
| `academicadvisor@gmail.com`    | Cố vấn học tập            | `16C05C9C-133D-5FAC-B287-37C15764B71E` |
| `wellbeingadvisor@gmail.com`   | Cố vấn wellbeing          | `B6944BEC-089A-5878-9C34-EED3583DAABF` |
| `welfareofficer@gmail.com`     | Cán bộ công tác sinh viên | `0CAA0436-8CFC-5AB5-B05E-025D8C0280C5` |
| `student@gmail.com` (SE180001) | Sinh viên                 | `6341514A-BC92-5729-9218-7DA322CDCD4E` |
| `programmehead@gmail.com`      | Trưởng chương trình       | `3978D886-B5A9-5108-89A0-5DD87AA154B4` |

Cố vấn mẫu khác (dùng làm "cố vấn đề xuất" ở D.4):

| Tên             | Email                   | accountId                              |
| --------------- | ----------------------- | -------------------------------------- |
| Đỗ Thanh Mai    | `aa.maidt@example.com`  | `E7101E7D-9CD9-553E-B5D9-2F0C7DC19032` |
| Phạm Thanh Hùng | `aa.hungpt@example.com` | `F9552B17-90D1-5795-BB26-0875EE5BD496` |
| Nguyễn Thị Lan  | `aa.lannt@example.com`  | `A6E940DF-7FE9-551A-A267-C50775E7BA4E` |

> Các tài khoản mock này dùng mật khẩu khác (không có trong tài liệu) nên **không dùng để đăng nhập demo**; chỉ dùng GUID để "ghép/đề xuất".

### 11.2. Từ điển trạng thái ca hỗ trợ

| Giai đoạn (stage) | Hiển thị        | Ai chuyển được                                                |
| ----------------- | --------------- | ------------------------------------------------------------- |
| `pending`         | Chờ ghép        | (tự động khi sinh viên gửi)                                   |
| `assigned`        | Đã ghép         | Trưởng CT (ghép) / Cố vấn (outreach) / Welfare đóng can thiệp |
| `contacted`       | Đã liên hệ      | Cố vấn                                                        |
| `referred`        | Đã chuyển tuyến | Cố vấn (chuyển tuyến)                                         |
| `followUp`        | Đang theo dõi   | Cố vấn                                                        |
| `closed`          | Đã đóng         | Cố vấn (có thể "Mở lại")                                      |

Trạng thái tổng: `open` / `closed` / `reopened`. API chuyển giai đoạn của cố vấn **chỉ nhận** `contacted` / `followUp` / `closed`.

### 11.3. Dữ liệu tham chiếu có sẵn

- **Danh mục hỗ trợ (8):** Academic warning, Course content question, Exam preparation, Study plan, Thesis topic (đã lưu trữ), Accommodation, Money, Stress and balance.
- **Thuộc tính dữ liệu (25):** ví dụ GPA, Attendance rate, Accommodation status, Family income bracket, Financial difficulty… (kiểu: số / phân loại / đúng-sai; 23 đang hoạt động, 2 đã lưu trữ).
- **Mục đích đồng ý (5), Chính sách (8), Dịch vụ bên ngoài (6).**
- **Khoa:** SE, BA, SA. **Học kỳ hiện tại:** Fall 2026.

### 11.4. Bảng "nên điền gì" nhanh cho các ô hay gặp

| Ô                                     | Gợi ý điền                                                    |
| ------------------------------------- | ------------------------------------------------------------- |
| Lý do gửi yêu cầu                     | Một-hai câu mô tả vấn đề (tiếng Anh hoặc tiếng Việt đều được) |
| Điều đã diễn ra (chuyển giai đoạn)    | Việc cố vấn đã làm: gọi điện, họp, nhắc nhở…                  |
| Lý do đổi/chuyển tuyến                | Vì sao cố vấn hiện tại không phù hợp / vấn đề vượt thẩm quyền |
| Giải thích đính chính                 | Dữ liệu hiện tại sai ở đâu và có chứng cứ gì                  |
| Kết quả (đóng can thiệp / giới thiệu) | Kết quả cuối: được hỗ trợ gì, còn gì tồn đọng                 |

---

_Tài liệu này dựa trên bản dev hiện tại của dự án; nếu giao diện/backend thay đổi, hãy đối chiếu lại các nhãn nút và đường dẫn trước khi demo._
