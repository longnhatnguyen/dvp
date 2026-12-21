# Điều hành Container và Ô tô: nguồn dữ liệu và cách tính

- **Ngày:** 21/12/2026
- **Nguồn đối chiếu:** DB TOS test `RTC_TEST`, cùng code dashboard (`backend/DvpDashboard.Api`) và contract v1.19 mục 20.
- **Phạm vi:** 2 module Điều hành Container (`opc`) và Điều hành Ô tô/RoRo (`opr`), mỗi module có chế độ Hiện tại và Định kỳ.
- **Người đọc:** anh em dev và vận hành TOS. Nhờ review giúp: dashboard lấy đúng trường chưa, tính đúng chưa.

## 0. Quy ước chung

| Mục | Nội dung |
|---|---|
| Nguồn | Dashboard không đọc thẳng TOS. Mỗi lần đồng bộ, dashboard chép nguyên bảng/cột TOS về DB riêng: cùng tên bảng, cùng tên cột, chỉ những cột cần dùng. Tài liệu này ghi tên bảng/cột gốc của TOS. |
| Cách chép | `QUAYJOB`, `RORO_QUAYJOB` chép theo `Fdate`. `GATE_MONITOR` chép theo `TimeIn`. `CNTR_DETAILS` chép theo `DateOut`; riêng các dòng `DateOut IS NULL` (cont còn trong bãi) được chép lại toàn bộ ở mỗi lần đồng bộ. `VESSEL_SCHEDULE`, `RORO_CARGO_DETAILS`, `BLOCK` chép cả bảng. |
| Mốc "hiện tại" (`asOf`) | Giờ của lần đồng bộ thành công gần nhất, không phải giờ thật. Chưa đồng bộ lần nào thì mọi số để trống. |
| Giờ | Giờ TOS coi là giờ Việt Nam. |
| Tàu đang ở cầu | `VESSEL_SCHEDULE.BerthDate IS NOT NULL AND ATD IS NULL` |
| Xe trong cảng | `GATE_MONITOR.TimeIn IS NOT NULL AND TimeOut IS NULL` |
| Cont/xe trong bãi | `DateIn IS NOT NULL AND DateOut IS NULL` |
| Tác nghiệp đã xong | `Job_Status = 'C'` (Completed) `AND Fdate IS NOT NULL` |
| `QUAYJOB.Job_Status` (anh em TOS xác nhận 21/12) | `A` = Active, `B` = Begin, `C` = Completed (đã xong). Chỉ `C` có `Fdate` |
| Dỡ / xếp | `Job_Type_RF = 'DS'` (Nhập) / `'LD'` (Xuất) |
| TEU | Theo ký tự đầu `ISO_SZTP`: `4` hoặc `L` = 2 TEU; mọi mã khác = 1 TEU |
| Làm sạch | Không thêm luật làm sạch ngoài các điều kiện ghi trong bảng. Hồ sơ chưa đóng trên DB test (vd tàu không có `ATD`) sẽ làm số vô lý; chấp nhận. |
| Nhập tay | Kế hoạch tháng, định mức, chuẩn, sức chứa bãi ô tô: **nhập tay trên dashboard, không lấy từ TOS**. Lưu ở bảng riêng của dashboard. Chưa nhập thì số liên quan để trống. |

### Năng suất theo tác nghiệp (dùng ở nhiều chỗ, gọi tắt là **NS-TN**)

```
Mỗi chuyến (ShipKey):  n = số lần tác nghiệp,  h = giờ từ Fdate đầu tới Fdate cuối của chính các lần đó
Gộp nhiều chuyến:      NS = Σ n ÷ Σ h
Loại chuyến có n < 2 hoặc h = 0. Loại dòng có ShipKey trống.
```

### Kỳ ghi nhận của chuyến (chế độ Định kỳ)

Tháng ghi nhận = tháng sửa tay trên dashboard nếu có; nếu không: tháng `VESSEL_SCHEDULE.ATD`; chưa có ATD thì tháng của `Fdate` cuối của chuyến.

