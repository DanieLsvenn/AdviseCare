# Demo WF2 — Hệ thống phát hiện sinh viên cần hỗ trợ, con người mở hồ sơ

WF2  The system spots who needs help, and a person opens the case
     Programme Head: Students in need (flags; never the value)
     -> an advisor asks to take a student on -> the Programme Head approves (case opened for that advisor)
        or opens a case directly from a flag, or dismisses the flag with a reason
     -> an advisor can also open a case on their own ("Open a case for a student")
     -> the student is notified -> continue at WF4 step 3

Thời lượng demo: 4–5 phút. Giao diện tiếng Anh (đường dẫn /en). Nhãn nút ghi đúng như trên màn hình.
Đối chiếu với code ngày 05/12/2026 (commit 09c00b1); chưa bấm thử trên giao diện thật -> tập 1 lượt trước buổi bảo vệ.

=====================================================================
PHẦN 0. AI ĐĂNG NHẬP, Ở ĐÂU, LÀM GÌ (đọc trước)
=====================================================================

Mật khẩu chung của các tài khoản dưới đây: 123456. Đăng nhập tại http://localhost:3000/en/sign-in

0.1. Các tài khoản dùng trong WF2
  | Vai trò                 | Email đăng nhập             | Dùng ở             | Trang đầu sau đăng nhập |
  | System Administrator    | admin@gmail.com             | Chuẩn bị (1.4)     | /en/admin/m01           |
  | Programme Head          | programmehead@gmail.com     | Kiểm tra 1.5, Bước 1, 3, 4, 5 | /en/head      |
  | Academic Advisor        | academicadvisor@gmail.com   | Bước 2, 6          | /en/advisor/caseload    |
  | Student (Thành, tuỳ chọn)| t3nt3nyulie@gmail.com (Google) | Bước 7         | /en/me/profile          |
  Không dùng: steward, wellbeingadvisor, welfareofficer, student@gmail.com.
  Đỗ Thanh Mai (aa.maidt@example.com) KHÔNG đăng nhập, chỉ được chọn trong ô "Advisor" ở bước 4.

0.2. Bảng thao tác theo bước
  | Bước | Cửa sổ | Tài khoản                 | Trang (menu trái -> đường dẫn)                         | Việc chính                          |
  | 1.4  | A      | admin@gmail.com           | Accounts & roles -> /en/admin/m01                      | Import account_import               |
  | 1.4  | A      | admin@gmail.com           | Student data import -> /en/admin/m03                   | Import Summer rồi Fall 2026          |
  | 1.5  | A      | programmehead@gmail.com   | Students in need -> /en/head/students-in-need          | Thấy 4 cờ của Thành                 |
  | 1    | A      | programmehead@gmail.com   | Students in need                                       | Run check now, giải thích cờ        |
  | 2    | B      | academicadvisor@gmail.com | Students in need -> /en/advisor/students-in-need       | Ask to take on (Very low GPA)       |
  | 3    | A      | programmehead@gmail.com   | Students in need -> nút Requests                       | Approve                             |
  | 4    | A      | programmehead@gmail.com   | Students in need -> Open case                          | Mở hồ sơ Low attendance cho Đỗ Thanh Mai |
  | 5    | A      | programmehead@gmail.com   | Students in need -> Dismiss                            | Bỏ qua Two or more failed subjects  |
  | 6    | B      | academicadvisor@gmail.com | My cases -> Open a case for a student (/en/advisor/outreach) | Mở hồ sơ cho Công            |
  | 7    | C      | Thành (Google)            | Chuông thông báo, My requests                          | Thấy thông báo (tuỳ chọn)           |

0.3. Setup trình duyệt trước khi lên trình bày (làm sau khi xong Phần 1)
  1. Cửa sổ A (trình duyệt thường):
     - Nếu đang đăng nhập admin sau khi import: bấm "Sign out" (góc trên), đăng nhập lại programmehead@gmail.com.
     - Mở menu "Students in need", "Show" = "Open". Để sẵn ở trang này.
  2. Cửa sổ B (cửa sổ ẩn danh Ctrl+Shift+N, để không dùng chung phiên với A):
     - Đăng nhập academicadvisor@gmail.com.
     - Tab 1: "Students in need" -> tab "Flagged students". Để sẵn ở đây cho bước 2.
     - (Tuỳ chọn) Tab 2: "My cases" để bước 6 bấm nhanh.
  3. Cửa sổ C (tuỳ chọn, trình duyệt khác hoặc profile khác): đăng nhập Thành bằng Google, để ở trang đầu.
  4. Xếp A và B cạnh nhau (Win + mũi tên trái/phải) để hội đồng thấy hai vai trò cùng lúc.
  5. Phóng to 110–125% (Ctrl + dấu cộng) ở cả hai cửa sổ.

