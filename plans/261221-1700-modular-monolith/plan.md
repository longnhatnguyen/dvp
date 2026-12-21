# Chuyển backend sang modular monolith

Trạng thái: **chờ duyệt** (21/12/2026). Thay hướng tách microservices (`docs/kien-truc-tach-service.html`).

## Hiện trạng
- 1 project `DvpDashboard.Api`, ~10.700 dòng (không tính migration), chia thư mục theo kỹ thuật: `Auth/`, `Admin/`, `Data/`, `Data/Tos/`, `Features/*`, `Kpi/`, `Contracts/`.
- 2 DbContext: `AuthDbContext` (schema `auth`), `PortDbContext` (schema `port`, `tos`).
- Ranh giới chưa có: ví dụ `Features/Me/*` đọc thẳng `AuthDbContext`; `Program.cs` tự đăng ký mọi thứ.

## Mục tiêu
Vẫn 1 tiến trình, 1 lần deploy, nhưng code chia theo **module nghiệp vụ** có ranh giới kiểm được bằng test. Không đổi API contract, không đổi schema DB, không migration.

## Module đề xuất
| Module | Gồm | Dữ liệu sở hữu |
|---|---|---|
| `Identity` | Auth, Admin (người dùng, vai trò, nhóm, phòng ban, audit), khoá API, Me (yêu thích, bộ lọc) | `auth.*` |
| `Ingestion` | Đồng bộ TOS → `tos.*`, lịch chạy, `SyncRuns` | `tos.*`, `port.SyncRuns`, watermark |
| `Reporting` | Dashboard theo tab, KPI, báo cáo, xuất file | chỉ đọc `tos.*`, `port.*` |
| `Operations` | Điều hành Hiện tại/Định kỳ, kế hoạch/định mức, bộ nhớ tạm live | `port.OpsTargets` |
| `Shared` | Lỗi API, phân trang, `AccessScope` (kiểm quyền dạng interface), thời gian | — |

## Quy tắc ranh giới
1. Mỗi module ở `Modules/<Tên>/`, có 1 file `<Tên>Module.cs`: `Add<Tên>Module(services)` + `Map<Tên>Endpoints(app)`. `Program.cs` chỉ ghép module.
2. Module khác chỉ gọi qua interface công khai trong `Modules/<Tên>/Public/`; phần còn lại `internal`.
3. Không module nào đọc DbContext của module khác. Ví dụ Reporting cần quyền → gọi `IAccessScopeProvider` của Identity.
4. Test kiến trúc (xUnit + reflection, **không thêm gói**) fail khi vi phạm 2–3.

## Các bước
| # | Việc | Ai | Kiểm |
|---|---|---|---|
| 0 | **Commit v1.19 đang dở** trước khi di chuyển file (nếu không, diff lẫn lộn) | CR7 | build/test xanh |
| 1 | Viết test kiến trúc + bản đồ phụ thuộc hiện tại (đọc code) | MODRIC | test chạy, liệt kê vi phạm hiện có |
| 2 | Tạo `Shared` + `Identity`, chuyển file, sửa namespace; tách `Me` khỏi `AuthDbContext` trực tiếp | MODRIC | 406 test xanh |
| 3 | `Ingestion`, `Operations`, `Reporting` lần lượt | MODRIC | test xanh sau mỗi module |
| 4 | `Program.cs` chỉ còn ghép module; bật test kiến trúc ở chế độ chặn | MODRIC | 0 warning, test xanh |
| 5 | Review độc lập (chạm auth) | VAN_DIJK | không Critical |
| 6 | Cập nhật contract (ghi chú kiến trúc), HANDOFF, đánh dấu `kien-truc-tach-service.html` là đã thay | INIESTA | — |

Frontend: không đổi (Angular đã chia theo `features/`).

## Đánh đổi
- Được: ranh giới rõ, sau này tách 1 module ra service riêng chỉ cần thay interface bằng HTTP; vẫn deploy đơn giản như giờ.
- Mất: diff rất lớn (gần như mọi file đổi đường dẫn/namespace) → khó xem lịch sử `git blame`; vài ngày không nên làm tính năng song song.
- Chọn 1 project + thư mục thay vì mỗi module 1 project `.csproj`: ít xáo trộn build/test; ranh giới do test kiến trúc giữ thay vì trình biên dịch. Có thể tách project sau nếu cần.

## Nếu plan này sai, khả năng cao nhất ở đâu?
`PortDbContext` đang dùng chung cho Ingestion, Reporting, Operations. Nếu ép mỗi module 1 DbContext thì phải tách model/migration — rủi ro lớn. Plan giữ `PortDbContext` thuộc Ingestion, hai module kia chỉ đọc qua nó (ngoại lệ ghi rõ trong test kiến trúc); nếu thấy ngoại lệ này quá rộng thì phải tính lại ở bước 1.
