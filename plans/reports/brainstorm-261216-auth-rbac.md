# Brainstorm: Đăng nhập, tài khoản, phân quyền (2026-12-16)

## Vấn đề
Dashboard v1 không có đăng nhập: ai có link cũng xem được mọi màn, kể cả lương.

User yêu cầu:
- đăng nhập;
- tạo tài khoản;
- phân quyền đầy đủ;
- **các phòng ban không được xem dữ liệu của nhau**.

Review đối kháng commit 006d92b (A6) xác nhận hiện trạng:
- Màn Tổng quan nhúng số lương và số tài chính.
- Màn Nhân sự & Lương trả số lương của cả 8 phòng trong một response.
- Muốn chặn được thì phải chặn trong dữ liệu; chặn route thôi là không đủ.

## Quyết định của user
- **Phạm vi chặn: chặn theo màn và lọc theo phòng.**
  - Mỗi vai trò chỉ thấy những màn được cấp.
  - Ở màn Nhân sự & Lương, trưởng đơn vị chỉ thấy phòng mình. BGĐ và Nhân sự thấy mọi phòng.
  - Server lọc dữ liệu trước khi tính.
- **Nền tảng:** giữ .NET 9, không cài .NET 10 SDK.
- **Thiết kế và gói:** duyệt phương án A, kèm các gói:
  - ASP.NET Core Identity;
  - EF Core SQLite và EF Core Design;
  - tool `dotnet-ef`;
  - xUnit và Mvc.Testing.

## Phương án
| Phương án | Ưu | Nhược | Kết luận |
|---|---|---|---|
| A. ASP.NET Core Identity + cookie HttpOnly + SQLite | Băm mật khẩu, khoá khi nhập sai và security stamp là phần đã được kiểm chứng. JS không đọc được cookie. Khoá tài khoản hay đổi quyền có hiệu lực trong ≤ 1 phút. | Thêm DB và gói NuGet. SPA và API phải chung origin. | **Chọn** |
| B. JWT tự viết | Không giữ trạng thái phía server, hợp với app mobile riêng | Token nằm trong trình duyệt nên XSS lấy được. Thu hồi khó. Nhiều code bảo mật tự viết. | Loại |
| C. Windows/AD, SSO OIDC | Không phải quản lý mật khẩu | Cần IT cấu hình. Không dùng được trên điện thoại ngoài domain. Không khớp yêu cầu "tạo tài khoản". | Để sau, gắn làm đăng nhập ngoài trên nền A |

## Giải pháp
Chi tiết ở [contract](../261216-2007-auth-rbac/contract.md).

- **Tài khoản**
  - Chỉ Admin tạo tài khoản. Không có tự đăng ký, không xoá cứng, chỉ khoá.
  - Mỗi tài khoản có tối đa 1 phòng ban và 1 hoặc nhiều vai trò.
  - Danh sách phòng ban lấy từ nguồn dữ liệu, sau này lấy từ HRM.
- **Quyền**
  - Vai trò là một gói quyền và Admin chỉnh được trên giao diện.
  - Các quyền:
    - xem từng màn;
    - Nhân sự & Lương có 2 phạm vi: tất cả phòng, hoặc chỉ phòng mình;
    - quản lý tài khoản, quản lý vai trò, xem nhật ký.
  - Admin không có quyền dữ liệu nào.
- **Phiên**
  - Cookie HttpOnly, SameSite=Strict, hết hạn sau 60 phút không thao tác.
  - Nhập sai 5 lần thì khoá 15 phút. Có rate limit theo IP.
  - Mật khẩu ≥ 10 ký tự, có chữ và số.
  - Bắt đổi mật khẩu ở lần đăng nhập đầu và sau khi Admin đặt lại.
  - Chống CSRF bằng XSRF token.
- **Chặn ở server**
  - Mọi `/api` đều cần đăng nhập. Gọi màn không có quyền thì nhận 403.
  - Màn Tổng quan chỉ dựng những phần được phép.
  - Lương được lọc theo phòng ở một điểm duy nhất, trước khi tính.
  - **Bỏ OutputCache.** A1 tái hiện được: cache khoá theo URL trả số của user này cho user khác, kể cả người chưa đăng nhập. A2 cho thấy khoá cache tăng không giới hạn, làm cạn RAM.
- **Nhật ký:** ghi đăng nhập, thay đổi tài khoản và vai trò, và mỗi lần xem Nhân sự & Lương hoặc Tài chính.
- **Lưu trữ:** SQLite trong `App_Data/` (không commit), có migration. Repo không chứa mật khẩu mặc định nào. Tài khoản demo chỉ có ở Development, mật khẩu ngẫu nhiên.

## Rủi ro
| Rủi ro | Giảm thiểu |
|---|---|
| Một báo cáo đọc lương mà không qua bộ lọc, làm lộ số phòng khác | Chỉ có 1 accessor. Chứng minh bằng grep. Test serialize response rồi tìm tên các phòng khác. |
| Ma trận quyền mẫu do tôi đoán, chưa qua BGĐ | Chỉnh được trên giao diện, không cần sửa code |
| Dòng chi phí "Nhân công" ở màn Tài chính là tổng lương toàn cảng | Chỉ là tổng, không lộ riêng phòng nào. Muốn chặn thì tách thêm quyền. |
| Admin tự cấp quyền cho mình | Mọi thay đổi quyền đều vào nhật ký |
| .NET 9 hết hỗ trợ từ 10/11/2026. Runtime 9.0.9 trên máy có CVE-2025-55315 (CVSS 9.9, đã sửa ở 9.0.10) | Cập nhật runtime 9.0.x mới nhất. Lên .NET 10 trước khi chạy thật. |
| Đưa ra internet mà chỉ dùng mật khẩu | Thêm 2FA (TOTP) trước khi mở ra ngoài mạng cảng |
| Cookie cần chung origin và HTTPS | README ghi cách triển khai: reverse proxy và chứng chỉ nội bộ |

## Tiêu chí thành công
- `dotnet test` xanh với ma trận tài khoản × màn.
- Response của trưởng phòng không chứa tên phòng khác.
- Build backend và frontend 0 warning.
- Chạy e2e từng tài khoản demo, có ảnh chụp màn hình.
- Review của VAN_DIJK và review đối kháng không còn lỗi Critical.

Bước tiếp theo: [plan](../261216-2007-auth-rbac/plan.md).
