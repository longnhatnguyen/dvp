# Contract: đăng nhập, phân quyền, dashboard theo quyền (v1.8)

CR7 là chủ contract. MODRIC (backend) và NEYMAR (frontend) làm đúng contract này. Thấy sai hoặc thiếu thì báo CR7, không tự đổi.

**v1.8 (17/12/2026, bám Function List "Lũy kế từ đầu tháng, đầu quý, đầu năm").** Chỉ thêm:
- Kiểu kỳ `mtd` (lũy kế từ đầu tháng) và `qtd` (lũy kế từ đầu quý), tham số `date`, cách làm như `ytd` (mục 15.1–15.5). Khác `ytd`: có `compare=prev`.
- `MetaDto.periodTypes` thêm `"mtd"`, `"qtd"` (giữa `"year"` và `"ytd"`). FE đổi chữ "Lũy kế" của `ytd` thành "Lũy kế năm".
- `period.label` của `ytd` đổi thành "Lũy kế năm 01/01–15/12/2026" cho khớp.

**v1.7 (17/12/2026, bám Function List: module Container, RoRo; kỳ ngày/tuần/tuỳ chọn/lũy kế; so kỳ trước).** Chỉ thêm, trừ 3 điểm FE phải sửa (đánh dấu ⚠):
- Màn mới `roro` (module RoRo): `GET /api/dashboard/roro`, cùng dạng `DashboardDto`. KPI `roro_units`, `roro_tonnes`, `roro_calls`, `roro_units_per_call`; báo cáo `rr_units`, `rr_tonnes`, `rr_calls`, `rr_mix`, `rr_operators` (mục 8, 12.2). Quyền: tạm dùng `tab:throughput`; phân quyền 3 cấp module → báo cáo → thao tác làm ở phase 3. `me.tabs` thêm `"roro"` ngay sau `"throughput"` (mục 4).
- Module Container = màn `throughput` + `operations` (giữ endpoint). ⚠ `tp_roro_units`, `tp_roro_tonnes` bỏ khỏi `throughput`, thay bằng báo cáo của màn `roro`.
- ⚠ Tổng quan chỉ còn Container và RoRo: KPI `teu`, `vessel_calls`, `bph`, `port_stay`, `roro_units`, `roro_tonnes`; báo cáo `ov_teu`, `ov_roro_units` (mới). Bỏ `revenue`, `teu_per_worker` khỏi Tổng quan (vẫn có ở màn Tài chính, Nhân sự; hai màn này FE để "Đang phát triển", endpoint giữ nguyên).
- Kỳ báo cáo thêm `day`, `week` (tuần ISO, thứ 2 – chủ nhật), `ytd` (lũy kế từ 01/01), `custom` (`from`–`to`, tối đa 366 ngày). `realtime`, `shift` (theo ca): 400 "Đang phát triển". Tham số mới `date`, `from`, `to` (mục 15).
- So sánh: `compare=prev` (kỳ trước liền kề) bên cạnh `yoy`; `plan` vẫn xử lý như `yoy` (chưa có kế hoạch, FE ghi "So kế hoạch: Đang phát triển"). `DashboardDto` thêm `compareStart`, `compareEnd`, `axis`; `PeriodDto` thêm `basis`; `MetaDto` thêm `periodTypes`, `compareModes`, `maxCustomDays` (mục 15).
- Cách gom số: kỳ tháng/quý/năm/lũy kế theo kỳ ghi nhận của chuyến; kỳ ngày/tuần/tuỳ chọn theo ngày tác nghiệp. Khoảng dừng giữa tháng (kỳ đang lũy kế, kỳ so sánh của nó) chỉ tính tác nghiệp tới ngày cuối khoảng, nên so cùng kỳ của tháng đang chạy không còn lấy trọn tháng năm trước (mục 15.3).
- Biểu đồ theo thời gian: kỳ ngắn (ngày, tuần, tuỳ chọn ≤ 62 ngày) có trục theo ngày; còn lại theo tháng (mục 15.4).
- Sửa lỗi so cùng kỳ của kỳ đang lũy kế: v1.6 so 01–17/12/2026 với trọn 12/2025 (ô Sản lượng ra −37,2%). Từ v1.7 kỳ so sánh, cả cột tháng đang chạy trên biểu đồ và đường so sánh của nó, chỉ lấy tới cùng ngày (mục 15.3, 15.4). Áp cho tháng, quý, năm, lũy kế, tuỳ chọn.
- Làm rõ (không đổi): tháng đã đồng bộ phủ mà TOS không có tác nghiệp thì số đếm/tổng là `0`, số chia (`bph`, `teu_per_call`…) là `null` vì mẫu bằng 0. `null` của số đếm chỉ có khi chưa phủ (mục 8).

**v1.6 (17/12/2026, phase 2b plan 261217-1500): bỏ hết số mock, mọi số lấy từ TOS đã đồng bộ.** Có thay đổi phá vỡ (FE phải sửa):
- Mọi KPI và báo cáo đọc số TOS đã đồng bộ (mục 12). KPI và báo cáo không có nguồn trong TOS bị **bỏ khỏi response** (không trả null hay 0); danh sách ở mục 13 "Chờ nguồn dữ liệu". Bảng giữ/bỏ từng KPI, báo cáo: mục 8.
- Không còn kế hoạch: `compare=plan` vẫn nhận nhưng xử lý như `yoy`, response luôn `compare = "yoy"`. KPI không có kế hoạch; chỉ 2 KPI có ngưỡng cố định (`empty_ratio`, `berth_occupancy`) còn `target` (`targetSource = "fixed"`). Cảnh báo chỉ còn loại vượt ngưỡng cố định (mục 8).
- `simulated` luôn `false`; `source` luôn `"tos"`. Các trường giữ lại để FE cũ không vỡ, FE nên bỏ nhãn mock.
- Giới hạn kỳ báo cáo chỉ theo các lần đồng bộ thành công (mục 8).
- `tab:workforce:own`: nhân sự TOS không có phòng ban, nên màn Nhân sự trả trống cho phạm vi `own` (mục 8).
- Danh mục phòng ban (mục 3) là danh mục cố định, seed theo mã, không phải số liệu.
- Nhật ký (mục 7) lọc được nhiều `action` một lúc (cách nhau bằng dấu phẩy). Không phá vỡ: một action như cũ vẫn chạy.
- Phân trang chung `{ items, total, page, pageSize }` (mục 14) cho nhật ký (mục 7), lịch sử đồng bộ và danh sách chuyến (mục 12.1). `GET /api/sync/runs` và `GET /api/sync/vessels` đổi dạng response.
- Đồng bộ thêm cổng, lưu bãi, doanh thu, chấm công; `FirstSyncFrom` = 01/12/2024; KPI chỉ có số khi đã đồng bộ phủ từ đầu tháng liền trước kỳ (mục 12).

**v1.5.2 (17/12/2026, CR7 chốt sau FE phase 2).** (a) Nhãn mock: cả màn là mock thì một chip "Số mock" ở đầu trang; màn lẫn số TOS và mock thì chip "Có số mock" ở đầu trang cộng nhãn nhỏ trên đúng khối còn mock (kể cả cảnh báo `source = "mock"` và kế hoạch `targetSource = "mock"`). (b) Mục 10 thêm route `/quan-tri/dong-bo`, `/quan-tri/ky-ghi-nhan` và quy tắc trang đầu cho người chỉ có `data:sync`. (c) Dòng "Cập nhật lúc" ở Tổng quan chỉ hiện khi màn có KPI nguồn TOS.

**v1.5.1 (17/12/2026).** KPI có `source = "tos"` mà `targetSource = "mock"` trả `status = "none"` (không đánh giá): không tô màu tốt/xấu so với kế hoạch giả. `target` vẫn trả để giao diện hiện kèm nhãn mock. Kiểu của `status` không đổi (mục 8).

**v1.5 (17/12/2026), sau review VAN_DIJK phase 2.** Các thay đổi:
- `AlertDto.source`. Không sinh cảnh báo "so với kế hoạch" cho KPI có số TOS, vì kế hoạch còn là mock (mục 8).
- Giới hạn cuối của kỳ báo cáo = max(ngày cuối của số mock, ngày cuối đã đồng bộ TOS). Màn mock xem kỳ vượt quá số mock thì trả 200 với số rỗng, không trả 400 (mục 8).
- KPI TOS chỉ có số khi các lần đồng bộ thành công phủ **toàn bộ** khoảng ngày của kỳ, tính tới ngày cuối có dữ liệu (mục 8).
- `VesselVisitDto`: `teu`, `boxes`, `roroUnits` thành nullable; thêm `roroTonnes`. Các trường số null khi người gọi không có `tab:throughput` (mục 12.3).
- Kỳ sửa tay: chấp nhận thêm mọi tháng nằm trong khoảng từ tháng tác nghiệp đầu tới tháng tác nghiệp cuối của chuyến (mục 12.3).
- `SyncRunDto.error` chỉ còn loại lỗi và mã lỗi (mục 12.1).
- `from` mặc định không bao giờ lớn hơn `to` (mục 12.1).

