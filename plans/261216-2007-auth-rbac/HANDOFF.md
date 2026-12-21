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

| Quản trị bổ sung: cài đặt bảo mật, lịch sử đăng nhập, phòng ban, chức vụ, nhóm người dùng | v1.16 | Mục 18. Nhóm không mang quyền `admin:*`. "Quên mật khẩu" hoãn (chưa chốt kênh gửi) |

- **Kiểm tra gần nhất (18/12, main `7eac832`):** build backend/frontend 0 warning; `dotnet test` 383/383; spec frontend 287/287. Kiểm v1.16 trên app thật bằng Playwright: 7 màn quản trị mở đúng; thêm `tp.kythuat` vào nhóm có vai trò Tài chính thì thấy màn Tài chính, xoá nhóm thì mất; gắn vai trò hệ thống vào nhóm → 409.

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
1. Chờ user chốt: cách "Quên mật khẩu"; màu ô Tỷ lệ rỗng; nhãn "Tháng/Lũy kế".
2. Trước khi chạy thật: HTTPS + HSTS; ForwardedHeaders sau reverse proxy; khoá Data Protection không mã hoá (giới hạn quyền `App_Data`); `AccountLocks` và bộ gộp nhật ký nằm trong bộ nhớ (chỉ đúng 1 instance); `Cache-Control: no-store` cho `index.html`; nhật ký chưa có hạn lưu; file log DB tăng ~1 GB ở lần chép thô đầu.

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

## 6. Khoá API khẩn cấp (v1.18, contract mục 19)
Gửi header `X-Api-Key: <khoá>` là gọi được mọi `/api/*` với toàn quyền, không cần đăng nhập. Cấu hình chỉ giữ SHA-256 của khoá. Sinh khoá (PowerShell 5.1 hoặc 7; khoá ghi ra file, không in ra màn hình; giữ file ở nơi an toàn, ngoài repo):

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$key = [Convert]::ToBase64String($bytes)
Set-Content -Path "$HOME\dvp-api-key-khan-cap.txt" -Value $key -NoNewline -Encoding ascii
$hash = -join ([System.Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($key)) | ForEach-Object { $_.ToString('x2') })
$p = 'backend/DvpDashboard.Api'   # chạy từ gốc repo
dotnet user-secrets set "ApiKeys:0:Name" "khan-cap" --project $p
dotnet user-secrets set "ApiKeys:0:KeyHash" $hash --project $p
dotnet user-secrets set "ApiKeys:0:UserName" "admin" --project $p
# tuỳ chọn: dotnet user-secrets set "ApiKeys:0:ExpiresAt" "2027-03-31" --project $p
# tuỳ chọn: dotnet user-secrets set "ApiKeys:0:AllowedIps:0" "10.0.0.5" --project $p
Remove-Variable key, hash, bytes
```
- Production: biến môi trường `ApiKeys__0__Name`, `ApiKeys__0__KeyHash`, `ApiKeys__0__UserName`. Cấu hình sai (thiếu trường, hash không đủ 64 hex, trùng Name/KeyHash) thì API không khởi động.
- Gọi thử (khoá đi qua file header, không nằm trên dòng lệnh của tiến trình): `"X-Api-Key: $(Get-Content $HOME\dvp-api-key-khan-cap.txt)" | Set-Content $HOME\dvp-h.txt -Encoding ascii; curl.exe -H "@$HOME\dvp-h.txt" http://localhost:5051/api/auth/me; Remove-Item $HOME\dvp-h.txt`.
- `UserName` nên là tài khoản giữ vai trò hệ thống (như `admin`): luật chống leo thang đọc vai trò thật trong DB, gắn tài khoản thường thì thao tác quản trị vẫn 403. Khoá không dùng cho login/logout/đổi mật khẩu (403).
- Triển khai sau reverse proxy: chưa bật ForwardedHeaders thì `AllowedIps` thấy IP của proxy (mất tác dụng) và dò khoá dồn chung hạn mức đăng nhập của cả site. Khi bật, khai `KnownProxies`/`KnownNetworks`, không xoá trống (nếu không `X-Forwarded-For` giả lách được `AllowedIps`).
- Tắt khoá ngay: khoá tài khoản `UserName` trong màn Quản trị, hoặc xoá phần tử cấu hình rồi khởi động lại. Mọi lần dùng ghi `auth.apikey`, khoá sai ghi `auth.apikey.failed`.
- Lưu ý: test chạy ở môi trường Development nên cũng nạp User Secrets này. Phần tử `ApiKeys` sai làm hỏng mọi test; `AllowedIps`/`ExpiresAt` ở chỉ số 0–5 bị trộn vào khoá test (test chỉ ghi đè Name/KeyHash/UserName) và làm `ApiKeyTests` lệch.
