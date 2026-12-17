# Brainstorm: bộ chỉ số cho Ban lãnh đạo (17/12/2026)

## Vấn đề
- Function List không nêu chỉ số cụ thể; bộ chỉ số hiện tại do nhóm tự chọn (brainstorm 16/12, BA 17/12).
- Chỉ thị user: không có data thì bỏ, không suy diễn. Chốt: **có data trong TOS thì giữ**.

## Phân loại (đối chiếu `db-analysis-261217-rtc-test-tos.md`, contract mục 12.2 và 13)

| Nhóm | Chỉ số | Quyết định |
|---|---|---|
| A. Đếm/cộng thẳng từ TOS | TEU, số cont, lượt tàu, TEU/lượt, cơ cấu dỡ/xếp·hàng/rỗng·cỡ (gồm tỷ lệ rỗng), theo hãng, theo ngày; RoRo số xe, Nhập/Xuất, theo hãng | Giữ |
| B. Có data, cách tính nhóm tự chốt | Năng suất giải phóng tàu, thời gian tàu ở cảng, chiếm dụng cầu bến, lưu bãi, xe qua cảng, khối lượng RoRo, lượt tàu RoRo, xe/lượt RoRo | Giữ (user: "có data thì làm"); công thức hiện trong nút ⓘ |
| C. Không có data / số tự đặt | Ngưỡng 25% rỗng, 70% cầu bến và mọi cảnh báo "Cần chú ý" dựa trên chúng; kế hoạch; năng suất cẩu; chiếm dụng bãi; chi phí, lợi nhuận, lương | Bỏ |
| Có data, chưa đối chiếu | Doanh thu (`INV_VAT`; hoá đơn dừng từ T6/2026, chưa đối chiếu kế toán) | Giữ "Đang phát triển" |

## Việc phải làm (chưa làm, chờ duyệt)
1. Contract trước: bỏ `Threshold`/`target` cố định của `empty_ratio`, `berth_occupancy`; `alerts` luôn rỗng; ô KPI không còn nhãn "Ngưỡng", "Vượt ngưỡng", "Trong ngưỡng".
2. Backend: `KpiRegistry` bỏ `Threshold`/`Tolerance`; test cảnh báo sửa theo.
3. Frontend: Tổng quan bỏ khối "Cần chú ý" (câu kết luận giữ, bỏ vế "vượt ngưỡng"); ô KPI bỏ dòng ngưỡng.

## Rủi ro
- Nhóm B vẫn là cách tính chưa ai duyệt: số lạ (vd 2 lượt tàu RoRo, 8 phút/xe) sẽ bị hỏi. Nên gửi công thức cho phòng Khai thác.
- Mất cảnh báo: Tổng quan không còn chỗ "cần xử lý" cho tới khi có ngưỡng chính thức.

## Nếu sai, khả năng cao nhất ở đâu
Nhóm B: dữ liệu test (cổng, RoRo thiếu `ShipKey`) làm số trông sai dù công thức đúng; hoặc ngược lại công thức sai mà số trông hợp lý.