=====================================================================
PHẦN 1. CHUẨN BỊ
=====================================================================

1.1. Khởi động
  | Thành phần | Lệnh                                                                   | Địa chỉ                 |
  | Database   | AdviseCareDB trong SQL Server                                          | —                       |
  | API        | AdviseCare_API\AdviseCare.API: dotnet run --launch-profile https       | https://localhost:7286  |
  | Web        | AdviseCare_Webapp\advise-care: pnpm dev:local-api                      | http://localhost:3000   |
  Mở http://localhost:3000/en/sign-in (đã chấp nhận chứng chỉ HTTPS dev của API).

1.2. Quan trọng: mỗi cờ chỉ xử lý được MỘT lần
  Cờ đã duyệt / mở hồ sơ / bỏ qua sẽ không bị gắn lại cho cùng sinh viên, quy tắc, kỳ, môn.
  Vì vậy MỖI LẦN tập hoặc trước buổi thật đều phải làm lại từ 1.3.

1.3. Reset dữ liệu
  - Trong SSMS mở và chạy Documentation\AdviseCare_Database_Script.sql
    (xoá toàn bộ bảng, tạo lại, nạp tài khoản mẫu, 6 quy tắc chỉ báo; chưa có cờ nào).
  - Không chạy AdviseCare_Mock_Data_Full.sql nếu định import file ở 1.4
    (file đó đã chứa sẵn dữ liệu import; import lại sẽ bị trùng).
  - Sau khi reset, khởi động lại API.