---

## 1. Điều hành Container, chế độ Hiện tại (`opc_now`)

### 1.1 Chỉ tiêu (KPI)

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Năng suất nhập (moves/giờ) | `QUAYJOB.ShipKey, Job_Type_RF, Job_Status, Fdate`; `VESSEL_SCHEDULE.BerthDate, ATD` | Tàu đang ở cầu; `Job_Status='C'`, `Job_Type_RF='DS'`, `Fdate` có giá trị | NS-TN chỉ trên dòng DS của các tàu đang ở cầu | Định mức so sánh: nhập tay `container_bph` |
| Năng suất xuất (moves/giờ) | như trên | như trên, `Job_Type_RF='LD'` | NS-TN chỉ trên dòng LD | như trên |
| Năng suất bình quân (moves/giờ) | như trên | như trên, `Job_Type_RF IN ('DS','LD')` | NS-TN trên DS+LD. Giờ mỗi chuyến = Fdate đầu → cuối của cả DS và LD | Đảo chuyển (SD/SL/SS) không tính |
| Thời gian xe qua cảng (phút) | `GATE_MONITOR.TimeIn, TimeOut` | `TimeOut` từ 00:00 ngày `asOf` tới `asOf`; `TimeOut > TimeIn`; `TimeOut − TimeIn ≤ 24 giờ` | Σ (TimeOut − TimeIn) ÷ số lượt | Chuẩn so sánh: nhập tay `gate_minutes`. Mỗi dòng GATE_MONITOR là 1 lượt |

### 1.2 Thẻ tàu "Tàu đang khai thác tại cầu"

Một thẻ cho mỗi tàu đang ở cầu **có ít nhất 1 dòng DS/LD đã xong**. Sắp theo `BerthDate` giảm dần.

| Dòng trên thẻ | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Tên tàu | `VESSEL_SCHEDULE.ShipID` | | Hiện nguyên mã | Hiện chưa nối `VESSELS` lấy tên, xem đề xuất 3 |
| Chuyến | `VESSEL_SCHEDULE.ShipVoy` | | | |
| Cầu | `VESSEL_SCHEDULE.BERTH_NO` | | | |
| Hãng | `VESSEL_SCHEDULE.Opr_CD` | | | |
| Cập | `VESSEL_SCHEDULE.BerthDate` | | | |
| Dự kiến xong (ETC) | `VESSEL_SCHEDULE.ETC` | | Hiện nếu có giá trị | Trống 100% trên DB test, xem đề xuất 2 |
| Tác nghiệp cuối | `QUAYJOB.Fdate` | DS/LD đã xong của tàu | MAX(Fdate) | Chỉ hiện khi ETC trống |
| Nhập: đã làm | `QUAYJOB` | `ShipKey` của tàu, `Job_Status='C'`, `Job_Type_RF='DS'` | COUNT(*) | Đơn vị: cont (đếm dòng, không quy TEU) |
| Xuất: đã làm | `QUAYJOB` | như trên, `'LD'` | COUNT(*) | |
| Nhập: kế hoạch, % , "Chưa nhập" còn lại | `VESSEL_SCHEDULE.DIS_QTY` | lấy khi `DIS_QTY > 0` | % = đã làm ÷ DIS_QTY × 100; còn lại = MAX(0, DIS_QTY − đã làm) | Trống trên DB test; khi trống thẻ chỉ hiện số đã làm. Xem đề xuất 1 |
| Xuất: kế hoạch, %, "Chưa xuất" còn lại | `VESSEL_SCHEDULE.LOAD_QTY` | lấy khi `LOAD_QTY > 0` | như trên | như trên |
| Thanh tỷ trọng Nhập/Xuất | (từ 2 số đã làm) | Khi không có kế hoạch | Nhập % = DS ÷ (DS + LD) × 100 | |
| Năng suất | `QUAYJOB.Fdate` | DS+LD đã xong của tàu | NS-TN của riêng tàu đó | |
| Định mức | — | | **Nhập tay trên dashboard** (`container_bph`), không từ TOS | Cùng 1 số cho mọi tàu. Xem đề xuất 6 |
| Đánh giá (Đạt / Chậm định mức) | — | | Đạt nếu làm tròn 1 chữ số: năng suất ≥ định mức; ngược lại Chậm. Thiếu 1 trong 2 số: "Chưa nhập định mức" / "Chưa đủ số để tính" | |
| Chênh lệch (▲/▼ … moves/h, %) | — | | năng suất − định mức; % = |chênh| ÷ định mức × 100 | |

