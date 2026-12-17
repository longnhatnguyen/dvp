# Dashboard điều hành Cảng Đình Vũ

Dashboard cho Ban Giám đốc Cảng Đình Vũ (Hải Phòng): sản lượng, hiệu suất khai thác, nhân sự và lương, tài chính. Có đăng nhập và phân quyền: các phòng ban không xem được dữ liệu của nhau. Dữ liệu hiện là mock.

**Đang làm dở:** đọc [plans/261216-2007-auth-rbac/HANDOFF.md](plans/261216-2007-auth-rbac/HANDOFF.md) trước khi làm gì. File đó ghi trạng thái, cách chạy, review còn dở và việc tiếp theo.

## Stack
- `backend/DvpDashboard.Api`: .NET 10 (LTS) minimal API, ASP.NET Core Identity, EF Core SQL Server (dev: `.\SQLEXPRESS`, DB `DvpDashboard`, schema `auth`/`port`; test tạo DB `DvpTest_*` riêng), cookie HttpOnly cùng XSRF header. Chạy ở :5051.
- `backend/DvpDashboard.Tests`: xUnit với `WebApplicationFactory`.
- `frontend`: Angular 21 (standalone, zoneless, signals, `httpResource`), ECharts 6. Chạy ở :4200, proxy `/api` sang :5051.
- Luật API: `plans/261216-2007-auth-rbac/contract.md`. Contract đổi thì cập nhật file này trước, code sau.

## Kiểm tra trước khi báo xong
- `dotnet build` và `npx ng build`: 0 warning.
- `dotnet test backend/DvpDashboard.Tests`: xanh.
- Spec frontend chạy bằng esbuild cộng `node --test` (lệnh ở HANDOFF mục 2).

## Quy ước
- Trả lời user bằng tiếng Việt, ngắn gọn.
- Commit:
  - Conventional Commits, tiếng Anh hoặc tiếng Việt **có dấu**.
  - Ghi message bằng `git commit -F - <<'EOF'`.
  - Không thêm trailer Co-Authored-By.
- Chỉ push khi user bảo.
- Không commit:
  - `App_Data/` (DB, khoá Data Protection, `demo-accounts.txt`);
  - file `.zip`;
  - mật khẩu mặc định.
- Cài hay gỡ gói cần user duyệt. Đã lên .NET 10 LTS (user duyệt 17/12/2026); gói Microsoft.* giữ major 10, chưa lên .NET 11 (STS).
- Giao diện cho Ban lãnh đạo: tinh gọn, thông minh, không màu mè. Không làm những thứ trong mục 4 của `plans/reports/ux-research-261216-executive-dashboard.md`.
- Sửa có cân nhắc với phần phân quyền: mọi thay đổi chạm auth cần một lượt review độc lập trước khi gộp vào `main`.