**v1.4 (17/12/2026), phase 2 plan 261217-1500: đồng bộ TOS.** Chỉ thêm, không bỏ trường nào:
- Quyền mới `data:sync` (mục 4), seed cho vai trò hệ thống. `MeDto.canSyncData` (mục 5).
- Mục 12 mới: API đồng bộ TOS, lịch sử đồng bộ, kỳ ghi nhận chuyến tàu; định nghĩa số liệu.
- `MetaDto.lastSyncAt`; `DashboardDto.lastSyncAt`; `KpiValueDto.source`, `KpiValueDto.targetSource`; `ReportDto.source` (mục 8). `simulated` đổi nghĩa: `true` khi response còn ít nhất 1 khối mock.
- Màn Sản lượng và KPI sản lượng ở Tổng quan đọc số TOS đã đồng bộ. Báo cáo `tp_mix` đổi nhóm; thêm `tp_roro_units`, `tp_roro_tonnes` (mục 8, 12).
- Nhật ký thêm `sync.tos`, `vessel.period` (mục 7).

**v1.3 (17/12/2026), sau review VAN_DIJK I1-bis.** Không thêm mã hay trường nào, chỉ đổi điều kiện của 409 `temporary_password` (mục 6):
- Chặn theo *người cấp* mật khẩu hiện tại, không theo `mustChangePassword`. Trước đây trợ lý (chỉ có `admin:users`) tự đăng nhập bằng mật khẩu tạm, đổi sang mật khẩu của mình là `mustChangePassword = false` và vượt được chặn.
- Ngược lại, mật khẩu tạm do người giữ vai trò hệ thống cấp không còn bị chặn.

**v1.2 (17/12/2026), sau review VAN_DIJK I1.** Chỉ thêm 1 mã lỗi:
- 409 `temporary_password`: không cấp quyền `admin:*` cho tài khoản còn dùng mật khẩu tạm, qua gán vai trò hay qua thêm quyền vào vai trò (mục 1, 6).

**v1.1 (16/12/2026), sau báo cáo UX.** Chỉ thêm, không đổi hay bỏ trường nào của v1:
- `retryAfterSeconds` cho `locked_out` và `rate_limited`; 429 có header `Retry-After` (mục 1, 5).
- `AlertDto` thêm các trường số; `detail` của KPI dạng % ghi chênh lệch bằng "điểm %"; `ReportDto.kpiCode` (mục 8).
- `/dang-nhap?reason=expired` (mục 10).
- Mục 11 mới: quy tắc định dạng số tiền, giống nhau ở BE và FE.
- Làm rõ sau phản biện của MODRIC: 415 `unsupported_media_type` và 409 `concurrency_conflict` (mục 1, 6); login không bị chặn khi phải đổi mật khẩu (mục 2); vai trò mẫu chỉ seed ở lần chạy đầu (mục 4); reset-password gỡ khoá tạm (mục 6); phạm vi cảnh báo KPI (mục 8); seed admin ở Development (mục 9).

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
| 401 | `locked_out` | Đang bị khoá tạm vì nhập sai nhiều lần. Có `retryAfterSeconds`. |
| 401 | `disabled` | Tài khoản bị khoá. Ở login chỉ báo khi mật khẩu đúng. Phiên đang mở của tài khoản bị khoá cũng nhận mã này ở mọi API. |
| 403 | `must_change_password` | Phải đổi mật khẩu trước |
| 403 | `forbidden` | Thiếu quyền quản trị |
| 403 | `forbidden_tab` | Không có quyền xem màn này |
| 404 | `not_found` | |
| 409 | `username_taken`, `role_name_taken`, `role_in_use`, `system_role`, `last_admin`, `self_action`, `concurrency_conflict`, `temporary_password` | Xem mục 6 |
| 409 | `sync_running` | (v1.4) Đang có một lần đồng bộ TOS chạy. Xem mục 12 |
| 502 | `sync_failed` | (v1.4) Đọc TOS hoặc ghi số đồng bộ lỗi; lần chạy được ghi `failed`. Xem mục 12 |
| 415 | `unsupported_media_type` | Body không phải `application/json` |
| 429 | `rate_limited` | Một IP gửi quá nhiều lần đăng nhập trong 1 phút, hoặc một người dùng gọi `/api/dashboard/*` và `/api/meta` quá `RateLimit:ApiPerMinute` (mặc định 300) trong 1 phút. Có `retryAfterSeconds` và header `Retry-After`. |

**`retryAfterSeconds`** (từ v1.1): extension của ProblemDetails, số nguyên ≥ 1, số giây còn phải chờ, làm tròn lên.
- `locked_out`: tính bằng `LockoutEnd` trừ thời điểm hiện tại.
- `rate_limited`: lấy từ metadata `RetryAfter` của lease trong `OnRejected`. Header `Retry-After` mang cùng giá trị.
- FE ghi "Thử lại sau N phút" (làm tròn lên theo phút) hoặc "sau N giây" khi dưới 1 phút. Thiếu trường này thì chỉ hiện `title`.

## 2. Phiên và CSRF
- **Cookie phiên `dvp.auth`**
  - HttpOnly, SameSite=Strict.
  - Secure: ở Development theo request, ở Production luôn bật.
  - Hết hạn trượt 60 phút. Không có "ghi nhớ đăng nhập".
- **Làm mới quyền**
  - Claims được làm mới ít nhất mỗi phút (security stamp), nên đổi quyền có hiệu lực trong ≤ 1 phút.
  - Khoá tài khoản có hiệu lực ngay ở request kế tiếp: mọi request đã đăng nhập đều kiểm trạng thái khoá. Đặt lại mật khẩu huỷ phiên của người đó trong ≤ 1 phút.
  - Tài khoản đã bị khoá không bao giờ nhận được cookie mới: change-password trả 401 `disabled` và xoá cookie (VAN_DIJK C1: trước đây người bị khoá tự đổi mật khẩu trong 60 giây đầu là giữ được phiên).
  - Đăng xuất thu hồi phiên ở server: mọi phiên của người đó hết hiệu lực trong ≤ 1 phút, kể cả cookie đã bị sao lại.
- **XSRF**
  - Khi đã đăng nhập, `GET /api/auth/me` luôn đặt cookie `XSRF-TOKEN`: không HttpOnly, SameSite=Strict, Path=/.
  - Mọi POST/PUT/DELETE, trừ login, phải gửi header `X-XSRF-TOKEN` bằng giá trị cookie đó. Angular HttpClient tự làm việc này với URL tương đối.
- **Login:** `POST /api/auth/login` chỉ nhận `Content-Type: application/json`.
- **Bắt đổi mật khẩu:** khi `mustChangePassword = true`, chỉ gọi được 4 API sau; mọi API khác trả 403 `must_change_password`:
  - `POST /api/auth/login`: đăng nhập luôn được, vì chỉ thay phiên. Ví dụ trình duyệt còn cookie của A (đang bị bắt đổi), B đăng nhập thì B vào bình thường.
  - `GET /api/auth/me`
  - `POST /api/auth/change-password`
  - `POST /api/auth/logout`

## 3. Phòng ban
(v1.6) Danh mục cố định trong code (`Data/DepartmentCatalog.cs`), seed vào bảng `port.Departments` khi khởi động nếu thiếu mã nào, không bao giờ xoá hay sửa tên đã có. Dùng cho tài khoản (`departmentCode`) và phạm vi `tab:workforce:own`. Không phải số liệu, không lấy từ TOS.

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
| `tab:throughput` | Màn hình | Sản lượng (v1.7: mở cả màn RoRo, tạm tới phase 3) |
| `tab:operations` | Màn hình | Hiệu suất khai thác |
| `tab:finance` | Màn hình | Tài chính |
| `tab:workforce:all` | Nhân sự & Lương | Tất cả phòng ban |
| `tab:workforce:own` | Nhân sự & Lương | Chỉ phòng mình |
| `admin:users` | Quản trị | Quản lý tài khoản |
| `admin:roles` | Quản trị | Quản lý vai trò |
| `admin:audit` | Quản trị | Xem nhật ký |
| `data:sync` | Dữ liệu | Đồng bộ TOS, sửa kỳ ghi nhận (v1.4, tạm thời: phase 3 map sang mô hình 3 cấp) |

`data:sync` không phải quyền `admin:*`: không chịu các luật riêng của quyền quản trị ở mục 6, không mở thêm tab nào.

Quyền hiệu lực của một tài khoản là hợp quyền của mọi vai trò nó có:
- `workforceScope`:
  - `"all"` nếu có `tab:workforce:all`;
  - `"own"` nếu có `tab:workforce:own` **và** tài khoản có phòng ban;
  - `null` nếu không rơi vào hai trường hợp trên.
- `tabs`, theo thứ tự `overview, throughput, roro, operations, workforce, finance`:
  - `overview` có khi tài khoản có ít nhất 1 màn số liệu khác;
  - `roro` (v1.7) có khi có `tab:throughput` (tạm thời, tới phase 3 phân quyền theo module);
  - `workforce` có khi `workforceScope` khác null.
- `admin`: tập con của `["users","roles","audit"]`, lấy từ các quyền `admin:*`.

DB đã có từ trước v1.4: migration thêm `data:sync` một lần cho mọi vai trò hệ thống. Admin gỡ đi thì không tự thêm lại.

Vai trò mẫu chỉ được seed ở lần chạy đầu, khi bảng vai trò còn rỗng. Sau đó admin sửa quyền, đổi tên hay xoá vai trò thì lần khởi động sau không tạo lại, để vai trò quyền rộng không tự sống lại. Tài khoản admin và demo vẫn seed theo `userName`.

| Vai trò | Quyền | Hệ thống |
|---|---|---|
| Quản trị hệ thống | admin:users, admin:roles, admin:audit, data:sync | ✓ |
| Ban Giám đốc | tab:throughput, tab:operations, tab:finance, tab:workforce:all | |
| Khai thác | tab:throughput, tab:operations | |
| Kỹ thuật – Cơ giới | tab:operations | |
| Tài chính – Kế toán | tab:finance | |
| Nhân sự | tab:workforce:all | |
| Trưởng đơn vị | tab:workforce:own | |

