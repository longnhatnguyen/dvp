# Contract: đăng nhập, phân quyền, dashboard theo quyền (v1)

CR7 là chủ contract. MODRIC (backend) và NEYMAR (frontend) làm đúng contract này. Thấy sai hoặc thiếu thì báo CR7, không tự đổi.

## 1. Quy ước chung
- **Định dạng:**
  - Base path là `/api`.
  - JSON dùng camelCase.
  - Thời điểm là ISO 8601 UTC, ví dụ `"2026-12-16T13:05:00Z"`.
- **Lỗi:** trả ProblemDetails (`application/problem+json`), gồm:
  - `status`;
  - `title`: tiếng Việt, hiển thị thẳng cho người dùng được;
  - `code`: cho máy đọc.
  - Lỗi validate có thêm `errors: { "<field camelCase>": ["thông báo"] }`.
- **Đăng nhập:** mọi `/api/*` đều cần đăng nhập, trừ `POST /api/auth/login`.
- **Cache:** mọi response `/api` có header `Cache-Control: no-store`. Không dùng OutputCache.

| HTTP | code | Khi nào |
|---|---|---|
| 400 | `validation` | Body hoặc query sai. Có kèm `errors`. |
| 400 | `xsrf_invalid` | POST/PUT/DELETE thiếu hoặc sai `X-XSRF-TOKEN` |
| 401 | `unauthenticated` | Chưa đăng nhập, hoặc phiên đã hết hạn |
| 401 | `invalid_credentials` | Sai tên đăng nhập hoặc mật khẩu |
| 401 | `locked_out` | Đang bị khoá tạm vì nhập sai nhiều lần |
| 401 | `disabled` | Tài khoản bị khoá. Chỉ báo khi mật khẩu đúng. |
| 403 | `must_change_password` | Phải đổi mật khẩu trước |
| 403 | `forbidden` | Thiếu quyền quản trị |
| 403 | `forbidden_tab` | Không có quyền xem màn này |
| 404 | `not_found` | |
| 409 | `username_taken`, `role_name_taken`, `role_in_use`, `system_role`, `last_admin`, `self_action` | Xem mục 6 |
| 429 | `rate_limited` | Một IP gửi quá nhiều lần đăng nhập trong 1 phút |

## 2. Phiên và CSRF
- **Cookie phiên `dvp.auth`**
  - HttpOnly, SameSite=Strict.
  - Secure: ở Development theo request, ở Production luôn bật.
  - Hết hạn trượt 60 phút. Không có "ghi nhớ đăng nhập".
- **Làm mới quyền**
  - Claims được làm mới ít nhất mỗi phút (security stamp), nên đổi quyền có hiệu lực trong ≤ 1 phút.
  - Khoá tài khoản hoặc đặt lại mật khẩu sẽ huỷ phiên của người đó trong ≤ 1 phút.
- **XSRF**
  - Khi đã đăng nhập, `GET /api/auth/me` luôn đặt cookie `XSRF-TOKEN`: không HttpOnly, SameSite=Strict, Path=/.
  - Mọi POST/PUT/DELETE, trừ login, phải gửi header `X-XSRF-TOKEN` bằng giá trị cookie đó. Angular HttpClient tự làm việc này với URL tương đối.
- **Login:** `POST /api/auth/login` chỉ nhận `Content-Type: application/json`.
- **Bắt đổi mật khẩu:** khi `mustChangePassword = true`, chỉ gọi được 3 API sau; mọi API khác trả 403 `must_change_password`:
  - `GET /api/auth/me`
  - `POST /api/auth/change-password`
  - `POST /api/auth/logout`

## 3. Phòng ban
Nguồn: `IPortDataSource.Departments`. `WorkforceMonth` có thêm `DepartmentCode`.

| code | name |
|---|---|
| KTCT | Khai thác cầu tàu |
| KTB | Khai thác bãi |
| CG | Cơ giới |
| TVCT | Thương vụ – Chứng từ |
| KTVT | Kỹ thuật – Vật tư |
| ANC | An ninh – Cổng |
| TCKT | Tài chính – Kế toán |
| HCNS | Hành chính – Nhân sự |

