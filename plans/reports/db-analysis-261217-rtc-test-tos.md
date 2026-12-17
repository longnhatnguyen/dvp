# Đọc hiểu CSDL RTC_TEST (hệ thống khai thác cảng – TOS)

Khảo sát ngày 17/12/2026, chỉ đọc. Số dòng và số liệu bên dưới đo trực tiếp trên DB tại thời điểm đó. Số dòng lấy từ `sys.partitions` (`index_id < 2`), là số gần đúng.

## 1. RTC_TEST là gì

RTC_TEST là bản **test** của CSDL hệ thống điều hành khai thác cảng (TOS: Terminal Operating System). TOS ghi lại toàn bộ vòng đời một container ở cảng:

```mermaid
flowchart LR
  T[Tàu cập cảng<br/>VESSEL_SCHEDULE] -->|dỡ / xếp| Q[Cầu tàu<br/>QUAYJOB]
  Q --> Y[Bãi<br/>YARDJOB, CNTR_DETAILS]
  Y --> G[Cổng<br/>GATE_MONITOR, EIR]
  G -->|xe vào / ra| X((Chủ hàng))
  Q & Y & G --> I[Hoá đơn<br/>INV_VAT, INV_DFT]
  Q & Y & G --> P[Khoán sản lượng<br/>PR_SHIFT_QUANTITY]
```

| Thông số | Giá trị |
|---|---|
| Máy chủ | SQL Server 2022 Standard, máy `TOS-TEST` (192.168.0.48) |
| Dung lượng | khoảng 60 GB |
| Đối tượng | 388 bảng (đều ở schema `dbo`), 390 stored procedure, 21 view, 24 trigger, 22 hàm |
| Collation | `SQL_Latin1_General_CP1_CI_AS`: chữ Việt trong cột `varchar` bị lỗi dấu; cột `nvarchar` thì đúng |
| Khoá ngoại | chỉ 27. Phần lớn liên kết giữa các bảng **không khai báo**, phải tự join theo quy ước tên cột (mục 4) |
| Liên kết sang máy khác | 3 linked server: `192.168.0.7` (nhân sự IGREEN_QLNS), `192.168.0.6`, `192.168.0.37` |

## 1a. 388 bảng nhưng chỉ cần đọc khoảng 15

| Loại | Số bảng | Tổng số dòng | Cần đọc không |
|---|---|---|---|
| Rỗng (0 dòng) | 87 | 0 | Không: phân hệ không dùng ở cảng này hoặc chưa bật |
| Danh mục nhỏ (dưới 100 dòng) | 161 | khoảng 2,4 nghìn | Chỉ tra khi gặp mã lạ |
| Sao lưu, tạm (`*_backup_2026…`, `tmp*`, `TEMP_*`) | 6 | khoảng 9 nghìn | Không |
| Vừa (100 đến 100 nghìn dòng) | 106 | khoảng 1,3 triệu | Phần lớn là phân hệ phụ: RoRo, kho CFS, ePort, EDI |
| Lớn (từ 100 nghìn dòng) | 26 | khoảng 30,5 triệu | **Phần lõi, gần như toàn bộ dữ liệu nằm ở đây** |

`AREA_TEMPLATE` và `AREA_TEMPLATE_DTL` có chữ "temp" trong tên nhưng là mẫu khu vực bãi, không phải bảng tạm.

**Bảng lõi cần hiểu để làm dashboard:**

| Bảng | Vai trò |
|---|---|
| `VESSEL_SCHEDULE` | Lượt tàu |
| `QUAYJOB` | Nâng hạ ở cầu tàu, nguồn chính của sản lượng |
| `YARDJOB` | Di chuyển trong bãi |
| `GATE_MONITOR` | Xe qua cổng |
| `CNTR_DETAILS` | Hồ sơ cont |
| `INV_VAT` | Hoá đơn, doanh thu |
| `PR_SHIFT_QUANTITY` | Khoán sản lượng theo ca và tổ |
| `PR_TIMEKEEPING_DATA` | Chấm công |
| `EQUIPMENTS`, `BERTHS`, `CUSTOMERS` | Thiết bị, cầu bến, khách hàng |
| `CLASS_SHIPMENT`, `DELIVERY_MODE`, `DELIVERY_METHODS`, `CARGO_TYPE`, `CNTR_SZTP` | Bảng mã |

## 2. Các nhóm bảng

Mỗi bảng đều có 3 cột chung: `rowguid` (khoá), `staff_cd` (người sửa cuối), `update_time` (thời điểm sửa cuối).

| Nhóm | Bảng chính | Số dòng | Ghi lại gì |
|---|---|---|---|
| **Tàu** | `VESSEL_SCHEDULE` | 8,8 nghìn | Mỗi dòng là một lượt tàu (chuyến). Kế hoạch ETA/ETB/ETD; thực tế ATA, `BerthDate` (giờ cập), ATD; cầu bến `BERTH_NO`; số cont dỡ/xếp theo cỡ (`IM_20`, `EX_40`…); `WPH` (năng suất) |
| **Cầu tàu** | `QUAYJOB` | 1,9 triệu | Mỗi dòng là một lần nâng/hạ cont ở cầu tàu. `Fdate` là giờ hoàn thành |
| **Bãi** | `YARDJOB` | 3,8 triệu | Mỗi lần di chuyển cont trong bãi: vị trí cũ và mới (block/bay/row/tier), thiết bị `EQU` |
| | `CNTR_DETAILS` | 2,8 triệu | Hồ sơ cont theo từng lượt: hàng/rỗng, cỡ, chủ hàng, vị trí hiện tại |
| **Cổng** | `GATE_MONITOR` | 1,2 triệu | Mỗi lượt xe qua cổng: `TimeIn`, `TimeOut`, biển số, cont, cân |
| | `EIR` | 1,4 triệu | Phiếu giao nhận cont (Equipment Interchange Receipt) |
| **Lệnh, dịch vụ** | `SRV_ODR`, `D_O_INFO`, `MNF_LD` | 0,3–1,9 triệu | Lệnh dịch vụ, lệnh giao hàng, manifest xếp hàng |
| **Hoá đơn** | `INV_VAT` | 629 nghìn | Hoá đơn VAT: `AMOUNT`, `VAT`, `CURRENCYID` (VND/USD), `RATE`, `PAYMENT_STATUS`, `CancelDate` |
| | `INV_DFT`, `INV_DFT_DTL`, `INV_CNTR` | 0,7–3 triệu | Hoá đơn nháp, chi tiết, cont trên hoá đơn |
| | `CREDIT_MASTER`, `Storage_Payment` | 0,4–1,9 triệu | Công nợ, phí lưu bãi |
| **Khoán, chấm công** | `PR_SHIFT_QUANTITY` | 342 nghìn | Sản lượng theo ca, tổ, thiết bị, kèm đơn giá khoán (`UnitSalary`) và hệ số |
| | `PR_SHIFT_QUANTITY_DATA` | 3,3 triệu | Nối mỗi dòng khoán với dòng tác nghiệp gốc (mục 4) |
| | `PR_TIMEKEEPING_DATA` | 148 nghìn | Chấm công: cán bộ, ca, giờ vào/ra, công, đi muộn |
| **Hàng rời, RoRo** | `RORO_*` (13 bảng) | | Tác nghiệp xe/hàng RoRo |
| **Kho CFS** | `INVENTORY*`, `LPN*`, `ITEM*`, `WAVE*` | | Quản lý kho hàng lẻ |
| **Kế hoạch** | `PLN_*`, `SHIFT_SHIP_PLAN*`, `BAY_DESIGN`, `YP_*` | | Kế hoạch xếp dỡ, sơ đồ bay tàu, kế hoạch bãi |
| **Danh mục** | `BERTHS`, `EQUIPMENTS`, `CUSTOMERS`, `CNTR_SZTP` | | Mục 3 |
| **Phân quyền TOS** | `SA_USERS` (239), `SA_GROUP`, `SA_ACCESS`, `SA_MENU` | | Tài khoản của chính hệ thống TOS |
| **Tích hợp** | `EDI_LOG`, `EPORT_*`, `APIService*`, `CNWS_TOS_EVENT` | | EDI với hãng tàu, cổng ePort, sự kiện đồng bộ |