### 1.3 Bảng "Xe trong cảng quá chuẩn"

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Danh sách xe | `GATE_MONITOR` | `TimeIn IS NOT NULL`, `TimeOut IS NULL`, `TimeIn ≤ asOf`, (asOf − TimeIn) ≥ chuẩn `gate_minutes` | Sắp TimeIn tăng dần (ở lâu nhất trước), tối đa 200 dòng | Chưa nhập chuẩn → liệt kê mọi xe trong cảng |
| Tổng số xe | `GATE_MONITOR` | như trên | COUNT(*) toàn bộ (không giới hạn 200) | |
| Biển số | `GATE_MONITOR.TruckNo` | | | Chỉ hiện cho người có quyền xem biển số |
| Tác nghiệp | `GATE_MONITOR.CJMode_CD` | | Mã gốc | |
| Số container | `GATE_MONITOR.CntrNo` | | | |
| Vị trí | `GATE_MONITOR.cBlock, cBay, cRow, cTier` | | Nối bằng "-", bỏ phần trống | |
| Thiết bị | `GATE_MONITOR.EQU_NO` | | | |
| Giờ vào cổng | `GATE_MONITOR.TimeIn` | | | |
| Thời gian trong cảng | `GATE_MONITOR.TimeIn` | | asOf − TimeIn (phút) | Màu: vàng ≥ chuẩn, đỏ > 2 giờ, đỏ đậm > 24 giờ |
| Nút lọc Quá chuẩn / Quá 2 giờ / Quá 24 giờ | | | Đếm trên các dòng đã tải (tối đa 200) | |

### 1.4 So sánh hiện tại và bình quân

Cột: Hiện tại, BQ tuần, BQ tháng, BQ quý, BQ năm. "BQ tuần" = từ thứ Hai của tuần chứa `asOf`; tháng/quý/năm tương tự, đều tới `asOf`.

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Năng suất: Hiện tại | như KPI "Năng suất bình quân" | Tàu đang ở cầu | NS-TN DS+LD | |
| Năng suất: BQ tuần/tháng/quý/năm | `QUAYJOB.ShipKey, Job_Type_RF, Job_Status, Fdate` | `Job_Status='C'`, DS/LD, ngày của `Fdate` từ đầu tuần/tháng/quý/năm tới hết ngày `asOf` | NS-TN; giờ mỗi chuyến chỉ tính trong khoảng đó | Không giới hạn tàu đang ở cầu |
| Thời gian xe: Hiện tại và BQ | `GATE_MONITOR.TimeIn, TimeOut` | `TimeOut` từ đầu ngày/tuần/tháng/quý/năm tới `asOf`; `TimeOut > TimeIn`; ≤ 24 giờ | Σ (TimeOut − TimeIn) ÷ số lượt | |
| Đường định mức | — | | **Nhập tay** (`container_bph`, `gate_minutes`) | |