## 5. Endpoints đăng nhập
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `POST /api/auth/login` | `{ "userName", "password" }` | 200 `MeDto`, đặt cookie phiên | 400 validation, 401 invalid_credentials / locked_out / disabled, 429. `locked_out` và 429 có `retryAfterSeconds` (mục 1). |
| `POST /api/auth/logout` | (rỗng) | 204, xoá cookie | 400 xsrf_invalid |
| `GET /api/auth/me` | | 200 `MeDto` và đặt `XSRF-TOKEN` | 401 |
| `POST /api/auth/change-password` | `{ "currentPassword", "newPassword" }` | 204. Cấp lại cookie với `mustChangePassword=false` | 400 validation (`errors.currentPassword` hoặc `errors.newPassword`); 401 `disabled`; 401 `locked_out` khi sai mật khẩu hiện tại quá số lần, tính chung bộ đếm với login |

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
  "admin": [],
  "canSyncData": false
}
```
- `department` là `null` khi tài khoản không thuộc phòng nào.
- `canSyncData` (v1.4): có quyền `data:sync`. FE hiện nút "Đồng bộ" và màn kỳ ghi nhận khi là `true`.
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
| `PUT /api/admin/users/{id}` | admin:users | `{ "fullName", "departmentCode", "roleIds", "concurrencyStamp" }` | 200 `UserSummaryDto` |
| `POST /api/admin/users/{id}/reset-password` | admin:users | | 200 `{ "temporaryPassword" }`. Gỡ cả khoá tạm, để mật khẩu tạm dùng được ngay. |
| `POST /api/admin/users/{id}/disable` | admin:users | | 204 |
| `POST /api/admin/users/{id}/enable` | admin:users | | 204 (gỡ cả khoá tạm) |
| `GET /api/admin/permissions` | admin:roles | | `[{ "code", "group", "name" }]` theo bảng mục 4 |
| `GET /api/admin/roles` | admin:users **hoặc** admin:roles | | `RoleDto[]` |
| `POST /api/admin/roles` | admin:roles | `{ "name", "description", "permissions" }` | 201 `RoleDto` |
| `PUT /api/admin/roles/{id}` | admin:roles | như POST, thêm `concurrencyStamp` | 200 `RoleDto` |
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
  "lastLoginAt": "2026-12-16T13:05:00Z",
  "concurrencyStamp": "3f0c…"
}
// RoleDto
{ "id": "…", "name": "Trưởng đơn vị", "description": "…", "permissions": ["tab:workforce:own"], "userCount": 3, "system": false, "concurrencyStamp": "9a1e…" }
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
| `temporary_password` | (v1.2, đổi điều kiện ở v1.3) Cấp quyền `admin:*` cho tài khoản có mật khẩu do người **không** giữ vai trò hệ thống cấp: gán vai trò có quyền `admin:*` cho tài khoản đó (PUT tài khoản), hoặc thêm quyền `admin:*` mới vào vai trò mà ít nhất 1 tài khoản đang giữ ở tình trạng này, tính cả tài khoản bị khoá (PUT vai trò). Mật khẩu "do người không giữ vai trò hệ thống cấp" khi lần tạo tài khoản hoặc lần đặt lại mật khẩu gần nhất do người đó làm. Người dùng tự đổi mật khẩu **không** gỡ tình trạng này: người cấp vẫn có thể chính là người đã đăng nhập và đổi. Gỡ bằng cách để người giữ vai trò hệ thống đặt lại mật khẩu tài khoản đó; sau đó cấp quyền được ngay, kể cả khi người dùng chưa đổi mật khẩu tạm. Tài khoản seed trên DB mới và tài khoản do người giữ vai trò hệ thống tạo không bị chặn. Ngoại lệ khi nâng cấp DB đã có: migration bật tình trạng này cho mọi tài khoản không giữ vai trò hệ thống mà còn `mustChangePassword`, kể cả tài khoản seed ngoài Development; admin hệ thống đặt lại mật khẩu là gỡ được. Lý do: người cấp mật khẩu biết mật khẩu đó; cấp quyền quản trị lúc này thì người cấp đăng nhập thay được (VAN_DIJK I1, I1-bis). FE hiện title: title nói rõ cần quản trị hệ thống đặt lại mật khẩu trước. `mustChangePassword` không đổi ý nghĩa. |
| `self_action` | Admin tự khoá mình, tự mở khoá mình, hoặc tự đặt lại mật khẩu của mình. Đổi mật khẩu của mình thì dùng change-password. |
| `concurrency_conflict` | `concurrencyStamp` gửi lên khác bản đang lưu, tức tài khoản hoặc vai trò đã bị người khác sửa sau khi form được mở; hoặc hai lần lưu chồng nhau. PUT thiếu `concurrencyStamp` trả 400 `validation`. Lý do: không có trường này, admin A lưu form cũ sẽ âm thầm cấp lại quyền mà admin B vừa gỡ. FE báo "Tài khoản vừa được người khác sửa", tải lại dữ liệu rồi cho làm lại. |

Đổi vai trò hoặc phòng ban **không** huỷ phiên của người dùng; quyền mới có hiệu lực trong ≤ 1 phút.

**Tài khoản và vai trò có quyền quản trị:** người thao tác phải đang giữ vai trò hệ thống, không thì 403 `forbidden`, khi:
- thao tác bất kỳ (sửa thông tin, đổi vai trò, khoá, mở khoá, đặt lại mật khẩu) lên một tài khoản đang giữ quyền `admin:*` nào đó;
- gán hoặc gỡ một vai trò có chứa quyền `admin:*`;
- tạo, sửa hoặc xoá một vai trò có chứa quyền `admin:*`, tính cả trước và sau khi sửa.

Lý do: tài khoản chỉ có `admin:users` không được tự nâng mình lên quản trị hệ thống, kể cả đường vòng là đặt lại mật khẩu của quản trị hệ thống rồi đăng nhập thay (VAN_DIJK N1). FE hiện các lựa chọn đó ở dạng chỉ đọc kèm lý do khi người đang đăng nhập không giữ vai trò hệ thống.

Chấp nhận: người có `admin:users` gán được vai trò số liệu (kể cả Ban Giám đốc) cho tài khoản thường, và người có `admin:roles` sửa được quyền `tab:*` của vai trò. Đó là bản chất của hai quyền này; nhật ký ghi lại mọi lần.

## 7. Nhật ký
`GET /api/admin/audit?from=2026-12-01&to=2026-12-16&user=kythuat&action=login&page=1&pageSize=50`

**Tham số**
- `from`, `to`:
  - định dạng `yyyy-MM-dd`, tính theo giờ Việt Nam (UTC+7);
  - lấy cả ngày đầu và ngày cuối;
  - mặc định là 7 ngày gần nhất.
- `user`: tìm userName có chứa chuỗi này, không phân biệt hoa thường.
- `action`: khớp đúng, hoặc khớp tiền tố trước dấu chấm. Ví dụ `login` khớp `login.failure`. (v1.6) Nhận nhiều mục cách nhau bằng dấu phẩy, ví dụ `action=login.failure,user.create`: kết quả là hợp các mục, mỗi mục khớp như trên. Mục rỗng (sau khi bỏ khoảng trắng) bỏ qua; tối đa 20 mục, quá thì 400 `validation`, `errors.action`. Một mục như trước vẫn chạy.
- `page`, `pageSize` (mặc định 50), `sort`, `dir` theo mục 14 (v1.6). `sort`: `at` (mặc định, `dir` mặc định `desc`), `userName`, `action`. Cùng giá trị sắp thì mới nhất trước.

**Kết quả** (v1.6): `{ items: AuditDto[], total, page, pageSize }` (mục 14); trước v1.6 chỉ có `items`, `total`. `AuditDto = { "at", "userName", "action", "detail", "ip" }`.
- `detail` viết bằng tiếng Việt và không bao giờ chứa mật khẩu.
- Đăng nhập sai với userName không tồn tại vẫn được ghi, với `userName` là chuỗi người dùng đã gõ, sau khi bỏ ký tự điều khiển và ký tự định dạng Unicode, cắt còn 64 ký tự.
- `view.workforce` và `view.finance`: cùng người, cùng IP, cùng kỳ, cùng phạm vi thì chỉ ghi 1 dòng mỗi 10 phút.
- `from`–`to` không hợp lệ hoặc dài hơn 366 ngày: 400 `validation`.

| action | Nhãn tiếng Việt (cho FE) |
|---|---|
| login.success | Đăng nhập |
| login.failure | Đăng nhập thất bại |
| login.locked | Tạm khoá do nhập sai |
| logout | Đăng xuất |
| password.change | Đổi mật khẩu |
| password.change_failed | Đổi mật khẩu thất bại |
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
| sync.tos | Đồng bộ TOS (v1.4) |
| vessel.period | Sửa kỳ ghi nhận chuyến tàu (v1.4) |

## 8. Dashboard theo quyền
- `GET /api/meta`: cần đăng nhập. `simulated` luôn `false` (v1.6).
- **Giới hạn kỳ báo cáo (v1.6):**
  - Ngày đầu (`meta.dataStart`): đầu tháng đầu tiên có thể có số đủ, tính từ ngày `E` = ngày sớm nhất trong `01/12/2024` và `from` của mọi lần đồng bộ thành công. `E` là ngày 1 thì tháng sau tháng chứa `E`; không thì tháng thứ hai sau tháng chứa `E` (vì một tháng cần cả tháng liền trước, xem "Độ phủ" dưới). Mặc định: `2025-01-01`.
  - Ngày cuối (`meta.dataEnd`): ngày `to` lớn nhất của các lần đồng bộ thành công; chưa đồng bộ lần nào thì hôm nay (giờ Việt Nam), mọi số là null.
  - `meta.defaultPeriod` và `DashboardDto.dataAsOf` theo ngày cuối. Kỳ chứa ngày cuối là kỳ lũy kế (`partial`).
  - Kỳ ngoài khoảng: 400 như cũ.
- **Độ phủ (v1.6, sửa N2):** số của một khoảng (kỳ, hoặc một tháng của biểu đồ) chỉ có khi hợp các khoảng đồng bộ thành công phủ liền từ **ngày 1 của tháng liền trước** ngày đầu khoảng tới ngày cuối khoảng (cắt ở ngày cuối có dữ liệu). Lý do: số theo tháng gom theo kỳ ghi nhận của chuyến, chuyến rời cầu tháng M có thể làm hàng từ tháng M−1. Thiếu một ngày cũng là chưa phủ: `value = null`, không phải 0. Áp chung cho mọi KPI, kể cả KPI theo ngày (cổng, doanh thu), để một quy tắc cho mọi thẻ.
- **So sánh (v1.7, thay v1.6):** `compare` nhận `yoy` (mặc định), `prev`, `plan` (xử lý như `yoy`); giá trị khác là 400. Chi tiết kỳ so sánh, nhãn, đường so sánh trên biểu đồ: mục 15.
- **Kiểu kỳ (v1.7):** `periodType` và tham số theo kiểu: mục 15. Độ phủ ở trên áp cho mọi kiểu kỳ, cả kỳ so sánh và từng ô của biểu đồ.
- `GET /api/dashboard/{tab}` kiểm tra theo thứ tự sau:
  1. 401;
  2. 403 `must_change_password`;
  3. 404 nếu tab không tồn tại;
  4. 403 `forbidden_tab`;
  5. 400 nếu kỳ sai.

  Gọi tab workforce hoặc finance thành công thì ghi `view.workforce` hoặc `view.finance`, kèm kỳ và phạm vi.
- Mỗi lần gọi chỉ trả số của kỳ được hỏi, cộng chuỗi cần cho biểu đồ của kỳ đó (12 tháng của năm chứa kỳ, năm trước để so, xu hướng 12 tháng của ô KPI). Đổi kỳ thì gọi lại.

**`DashboardDto`**

- `alerts` là toàn bộ cảnh báo, nghiêm trọng trước, rồi tới mục lệch nhiều theo % so với ngưỡng. Hàng "Cần chú ý" hiện 4 mục, kèm "+N mục".
- `scope: { departmentCode, departmentName } | null`: khác null khi `workforceScope = "own"` và tab là workforce (v1.6: kể cả khi màn trống, để FE giải thích lý do).
- `simulated`: luôn `false` (v1.6). `lastSyncAt`: giờ (UTC) lần đồng bộ thành công gần nhất, có ở mọi màn; null nếu chưa đồng bộ.
- `KpiValueDto.source`, `ReportDto.source`, `AlertDto.source`: luôn `"tos"` (v1.6).
- `KpiValueDto.target`: chỉ có ở KPI có ngưỡng cố định (`empty_ratio`, `berth_occupancy`), `targetSource = "fixed"`, `targetLabel = "Ngưỡng"`. KPI khác: `target = null`, `targetSource = null`, `status = "none"`.
- `KpiValueDto.previous`: số của kỳ so sánh (v1.7: `compareStart`–`compareEnd`, theo `compare`); null khi kỳ so sánh bắt đầu trước `dataStart` hoặc chưa phủ.

**KPI theo màn (v1.6, đổi ở v1.7).** Định nghĩa đầy đủ ở mục 12.2. Module Container = Sản lượng + Khai thác; module RoRo = màn `roro`.

| Màn | KPI giữ | KPI bỏ (lý do ở mục 13) |
|---|---|---|
| Tổng quan | (v1.7) `teu`, `vessel_calls`, `bph`, `port_stay`, `roro_units`, `roro_tonnes` | `gcr` (thay bằng `bph`), `profit`, `payroll`; (v1.7) `revenue`, `teu_per_worker`: Tổng quan chỉ còn Container và RoRo |
| RoRo (v1.7) | `roro_units`, `roro_tonnes`, `roro_calls`, `roro_units_per_call` | |
| Sản lượng | `teu`, `vessel_calls`, `boxes`, `teu_per_call`, `empty_ratio` | |
| Khai thác | `bph`, `port_stay`, `berth_occupancy`, `dwell_time`, `truck_turnaround` | `gcr`, `yard_occupancy`, `equipment_availability` |
| Nhân sự | `headcount`, `teu_per_worker` | `payroll`, `avg_income`, `payroll_per_teu`, `overtime_hours` |
| Tài chính | `revenue`, `revenue_per_teu` | `cost`, `profit`, `margin`, `cost_per_teu` |

**Báo cáo theo màn (v1.6).**

| Màn | Báo cáo | Thay đổi |
|---|---|---|
| Tổng quan | `ov_teu` → teu, `ov_roro_units` → roro_units (v1.7) | Bỏ `ov_profit` |
| Sản lượng | `tp_monthly` → teu, `tp_mix`, `tp_lines`, `tp_calendar`, `tp_calls` → vessel_calls | (v1.7) Bỏ `tp_roro_units`, `tp_roro_tonnes`: sang màn RoRo |
| RoRo (v1.7) | `rr_units` → roro_units, `rr_tonnes` → roro_tonnes, `rr_calls` → roro_calls, `rr_mix`, `rr_operators` | Mới. `rr_units`, `rr_tonnes`, `rr_calls` là `bar-vs-line`. `rr_mix` là `segments`: nhóm "Số xe" (xe) và "Khối lượng" (tấn), mỗi nhóm "Nhập" / "Xuất". `rr_operators` là `hbar` theo hãng (`OprID`), số xe, trả **đủ** mọi hãng sắp giảm dần (FE tự lấy Top 5 + "Khác"); cột bảng "Tỷ trọng" (%), "Khối lượng" (tấn), "Lượt tàu" (lượt) |
| Khai thác | `op_productivity` → bph, `op_vessel_time` → port_stay, `op_occupancy` → berth_occupancy, `op_dwell` → dwell_time (mới), `op_truck` → truck_turnaround (mới) | `op_productivity` thành `bar-vs-line` một KPI (trước là 2 đường gcr, bph). `op_vessel_time` còn 2 phần "Chờ cầu", "Làm hàng tại cầu". `op_occupancy` thành `bar-vs-line` một KPI (trước có thêm bãi). Bỏ `op_cranes`, `op_yard`, `op_equipment` |
| Nhân sự | `wf_productivity` → teu_per_worker, `wf_headcount` → headcount (mới) | Bỏ `wf_payroll_per_teu`, `wf_structure`, `wf_dept`, `wf_overtime` |
| Tài chính | `fn_revenue` → revenue, `fn_unit` → revenue_per_teu | `fn_unit` thành `bar-vs-line` một KPI. Bỏ `fn_profit`, `fn_waterfall`, `fn_revenue_mix`, `fn_cost_mix` |

Chưa gán `kpiCode`: `tp_mix`, `tp_lines`, `tp_calendar`, `rr_mix`, `rr_operators`.

**`AlertDto`** (v1.1). Giữ nguyên các trường. (v1.6) Chỉ còn cảnh báo KPI vượt ngưỡng cố định: `empty_ratio` (ngưỡng 25%, cảnh báo tới 27%, quá nữa là nghiêm trọng) và `berth_occupancy` (ngưỡng 70%, cảnh báo tới 80%). `referenceKind = "threshold"`, `reportId = null`. Bỏ cảnh báo so kế hoạch, cảnh báo khu bãi, cảnh báo cẩu. Không có cảnh báo so cùng kỳ (chưa có ngưỡng được duyệt, xem câu hỏi mở).
- `detail`: KPI dạng % ghi chênh lệch bằng điểm %, ví dụ `"31,2% · ngưỡng 25,0% (+6,2 điểm %)"`.
- **FE:** có `value` và `reference` thì tự định dạng theo mục 11. Liên kết sâu theo `kpiCode` (khớp `report.kpiCode`).

**Lọc theo quyền**

Tất cả đều làm ở server, trước khi tính.

*Overview:* chỉ giữ KPI nào có màn gốc được phép.

| Màn gốc | KPI ở Tổng quan |
|---|---|
| throughput | teu, vessel_calls |
| roro (v1.7) | roro_units, roro_tonnes |
| operations | bph, port_stay |

- (v1.7) Bỏ dòng finance (`revenue`), workforce (`teu_per_worker`): Tổng quan chỉ còn Container và RoRo. Người chỉ có quyền Tài chính hoặc Nhân sự vẫn có tab `overview` (mục 4) nhưng Tổng quan trống (`kpis = []`, `reports = []`).
- Báo cáo `ov_teu` cần quyền throughput; `ov_roro_units` cần quyền xem màn `roro`.
- Cảnh báo sinh từ mọi KPI trong registry; giữ khi màn gốc của KPI được phép.

*Phạm vi `own` (v1.6):* số nhân sự lấy từ chấm công TOS (`PR_TIMEKEEPING_DATA`), bảng này không có phòng ban, chỉ có khối khai thác. Không lọc được theo phòng thì không trả số:
- màn workforce: `kpis = []`, `reports = []`, `scope` khác null;
- overview: không có KPI nhân sự nào (v1.7: Tổng quan không còn KPI nhân sự cho mọi phạm vi);
- không có cảnh báo nhân sự.
- Khi có nguồn nhân sự theo phòng (`IGREEN_QLNS`, mục 13) thì quay lại lọc theo phòng như trước v1.6.
- Response không bao giờ chứa tên hay mã của phòng khác.

## 9. Tài khoản demo (chỉ ở Development)
**Mật khẩu**
- Sinh ngẫu nhiên ở lần seed đầu.
- Ghi vào `backend/DvpDashboard.Api/App_Data/demo-accounts.txt`, file này gitignore.
- Cấu hình `Seed:DemoPassword` (tuỳ chọn) đặt cùng một mật khẩu cho mọi tài khoản demo. Test dùng cách này.
- Mật khẩu `admin` ở Development lấy theo thứ tự: `Seed:AdminPassword`, rồi `Seed:DemoPassword`, nếu không có thì sinh ngẫu nhiên và ghi vào cùng file trên.
- `mustChangePassword` của tài khoản seed: `false` ở Development, `true` ở mọi môi trường khác. Muốn thử luồng bắt đổi mật khẩu ở Development thì đặt lại mật khẩu một tài khoản từ trang quản trị.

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
| `/ro-ro` (v1.7) | Màn RoRo | Tab `roro` |
| `/quan-tri/tai-khoan`, `/quan-tri/vai-tro`, `/quan-tri/nhat-ky` | Quản trị | Lần lượt cần `admin` users, roles, audit |
| `/quan-tri/dong-bo`, `/quan-tri/ky-ghi-nhan` | Lịch sử đồng bộ, kỳ ghi nhận chuyến tàu (v1.5.2) | Cần `data:sync` (`me.canSyncData`) |
| `/khong-co-quyen` | "Bạn không có quyền xem màn này" | |
| `''` và `**` | Chuyển về trang đầu | |

**Trang đầu** chọn theo thứ tự sau:
1. Tab đầu tiên trong `me.tabs`.
2. Nếu không có tab nào: trang quản trị đầu tiên được phép (thứ tự tài khoản, vai trò, nhật ký, rồi `/quan-tri/dong-bo` nếu có `data:sync`).
3. Nếu cũng không có quyền quản trị: `/khong-co-quyen`.

**Chuyển trang và giữ trạng thái**
- **Đăng nhập thành công:** điều hướng cứng (`location.assign`) tới `returnUrl` hoặc trang đầu, để xoá sạch state của phiên trước.
  - `returnUrl` chỉ hợp lệ khi bắt đầu bằng `/`, không bắt đầu bằng `//` hay `/\`, và không trỏ về `/dang-nhap`.
