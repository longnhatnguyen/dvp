# Context session 21/12/2026: module Vào ra (Gate) và thống kê trường dữ liệu dashboard Container, Ô tô

Đọc file này trước khi tiếp tục. Đọc kèm `CLAUDE.md` và `plans/261216-2007-auth-rbac/HANDOFF.md`.

## A. Toàn bộ việc đã làm (theo commit trên `main`)

| Commit | Nội dung |
|---|---|
| `1b99847` | Đồng bộ TOS: đọc theo trang 5.000 dòng (v1.17) |
| `b13f06f` | Gọi API bằng khoá bí mật `X-Api-Key` (v1.18) |
| `37473df` | Module Điều hành Container (`opc`) và Ô tô (`opr`): Hiện tại `/api/live/{tab}`, Định kỳ, kế hoạch và định mức nhập tay `/api/targets`, `port.OpsTargets` (v1.19) |
| `899de69`, `7126aae` | Modular monolith: `Modules/{Shared,Identity,Ingestion,Reporting,Operations,Gate}`. Module khác chỉ được gọi qua `Public/` |
| `6469f25` | Module Quản lý vào ra, trạng thái "Đang phát triển" (v1.20) |
| `a4a1fb6` | Gate: bảo vệ ghi lượt vào ra bằng CCCD, tra lịch sử, thống kê (v1.21) |
| `bf93484`, `b7104c0`, `fdb556a` | Gate: đọc ảnh CCCD (QR bằng zxing-wasm, OCR tiếng Việt bằng Tesseract.js), đọc được ảnh nhỏ, bỏ dòng tiêu đề "CỘNG HÒA…" |
| `ef57e53`, `2c8a845` | Gate: form ghi lượt gọn; Vào xanh, Ra đỏ |
| `39df87c` | Gate: tra cứu theo họ tên hoặc một phần số CCCD; Nam xanh, Nữ đỏ (v1.22) |
| `404db21` | Gate: thống kê chỉ còn Lượt vào, Lượt ra |
| `d69a034` | Gate: lọc lịch sử theo giới tính, Vào/Ra, chọn nhiều (v1.23) |
| `b865803` | Gate: lưu lượt xong thì lịch sử và thống kê tự tải lại |
| `d6925f5` | Gate: sửa lượt kèm lý do sửa; bảng thêm ngày sinh, giới tính (v1.24) |
| `7ed636c` | Gate: chỉ cho lưu khi có thay đổi; lưu xong tự đóng hộp thoại (dùng `closed.emit()` vì `busy` bị cũ trong zoneless) |
| `c0c98ea` | Gate: bấm vào lý do sửa thì xem đủ lịch sử các lần sửa. Bảng `gate.PassEdits`, `GET /api/gate/passes/{id}/edits`. JSON lưu bằng `UnsafeRelaxedJsonEscaping` để tiếng Việt không bị phình vượt 4000 ký tự (v1.25) |
| `80ade8e` | Auth: tài khoản chỉ có quyền vào ra thì không thấy Tổng quan và Yêu thích. Sửa `AccessScope`; đã qua review VAN_DIJK (v1.26) |
| `3446fb8` | Gate mobile: lịch sử hiện dạng thẻ, file `gate-lookup.scss` riêng (chỉ chạy `ng build`, chưa xem trên trình duyệt) |

**Module Gate (vào ra)**
- Schema `gate`, `GateDbContext`, bảng `Passes` và `PassEdits`.
- Quyền: `gate.scan` (ghi lượt), `gate.gt_history.view` (lịch sử, sửa), `gate.gt_stats.view` (thống kê).
- Tài khoản bảo vệ: `baove`. CR7 không có mật khẩu đang dùng của tài khoản này.
- Ảnh CCCD thật của user không được đưa vào repo. Không lưu địa chỉ.
- Style mỗi component giới hạn 4 kB (`gate.scss` đã sát ngưỡng), style mới tách ra file riêng.

**Kiểm tra lần cuối**
- `dotnet test`: 431/431 xanh.
- `dotnet build` và `ng build`: 0 warning.
- Spec `gate-rules`: 17/17.

## B. Đang làm gì

User đang **thống kê thông tin hiển thị lấy từ trường dữ liệu nào**, để gửi anh em review. Việc này chỉ làm tài liệu, **chưa code gì**.

- Nguồn yêu cầu là trang mẫu `backend/Dashboard Báo Cáo Số Liệu - Trung Tâm ĐHKT – Google Sites.html`, nội dung thật nằm trong `_files/saved_resource.html`. Không commit file này.
- Chỉ bám vào các chỉ số khách yêu cầu. User không muốn phần quy trình nghiệp vụ hay câu hỏi lan man.

## File kết quả (chưa commit)

| File | Nội dung |
|---|---|
| `plans/reports/dashboard-container-roro-thong-tin-va-truong-du-lieu-261221.md` | Mục 1–4: Container và Ô tô, mỗi mục chia Hiện tại / Định kỳ, bảng "thông tin cần hiển thị → trường DB". Mục 5: từng bảng TOS dùng làm gì, cột nào dùng để làm gì, các bảng nối nhau thế nào |
| `plans/reports/dashboard-container-roro-thong-tin-va-truong-du-lieu-261221.xlsx` | Chỉ chứa **mục 5** (user yêu cầu giữ đúng 1 sheet). Tạo bằng script PowerShell + Excel COM ở scratchpad (đã mất khi đổi session). Đọc file .md bằng UTF-8 |
| `plans/261221-1500-nhap-tay-tau-va-bai/plan.md` | Plan nhập tay ETC, kế hoạch dỡ/xếp theo tàu, loại bãi theo khối. User nói **chưa làm** |