### 1.5 Tỷ lệ lấp đầy bãi

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Tỷ lệ lấp đầy (%) | `CNTR_DETAILS`, `BLOCK.CAPACITY` | | TEU trong bãi ÷ sức chứa × 100 | Trống khi sức chứa trống hoặc 0 |
| TEU trong bãi | `CNTR_DETAILS.ISO_SZTP, DateIn, DateOut` | `DateIn IS NOT NULL AND DateOut IS NULL` | Σ TEU theo ký tự đầu `ISO_SZTP` | Không lọc theo block, không loại block ảo |
| Sức chứa (ô 20') | `BLOCK.CAPACITY, IS_VIRTUAL` | `IS_VIRTUAL = 0` | SUM(CAPACITY) | Chưa xác định: `CAPACITY` có đúng đơn vị TEU (ô 20') không |
| Số cont | `CNTR_DETAILS` | như TEU trong bãi | COUNT(*) | |
| Cont quá 90 ngày | `CNTR_DETAILS.DateIn` | như trên, thêm `DateIn < asOf − 90 ngày` | COUNT(*) | |

### 1.6 Tồn bãi theo loại hàng, theo hãng tàu

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Theo loại hàng: số cont | `CNTR_DETAILS.CARGO_TYPE` | Cont trong bãi | COUNT theo nhóm: Lạnh = `RF`; Rỗng = `MT`; Nguy hiểm, quá khổ = `DG, OH, OT, OW`; Hàng thường = mã khác, kể cả trống | Chưa xác định: rỗng nên xét `CARGO_TYPE='MT'` hay cột `Status` |
| Theo loại hàng: TEU (bảng) | `CNTR_DETAILS.CARGO_TYPE, ISO_SZTP` | như trên | Σ TEU theo nhóm | |
| Theo hãng tàu | `CNTR_DETAILS.OprID` | Cont trong bãi | COUNT theo `OprID`, giảm dần | Trống thì gộp 1 nhãn |

---

## 2. Điều hành Container, chế độ Định kỳ (`opc_period`)

Kỳ: Tuần, Tháng, Quý, Năm. "Theo kỳ ghi nhận" = gom theo tháng ghi nhận của chuyến (mục 0). "Theo ngày tác nghiệp" = gom theo ngày của `Fdate`.

### 2.1 Chỉ tiêu kỳ

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Sản lượng thông qua (TEU) | `QUAYJOB.ShipKey, Job_Type_RF, Job_Status, ISO_SZTP, Fdate` | `Job_Status='C'`, `Job_Type_RF IN ('DS','LD')` | Σ TEU, theo kỳ ghi nhận của chuyến | Kỳ Tuần: cách gom (kỳ ghi nhận hay ngày tác nghiệp) chưa xác định trong tài liệu này |
| Kế hoạch sản lượng (TEU) | — | | **Nhập tay trên dashboard** (`container_teu_plan`, theo tháng). Tháng chỉ phủ một phần kỳ: kế hoạch tháng × số ngày phủ ÷ số ngày của tháng | Thiếu kế hoạch 1 tháng chạm kỳ → trống |
| Hoàn thành kế hoạch (%) | | | TEU ÷ kế hoạch × 100 | |
| Năng suất giải phóng tàu (moves/giờ) | `QUAYJOB` (mọi `Job_Type_RF`, `Job_Status='C'`); `VESSEL_SCHEDULE.BerthDate, ATD` | Chuyến có kỳ ghi nhận trong kỳ; 0 < (ATD − BerthDate) ≤ 168 giờ; có ≥ 1 lần tác nghiệp | Σ lần nâng hạ ÷ Σ (ATD − BerthDate) giờ | Khác NS-TN: mẫu số là giờ nằm cầu, tử số **gồm đảo chuyển** |
| Thời gian xe qua cảng (phút) | `GATE_MONITOR.TimeIn, TimeOut` | ngày của `TimeIn` trong kỳ; `TimeOut > TimeIn`; ≤ 24 giờ | Σ (TimeOut − TimeIn) ÷ số lượt | Theo ngày vào cổng (chế độ Hiện tại theo giờ ra cổng) |