- **Đăng xuất:** gọi logout, xong thì `location.assign('/dang-nhap')`.
- **Gặp 401** (trừ khi gọi login hoặc me): chuyển sang `/dang-nhap?returnUrl=<url hiện tại>`.
  - Từ v1.1: nếu trong phiên trang này đã tải được `me`, thêm `&reason=expired`. Trang đăng nhập khi đó ghi "Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại." thay vì để trống.
  - `reason` chỉ là tham số của FE; server không đọc. Giá trị lạ thì bỏ qua.
  - 401 `disabled` (phiên đang mở bị admin khoá): chuyển sang `/dang-nhap?reason=disabled`, ghi "Tài khoản của bạn đã bị khoá. Liên hệ quản trị hệ thống."
  - 401 `locked_out` từ change-password: không chuyển trang; hiện trong form kèm thời gian chờ.
- **Gặp 403 `must_change_password`:** chuyển sang `/doi-mat-khau`.
- **Gặp 403 khác:** tải lại `me` để menu cập nhật đúng quyền.

## 11. Định dạng số tiền (v1.1, BE và FE như nhau)
Áp dụng cho số có `format = "currency"`: ô KPI và bảng ở FE (`core/format.ts`, `formatParts`), chuỗi `detail` của cảnh báo ở BE (`Kpi/ValueFormat.cs`).

