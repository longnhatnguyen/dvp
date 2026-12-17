# Plan: đồng bộ TOS tự động, cứ N giờ một lần

Yêu cầu user 17/12/2026: thêm cài đặt thời gian đồng bộ tự động vào ô "Đồng bộ dữ liệu". Kiểu lịch: cứ N giờ một lần (user chọn).
Thay chỉ thị cũ "đồng bộ chỉ bấm tay". Bấm tay vẫn giữ.

## Thiết kế
- **Lưu cấu hình:** bảng 1 dòng `port.SyncSchedule`: `Enabled`, `IntervalHours` (1, 2, 3, 4, 6, 8, 12, 24), `UpdatedBy`, `UpdatedAt`. Mặc định tắt, 2 giờ.
- **API (contract v1.11, mục 12.1):**
  - `GET /api/sync/schedule` → `{ enabled, intervalHours, nextRunAt, updatedBy, updatedAt }` (`nextRunAt` null khi tắt).
  - `PUT /api/sync/schedule` `{ enabled, intervalHours }` → như GET. 400 khi giờ ngoài danh sách. Nhật ký `sync.schedule`.
  - Cả hai cần `data.sync`, 403 nếu thiếu (như các endpoint đồng bộ khác).
- **Chạy nền:** `BackgroundService` kiểm mỗi phút. Đến hạn khi bật và `now ≥ lần chạy gần nhất (bấm tay hoặc tự động) + N giờ`, để vừa bấm tay thì không chạy lại ngay.
  - Gọi đúng `TosSynchronizer.RunAsync`: khoảng ngày mặc định (đầu tháng trước tới hôm nay), timeout 10 phút.
  - `requestedBy = "auto"` (FE hiện "Tự động"). Có dòng lịch sử và nhật ký `sync.tos` như bấm tay.
  - Đang có lần chạy (khoá DB sẵn có, chống cả nhiều máy chủ): bỏ qua, phút sau kiểm lại.
  - Lỗi: không thử lại ngay, chờ hết N giờ để không dội TOS.
  - Mọi ngoại lệ trong vòng lặp được bắt và ghi log, vòng lặp không chết.
- **Giao diện:**
  - Ô Đồng bộ: thay chip "Đang phát triển" bằng công tắc Bật/Tắt, ô chọn "Mỗi N giờ", dòng "Lần tới: hh:mm dd/MM", nút Lưu.
  - Trang Lịch sử đồng bộ: bỏ khối "Đồng bộ tự động · Đang phát triển", hiện trạng thái lịch. Cột "Người chạy" hiện "Tự động".
  - Đủ 3 trạng thái: đang tải, lỗi, chưa có lịch.

## Các bước
| # | Việc | Ai | Trạng thái |
|---|---|---|---|
| 1 | Contract v1.11 (mục 12.1, nhật ký `sync.schedule`, test bắt buộc) | CR7 | Chờ duyệt |
| 2 | Backend: entity, migration `AddSyncSchedule`, 2 endpoint, `BackgroundService`, test | MODRIC (worktree) | Chờ |
| 3 | Frontend: ô Đồng bộ, trang lịch sử, spec | NEYMAR (worktree, song song bước 2 theo contract) | Chờ |
| 4 | Review độc lập (chạm quyền `data.sync`, tiến trình nền) | VAN_DIJK | Chờ |
| 5 | Gộp main, migrate DB dev, chạy thật: bật 1 giờ, xem lịch sử có dòng "tự động" | CR7 | Chờ |

## Test bắt buộc (backend)
- Đến hạn / chưa tới hạn / đang tắt / đang có lần chạy khác: dùng `FakeTimeProvider`, không chờ giờ thật.
- Bấm tay lúc 10:00, lịch 2 giờ: không tự chạy trước 12:00.
- Lần chạy lỗi: không chạy lại trước khi hết N giờ.
- `PUT` sai giờ: 400; thiếu `data.sync`: 403 cả GET lẫn PUT; có dòng nhật ký `sync.schedule`.

## Ngoài phạm vi
- Màn dashboard tự tải lại khi có số mới (Function List "Tự động làm mới dữ liệu"): việc riêng sau.
- Lịch theo giờ cố định, theo ngày trong tuần.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Tiến trình nền trong cùng process API: API khởi động lại (deploy, IIS recycle) thì lịch chỉ chạy tiếp khi có request đánh thức app pool.
Nếu chạy trên IIS phải bật AlwaysRunning, không thì lịch có thể im lặng không chạy. Cần biết môi trường chạy thật.
Thứ hai: đọc TOS mỗi giờ với khoảng 2 tháng có thể nặng với DB TOS thật; nên đo thời gian một lần chạy trước khi cho chọn 1 giờ.