## 3. Danh mục mã cần biết

| Mã | Ở đâu | Giá trị |
|---|---|---|
| `CntrClass` | `QUAYJOB`, `YARDJOB`, `GATE_MONITOR`… (bảng `CLASS_SHIPMENT`) | `1` Nhập (Import) · `2` Lưu bãi, dịch vụ (Storage) · `3` Xuất (Export) |
| `Job_Type_RF` | `QUAYJOB` | `DS` dỡ khỏi tàu · `LD` xếp lên tàu · `SD`/`SL` đảo chuyển |
| `Job_Status` | `QUAYJOB` | `C` đã hoàn thành |
| `ISO_SZTP` | mọi bảng có cont | Mã ISO cỡ-loại. Ký tự đầu là cỡ: `2` = 20', `4` = 40', `L` = 45' |
| `CJMode_CD` | (bảng `DELIVERY_MODE`, 105 mã) | Phương án tác nghiệp. Hay gặp: `NTAU` nhập tàu, `XTAU` xuất tàu, `XGTH` xuất giao thẳng, `NGTH` nhập giao thẳng, `LAYN` lấy nguyên (xe lấy cont ra), `HBAI` hạ bãi (xe đưa cont vào), `CAPR` cấp rỗng, `TRAR` trả rỗng, `DSCV`/`RCKV` đóng/rút hàng |
| `DMethod_CD` | (bảng `DELIVERY_METHODS`) | Tuyến giao nhận: `TAU-BAI`, `TAU-XE`, `TAU-SL` (sà lan), `BAI-XE`, `BAI-GHE/SL`, `BAI-BAI`… |
| `IsInOut` | `GATE_MONITOR` | `I` vào cổng · `O` ra cổng |
| `CARGO_TYPE` | (bảng `CARGO_TYPE`) | `GP` hàng thường, `MT` rỗng, `RF` lạnh, `DG` nguy hiểm, `OH`/`OL`/`OW` quá khổ/quá tải… |
| `EQU_TYPE1` | `EQUIPMENTS` (103 thiết bị) | `RS` xe nâng reach stacker (35) · `YT` xe đầu kéo nội bộ (31) · `GC` cẩu bờ (14) · `FL` xe nâng (11) · `GT` (8) · `CK` (3) · `WH` (1) |
| `Berth_CD` | `BERTHS` | `BERTH1` (vị trí 1–236), `BERTH2` (236–424), `TANVU`, `PTSC` |
| `PAYMENT_STATUS` | `INV_VAT` | `Y` đã thu · `U` chưa thu · `C` (gần như chắc là đã huỷ, cần xác nhận) |

## 4. Bảng liên kết với nhau thế nào

Hầu như không có khoá ngoại. Liên kết dựa vào các cột trùng tên:

| Cột | Nối giữa | Ghi chú |
|---|---|---|
| `ShipKey` | `VESSEL_SCHEDULE` ↔ `QUAYJOB`, `YARDJOB`, `GATE_MONITOR`, `INV_VAT`, `PR_SHIFT_QUANTITY` | Khoá của lượt tàu, dạng `<mã tàu><yyyyMMddHHmmss>`, ví dụ `ASTL20261215120622`. Đã kiểm: 100% `QUAYJOB` tháng 11/2026 khớp `VESSEL_SCHEDULE` |
| `ShipID` + `ShipYear` + `ShipVoy` | như trên | Mã tàu + năm + số chuyến, cách nói của nghiệp vụ |
| `CntrNo` / `CNTR_NO` | `CNTR_DETAILS`, `QUAYJOB`, `YARDJOB`, `GATE_MONITOR`, `EIR`, `INV_CNTR` | Một cont qua cảng nhiều lần, nên phải đi kèm `ShipKey` hoặc thời gian |
| `INV_NO` | `QUAYJOB`, `YARDJOB`, `GATE_MONITOR` → `INV_VAT` | Tác nghiệp đã được tính tiền |
| `OprID`, `CusID`, `PAYER` | → `CUSTOMERS` | Hãng tàu, chủ hàng, người trả tiền. Đây là chỗ có khoá ngoại thật |
| `EQU`, `EQU_NO`, `EquipmentNo` | → `EQUIPMENTS.EQU_NO` | Thiết bị làm tác nghiệp |
| `BERTH_NO` | `VESSEL_SCHEDULE` → `BERTHS.Berth_CD` | |
| `PR_SHIFT_QUANTITY_DATA` (`DataTableName` + `DataRowguid`) | dòng khoán → dòng tác nghiệp gốc | Trỏ tới `QUAYJOB` (1,48 triệu), `RORO_QUAYJOB` (1,16 triệu), `YARDJOB` (473 nghìn), `GATE_MONITOR` (187 nghìn), `SRV_ODR`… |

## 5. Dữ liệu ở thời điểm khảo sát