| Trị tuyệt đối | Hiển thị | Ví dụ |
|---|---|---|
| ≥ 999.950.000 | chia 1e9, đơn vị "tỷ" | 26.512.300.000 → "26,5 tỷ"; 999.960.000 → "1,00 tỷ" |
| ≥ 1.000.000 | chia 1e6, đơn vị "triệu" | 1.041.499 → "1,04 triệu" |
| nhỏ hơn | số nguyên đủ, đơn vị "đ" | 229.677 → "229.677 đ" |

- Mốc đổi sang "tỷ" là 999,95 triệu chứ không phải 1 tỷ, vì số sát 1 tỷ làm tròn lên sẽ thành "1.000,0 triệu".
- Chênh lệch giữa hai số tiền cũng theo bảng này. % và điểm % luôn tính từ giá trị thô, không từ số đã làm tròn.
- Sau khi chia: 2 chữ số thập phân nếu trị tuyệt đối nhỏ hơn 9,995, còn lại 1. Mốc 9,995 để 9,996 hiện "10,0" chứ không phải "10,00".
- Mục đích: hai số khác nhau không được hiện giống nhau. Trước v1.1, 1.041.499 và 1.046.261 đ/TEU cùng hiện "1,0 triệu".
- FE ghép đơn vị của KPI sau "tỷ"/"triệu", ví dụ "triệu đ/TEU". `detail` ở BE chỉ ghi "tỷ"/"triệu", vì câu đã nói rõ chỉ tiêu.
- Số đếm (TEU, lượt tàu, người) và số % không theo mục này; chúng dùng `decimals` của KPI.

## 12. Đồng bộ TOS (v1.4, mở rộng ở v1.6)
(v1.6) Mọi số của dashboard lấy từ TOS (`RTC_TEST`, chỉ đọc) về bảng tổng hợp trong DB dashboard. **Chỉ chạy khi người có quyền bấm**, chưa có lịch tự động. Mọi endpoint mục này cần `data:sync` (403 `forbidden` nếu thiếu).

### 12.1 Endpoints
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `POST /api/sync/tos` | `{ "from"?: "2025-01-01", "to"?: "2026-12-17" }` | 200 `SyncRunDto` (`status = "succeeded"`), sau khi chạy xong | 400 `validation` (`errors.from`/`errors.to`); 409 `sync_running`; 502 `sync_failed` |
| `GET /api/sync/runs?page=1&pageSize=20` | (v1.6) Mục 14. `pageSize` mặc định 20. `sort`: `startedAt` (mặc định, `desc`). `limit` cũ bị bỏ qua | 200 `SyncStatusDto` | 400 `validation` |
| `GET /api/sync/vessels?month=2026-11&operator=MSC&q=ASTL&page=1&pageSize=50` | (v1.6) Mọi tham số tuỳ chọn. `month` (`yyyy-MM`): kỳ ghi nhận hoặc kỳ mặc định bằng tháng này. `operator`: hãng, khớp đúng, không phân biệt hoa thường. `q`: `shipKey` chứa chuỗi này. Mục 14: `pageSize` mặc định 50; `sort`: `atd` (mặc định, `asc`), `shipKey`, `operator`, `period` | 200 `{ items: VesselVisitDto[], total, page, pageSize }` (trước v1.6 là mảng) | 400 `validation` |
| `PUT /api/sync/vessels/{shipKey}/period` | `{ "period": "2026-12" \| null, "reason": "…" }` | 200 `VesselVisitDto` | 400 `validation` (`errors.period`/`errors.reason`); 404 `not_found` |

**POST `/api/sync/tos`**
- `from`, `to`: `yyyy-MM-dd`, theo ngày tác nghiệp ở cảng (giờ Việt Nam), lấy cả hai đầu.
  - Thiếu `from`: chưa có lần thành công nào thì `2024-12-01` (v1.6, trước là `2025-01-01`: tháng 1/2025 cần cả tháng 12/2024 mới đủ, xem mục 8 "Độ phủ"); có rồi thì ngày đầu của tháng **trước** tháng chứa `to` lớn nhất đã đồng bộ thành công (lấy lại 1 tháng để bắt số TOS sửa muộn).
  - Thiếu `to`: hôm nay.
  - (v1.5) `from` mặc định mà lớn hơn `to` (chỉ gửi `to`, ngày cũ hơn lần đồng bộ gần nhất) thì lấy ngày đầu tháng của `to`.
  - Lỗi khi: sai định dạng; `from > to`; `to` sau hôm nay; `from` trước `2015-01-01`; khoảng dài hơn 1.096 ngày.
- Chạy đồng bộ trong request (2 năm số liệu mất vài giây), trả kết quả khi xong.
- **Idempotent:** mọi số tổng hợp có ngày tác nghiệp trong `[from, to]` bị thay bằng số mới đọc từ TOS, trong 1 transaction. (v1.6) Riêng số người chấm công gom theo tháng: đọc lại trọn các tháng từ tháng của `from` tới tháng của `to` và thay cả tháng. Chạy lại cùng khoảng không nhân đôi. Lỗi giữa chừng thì số cũ giữ nguyên, không có số dở dang.
- **Không chạy song song:** đang có lần chạy thì 409 `sync_running`, kể cả từ máy chủ khác cùng DB.
- Kỳ ghi nhận đã sửa tay (12.3) không bao giờ bị đồng bộ ghi đè.
- Mỗi lần chạy, thành công hay lỗi, đều có 1 dòng lịch sử và 1 dòng nhật ký `sync.tos`.
- FE: gọi xong (200, 409 hay 502) thì tải lại màn đang xem và lịch sử đồng bộ.