1.4. Dữ liệu cần import (nếu buổi thật demo WF1 ngay trước WF2 thì WF1 làm bước này, bỏ qua)
  Thư mục: Documentation\AdviseCare_Mock_Data\ (dùng bản .xlsx hoặc .csv đều được)

  | Thứ tự | File                    | Trang (admin)        | Số dòng | Lỗi cố ý cần sửa                          |
  | 1      | account_import.xlsx     | Accounts & roles     | 2       | dòng của Thành: academicStatus "eenrolled" -> enrolled |
  | 2      | mock_data_sum2026.xlsx  | Student data import  | 56      | Công, Financial difficulty "no" -> false   |
  | 3      | mock_data_fall2026.xlsx | Student data import  | 48      | Công, GPA "7,2" -> 7.2                     |
  Phải đúng thứ tự: tài khoản có trước thì dữ liệu mới gắn được vào sinh viên;
  Summer trước Fall để Fall là giá trị mới nhất.

  Hai sinh viên được tạo:
  | Họ tên               | Email                              | Mã SV    |
  | Ngô Phan Thành Công  | ngophanthanhcong123456@gmail.com   | SE180099 |
  | Nguyễn Như Thành     | t3nt3nyulie@gmail.com              | SE182739 |

  >>> CỬA SỔ A — đăng nhập admin@gmail.com / 123456 (System Administrator). Toàn bộ (1)(2)(3) dưới đây làm bằng tài khoản này.

  (1) Tài khoản
    - Menu trái "Accounts & roles" (/en/admin/m01), khối "Import accounts from a file".
    - Chọn file account_import.xlsx -> "Preview file".
    - "Check rows" -> báo "1 row needs fixing before importing."; ô academicStatus "eenrolled" bị đánh dấu.
      (Có thể tick "Only rows with problems (1)" để chỉ xem dòng lỗi.)
    - Bấm vào ô đó, sửa thành enrolled -> "Check again" -> "Every row is ready to import."
    - "Import 2 rows" -> xác nhận "Import 2 rows?" -> "2 accounts created."
    - Hai tài khoản ở trạng thái "Not linked" (chưa đăng nhập được, không ảnh hưởng WF2).

  (2) Dữ liệu Summer 2026
    - Menu trái "Student data import" (/en/admin/m03).
    - Chọn mock_data_sum2026.xlsx -> "Preview file".
    - "Column mapping": các cột tự ghép (Student, Data attribute, Value, Term, Valid from, Subject);
      phải thấy "Every required field has a column." Nếu chưa, chọn ở cột "Maps to".
    - "Check rows" -> 1 dòng lỗi: Financial difficulty của Công là "no" -> sửa thành false -> "Check again".
    - "Import 56 rows" -> xác nhận -> "56 values imported; … missing-value rows added …".
    - Summer không sinh cờ nào (giá trị của 2 bạn đều chưa vượt ngưỡng).

  (3) Dữ liệu Fall 2026
    - Cùng trang, chọn mock_data_fall2026.xlsx -> "Preview file" -> kiểm tra mapping như trên.
    - "Check rows" -> 1 dòng lỗi: GPA của Công là "7,2" (dấu phẩy) -> sửa thành 7.2 -> "Check again".
    - "Import 48 rows" -> xác nhận.
    - Ngay sau import, server tự kiểm tra chỉ báo -> Thành có 4 cờ, Programme Head nhận thông báo.

  Vì sao Thành bị 4 cờ (6 quy tắc mẫu có sẵn trong DB, 5 đang Active):
  | Quy tắc (rule)              | Điều kiện       | Giá trị Fall của Thành | Severity | Priority | Loại      |
  | Very low GPA                | GPA < 5         | 4.8                    | Critical | Urgent   | Academic  |
  | Low attendance              | Attendance < 75 | DBI202: 68 (CSD201: 80 không bị) | High | High | Academic |
  | Two or more failed subjects | Failed >= 2     | 2                      | High     | High     | Academic  |
  | Tuition overdue             | = true          | true                   | Moderate | High     | Wellbeing |
  | Academic probation          | = probation     | level1 -> không bị     |          |          |           |
  Công: GPA 7.2, điểm danh 88/92, không nợ -> không cờ (dùng cho bước 6).
  Màn hình KHÔNG bao giờ hiện cột giá trị; bảng này chỉ để người demo hiểu.

1.5. Kiểm tra trước khi bắt đầu (30 giây)
  - >>> CỬA SỔ A: "Sign out" khỏi admin, đăng nhập programmehead@gmail.com -> "Students in need" -> "Show" = "Open": có đúng 4 cờ của Nguyễn Như Thành.
  - Nếu trống: chưa import Fall 2026, hoặc quên reset sau lần tập trước.

1.6. Cửa sổ và tài khoản khi demo (mật khẩu 123456)
  Cửa sổ A (thường):   programmehead@gmail.com   -> /en/head/students-in-need
  Cửa sổ B (ẩn danh):  academicadvisor@gmail.com -> /en/advisor/students-in-need
  (Tuỳ chọn) Cửa sổ C: tài khoản Thành (t3nt3nyulie@gmail.com, Google của nhóm trưởng).
    Chỉ dùng được nếu WF1 đã gửi email liên kết + liên kết Google, và web bật NEXT_PUBLIC_GOOGLE_CLIENT_ID
    (trong .env.local hiện đang bị comment). Không có thì chỉ nói bước 7 bằng lời.
  Đăng nhập sẵn cả 2 cửa sổ trước khi lên trình bày; phóng to trình duyệt 110–125% cho hội đồng dễ nhìn.

=====================================================================
PHẦN 2. KỊCH BẢN THAO TÁC
=====================================================================

BƯỚC 1 — Programme Head thấy danh sách (Cửa sổ A)
  >>> CỬA SỔ A · programmehead@gmail.com · /en/head/students-in-need
  Thao tác:
  - Chỉ chuông thông báo (góc trên): có thông báo cờ mới sau lần import của WF1.
  - Menu trái, nhóm "Programme Governance" -> "Students in need" (/en/head/students-in-need).
  - Ô "Show" = "Open".
  - Bấm "Run check now" -> thông báo "Check finished: 0 new flags, 0 flags cleared."
  Nói:
  - "Sau mỗi lần import, server tự so dữ liệu với các quy tắc do Steward định nghĩa."
  - "Màn hình chỉ cho biết quy tắc nào bị vượt, mức độ, kỳ và môn, KHÔNG hiện điểm hay tỉ lệ thật.
     Giá trị vẫn nằm sau consent."
  - "Chạy kiểm tra lại không sinh cờ trùng: mỗi sinh viên, quy tắc, kỳ, môn chỉ có một cờ mở."
  - "Hệ thống không tự mở hồ sơ; luôn có con người quyết định."