### 2.2 Thẻ báo cáo

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Sản lượng thực tế và kế hoạch: Thực hiện | như "Sản lượng thông qua" | từng ô thời gian của trục (ngày/tuần/tháng tuỳ kỳ) | Σ TEU mỗi ô | |
| … Kế hoạch | — | | **Nhập tay**, phân bổ đều theo ngày như trên | |
| … % hoàn thành | | | Thực hiện ÷ Kế hoạch × 100 | |
| Tỷ lệ sản lượng theo hãng | `QUAYJOB.OprID` | như Sản lượng | Σ TEU theo `OprID`; tỷ trọng = TEU hãng ÷ tổng × 100 | Hiện Top 5 + "Khác" |
| Năng suất nhập / xuất / bình quân | `QUAYJOB.ShipKey, Job_Type_RF, Job_Status, Fdate` | `Job_Status='C'`; ngày của `Fdate` trong kỳ | NS-TN trên DS / LD / DS+LD | Luôn theo ngày tác nghiệp. Đường định mức: **nhập tay** `container_bph` |
| Tỷ lệ CY / Shipside | `QUAYJOB.DMethod_CD` | `Job_Status='C'`, DS/LD, ngày của `Fdate` trong kỳ | COUNT theo nhóm: Qua bãi (CY) = `TAU-BAI`; Giao thẳng (Shipside) = `TAU-XE`; Khác = mọi mã khác, kể cả trống | Bảng kèm theo liệt kê từng mã gốc. Chưa xác định: các mã `BAI-GHE`, `SL`, `SALAN-XE` … có nên vào CY hay Shipside |

---

## 3. Điều hành Ô tô (RoRo), chế độ Hiện tại (`opr_now`)

Xe RoRo đã làm = 1 dòng `RORO_QUAYJOB` đã xong. Nối chi tiết hàng: `RORO_CARGO_DETAILS.rowguid = RORO_QUAYJOB.MASTER_ROWGUID`.

### 3.1 Chỉ tiêu

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Năng suất xe/giờ | `RORO_QUAYJOB.Job_Status, Fdate, MASTER_ROWGUID`; `RORO_CARGO_DETAILS.ShipKey`; `VESSEL_SCHEDULE.BerthDate, ATD` | Tàu đang ở cầu có ≥ 1 dòng `RORO_CARGO_DETAILS`; `Job_Status='C'`; **mọi** `Job_Type_RF` | NS-TN trên các tàu đó | Định mức: **nhập tay** `roro_uph` |
| Xe trong bãi | `RORO_CARGO_DETAILS.DateIn, DateOut` | `DateIn IS NOT NULL AND DateOut IS NULL` | COUNT(*) | |

### 3.2 Thẻ tàu "Tàu đang làm hàng"

| Dòng trên thẻ | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Tên tàu, Chuyến, Cầu, Hãng, Cập, ETC | `VESSEL_SCHEDULE.ShipID, ShipVoy, BERTH_NO, Opr_CD, BerthDate, ETC` | như container | | ETC trống, xem đề xuất 2 |
| Tác nghiệp cuối | `RORO_QUAYJOB.Fdate` | đã xong | MAX(Fdate) | |
| Nhập: đã làm | `RORO_QUAYJOB.Job_Type_RF` | nối chi tiết theo ShipKey, `Job_Status='C'`, `'DS'` | COUNT(*) | Đơn vị: xe |
| Xuất: đã làm | như trên | `'LD'` | COUNT(*) | |
| Nhập: kế hoạch | `RORO_CARGO_DETAILS.CargoClass` | `ShipKey` của tàu, `CargoClass='1'` | COUNT(*) | % và "Chưa nhập" như container |
| Xuất: kế hoạch | `RORO_CARGO_DETAILS.CargoClass` | `CargoClass='3'` | COUNT(*) | Chưa xác định: CargoClass khác 1/3 có xuất hiện không, nghĩa là gì |
| Tổng | `RORO_CARGO_DETAILS` | `ShipKey` của tàu | COUNT(*) (mọi CargoClass) | |
| Còn lại | | | MAX(0, Tổng − Nhập đã làm − Xuất đã làm) | Tác nghiệp khác DS/LD không trừ vào Còn lại nhưng có trong năng suất |
| Năng suất, Định mức, Đánh giá | như 3.1 | của riêng tàu | NS-TN | Định mức **nhập tay** `roro_uph` |