| Bảng | Từ | Đến |
|---|---|---|
| `QUAYJOB`, `YARDJOB`, `INV_VAT` | 01/2021 | 12/2026 |
| `GATE_MONITOR` | 03/2013 | 12/2026 |
| `VESSEL_SCHEDULE` | 06/2009 | 12/2026 |
| `PR_SHIFT_QUANTITY`, `PR_TIMEKEEPING_DATA` | 11/2024 | 10/2026 |

Số theo tháng (TEU: cont 20' tính 1, cont 40'/45' tính 2; doanh thu = `AMOUNT × RATE`, chưa trừ hoá đơn huỷ):

| Tháng | Nâng hạ cầu tàu | TEU | Số tàu | Lượt qua cổng | Hoá đơn | Doanh thu (tỷ đ) |
|---|---|---|---|---|---|---|
| 12/2025 | 22.029 | 33.862 | 32 | 14.905 | 8.813 | 109 |
| 01/2026 | 23.386 | 37.123 | 34 | 17.395 | 9.350 | 151 |
| 02/2026 | 17.844 | 27.440 | 29 | 11.587 | 6.424 | 115 |
| 03/2026 | 22.865 | 35.466 | 35 | 16.097 | 8.467 | 294 ⚠ |
| 04/2026 | 26.022 | 40.314 | 39 | 19.809 | 9.934 | 123 |
| 05/2026 | 11.010 | 17.302 | 20 | 9.553 | 4.673 | 113 |
| 06/2026 | 22 | 35 | 3 | 142 | 139 | 257 ⚠ |
| 07/2026 | 17 | 30 | 5 | 21 | 13 | 0,3 |
| 08/2026 | 21.527 | 33.208 | 45 | 22 | 15 | 0,2 |
| 09/2026 | 25.832 | 38.193 | 46 | 5 | 4 | 0,1 |
| 10/2026 | 21.380 | 31.682 | 54 | 971 | 40 | 0,1 |
| 11/2026 | 24.936 | 36.760 | 62 | 155 | 26 | 0,1 |

Cơ cấu tháng 11/2026 ở cầu tàu: dỡ hàng nhập 19.749, xếp hàng xuất 18.147, còn lại là đảo chuyển và dịch vụ. Cont 20' và 40' gần ngang nhau (20.547 và 18.950).

## 6. Điểm cần cẩn thận khi đọc số

1. **Dữ liệu test không liền mạch.** Tháng 6–7/2026 gần như trống. Từ tháng 8, số liệu cầu tàu chạy lại, nhưng cổng và hoá đơn vẫn gần như dừng. Có thể DB được nạp lại từng phần hoặc chỉ đang test phân hệ cầu tàu. Phải hỏi người quản trị TOS khoảng thời gian nào là bản sao đầy đủ.
2. **Doanh thu bất thường ở tháng 3 và tháng 6** (tháng 6: 139 hoá đơn ra 257 tỷ). Có thể do hoá đơn thử, hoá đơn điều chỉnh (`AdjustmentType`), hoặc do quy đổi USD qua `RATE`. Phải đối chiếu với kế toán.
3. **Hoá đơn chỉ là doanh thu.** DB này không có chi phí, giá vốn hay lợi nhuận.
4. **Nhân sự gốc ở DB khác.** Hồ sơ cán bộ, phòng ban và tổ nằm ở `IGREEN_QLNS` trên `192.168.0.7`, đọc qua các view `MIS_EMPLOYEE`, `MIS_EMPLOYEE_GROUP`, `MIS_EMPLOYEE_TEAM`. Bảng `EMPLOYEES` trong RTC_TEST chỉ có 36 dòng (tài xế, người ra tín hiệu).
5. **Có bảng sao lưu nằm lẫn**, ví dụ `VESSEL_SCHEDULE_backup_20260827_124355`, `SHIFT_SHIP_PLAN_TRANSPORT_TYPE_backup_…`, `vw_PAYROLL_SRV_ODR_bkto260508`. Đừng lấy số từ các bảng này.
6. **Lỗi dấu tiếng Việt** ở cột `varchar` (ví dụ tên trong `DELIVERY_MODE`). Hiển thị lên dashboard phải dùng bảng mã riêng, không lấy tên từ DB.

## 7. Dữ liệu nhạy cảm

| Dữ liệu | Ở đâu |
|---|---|
| Thông tin khách hàng: tên, mã số thuế (`VAT_CD`), địa chỉ, điện thoại, email, tài khoản ngân hàng (`AccNo`, `BankName`), số giấy tờ cá nhân (`PersonalID`, `CCardID`) | `CUSTOMERS` (316 nghìn), `INV_VAT.CusName` |
| Số điện thoại tài xế, biển số xe | `GATE_MONITOR.Driver_PhoneNo`, `TruckNo` |
| Tên cán bộ, giờ công, đơn giá khoán | `PR_TIMEKEEPING_DATA`, `PR_SHIFT_QUANTITY` |
| Tài khoản người dùng TOS | `SA_USERS` |

Login dùng để khảo sát có quyền `CONTROL` (sửa và xoá được mọi thứ). Nếu sau này dashboard đọc từ DB này, nên dùng một login **chỉ đọc**, và chỉ cho đọc vài view tổng hợp.

## 8. Đối chiếu với các màn của dashboard

| Màn | Lấy từ | Thiếu |
|---|---|---|
| Sản lượng | `QUAYJOB` (TEU, dỡ/xếp, cỡ cont), `VESSEL_SCHEDULE` (số tàu) | Không |
| Khai thác | `QUAYJOB` + `EQUIPMENTS` (năng suất cẩu), `VESSEL_SCHEDULE` (giờ tàu ở cầu), `GATE_MONITOR` (thời gian xe trong cảng), `YARDJOB` | Sức chứa bãi để tính tỷ lệ lấp đầy; công thức năng suất cần chốt với phòng khai thác |
| Nhân sự | `PR_TIMEKEEPING_DATA`, `PR_SHIFT_QUANTITY` | Hồ sơ, phòng ban, lương nằm ở `IGREEN_QLNS` |
| Tài chính | `INV_VAT` (doanh thu theo khách hàng, dịch vụ, tháng) | Chi phí và lợi nhuận |
| Tổng quan | Tổng hợp từ các màn trên | |

## 9. Truy vấn mẫu

```sql
-- Đọc không khoá bảng của hệ thống đang chạy
SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

-- Sản lượng cầu tàu theo tháng (TEU)
SELECT FORMAT(Fdate, 'yyyy-MM') AS thang,
       COUNT(*) AS luot_nang_ha,
       SUM(CASE WHEN LEFT(ISO_SZTP, 1) = '2' THEN 1 ELSE 2 END) AS teu,
       COUNT(DISTINCT ShipKey) AS so_tau
FROM QUAYJOB
WHERE Job_Status = 'C' AND Fdate >= '2026-01-01'
GROUP BY FORMAT(Fdate, 'yyyy-MM')
ORDER BY thang;

-- Một lượt tàu: kế hoạch và thực tế
SELECT ShipKey, ShipID, ShipVoy, BERTH_NO, ETB, BerthDate AS ATB, ETD, ATD, DIS_QTY, LOAD_QTY
FROM VESSEL_SCHEDULE
WHERE ShipKey = 'ASTL20261215120622';

-- Doanh thu theo tháng, bỏ hoá đơn đã huỷ
SELECT FORMAT(INV_DATE, 'yyyy-MM') AS thang,
       SUM(AMOUNT * ISNULL(NULLIF(RATE, 0), 1)) AS doanh_thu_vnd
FROM INV_VAT
WHERE CancelDate IS NULL AND INV_DATE >= '2026-01-01'
GROUP BY FORMAT(INV_DATE, 'yyyy-MM');
```

## 10. Câu hỏi nên hỏi người quản trị TOS

1. RTC_TEST được sao từ production khi nào? Khoảng thời gian nào dữ liệu đầy đủ?
2. `PAYMENT_STATUS = 'C'` là gì? Doanh thu chuẩn nên tính theo `INV_VAT`, hay theo bảng nào khác?
3. Năng suất cẩu (moves/giờ) đang tính theo công thức nào? Cột `WPH` trong `VESSEL_SCHEDULE` có được cập nhật không?
4. Sức chứa bãi (TEU) lấy ở đâu?
5. Hai linked server `192.168.0.6` và `192.168.0.37` là hệ thống gì?
6. Có thể cấp một login chỉ đọc cho dashboard không?

## 11. Chi tiết 15 bảng lõi

"Mỗi dòng là" cho biết bảng ghi ở mức chi tiết nào, đây là điều đầu tiên cần biết trước khi đếm hay cộng.

### 11.1 `VESSEL_SCHEDULE`: lượt tàu (8,8 nghìn dòng, 150 cột)
- **Mỗi dòng là** một lượt tàu cập cảng (một chuyến). Khoá nghiệp vụ là `ShipKey`.
- **Định danh:** `ShipID` (mã tàu), `ShipYear`, `ShipVoy` (số chuyến), `ImVoy`/`ExVoy` (chuyến nhập/xuất của hãng), `Opr_CD` (hãng tàu).
- **Mốc thời gian.** Kế hoạch: `ETA` (dự kiến đến), `ETB` (dự kiến cập), `ETD` (dự kiến rời). Thực tế: `ATA` (đến), `BerthDate` (cập cầu), `ATC` (xong làm hàng), `ATD` (rời). Làm hàng: `DISC_STIME`/`DISC_ETIME` (dỡ), `LOD_STIME`/`LOD_ETIME` (xếp).
- **Vị trí:** `BERTH_NO` (BERTH1, BERTH2, TANVU), `ALONGSIDE` (mạn cập).
- **Số lượng:** `DIS_QTY`, `LOAD_QTY`, `SHIFT_QTY`; theo cỡ `IM_20`, `IM_40`, `EX_20`, `EX_40`…, bản rỗng có hậu tố `_E`.
- **Năng suất, chậm trễ:** `WPH`, `WAITING_TIME`, `DELAY_TIME`, `DELAY_RSN`.
- **Dashboard dùng để:** đếm số tàu, tính thời gian tàu nằm cầu (`ATD − BerthDate`), so cập/rời đúng kế hoạch (`BerthDate − ETB`).

### 11.2 `QUAYJOB`: tác nghiệp cầu tàu (1,9 triệu dòng)
- **Mỗi dòng là** một lần nâng hoặc hạ một cont giữa tàu và bờ. Đây là **nguồn chính của sản lượng**.
- **Cột chính:**
  - `ShipKey` → lượt tàu; `CntrNo`, `ISO_SZTP` (cỡ-loại), `CntrClass` (1 nhập / 3 xuất);
  - `Job_Type_RF`: `DS` dỡ, `LD` xếp, `SD`/`SL` đảo chuyển; `Job_Status = 'C'`: đã xong;
  - `StartDate` → `Fdate`: bắt đầu → hoàn thành (dùng `Fdate` để gán tháng);
  - `cVBay`/`cVRow`/`cVTier`: vị trí trên tàu; `cBlock`/`cBay`/`cRow`/`cTier`: vị trí ở bãi;
  - `QCList`, `EquSeq`: cẩu bờ làm việc; `GROUP_ID`, `WORKER_ID`: tổ và người; `CJMODE_CD`: phương án (`NTAU`, `XTAU`, `XGTH`…).
- **Dashboard dùng để:**
  - **TEU:** `Job_Status = 'C'`, cỡ lấy từ ký tự đầu của `ISO_SZTP` (`2` → 1 TEU, `4`/`L` → 2 TEU);
  - **cơ cấu nhập/xuất:** theo `CntrClass` hoặc `Job_Type_RF`;
  - **năng suất cẩu:** số dòng theo cẩu chia giờ làm việc.

### 11.3 `YARDJOB`: tác nghiệp bãi (3,8 triệu dòng)
- **Mỗi dòng là** một lần di chuyển cont trong bãi: hạ bãi, nâng lên xe, đảo vị trí.
- **Cột chính:** vị trí mới `cBlock`/`cBay`/`cRow`/`cTier` và vị trí cũ `cOldBlock`…; `cYardJob`, `cJobStatus`; `EQU` (thiết bị nâng: RS, FL, RTG), `ctractor` (xe đầu kéo); `cFE` (hàng/rỗng); `CJMode_CD`; `Fdate`.
- **Dashboard dùng để:** khối lượng công việc bãi, sản lượng theo thiết bị. Số lần đảo cont cao cho thấy bãi xếp chưa tối ưu.

### 11.4 `CNTR_DETAILS`: hồ sơ cont (2,8 triệu dòng)
- **Mỗi dòng là** một cont trong một lần lưu ở cảng, nối với lượt tàu qua `ShipKey`.
- **Cột chính:** `CntrNo`, `CntrClass`, `Status` (hàng/rỗng); `LocalSZPT` (cỡ theo cách gọi nội bộ: `20DC`, `40HC`, `40HR` lạnh…) và `ISO_SZTP`; `OprID` (hãng), `CusID` (chủ hàng), `BLNo`, `SealNo`; **`DateIn`/`DateOut`** (vào bãi/ra khỏi bãi); vị trí hiện tại; `dNgMienLuu` (hạn miễn phí lưu bãi).
- **Dashboard dùng để:**
  - **tồn bãi:** cont có `DateIn` mà chưa có `DateOut`;
  - **thời gian lưu bãi:** `DateOut − DateIn`;
  - **tỷ lệ lấp đầy:** tồn bãi chia sức chứa, nhưng sức chứa chưa có trong DB.
- Cơ cấu hiện có: phần lớn là `40HC` (1,33 triệu) và `20DC` (1,29 triệu).

### 11.5 `GATE_MONITOR`: cổng (1,2 triệu dòng)
- **Mỗi dòng là** một lượt xe vào hoặc ra cổng với một cont.
- **Cột chính:** `TimeIn`, `TimeOut`; `IsInOut` (`I` vào / `O` ra); `TruckNo`, `Gate_Plate` (biển số), `Driver_PhoneNo`; `CntrNo`, `CJMode_CD` (`LAYN` lấy nguyên, `HBAI` hạ bãi, `CAPR` cấp rỗng, `TRAR` trả rỗng); cân `CWeight`, `Truck_GW`, `VGM`; `GateInName`/`GateOutName` (làn cổng); `EIRNo` (phiếu giao nhận), `InvNo`.
- **Dashboard dùng để:** số lượt xe qua cổng theo giờ hoặc ngày, thời gian xe trong cảng (`TimeOut − TimeIn`), giờ cao điểm.
- Bảng anh em `EIR` (1,4 triệu dòng) là phiếu giao nhận chi tiết. Dashboard không cần đọc.

### 11.6 `INV_VAT`: hoá đơn VAT (629 nghìn dòng)
- **Mỗi dòng là** một hoá đơn.
- **Cột chính:**
  - `INV_NO`, `INV_DATE`;
  - `AMOUNT` (chưa VAT), `VAT`, `TAMOUNT` (tổng), `DIS_AMT`/`DISCOUNT_AMT` (giảm trừ);
  - `CURRENCYID` (VND/USD) và `RATE` (tỷ giá);
  - `PAYMENT_STATUS` (`Y` đã thu, `U` chưa thu, `C` cần xác nhận); `CancelDate` (đã huỷ), `AdjustmentType`/`AdjustedInvoiceNo` (hoá đơn điều chỉnh);
  - `PAYER`, `CusName`, `OPR`; `ShipKey` (nếu gắn với lượt tàu); `Is_eInvoice`, `isPosted` (đã đẩy sang kế toán).
- **Dashboard dùng để:** doanh thu theo tháng, theo khách hàng, theo hãng tàu, và công nợ (`PAYMENT_STATUS = 'U'`).
- **Cẩn thận:**
  - phải bỏ hoá đơn huỷ;
  - quy đổi USD theo `RATE`;
  - xử lý hoá đơn điều chỉnh để không cộng hai lần;
  - chi tiết từng dòng phí nằm ở `INV_DFT_DTL`.

### 11.7 `PR_SHIFT_QUANTITY`: khoán sản lượng (342 nghìn dòng, từ 11/2024)
- **Mỗi dòng là** sản lượng của một tổ hoặc thiết bị trong một ca, cho một loại việc.
- **Cột chính:** `Fdate`, `ShiftNo` (ca), `IsNightTime`; `DockerGroupID`, `DockerList` (tổ và danh sách công nhân), `Driver`, `EquipmentNo`; `Quantity`, `Size`, `CargoType`, `CJModeCD`; `UnitSalary` (đơn giá khoán), `Coefficient` (hệ số), `PaymentOutput` (thành tiền); `IsWorkOverTime`; `IsPostedToMIS` (đã đẩy sang hệ thống lương MIS).
- **Dashboard dùng để:** năng suất theo tổ và theo ca, chi phí khoán, tỷ lệ làm thêm giờ.
- Bảng phụ `PR_SHIFT_QUANTITY_DATA` nối mỗi dòng khoán với dòng tác nghiệp gốc (`QUAYJOB`, `YARDJOB`…). Dùng khi cần truy ngược.

### 11.8 `PR_TIMEKEEPING_DATA`: chấm công (148 nghìn dòng, 11/2024 đến 10/2026)
- **Mỗi dòng là** một cán bộ trong một ca của một ngày.
- **Cột chính:** `MaCanBo1`, `TenCanBo`; `TenCa`, `ThuocNgay`; `GioVao`, `GioRa`; `Cong`, `GioCong`, `TongGio`; `DiMuon`, `VeSom`; `KyHieu` (loại công: đi làm, nghỉ phép…); `MaLyDo`, `GiaiTrinh`.
- **Dashboard dùng để:** ngày công, tỷ lệ đi muộn, giờ làm thêm. Bảng này không có phòng ban; muốn có phải nối sang `IGREEN_QLNS`.
- **Phạm vi (đã kiểm 17/12/2026): chỉ có khối khai thác, không có văn phòng.** Bảng chỉ có 4 ca 6 giờ (00–06, 06–12, 12–18, 18–24), không có ca hành chính. Đối chiếu với danh sách nhân sự `MIS_EMPLOYEE` (582 người):

  | Khối | Số người theo nhân sự | Có chấm công T1–T4/2026 |
  |---|---|---|
  | Xếp dỡ cơ giới | 182 | 114 |
  | Xếp dỡ thủ công | 117 | 74 |
  | Trung tâm điều hành khai thác | 112 | 71 |
  | Các phòng văn phòng (Kỹ thuật, KH Kinh doanh, TC Tiền lương, TC Kế toán, Hành chính…) và Ban điều hành | khoảng 170 | **0** |

  Tháng 10/2026 có đủ 580 người, ai cũng đủ cả 4 ca, và giờ vào đều là 00:00. Đây là dữ liệu sinh ra để test, không phải chấm công thật. Chấm công khối văn phòng nằm ở hệ thống khác, có thể là `IGREEN_QLNS` hoặc máy chấm công, cần hỏi phòng Tổ chức Tiền lương.

### 11.9 `EQUIPMENTS`: thiết bị (103 dòng)
- **Mỗi dòng là** một thiết bị. Khoá là `EQU_NO`.
- **Cột chính:** `EQU_TYPE1` (`GC` cẩu bờ 14, `RS` reach stacker 35, `YT` đầu kéo 31, `FL` xe nâng 11…); `MKR_NAME`, `SPEC`, `SERIAL_NO`; `INSTALL_DATE`; `STATUS1`/`STATUS2`; `WPH` (năng suất chuẩn); `IS_RENT` (thuê ngoài); `REGISTRATION_NUMBER`.
- **Dashboard dùng để:** gom sản lượng theo loại thiết bị, so năng suất thực với `WPH` chuẩn.

### 11.10 `BERTHS`: cầu bến (4 dòng)
- `BERTH1` (vị trí 1–236 m), `BERTH2` (236–424 m), `TANVU`, `PTSC`; `Capacity`, `DeepHeight` (độ sâu).
- **Dashboard dùng để:** tỷ lệ chiếm dụng cầu bến, tức tổng giờ tàu nằm cầu chia số giờ trong kỳ.

### 11.11 `CUSTOMERS`: khách hàng (316 nghìn dòng)
- **Mỗi dòng là** một đối tác. Khoá là `CusID`.
- **Phân loại:** cùng một bảng chứa cả hãng tàu (`IsOpr`), đại lý (`IsAgency`), chủ hàng (`IsSHIPPER`, `IsCONSIGNEE`), người trả tiền (`IsPayer`).
- **Cột chính:** `CusName`, `SHORT_NAME`, `VAT_CD` (mã số thuế), `Limit` (hạn mức công nợ), `CusStatus`, `IsActive`.
- **Dashboard dùng để:** top khách hàng hoặc hãng tàu theo sản lượng hay doanh thu, nối qua `OprID`, `CusID`, `PAYER`.
- **Nhạy cảm:** bảng có điện thoại, email, tài khoản ngân hàng và số giấy tờ cá nhân. Chỉ lấy tên và mã.

### 11.12–11.15 Bảng mã

| Bảng | Dòng | Giải nghĩa |
|---|---|---|
| `CLASS_SHIPMENT` | 3 | `CntrClass`: 1 Import, 2 Storage, 3 Export |
| `DELIVERY_MODE` | 105 | `CJMode_CD`: phương án tác nghiệp, kèm cờ nhập/xuất/bãi/dịch vụ (`IsImport`, `IsExport`, `IsYard`, `IsShipSRV`…). Dùng để xếp mỗi tác nghiệp vào nhóm sản lượng |
| `DELIVERY_METHODS` | 18 | `DMethod_CD`: tuyến giao nhận (`TAU-BAI`, `TAU-XE`, `BAI-XE`, `TAU-SL`…) |
| `CARGO_TYPE` | 24 | Loại hàng: `GP` thường, `MT` rỗng, `RF` lạnh, `DG` nguy hiểm, `OH`/`OL`/`OW` quá khổ/quá tải |
| `CNTR_SZTP` | 1.340 | Mã ISO cỡ-loại (`22G0` = 20' khô, `45G0` = 40' cao, `45R0` = 40' lạnh…), kèm trọng lượng vỏ và tối đa. Ký tự đầu là chiều dài: `2` 20', `4` 40', `L` 45'; ký tự thứ hai là chiều cao |

### Bảng nối với nhau thế nào

```mermaid
erDiagram
  VESSEL_SCHEDULE ||--o{ QUAYJOB : ShipKey
  VESSEL_SCHEDULE ||--o{ CNTR_DETAILS : ShipKey
  VESSEL_SCHEDULE }o--|| BERTHS : "BERTH_NO = Berth_CD"
  CNTR_DETAILS ||--o{ YARDJOB : "CntrNo + ShipKey"
  CNTR_DETAILS ||--o{ GATE_MONITOR : "CntrNo + ShipKey"
  QUAYJOB }o--o| INV_VAT : INV_NO
  GATE_MONITOR }o--o| INV_VAT : InvNo
  CUSTOMERS ||--o{ CNTR_DETAILS : "OprID / CusID"
  CUSTOMERS ||--o{ INV_VAT : PAYER
  EQUIPMENTS ||--o{ YARDJOB : "EQU = EQU_NO"
  PR_SHIFT_QUANTITY ||--o{ QUAYJOB : "qua PR_SHIFT_QUANTITY_DATA"
```

## 12. IGREEN_QLNS: hệ thống nhân sự, tiền lương

- **Ở đâu:** máy `192.168.0.7`, DB `IGREEN_QLNS`. Không đăng nhập thẳng: đọc qua linked server từ RTC_TEST, viết `[192.168.0.7].[IGREEN_QLNS].dbo.<bảng>`. Các view `MIS_*` trong RTC_TEST đọc từ đây.
- **Quy mô:** 327 bảng, 4 view. Tên bảng bằng tiếng Việt không dấu.

| Bảng | Dòng | Nội dung |
|---|---|---|
| `CanBo` | 582 | Hồ sơ cán bộ: mã, tên, ngày sinh, giới tính, CMND, điện thoại, email, số tài khoản, mã số thuế, đơn vị (`MaDonVi`). **Rất nhạy cảm** |
| `DanhMuc` | 28 nghìn | Danh mục chung: phòng, tổ, chức danh… (`MaDanhMuc = '005'` là danh sách cán bộ theo cây đơn vị) |
| `ChamCong` | 346 nghìn | Chấm công từ máy (`MaMay`, `ThoiDiem`, `VaoRa`, `MaCa`), từ 07/2025. **Có cả khối văn phòng** |
| `ChamCongGoc` | 723 nghìn | Lượt quẹt thẻ gốc từ máy chấm công |
| `BangLuong`, `BangLuongChiTiet*` | 0,2–4,8 triệu | Bảng lương, chi tiết lương theo cán bộ, phân bổ chi phí lương |
| `CanBoTienLuong`, `NangBacLuong` | | Bậc lương, nâng lương |
| `SoCai`, `SoCaiChiTiet` | 0 | Sổ cái kế toán: có bảng nhưng **rỗng**, nên không lấy được chi phí ở đây |

Chấm công năm 2026 trong `ChamCong`, theo khối:

| Khối | Nhân sự | Có chấm công |
|---|---|---|
| Xếp dỡ cơ giới | 182 | 120 |
| Xếp dỡ thủ công | 117 | 89 |
| Trung tâm điều hành khai thác | 112 | 105 |
| Phòng Kỹ thuật | 56 | 39 |
| Phòng Kế hoạch Kinh doanh | 31 | 17 |
| Phòng Tổ chức Tiền lương | 16 | 12 |
| Phòng Tài chính Kế toán | 11 | 8 |
| Phòng Hành chính | 10 | 9 |

Lưu ý: có bản ghi `ThuocNgay` năm **2202** (gõ nhầm năm). Khi lọc phải chặn ngày tương lai.

## 13. Nghiệp vụ văn phòng: thương vụ, chứng từ, thu cước

Phần này nói về việc của khối văn phòng trong TOS: nhận chứng từ của hãng tàu, cấp lệnh cho khách, tính cước, xuất hoá đơn, thu tiền và theo dõi công nợ. Khối hiện trường chỉ dùng kết quả của phần này: lệnh đã cấp thì xe mới được vào cổng.

### 13.1 Luồng nghiệp vụ

```mermaid
flowchart TD
  A[Hãng tàu gửi chứng từ<br/>manifest, booking, EDI] --> B[Thương vụ nhận<br/>MNF_LD, DBOOKING, D_O_INFO]
  B --> C{Khách đến làm thủ tục<br/>quầy hoặc ePort}
  C -->|nâng hạ, giao nhận cont| D[Cấp lệnh giao nhận<br/>EIR]
  C -->|dịch vụ khác: đóng rút, kiểm hoá, cân, vệ sinh…| E[Lệnh dịch vụ<br/>SRV_ODR]
  D & E --> F[Tính cước theo biểu giá<br/>TRF_STD, DIS_TRF, Storage_Payment]
  F --> G[Hoá đơn nháp<br/>INV_DFT, INV_DFT_DTL]
  G -->|trả ngay: tiền mặt, thẻ| H[Hoá đơn VAT / điện tử<br/>INV_VAT, INV_RECEIPT]
  G -->|trả sau| I[Công nợ<br/>CREDIT_MASTER]
  I --> H
  H --> J[Đẩy sang kế toán<br/>isPosted, Is_eInvoice]
  D --> K[Hiện trường làm lệnh<br/>GATE_MONITOR, YARDJOB]
```

### 13.2 Các bảng theo bước

| Bước | Bảng | Dòng | Mỗi dòng là | Cột cần biết |
|---|---|---|---|---|
| Nhận chứng từ hàng nhập | `MNF_LD` | 1,9 triệu | 1 cont trên manifest của một lượt tàu | `ShipKey`, `CntrNo`, `BLNo`, `CusID`, `OprID`, `CWeight`, `DG_CD`, `Temperature` |
| | `D_O_INFO` | 467 nghìn | 1 cont trên lệnh giao hàng (D/O) của hãng tàu | `DO_No`, `DO_Date`, `DO_Exp_Date` (hạn lệnh), `BL_No`, `RECEIVER`, `CntrNo`, `DET` (hạn lưu cont) |
| Nhận booking hàng xuất | `DBOOKING` | 8,7 nghìn | 1 dòng booking theo lượt tàu, cỡ, cảng đích | `BOOK_QTY`, `SZTP`, `FE`, `POD` |
| Cấp lệnh giao nhận cont | `EIR` | 1,4 triệu | 1 lệnh giao hoặc nhận một cont qua cổng | `EIRNo`, `IssueDate`, `ExpDate`, `CJMode_CD`, `CusID`, `CusName`, `NameDD` (người đại diện), `PersonalID` |
| Lệnh dịch vụ | `SRV_ODR` | 312 nghìn | 1 cont trong một lệnh dịch vụ | `SSOderNo`, `IssueDate`, `CJMode_CD`, `PAYMENT_TYPE`, `PAYER_TYPE`, `DRAFT_INV_NO`, `EportApproval`, `CancelDate` |
| | `SSR_ORDERS` | 117 nghìn | 1 yêu cầu đảo chuyển hoặc dịch vụ bãi | `ORDER_NO`, `JOB_TYPE`, `PAYER`, `PAYMENT_CHK` |
| Biểu giá | `TRF_CODES` | 145 | 1 mã cước | `TRF_CODE`, `TRF_DESC`, `INV_UNIT`, `DEBIT_ACC`/`CREDIT_ACC`, `TaiKhoanDoanhThu` (tài khoản kế toán) |
| | `TRF_STD` | 12 nghìn | Đơn giá chuẩn theo mã cước, phương án, loại hàng | `AMT_F20`/`AMT_E20`/`AMT_F40`… (giá hàng/rỗng theo cỡ), `FromDate`/`ToDate`, `CURRENCYID` |
| | `DIS_TRF` | 76 nghìn | Giá riêng (hợp đồng, chiết khấu) cho một hãng tàu hoặc khách | `OPR`, `PAYER`, `APPLY_DATE`, `EXPIRE_DATE`, `AMT_*` |
| | `TRF_STORAGE`, `Storage_Payment` | 1,2 nghìn / 394 nghìn | Biểu phí lưu bãi; số ngày lưu tính phí cho mỗi cont | `InDate`, `OutDate`, `RealDays`, `FreeDays`, `Lv1Days`…`Lv4Days` (ngày tính theo bậc) |
| | `RF_PAYMENT` | 18 nghìn | Thời gian cắm điện cont lạnh để tính phí | `BeginPluginDate`, `EndPluginDate` |
| Hoá đơn nháp | `INV_DFT` | 656 nghìn | 1 phiếu tính cước | `DRAFT_INV_NO`, `DRAFT_INV_DATE`, `PAYER`, `PAYER_TYPE`, `AMOUNT`, `VAT`, `TAMOUNT`, `IS_CREDIT_INV`, `INV_NO` (khi đã ra hoá đơn) |
| | `INV_DFT_DTL` | 739 nghìn | 1 dòng phí trên phiếu | `TRF_CODE`, `QTY`, `UNIT_RATE`, `AMOUNT`, `DIS_AMT`, `VAT_RATE`, `DEBIT_ACC`, `CREDIT_ACC` |
| | `INV_CNTR` | 3 triệu | 1 cont trên phiếu | `DRAFT_INV_NO`, `CNTR_NO`, `TRF_CODE` |
| Hoá đơn | `INV_VAT` | 629 nghìn | 1 hoá đơn VAT / điện tử | (mục 11.6) |
| | `INV_RECEIPT` | 31 nghìn | 1 phiếu thu (không phải hoá đơn VAT) | giống `INV_VAT`, kèm `INV_VAT_NO` |
| | `INV_TPLT`, `INV_PREFIX` | 655 / 31 | Mẫu hoá đơn, ký hiệu hoá đơn | |
| Công nợ | `CREDIT_MASTER` | 1,9 triệu | 1 tác nghiệp được ghi nợ, chờ thu | `CntrNo`, `CJMode_CD`, `Payer`, `PAY_CHK`, `BILL_CHK`, `DRAFT_INV_NO`, `INV_NO` |
| Thanh toán | `POS_TRANX` | 46 nghìn | 1 giao dịch thẻ hoặc QR tại kiosk | `TotalAmount`, `PaymentType`, `Success_POS`/`Success_INV`/`Success_TOS` |
| Khách hàng | `CUSTOMERS` | 316 nghìn | 1 đối tác | (mục 11.11) |
| | `REPRESENTATIVE` | 50 nghìn | 1 người đại diện đến làm thủ tục | `CusID`, `PersonalID`, `Tel`. **Nhạy cảm** |
| Cổng điện tử | `EPORT_USERS` | 12,7 nghìn | 1 tài khoản khách trên ePort | Có `PasswordHash`, CMND, giấy phép kinh doanh. **Rất nhạy cảm, không đọc khi không cần** |
| | `EPORT_SYNC_DATA`, `EPORT_SHIPPER_DRIVER` | 17 / 14 nghìn | Đồng bộ lệnh từ ePort, tài xế khai trên ePort | |

### 13.3 Mã nghiệp vụ hay gặp ở văn phòng

**Lệnh giao nhận (`EIR.CJMode_CD`), năm 2026:**

| Mã | Nghĩa | Số lệnh |
|---|---|---|
| `LAYN` | Lấy nguyên: khách lấy cont hàng nhập ra khỏi cảng | 50.060 |
| `HBAI` | Hạ bãi: khách đưa cont hàng xuất vào cảng | 17.977 |
| `TRAR` | Trả rỗng: trả vỏ cont rỗng về cảng | 5.742 |
| `CAPR` | Cấp rỗng: lấy vỏ rỗng đi đóng hàng | 1.483 |
| `NGTH` / `XGTH` | Nhập / xuất giao thẳng (tàu ↔ xe, không qua bãi) | 595 / 150 |

**Lệnh dịch vụ (`SRV_ODR.CJMode_CD`), năm 2026:**

| Mã | Nghĩa | Số dòng |
|---|---|---|
| `CHCX` | Cân hàng cont xuất tàu | 1.855 |
| `DSCV` | Đóng hàng sà lan ↔ cont | 1.506 |
| `LBC` | Lưu bãi container | 909 |
| `SDD` | Cước sử dụng điện (cont lạnh) | 742 |
| `KHHV` | Kiểm hoá hàng | 721 |
| `CHCG` | Cân hàng cont tại bãi | 423 |
| `VSCN` | Vệ sinh công nghiệp | 308 |
| `KDHV` | Kiểm dịch hàng | 252 |
| `ROCV` | Rút hàng xe chở hàng ↔ cont | 231 |
| `SCHQ` | Soi chiếu container (hải quan) | 157 |

**Cách trả tiền** (`SRV_ODR.PAYMENT_TYPE`, năm 2026): `M` (gần như chắc là tiền mặt, trả ngay) 4.540 · `C` (trả sau, ghi công nợ) 3.457 · `F` (miễn phí) 15. Ý nghĩa `M`, `C`, `F` cần xác nhận.

**Người trả** (`INV_DFT.PAYER_TYPE`): `CNS` chủ hàng (consignee) · `PAY` người trả tiền được chỉ định · `TRK` nhà xe · `*` không phân biệt.

### 13.4 Khối lượng chứng từ theo tháng

| Tháng | Lệnh giao nhận (`EIR`) | Lệnh giao hàng D/O | Lệnh dịch vụ (`SRV_ODR`) | Hoá đơn nháp (`INV_DFT`) | Phiếu thu |
|---|---|---|---|---|---|
| 12/2025 | 15.017 | 6.920 | 1.270 | 9.040 | 9 |
| 01/2026 | 16.810 | 7.696 | 1.357 | 9.574 | 25 |
| 02/2026 | 11.640 | 5.178 | 496 | 6.550 | 7 |
| 03/2026 | 15.807 | 7.148 | 1.189 | 8.696 | 41 |
| 04/2026 | 18.377 | 8.248 | 2.217 | 10.175 | 37 |
| 05/2026 | 8.674 | 4.182 | 1.429 | 4.781 | 10 |
| 06/2026 | 190 | 0 | 103 | 188 | 11 |
| 07–09/2026 | gần 0 | gần 0 | gần 0 | gần 0 | 0 |
| 10/2026 | 1.569 | 7.215 | 140 | 40 | 0 |
| 11/2026 | 482 | 8.105 | 366 | 28 | 0 |

- Từ tháng 6/2026, dữ liệu văn phòng hụt giống phần cổng và hoá đơn ở mục 5. Riêng D/O chạy lại từ tháng 10, có thể do đồng bộ EDI từ hãng tàu vẫn chạy.
- `POS_TRANX` (thanh toán ở kiosk) chỉ có dữ liệu từ 12/2023 đến 08/2025.

### 13.5 Chỉ tiêu văn phòng có thể lên dashboard

| Chỉ tiêu | Cách tính | Bảng |
|---|---|---|
| Số lệnh cấp theo ngày/tháng, theo loại | đếm theo `IssueDate`, nhóm `CJMode_CD` | `EIR`, `SRV_ODR` |
| Lệnh hết hạn chưa dùng | `ExpDate` đã qua mà cont chưa qua cổng | `EIR` ↔ `GATE_MONITOR` (`EIRNo`) |
| Tỷ lệ làm lệnh qua ePort và tại quầy | `EportApproval`, bảng `EPORT_SYNC_DATA` | `SRV_ODR` |
| Doanh thu theo mã cước, dịch vụ | cộng `AMOUNT` theo `TRF_CODE` | `INV_DFT_DTL` ↔ `INV_DFT` ↔ `INV_VAT` |
| Doanh thu theo khách hàng, hãng tàu | cộng theo `PAYER`, `OPR` | `INV_VAT` |
| Tỷ lệ trả ngay và trả sau | `PAYMENT_TYPE`, `IS_CREDIT_INV` | `SRV_ODR`, `INV_DFT` |
| Công nợ chưa thu | dòng chưa có `INV_NO` hoặc `PAY_CHK` chưa đánh dấu | `CREDIT_MASTER` |
| Phí lưu bãi | số ngày tính phí theo bậc | `Storage_Payment` |
| Hoá đơn huỷ, điều chỉnh | `CancelDate`, `AdjustmentType` | `INV_VAT` |

### 13.6 Câu hỏi cho phòng Thương vụ

1. `PAYMENT_TYPE` `M`/`C`/`F` và `PAYMENT_STATUS` `Y`/`U`/`C` chính xác nghĩa là gì?
2. Công nợ chưa thu nên đọc từ `CREDIT_MASTER`, hay từ `INV_DFT` có `IS_CREDIT_INV`?
3. `INV_RECEIPT` (phiếu thu) dùng khi nào, khác `INV_VAT` thế nào?
4. Doanh thu báo cáo lấy theo ngày hoá đơn (`INV_DATE`), hay theo ngày làm hàng?