BƯỚC 2 — Advisor xin nhận sinh viên (Cửa sổ B)
  >>> CỬA SỔ B · academicadvisor@gmail.com · /en/advisor/students-in-need
  Thao tác:
  - Menu trái -> "Students in need" (/en/advisor/students-in-need) -> tab "Flagged students".
    Advisor học tập chỉ thấy 3 cờ Academic của Thành (không thấy Tuition overdue vì đó là Wellbeing).
  - Chỉ dòng ghi chú: "Only the student's name, the kind of help and the rule that was crossed are shown here."
  - Ở cờ "Very low GPA" bấm "Ask to take on".
    Hộp "Ask to take on Nguyễn Như Thành", ô "Note to the Programme Head (optional)" gõ:
      I teach Thanh in CSD201 this term and can meet him this week.
    -> "Send request" -> thông báo "Your request for Nguyễn Như Thành was sent."
  - Mở tab "My requests": trạng thái "Waiting for decision".
  Nói:
  - "Advisor chỉ thấy tên, loại hỗ trợ và quy tắc. Dữ liệu chỉ xem được khi hồ sơ là của mình
     và sinh viên đồng ý."

BƯỚC 3 — Programme Head duyệt (Cửa sổ A)
  >>> CỬA SỔ A · programmehead@gmail.com · /en/head/students-in-need
  Thao tác:
  - Bấm "Refresh". Cờ "Very low GPA" có chấm đỏ ở nút "Requests" -> bấm.
  - Pop-up "Take-on requests · Nguyễn Như Thành": thấy yêu cầu của advisor kèm ghi chú
    và số "open cases" của advisor đó -> "Approve" -> hộp "Approve …'s request?" -> "Approve".
  - Đổi "Show" sang "Case opened": cờ ghi "Case opened by <tên Trưởng CT> · <thời gian>".
  Nói:
  - "Duyệt = mở một hồ sơ ở stage Matched (assigned) cho advisor đó; hồ sơ mang severity, priority,
     danh mục từ quy tắc. Các yêu cầu khác trên cùng cờ tự bị huỷ và advisor được báo lý do."

BƯỚC 4 — Programme Head tự mở hồ sơ từ cờ (Cửa sổ A, "Show" = "Open")
  >>> CỬA SỔ A · programmehead@gmail.com · /en/head/students-in-need ("Show" = "Open")
  Thao tác:
  - Cờ "Low attendance · DBI202" -> "Open case".
  - Ngăn "Open a case for Nguyễn Như Thành", ô "Advisor": gõ "Mai" -> chọn Đỗ Thanh Mai (aa.maidt@example.com).
    (Gợi ý dưới ô: "Only active Academic Advisor accounts are listed.")
  - Ô "Note for the case (optional)":
      Attendance in DBI202 is below the exam threshold; please contact the student this week.
  - "Open case" -> thông báo "A case was opened for Nguyễn Như Thành."
  Nói: "Không cần chờ advisor xin nhận; Programme Head giao thẳng khi việc gấp."

BƯỚC 5 — Programme Head bỏ qua cờ có lý do (Cửa sổ A)
  >>> CỬA SỔ A · programmehead@gmail.com · /en/head/students-in-need ("Show" = "Open")
  Thao tác:
  - Cờ "Two or more failed subjects" -> "Dismiss".
  - Hộp "Dismiss the flag for Nguyễn Như Thành?", ô "Why no action is needed":
      Covered by the Very low GPA case; the advisor will make a study plan there.
  - Bấm "Dismiss". Đổi "Show" sang "Dismissed": cờ vẫn còn, ghi "Dismissed by … · <thời gian>" và lý do.
  Nói: "Bỏ qua cũng phải có lý do và để lại dấu vết; cờ đó không bị gắn lại trong kỳ này."
  (Cờ Tuition overdue để nguyên: chỉ cho thấy nó thuộc Wellbeing, Wellbeing Advisor mới xin nhận được.)

