# Phase 1: Sửa lỗi review commit 006d92b

- **Người làm:** CR7, trên cây chính.
- **Đầu vào:** review chất lượng của VAN_DIJK (mã V#) và review đối kháng của CULI_REVIEWER (mã A#), làm trên toàn bộ commit 006d92b.
- **Vòng 1:** VAN_DIJK báo 3 Critical và 7 Informational. CULI_REVIEWER báo 3 Critical, 4 Medium và 5 Low.

## Phân xử
| Mã | Vấn đề | Quyết định | Cách sửa |
|---|---|---|---|
| V1 = A3 | Tải lại lỗi nhưng vẫn giữ số của kỳ cũ dưới nhãn kỳ mới, không báo lỗi gì | **Sửa** | Khi có `error()` thì luôn hiện banner lỗi và nút thử lại, kể cả lúc còn dữ liệu cũ. Dữ liệu cũ hiện mờ. Bộ lọc không còn đưa ra các tháng/quý trước DataStart. |
| V2 | So cùng kỳ tháng 2 làm mất ngày 29/02/2024 (`Period.ShiftYears`) | **Sửa** | Nếu End là ngày cuối tháng thì chuyển sang ngày cuối của tháng đích |
| V3 = A7 | `/api/meta` lỗi thì màn kẹt ở skeleton, không có nút thử lại | **Sửa** | PageState hiện lỗi của meta, kèm nút thử lại gọi `meta.reload()` |
| V4 | Cảnh báo bị cắt còn 7 mà không báo. Ô bãi luôn đứng đầu vì trọng số theo % chiếm dụng (~88). | **Sửa** | API trả đủ mọi cảnh báo, giao diện hiện 7 mục đầu kèm nút "Xem thêm N mục". Cách này không cần thêm trường vào DTO. Trọng số ô bãi đổi thành % vượt ngưỡng 85%, cùng thang với % lệch của KPI. |
| V5 | Trạng thái KPI và mũi tên chênh lệch không khớp khi chênh dưới 0,05% | **Sửa** | Dùng chung một quy tắc: \|chênh\| < 0,05% kế hoạch thì coi là đạt (`KpiRegistry.MetThresholdPct`, FE `MET_THRESHOLD_PCT`) |
| V6 | Tooltip ECharts nhận HTML do tên danh mục chèn vào | **Sửa** | Escape mọi chuỗi đưa vào formatter |
| V7 | CSV dính formula injection | **Sửa** | Ô chữ bắt đầu bằng `= + - @`, tab hoặc CR thì thêm tiền tố `'` |
| V8 | DataEnd rơi giữa tháng nhưng vẫn so với kế hoạch cả tháng | Hoãn | Ghi vào README, mục "Trước khi nối dữ liệu thật" |
| V9 | Tính toán sai khi giá trị tham chiếu âm | Hoãn | Ghi vào README |
| V10 = A9 | `year=9999` trả 500. Ở Development, `year=abc` và `year=1&year=2` cũng trả 500. | **Sửa** | Kiểm tra năm theo dải dữ liệu trước khi dựng ngày. `BadHttpRequestException` trả về đúng status code của nó (400). |
| A1 | Khi có cookie auth, OutputCache trả response của user này cho user khác, kể cả người chưa đăng nhập | **Sửa** | Bỏ OutputCache. Mọi `/api` trả `Cache-Control: no-store`. Phase 2 thêm test 2 user cộng 1 người ẩn danh. |
| A2 | Khoá cache tăng không giới hạn theo query, cạn RAM | **Sửa** | Bỏ OutputCache. `compare` chỉ nhận `plan` hoặc `yoy`, giá trị khác trả 400. |
| A4 | .NET 9 hết hỗ trợ. Runtime 9.0.9 có CVE-2025-55315. | Hoãn, vì user chọn giữ .NET 9 | README ghi yêu cầu runtime ≥ 9.0.10 (bản 9.0.x mới nhất). Báo user cập nhật runtime và lên .NET 10 trước khi chạy thật. |
| A5 | Dữ liệu thật có dòng bất thường gây 500 hoặc ∞: ca cẩu 0 giờ, ô bãi sức chứa 0, phòng 0 người, khoá danh mục null | **Sửa** | Mọi phép chia đi qua helper có chặn, trả null khi mẫu bằng 0 hoặc kết quả không hữu hạn. Khoá rỗng gom vào nhóm "Không xác định". |
| A6 | Tổng quan nhúng số lương và tài chính. Màn Nhân sự & Lương lộ số của mọi phòng. | Chuyển phase 2 | Đây chính là phần thiết kế auth |
| A8 | Mỗi request quét toàn bộ lịch sử dữ liệu | Hoãn | README: truyền khoảng ngày xuống nguồn dữ liệu, hoặc tổng hợp sẵn |
| A10 | Định dạng `vi-VN` lỗi khi chạy invariant globalization (ảnh Alpine hoặc chiseled) | **Sửa** | Tự dựng `NumberFormatInfo`, không tra culture theo tên |
| A11 | Không có access log; lỗi 4xx không để lại dấu vết | Sửa một phần | Dùng HttpLogging ghi method, path, status, thời gian. Không ghi query và body. |
| A12 | `npm audit` báo lỗ hổng ở toolchain dev (tar, mức high) | Hoãn | Đề xuất user chạy `npm audit fix`, việc này sẽ đổi lockfile |

Các ghi chú khác của A, như hợp đồng snapshot của nguồn dữ liệu, DataEnd tính theo từng nguồn, `GetMeta` dùng `!`, và múi giờ, cũng ghi vào README, mục "Trước khi nối dữ liệu thật".

## Kiểm chứng
1. `dotnet build -c Release` 0 warning. `npx ng build` 0 warning.
2. Gọi kỳ tháng 2/2025 với compare=yoy: `previous.teu` phải bằng `value.teu` của tháng 2/2024 (39209).
3. Các request sau đều trả 400, không còn 500:
   - `year=9999`
   - `year=abc`
   - `year=1&year=2`
   - `compare=xyz`
4. Header `Cache-Control: no-store` có mặt, header `Age` không còn.
5. Harness `realdata` của review đối kháng: ca cẩu 0 giờ, ô bãi sức chứa 0, phòng 0 người, khoá null đều trả 200.
6. Giao diện, dùng fixture trả 500 hoặc 502:
   - có banner lỗi kèm nút thử lại;
   - dữ liệu cũ hiện mờ;
   - meta lỗi thì có nút thử lại.
7. Chụp ảnh 1440 và 375. Gửi VAN_DIJK soát lại diff.
8. Commit `3fb93c9`. Push cùng commit tài liệu v1.1 ngay sau đó.

## Soát lại (VAN_DIJK)
- **Kết quả:** không có Critical. V1–V7, V10, A1, A2, A3, A5, A7, A9, A10, A11 đều đã sửa. Commit `3fb93c9` giống hệt cây đã soát. Không cần soát lại commit này; cổng tiếp theo là diff của phase 2.
- **Ghi chú (Informational) và cách xử lý:**

| Mã | Vấn đề | Xử lý |
|---|---|---|
| R1 | 401/403 bị coi như lỗi mạng: số lương kỳ trước vẫn đọc được dưới lớp mờ, bấm "Thử lại" lỗi mãi | Chuyển sang phase 3a, mục "Lỗi khi tải số liệu, xử lý theo status" |
| R2 | `Finite()` âm thầm bỏ đối tượng có mẫu số bằng 0, kèm cảnh báo của nó | Hoãn. README, mục "Trước khi nối dữ liệu thật" |
| R3 | Hai số khác nhau cùng hiện "1,0 triệu" trong cảnh báo Doanh thu/TEU | Đã sửa: quy tắc tiền chung BE/FE, contract mục 11 |
| — | Tài liệu ghi "≤ 0,05%" trong khi code dùng "<" | Đã sửa ở bảng trên |
