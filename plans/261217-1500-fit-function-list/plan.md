# Plan: đưa dashboard khớp Function List

Nguồn yêu cầu: Function List (user gửi 17/12/2026). Đối chiếu hiện trạng: phân tích gap trong hội thoại cùng ngày.
Trạng thái: **Đã duyệt 17/12/2026**, đang làm phase 2.

## Mặc định đã chọn (đổi được khi duyệt)
- Kho tổng hợp: SQL Server (dev: `.\SQLEXPRESS`), DB `DvpDashboard`. Auth (Identity) chuyển theo, bỏ SQLite.
- TOS `RTC_TEST` chỉ đọc, `READ UNCOMMITTED`; đồng bộ chạy khi người có quyền bấm; tự động để sau.
- Container (TEU) và RoRo (số xe + tấn) lấy từ TOS; hàng rời import Excel.
- Realtime và theo ca: **để phase 6**, giai đoạn đầu chỉ ngày → năm, khoảng tuỳ chọn, luỹ kế.
- Kỳ ghi nhận tàu giáp tháng: mặc định theo ngày tàu rời cầu, sửa tay có lý do + audit.
- RoRo `CargoClass` 1 = xe nguyên chiếc, 3 = máy móc/khác (tạm); `Weight` là tấn, dòng > 100 coi là kg.

## Phase
| # | Phase | Lead | Nội dung chính | Trạng thái |
|---|---|---|---|---|
| 1 | Hạ tầng dữ liệu | culi-be | EF Core SQL Server, migration mới, chuỗi kết nối trong User Secrets, bỏ mock | ✅ Xong (464671f, review đạt) |
| 2 | Đồng bộ TOS | culi-be | Sync Container + RoRo về bảng tổng hợp theo ngày/chuyến, **chỉ bấm tay** (chưa tự động); log từng lần chạy; giờ cập nhật gần nhất; bảng kỳ ghi nhận chuyến tàu | Chờ |
| 3 | Phân quyền 3 cấp | culi-be + culi-fe | Module (Container, RoRo, Hàng rời, Tài chính, Nhân sự) → Báo cáo → Thao tác (xem, chi tiết, xuất Excel, đồng bộ); quyền lưu DB; migration chuyển quyền cũ; contract trước, code sau | Chờ |
| 4 | Khung báo cáo chung | culi-be + culi-fe | Kỳ ngày/tuần/tháng/quý/năm/tuỳ chọn/luỹ kế; so kỳ trước, cùng kỳ, kế hoạch; tăng trưởng; biểu đồ + bảng; bộ lọc; xuất Excel/PDF, in; menu theo module | Chờ |
| 5 | Hàng rời + tiện ích | culi-be + culi-fe | Import Excel (mẫu, kiểm từng dòng, lịch sử); drill-down; lưu bộ lọc; yêu thích; tự làm mới; chế độ TV | Chờ |
| 6 | Quản trị bổ sung + realtime | culi-be + culi-fe | Chức vụ; CRUD phòng ban; cấu hình phiên/khoá; màn lịch sử đăng nhập; realtime, theo ca | Chờ |

Mỗi phase: build 0 warning, test xanh, culi-qa viết test hành vi, culi-reviewer review độc lập (bắt buộc với phase 3 vì chạm auth), gộp `main` local. Chi tiết từng phase viết vào `phase-0X-*.md` khi bắt đầu phase đó.

## Gói cần cài (xin duyệt từng gói khi tới phase)
- Phase 1: `Microsoft.EntityFrameworkCore.SqlServer` 9.x (thay `...Sqlite`).
- Phase 4: xuất Excel `ClosedXML`; PDF in từ trình duyệt (không thêm gói) hoặc `QuestPDF`.
- Phase 5: đọc Excel dùng lại `ClosedXML`.

