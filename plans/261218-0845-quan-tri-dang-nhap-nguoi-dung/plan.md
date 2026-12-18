# Plan: Đăng nhập và Quản lý người dùng theo Function List

Nguồn: Function List mục 1, 2. Bản đối chiếu ngày 18/12 cho thấy còn 6 việc chưa xong. Các việc này nằm ở phase 6 "Quản trị bổ sung" của plan fit-function-list. Trước đó ưu tiên số liệu nên chưa làm, không có vướng kỹ thuật, trừ "Quên mật khẩu" vì chưa có kênh gửi.
Trạng thái: **B–F xong 18/12** (contract v1.16 mục 18, gộp main `7eac832`, VAN_DIJK review FE + BE đạt, kiểm trên app thật). **Đã duyệt 18/12** (user: "làm luôn"). **A tạm hoãn** (user 18/12: chưa chốt cách lấy lại mật khẩu), làm B–F. Backend chờ plan PDF/Yêu thích gộp xong (cùng AuthDbContext).

## Việc cần làm
| # | Function List | Cách làm |
|---|---|---|
| A | Đặt lại mật khẩu (người dùng tự làm) | **Vướng:** chưa có SMTP hay SMS, tài khoản cũng chưa có email. Mặc định: nút "Quên mật khẩu" trên màn đăng nhập gửi yêu cầu cho admin. Màn Tài khoản hiện các yêu cầu đang chờ, admin bấm "Đặt lại" là ra mật khẩu tạm như hiện nay. Chống dò tên: tên đúng hay sai đều trả cùng một câu, có giới hạn tần suất |
| B | Quản lý thời gian hết hạn phiên | Màn Quản trị › Cài đặt bảo mật: phút hết phiên (15–480, mặc định 60), có/không tự gia hạn khi đang dùng, số lần sai trước khi khoá (3–10) và phút khoá (5–60). Lưu DB, áp cho lần đăng nhập sau. Đổi phải ghi nhật ký |
| C | Lịch sử đăng nhập, IP | Màn riêng Quản trị › Lịch sử đăng nhập, đọc từ nhật ký sẵn có (login.*, logout): tài khoản, thời điểm, IP, kết quả, trình duyệt. Thêm cột User-Agent vào nhật ký. Lọc theo người, ngày, kết quả. Mỗi người xem được lịch sử của chính mình trong menu tài khoản |
| D | Quản lý phòng ban | Chuyển danh mục cố định 8 phòng thành CRUD: mã (không đổi sau khi tạo), tên, ngừng dùng. Không xoá phòng đang có người, chỉ cho ngừng dùng. Giữ đúng các mã cũ |
| E | Quản lý chức vụ | Danh mục chức vụ (CRUD giống phòng ban), mỗi tài khoản có một chức vụ. Chỉ để hiển thị và lọc, **không mang quyền** |
| F | Nhóm người dùng, một người nhiều nhóm | Bảng `auth.Groups`, `GroupMembers`, `GroupRoles`. Nhóm gắn vai trò, người dùng vào nhiều nhóm. Quyền hiệu lực = vai trò gán thẳng + vai trò của mọi nhóm. Cấm gắn vai trò có quyền `admin:*` vào nhóm (409), để không leo thang quyền qua nhóm. Đổi nhóm hoặc thành viên thì cập nhật quyền trong vòng ≤60 giây, giống đổi vai trò |

## Contract v1.16 (sau v1.15 của plan PDF, CR7 viết trước)
Gồm endpoint `/api/admin/settings`, `/admin/login-history`, `/me/login-history`, `/admin/departments` (CRUD), `/admin/positions`, `/admin/groups`. (`/auth/forgot-password`, `/admin/password-requests` để sau khi chốt A.) Thêm `positionCode` và `groupIds` vào tài khoản. Mã quyền mới: `admin:settings`, `admin:org` (phòng ban, chức vụ), `admin:groups`. Vai trò Quản trị hệ thống có sẵn ba quyền này qua migration.

## Phase
| # | Việc | Lead |
|---|---|---|
| 1 | Contract v1.16 | CR7 |
| 2 | Backend A–F, migration Auth, test (gồm leo thang quyền qua nhóm, gỡ người khỏi nhóm thì mất quyền, mã phòng cũ không đổi, chống dò tên, cài đặt sai khoảng → 400) | culi-be |
| 3 | Frontend: 4 màn mới (Cài đặt, Lịch sử đăng nhập, Phòng ban & Chức vụ, Nhóm), sửa form tài khoản, nút "Quên mật khẩu" | culi-fe |
| 4 | VAN_DIJK review (**bắt buộc**, vì chạm auth), gộp vào main | CR7 |

Thứ tự: plan PDF/Yêu thích chạy trước hoặc song song. Hai plan cùng sửa `AuthDbContext` nên **phải chạy nối tiếp ở backend** để không xung đột snapshot migration Auth.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Ở F (nhóm): cookie hiện mang toàn bộ quyền dưới dạng claim, nên cộng quyền từ nhiều nhóm có thể làm cookie vượt ~4 KB. Đường gỡ quyền ≤60 giây cũng phải tính lại theo nhóm. Làm sai chỗ này là lỗ hổng phân quyền. Thứ hai là A: nếu công ty muốn tự lấy lại mật khẩu qua email thật thì cách gửi yêu cầu cho admin phải làm lại.