## 4. Quyền
Quyền lưu dưới dạng role claim, type `perm`.

| code | Nhóm | Tên hiển thị |
|---|---|---|
| `tab:throughput` | Màn hình | Sản lượng |
| `tab:operations` | Màn hình | Hiệu suất khai thác |
| `tab:finance` | Màn hình | Tài chính |
| `tab:workforce:all` | Nhân sự & Lương | Tất cả phòng ban |
| `tab:workforce:own` | Nhân sự & Lương | Chỉ phòng mình |
| `admin:users` | Quản trị | Quản lý tài khoản |
| `admin:roles` | Quản trị | Quản lý vai trò |
| `admin:audit` | Quản trị | Xem nhật ký |

Quyền hiệu lực của một tài khoản là hợp quyền của mọi vai trò nó có:
- `workforceScope`:
  - `"all"` nếu có `tab:workforce:all`;
  - `"own"` nếu có `tab:workforce:own` **và** tài khoản có phòng ban;
  - `null` nếu không rơi vào hai trường hợp trên.
- `tabs`, theo thứ tự `overview, throughput, operations, workforce, finance`:
  - `overview` có khi tài khoản có ít nhất 1 màn số liệu khác;
  - `workforce` có khi `workforceScope` khác null.
- `admin`: tập con của `["users","roles","audit"]`, lấy từ các quyền `admin:*`.

Vai trò mẫu được seed nếu chưa có. Admin sửa được quyền của chúng.

| Vai trò | Quyền | Hệ thống |
|---|---|---|
| Quản trị hệ thống | admin:users, admin:roles, admin:audit | ✓ |
| Ban Giám đốc | tab:throughput, tab:operations, tab:finance, tab:workforce:all | |
| Khai thác | tab:throughput, tab:operations | |
| Kỹ thuật – Cơ giới | tab:operations | |
| Tài chính – Kế toán | tab:finance | |
| Nhân sự | tab:workforce:all | |
| Trưởng đơn vị | tab:workforce:own | |

## 5. Endpoints đăng nhập
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `POST /api/auth/login` | `{ "userName", "password" }` | 200 `MeDto`, đặt cookie phiên | 400 validation, 401 invalid_credentials / locked_out / disabled, 429 |
| `POST /api/auth/logout` | (rỗng) | 204, xoá cookie | 400 xsrf_invalid |
| `GET /api/auth/me` | | 200 `MeDto` và đặt `XSRF-TOKEN` | 401 |
| `POST /api/auth/change-password` | `{ "currentPassword", "newPassword" }` | 204. Cấp lại cookie với `mustChangePassword=false` | 400 validation (`errors.currentPassword` hoặc `errors.newPassword`) |

```json
// MeDto
{
  "userName": "tp.kythuat",
  "fullName": "Nguyễn Văn A",
  "department": { "code": "KTVT", "name": "Kỹ thuật – Vật tư" },
  "roles": ["Kỹ thuật – Cơ giới", "Trưởng đơn vị"],
  "mustChangePassword": false,
  "tabs": ["overview", "operations", "workforce"],
  "workforceScope": "own",
  "admin": []
}
```
- `department` là `null` khi tài khoản không thuộc phòng nào.
- **Mật khẩu**
  - Dài ≥ 10 ký tự, có ít nhất 1 chữ cái và 1 chữ số.
  - Mật khẩu mới phải khác mật khẩu hiện tại.
  - Thông báo lỗi bằng tiếng Việt.
- **Mật khẩu tạm:** server sinh, dài 12 ký tự, có chữ và số, không dùng các ký tự dễ nhầm `0 O 1 l I`.

