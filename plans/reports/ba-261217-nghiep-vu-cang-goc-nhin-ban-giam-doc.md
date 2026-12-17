# Nghiệp vụ cảng container nhìn từ ghế Ban Giám đốc

Tài liệu cho người làm dashboard: muốn biết dashboard cần cho thấy gì, trước hết phải hiểu giám đốc cảng lo gì và quyết định gì. Số liệu minh hoạ lấy từ DB test RTC_TEST (xem [db-analysis-261217-rtc-test-tos.md](db-analysis-261217-rtc-test-tos.md)). Các ngưỡng "tốt/xấu" chưa có nguồn chính thức nên ghi là **cần ban khai thác hoặc kế hoạch xác nhận**.

## 1. Cảng kiếm tiền thế nào

Cảng container bán **thời gian và không gian**: thời gian cầu bến và cẩu để làm hàng cho tàu, không gian bãi để giữ cont, và các dịch vụ đi kèm.

| Ai trả tiền                                            | Trả cho việc gì                                                                             | Trong TOS                              |
| ------------------------------------------------------ | ------------------------------------------------------------------------------------------- | -------------------------------------- |
| **Hãng tàu** (khách lớn, ít, có hợp đồng)              | Xếp dỡ cont lên/xuống tàu, đảo chuyển trên tàu                                              | `QUAYJOB`, giá riêng trong `DIS_TRF`   |
| **Chủ hàng, forwarder, nhà xe** (khách nhỏ, rất nhiều) | Nâng hạ ở bãi khi giao nhận (lấy nguyên, hạ bãi, cấp/trả rỗng), lưu bãi, cắm điện cont lạnh | `EIR`, `Storage_Payment`, `RF_PAYMENT` |
| **Chủ hàng**                                           | Dịch vụ thêm: đóng/rút hàng, cân, kiểm hoá, soi chiếu, vệ sinh                              | `SRV_ODR`                              |

**Công thức đơn giản nhất của cảng:**

```
Doanh thu ≈ Sản lượng (TEU) × Doanh thu bình quân mỗi TEU
Lợi nhuận = Doanh thu − Chi phí
Chi phí   = Lương (phần lớn là khoán theo sản lượng) + Nhiên liệu, điện
            + Sửa chữa, khấu hao thiết bị + Thuê ngoài + Quản lý
```

Từ đó, giám đốc có 3 đòn bẩy:
1. **Thêm hàng**: thêm hãng tàu, thêm tuyến, giữ khách lớn.
2. **Tăng giá trị mỗi TEU**: bán thêm dịch vụ, giảm chiết khấu, thu đủ phí lưu bãi.
3. **Giảm chi phí mỗi TEU**: làm nhanh hơn với cùng người và máy, ít tăng ca, ít thuê ngoài.

Mọi chỉ tiêu trên dashboard nên trả lời được: nó đang kéo đòn bẩy nào lên hay xuống.

## 2. Chuỗi khai thác và điểm nghẽn

```mermaid
flowchart LR
  A[Tàu đến<br/>chờ cầu?] --> B[Cầu bến<br/>4 cầu]
  B --> C[Cẩu bờ<br/>moves/giờ]
  C --> D[Xe đầu kéo nội bộ<br/>YT]
  D --> E[Bãi<br/>RTG, reach stacker]
  E --> F[Cổng<br/>xe khách vào/ra]
```

Sức chứa của cả cảng bằng **khâu yếu nhất**. Giám đốc cần biết khâu nào đang nghẽn:

| Khâu nghẽn | Dấu hiệu sếp nhìn thấy | Hậu quả kinh doanh |
|---|---|---|
| Cầu bến | Tàu phải chờ ngoài phao; chiếm dụng cầu cao | Hãng tàu phàn nàn, chuyển sang cảng khác |
| Cẩu | Năng suất cẩu thấp, tàu nằm cầu lâu | Tàu trễ lịch, mất khách |
| Bãi | Bãi đầy, phải đảo cont nhiều | Mọi khâu khác chậm theo, tốn nhiên liệu |
| Cổng | Xe xếp hàng dài, thời gian xe trong cảng lâu | Chủ hàng phàn nàn, ùn tắc giao thông |

## 3. Năm câu hỏi giám đốc thật sự hỏi

Mỗi câu nên có câu trả lời trong 10 giây khi mở dashboard.