## Đã kiểm trên TOS RTC_TEST (chỉ đọc, 21/12)

User xác nhận DB test giống live: cột nào trống ở test thì ở live cũng trống.

| Bảng | Kết quả |
|---|---|
| `QUAYJOB` | 1,93 triệu dòng. ShipKey, Job_Type_RF, ISO_SZTP, OprID không trống; Fdate và DMethod_CD trống 0,3%. Job_Type_RF: DS, LD, SS, SD, SL. DMethod_CD: TAU-BAI, TAU-XE, BAI-XE, BAI-BAI… |
| `RORO_QUAYJOB` | 34.751 dòng, chỉ có DS và LD, Job_Status A hoặc C |
| `RORO_CARGO_DETAILS` | 34.619 dòng. CargoClass có 2 giá trị: 1 (32.861 dòng) và 3 (1.758 dòng). Manufacturer trống 0,5% |
| `GATE_MONITOR` | 1,2 triệu dòng. TimeIn, TimeOut gần như đủ. TruckNo trống 5%, cBlock trống 5%, cRow và cTier trống 17% |
| `CNTR_DETAILS` | 2,78 triệu dòng, 15.103 cont đang tồn. ISO_SZTP, OprID, CARGO_TYPE gần như đủ. Bản chép local có cột `cBlock` |
| `CARGO_TYPE` (danh mục) | Code và Description, ví dụ DR = Reefer & DG, ER = Empty Reefer. Code dashboard hiện gom: RF → lạnh; MT → rỗng; DG, OH, OT, OW → nguy hiểm, quá khổ; **mọi mã khác → hàng thường**. Vì vậy ER, DR, AK, W2 (126 cont) đang bị tính sai thành hàng thường |
| `BLOCK` | 35 khối thật (`IS_VIRTUAL = 0`), tổng CAPACITY 19.968. **Không có cột loại bãi**; `RFPLUG_NO` bằng 0 hoặc NULL |
| `VESSEL_SCHEDULE` | 8.770 dòng. **ETC** từ 2022 chỉ 11 chuyến có giá trị. **DIS_QTY, LOAD_QTY**: 8.765 dòng bằng 0 hoặc NULL. ETD bị ghi đè bằng giờ rời thật (888 trên 1.078 chuyến lệch ATD không quá 5 phút). **STATUS**: `D` = đã rời; 30 chuyến từ 2026 có ATD trống và STATUS `W` hoặc `B`. Đây là chuyến chưa ai đóng trên TOS, DB không có cột nào cho biết các chuyến này đã rời |
| `VESSELS` | ShipName khớp 568 trên 584 ShipID |

## Đã chốt với user

- ETC, kế hoạch dỡ/xếp theo tàu, lấp đầy theo loại bãi → **nhập tay**. Chưa làm.
  - **Cập nhật 21/12 (phân tích QUAYJOB):** kế hoạch **dỡ** lấy được từ TOS (mọi dòng `DS` của chuyến, mọi Job_Status), không cần nhập tay. Kế hoạch xếp vẫn nhập tay. Chi tiết: báo cáo mục 5.1 và memory `tos-quayjob-facts`.
  - Sức chứa bãi ô tô = `RORO_BLOCK.MXBAY × MXROW` từng khối (user xác nhận 21/12), không nhập tay.
- Tàu đang ở cầu = `STATUS <> 'D'` + ATD trống + có tác nghiệp trong 48 giờ (CR7 đề xuất, user không phản đối, chưa làm).

## Còn mở

- ~~Mã kép DR~~ → **đã chốt 21/12: DR (lạnh + nguy hiểm) là một loại hàng riêng.** Loại hàng dùng để phân chỗ để, tính cước, xếp/dỡ tàu. Danh mục đủ 22 mã đã ghi vào báo cáo mục 5.3; mỗi mã là một loại riêng. Còn mở: OT có cont nhưng không có trong danh mục; khách chỉ vẽ 4 nhóm.
- **Hỏi khách:**
  1. "CY/Shipside: Hàng xuất SITC" là lọc riêng hay chỉ là ví dụ?
  2. Năng suất ô tô tính riêng chiều nhập hay tính chung?
  3. Nhóm hãng để tính tỷ trọng TEU gộp như thế nào?
  4. Tiêu chí "điểm nghẽn > 45 phút" là gì?
- **Việc code khi user cho làm:**
  1. Gom nhóm hàng theo bảng `CARGO_TYPE`.
  2. Hiện tên tàu từ `VESSELS`.
  3. Tính tồn bãi theo TEU: tồn quá 90 ngày và tồn theo hãng.
  4. Tách nhóm nguy hiểm và nhóm quá khổ.
  5. Đổi luật xác định tàu đang ở cầu (luật ở mục "Đã chốt").
  6. Làm phần nhập tay theo plan.

## Cách đọc TOS (user đã cho phép, chỉ đọc)

Chuỗi kết nối lấy từ `dotnet user-secrets list --project backend/DvpDashboard.Api`, key `ConnectionStrings:Tos`. Không in chuỗi này ra.
- Script python tạm đặt trong scratchpad: tách lấy server, db, user; truyền mật khẩu qua biến môi trường `SQLCMDPASSWORD`; chạy `sqlcmd -C -W -f 65001`.
- Đầu mỗi lệnh thêm `SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED`. Chỉ chạy SELECT.
- Trong python gọi `sys.stdout.reconfigure(encoding='utf-8')`, nếu không in tiếng Việt sẽ lỗi.
- Xoá script sau khi dùng.

## Trạng thái code

- `main` ở commit `3446fb8`, sạch. Các thay đổi chưa commit chỉ là file báo cáo, xem `git status`.
- Backend :5051 và `ng serve` :4200 có thể vẫn đang chạy từ session cũ.
