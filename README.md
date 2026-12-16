# Dashboard điều hành · Cảng Đình Vũ

Dashboard tổng quan cho Ban giám đốc. Màn hình cho xem nhanh sản lượng, hiệu suất khai thác, nhân sự & lương và tài chính, so với kế hoạch hoặc cùng kỳ. Bấm vào một chỉ số để xem chi tiết.

> **Dữ liệu mô phỏng.** Toàn bộ số liệu hiện là dữ liệu giả lập, chưa nối với hệ thống thật. Giao diện luôn hiện nhãn "Dữ liệu mô phỏng".

## Màn hình

| Màn | Nội dung chính |
|---|---|
| Tổng quan | 8 KPI chính, sản lượng và lợi nhuận theo tháng, danh sách "Cần chú ý" |
| Sản lượng | TEU, lượt tàu, cơ cấu luồng hàng, sản lượng theo hãng tàu và theo ngày |
| Hiệu suất khai thác | Năng suất cẩu, giải phóng tàu, thời gian tàu ở cảng, chiếm dụng bến/bãi, sẵn sàng thiết bị |
| Nhân sự & Lương | Lao động, quỹ lương, thu nhập bình quân, năng suất lao động, tăng ca (tổng hợp theo phòng/đội) |
| Tài chính | Doanh thu, chi phí, lợi nhuận, cầu doanh thu → lợi nhuận, doanh thu và chi phí trên mỗi TEU |

- Bộ lọc dùng chung cho mọi màn: Tháng / Quý / Năm, kỳ báo cáo, so với Kế hoạch hoặc Cùng kỳ.
- Bộ lọc nằm trên URL, nên có thể gửi đường link cho người khác xem đúng kỳ đó.
- Mỗi biểu đồ có thể chuyển sang dạng bảng và tải về file CSV.
- Có giao diện sáng và tối, dùng được trên điện thoại.

## Công nghệ

- **Backend:** .NET 9, ASP.NET Core Minimal API (`backend/DvpDashboard.Api`).
- **Frontend:** Angular 21 (standalone, signals, zoneless) và ECharts 6 (`frontend`).

## Chạy thử

Yêu cầu: .NET SDK 9 và Node.js 22.12 trở lên.

```bash
# 1. API, chạy tại http://localhost:5051
cd backend/DvpDashboard.Api
dotnet run

# 2. Giao diện, mở http://localhost:4200 (các lời gọi /api tự chuyển sang cổng 5051)
cd frontend
npm install
npm start
```

## Cấu trúc

```
backend/DvpDashboard.Api/
  Program.cs              Endpoint: GET /api/meta, GET /api/dashboard/{tab}
  Data/IPortDataSource.cs Hợp đồng nguồn dữ liệu (TOS, HRM, ERP…)
  Data/Mock/              Nguồn dữ liệu mô phỏng
  Kpi/KpiRegistry.cs      Định nghĩa 25 KPI: công thức, đơn vị, chỉ tiêu, ngưỡng cảnh báo
  Kpi/PortMetrics.cs      Tính giá trị và chỉ tiêu theo kỳ
  Features/               Dựng KPI, biểu đồ và cảnh báo cho từng màn
frontend/src/app/
  core/                   Model, định dạng số kiểu Việt Nam, giao diện sáng/tối, trạng thái bộ lọc
  shared/                 Thẻ KPI, thẻ biểu đồ (biểu đồ / bảng / CSV), cấu hình ECharts
  features/               Màn Tổng quan và màn chi tiết dùng chung
  layout/                 Thanh bộ lọc
```

## Nối dữ liệu thật

1. Viết một lớp mới cài đặt `IPortDataSource`, đọc dữ liệu từ TOS, HRM, ERP…
2. Đổi dòng đăng ký sau trong `Program.cs` sang lớp mới:

   ```csharp
   builder.Services.AddSingleton<IPortDataSource, MockPortDataSource>();
   ```

Chỉ tiêu cố định và ngưỡng cảnh báo được sửa tại `Kpi/KpiRegistry.cs`.

