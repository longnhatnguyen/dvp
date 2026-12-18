# Đồng bộ dữ liệu thô TOS về DB local, tính nghiệp vụ ở local

Trạng thái: **đã duyệt 18/12** (chỉ bảng của Container và RoRo, chỉ cột cần dùng) · Lớn (đổi kiến trúc đồng bộ, schema mới, contract v1.14) · Chủ: CR7; MODRIC làm backend, KANTÉ đối chiếu số liệu, VAN_DIJK review.

## Mục tiêu
- Bước đồng bộ chỉ **chép dòng** từ TOS về, không `GROUP BY`/`SUM` hay luật nghiệp vụ trên TOS.
- Mọi tính toán (gom ngày, TEU, rỗng, kỳ ghi nhận, lọc ngoại lệ) chạy trên DB local.
- Dashboard và số trên màn **không đổi**. Đổi công thức sau này không cần kéo lại TOS.

## Số đo thật trên RTC_TEST (18/12, chỉ đọc)
| Bảng TOS | Dòng từ 12/2024 | Cả bảng (MB) | Khoá duy nhất |
|---|---|---|---|
| QUAYJOB | 521.639 | 1.386 | `ID` |
| CNTR_DETAILS | 539.146 | 2.839 | `ID` |
| GATE_MONITOR | 287.902 | 1.307 | `rowguid` |
| INV_VAT | 145.080 | 348 | `rowguid` |
| PR_TIMEKEEPING_DATA | 147.429 | 45 | `rowguid` |
| RORO_QUAYJOB / RORO_CARGO_DETAILS | 32.259 / ~34.600 | 7 / 31 | `rowguid` |
| VESSEL_SCHEDULE | 1.157 | 9 | `ShipKey` |

- Bảng nào cũng có `update_time`, không có dòng NULL. Có sửa muộn hơn 2 ngày: QUAYJOB 7.578 dòng, CNTR_DETAILS 67.300 dòng.
- `update_time` **không có index** trên TOS, nên mỗi lần lấy phần thay đổi là quét cả bảng. Hiện quét QUAYJOB mất vài giây. Không được tạo index trên TOS.
- Local là SQL Server **Express**, giới hạn **10 GB/DB**. Chép đủ mọi cột của 8 bảng từ 12/2024 ước khoảng 2 GB và tăng dần. Chép cả lịch sử là hơn 6 GB.

## Quyết định của user (18/12)
- Chỉ chép 6 bảng phục vụ Container và RoRo: QUAYJOB, RORO_QUAYJOB, RORO_CARGO_DETAILS, VESSEL_SCHEDULE, GATE_MONITOR, CNTR_DETAILS.
- Chỉ chép cột cần dùng. INV_VAT, PR_TIMEKEEPING_DATA (Tài chính, Nhân sự đang "Đang phát triển") **thôi đồng bộ**; bảng `RevenueDaily`, `StaffMonthly` giữ nguyên, không xoá.

## Thiết kế
1. **Schema `tos` ở local**: mỗi bảng TOS một bảng, giữ đúng tên cột gốc, khoá chính theo khoá TOS, có `update_time`. Chép mọi `Job_Status`, lọc `'C'` ở local.
2. **Mỗi lần chạy, 2 bước**, giữ nguyên ý nghĩa `from`/`to` và "Lấy lại N ngày" của v1.13:
   - (a) Chép lại trọn cửa sổ `[from, to]` theo ngày nghiệp vụ: xoá dòng thô trong cửa sổ rồi ghi lại. Bắt được cả dòng TOS đã xoá.
   - (b) Lấy thêm dòng ngoài cửa sổ có `update_time > mốc − 15 phút` (mốc riêng từng bảng, `tos.SyncWatermark`), upsert theo khoá. Bắt sửa muộn ngoài cửa sổ.
   - Lần đầu: cửa sổ từ 01/12/2024, chép theo lô tháng bằng `SqlBulkCopy`.
3. Ngày nghiệp vụ của bảng: QUAYJOB/RORO_QUAYJOB `Fdate`, GATE_MONITOR `TimeIn`, CNTR_DETAILS `DateOut`. VESSEL_SCHEDULE, RORO_CARGO_DETAILS nhỏ: chép theo `update_time` và theo khoá được tham chiếu.
5. **Tính ở local**: viết lại 6 câu gom trong `SqlTosSource` thành SQL chạy trên schema `tos`, cho ra đúng các bảng `port.*Daily` hiện có. Chỉ tính lại những ngày có dòng đổi. Lớp đọc dashboard (`SyncedFactSource`) giữ nguyên.
6. Kỳ ghi nhận chuyến tính từ `tos.VESSEL_SCHEDULE` local. Lỗi F1 của review "lấy lại N ngày" (chuyến giáp tháng không được tính lại) tự hết.

## Phase
| # | Việc | Xong khi |
|---|---|---|
| 1 | Contract v1.14 (mục 12): luồng chép thô, mốc, đối soát, lịch sử ghi số dòng từng bảng | User đọc |
| 2 | Migration schema `tos` (8 bảng, watermark) | Áp lên DB dev |
| 3 | Bộ chép: lần đầu theo lô, phần thay đổi theo `update_time`, đối soát xoá | Test FakeTos: thêm/sửa/xoá đều khớp |
| 4 | Tính ở local: SQL gom → `port.*Daily`, `VesselVisits` | Test cũ 296 test vẫn xanh |
| 5 | **Đối chiếu số thật**: số mọi màn trước và sau trên RTC_TEST phải bằng nhau từng ô, mọi kỳ | KANTÉ báo 0 lệch |
| 6 | FE: lịch sử đồng bộ hiện số dòng từng bảng; ô "Lấy lại" đổi nhãn thành đối soát | Build và spec xanh |
| 7 | VAN_DIJK review, sau đó commit | Không còn Critical |

## Đánh đổi
- Được: TOS chỉ chịu câu `SELECT` đơn giản. Có dữ liệu chi tiết để sau này làm drill-down hoặc lọc theo chiều mới. Đổi công thức không cần đồng bộ lại.
- Mất: DB local lớn hơn khoảng 10 đến 100 lần (tuỳ số cột). Lần đầu chạy lâu, khoảng vài phút. Code đồng bộ dài hơn. Mỗi lần lấy phần thay đổi vẫn quét cả bảng TOS, vì không có index.

## Nếu plan này sai, khả năng cao nhất ở đâu?
- `update_time` không được cập nhật ở mọi đường sửa của TOS, ví dụ script sửa hàng loạt hay job nội bộ. Khi đó lấy theo `update_time` sẽ sót mà không báo. Đối soát hằng đêm chỉ bắt được dòng bị xoá, không bắt được dòng sửa mà `update_time` đứng yên.
- Cách giảm: phase 5 so số thật. Thêm lần chép lại cả cửa sổ định kỳ, không chỉ đối soát khoá.
- Rủi ro thứ hai: chọn chép mọi cột thì CNTR_DETAILS (141 cột) có thể đẩy DB tới gần trần 10 GB của Express trong 1 đến 2 năm.