BƯỚC 6 — Advisor tự mở hồ sơ, không cần cờ (Cửa sổ B)
  >>> CỬA SỔ B · academicadvisor@gmail.com · My cases -> /en/advisor/outreach
  Thao tác:
  - Menu trái -> "My cases" -> nút "Open a case for a student" (hoặc vào thẳng /en/advisor/outreach).
  - "Find the student": gõ SE180099 -> chọn Ngô Phan Thành Công.
  - "Category": Exam preparation.
  - "Subject (optional)": PRN212.
  - "Why are you reaching out?" (sinh viên sẽ đọc):
      After class you mentioned the PRN212 progress tests were hard. I would like to help you prepare for the final exam.
  - Chỉ khung "No data is shared yet" -> bấm "Open case" -> màn hình "Case opened".
  - Bấm "Back to my cases": thấy 2 hồ sơ mới (Thành – Academic warning, Công – Exam preparation), stage "Matched".
  Nói: "Lý do dựa vào điều advisor tự quan sát, không dựa vào dữ liệu chưa được chia sẻ."

BƯỚC 7 — Sinh viên được thông báo
  >>> CỬA SỔ C (tuỳ chọn) · t3nt3nyulie@gmail.com (đăng nhập Google) · chuông thông báo, My requests
  Thao tác (chọn 1):
  - Cửa sổ C (Thành): chuông -> "An advisor would like to meet you" kèm tên và email advisor;
    menu "My requests" thấy hồ sơ ghi "With your advisor".
  - Hoặc mở email của Thành nếu bật gửi email thông báo.
  Nói: "Từ đây hồ sơ đi tiếp như WF4 bước 3: advisor xem dữ liệu đã chia sẻ, liên hệ, hẹn gặp."
  -> Chuyển lượt cho người demo WF4.

=====================================================================
PHẦN 3. CÂU HỎI HỘI ĐỒNG CÓ THỂ HỎI
=====================================================================
- Ngưỡng 75% lấy ở đâu?
  Là quy tắc mẫu do Steward đặt (trang của Steward); sửa ngưỡng, mức độ, ưu tiên mà không cần sửa code.
- Dữ liệu điểm, điểm danh lấy từ đâu?
  Admin import file Excel/CSV (hoặc bảng điểm PDF); tích hợp trực tiếp FAP là hướng phát triển sau.
- Sao Programme Head không thấy điểm thật?
  Thấy cờ là đủ để giao việc; điểm là dữ liệu cá nhân, chỉ advisor của hồ sơ xem được khi có consent, và mỗi lần xem đều ghi log.
- Sao không tự động mở hồ sơ?
  Tránh làm phiền sinh viên khi cờ sai hoặc đã được xử lý nơi khác; con người quyết định, hệ thống ghi lại.
- Sao advisor không tự nhận luôn?
  Programme Head cân đối khối lượng giữa các advisor (thấy số hồ sơ đang mở của từng người khi duyệt).

=====================================================================
PHẦN 4. KHI GẶP SỰ CỐ
=====================================================================
- Danh sách cờ trống        -> chưa import Fall 2026; hoặc cờ đã xử lý ở lần tập trước (làm lại 1.3–1.4).
- Import báo lỗi "student"  -> chưa import account_import trước (thứ tự 1 -> 2 -> 3).
- Nút "Import … rows" bị khoá -> còn dòng lỗi hoặc đã sửa ô mà chưa bấm "Check again".
- Thành có thêm cờ lạ / trùng -> đã import một file 2 lần hoặc đã chạy Mock_Data_Full.sql; reset lại.
- Advisor không thấy cờ     -> đăng nhập nhầm wellbeing/academic; hoặc cờ đã bị đóng ở cửa sổ A.
- Không thấy chấm đỏ        -> bấm "Refresh" ở cửa sổ A.
- Ô "Advisor" không ra tên  -> gõ phần tên (Mai, Academic...), chỉ hiện tài khoản đúng vai trò.
- Lỗi mạng / trang trắng    -> API phải chạy ở https://localhost:7286.
