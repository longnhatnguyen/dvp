# Khảo sát dữ liệu cho 2 module ĐHKT (21/12/2026)

TOS `RTC_TEST`, chỉ đọc. Dữ liệu mới nhất: QUAYJOB 19/12 14:52, cổng 19/12 16:55, RoRo 16/12 23:06. Mốc "hiện tại" dùng để thử: **19/12/2026 17:00**.

## Container – Hiện tại

| Thẻ ĐHKT | Số thật lúc mốc | Kết luận |
|---|---|---|
| Tàu đang ở cầu | 4 chuyến có `BerthDate`, chưa `ATD`, có tác nghiệp trong 10 ngày. Chỉ SLAN (BERTH1, cập 14:27) đang làm thật; 3 chuyến còn lại dừng tác nghiệp từ 11–14/12 | Làm được, **cần luật** loại hồ sơ chưa đóng (31 chuyến `ATD` trống). Đề xuất: có tác nghiệp trong N giờ gần nhất, N do ĐHKT chốt |
| Tiến độ Nhập/Xuất đã làm | Đếm DS/LD theo chuyến (SLAN: 10 dỡ) | Làm được |
| Tổng kế hoạch tàu (412/520), ETC | `DIS_QTY`, `LOAD_QTY`, `ETC` trống ở 296/296 chuyến từ 08/2026 | **Không có** → bỏ, hoặc nhập tay |
| NS hiện tại của tàu | Số lần nâng ÷ giờ từ lần đầu tới lần cuối | Làm được, cần chốt cách tính giờ |
| Xe trong cảng quá 30 phút | 414 xe "chưa ra": 58 ≤30 phút, 3 từ 30 phút–2 giờ, 1 từ 2–24 giờ, **352 quá 24 giờ** (bản ghi không có giờ ra) | Làm được; phải giới hạn ≤24 giờ (luật cũ của dashboard) |
| Biển số, cont, block, thiết bị, tác nghiệp | 24 giờ: 72 lượt; biển số 62, cont 72, block 62, thiết bị 62, tác nghiệp 72 | Có. Tác nghiệp 7 ngày gần đây gần như chỉ `HBAI` (dữ liệu test) |
| Tồn bãi | 15.041 cont mở; ≤30 ngày 4.267, 31–90 ngày 1.765, 91–365 ngày 8.313, >1 năm 696 | Làm được, **cần ĐHKT xác nhận** hồ sơ >90 ngày có phải tồn thật |
| Tồn theo loại hàng (≤90 ngày) | GP 4.471, MT 1.313, DG 90, RF 81, ER 60, … | Có |
| Tồn theo hãng (≤90 ngày) | SIT 3.901, NOS 492, SKR 436, KMT 263, … | Có |
| Lấp đầy bãi | `BLOCK`: 90 block, Σ `CAPACITY` 34.530; `CAPACITY` = bay×row×tier (vd 28×6×5 = 840) → **ô 20'** | Làm được. Bãi lạnh: block có `RFPLUG_NO`; cần ĐHKT xác nhận cách chia bãi thường/lạnh/rỗng |

## Container – Định kỳ

| Thẻ | Số thật (30 ngày) | Kết luận |
|---|---|---|
| CY / Shipside | `TAU-BAI` 15.930, `TAU-XE` 7.272, `BAI-GHE/SL` 888, `SALAN-XE` 84 | Có. Cần chốt `BAI-GHE/SL`, `SALAN-XE` xếp vào nhóm nào |
| NS nhập / xuất tách | `QUAYJOB.StartDate` có ở 16.715/24.209 dòng (69%) | Làm được, cần chốt cách tính giờ |
| Sản lượng, theo hãng, NS BQ, TG qua cổng | Đã có trên dashboard | Có rồi |
| % kế hoạch, định mức, chuẩn 30 phút | — | Màn nhập tay (user chốt 21/12) |

## Ô tô

| Thẻ | Số thật | Kết luận |
|---|---|---|
| Tàu đang làm, tiến độ | ASTL cập 16/12, `ATD` trống: 744/744 xe đã làm | Làm được. Chưa thử được "tổng xe của tàu" khi tàu đang làm dở (chuyến gần nhất đã xong) |
| Sản lượng theo hãng xe (30 ngày) | HYUNDAI 920, MG 491, FORD 252, SUZUKI 47, … | Có |
| Tồn bãi ô tô | 808 xe mở: ≤30 ngày 744, 31–90 ngày 60, thiếu `DateIn` 4 | Có |
| Tồn theo hãng xe | MG 491, FORD 250, HYUNDAI 59, … | Có |
| Lấp đầy bãi ô tô | `RORO_BLOCK.CAPACITY` = 0 ở cả 6 block | Màn nhập tay (sức chứa 2.100) |
| NS xe/giờ | ASTL: 744 xe trong 12h14' | Làm được, cần chốt cách tính giờ |

## Cột cần chép thêm về DB local
- `QUAYJOB`: `DMethod_CD`, `StartDate`
- `CNTR_DETAILS`: `CARGO_TYPE`, `OprID`, block
- `GATE_MONITOR`: `TruckNo`, `CntrNo`, `CJMode_CD`, `cBlock`, `EQU_NO`
- `RORO_CARGO_DETAILS`: `Manufacturer`, `DateIn`, `DateOut`
- `VESSEL_SCHEDULE`: `ShipName` nếu có (hiện chỉ `ShipID`)
- Bảng mới: `BLOCK` (`BLOCK`, `CAPACITY`, `RFPLUG_NO`, `IS_VIRTUAL`)

## Cần ĐHKT chốt
1. Luật "tàu đang ở cầu" khi `ATD` trống lâu: có tác nghiệp trong bao nhiêu giờ gần nhất?
2. Hồ sơ cont mở quá 90 ngày (9.009 cont) có phải tồn thật?
3. Cách tính giờ cho NS nhập/xuất và NS hiện tại của tàu.
4. Nhóm của `BAI-GHE/SL`, `SALAN-XE` trong CY/Shipside; cách chia bãi thường/lạnh/rỗng.
