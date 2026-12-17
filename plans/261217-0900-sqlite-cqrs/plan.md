# SQLite cho số liệu cảng + CQRS/MediatR

Trạng thái: **Chờ duyệt**. Gốc: `main` @ `7e8374d` + bản sửa `Disable` chưa commit.

## Mục tiêu
1. Số liệu cảng (tàu, cẩu, bãi, cổng, thiết bị, lao động/lương, tài chính, kế hoạch) đọc từ SQLite thay cho list trong bộ nhớ, để truy vấn giống DB thật.
2. Endpoint chỉ gửi Query/Command; logic nằm trong handler (CQRS + mediator).

## Ràng buộc cứng
- Giữ .NET 9. API contract (`contract.md`) **không đổi**: cùng URL, DTO, mã lỗi. FE không phải sửa.
- 112 test backend + 57 spec FE giữ xanh. Số liệu sau khi chuyển phải **trùng khớp** bản mock (cùng seed).
- Lọc theo phòng (lương) phải chạy trong câu SQL, không tải hết rồi lọc.
- Cài gói và chạy migration cần user duyệt.

## Thiết kế (được phép chất vấn)
- DB riêng `App_Data/port.db` + `PortDbContext`, tách khỏi `auth.db`: quyền đọc, sao lưu và vòng đời khác nhau.
- Seed lần chạy đầu bằng chính bộ sinh `Sampler` hiện có → số không đổi.
- `IPortDataSource` (list đồng bộ) đổi thành truy vấn async theo kỳ: `Task<...> GetXxxAsync(Period, AccessScope)`. Bản mock giữ lại cho test nhanh.
- Thư mục theo tính năng: `Features/<Màn>/Get<Màn>Query.cs` (query + handler + validator cạnh nhau). Auth/Admin thành Command (`DisableUserCommand`…).
- Pipeline behavior: log + validate. **Không** thêm cache behavior (từng lộ dữ liệu giữa user).

## Các phase
| # | Việc | Lead | Kiểm |
|---|---|---|---|
| 0 | Commit bản sửa `Disable`; chạy 4 lượt soát lại HANDOFF trên code cũ | CR7, VAN_DIJK | 0 Critical |
| 1 | `PortDbContext`, entity, migration, seed từ `Sampler` | MODRIC | test so số mock = số DB |
| 2 | Đổi `IPortDataSource` sang async, `PortMetrics` đọc DB; lọc phòng trong SQL | MODRIC | 112 test, KANTÉ thêm test "SQL không trả dòng phòng khác" |
| 3 | Mediator + query handler cho 5 màn số liệu | MODRIC | 112 test |
| 4 | Command handler cho Auth/Admin (đụng auth) | MODRIC | 112 test + VAN_DIJK review riêng phần auth |
| 5 | Build 0 warning, e2e 6 tài khoản, cập nhật HANDOFF/README | CR7, KANTÉ | e2e xanh |

Mỗi phase là 1 commit riêng, đảo ngược được.

## Đánh đổi
- SQLite: gần thật hơn, lộ lỗi N+1/thiếu index sớm. Đổi lại: thêm migration, test chậm hơn chút.
- CQRS/mediator: endpoint mỏng, dễ thêm log/validate chung. Đổi lại: thêm ~1 lớp gián tiếp; **không tự làm nhanh hơn**.
- MediatR từ v13 là giấy phép thương mại (miễn phí có điều kiện cho công ty nhỏ, cần license key). Phương án thay: `Mediator` (martinothamar, MIT, source generator, nhanh hơn) hoặc tự viết dispatcher ~60 dòng.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Phase 4: chuyển Auth/Admin sang handler dễ làm lệch thứ tự kiểm (khoá, stamp, transaction Serializable) → mở lại C1/N1. Vì vậy phase 4 tách riêng, có review độc lập; nếu thấy rủi ro cao có thể dừng ở phase 3 (chỉ CQRS cho số liệu).
