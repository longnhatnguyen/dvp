# Bàn giao (cập nhật 18/12/2026)

Dành cho người tiếp tục, kể cả Claude ở máy khác. Đọc file này trước, rồi [contract.md](contract.md) (luật API, hiện v1.16). Bản cũ của file này (16/12) còn trong git history.

## 1. Đang ở đâu
- **Nhánh:** làm thẳng trên `main` (user code một mình, không tạo nhánh tích hợp). Chỉ push khi user bảo; `main` local đi trước `origin/main` nhiều commit.
- **Đã xong và đã review độc lập (VAN_DIJK):**

| Phần | Contract | Ghi chú |
|---|---|---|
| Đăng nhập, phân quyền 3 cấp (module → báo cáo → thao tác), quản trị tài khoản/vai trò/nhật ký | v1.9 | Mục 4–7, 16 |
| Container, RoRo có số thật từ TOS; Tài chính, Nhân sự "Đang phát triển"; Hàng rời ẩn | v1.7–v1.15 | Mục 8, 10 |
| Đồng bộ TOS tự động theo lịch, nút đồng bộ tay, chọn số ngày lấy lại | v1.11–v1.13 | Mục 12 |
| Chép dữ liệu thô TOS (6 bảng, cột cần dùng) về schema `tos` của DB local, tính số ở local | v1.14 | Mục 12.1. Bất biến: bản chép liền mạch 01/12/2024 → `@copiedThrough` |
| Bộ lọc đã lưu, yêu thích, In/PDF từng báo cáo | v1.15 | Mục 17 |
| Luật mật khẩu: ≥ 6 ký tự, có chữ hoa và ký tự đặc biệt, khác mật khẩu cũ | v1.15 | Mục 5 |

- **Đang làm:** v1.16 quản trị bổ sung (mục 18; plan [quan-tri-dang-nhap-nguoi-dung](../261218-0845-quan-tri-dang-nhap-nguoi-dung/plan.md)): cài đặt bảo mật, lịch sử đăng nhập, phòng ban, chức vụ, nhóm người dùng. "Quên mật khẩu" hoãn (chưa chốt kênh gửi).
- **Kiểm tra gần nhất (18/12, trên main sau khi gộp dữ liệu thô):** build backend/frontend 0 warning; `dotnet test` 339/339; spec frontend 254/254. Đồng bộ lần đầu trên DB dev: 20,5 giây, số 5 bảng tổng hợp khớp bản đối chiếu.

## 2. Chạy
Cần .NET 10 SDK, Node 22, Chrome, SQL Server Express `.\SQLEXPRESS`.

```bash
cd backend/DvpDashboard.Api && dotnet run      # :5051, tự chạy migration Auth + Port khi khởi động
cd backend && dotnet test DvpDashboard.Tests   # tạo DB DvpTest_* riêng, tự dọn
cd frontend && npm ci && npx ng serve          # :4200, proxy /api sang :5051
```
- Backend đang chạy thì khoá DLL: dừng :5051 trước `dotnet build/test`, hoặc chạy test trong `git worktree` riêng.
- Mật khẩu demo sinh ngẫu nhiên ở lần chạy đầu, ghi `backend/DvpDashboard.Api/App_Data/demo-accounts.txt` (gitignore). Tài khoản demo: contract mục 9. `bgd` có số liệu, `admin` chỉ quản trị.
- Kết nối TOS (`RTC_TEST`, chỉ đọc) nằm trong User Secrets của máy dev, không ở repo.
- **Spec frontend** (từ `frontend/`):
```bash
S=<thư mục tạm>; for f in $(find src -name "*.spec.ts"); do npx esbuild $f --bundle --platform=node --format=esm --outfile=$S/$(basename $f .ts).mjs --log-level=error && node --test $S/$(basename $f .ts).mjs; done
```

## 3. Việc tiếp theo
1. Xong v1.16: gộp backend + frontend, VAN_DIJK review (bắt buộc vì chạm auth), kiểm trên app thật bằng Playwright.
2. Chờ user chốt: cách "Quên mật khẩu"; màu ô Tỷ lệ rỗng; nhãn "Tháng/Lũy kế".
3. Trước khi chạy thật: HTTPS + HSTS; ForwardedHeaders sau reverse proxy; khoá Data Protection không mã hoá (giới hạn quyền `App_Data`); `AccountLocks` và bộ gộp nhật ký nằm trong bộ nhớ (chỉ đúng 1 instance); `Cache-Control: no-store` cho `index.html`; nhật ký chưa có hạn lưu; file log DB tăng ~1 GB ở lần chép thô đầu.

## 4. Quy ước với user
- Trả lời tiếng Việt, ngắn gọn. Chỉ chụp màn hình/tạo PDF gửi user khi user bảo.
- Commit: Conventional Commits, tiếng Anh hoặc tiếng Việt **có dấu**, `git commit -F - <<'EOF'`, **không** trailer Co-Authored-By. Không commit `App_Data/`, file `.zip`, mật khẩu, `new *.txt` ở gốc repo.
- Cài/gỡ gói cần user duyệt (đã duyệt: ClosedXML, Playwright). Gói Microsoft.* giữ major 10.
- Contract đổi trước, code sau. Mọi thay đổi chạm auth cần VAN_DIJK review trước khi vào `main`; tối đa 2 vòng sửa rồi hỏi user.
- Giao diện cho Ban lãnh đạo: tinh gọn, không màu mè, ít chữ; không làm mục 4 của [báo cáo UX](../reports/ux-research-261216-executive-dashboard.md).
- TOS: chỉ `SELECT` (READ UNCOMMITTED), không tạo đối tượng/index, không truy cập `IGREEN_QLNS`.

## 5. Bài học kỹ thuật
- **Worktree của agent** có thể tạo từ `origin/main` cũ: bắt agent làm "Bước 0" `git merge --ff-only <sha>`. Frontend trong worktree: junction `node_modules` tới cây chính, không `npm install`; dọn junction bằng `cmd /c rmdir` trước `git worktree remove`.
- **Mutation thủ công:** `mv` giữ mtime cũ nên build incremental bỏ qua; khôi phục xong phải `touch`.
- **SQL Server:** claim value so khớp không phân biệt hoa thường theo collation mặc định, truy vấn quyền phải `COLLATE *_BIN2`. `#temp` tạo trong `sp_executesql` có tham số mất khi lô xong. SQLite Serializable khác SQL Server: test race phải đặt gate sau bước kiểm, trước câu ghi.
- **Số liệu:** test với FakeTos không bắt được lỗi dữ liệu thật; luôn đối chiếu từng màn với TOS thật.
- **Frontend:** checkbox tri-state: binding không đổi thì DOM giữ `checked` do trình duyệt đặt, phải đặt lại và chạy thật. App zoneless: `afterNextRender` trong effect có thể không chạy.
- **API test:** JSON escape tiếng Việt thành `\uXXXX`, giải mã trước khi kiểm chuỗi. Không dùng OutputCache (lộ response giữa user).
