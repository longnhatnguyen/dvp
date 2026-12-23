# Nhập tay ETC, kế hoạch dỡ/xếp từng tàu, loại bãi theo khối (contract v1.27)

Lý do: TOS trống `VESSEL_SCHEDULE.ETC`, `DIS_QTY`, `LOAD_QTY`; `BLOCK` không có loại bãi. User duyệt nhập tay 21/12.
Ước lượng: ~12 file, ~600 dòng, thêm 2 bảng + contract → **Lớn**.

## Thiết kế

| Phần | Dữ liệu | Nhập ở đâu |
|---|---|---|
| A. Theo tàu | Bảng `port.OpsVesselPlans` (`ShipKey` PK, `Etc` datetime?, `DischargePlan` int?, `LoadPlan` int?, `UpdatedBy`, `UpdatedAt`) | Nút "Nhập" trên từng dòng bảng tàu ở màn Điều hành Hiện tại (container và ô tô), mở hộp thoại nhỏ. Chỉ hiện với quyền `data.targets` |
| B. Loại bãi | Bảng `port.OpsBlockTypes` (`Block` PK, `YardType` = `normal` \| `reefer` \| `dg`, `UpdatedBy`, `UpdatedAt`) | Mục mới trên màn "Kế hoạch và định mức": danh sách 35 khối thật (`IS_VIRTUAL = 0`), mỗi khối 1 ô chọn. Khối chưa chọn = bãi thường |

**Hiển thị**
- `LiveVesselDto.etc`, `dischargePlan`, `loadPlan` (đã có trong contract): lấy số nhập tay; không có thì null như nay. Có kế hoạch thì tính `total`, `remaining`, % như mẫu ĐHKT.
- RoRo: chỉ nhập ETC (kế hoạch xe đã lấy từ `RORO_CARGO_DETAILS`).
- `opc_now_occupancy`: thêm series theo loại bãi (thường / lạnh / nguy hiểm). Mỗi loại = TEU trong các khối loại đó ÷ Σ `CAPACITY` các khối đó. Khối cont lấy từ `CNTR_DETAILS` vị trí bãi hiện tại (cần xác nhận cột, xem rủi ro).

**API mới** (quyền `data.targets`, XSRF, ghi nhật ký `targets.update` cũ → mới)
- `PUT /api/targets/vessels/{shipKey}` `{ etc, dischargePlan, loadPlan }`; null = xoá. Validate: số 0–100.000, ETC trong khoảng giờ cập ± 30 ngày. 404 nếu `ShipKey` không có trong `VESSEL_SCHEDULE` local.
- `GET/PUT /api/targets/blocks` danh sách `{ block, capacity, yardType }`.
- Lưu xong → `TargetsChanged()` để màn Hiện tại tính lại ngay.

## Các bước
1. Contract v1.27: sửa 20.4 (nguồn ETC/kế hoạch, occupancy theo loại bãi), 20.5 (2 bảng, 3 endpoint), 20.7 test.
2. Backend (MODRIC): entity + migration Port, endpoint, đổi `LiveService`. Test: lưu/xoá, 400, 403, 404, nhật ký, live đổi sau khi lưu, occupancy theo loại.
3. Frontend (NEYMAR): hộp thoại nhập theo tàu, mục loại bãi trên màn kế hoạch, gauge theo loại bãi. Đủ loading/error/empty.
4. VAN_DIJK review (có chạm quyền `data.targets`).
5. `dotnet build`, `dotnet test`, `ng build` 0 warning; spec FE. Commit.

## Ngoài phạm vi
Sửa gom nhóm `CARGO_TYPE`, tên tàu, TEU tồn bãi… (danh sách việc riêng, chưa duyệt).

## Nếu plan này sai, khả năng cao nhất ở đâu?
Lấp đầy theo loại bãi cần biết mỗi cont đang nằm ở khối nào. Bản chép local có thể chưa có cột vị trí bãi của `CNTR_DETAILS` (hoặc tên cột khác); nếu thiếu phải thêm cột vào đồng bộ, phạm vi tăng. Thứ hai: kế hoạch theo tàu khóa theo `ShipKey`, nếu TOS tạo lại chuyến với key mới thì số nhập tay bị mất liên kết.
