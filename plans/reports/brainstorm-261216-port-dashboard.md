# Brainstorm — Dashboard tổng quan Cảng (Đình Vũ, Hải Phòng)

Ngày: 2026-12-16 · Trạng thái: **Thiết kế đã duyệt** · Tham khảo: `Update BC QLTS.zip` (prototype báo cáo tháng + tài liệu BA logic dashboard tài sản công)

## 1. Bài toán & yêu cầu
- Người dùng chính: **Ban giám đốc** — xem nhanh tình hình (tốt/xấu, chỗ bất thường), drill-down 1-2 cấp. Không phải dashboard điều độ realtime.
- Mục tiêu: trực quan nhất, dễ dùng nhất, tối ưu nhất.
- Stack: **.NET (10) Web API + Angular** (bản stable mới nhất). Data: **mock** (quy mô tự đặt).
- Phạm vi v1: 5 màn — Tổng quan, Sản lượng, Hiệu suất khai thác, Nhân sự & Lương, Tài chính. **Làm cả 5 màn một lượt** (user chọn, bỏ bước demo giữa chừng).
- Lương: v1 chỉ tổng hợp theo phòng/đội; mức chi tiết từng người **quyết định sau** (data model vẫn giữ grain nhân viên).
- Biểu đồ: **ECharts** (ngx-echarts).

## 2. Phương án đã cân nhắc
| | A. Mock JSON ở FE | **B. .NET API + mock in-memory (CHỌN)** | C. .NET + SQL Server seed |
|---|---|---|---|
| Tốc độ | Nhanh nhất | Nhanh | Chậm (DB, migration) |
| Đúng stack | Không | Có | Có |
| Đổi sang data thật | Viết lại | Thay `IPortDataSource` | Gần production |
| Lý do loại/chọn | Không dùng .NET | Đủ cho v1, mở đường data thật | Thừa khi chưa biết nguồn thật (TOS/HRM/ERP) |

## 3. Giải pháp chốt
### 3.1 Khung UX (kế thừa BC QLTS)
- Thanh lọc chung sticky: Kỳ (Ngày/Tháng/Quý/Năm, mặc định tháng hiện tại) · So sánh (Kế hoạch | Cùng kỳ) · Xuất báo cáo · Thời điểm cập nhật. Đồng bộ query param URL.
- Mỗi tab: hàng KPI đầu tab → các `report-card` (toggle Biểu đồ/Bảng, tooltip, xuất, ⓘ công thức).
- Ô KPI: giá trị, % đạt KH, Δ cùng kỳ, sparkline 12 tháng, màu trạng thái (xanh ≥100% KH, vàng 90–100%, đỏ <90%; đảo chiều với KPI "càng thấp càng tốt").
- Số rút gọn kiểu VN (12,5 tỷ; 82.430 TEU). Màu chỉ cho trạng thái. Tổng quan vừa 1 màn 1080p, responsive mobile.

### 3.2 Nội dung màn hình
| Màn | KPI | Báo cáo |
|---|---|---|
| Tổng quan | 8 ô: TEU, lượt tàu, NS cẩu, thời gian tàu làm hàng, doanh thu, lợi nhuận, quỹ lương, TEU/người | Sản lượng tháng vs KH · Danh sách "Cần chú ý" tự sinh từ ngưỡng KPI · Click ô → tab |
| Sản lượng | TEU, % KH, lượt tàu, TEU/tàu, xuất/nhập/nội địa | Tháng vs KH vs cùng kỳ (combo) · Cơ cấu xuất/nhập, hàng/rỗng, 20'/40' · Top hãng tàu/khách hàng (Pareto) · Calendar heatmap ngày |
| Hiệu suất khai thác | GCR (moves/cẩu/giờ), BPH (moves/tàu/giờ), thời gian tàu nằm cầu, chiếm dụng cầu/bãi, dwell time | NS từng cẩu vs chuẩn · Xu hướng tháng · Phân bổ thời gian tàu · Chiếm dụng bãi theo khu (ngưỡng 70/85%) · Sẵn sàng thiết bị |
| Nhân sự & Lương | Lao động, quỹ lương, lương BQ, lương/TEU, TEU/người, giờ tăng ca | Quỹ lương vs sản lượng · Theo phòng/đội · Cơ cấu lương (cơ bản/khoán/tăng ca/phụ cấp) · Tăng ca theo đội |
| Tài chính | Doanh thu, chi phí, LNTT, biên LN, DT/TEU, CP/TEU | DT-CP-LN vs KH · Cơ cấu DT theo dịch vụ · Waterfall lợi nhuận · Cơ cấu chi phí |

### 3.3 Kiến trúc
- **Backend** .NET 10: thư mục theo feature (Overview, Throughput, Operations, Workforce, Finance). `IPortDataSource` → `MockPortDataSource` (seed cố định, deterministic). Endpoint trả view-model sẵn cho chart (`kpis[]`, `series[]`, `rows[]`). OutputCache/IMemoryCache.
- **KPI registry** (single source of truth): mã, tên, đơn vị, công thức, chiều tốt, ngưỡng → `/api/kpi-definitions`; dùng cho màu trạng thái, ⓘ, "Cần chú ý", sinh tài liệu BA.
- **Mock nhất quán**: sinh từ fact grain ngày cho 2025–2026: VesselCall → moves → TEU → doanh thu xếp dỡ, lương khoán; yard/gate/thiết bị theo ngày; workforce theo tháng × phòng ban × nhân viên; kế hoạch tháng. Mùa vụ (Tết giảm), tăng trưởng ~8%/năm. Quy mô cấu hình qua `MockOptions` (vd ~650K TEU/năm, 2 cầu bến, 4 STS, ~10 RTG, ~900 lao động — **số mô phỏng, không phải số thật của cảng**), UI gắn nhãn "Dữ liệu mô phỏng".
- **Frontend** Angular: standalone + signals, lazy route mỗi tab, component dùng lại `kpi-tile`, `report-card`, `filter-bar`; ngx-echarts + theme token; định dạng vi-VN.

## 4. Rủi ro & lưu ý
| Rủi ro | Giảm thiểu |
|---|---|
| Làm 5 màn một lượt không demo giữa chừng → sếp đổi ý phải sửa nhiều | KPI registry + component dùng chung để thay đổi tập trung 1 chỗ |
| Định nghĩa KPI khác nhau giữa các cảng (GCR gross/net...) | Công thức hiển thị ⓘ; phòng Khai thác xác nhận trước khi nối data thật |
| Lương/tài chính là dữ liệu nhạy cảm | v1 mock không auth; **bắt buộc auth + phân quyền trước khi nạp data thật** |
| Tích hợp data thật (TOS/HRM/ERP) là phần lớn nhất | Ngoài phạm vi v1; đã cô lập sau `IPortDataSource` |

## 5. Tiêu chí thành công
- Tổng quan trả lời "tốt/xấu, chỗ nào bất thường" không cần cuộn ở 1080p.
- Mọi số liệu đối soát được với nhau (DT/TEU, lương/TEU ổn định hợp lý theo tháng).
- Mọi KPI có công thức ⓘ; mọi report có Bảng tương ứng Biểu đồ.
- Build BE + FE không lỗi/không warning; chạy local 1 lệnh mỗi tầng.

## 6. Bước tiếp theo
1. Lập plan chi tiết (`plans/{YYMMDD-HHMM}-port-dashboard/`) theo phase: khung dự án + mock + KPI registry → 5 màn → xuất Excel/PDF + mobile.
2. Sau v1: auth/phân quyền, lương chi tiết, nối data thật.
