# Plan: gọi API bằng khoá bí mật (API key), không cần đăng nhập

Trạng thái: **xong 21/12/2026** (review VAN_DIJK: không Critical; 4 điểm Informational đã xử lý; 397/397 test). User chọn **toàn quyền**. Đặc tả cuối: contract v1.18 mục 19 (bảng dưới là bản nháp, chỗ nào khác contract thì theo contract). Loại: Lớn (chạm auth, đổi contract → v1.18).

## Mục tiêu
Gửi header `X-Api-Key: <khoá>` là gọi được API, không cần cookie đăng nhập. Khoá do user tự sinh và đặt vào cấu hình sau; code không chứa khoá.

## Thiết kế
| Điểm | Cách làm | Lý do |
|---|---|---|
| Lưu khoá | Cấu hình `ApiKeys` (User Secrets / biến môi trường), chỉ lưu **SHA-256** của khoá, không lưu khoá gốc | Lộ file cấu hình không lộ khoá |
| Nhiều khoá | Mỗi khoá có `Name` riêng (vd `khan-cap`, `sync-job`) | Biết khoá nào gọi, thu hồi từng khoá |
| Quyền của khoá | Khoá **đóng vai 1 tài khoản có sẵn** (`UserName`): dùng đúng quyền và phạm vi dữ liệu của tài khoản đó | Dùng lại toàn bộ RBAC sẵn có, không có đường đi tắt qua phân quyền |
| Tài khoản bị khoá / xoá | Khoá ngừng hoạt động ngay (401) | Có cách tắt khoá mà không cần sửa cấu hình |
| Chỉ đọc mặc định | `AllowWrite: false` → POST/PUT/DELETE trả 403 | Lộ khoá không sửa được dữ liệu |
| Giới hạn IP (tuỳ chọn) | `AllowedIps: [...]`, trống = mọi IP | Khoá chỉ dùng được từ máy chủ nội bộ |
| Hạn dùng (tuỳ chọn) | `ExpiresAt` | Buộc đổi khoá định kỳ |
| So khoá | So hash bằng `CryptographicOperations.FixedTimeEquals` | Chống đoán khoá qua thời gian phản hồi |
| XSRF | Bỏ qua cho request dùng API key (không có cookie nên không có CSRF) | Đúng bản chất CSRF |
| Nhật ký | Mỗi request dùng khoá ghi `auth.apikey` (tên khoá, IP, path); khoá sai ghi `auth.apikey.failed` | Truy vết mọi lần dùng |
| Giới hạn tần suất | Dùng chung hạn mức API theo tài khoản; khoá sai tính như đăng nhập sai theo IP | Chống dò khoá |
| Endpoint quản trị `/api/admin/*` | Mặc định **chặn** với API key, kể cả khi tài khoản là admin | Khoá lộ không đổi được quyền, tài khoản |

Ví dụ cấu hình (user tự điền hash):
```json
"ApiKeys": [
  { "Name": "khan-cap", "KeyHash": "<sha256 hex>", "UserName": "bgd",
    "AllowWrite": false, "AllowedIps": [], "ExpiresAt": "2027-03-31" }
]
```
Kèm lệnh PowerShell để sinh khoá ngẫu nhiên 32 byte và tính hash (ghi ra file, không in lên màn hình).

## Các bước
1. Contract v1.18: mục mới "Gọi bằng API key" (header, mã lỗi 401 `api_key_invalid`, 403 `api_key_read_only`, chặn `/api/admin`).
2. BE: `ApiKeyAuthenticationHandler` (scheme thứ 2, chọn bằng policy scheme theo header), nạp claims của tài khoản bằng `AppClaimsPrincipalFactory`; chỉnh `SessionGuard`, `XsrfMiddleware`, rate limit; ghi nhật ký.
3. Test (KANTÉ): khoá đúng/sai/hết hạn/sai IP, chỉ đọc, `/api/admin` bị chặn, tài khoản bị khoá, quyền và phạm vi dữ liệu y như đăng nhập bằng tài khoản đó, cookie vẫn chạy như cũ.
4. Review độc lập VAN_DIJK (bắt buộc với auth), sửa tới khi không còn Critical.
5. Cập nhật HANDOFF: cách sinh khoá, cách đặt vào User Secrets.

Ước lượng: ~5–6 file BE, ~300 dòng kể cả test. Không đổi FE, không migration.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Ở chỗ ghép scheme thứ 2 vào chuỗi middleware hiện có: `SessionGuard` đang kiểm security stamp trong cookie và `XsrfMiddleware` chặn mọi POST — bỏ sót một chỗ là API key bị 401/400 vô cớ, hoặc tệ hơn là cookie request lách được XSRF bằng cách gửi kèm header rỗng. Test phải phủ cả hai chiều.