```json
// SyncRunDto
{ "id": 12, "startedAt": "2026-12-17T08:00:01Z", "finishedAt": "2026-12-17T08:00:04Z",
  "from": "2025-01-01", "to": "2026-12-17", "status": "succeeded", "requestedBy": "admin",
  "containerRows": 8232, "roroRows": 1210, "vesselRows": 812,
  "gateRows": 700, "dwellRows": 700, "revenueRows": 700, "staffRows": 24, "error": null }
// SyncStatusDto (v1.6)
{ "lastSuccessAt": "2026-12-17T08:00:04Z", "items": [ SyncRunDto, … ], "total": 31, "page": 1, "pageSize": 20 }
```
- `status`: `running` | `succeeded` | `failed`. Lần chạy bị ngắt (máy chủ tắt giữa chừng) được đổi thành `failed` ở lần chạy sau.
- `containerRows`, `roroRows`: số dòng tổng hợp đã ghi; `vesselRows`: số chuyến tàu đã cập nhật. (v1.6) `gateRows`, `dwellRows`, `revenueRows`: số ngày có số cổng, lưu bãi, doanh thu; `staffRows`: số tháng có số chấm công.
- `error` (v1.5): khi `failed`, chỉ gồm loại lỗi và mã lỗi, ví dụ `"Lỗi SQL Server (mã 4060)."`, `"Quá thời gian chờ khi đồng bộ."`, `"Chưa cấu hình kết nối TOS."`. Không có tên đăng nhập, tên máy chủ, tên bảng hay tên cột. Chi tiết đầy đủ chỉ ghi vào log của máy chủ.
- `items` sắp mới nhất trước. `lastSuccessAt` là `finishedAt` của lần thành công gần nhất, null nếu chưa có.

### 12.2 Định nghĩa số liệu
Định nghĩa nằm ở 1 chỗ trong code (`Data/Tos/TosRules.cs`), có test.

