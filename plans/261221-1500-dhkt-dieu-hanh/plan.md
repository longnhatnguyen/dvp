# Plan: 2 module mới theo bố cục ĐHKT (Container điều hành, Ô tô điều hành)

Trạng thái: **đã duyệt 21/12/2026 (gồm migration chép thô), đang làm**. Đặc tả: contract v1.19 mục 20. Quyết định: kế hoạch/định mức/sức chứa → **màn nhập tay**; độ trễ "Hiện tại" → tạm dùng số đồng bộ gần nhất, user chỉnh sau; DB test là số rác → **chỉ cần đủ trường**, không thêm luật làm sạch (tàu/xe/cont "đang mở" = chưa có giờ rời/ra), không chặn vì số vô lý. Loại: Lớn (2 module, mã quyền mới → contract v1.19, migration chép thô, BE + FE).
Nguồn yêu cầu: 4 ảnh trang mẫu ĐHKT (Google Sites) user gửi 21/12/2026; đối chiếu dữ liệu: `plans/reports/doi-chieu-yeu-cau-dhkt-261218.md`.

## Mục tiêu
Thêm 2 module **Điều hành Container** và **Điều hành Ô tô** theo bố cục ĐHKT (2 chế độ: *Hiện tại* và *Định kỳ* Tuần/Tháng/Quý/Năm, nút Chế độ TV), giữ phong cách sáng, tinh gọn của dashboard hiện có. Module Container/RoRo cũ giữ nguyên. Hàng bách hoá (chính là hàng rời): tạm chưa làm (user chốt 21/12; TOS không có).

## Ràng buộc cứng
- Chỉ hiện chỉ số có dữ liệu thật trong DB local (chép thô từ TOS). Không suy diễn công thức, không bịa ngưỡng.
- Chỉ số cần kế hoạch/định mức/sức chứa: theo quyết định của user (câu hỏi khi duyệt).
- Không truy vấn thẳng TOS từ dashboard. Biển số xe là dữ liệu nhạy cảm → mã quyền riêng.
- Phân quyền tới thẻ như mọi màn (contract mục 4, 8).

## Mức đáp ứng theo 4 ảnh (tóm tắt)

| Khối | Đáp ứng |
|---|---|
| Container – Định kỳ: sản lượng TEU, theo hãng, NS BQ, TG xe qua cổng | Có rồi |
| Container – Định kỳ: NS nhập/xuất tách, CY/Shipside | Làm được, cần chép thêm cột |
| Container – Hiện tại: tàu ở cầu, tiến độ đã làm, NS hiện tại | Làm được, cần chép thêm cột |
| Container – Hiện tại: xe trong bãi quá 30 phút, tồn bãi theo loại/hãng | Làm được, cần chép thêm cột; tồn bãi cần làm sạch hồ sơ cũ |
| Container – lấp đầy bãi | Làm được nếu chép bảng `BLOCK`; đơn vị sức chứa chưa xác nhận |
| Tổng kế hoạch của tàu, ETC | **Không có** (TOS trống) → bỏ |
| % hoàn thành kế hoạch, định mức 25 mv/h, chuẩn 30 phút | Nhập tay |
| Ô tô: sản lượng, theo hãng xe, tồn bãi theo hãng xe, NS xe/h, tàu đang làm | Làm được, cần chép thêm cột |
| Ô tô: lấp đầy bãi (sức chứa 2.100), kế hoạch, định mức 60 xe/h | Nhập tay (`RORO_BLOCK.CAPACITY` = 0) |
| "Hiện tại" trễ vài phút | Đồng bộ hiện tại nhanh nhất 1 giờ/lần, DB thử nghiệm |

## Các bước
1. **Contract v1.19** (CR7): module `opc` (Điều hành Container), `opr` (Điều hành Ô tô), cây mã thẻ, mã `opc.trucks.plate` cho biển số, DTO 2 chế độ, endpoint `GET /api/ops/container`, `/api/ops/roro`.
2. **Chép thô mở rộng** (MODRIC): thêm cột vào 6 bảng `tos.*` (DMethod_CD, StartDate, CARGO_TYPE, OprID của CNTR_DETAILS, Manufacturer/DateIn/DateOut RoRo, TruckNo/CntrNo/CJMode_CD/cBlock/EQU_NO của cổng…), thêm bảng `BLOCK`. Migration + nạp lại toàn bộ (chép theo trang 5.000 dòng). **Cần user duyệt migration.**
3. **BE** (MODRIC): truy vấn 2 module, 2 chế độ, lọc theo quyền; test bắt buộc theo contract.
4. **FE** (NEYMAR): skill `ui-ux-pro-max` + `dataviz` trước khi code; 2 màn, chuyển chế độ, Chế độ TV; loading/error/empty; thẻ "chưa có nguồn" theo contract mục 13.
5. **Đối chiếu số thật** với TOS (chỉ đọc) từng thẻ; **VAN_DIJK review** (chạm auth).
6. Build 0 warning, test xanh; báo user, commit khi user bảo.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Ở dữ liệu "Hiện tại": DB test có nhiều hồ sơ cont/xe cũ chưa đóng (8.980 cont quá 90 ngày), nên tồn bãi, xe trong bãi, tàu đang ở cầu có thể ra số vô lý dù code đúng. Cần đối chiếu số thật sớm (ngay sau bước 2) trước khi làm giao diện. Thứ hai: đơn vị `BLOCK.CAPACITY` chưa rõ nên % lấp đầy có thể sai.
