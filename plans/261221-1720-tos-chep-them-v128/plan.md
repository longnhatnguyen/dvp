# Chép thêm cột và bảng TOS cho Điều hành Container và Ô tô (contract v1.28)

User chốt ngày 21/12: chép vào bản chép thô `tos.*` những cột và bảng còn thiếu cho các quy tắc mới (tồn bãi theo `CMStatus`, năng suất theo Fdate, Local Size, cẩu, kế hoạch ô tô). **Chỉ chép về.** Không đổi câu tính số trên dashboard: việc đó chờ anh em trả lời 4 câu (tồn S+Z hay cách tính rộng, loại bãi, kế hoạch xuất, Local Size).

## Phạm vi (theo khuôn v1.19, mục 20.1)
| Bảng `tos.*` | Thêm | Cách chép |
|---|---|---|
| `QUAYJOB` | `CntrNo`, `CARGO_TYPE`, `cMaLoaiPT1`, `DMethod_OUT_CD` | Như cũ. Chép lại lịch sử 1 lần |
| `CNTR_DETAILS` | `CMStatus`, `LocalSZPT`, `CJMode_CD` | Như cũ, kể cả ảnh chụp dòng `DateOut IS NULL`. Chép lại lịch sử 1 lần |
| `RORO_CARGO_DETAILS` | `CMStatus`, `cBlock` | Danh mục: tự chép lại khi cột khác |
| `VESSELS` (bảng mới) | `ShipID`, `ShipName`, `VESSEL_TYPE`, `IsROROVessel`, `update_time` | Danh mục, chép cả bảng |
| `RORO_BLOCK` (bảng mới) | khoá, tên khối, `MXBAY`, `MXROW`, `update_time` | Danh mục |
| `RORO_MNF_LD` (bảng mới) | `rowguid`, `ShipKey`, `CargoClass`, `Manufacturer`, `VINNo`, `update_time` | Danh mục (1.753 dòng trên RTC_TEST) |
| `CARGO_TYPE` (bảng mới) | mã, diễn giải | Danh mục |
| `EQUIPMENTS` (bảng mới) | `EQU_NO`, loại thiết bị, tên | Danh mục |

Tên cột của 4 bảng mới: MODRIC kiểm `INFORMATION_SCHEMA` trên RTC_TEST trước khi viết code (chỉ SELECT). `MNF_LD` của container: chưa chép, chờ kiểm có đúng là kế hoạch xếp không.

## Các bước
| Phase | Việc | Người làm |
|---|---|---|
| 1 | Contract v1.28: thêm mục 20.1b (bảng trên), không đổi endpoint, DTO, quyền | CR7 |
| 2 | `TosRawTables`, `TosRawModel`, migration Port `TosRawMoreV128`: thêm cột nullable, 5 bảng mới, đặt dấu chép lại cho `QUAYJOB` và `CNTR_DETAILS` như `OpsDhktV119`. Test: khớp danh mục với EF, migration chạy lại không lỗi, Down | MODRIC |
| 3 | Chạy migration trên DB dev (khởi động lại backend), chạy đồng bộ 1 lần, đối chiếu số dòng `tos.*` với RTC_TEST | CR7 |
| 4 | `dotnet build` 0 warning, `dotnet test` xanh; VAN_DIJK review | CR7 / VAN_DIJK |

Ước lượng: khoảng 6–8 file, 400–600 dòng (có migration sinh tự động) → Lớn.

## Cần user duyệt
- Kế hoạch này.
- Chạy migration `TosRawMoreV128` trên DB dev. Lần đồng bộ sau sẽ chép lại lịch sử `QUAYJOB` và `CNTR_DETAILS` (khoảng 2,8 triệu dòng `CNTR_DETAILS`): tốn thời gian, file log DB tăng, TOS bị đọc nhiều hơn một lần.

## Nếu plan này sai, khả năng cao nhất ở đâu?
- **Chép lại lịch sử:** lần chép lại toàn bộ có thể kéo dài và chặn đồng bộ thường. Đã có cơ chế đọc trang 5.000 dòng (v1.17), nhưng chưa đo thời gian với số cột mới.
- **Container Docker** dùng chung DB: phải build lại image cùng lúc, nếu không bản cũ trong Docker khởi động sẽ thấy migration lạ.
