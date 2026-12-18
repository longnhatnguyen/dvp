# Plan: Xuất PDF, In, Lưu bộ lọc, Yêu thích

Nguồn: Function List mục 4 "Chức năng chung của từng báo cáo". User chốt 18/12: bộ lọc và yêu thích lưu **theo tài khoản** (DB).
Trạng thái: **Đã duyệt 18/12/2026**, đang làm.

## Phạm vi
| Chức năng | Cách làm |
|---|---|
| In, Xuất PDF | Một nút "In / PDF" ở đầu màn (in cả màn đang xem) và trong menu mỗi thẻ (chỉ in thẻ đó). Dùng chức năng in của trình duyệt, kèm CSS in riêng: A4 ngang, ẩn menu, bộ lọc và nút, đầu trang ghi tên màn, kỳ, kiểu so sánh, "Cập nhật lúc", người in. Chọn "Lưu thành PDF" là ra file PDF. Không cài gói |
| Lưu bộ lọc | Bộ lọc hiện là kỳ và kiểu so sánh, nằm trên URL. Nút "Bộ lọc đã lưu" trên thanh lọc: lưu bộ lọc đang chọn kèm tên, chọn lại thì áp, xoá được. Mỗi người tối đa 20 bộ lọc. Kỳ tháng, quý, năm, tuần và lũy kế có tuỳ chọn "Luôn lấy kỳ mới nhất" (bật sẵn), để "Tháng này, so cùng kỳ" không bị cũ. Ngày và khoảng tuỳ chọn lưu đúng ngày |
| Yêu thích | Ngôi sao trên mỗi thẻ báo cáo. Menu thêm mục "Yêu thích" đặt dưới Tổng quan, hiện các thẻ đã đánh dấu ở mọi module, theo bộ lọc đang chọn, kéo hoặc bấm mũi tên để đổi thứ tự. Thẻ mất quyền thì không hiện, vì backend đã không trả về |

## Contract v1.15 (CR7 viết trước)
- `GET/POST /api/me/filters`, `PUT/DELETE /api/me/filters/{id}`. Mỗi bộ lọc gồm `{id, name, period, compare, latest, params}`. Tên 1–60 ký tự, không trùng trong cùng tài khoản. Quá 20 bộ lọc thì trả 409.
- `GET /api/me/favorites` trả danh sách id báo cáo đã sắp thứ tự. `PUT /api/me/favorites` ghi cả danh sách, tối đa 50 mục. Id phải có trong `PermissionCatalog.Report`, nếu không trả 400.
- Chỉ cần đăng nhập, không cần quyền riêng, chỉ đọc ghi dữ liệu của chính mình. Không ghi nhật ký. Mọi POST, PUT, DELETE cần XSRF.
- Nút In / PDF trên thẻ hiện theo quyền `export` ("Xuất Excel" đổi tên thành "Xuất Excel/PDF"). In cả màn thì ai xem được đều in được, vì Ctrl+P không chặn được.

## Phase
| # | Việc | Lead | Trạng thái |
|---|---|---|---|
| 1 | Contract v1.15 | CR7 | Chờ |
| 2 | Backend: bảng `auth.SavedFilters`, `auth.FavoriteReports` (xoá theo tài khoản), migration Auth, endpoint, test (gồm kiểm không đọc ghi được dữ liệu người khác, XSRF, giới hạn, id lạ) | culi-be (worktree) | Chờ |
| 3 | Frontend: CSS in, nút In / PDF, bộ lọc đã lưu (gồm bản cho bottom sheet trên điện thoại), sao yêu thích, màn Yêu thích, spec | culi-fe (worktree, làm song song với phase 2 theo contract) | Chờ |
| 4 | VAN_DIJK review, CR7 gộp vào main, áp migration lên DB dev | CR7 | Chờ |

Gate: `dotnet build` và `ng build` 0 warning, test backend xanh, spec FE xanh. Chạy thật một lượt in ra PDF để kiểm trang in (không gửi ảnh cho user nếu chưa được bảo).

## Phối hợp với MODRIC (đang làm dữ liệu thô)
- Migration của phần này nằm ở `Migrations/Auth`. Phần dữ liệu thô ở Port, khác DbContext nên không đụng snapshot.
- Hai bên chỉ có thể xung đột ở đầu `contract.md` (v1.14 so với v1.15), sửa tay khi gộp. Gộp phần nào xong trước thì vào main trước.

## Lựa chọn có thể đổi
- Gắn nút In thẻ với quyền export: hoặc bỏ ràng buộc, hoặc gắn cả In cả màn với quyền.
- Yêu thích là một màn riêng: hoặc chỉ ghim các thẻ yêu thích lên đầu Tổng quan.
- "Luôn lấy kỳ mới nhất" bật sẵn.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Trang in: ECharts vẽ bằng canvas theo kích thước màn hình. Khi in, biểu đồ có thể bị cắt hoặc mờ nếu không vẽ lại theo khổ A4 trước lúc in, và mỗi trình duyệt chia trang khác nhau. Điểm thứ hai là màn Yêu thích: mỗi lần mở phải gọi tới 3 endpoint (throughput, operations, roro) rồi lọc lại, nên tải chậm hơn các màn khác. Nếu chậm thật thì phải thêm endpoint gộp, khi đó lại phải đổi contract.