## Rủi ro
- Dữ liệu TOS test hụt từ 06/2026 (container) → báo cáo thật sẽ trống vùng đó; không phải lỗi code.
- Mapping chỉ tiêu ↔ bảng TOS nhiều chỗ chưa có ngưỡng/định nghĩa chính thức (xem tài liệu BA mục 5).
- Đổi DB làm mất dữ liệu tài khoản SQLite hiện có → seed lại; cần xác nhận không có dữ liệu thật.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Ở phase 3: mô hình quyền Module×Báo cáo×Thao tác có thể chưa khớp cách công ty thật sự phân quyền (user đã chốt: chỉ phòng ban nội bộ, không chặn theo khách hàng/hãng tàu; rủi ro còn lại là ranh giới báo cáo giữa các phòng), khiến phải làm lại sau khi đã migrate. Thứ hai là phase 2: định nghĩa "sản lượng" (theo cầu tàu hay theo kỳ ghi nhận, TEU tính từ ISO size thế nào) có thể khác cách phòng Kế hoạch đang báo cáo, làm số dashboard lệch số báo cáo giấy.

## Ghi chú cho phase 4 (giao diện)
- User gửi template "Project Portfolio Management Dashboard in Excel" (17/12) làm tham khảo. Lấy bố cục: hàng KPI có so kỳ trước, "Cập nhật lúc" góc phải, chọn kỳ trên đầu, kế hoạch vs thực tế, xu hướng có vạch kế hoạch, bảng dưới biểu đồ (điểm vào drill-down), menu trái theo module. Không lấy donut/gauge/phễu/heat map/icon to/ảnh trang trí (ux-research mục 4).
- Function List thắng ux-research ở 2 điểm: có tự làm mới (chỉ sau mỗi lần sync, không theo giây) và bộ lọc linh hoạt.

## Mẫu giao diện user gửi (17/12, `ui-ref/`) — chuẩn cho lượt FE sau phase 2b
- `kpi-tiles.png`: ô KPI viền trái theo trạng thái, badge % góc phải, số lớn + đơn vị, 2 dòng so sánh (giá trị tham chiếu + chênh lệch tuyệt đối và %), sparkline nhãn kỳ đang xem. Sau 2b không còn KH → dòng so sánh là cùng kỳ / chỉ tiêu cố định; màu và badge PHẢI theo `status` từ API (`none` = trung tính).
- `mix-and-operators.png`: (a) "Cơ cấu sản lượng": các thanh 100% xếp chồng theo nhóm (Tác nghiệp, Tình trạng, Kích cỡ), mỗi nhóm có tổng + chip đơn vị (TEU/cont), chú giải có số tuyệt đối. (b) "Sản lượng theo hãng khai thác (Top 5)": thanh ngang xếp hạng, số + %, gộp "Khác (N)", dòng tổng, link "Xem tất cả N hãng", bấm thanh để lọc chéo (lọc chéo = phase 5).
- Phóng to thẻ (user 17/12, `report-cards-current.png` là màn hiện tại): bấm vào thẻ báo cáo nào thì thẻ đó mở to gần toàn màn (dialog/overlay) để xem chi tiết: biểu đồ lớn hơn, nhãn đầy đủ (vd hãng khai thác đủ 14 hãng), bảng số bên dưới, giữ nút biểu đồ/bảng/xuất; đóng bằng Esc, nút X, bấm nền; focus trap, trả focus về thẻ; trên điện thoại là toàn màn. Bấm vào nút trong thẻ (đổi biểu đồ/bảng, tải xuống, info) KHÔNG mở phóng to. Thẻ thường giữ dạng gọn (vd Top 5 hãng + "Khác"), bản phóng to hiện đủ.

## Chỉ thị 17/12 (chiều): bám đúng Function List
- Menu theo module: Tổng quan · Container · RoRo · Hàng rời · Tài chính · Nhân sự · Dữ liệu · Quản trị.
- Có data: Container (Sản lượng + Hiệu suất khai thác), RoRo (xe, tấn, lượt tàu, hãng, Nhập/Xuất) → làm thật.
- Chưa có data/yêu cầu: Hàng rời (chờ mẫu Excel; ClosedXML đã duyệt), Tài chính, Nhân sự, đồng bộ tự động, kỳ realtime/ca, so kế hoạch → "Đang phát triển".
- Contract v1.7 (MODRIC): endpoint RoRo, Tổng quan chỉ Container+RoRo, kỳ ngày/tuần/tuỳ chọn/luỹ kế, so kỳ trước/cùng kỳ.
- Sau đó: phase 3 phân quyền 3 cấp theo module; phase 4 xuất Excel/PDF/in; phase 5–6 drill-down, lưu bộ lọc, yêu thích, tự làm mới, TV, quản trị phòng ban/chức vụ/nhóm.
