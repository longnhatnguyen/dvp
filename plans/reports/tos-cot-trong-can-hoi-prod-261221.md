# Cột TOS dashboard cần nhưng DB test trống: hỏi lại trên DB prod

> **Đã chốt 21/12/2026:** anh em TOS xác nhận DB test y hệt live về trường dữ liệu: cột trống trên test thì live cũng trống. Không cần hỏi prod nữa; mục 1 coi như **không có dữ liệu**, dùng nguồn thay ở `dieu-hanh-nguon-du-lieu-261221.md` mục 5.

Đo trên TOS test `RTC_TEST`, ngày 21/12/2026, chỉ đọc. Cần anh em vận hành TOS xác nhận: **trên DB prod, các cột này có được nhập không?** Nếu không có, số đó đang nằm ở hệ thống nào?

## 1. Có cột, gần như không có giá trị

| # | Bảng.Cột | Ý nghĩa (dashboard hiểu) | Mức có dữ liệu trên test | Dùng cho |
|---|---|---|---|---|
| 1 | `VESSEL_SCHEDULE.DIS_QTY` | Tổng cont kế hoạch dỡ của chuyến | 0/296 chuyến (từ 08/2026) | Thẻ tàu: "Nhập 412/520", "Chưa nhập 108" |
| 2 | `VESSEL_SCHEDULE.LOAD_QTY` | Tổng cont kế hoạch xếp của chuyến | 0/296 | Thẻ tàu: "Xuất 318/460", "Chưa xuất 142" |
| 3 | `VESSEL_SCHEDULE.ETC` | Giờ dự kiến xong tàu | 0/296 | Thẻ tàu: "Dự kiến xong 19:30" |
| 4 | `VESSEL_SCHEDULE.WPH` | Định mức năng suất của chuyến (moves/h)? | 0/296 | Định mức theo tàu (hiện nhập tay 1 số chung 25 mv/h) |
| 5 | `VESSEL_SCHEDULE.DISC_STIME` | Giờ bắt đầu dỡ? | 0/296 | Năng suất nhập tính theo giờ làm thật |
| 6 | `VESSEL_SCHEDULE.LOD_STIME` | Giờ bắt đầu xếp? | 0/296 | Năng suất xuất tính theo giờ làm thật |
| 7 | `RORO_BLOCK.CAPACITY` | Sức chứa từng block bãi ô tô | 0/6 block | % lấp đầy bãi ô tô (hiện nhập tay 2.100 xe) |

## 2. Không có trên TOS (cần nguồn khác)

| # | Số liệu | Tình trạng trên test | Hỏi |
|---|---|---|---|
| 13 | Tên tàu đầy đủ | `VESSEL_SCHEDULE` chỉ có mã `ShipID` | Có bảng danh mục tàu (mã → tên) không? |
| 14 | Kế hoạch sản lượng tháng (TEU, xe) | Không có bảng | Phòng nào giữ, ở hệ thống nào? |
| 15 | Hàng bách hoá / hàng rời | Không có phân hệ | Quản lý ở hệ thống nào? |
| 16 | Lương, giờ làm thêm, phòng ban nhân sự | `PR_TIMEKEEPING_DATA` không có giờ công từ 07/2025; `IGREEN_QLNS` chưa truy cập | DB nhân sự prod có dữ liệu không? |
| 17 | Chi phí, lợi nhuận | `IGREEN_QLNS.SoCai` rỗng | Phần mềm kế toán nào? |