### 3.3 Thẻ báo cáo

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Tỷ lệ lấp đầy bãi ô tô (%) | `RORO_CARGO_DETAILS` | Xe trong bãi | Xe trong bãi ÷ sức chứa × 100 | Sức chứa: **nhập tay trên dashboard** (`roro_yard_capacity`), không từ TOS. Xem đề xuất 4 |
| Tồn bãi theo hãng xe | `RORO_CARGO_DETAILS.Manufacturer` | Xe trong bãi | COUNT theo `Manufacturer` (bỏ khoảng trắng 2 đầu, không phân biệt hoa thường) | Trống → "Chưa rõ" |
| So sánh năng suất: Hiện tại | như 3.1 | | | |
| … BQ tuần/tháng/quý/năm | `RORO_QUAYJOB`, `RORO_CARGO_DETAILS.ShipKey` | `Job_Status='C'`, mọi `Job_Type_RF`, ngày của `Fdate` từ đầu tuần/tháng/quý/năm tới hết ngày `asOf` | NS-TN | Dòng không nối được chi tiết (không có ShipKey) bị loại |

---

## 4. Điều hành Ô tô, chế độ Định kỳ (`opr_period`)

| Thông tin hiển thị | Bảng.Cột TOS | Điều kiện lọc | Cách tính | Ghi chú |
|---|---|---|---|---|
| Số xe RoRo (KPI) | `RORO_QUAYJOB.Job_Status, Fdate`; `RORO_CARGO_DETAILS.ShipKey` (LEFT JOIN) | `Job_Status='C'`, mọi `Job_Type_RF` | COUNT(*), theo kỳ ghi nhận của chuyến | Dòng không nối được chi tiết vẫn đếm 1 xe |
| Kế hoạch số xe | — | | **Nhập tay** (`roro_units_plan`, theo tháng), phân bổ đều theo ngày | |
| Hoàn thành kế hoạch (%) | | | Số xe ÷ kế hoạch × 100 | |
| Năng suất xe/giờ | `RORO_QUAYJOB`, `RORO_CARGO_DETAILS.ShipKey` | `Job_Status='C'`, ngày của `Fdate` trong kỳ | NS-TN | Theo ngày tác nghiệp |
| Tồn bãi ô tô bình quân | `RORO_CARGO_DETAILS.DateIn, DateOut` | Xe có mặt trong bãi lúc nào đó trong kỳ | Mỗi ngày D: đếm xe có `DateIn ≤ D 23:59` và (`DateOut` trống hoặc `> D 23:59`); bình quân các ngày trong kỳ, tới ngày đồng bộ cuối | |
| Sản lượng thực tế và kế hoạch | như Số xe RoRo, Kế hoạch | từng ô của trục | như 2.2 | |
| Sản lượng và tỷ trọng theo hãng xe | `RORO_CARGO_DETAILS.Manufacturer` | `RORO_QUAYJOB` đã xong, theo kỳ ghi nhận | COUNT theo hãng; tỷ trọng = xe hãng ÷ tổng × 100 | Trống → "Chưa rõ" |

---

## 5. Đề xuất sửa — chờ anh em xác nhận

Các điểm dưới đây **chưa code**. Số liệu đếm trên TOS test `RTC_TEST`.

