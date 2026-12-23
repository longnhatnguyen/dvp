# Quản lý vào ra: nhận cả CMND, lưu loại giấy (contract v1.27)

User chốt 21/12: cổng nhận CMND (9 số, CMND cũ 12 số) bên cạnh CCCD, có lưu loại giấy. Lưu ý pháp lý: CMND hết giá trị từ 01/01/2025 (Luật Căn cước 2023). Nhận là quyết định nghiệp vụ của cảng.

## Quyết định thiết kế
| # | Quyết định | Lý do / đánh đổi |
|---|---|---|
| 1 | Thêm cột `gate.Passes.DocType` varchar(4): `CCCD` \| `CMND`, NOT NULL, mặc định `CCCD` cho dòng cũ | CMND cấp 2012–2016 có loại 12 số, nên không suy ra loại từ độ dài được. Đánh đổi: thêm 1 migration Gate |
| 2 | Luật số giấy: `CCCD` đúng 12 số; `CMND` 9 hoặc 12 số | Giữ luật cũ cho CCCD, không nới lỏng chung |
| 3 | Một người có thể có cả CMND lẫn CCCD (2 số khác nhau): **không** tự gộp | Gộp cần bảng đối chiếu, không có nguồn. Thống kê "đang ở trong" tính theo từng số giấy như hiện nay |
| 4 | Tra cứu: 9 hoặc 12 số thì tra đúng số đó; còn lại tìm một phần như cũ | Sửa luật hiện chỉ coi 12 số là khớp đúng |
| 5 | Bỏ `docType` khi gửi lên thì mặc định `CCCD` | Client cũ không vỡ |

## Các bước
| Phase | Việc | Người làm | Trạng thái |
|---|---|---|---|
| 0 | Commit bản sửa OCR CCCD đang chờ (user thử thật xong) | CR7 | Chờ user |
| 1 | Contract v1.27: mục 22.1 (cột `DocType`), 22.4 (body, `PassDto` có `docType`, luật số giấy, tra cứu 9/12 số, câu lỗi), migration `GateDocTypeV127` | CR7 | Chưa làm |
| 2 | Backend: `GateRules` theo loại giấy, entity và cấu hình, migration, DTO; POST, PUT, `last`, tìm kiếm; nhật ký sửa ghi đổi loại giấy. Test: hợp lệ và không hợp lệ theo loại, client không gửi `docType`, dòng cũ = CCCD, sửa đổi loại giấy | MODRIC | Chưa làm |
| 3 | Frontend: nút chọn loại giấy (CCCD / CMND) ở form ghi và form sửa; validate 12 số hoặc 9/12 số; nhãn "Số giấy"; bảng lịch sử và thẻ mobile có cột loại; tra cứu 9/12 số. OCR: nhận tiêu đề "CHỨNG MINH NHÂN DÂN" → `CMND`, số 9 số, nhãn "Họ tên", "Sinh ngày", ngày dạng `04-12-1993`. Spec gate-rules thêm ca CMND (dữ liệu giả) | NEYMAR | Chưa làm |
| 4 | Gate: `dotnet build`, `ng build` 0 warning; `dotnet test` xanh; spec frontend xanh; VAN_DIJK review (chạm API, schema, chưa chạm auth) | CR7 / VAN_DIJK | Chưa làm |

Ước lượng: khoảng 10–12 file, 300–400 dòng (kèm test và migration) → Lớn.

## Cần user duyệt
- Chạy migration Gate `GateDocTypeV127` trên DB dev (thêm cột, dòng cũ nhận `CCCD`).
- Kế hoạch này.

## Ngoài phạm vi
- Gộp lịch sử của một người giữa số CMND và số CCCD.
- Đọc mặt sau, đọc giấy tờ khác (hộ chiếu, bằng lái).
- Thống kê tách theo loại giấy (chỉ thêm khi user cần).

## Nếu plan này sai, khả năng cao nhất ở đâu?
- **Quyết định 3:** nếu bảo vệ cần biết "người này đang ở trong" khi họ vào bằng CMND mà ra bằng CCCD, thống kê sẽ lệch: lượt vào bị treo là "đang ở trong". Nên hỏi lại khi có ca thật.
- **OCR CMND:** mới thử trên 1 ảnh (chụp màn hình, chữ in, số màu đỏ). Số in màu đỏ có thể bị bước lấy kênh sáng nhất làm mờ. Có thể phải xử lý ảnh riêng cho dòng số.