### Q1. "Hàng về có đủ không, có đúng kế hoạch không?" (Sản lượng)
- **Xem:** TEU theo tháng so với kế hoạch và cùng kỳ năm trước; số lượt tàu; TEU bình quân mỗi lượt tàu.
- **Đào sâu:** theo hãng tàu, theo tuyến, nhập/xuất, hàng/rỗng.
- **Vì sao sếp cần:** sản lượng quyết định doanh thu. Giảm thì phải biết **hãng nào giảm** để đi làm việc với hãng đó.
- **Cảnh báo cần có:**
  - phụ thuộc quá nhiều vào 1–2 hãng tàu (rủi ro tập trung);
  - tỷ lệ cont rỗng tăng: cont rỗng mang lại ít tiền hơn hàng nhưng vẫn chiếm bãi.
- **Dữ liệu:** `QUAYJOB` (TEU, nhập/xuất), `VESSEL_SCHEDULE` (lượt tàu), `CUSTOMERS` (tên hãng). Đủ.

### Q2. "Khai thác có nhanh, có ùn không?" (Khai thác)
- **Xem:**
  - năng suất cẩu bờ (moves/giờ/cẩu);
  - năng suất giải phóng tàu (moves/giờ cho cả tàu);
  - thời gian tàu ở cảng;
  - chiếm dụng cầu bến và bãi;
  - thời gian lưu bãi;
  - thời gian xe qua cảng.
- **Vì sao sếp cần:** đây là thứ hãng tàu dùng để chấm điểm cảng. Năng suất tốt là lý lẽ để giữ hoặc tăng giá.
- **Cảnh báo cần có:** bãi vượt ngưỡng an toàn (khi bãi quá đầy thì năng suất cả cảng tụt); tàu trễ so với giờ cập dự kiến; cẩu dưới chuẩn.
- **Dữ liệu:** `QUAYJOB` + `EQUIPMENTS` (cẩu), `VESSEL_SCHEDULE` (giờ tàu), `CNTR_DETAILS` (tồn bãi, lưu bãi), `GATE_MONITOR` (xe). **Thiếu:** sức chứa bãi (TEU), giờ thiết bị hỏng (để tính sẵn sàng thiết bị).

### Q3. "Tiền về thế nào?" (Tài chính)
- **Xem:** doanh thu so với kế hoạch; doanh thu mỗi TEU; cơ cấu doanh thu (xếp dỡ tàu, nâng hạ bãi, lưu bãi, dịch vụ); top khách hàng; công nợ chưa thu.
- **Vì sao sếp cần:**
  - doanh thu mỗi TEU giảm nghĩa là đang chiết khấu nhiều hoặc mất phần dịch vụ;
  - công nợ dài nghĩa là tiền bị khách chiếm dụng.
- **Dữ liệu:** `INV_VAT`, `INV_DFT_DTL` (theo mã cước), `CREDIT_MASTER` (công nợ). **Thiếu:** chi phí và lợi nhuận. Hai số này không có trong TOS, sổ cái ở IGREEN cũng rỗng, nên phải lấy từ phần mềm kế toán.

### Q4. "Người làm có hiệu quả, chi phí người có hợp lý?" (Nhân sự)
- **Xem:** tổng lao động; quỹ lương; **chi phí lương mỗi TEU**; năng suất lao động (TEU/người); giờ tăng ca.
- **Vì sao sếp cần:** lương là khoản chi lớn và phần lớn là khoán theo sản lượng. Nếu lương mỗi TEU tăng mà sản lượng không tăng thì có vấn đề về định mức hoặc tăng ca.
- **Dữ liệu:** `PR_SHIFT_QUANTITY` (khoán theo ca/tổ), chấm công `IGREEN_QLNS.ChamCong`, bảng lương `IGREEN_QLNS.BangLuong*`. **Cần hỏi:** cách chia lương khoán từ tổ xuống từng người.
- **Nhạy cảm:** lương từng người chỉ phòng Tổ chức Tiền lương và Ban Giám đốc được xem. Dashboard hiện đã phân quyền theo phòng.

### Q5. "Có gì bất thường cần tôi xử lý không?" (Tổng quan)
- Sếp không đọc hết bảng. Màn Tổng quan nên chỉ có:
  - 4–6 con số lớn: TEU, lượt tàu, doanh thu, lợi nhuận, năng suất cẩu, chiếm dụng bãi;
  - mỗi số kèm mức chênh với kế hoạch và cùng kỳ;
  - **danh sách "Cần chú ý"**: chỉ những chỉ tiêu vượt ngưỡng, ghi rõ chênh bao nhiêu và thuộc phòng nào.

## 4. Nhịp xem của sếp khác nhịp của người khai thác