### Trước khi nối dữ liệu thật

Mock không có các tình huống dưới đây, nhưng dữ liệu thật sẽ có. Cần xử lý trước khi chạy thật.

| Việc | Vì sao |
|---|---|
| Kỳ chưa hết tháng (DataEnd rơi giữa tháng) | Kế hoạch đang lấy trọn tháng nên thực hiện luỹ kế luôn trông như thiếu. Phải chia kế hoạch theo số ngày, hoặc chỉ so khi tháng đã khoá sổ. |
| Mỗi nguồn có DataEnd riêng | TOS có số theo ngày, còn HRM và ERP chỉ khoá sổ theo tháng. Dùng chung một DataEnd thì lương và tài chính tháng gần nhất sẽ thiếu. |
| Giá trị tham chiếu âm (kế hoạch lỗ, cùng kỳ lỗ) | % tăng giảm, biểu đồ thác nước và chiều tốt/xấu đều đang ngầm coi số tham chiếu là dương |
| Truyền khoảng ngày xuống nguồn dữ liệu, hoặc tổng hợp sẵn theo ngày/tháng | Hiện mỗi request quét toàn bộ lịch sử 150–300 lần. Với dữ liệu nhiều năm, chi phí tăng theo tổng lịch sử chứ không theo kỳ đang xem. |
| Đọc dữ liệu theo snapshot | Một response đọc dữ liệu hàng chục lần. Nếu nguồn làm mới giữa chừng, các con số trong cùng một màn sẽ lệch nhau. |
| Khởi động không phụ thuộc nguồn | `Program.cs` nạp dữ liệu ngay khi khởi động, nên TOS/HRM/ERP mất kết nối thì API khởi động lại liên tục. Cần nạp lười, có retry, và có trạng thái "dữ liệu chưa sẵn sàng". |
| Nguồn rỗng (DataStart > DataEnd) | `GetMeta` sẽ ném exception, màn hình đứng ở trạng thái lỗi |
| Múi giờ | Thời điểm UTC từ TOS phải đổi về ngày theo giờ Việt Nam trước khi tạo `DateOnly` |
| Mẫu số bằng 0 (cẩu có ca nhưng 0 giờ, khu bãi sức chứa 0, phòng 0 người) | Hiện chỉ chặn lỗi chia cho 0. Đối tượng đó biến mất khỏi biểu đồ xếp hạng, khỏi bảng và cả khỏi danh sách cảnh báo, màn hình không báo gì. Nên giữ dòng, hiện "—", và phát cảnh báo chất lượng dữ liệu (vd "Cẩu QC06 có ca nhưng không có giờ làm việc"). |

Đã xử lý sẵn:
- Mẫu số bằng 0 không còn làm lỗi cả màn.
- Khoá rỗng (hãng tàu, cẩu, khu, phòng) gom vào nhóm "Không xác định".

## Lưu ý trước khi dùng thật

- **Chưa có đăng nhập và phân quyền.** Phải bổ sung trước khi nối dữ liệu lương và tài chính thật.
- **.NET 9 đã hết hỗ trợ từ tháng 11/2026.**
  - Để nâng lên .NET 10, đổi `TargetFramework` trong file `.csproj` thành `net10.0`.
  - Nếu tạm giữ .NET 9, máy chủ phải chạy runtime **9.0.10 trở lên**. Bản 9.0.0–9.0.9 dính lỗi request smuggling của Kestrel (CVE-2025-55315, CVSS 9.9).
- **Không chạy production với `ASPNETCORE_ENVIRONMENT=Development`.** Cả hai profile trong `launchSettings.json` đều là Development, chỉ dùng khi phát triển.
- **Toolchain frontend:** `npm audit` báo một số lỗ hổng ở gói dùng khi build (bản build gửi tới người dùng không bị ảnh hưởng). Chạy `npm audit fix` rồi build lại.
- Lương hiện chỉ có số tổng hợp theo phòng/đội, chưa có chi tiết từng người.