| Số | Định nghĩa |
|---|---|
| Container: nguồn | `QUAYJOB` có `Job_Status = 'C'`, gom theo ngày `Fdate` × `ShipKey` × hãng khai thác (`OprID`) × tác nghiệp (`Job_Type_RF`) × `CntrClass` × hàng/rỗng (`Status`) × cỡ (ký tự đầu `ISO_SZTP`). Không chép từng container |
| TEU | Cỡ `2` = 1 TEU; `4` và `L` (45') = 2 TEU; mã cỡ khác (vd `5`, có 1 cont ở dữ liệu thật) = 1 TEU |
| Sản lượng thông qua (`teu`, `boxes`) | Chỉ dỡ (`DS`) và xếp (`LD`). Đảo chuyển (`SD`, `SL`, `SS`) lưu riêng, không cộng vào sản lượng |
| Lượt tàu (`vessel_calls`) | Số `ShipKey` có dỡ hoặc xếp container, theo kỳ ghi nhận |
| Rỗng (`empty_ratio`) | `Status = 'E'` |
| RoRo: nguồn | `RORO_QUAYJOB` (`Job_Status = 'C'`) nối `RORO_CARGO_DETAILS` qua `MASTER_ROWGUID = rowguid`; gom theo ngày `Fdate` × `ShipKey` × hãng × tác nghiệp × `CargoClass`. Dòng không nối được vẫn đếm xe, mã loại để trống |
| RoRo: số xe | Số dòng tác nghiệp |
| RoRo: tấn | `Weight` tính bằng tấn; dòng có `Weight` > 100 coi là nhập theo kg, chia 1.000. Trống là 0 |
| RoRo `CargoClass` | `1` và `3`. Nhãn hiển thị tạm: xem câu hỏi mở trong bàn giao phase 2 |
| (v1.7) RoRo chiều Nhập / Xuất | Theo tác nghiệp `Job_Type_RF`: `DS` (dỡ) = Nhập, `LD` (xếp) = Xuất, mã khác = "Khác (mã …)". Dữ liệu thật 12/2024–12/2026: `DS` luôn đi với `CargoClass` 1, `LD` luôn đi với 3 (32.193 dòng), 66 dòng `DS` không nối được chi tiết; nên "theo tác nghiệp" và "theo chiều" là một, gộp thành `rr_mix` |
| (v1.7) `roro_units` Số xe RoRo | Số dòng tác nghiệp RoRo (mọi tác nghiệp), theo cách gom của kỳ (mục 15.3) |
| (v1.7) `roro_tonnes` Khối lượng RoRo | Σ tấn (định nghĩa "RoRo: tấn" ở trên) |
| (v1.7) `roro_calls` Lượt tàu RoRo | Số `ShipKey` khác rỗng có tác nghiệp RoRo, theo cách gom của kỳ (như `vessel_calls`). Dòng không nối được chi tiết hàng không có `ShipKey`: có trong số xe, không có trong lượt tàu |
| (v1.7) `roro_units_per_call` | `roro_units ÷ roro_calls` (cả dòng không có `ShipKey`) |
| Ngày tác nghiệp | Ngày của `Fdate` theo giờ TOS (giờ Việt Nam). Dùng cho báo cáo theo ngày (`tp_calendar`) |
| (v1.6) Chuyến hợp lệ cho số thời gian | Có `BerthDate` và `ATD`, `0 < ATD − BerthDate ≤ 168 giờ` (7 ngày). Ngoài khoảng là dữ liệu lỗi hoặc chuyến giả (ví dụ `SLAN…` sà lan gộp cả tháng, nằm cầu 700 giờ): bỏ khỏi `bph`, `port_stay`, `berth_occupancy`, `op_vessel_time` |
| `bph` Năng suất giải phóng tàu | Σ số lần nâng hạ ở cầu (`QUAYJOB` xong, **mọi** tác nghiệp kể cả đảo chuyển) của các chuyến hợp lệ có container ÷ Σ (`ATD − BerthDate`) của chính các chuyến đó. Chuyến theo kỳ ghi nhận. moves/giờ |
| `port_stay` Thời gian tàu ở cảng | Bình quân `ATD − ATA` (giờ) của các chuyến hợp lệ có `ATA ≤ BerthDate`, theo kỳ ghi nhận. `op_vessel_time` tách thành "Chờ cầu" (`BerthDate − ATA`) và "Làm hàng tại cầu" (`ATD − BerthDate`) |
| `berth_occupancy` Chiếm dụng cầu bến | Σ giờ nằm cầu của chuyến hợp lệ ở `BERTH1`, `BERTH2`, cắt theo khoảng ngày của kỳ ÷ (2 cầu × 24 × số ngày của kỳ tới ngày cuối có dữ liệu) × 100. Chỉ gồm chuyến có tác nghiệp container hoặc RoRo (tàu hàng rời chưa có, mục 13). Ngưỡng 70%, cảnh báo tới 80% |
| `truck_turnaround` Thời gian xe qua cảng | `GATE_MONITOR`, theo ngày của `TimeIn`: bình quân `TimeOut − TimeIn` (phút) của các lượt có `0 < TimeOut − TimeIn ≤ 24 giờ`. Mỗi dòng là một lượt xe với một cont |
| `dwell_time` Thời gian lưu bãi | `CNTR_DETAILS`, theo ngày của `DateOut`: bình quân `DateOut − DateIn` (ngày) của các cont có `0 < DateOut − DateIn ≤ 365 ngày` |
| `revenue` Doanh thu | `INV_VAT` theo ngày của `INV_DATE`: bỏ hoá đơn có `CancelDate` hoặc `PAYMENT_STATUS = 'C'`; `CURRENCYID = 'VND'` lấy `AMOUNT`, tiền khác lấy `AMOUNT × RATE`. Chưa VAT. Hoá đơn điều chỉnh (`AdjustmentType`) cộng theo dấu của `AMOUNT`. Hoá đơn VND trong TOS vẫn ghi `RATE` là tỷ giá USD, nên **không** nhân `RATE` với hoá đơn VND (công thức `AMOUNT × RATE` cho mọi dòng ở tài liệu DB làm ra 294 và 257 tỷ ở tháng 3, 6/2026) |
| `revenue_per_teu` | `revenue ÷ teu` trên cùng kỳ. Doanh thu theo ngày hoá đơn, TEU theo kỳ ghi nhận chuyến |
| `headcount` Lao động khối khai thác | Số `MaCanBo1` khác nhau có dòng trong `PR_TIMEKEEPING_DATA` của tháng (`ThuocNgay`), bình quân các tháng của kỳ. Chỉ khối khai thác (TOS không có chấm công văn phòng); ghi trong `formula` |
| `teu_per_worker` | `teu ÷ headcount` |

### 12.3 Kỳ ghi nhận chuyến tàu
Mỗi chuyến (`ShipKey`) có 1 kỳ ghi nhận (tháng). **Số theo tháng, quý, năm (v1.7: cả lũy kế; kỳ ngày, tuần, tuỳ chọn theo ngày tác nghiệp, mục 15.3) (KPI, `tp_monthly`, `tp_calls`, `tp_mix`, `tp_lines`, RoRo) gom theo kỳ ghi nhận của chuyến, không theo ngày tác nghiệp.** Riêng `tp_calendar` theo ngày tác nghiệp, nên tổng lịch của 1 tháng có thể lệch tổng tháng ở chuyến giáp tháng.
- Mặc định: tháng của ngày tàu rời cầu (`ATD`). Chưa có `ATD` thì tháng của lần tác nghiệp cuối (container hoặc RoRo). Mỗi lần đồng bộ tính lại mặc định.
- Sửa tay: `PUT …/period`. `period` là `yyyy-MM`, phải cách kỳ mặc định không quá 3 tháng **hoặc** (v1.5) nằm trong khoảng từ tháng tác nghiệp đầu tới tháng tác nghiệp cuối của chuyến (theo số đã đồng bộ và `lastWork` của TOS). Ví dụ `SLAN20241231233805` có ATD ghi nhầm sang 12/2025 nhưng làm hàng 01–02/2025, nên sửa về `2025-01` được; `null` để bỏ sửa tay, quay về mặc định. `reason` bắt buộc, 5–500 ký tự sau trim, kể cả khi bỏ sửa tay. Ghi nhật ký `vessel.period`.
- Chuyến không có trong `VESSEL_SCHEDULE` (không có ATD): kỳ ghi nhận theo tháng của lần tác nghiệp cuối, như chuyến chưa rời. Dòng tác nghiệp không có `ShipKey`: theo tháng của ngày tác nghiệp.

```json
// VesselVisitDto
{ "shipKey": "ASTL20261215120622", "shipId": "ASTL", "voyage": "2026/0123", "operator": "MSC", "berth": "BERTH1",
  "ata": "2026-11-29T01:00:00Z", "berthDate": "2026-11-29T03:00:00Z", "atd": "2026-12-01T05:00:00Z",
  "lastWorkAt": "2026-12-01T03:40:00Z", "defaultPeriod": "2026-12", "period": "2026-11", "isManual": true,
  "manualReason": "Tàu làm hàng chủ yếu trong tháng 11", "manualBy": "admin", "manualAt": "2026-12-17T08:10:00Z",
  "teu": 1520, "boxes": 980, "roroUnits": 0, "roroTonnes": 0 }
```
- `GET …/vessels?month=`: chuyến có kỳ ghi nhận hoặc kỳ mặc định bằng `month`, để thấy cả chuyến đã bị chuyển sang tháng khác. Sắp theo `atd`, rồi `lastWorkAt`.
- Giờ trong DTO là UTC (TOS lưu giờ Việt Nam, đổi bằng trừ 7 giờ). Trường không có ở TOS là null.
- `teu`, `boxes`: sản lượng thông qua (12.2) của chuyến, mọi ngày đã đồng bộ. `roroUnits`, `roroTonnes`: số xe và tấn RoRo.
- (v1.5) Người gọi không có `tab:throughput`: 4 trường số trên là `null`, kể cả ở response của `PUT`. Định danh chuyến, hãng, mốc giờ và kỳ ghi nhận vẫn trả đủ.

### 12.4 Màn Sản lượng (đổi ở v1.4)
| Báo cáo | Thay đổi |
|---|---|
| `tp_mix` | Nhóm "Tác nghiệp": Dỡ / Xếp (TEU). "Tình trạng": Có hàng / Rỗng (TEU). "Kích cỡ": 20' / 40' / 45' (cont). Bỏ "Nội địa" vì TOS không có |
| `tp_lines` | Theo hãng khai thác (`OprID`), cột "Lượt tàu" đếm `ShipKey` |
| `tp_roro_units` (mới) | Cột chồng theo tháng, số xe RoRo theo `CargoClass`, unit "xe". (v1.7) Bỏ, xem màn RoRo |
| `tp_roro_tonnes` (mới) | Như trên, tính bằng tấn, unit "tấn". (v1.7) Bỏ |

## 13. Chờ nguồn dữ liệu (v1.6)
KPI và báo cáo bị bỏ khỏi response vì TOS (`RTC_TEST`) không có nguồn, hoặc nguồn không dùng được. Khi có nguồn thì thêm lại theo bản contract mới.

| Mục | Màn | Vì sao bỏ | Nguồn có thể |
|---|---|---|---|
| `cost`, `profit`, `margin`, `cost_per_teu`; `ov_profit`, `fn_profit`, `fn_waterfall`, `fn_cost_mix` | Tài chính, Tổng quan | TOS chỉ có doanh thu | Phần mềm kế toán (`IGREEN_QLNS.SoCai` có bảng nhưng rỗng) |
| `fn_revenue_mix` (doanh thu theo dịch vụ) | Tài chính | `INV_DFT_DTL` theo `TRF_CODE` chỉ cộng được khoảng một nửa doanh thu `INV_VAT` cùng kỳ (đã đo T1–T5/2026), chưa có bảng nhóm mã cước | Bảng nhóm mã cước do phòng Thương vụ/Kế toán duyệt |
| `payroll`, `avg_income`, `payroll_per_teu`; `wf_structure`, `wf_payroll_per_teu` | Nhân sự | TOS không có bảng lương; `PR_SHIFT_QUANTITY.PaymentOutput` chỉ vài trăm nghìn đồng mỗi tháng, không phải quỹ lương | `IGREEN_QLNS.BangLuong*` |
| `overtime_hours`, `wf_overtime` | Nhân sự | `PR_TIMEKEEPING_DATA` không có giờ công từ 07/2025, không có cột giờ làm thêm | `IGREEN_QLNS.ChamCong` |
| `wf_dept`, lọc `tab:workforce:own` theo phòng | Nhân sự | Chấm công TOS không có phòng ban | `IGREEN_QLNS.CanBo.MaDonVi` |
| `gcr`, `op_cranes` | Khai thác, Tổng quan | `QUAYJOB.QCList` trống ở 99% dòng 2026, `StartDate` trống 75%: không biết cẩu nào làm, làm bao lâu | Hỏi quản trị TOS cột cẩu thật |
| `yard_occupancy`, `op_yard`, cảnh báo khu bãi | Khai thác | Không có sức chứa bãi | Sức chứa từng khu do phòng Khai thác cấp |
| `equipment_availability`, `op_equipment` | Khai thác | Không có giờ hỏng thiết bị | Hệ thống bảo trì |
| Kế hoạch (`compare=plan`, `target` kế hoạch, cảnh báo so kế hoạch) | Mọi màn | TOS không có kế hoạch | Kế hoạch năm do phòng Kế hoạch cấp |
| Tàu hàng rời trong `berth_occupancy` | Khai thác | Chỉ có chuyến có tác nghiệp container/RoRo | Phase 5 (hàng rời) |

## 14. Phân trang, lọc, sắp xếp ở server (v1.6)
Áp cho mọi danh sách dài: nhật ký (mục 7), lịch sử đồng bộ và danh sách chuyến (mục 12.1). Drill-down sau này dùng lại.

| Tham số | Kiểu | Quy tắc |
|---|---|---|
| `page` | số nguyên ≥ 1 | Mặc định 1. Trang vượt quá số trang: 200 với `items = []`, `total` đúng |
| `pageSize` | 1–100 | Mặc định theo endpoint. Ngoài khoảng (kể cả > 100): 400 `validation`, `errors.pageSize` |
| `sort` | tên trường | Theo danh sách của từng endpoint. Tên khác: 400 `validation`, `errors.sort` |
| `dir` | `asc` \| `desc` | Mặc định theo `sort` của endpoint. Giá trị khác: 400 `validation`, `errors.dir` |

- Response: `{ "items": [...], "total": 123, "page": 1, "pageSize": 50 }`. `total` là số dòng sau khi lọc. Endpoint có thể thêm trường riêng (ví dụ `lastSuccessAt` của lịch sử đồng bộ).
- Sắp xếp ổn định: cùng giá trị thì theo khoá phụ cố định của endpoint, để chuyển trang không lặp hay sót dòng.
- Lọc và sắp xếp chạy trong truy vấn DB, không tải hết rồi cắt.

## 15. Kỳ báo cáo và so sánh (v1.7, v1.8)
`GET /api/dashboard/{tab}?periodType=&year=&index=&date=&from=&to=&compare=`. Tham số không dùng cho kiểu kỳ đang chọn thì bỏ qua. Mọi ngày là `yyyy-MM-dd`, giờ Việt Nam.

### 15.1 Kiểu kỳ
| `periodType` | Tham số | Mặc định | Khoảng | `period.year` / `index` |
|---|---|---|---|---|
| `month` (mặc định) | `year`, `index` 1–12 | tháng chứa `dataEnd` | cả tháng | năm / tháng |
| `quarter` | `year`, `index` 1–4 | quý chứa `dataEnd` | cả quý | năm / quý |
| `year` | `year` | năm của `dataEnd` | cả năm | năm / 1 |
| `week` | `year` = **năm ISO**, `index` = tuần ISO 1–52 (53 nếu năm đó có) | tuần chứa `dataEnd` | thứ 2 – chủ nhật | năm ISO / tuần |
| `day` | `date` | `dataEnd` | 1 ngày | năm / số thứ tự ngày trong năm |
| `mtd` (lũy kế tháng, v1.8) | `date` | `dataEnd` | ngày 01 tháng của `date` → `date` | năm / tháng của `date` |
| `qtd` (lũy kế quý, v1.8) | `date` | `dataEnd` | ngày đầu quý của `date` → `date` | năm / quý của `date` |
| `ytd` (lũy kế) | `date` | `dataEnd` | 01/01 năm của `date` → `date` | năm / số thứ tự ngày của `date` |
| `custom` (tuỳ chọn) | `from`, `to` bắt buộc | | `from` → `to`, cả hai đầu, tối đa **366 ngày** | năm của `to` / 0 |
| `realtime`, `shift` | | | **Đang phát triển**: 400 `errors.periodType` "… đang phát triển". TOS đồng bộ tay, số theo ngày, không có ca | |

- `month`, `quarter`, `year`, `week`: kỳ phải chạm `[dataStart, dataEnd]`, rồi bị cắt vào khoảng đó; cắt ở `dataEnd` thì `partial = true` và nhãn "(lũy kế đến dd/MM)". Sai thì 400 như v1.6: `errors.year` (năm ngoài dữ liệu; tuần: năm ISO), `errors.index`.
- `day`, `mtd`, `qtd`, `ytd`: `date` phải nằm trong `[dataStart, dataEnd]`, không thì 400 `errors.date`. `mtd`, `qtd`, `ytd` cắt đầu ở `dataStart`. `partial = false`.
- `custom`: thiếu `from` → `errors.from`; thiếu `to`, `from > to` hoặc dài hơn 366 ngày → `errors.to`; `from < dataStart` → `errors.from`; `to > dataEnd` → `errors.to`. `partial = false`.
- Sai định dạng `date`/`from`/`to` → 400 trường đó. Thứ tự kiểm (chỉ báo 1 trường): `compare` → `periodType` realtime/shift → kiểu `year`, `index`, `date`, `from`, `to` → kỳ → `compare=prev` với `ytd`.
- Nhãn (`period.label`): "Ngày 16/12/2026"; "Tuần 51/2026 (14–20/12/2026)"; "Tuần 51/2026 (lũy kế đến 17/12)"; "Lũy kế năm 01/01–15/12/2026" (v1.8, trước là "Lũy kế 01/01–…"); `mtd` "Lũy kế tháng 12/2026 (01–17/12)"; `qtd` "Lũy kế quý 4/2026 (01/10–17/12)"; tuỳ chọn "01–07/12/2026". Tháng, quý, năm như v1.6.
- `period.basis` (mới): `"recording"` hoặc `"workDate"`, xem 15.3.

### 15.2 So sánh
| Kiểu kỳ | `compare=prev` (kỳ trước liền kề) | `compare=yoy` (cùng kỳ năm trước, mặc định) |
|---|---|---|
| `month`, `quarter` | tháng / quý liền trước, cùng ngày đầu–cuối: 01–17/12 (lũy kế) → 01–17/11; ngày cuối tháng giữ là ngày cuối tháng (01–31/03 → 01–28/02); tháng trước ngắn hơn thì cắt ở cuối tháng đó | lùi 1 năm theo lịch, ngày cuối tháng giữ là ngày cuối tháng (T2/2025 → 01–29/02/2024) |
| `year` | năm trước (cùng ngày như `yoy`) | như trên |
| `week` | 7 ngày liền trước (cùng thứ) | tuần cùng số của năm ISO trước, cùng các thứ; năm trước không có tuần 53 thì lấy tuần 52 |
| `day` | ngày liền trước | cùng ngày năm trước (29/02 → 28/02) |
| `custom` | khoảng cùng số ngày ngay trước `from` | lùi 1 năm theo lịch |
| `mtd` | tháng liền trước, từ ngày 01 tới cùng ngày (01–17/12 → 01–17/11); tháng trước ngắn hơn thì cắt ở cuối tháng đó (01–31/03 → 01–28/02) | lùi 1 năm theo lịch (29/02 → 28/02) |
| `qtd` | quý liền trước, từ ngày đầu quý tới cùng ngày trong quý (01/10–17/12 → 01/07–17/09); tháng đó ngắn hơn thì cắt ở cuối tháng | lùi 1 năm theo lịch |
| `ytd` | không có: 400 `errors.compare` | 01/01 → cùng ngày năm trước |
| `plan` | | Chưa có kế hoạch: xử lý như `yoy`, response `compare = "yoy"`. FE hiện lựa chọn "So kế hoạch" ở trạng thái "Đang phát triển", không gửi `plan` |

- Response: `compare` (`"prev"` \| `"yoy"`), `compareStart`, `compareEnd` (khoảng so sánh, luôn có), `compareLabel`:
  - `prev`: "Kỳ trước " + khoảng, ví dụ "Kỳ trước 01–17/11/2026", "Kỳ trước 15/12/2026".
  - `yoy` của tháng, quý, năm, lũy kế (`mtd`, `qtd`, `ytd`): "Cùng kỳ 2025" (như v1.6). Của tuần: "Cùng kỳ tuần 51/2025". Của ngày, tuỳ chọn: "Cùng kỳ " + khoảng, ví dụ "Cùng kỳ 01–07/12/2025".
  - Khoảng viết gọn: cùng tháng "01–07/12/2026", cùng năm "15/11–14/12/2026", khác năm "15/12/2025–14/01/2026", 1 ngày "16/12/2026".
- `KpiValueDto.previous` là số của khoảng so sánh, cùng cách gom với kỳ (15.3); null khi khoảng so sánh bắt đầu trước `dataStart` hoặc chưa phủ.
- Nhật ký `view.workforce`/`view.finance` ghi `compareLabel` thay cho "so cùng kỳ".

### 15.3 Cách gom số (`period.basis`)
| `basis` | Kiểu kỳ | Container, RoRo (`teu`, `boxes`, `vessel_calls`, `roro_*`, `tp_mix`, `tp_lines`, `rr_*`) | Số theo chuyến (`bph`, `port_stay`, `op_vessel_time`) |
|---|---|---|---|
| `recording` | `month`, `quarter`, `year`, `mtd`, `qtd`, `ytd` (và kỳ so sánh, ô tháng của biểu đồ) | Dòng có kỳ ghi nhận (12.3) thuộc các tháng của khoảng. Khoảng dừng giữa tháng (kỳ đang lũy kế, kỳ so sánh của nó, `ytd` tới một ngày giữa tháng): chỉ dòng có ngày tác nghiệp ≤ ngày cuối khoảng | Chuyến có kỳ ghi nhận thuộc khoảng; khoảng dừng giữa tháng thì chỉ chuyến có ATD ≤ ngày cuối |
| `workDate` | `day`, `week`, `custom` (và kỳ so sánh, ô của biểu đồ) | Dòng có ngày tác nghiệp trong khoảng. Lượt tàu = `ShipKey` có tác nghiệp trong khoảng. Kỳ sửa tay không áp dụng | Chuyến có ngày ATD (giờ TOS) trong khoảng |

- Số theo ngày (`berth_occupancy`, `dwell_time`, `truck_turnaround`, `revenue`) không đổi theo `basis`. `headcount`: bình quân các tháng chạm khoảng.
- Vì vậy tuỳ chọn 01–30/11 có thể lệch tháng 11 ở chuyến giáp tháng; tuần và ngày cộng lại không bằng tháng. FE ghi chú dưới bộ chọn kỳ: "Ngày, tuần, tuỳ chọn: theo ngày tác nghiệp; tháng, quý, năm, lũy kế: theo kỳ ghi nhận chuyến."
- Lý do: kỳ ghi nhận là theo tháng, không chia được cho ngày/tuần. Cắt "tác nghiệp ≤ ngày cuối" làm tháng đang chạy và cùng kỳ năm trước cùng độ dài (v1.6 so 01–17/12/2026 với trọn tháng 12/2025).

### 15.4 Trục biểu đồ (`bar-vs-line`, `stacked-bar`) và `DashboardDto.axis`
| Kiểu kỳ | Ô (`categories`) | `highlight` | Đường so sánh (`role = "compare"`) |
|---|---|---|---|
| `month`, `quarter`, `year`, `mtd`, `qtd`, `ytd` | 12 tháng của năm (`mtd`, `qtd`, `ytd`: năm của `date`), "T1"…"T12"; `axis = "month"` | các tháng thuộc kỳ | luôn năm trước, tên "Năm 2025" (như v1.6), bất kể `compare` |
| `day` | các ngày của tháng chứa `date`, "dd/MM"; `axis = "day"` | ngày đang chọn | cùng ngày năm trước, tên "Năm 2025" |
| `week`, `custom` ≤ 62 ngày | từng ngày của kỳ, "dd/MM"; `axis = "day"` | mọi ô | ngày tương ứng của khoảng so sánh, tên = `compareLabel` |
| `custom` > 62 ngày | từng tháng chạm kỳ, cắt theo kỳ (tháng đầu, cuối có thể thiếu ngày), "T1/26"; `axis = "month"` | mọi ô | ô tương ứng của khoảng so sánh, tên = `compareLabel` |

- Ô tháng chứa `dataEnd` bị cắt tại `dataEnd` (ví dụ 01–17/12), ô so sánh của nó cũng vậy (01–17/12 năm trước). Ô sau `dataEnd`: thực hiện null, đường so sánh vẫn là trọn tháng năm trước.
- Ô theo `basis` của kỳ. Ô chưa phủ hoặc sau `dataEnd` là null. `subtitle`: "Theo tháng năm 2026 · TEU", "Theo ngày tháng 12/2026 · TEU", "Theo ngày 14–20/12/2026 · TEU", "Theo tháng 15/01–20/06/2026 · TEU".
- `tp_calendar`: ngày tác nghiệp trong kỳ, mọi kiểu kỳ. Sparkline của ô KPI giữ như v1.6 (12 tháng kết thúc ở tháng của ngày cuối kỳ, theo kỳ ghi nhận).

### 15.5 `MetaDto` (thêm)
`periodTypes: ["day","week","month","quarter","year","mtd","qtd","ytd","custom"]` (v1.8 thêm `mtd`, `qtd`), `compareModes: ["prev","yoy"]`, `maxCustomDays: 366`. Bộ chọn ngày/tuần dùng `dataStart`, `dataEnd`: ngày chọn được trong `[dataStart, dataEnd]`; tuần chọn được khi chạm khoảng đó. `defaultPeriod` vẫn là tháng chứa `dataEnd`.