| # | Thông tin | Hiện tại | Đề xuất | Cần anh em trả lời |
|---|---|---|---|---|
| 1 | Kế hoạch dỡ/xếp từng tàu (thẻ tàu container) | `VESSEL_SCHEDULE.DIS_QTY` / `LOAD_QTY`. Trống trên DB test; số thấy trên máy dev là dữ liệu giả | Lấy từ `QUAYJOB` theo `ShipKey`: **kế hoạch** = mọi dòng `Job_Type_RF='DS'` (dỡ) / `'LD'` (xếp); **đã làm** = `Job_Status='C'`; **còn lại** = `A` (Active) + `B` (Begin): cả hai đều chưa có `Fdate`. Trên TOS test: `C` khoảng 1,93 triệu dòng; `A` 3.135; `B` 2.981. Ví dụ tàu `STQD20261029141705`: DS `C` = 6, DS `B` = 191 | Có trạng thái nào khác cần loại khỏi kế hoạch không (huỷ, chuyển tàu…)? |
| 2 | Dự kiến xong (ETC) | `VESSEL_SCHEDULE.ETC`, trống 100% | Đổi thành **Dự kiến rời**: `VESSEL_SCHEDULE.ETD`. 299/299 chuyến từ 08/2026 có giá trị | ETD có được cập nhật trong lúc tàu làm hàng không, hay chỉ là giờ kế hoạch ban đầu? |
| 3 | Tên tàu | Hiện mã `VESSEL_SCHEDULE.ShipID` | `VESSELS.ShipName`, nối `VESSELS` với `VESSEL_SCHEDULE.ShipID`. 27/30 tàu đang làm có tên | Khoá nối `ShipID` có đúng không? 3 tàu thiếu tên thì hiện mã |
| 4 | Sức chứa bãi ô tô | **Nhập tay** trên dashboard | `RORO_BLOCK.CAPACITY` = 0 ở cả 6 block. Đề xuất: lấy `CAPACITY` nếu > 0, ngược lại `MXBAY × MXROW`: A 560, B 616, B1 240, C 350, D 400, CT 210, tổng **2.376**. Đối chiếu `RORO_YARDJOB`: `cTier` tối đa 1 (xe không xếp chồng, khớp cách nhân bay × hàng); nhưng block A có xe ở hàng 8–11 (`MXROW` = 7), block D có xe ở bay 41–76 (`MXBAY` = 40) | Mỗi ô bay × hàng có phải 1 chỗ đậu 1 xe? Kích thước block (`MXBAY`, `MXROW`) có đúng thực tế? |
| 5 | Cầu tàu | `VESSEL_SCHEDULE.BERTH_NO` | Không dùng `QUAYJOB.BERTH_NO`: chỉ 52/114.368 dòng có giá trị | Không cần trả lời, chỉ ghi nhận |
| 6 | Định mức năng suất | **Nhập tay** 1 số chung, đang dùng 25 cont/giờ | `VESSEL_SCHEDULE.WPH` trống. `EQUIPMENTS.WPH` có 9/103 thiết bị (giá trị 30 hoặc 50) | Cảng có định mức năng suất theo tàu (hoặc theo cẩu) không, lưu ở đâu? |

## 6. Chỗ chưa xác định

| Chỗ | Vì sao |
|---|---|
| `BLOCK.CAPACITY` có phải đơn vị ô 20' (TEU) | Code coi là TEU; chưa có tài liệu TOS xác nhận |
| Tồn bãi container không lọc block | TEU trong bãi đếm mọi cont trong bãi, còn sức chứa loại block ảo (`IS_VIRTUAL = 1`); cont đang ở block ảo vẫn vào tử số |
| Rỗng: `CARGO_TYPE='MT'` hay `Status` | Code dùng `CARGO_TYPE`; chưa đối chiếu với `CNTR_DETAILS.Status` |
| Nhóm "Khác" của CY/Shipside | Các mã `DMethod_CD` ngoài `TAU-BAI`, `TAU-XE` chưa được phân loại |
| `RORO_CARGO_DETAILS.CargoClass` khác `1`, `3` | Code chỉ đếm 1 = nhập, 3 = xuất; mã khác vào Tổng nhưng không vào kế hoạch Nhập/Xuất |
| Tác nghiệp RoRo khác DS/LD | Có trong năng suất và số xe, không trừ vào "Còn lại" |