## 6. Endpoints quản trị
| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/admin/departments` | admin:users | | `[{ "code", "name" }]` |
| `GET /api/admin/users?search=` | admin:users | | `UserSummaryDto[]` (tìm theo userName/fullName, không phân biệt hoa thường) |
| `POST /api/admin/users` | admin:users | `{ "userName", "fullName", "departmentCode", "roleIds" }` | 201 `{ "user": UserSummaryDto, "temporaryPassword" }` |
| `PUT /api/admin/users/{id}` | admin:users | `{ "fullName", "departmentCode", "roleIds" }` | 200 `UserSummaryDto` |
| `POST /api/admin/users/{id}/reset-password` | admin:users | | 200 `{ "temporaryPassword" }` |
| `POST /api/admin/users/{id}/disable` | admin:users | | 204 |
| `POST /api/admin/users/{id}/enable` | admin:users | | 204 (gỡ cả khoá tạm) |
| `GET /api/admin/permissions` | admin:roles | | `[{ "code", "group", "name" }]` theo bảng mục 4 |
| `GET /api/admin/roles` | admin:users **hoặc** admin:roles | | `RoleDto[]` |
| `POST /api/admin/roles` | admin:roles | `{ "name", "description", "permissions" }` | 201 `RoleDto` |
| `PUT /api/admin/roles/{id}` | admin:roles | như POST | 200 `RoleDto` |
| `DELETE /api/admin/roles/{id}` | admin:roles | | 204 |
| `GET /api/admin/audit` | admin:audit | query ở mục 7 | `{ "items": AuditDto[], "total" }` |

```json
// UserSummaryDto
{
  "id": "6f1c0a…",
  "userName": "tp.kythuat",
  "fullName": "Nguyễn Văn A",
  "department": { "code": "KTVT", "name": "Kỹ thuật – Vật tư" },
  "roles": [{ "id": "…", "name": "Trưởng đơn vị" }],
  "status": "active",
  "mustChangePassword": false,
  "lastLoginAt": "2026-12-16T13:05:00Z"
}
// RoleDto
{ "id": "…", "name": "Trưởng đơn vị", "description": "…", "permissions": ["tab:workforce:own"], "userCount": 3, "system": false }
```

**Trạng thái tài khoản (`status`)**
- `disabled`: Admin đã khoá.
- `locked`: đang bị khoá tạm vì nhập sai mật khẩu.
- `active`: các trường hợp còn lại.

`lastLoginAt` là `null` nếu tài khoản chưa đăng nhập lần nào.

**Validate (400 `validation`)**

*Tài khoản*

| Trường | Quy tắc |
|---|---|
| `userName` | 3–32 ký tự `[a-z0-9._-]`. Server tự chuyển về chữ thường. Không đổi được sau khi tạo. |
| `fullName` | 1–100 ký tự, tính sau khi trim |
| `departmentCode` | `null` hoặc một mã có trong mục 3 |
| `roleIds` | Có ít nhất 1 vai trò, và vai trò nào cũng phải tồn tại |

Nếu tài khoản có vai trò chứa `tab:workforce:own` mà `departmentCode` là null, trả lỗi `errors.departmentCode`.

*Vai trò*

| Trường | Quy tắc |
|---|---|
| `name` | 2–64 ký tự |
| `description` | ≤ 200 ký tự |
| `permissions` | Phải nằm trong danh mục quyền. Không được có đồng thời `tab:workforce:all` và `tab:workforce:own`. |

**Xung đột (409)**

| code | Khi nào |
|---|---|
| `username_taken` | userName đã có người dùng |
| `role_name_taken` | Tên vai trò bị trùng, không phân biệt hoa thường |
| `role_in_use` | Xoá vai trò vẫn còn người dùng |
| `system_role` | Xoá vai trò hệ thống, hoặc bỏ `admin:users` hay `admin:roles` khỏi nó |
| `last_admin` | Thao tác làm hệ thống không còn tài khoản đang hoạt động nào giữ vai trò hệ thống, như khoá tài khoản hoặc gỡ vai trò |
| `self_action` | Admin tự khoá mình, hoặc tự đặt lại mật khẩu của mình. Đổi mật khẩu của mình thì dùng change-password. |

Đổi vai trò hoặc phòng ban **không** huỷ phiên của người dùng; quyền mới có hiệu lực trong ≤ 1 phút.

## 7. Nhật ký
`GET /api/admin/audit?from=2026-12-01&to=2026-12-16&user=kythuat&action=login&page=1&pageSize=50`

**Tham số**
- `from`, `to`:
  - định dạng `yyyy-MM-dd`, tính theo giờ Việt Nam (UTC+7);
  - lấy cả ngày đầu và ngày cuối;
  - mặc định là 7 ngày gần nhất.
- `user`: tìm userName có chứa chuỗi này, không phân biệt hoa thường.
- `action`: khớp đúng, hoặc khớp tiền tố trước dấu chấm. Ví dụ `login` khớp `login.failure`.
- `page` ≥ 1; `pageSize` từ 1 đến 100, mặc định 50. Kết quả sắp mới nhất trước.

**Kết quả:** `AuditDto = { "at", "userName", "action", "detail", "ip" }`.
- `detail` viết bằng tiếng Việt và không bao giờ chứa mật khẩu.
- Đăng nhập sai với userName không tồn tại vẫn được ghi, với `userName` là chuỗi người dùng đã gõ.

| action | Nhãn tiếng Việt (cho FE) |
|---|---|
| login.success | Đăng nhập |
| login.failure | Đăng nhập thất bại |
| login.locked | Tạm khoá do nhập sai |
| logout | Đăng xuất |
| password.change | Đổi mật khẩu |
| user.create | Tạo tài khoản |
| user.update | Sửa tài khoản |
| user.reset_password | Đặt lại mật khẩu |
| user.disable | Khoá tài khoản |
| user.enable | Mở khoá tài khoản |
| role.create | Tạo vai trò |
| role.update | Sửa vai trò |
| role.delete | Xoá vai trò |
| view.workforce | Xem Nhân sự & Lương |
| view.finance | Xem Tài chính |

## 8. Dashboard theo quyền
- `GET /api/meta`: cần đăng nhập, shape không đổi.
- `GET /api/dashboard/{tab}` kiểm tra theo thứ tự sau:
  1. 401;
  2. 403 `must_change_password`;
  3. 404 nếu tab không tồn tại;
  4. 403 `forbidden_tab`;
  5. 400 nếu kỳ sai.

  Gọi tab workforce hoặc finance thành công thì ghi `view.workforce` hoặc `view.finance`, kèm kỳ và phạm vi.

**`DashboardDto`**

- Từ phase 1, `alerts` là **toàn bộ** cảnh báo, không còn bị cắt còn 7. Thứ tự: nghiêm trọng trước, rồi tới mục lệch nhiều theo % so với mục tiêu hoặc ngưỡng. Giao diện hiện 7 mục đầu, kèm nút "Xem thêm N mục".
- Phase 2 thêm một trường:

| Trường | Ý nghĩa |
|---|---|
| `scope: { departmentCode, departmentName } \| null` | Khác null khi `workforceScope = "own"` và response có số nhân sự hoặc lương. Đó là tab workforce, và tab overview nếu còn KPI payroll. |

**Lọc theo quyền**

Tất cả đều làm ở server, trước khi tính.

*Overview:*
- Chỉ giữ KPI nào có màn gốc được phép:

  | Màn gốc | KPI |
  |---|---|
  | throughput | teu, vessel_calls |
  | operations | gcr, port_stay |
  | finance | revenue, profit |
  | workforce | payroll, teu_per_worker |

- Báo cáo `ov_teu` cần quyền throughput; `ov_profit` cần quyền finance.
- Cảnh báo:
  - cảnh báo KPI chỉ có khi KPI đó được giữ;
  - cảnh báo ô bãi và cảnh báo cẩu cần quyền operations.

*Phạm vi `own`:*
- Mọi số nhân sự và lương được tính trên các dòng của phòng mình, ở cả tab workforce và overview. Lọc ở một điểm duy nhất, trước khi tổng hợp.
- Bỏ KPI `payroll_per_teu` và `teu_per_worker`.
- Bỏ báo cáo `wf_productivity`, `wf_payroll_per_teu`, `wf_dept`, `wf_overtime`. Chỉ giữ `wf_structure`.
- `target` là null, vì kế hoạch chỉ có ở cấp cảng; vì thế cũng không có cảnh báo KPI.
- `previous` (so cùng kỳ) tính trên dữ liệu của phòng mình.
- **Response không được chứa tên hay mã của phòng khác.**

*Tài chính:* dòng chi phí "Nhân công" vẫn là tổng toàn cảng. Đây là rủi ro đã nêu và đã được chấp nhận.

## 9. Tài khoản demo (chỉ ở Development)
**Mật khẩu**
- Sinh ngẫu nhiên ở lần seed đầu.
- Ghi vào `backend/DvpDashboard.Api/App_Data/demo-accounts.txt`, file này gitignore.
- Cấu hình `Seed:DemoPassword` (tuỳ chọn) đặt cùng một mật khẩu cho mọi tài khoản demo. Test dùng cách này.

| userName | Phòng | Vai trò | Thấy |
|---|---|---|---|
| admin | — | Quản trị hệ thống | Chỉ các trang quản trị |
| bgd | — | Ban Giám đốc | 5 màn, lương mọi phòng |
| tp.khaithac | KTCT | Khai thác, Trưởng đơn vị | Overview, throughput, operations, workforce (KTCT) |
| tp.kythuat | KTVT | Kỹ thuật – Cơ giới, Trưởng đơn vị | Overview, operations, workforce (KTVT) |
| tp.taichinh | TCKT | Tài chính – Kế toán, Trưởng đơn vị | Overview, finance, workforce (TCKT) |
| nhansu | HCNS | Nhân sự | Overview, workforce (mọi phòng) |

**Production**
- Không seed tài khoản demo.
- Tạo `admin` từ `Seed:AdminPassword` (biến môi trường `Seed__AdminPassword`), với `mustChangePassword = true`.
- Chưa có tài khoản nào mà cũng thiếu cấu hình này thì dừng khởi động và báo lỗi rõ ràng.

## 10. Route frontend
| Đường dẫn | Màn | Điều kiện |
|---|---|---|
| `/dang-nhap` | Đăng nhập (không có khung) | Chưa đăng nhập. Đã đăng nhập thì chuyển về trang đầu. |
| `/doi-mat-khau` | Đổi mật khẩu (không có khung) | Đã đăng nhập. Khi bị bắt đổi thì không có nút huỷ. |
| `/tong-quan`, `/san-luong`, `/khai-thac`, `/nhan-su`, `/tai-chinh` | 5 màn số liệu | Có quyền với tab tương ứng |
| `/quan-tri/tai-khoan`, `/quan-tri/vai-tro`, `/quan-tri/nhat-ky` | Quản trị | Lần lượt cần `admin` users, roles, audit |
| `/khong-co-quyen` | "Bạn không có quyền xem màn này" | |
| `''` và `**` | Chuyển về trang đầu | |

**Trang đầu** chọn theo thứ tự sau:
1. Tab đầu tiên trong `me.tabs`.
2. Nếu không có tab nào: trang quản trị đầu tiên được phép.
3. Nếu cũng không có quyền quản trị: `/khong-co-quyen`.

**Chuyển trang và giữ trạng thái**
- **Đăng nhập thành công:** điều hướng cứng (`location.assign`) tới `returnUrl` hoặc trang đầu, để xoá sạch state của phiên trước.
  - `returnUrl` chỉ hợp lệ khi bắt đầu bằng `/`, không bắt đầu bằng `//` hay `/\`, và không trỏ về `/dang-nhap`.
- **Đăng xuất:** gọi logout, xong thì `location.assign('/dang-nhap')`.
- **Gặp 401** (trừ khi gọi login hoặc me): chuyển sang `/dang-nhap?returnUrl=<url hiện tại>`.
- **Gặp 403 `must_change_password`:** chuyển sang `/doi-mat-khau`.
- **Gặp 403 khác:** tải lại `me` để menu cập nhật đúng quyền.