| | Ban Giám đốc | Điều độ, khai thác |
|---|---|---|
| Nhịp | Tháng, quý, năm; sáng thứ Hai xem tuần trước | Theo ca, theo giờ |
| Câu hỏi | "Có đạt kế hoạch không, xu hướng ra sao?" | "Tàu này còn bao nhiêu cont, cẩu nào đang chậm?" |
| So với | Kế hoạch, cùng kỳ năm trước | Kế hoạch ca, lịch tàu |
| Dashboard cần | Ít số, có so sánh, có cảnh báo | Màn hình thời gian thực |

Vì vậy dashboard cho sếp **không cần thời gian thực**: tổng hợp mỗi đêm là đủ, và không làm nặng hệ thống TOS đang chạy.

## 5. Bảng chỉ tiêu: định nghĩa, dữ liệu và hướng tốt

Mã chỉ tiêu là mã đang dùng trong dashboard (`Kpi/KpiRegistry.cs`).

| Mã | Chỉ tiêu | Cách tính | Tăng là | Lấy từ | Trạng thái dữ liệu |
|---|---|---|---|---|---|
| `teu` | Sản lượng thông qua | Cont 20' tính 1, 40'/45' tính 2; chỉ tác nghiệp tàu đã xong | Tốt | `QUAYJOB` | Có |
| `vessel_calls` | Lượt tàu | Số `ShipKey` có tác nghiệp trong kỳ | Tốt | `VESSEL_SCHEDULE`, `QUAYJOB` | Có |
| `teu_per_call` | TEU bình quân/lượt | `teu ÷ vessel_calls` | Tốt (tàu lớn hơn) | như trên | Có |
| `empty_ratio` | Tỷ lệ cont rỗng | Cont rỗng ÷ tổng cont | Xấu | `QUAYJOB` + `CNTR_DETAILS.Status` | Có |
| `gcr` | Năng suất cẩu bờ | Moves của mỗi cẩu ÷ giờ cẩu làm việc | Tốt | `QUAYJOB` (`QCList`, `StartDate`, `Fdate`) | Có, **cần chốt cách tính giờ làm** |
| `bph` | Năng suất giải phóng tàu | Moves của cả tàu ÷ (giờ xong − giờ bắt đầu làm hàng) | Tốt | `VESSEL_SCHEDULE`, `QUAYJOB` | Có |
| `port_stay` | Thời gian tàu ở cảng | `ATD − ATA` (hoặc `ATD − BerthDate`) | Xấu | `VESSEL_SCHEDULE` | Có, cần kiểm cột nào được điền đủ |
| `berth_occupancy` | Chiếm dụng cầu bến | Tổng giờ tàu nằm cầu ÷ (số cầu × giờ trong kỳ) | Quá cao là xấu (tàu phải chờ) | `VESSEL_SCHEDULE`, `BERTHS` | Có |
| `yard_occupancy` | Chiếm dụng bãi | Tồn bãi (TEU) ÷ sức chứa | Quá cao là xấu | `CNTR_DETAILS` | **Thiếu sức chứa** |
| `dwell_time` | Thời gian lưu bãi | `DateOut − DateIn` bình quân | Xấu | `CNTR_DETAILS` | Có |
| `truck_turnaround` | Thời gian xe qua cảng | `TimeOut − TimeIn` bình quân | Xấu | `GATE_MONITOR` | Có |
| `equipment_availability` | Sẵn sàng thiết bị | Giờ sẵn sàng ÷ giờ kế hoạch | Tốt | `EQU_DELAY`? | **Cần tìm nguồn giờ hỏng** |
| `revenue` | Doanh thu | Tổng hoá đơn trừ huỷ, quy đổi VND | Tốt | `INV_VAT` | Có, **cần đối chiếu kế toán** |
| `revenue_per_teu` | Doanh thu/TEU | `revenue ÷ teu` | Tốt | như trên | Có |
| `cost`, `profit`, `margin`, `cost_per_teu` | Chi phí, lợi nhuận | Theo sổ kế toán | | Phần mềm kế toán | **Không có trong TOS** |
| `headcount` | Tổng lao động | Số cán bộ đang làm | | `IGREEN_QLNS.CanBo` | Có |
| `payroll`, `avg_income` | Quỹ lương, thu nhập bình quân | Theo bảng lương | | `IGREEN_QLNS.BangLuong*` | **Cần quy tắc tổng hợp** |
| `payroll_per_teu` | Chi phí lương/TEU | `payroll ÷ teu` | Xấu | như trên | Phụ thuộc `payroll` |
| `teu_per_worker` | Năng suất lao động | `teu ÷ headcount` | Tốt | | Có |
| `overtime_hours` | Giờ tăng ca | Tổng giờ làm thêm | Xấu | `PR_SHIFT_QUANTITY.IsWorkOverTime`, chấm công | Có một phần |

**Chỉ tiêu nên thêm** vì sếp hay hỏi mà dashboard chưa có:

| Chỉ tiêu | Vì sao | Lấy từ |
|---|---|---|
| Sản lượng theo hãng tàu (top 5 và tỷ trọng) | Biết phụ thuộc vào ai, hãng nào tăng hay giảm | `QUAYJOB.OprID` |
| Công nợ quá hạn | Tiền bị chiếm dụng | `CREDIT_MASTER`, `INV_DFT` |
| Thời gian tàu chờ cầu | Dấu hiệu đầu tiên của thiếu cầu, mất khách | `VESSEL_SCHEDULE` (`ATA` → `BerthDate`) |
| Tỷ lệ làm lệnh qua ePort | Chuyển đổi số, giảm người ở quầy | `SRV_ODR.EportApproval`, `EPORT_*` |
| Doanh thu dịch vụ giá trị gia tăng | Đòn bẩy tăng doanh thu/TEU | `INV_DFT_DTL` theo `TRF_CODE` |

## 6. Cách tự kiểm khi đặt mình là sếp

Với mỗi con số trên màn hình, hỏi 4 câu. Thiếu câu nào thì con số đó chưa xứng đáng lên dashboard:

1. **So với gì?** Một con số đứng một mình không nói gì. Phải có kế hoạch, cùng kỳ, hoặc ngưỡng.
2. **Tốt hay xấu?** Màu và mũi tên phải theo hướng tốt của chỉ tiêu, không theo tăng hay giảm. Ví dụ thời gian lưu bãi tăng là xấu.
3. **Ai chịu trách nhiệm?** Gắn được với một phòng hay một người để sếp gọi.
4. **Tôi làm gì tiếp?** Nếu sếp đọc xong không có hành động nào thì số đó chỉ nên nằm ở màn chi tiết.

Ví dụ: "Năng suất cẩu tháng 11: 24 moves/giờ, chỉ tiêu 26, giảm 8% so với tháng 10, cẩu STS-03 thấp nhất". Câu này trả lời đủ cả 4 câu. Còn "Tổng số lần di chuyển cont trong bãi: 312.000" thì không trả lời được câu nào, nên không đưa lên màn của sếp.

## 7. Thuật ngữ

| Từ | Nghĩa |
|---|---|
| TEU | Đơn vị tương đương cont 20 feet. Cont 40' = 2 TEU |
| Move | Một lần nâng hoặc hạ một cont |
| Lượt tàu (vessel call) | Một lần tàu cập cảng |
| ETA / ETB / ETD | Dự kiến đến / cập cầu / rời |
| ATA / ATB / ATD | Thực tế đến / cập cầu / rời |
| GCR | Gross Crane Rate: năng suất một cẩu bờ |
| BPH | Berth productivity per hour: năng suất cả tàu |
| Dwell time | Thời gian cont nằm bãi |
| Truck turnaround | Thời gian xe ở trong cảng, từ lúc vào cổng đến lúc ra |
| Lấy nguyên / Hạ bãi | Xe lấy cont hàng ra / đưa cont hàng vào |
| Cấp rỗng / Trả rỗng | Lấy vỏ rỗng đi đóng hàng / trả vỏ rỗng về |
| Giao thẳng | Tàu ↔ xe hoặc sà lan, không qua bãi |
| D/O | Delivery Order: lệnh giao hàng hãng tàu cấp cho chủ hàng |
| EIR | Phiếu giao nhận cont, cũng là lệnh để xe vào cổng |
| THC | Phí làm hàng tại cảng, hãng tàu thu của chủ hàng |
| Khoán sản lượng | Lương tính theo số việc làm được (cont, chuyến), không theo ngày công |

## 8. Việc cần hỏi để dashboard đúng với thực tế

| Hỏi ai | Hỏi gì |
|---|---|
| Ban Giám đốc | 5 câu hỏi ở mục 3 có đúng là điều sếp quan tâm không? Thiếu câu nào? Kế hoạch năm lấy ở đâu? |
| Phòng Khai thác | Công thức năng suất cẩu và BPH; ngưỡng bãi đầy; sức chứa bãi; ngưỡng tàu trễ |
| Phòng Kế hoạch Kinh doanh | Kế hoạch sản lượng và doanh thu theo tháng; danh sách khách hàng chiến lược |
| Phòng Tài chính Kế toán | Doanh thu chuẩn tính theo bảng nào; chi phí và lợi nhuận lấy từ phần mềm nào |
| Phòng Tổ chức Tiền lương | Quỹ lương tháng tổng hợp ở đâu; cách chia lương khoán |
| Quản trị TOS | Login chỉ đọc; khoảng thời gian dữ liệu test đầy đủ |
