# Module Quản lý vào ra: bảo vệ quét CCCD ở cửa (v1.21)

Trạng thái: user duyệt 21/12 bản GỌN (xem mục "Bản gọn đã chốt" cuối file); jsqr và migration đã được duyệt. Module `gate` (v1.20, đang là "Đang phát triển") thành module thật. Độc lập với TOS và biển số xe.

## Mục tiêu
- Bảo vệ quét CCCD của người qua cửa, hệ thống ghi giờ vào và giờ ra.
- Nhập số CCCD thì ra lịch sử vào ra của người đó và các thống kê.

## Cách đọc CCCD (quyết định chính)
| Cách | Độ chính xác | Phụ thuộc | Chọn |
|---|---|---|---|
| **Quét mã QR trên CCCD gắn chip** | Gần tuyệt đối. QR chứa: số CCCD, số CMND cũ, họ tên, ngày sinh, giới tính, địa chỉ, ngày cấp | Gói `jsqr` (nhỏ, không có phụ thuộc khác), chạy ngay trong trình duyệt bằng camera hoặc webcam | ✅ Chính |
| Đọc chữ trên thẻ bằng OCR (Tesseract.js, tiếng Việt) | Trung bình, sai khi ảnh mờ hoặc loá | Gói khoảng 10 MB cộng dữ liệu ngôn ngữ | Không làm đợt này |
| OCR qua dịch vụ ngoài (eKYC) | Cao | Gửi ảnh CCCD ra ngoài | ❌ Lộ dữ liệu cá nhân |
| Nhập tay số CCCD | Phụ thuộc người nhập | Không | ✅ Dự phòng khi thẻ cũ không có QR |

Ảnh CCCD **không gửi lên server và không lưu**. Ảnh chỉ được đọc trong trình duyệt, server nhận các trường chữ đã đọc được.

## Luật ghi vào/ra
- Mỗi lần quét: nếu người đó đang "trong cảng" (có lượt vào chưa có lượt ra) thì ghi **ra**, ngược lại ghi **vào**.
- Bảo vệ thấy hướng ghi trước khi bấm và đổi tay được.
- Có ô cổng hoặc cửa (danh mục nhập tay), lý do vào và ghi chú.
- Quét trùng trong vòng 60 giây thì bỏ qua.

## Thống kê
- Lượt vào và lượt ra theo giờ, theo ngày.
- Số người đang trong cảng.
- Thời gian ở lại trung bình và dài nhất.
- Cổng đông nhất.
- Người ở quá N giờ (cảnh báo).
- Người vào nhiều lần nhất.
- Theo một CCCD: danh sách lượt, tổng thời gian ở lại, lần cuối vào.

## Bảo mật (Nghị định 13/2023)
- Quyền mới:
  - `gate.scan`: bảo vệ ghi lượt;
  - `gate.gt_history.view`: tra lịch sử theo CCCD;
  - `gate.gt_stats.view` / `.export`: thống kê.
- Tra theo CCCD: kết quả hiện số CCCD che bớt (`0010****1234`). Mỗi lần tra ghi nhật ký `view.gate_person`.
- Lưu số CCCD, họ tên, ngày sinh, giới tính. **Không lưu địa chỉ.**
- Có hạn giữ dữ liệu (mặc định 12 tháng, chỉnh trong Cài đặt) và tự xoá khi quá hạn.

## Các bước
| # | Việc | Ai |
|---|---|---|
| 1 | Contract v1.21: API, quyền, luật ghi, che số | MODRIC (CR7 duyệt) |
| 2 | Bảng `gate.People`, `gate.Passes`, `gate.Gates`, migration, API ghi/tra/thống kê, test | MODRIC |
| 3 | Màn bảo vệ quét (camera, QR, nhập tay, xác nhận vào/ra) và màn tra cứu/thống kê. Gọi skill UI | NEYMAR |
| 4 | Review: auth và dữ liệu cá nhân | VAN_DIJK |
| 5 | Kiểm bằng Playwright với ảnh QR mẫu tự tạo (không dùng CCCD thật) | KANTÉ / CR7 |

## Cần bạn duyệt
- Cài gói `jsqr` cho frontend.
- 1 migration tạo 3 bảng ở schema mới `gate`, và migration cấp quyền.

## Nếu plan này sai, khả năng cao nhất ở đâu?
- Máy ở cổng có thể không có camera đủ nét để đọc QR. Khi đó phải dùng máy quét QR cầm tay: loại này giả lập bàn phím, app vẫn nhận được vì ô nhập nhận chuỗi QR.
- Luật "đang trong thì ghi ra" sai khi người đó đi cửa khác mà không quét. Lượt vào mở mãi sẽ làm lệch thống kê, nên cần đóng tự động sau 24 giờ.

## Bản gọn đã chốt (user 21/12, thay các mục trên nếu mâu thuẫn)
- Form bảo vệ: số CCCD, họ tên, ngày sinh, giới tính (nhập tay HOẶC chụp ảnh CCCD → jsqr đọc QR → tự điền, sửa được), Vào/Ra (chọn tay), ghi chú lý do. Giờ = giờ server lúc lưu.
- Tra cứu: theo CCCD ra lịch sử; thống kê cơ bản (lượt vào/ra theo ngày, đang ở trong, thời gian ở lại TB).
- Bỏ: cổng, chống quét trùng, che số, tự xoá. Ảnh không lưu, không gửi server.
