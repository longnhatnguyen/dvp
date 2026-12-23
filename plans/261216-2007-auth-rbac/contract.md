# Contract: đăng nhập, phân quyền, dashboard theo quyền (v1.30)

CR7 là chủ contract. MODRIC (backend) và NEYMAR (frontend) làm đúng contract này. Thấy sai hoặc thiếu thì báo CR7, không tự đổi.

**v1.30 (23/12/2026, user duyệt bản nháp): gọn giao diện, chỉ đổi FE.** Không đổi endpoint, DTO, quyền.

v1.30, câu chữ sau nút ⓘ: viết bằng lời thường (không mã TOS, không ký hiệu công thức), mỗi khối chỉ một đoạn (có lời giải thích thì không hiện thêm `formula`). `ReportDto.note` chỉ còn dùng để báo lý do thiếu số; `formula` của KPI được viết lại, đổi chữ không đổi cách tính.

v1.30, menu: Sản lượng và Hiệu suất khai thác là menu con thụt vào dưới Tổng quan (theo quyền `throughput`, `operations`); đường dẫn giữ nguyên. Trên màn ≤900px, khi đang ở Tổng quan, Sản lượng hoặc Hiệu suất khai thác, hai mục này thành một hàng ngay trên thanh đáy (bỏ dãy tab trong trang).

v1.30, hình in mờ: mọi thẻ báo cáo có biểu đồ (không chỉ màn Hiện tại) có hình cảng mờ ở góc trên bên phải; hai menu con có icon. Màn Yêu thích cũng có nền cảng và hình ở ô thông báo trống. Chữ trong app và biểu đồ dùng một phông Inter (riêng mật khẩu tạm giữ phông đơn cách để không nhầm ký tự). Khối tàu và bảng xe cũng có hình mờ và biểu tượng; mỗi ô chỉ tiêu có một biểu tượng riêng; trên một màn không có hai thẻ trùng hình.

v1.30, sau review: ô "Kiểu kỳ" ở Định kỳ hiện đúng kỳ đang xem kể cả khi là Ngày, lũy kế, Tuỳ chọn (mang sang từ màn khác), chọn được về 4 kiểu của màn; `ReportDto.note` (lý do thiếu số) luôn hiện trên thẻ; bảng xe ghi mốc "quá N phút" khi có chuẩn thời gian; câu mở đầu màn Hiện tại nói "tàu làm hàng" vì danh sách chỉ gồm tàu đã có tác nghiệp. Menu tạm ẩn thêm Quản lý vào ra, Tài chính (user chốt 23/12), route vẫn còn.
- Thẻ báo cáo gom thao tác vào một menu "⋯": Xem bảng số liệu/biểu đồ, Phóng to, Cách tính, Thêm/Bỏ Yêu thích, Tải file Excel, In / PDF. Điều kiện hiện từng mục giữ như cũ (Excel và In/PDF chỉ khi `actions` có `export`). Thẻ đã yêu thích có ngôi sao cạnh tiêu đề. Bản phóng to giữ nút như cũ.
- Ô KPI bỏ viền màu bên trái và huy hiệu % so cùng kỳ (số chênh đã có ở dòng so sánh). Huy hiệu trạng thái theo ngưỡng/định mức giữ nguyên.
- Tổng quan, màn từ 1200px, khi ô đầu là `teu` và có từ 3 ô: ô sản lượng cao 2 hàng, các ô còn lại nhỏ (ẩn sparkline).
- Câu đầu Tổng quan viết thành câu thường: số kỳ này so kỳ so sánh; thêm một câu về thời gian tàu ở cảng hoặc năng suất giải phóng tàu khi xấu đi từ 10%.
- Màn Điều hành (mục 20): thêm câu tóm tắt đầu màn (Hiện tại: số tàu ở cầu, tàu chậm định mức, mức lấp đầy bãi; Định kỳ: mức hoàn thành kế hoạch, chưa có kế hoạch thì so kỳ). Định kỳ dùng bố cục ô lớn như Tổng quan. Bỏ huy hiệu Đạt/Chậm trên thẻ tàu và ô KPI, bỏ nền đỏ của thẻ tàu chậm: đạt hay chậm đọc ở dòng "Thấp/Cao hơn định mức". Nút Excel, In/PDF của khối tàu và bảng xe gom vào "⋯". Mã cầu `BERTHn` hiện "Cầu n".
- Nhãn chế độ đổi thành "Hiện tại (Ngày)" (user 23/12).
- (user 23/12) Mọi khối số liệu có nút ⓘ: ô chỉ tiêu (cả ô liên kết ở Tổng quan), thẻ báo cáo, khối tàu, bảng xe. Lời giải thích của khối ở `frontend/src/app/core/report-help.ts`.
- (user 23/12) Ghi chú của thẻ báo cáo không hiện sẵn: mở bằng nút ⓘ cạnh tiêu đề, cùng "Cách tính" (bỏ mục này trong menu "⋯"). Thẻ rỗng vẫn hiện ghi chú. Thẻ so sánh: phụ đề chỉ còn đơn vị.
- (user 23/12) Kind `donut` tối đa 4 phần vẽ vành khuyên (CY/Shipside), nhiều hơn vẫn là thanh xếp hạng. Tổng quan thêm hàng `tp_calendar` (lịch nhiệt; kỳ trên 45 ngày nằm ngang) và `opc_pd_cy`, đứng trên biểu đồ cột (user 23/12), lấy từ `GET /api/dashboard/throughput` và `/opc_period` theo cùng kỳ; chỉ gọi tab mở được, quyền báo cáo do server lọc như cũ.
- Trang đăng nhập (cùng đổi mật khẩu, bảo trì) có nền cảng mờ ở đáy; hình ở khung tóm tắt cũng làm mờ (user 23/12).
- Màn Hiện tại: các thẻ so sánh, lấp đầy bãi, tồn bãi có hình minh hoạ mờ theo nội dung ở góc trên bên phải thẻ (`public/nen`, user 23/12); TV và bản in không có.
- Bảng xe trong cảng (user 23/12): ô lọc "Thời gian" (Tất cả, Đến 2 giờ, 2 – 24 giờ, Từ 1 ngày) cạnh ô "Tác nghiệp" thay hàng nút lọc; bỏ cột STT, chấm màu; mã tác nghiệp kèm tên; biển số, số container có dấu tách (chỉ trên màn, file Excel giữ nguyên).
- Khối "Các tàu đang khai thác tại cầu" có 1–2 tàu thì khung chỉ rộng nửa hàng (từ 1101px, không áp cho TV); từ 3 tàu giữ cả hàng (user 23/12).
- Bộ chọn Hiện tại/Định kỳ và kỳ của màn Điều hành nằm trong thanh trên cùng như Tổng quan; bỏ 2 tab module (đã có ở menu trái); tên màn là "Container", "RoRo" như menu. Thay mục 20.6 ở phần thanh điều khiển.
- Hình nền cảng (tàu, cẩu, cont) tự vẽ ở `public/nen`: đáy thanh bên (mọi màn), bên phải câu đầu Tổng quan, cuối trang Tổng quan, Container và RoRo. Không in; ẩn khi màn hẹp hoặc thấp.

**v1.29 (22/12/2026, user chốt): cont/xe "trong bãi" (tồn bãi hiện tại, mục 20) = `CMStatus` là `S` (Stacking) hoặc `Z` (Remarshalling, đảo chuyển trong bãi) **và** có `DateIn`, chưa có `DateOut`.** Áp cho KPI `now_yard_units`, `now_occupancy`, `now_stock_type`, `now_stock_line`, `now_stock_maker`. `now_stock_type`: mỗi mã `CARGO_TYPE` là 1 loại theo danh mục TOS, bỏ 4 nhóm gộp. Sức chứa bãi ô tô = Σ `RORO_BLOCK.MXBAY × MXROW` (cột `CAPACITY` của TOS đang là 0), bỏ khoá nhập tay `roro_yard_capacity` khỏi 20.5: `GET /api/targets` không còn trả, `PUT` gửi khoá này → 400. Số theo kỳ (`roro_yard_avg`, lưu bãi) không đổi vì `CMStatus` chỉ là trạng thái hiện tại. Không đổi endpoint, quyền.

**v1.28 (21/12/2026, plan `plans/261221-1720-tos-chep-them-v128`): chép thô thêm cột và bảng TOS cho Điều hành Container và Ô tô (mục 20.1b).** Không đổi endpoint, DTO, quyền, số trên màn.

**v1.27 (21/12/2026, plan `plans/261221-1617-gate-cmnd`): vào ra nhận cả CMND; lưu loại giấy `docType` (`CCCD`/`CMND`) theo từng lượt; CMND 9 hoặc 12 số; không gửi `docType` = `CCCD` (mục 22.1, 22.4, 22.6).** Chỉ thêm: client cũ không gửi `docType` chạy như cũ.

**v1.26 (21/12/2026): màn `gate` (mọi mã `gate.*`) không mở `overview`; tài khoản chỉ có quyền gate thì `tabs` = `["gate"]`, không Tổng quan, không Yêu thích (mục 4.2).**

**v1.25 (21/12/2026): lịch sử sửa từng lượt: bảng `gate.PassEdits`, `GET /api/gate/passes/{id}/edits` (mục 22.1, 22.4).**

**v1.24 (21/12/2026): sửa lượt vào ra `PUT /api/gate/passes/{id}` có lý do bắt buộc; `PassDto` thêm `editReason`, `editedBy`, `editedAt` (mục 22.1, 22.4).**

**v1.21 (21/12/2026, plan `plans/261221-1800-gate-cccd`): module Quản lý vào ra thành module thật: bảo vệ ghi lượt người vào/ra cửa bằng CCCD, tra lịch sử, thống kê (mục 22).** Thay 3 nút `gate.*` của v1.20 bằng `gate.gt_history`, `gate.gt_stats`, thêm mã thao tác `gate.scan`; thêm schema `gate`, 4 endpoint `/api/gate/*`. Độc lập TOS và biển số xe. Endpoint cũ không đổi.

**v1.20 (21/12/2026): module Quản lý vào ra (`gate`), trạng thái "Đang phát triển": có mã quyền và màn, chưa có số liệu (mục 21).** Chỉ thêm: module, màn, mã quyền, migration Auth. Endpoint cũ không đổi.

**v1.19 (21/12/2026, plan `plans/261221-1500-dhkt-dieu-hanh`): 2 module Điều hành Container (`opc`) và Điều hành Ô tô (`opr`) theo bố cục Trung tâm ĐHKT, chế độ Hiện tại và Định kỳ; kế hoạch và định mức nhập tay; chép thô thêm cột và bảng `BLOCK` (mục 20).** Chỉ thêm: module, màn, mã quyền, endpoint cũ không đổi.

**v1.18 (21/12/2026, plan `plans/261221-1000-api-key-khan-cap`): gọi API bằng khoá bí mật `X-Api-Key`, không cần đăng nhập (mục 19).** Chỉ thêm: request không có header này chạy y như cũ. Thêm mã lỗi 401 `api_key_invalid`.

**v1.17 (21/12/2026): đọc TOS theo trang 5.000 dòng (mục 12.1 "Cách chép").** Không đổi endpoint, DTO, quyền hay số trên màn. Mỗi lần đọc một bảng TOS tách thành nhiều câu, mỗi câu tối đa 5.000 dòng theo thứ tự khoá, nghỉ ngắn giữa 2 trang. Ghi vào bản chép vẫn trong 1 transaction như cũ.

**v1.16 (18/12/2026, plan `plans/261218-0845-quan-tri-dang-nhap-nguoi-dung`): quản trị bổ sung theo Function List mục 1–2 (mục 18).** Chỉ thêm, trừ 2 điểm ⚠:
- Cài đặt bảo mật (hết phiên, khoá tạm) lưu DB: `GET/PUT /api/admin/settings` (18.1).
- Lịch sử đăng nhập: `GET /api/admin/login-history`, `GET /api/me/login-history`; nhật ký thêm User-Agent (18.2).
- ⚠ Phòng ban thành danh mục sửa được (thêm, đổi tên, ngừng dùng; không xoá): `GET /api/admin/departments` thêm trường `active`, `userCount` và trả cả phòng ngừng dùng (18.3).
- Chức vụ (không mang quyền), tài khoản thêm `positionCode` (18.4).
- Nhóm người dùng; quyền hiệu lực = vai trò gán thẳng + vai trò qua nhóm; nhóm không được mang quyền `admin:*` (18.5).
- ⚠ Mã quyền mới `admin:settings`, `admin:org`, `admin:groups`; bất biến tiền tố `admin:` thành 6 mã (18.6). Quên mật khẩu: hoãn.

**v1.15 (18/12/2026, plan `plans/261218-0835-pdf-in-bo-loc-yeu-thich`): In/PDF, bộ lọc đã lưu, báo cáo yêu thích (Function List mục 4).** Chỉ thêm:
- `GET/POST /api/me/filters`, `PUT/DELETE /api/me/filters/{id}`; `GET/PUT /api/me/favorites` (mục 17). Lưu theo tài khoản trong DB auth.
- Route `/yeu-thich` (mục 10, 17.3).
- In/PDF dùng in của trình duyệt, không có endpoint (mục 17.4). Thao tác `.export` đổi tên hiển thị "Xuất Excel/PDF" (mục 4.3), mã giữ nguyên.
- Luật mật khẩu mới: ≥ 6 ký tự, có chữ hoa và ký tự đặc biệt (mục 5).
- Mục Hàng rời ẩn khỏi menu với mọi người; `/hang-roi` chuyển về trang đầu (mục 10). Hiện lại khi có mã `bulk.*` (phase 5).

**v1.14 (18/12/2026, plan `plans/261218-0815-dong-bo-du-lieu-tho`): chép dòng thô TOS về DB dashboard, tính số ở DB dashboard.** Không đổi endpoint, DTO, quyền hay số trên màn. Đổi cách đồng bộ (mục 12.1, 12.2):
- Câu đọc TOS chỉ còn `SELECT` cột thô, lọc theo ngày nghiệp vụ hoặc `update_time`. Không `GROUP BY`, `SUM`, `COUNT`, `CASE`, `JOIN`, không lọc `Job_Status` trên TOS. Chỉ 6 bảng phục vụ Container và RoRo, chỉ các cột cần cho số liệu, chép vào schema `tos` của DB dashboard (giữ tên bảng, tên cột gốc).
- Mỗi lần chạy 2 bước, rồi tính lại số tổng hợp ở DB dashboard (mục 12.1 "Cách chép").
- Thôi đồng bộ `INV_VAT`, `PR_TIMEKEEPING_DATA` (Tài chính, Nhân sự đang "Đang phát triển"): `revenueRows`, `staffRows` luôn `0`. Số doanh thu, lao động đã đồng bộ trước đó giữ nguyên, đồng bộ không xoá.
- `POST /api/sync/tos` với `from` trước `2024-12-01`: 400 `validation`, `errors.from` "Dữ liệu chỉ đồng bộ từ 01/12/2024." (thay mốc `2015-01-01`); chỉ gửi `to` mà `to` trước `2024-12-01` thì báo ở `errors.to`, cùng câu. Bản chép thô là gương của TOS, đủ và liền mạch từ 01/12/2024; FE đổi ngày nhỏ nhất của ô "Từ ngày" cho khớp.
- Không đồng bộ được ngày trước 12/2024, nên so cùng kỳ (`yoy`) của mọi kỳ trong năm 2025 không có số so sánh: kỳ năm 2024 không có số đủ (cả 12/2024 cũng không, vì tháng 12/2024 cần cả tháng 11/2024, mục 8 "Độ phủ"). Trừ khi DB còn số đã đồng bộ trước v1.14 của các ngày đó.
- Hết hạn chế đã biết của v1.13: chuyến làm hàng xong trước khoảng lấy lại mà TOS nhập ATD muộn thì vẫn được tính lại kỳ ghi nhận (dòng `VESSEL_SCHEDULE` đổi là chuyến được tính lại).
- Giới hạn đã biết: (1) TOS không có chỉ mục theo ngày hay `update_time`, nên mỗi lần chạy quét cả 4 bảng tác nghiệp (đo 18/12: tổng dưới 5 giây). (2) Dòng ngoài khoảng lấy lại mà TOS sửa không đổi `update_time` (script sửa hàng loạt, job nội bộ), hoặc TOS xoá hẳn, thì chỉ được bắt khi một lần chạy sau có khoảng chứa ngày của dòng đó.

**v1.13 (18/12/2026): chọn số ngày lấy lại khi đồng bộ.** Chỉ thêm:
- `SyncScheduleRequest`, `SyncScheduleDto` thêm `lookbackDays` (mục 12.5): `null` = từ đầu tháng trước (như cũ, mặc định), hoặc số ngày ∈ {1, 3, 7, 15, 30, 45, 60, 90}.
- Khoảng mặc định của `POST /api/sync/tos` khi thiếu `from` theo `lookbackDays` (mục 12.1). Áp cho cả lần bấm tay không gửi `from` và lần chạy tự động.
- Nhật ký `sync.schedule` ghi thêm cách lấy lại, ví dụ "Bật, mỗi 1 giờ, lấy lại 7 ngày".
- Hạn chế đã biết (review 18/12) về chuyến có ATD nhập muộn: đã khắc phục ở v1.14.

**v1.12 (17/12/2026): tên đăng nhập `auto` dành cho lần đồng bộ tự động.** Tạo tài khoản tên `auto` (không phân biệt hoa thường, tính sau khi trim) trả 400 `validation`, `errors.userName`: "Tên đăng nhập 'auto' dành cho đồng bộ tự động." (mục 6). Lý do: tài khoản thật tên `auto` có quyền `data.sync` sẽ giả được lần chạy theo lịch trong lịch sử và nhật ký.

**v1.11 (17/12/2026, plan `plans/261217-1600-dong-bo-tu-dong`): đồng bộ TOS tự động, cứ N giờ một lần.** Chỉ thêm:
- Bỏ câu "chỉ chạy khi người có quyền bấm" (mục 12). Bấm tay giữ nguyên.
- `GET`, `PUT /api/sync/schedule`, `SyncScheduleDto` (mục 12.5). Nhật ký `sync.schedule` (mục 7).
- Lần chạy tự động: `SyncRunDto.requestedBy = "auto"`, nhật ký `sync.tos` với `userName = "auto"`, `ip = null`. FE hiện "Tự động".

**v1.10 (17/12/2026, brainstorm `plans/reports/brainstorm-261217-bo-chi-so-bld.md`: không có data thì bỏ, không tự đặt số).** Không đổi dạng dữ liệu, chỉ đổi giá trị:
- Bỏ ngưỡng tự đặt của `empty_ratio` (25%) và `berth_occupancy` (70%): chưa ai duyệt. Mọi KPI trả `target = null`, `targetSource = null`, `targetLabel = null`, `status = "none"`.
- `alerts` luôn `[]` ở mọi màn (cảnh báo chỉ có loại vượt ngưỡng cố định). Giữ trường để FE cũ không vỡ. FE bỏ khối "Cần chú ý" và vế "vượt ngưỡng" của câu kết luận.
- Có ngưỡng chính thức (phòng Khai thác duyệt) thì thêm lại bằng bản contract mới.

**v1.9 (17/12/2026, phase 3 plan 261217-1500: phân quyền 3 cấp module → báo cáo → thao tác, bám Function List mục 3).** Có thay đổi phá vỡ (⚠):
- ⚠ Danh mục quyền mới dạng cây cố định (mục 4). Mã `<module>.<báo cáo>.<thao tác>`; module `container`, `roro`, `finance`, `hr`. Thao tác `view`, `export`. Mỗi màn có thêm 1 nút "Chỉ tiêu và cảnh báo" (`*_summary`) cho ô KPI và cảnh báo. Phạm vi Nhân sự `hr.scope.all` / `hr.scope.own`. Đồng bộ là **một** quyền `data.sync`. `admin:*` giữ nguyên.
- ⚠ Bỏ `tab:throughput`, `tab:operations`, `tab:finance`, `tab:workforce:all`, `tab:workforce:own`, `data:sync`. Migration `Rbac3Level` chuyển mọi vai trò sang mã mới, không thừa không thiếu quyền (mục 4.4). Gửi mã cũ lên API vai trò: 400.
- ⚠ `GET /api/admin/permissions` trả cây thay cho danh sách phẳng (mục 6). FE bỏ danh mục quyền chép tay (`admin.models.ts` `PERM`, `PERMISSIONS`), lấy cây từ API.
- Dashboard chỉ trả báo cáo, KPI, cảnh báo người xem được phép, ở mọi màn kể cả Tổng quan (mục 8). `ReportDto.actions` cho biết hiện nút tải Excel hay không.
- `MeDto` thêm `permissions`, `modules`. Giữ `tabs`, `workforceScope`, `admin`; `canSyncData` giữ tới v2.0 (mục 5).
- RoRo có quyền riêng, hết "tạm đi theo `tab:throughput`" của v1.7. Hàng rời chưa có mã quyền (chưa có báo cáo). "Xem chi tiết" chưa có mã (chưa có drill-down). Cả hai hiện trên cây ở dạng "Đang phát triển".
- "Xuất Excel" hiện chỉ ẩn nút, chưa chặn ở server (mục 4.3); chặn thật khi có endpoint xuất ở phase 4.
- Mục 10 sửa cho khớp route thật của FE (`/container/san-luong`, `/container/khai-thac`, `/roro`, `/hang-roi`; đường dẫn cũ chuyển hướng). Mục 16 mới: test bắt buộc của phân quyền.

**v1.8 (17/12/2026, bám Function List "Lũy kế từ đầu tháng, đầu quý, đầu năm").** Chỉ thêm:
- Kiểu kỳ `mtd` (lũy kế từ đầu tháng) và `qtd` (lũy kế từ đầu quý), tham số `date`, cách làm như `ytd` (mục 15.1–15.5). Khác `ytd`: có `compare=prev`.
- `MetaDto.periodTypes` thêm `"mtd"`, `"qtd"` (giữa `"year"` và `"ytd"`). FE đổi chữ "Lũy kế" của `ytd` thành "Lũy kế năm".
- `period.label` của `ytd` đổi thành "Lũy kế năm 01/01–15/12/2026" cho khớp.

**v1.7 (17/12/2026, bám Function List: module Container, RoRo; kỳ ngày/tuần/tuỳ chọn/lũy kế; so kỳ trước).** Chỉ thêm, trừ 3 điểm FE phải sửa (đánh dấu ⚠):
- Màn mới `roro` (module RoRo): `GET /api/dashboard/roro`, cùng dạng `DashboardDto`. KPI `roro_units`, `roro_tonnes`, `roro_calls`, `roro_units_per_call`; báo cáo `rr_units`, `rr_tonnes`, `rr_calls`, `rr_mix`, `rr_operators` (mục 8, 12.2). Quyền: tạm dùng `tab:throughput`; phân quyền 3 cấp module → báo cáo → thao tác làm ở phase 3. `me.tabs` thêm `"roro"` ngay sau `"throughput"` (mục 4).
- Module Container = màn `throughput` + `operations` (giữ endpoint). ⚠ `tp_roro_units`, `tp_roro_tonnes` bỏ khỏi `throughput`, thay bằng báo cáo của màn `roro`.
- ⚠ Tổng quan chỉ còn Container và RoRo: KPI `teu`, `vessel_calls`, `bph`, `port_stay`, `roro_units`, `roro_tonnes`; báo cáo `ov_teu`, `ov_roro_units` (mới). Bỏ `revenue`, `teu_per_worker` khỏi Tổng quan (vẫn có ở màn Tài chính, Nhân sự; hai màn này FE để "Đang phát triển", endpoint giữ nguyên).
- Kỳ báo cáo thêm `day`, `week` (tuần ISO, thứ 2 – chủ nhật), `ytd` (lũy kế từ 01/01), `custom` (`from`–`to`, tối đa 366 ngày). `realtime`, `shift` (theo ca): 400 "Đang phát triển". Tham số mới `date`, `from`, `to` (mục 15).
- So sánh: `compare=prev` (kỳ trước liền kề) bên cạnh `yoy`; `plan` vẫn xử lý như `yoy` (chưa có kế hoạch, FE ghi "So kế hoạch: Đang phát triển"). `DashboardDto` thêm `compareStart`, `compareEnd`, `axis`; `PeriodDto` thêm `basis`; `MetaDto` thêm `periodTypes`, `compareModes`, `maxCustomDays` (mục 15).
- Cách gom số: kỳ tháng/quý/năm/lũy kế theo kỳ ghi nhận của chuyến; kỳ ngày/tuần/tuỳ chọn theo ngày tác nghiệp. Khoảng dừng giữa tháng (kỳ đang lũy kế, kỳ so sánh của nó) chỉ tính tác nghiệp tới ngày cuối khoảng, nên so cùng kỳ của tháng đang chạy không còn lấy trọn tháng năm trước (mục 15.3).
- Biểu đồ theo thời gian: kỳ ngắn (ngày, tuần, tuỳ chọn ≤ 62 ngày) có trục theo ngày; còn lại theo tháng (mục 15.4).
- Sửa lỗi so cùng kỳ của kỳ đang lũy kế: v1.6 so 01–17/12/2026 với trọn 12/2025 (ô Sản lượng ra −37,2%). Từ v1.7 kỳ so sánh, cả cột tháng đang chạy trên biểu đồ và đường so sánh của nó, chỉ lấy tới cùng ngày (mục 15.3, 15.4). Áp cho tháng, quý, năm, lũy kế, tuỳ chọn.
- Làm rõ (không đổi): tháng đã đồng bộ phủ mà TOS không có tác nghiệp thì số đếm/tổng là `0`, số chia (`bph`, `teu_per_call`…) là `null` vì mẫu bằng 0. `null` của số đếm chỉ có khi chưa phủ (mục 8).

**v1.6 (17/12/2026, phase 2b plan 261217-1500): bỏ hết số mock, mọi số lấy từ TOS đã đồng bộ.** Có thay đổi phá vỡ (FE phải sửa):
- Mọi KPI và báo cáo đọc số TOS đã đồng bộ (mục 12). KPI và báo cáo không có nguồn trong TOS bị **bỏ khỏi response** (không trả null hay 0); danh sách ở mục 13 "Chờ nguồn dữ liệu". Bảng giữ/bỏ từng KPI, báo cáo: mục 8.
- Không còn kế hoạch: `compare=plan` vẫn nhận nhưng xử lý như `yoy`, response luôn `compare = "yoy"`. KPI không có kế hoạch; chỉ 2 KPI có ngưỡng cố định (`empty_ratio`, `berth_occupancy`) còn `target` (`targetSource = "fixed"`). Cảnh báo chỉ còn loại vượt ngưỡng cố định (mục 8).
- `simulated` luôn `false`; `source` luôn `"tos"`. Các trường giữ lại để FE cũ không vỡ, FE nên bỏ nhãn mock.
- Giới hạn kỳ báo cáo chỉ theo các lần đồng bộ thành công (mục 8).
- `tab:workforce:own`: nhân sự TOS không có phòng ban, nên màn Nhân sự trả trống cho phạm vi `own` (mục 8).
- Danh mục phòng ban (mục 3) là danh mục cố định, seed theo mã, không phải số liệu.
- Nhật ký (mục 7) lọc được nhiều `action` một lúc (cách nhau bằng dấu phẩy). Không phá vỡ: một action như cũ vẫn chạy.
- Phân trang chung `{ items, total, page, pageSize }` (mục 14) cho nhật ký (mục 7), lịch sử đồng bộ và danh sách chuyến (mục 12.1). `GET /api/sync/runs` và `GET /api/sync/vessels` đổi dạng response.
- Đồng bộ thêm cổng, lưu bãi, doanh thu, chấm công; `FirstSyncFrom` = 01/12/2024; KPI chỉ có số khi đã đồng bộ phủ từ đầu tháng liền trước kỳ (mục 12).

**v1.5.2 (17/12/2026, CR7 chốt sau FE phase 2).** (a) Nhãn mock: cả màn là mock thì một chip "Số mock" ở đầu trang; màn lẫn số TOS và mock thì chip "Có số mock" ở đầu trang cộng nhãn nhỏ trên đúng khối còn mock (kể cả cảnh báo `source = "mock"` và kế hoạch `targetSource = "mock"`). (b) Mục 10 thêm route `/quan-tri/dong-bo`, `/quan-tri/ky-ghi-nhan` và quy tắc trang đầu cho người chỉ có `data:sync`. (c) Dòng "Cập nhật lúc" ở Tổng quan chỉ hiện khi màn có KPI nguồn TOS.

**v1.5.1 (17/12/2026).** KPI có `source = "tos"` mà `targetSource = "mock"` trả `status = "none"` (không đánh giá): không tô màu tốt/xấu so với kế hoạch giả. `target` vẫn trả để giao diện hiện kèm nhãn mock. Kiểu của `status` không đổi (mục 8).

**v1.5 (17/12/2026), sau review VAN_DIJK phase 2.** Các thay đổi:
- `AlertDto.source`. Không sinh cảnh báo "so với kế hoạch" cho KPI có số TOS, vì kế hoạch còn là mock (mục 8).
- Giới hạn cuối của kỳ báo cáo = max(ngày cuối của số mock, ngày cuối đã đồng bộ TOS). Màn mock xem kỳ vượt quá số mock thì trả 200 với số rỗng, không trả 400 (mục 8).
- KPI TOS chỉ có số khi các lần đồng bộ thành công phủ **toàn bộ** khoảng ngày của kỳ, tính tới ngày cuối có dữ liệu (mục 8).
- `VesselVisitDto`: `teu`, `boxes`, `roroUnits` thành nullable; thêm `roroTonnes`. Các trường số null khi người gọi không có `tab:throughput` (mục 12.3).
- Kỳ sửa tay: chấp nhận thêm mọi tháng nằm trong khoảng từ tháng tác nghiệp đầu tới tháng tác nghiệp cuối của chuyến (mục 12.3).
- `SyncRunDto.error` chỉ còn loại lỗi và mã lỗi (mục 12.1).
- `from` mặc định không bao giờ lớn hơn `to` (mục 12.1).

**v1.4 (17/12/2026), phase 2 plan 261217-1500: đồng bộ TOS.** Chỉ thêm, không bỏ trường nào:
- Quyền mới `data:sync` (mục 4), seed cho vai trò hệ thống. `MeDto.canSyncData` (mục 5).
- Mục 12 mới: API đồng bộ TOS, lịch sử đồng bộ, kỳ ghi nhận chuyến tàu; định nghĩa số liệu.
- `MetaDto.lastSyncAt`; `DashboardDto.lastSyncAt`; `KpiValueDto.source`, `KpiValueDto.targetSource`; `ReportDto.source` (mục 8). `simulated` đổi nghĩa: `true` khi response còn ít nhất 1 khối mock.
- Màn Sản lượng và KPI sản lượng ở Tổng quan đọc số TOS đã đồng bộ. Báo cáo `tp_mix` đổi nhóm; thêm `tp_roro_units`, `tp_roro_tonnes` (mục 8, 12).
- Nhật ký thêm `sync.tos`, `vessel.period` (mục 7).

**v1.3 (17/12/2026), sau review VAN_DIJK I1-bis.** Không thêm mã hay trường nào, chỉ đổi điều kiện của 409 `temporary_password` (mục 6):
- Chặn theo *người cấp* mật khẩu hiện tại, không theo `mustChangePassword`. Trước đây trợ lý (chỉ có `admin:users`) tự đăng nhập bằng mật khẩu tạm, đổi sang mật khẩu của mình là `mustChangePassword = false` và vượt được chặn.
- Ngược lại, mật khẩu tạm do người giữ vai trò hệ thống cấp không còn bị chặn.

**v1.2 (17/12/2026), sau review VAN_DIJK I1.** Chỉ thêm 1 mã lỗi:
- 409 `temporary_password`: không cấp quyền `admin:*` cho tài khoản còn dùng mật khẩu tạm, qua gán vai trò hay qua thêm quyền vào vai trò (mục 1, 6).

**v1.1 (16/12/2026), sau báo cáo UX.** Chỉ thêm, không đổi hay bỏ trường nào của v1:
- `retryAfterSeconds` cho `locked_out` và `rate_limited`; 429 có header `Retry-After` (mục 1, 5).
- `AlertDto` thêm các trường số; `detail` của KPI dạng % ghi chênh lệch bằng "điểm %"; `ReportDto.kpiCode` (mục 8).
- `/dang-nhap?reason=expired` (mục 10).
- Mục 11 mới: quy tắc định dạng số tiền, giống nhau ở BE và FE.
- Làm rõ sau phản biện của MODRIC: 415 `unsupported_media_type` và 409 `concurrency_conflict` (mục 1, 6); login không bị chặn khi phải đổi mật khẩu (mục 2); vai trò mẫu chỉ seed ở lần chạy đầu (mục 4); reset-password gỡ khoá tạm (mục 6); phạm vi cảnh báo KPI (mục 8); seed admin ở Development (mục 9).

## 1. Quy ước chung
- **Định dạng:**
  - Base path là `/api`.
  - JSON dùng camelCase.
  - Thời điểm là ISO 8601 UTC, ví dụ `"2026-12-16T13:05:00Z"`.
- **Lỗi:** trả ProblemDetails (`application/problem+json`), gồm:
  - `status`;
  - `title`: tiếng Việt, hiển thị thẳng cho người dùng được;
  - `code`: cho máy đọc.
  - Lỗi validate có thêm `errors: { "<field camelCase>": ["thông báo"] }`.
- **Đăng nhập:** mọi `/api/*` đều cần đăng nhập, trừ `POST /api/auth/login`.
- **Cache:** mọi response `/api` có header `Cache-Control: no-store`. Không dùng OutputCache.

| HTTP | code | Khi nào |
|---|---|---|
| 400 | `validation` | Body hoặc query sai. Có kèm `errors`. |
| 400 | `xsrf_invalid` | POST/PUT/DELETE thiếu hoặc sai `X-XSRF-TOKEN` |
| 401 | `unauthenticated` | Chưa đăng nhập, hoặc phiên đã hết hạn |
| 401 | `invalid_credentials` | Sai tên đăng nhập hoặc mật khẩu |
| 401 | `locked_out` | Đang bị khoá tạm vì nhập sai nhiều lần. Có `retryAfterSeconds`. |
| 401 | `disabled` | Tài khoản bị khoá. Ở login chỉ báo khi mật khẩu đúng. Phiên đang mở của tài khoản bị khoá cũng nhận mã này ở mọi API. |
| 401 | `api_key_invalid` | (v1.18) Có header `X-Api-Key` nhưng khoá sai, hết hạn, gọi từ IP không cho phép, hoặc tài khoản gắn với khoá không còn / bị khoá (mục 19) |
| 403 | `must_change_password` | Phải đổi mật khẩu trước |
| 403 | `forbidden` | Thiếu quyền quản trị |
| 403 | `forbidden_tab` | Không có quyền xem màn này |
| 404 | `not_found` | |
| 409 | `username_taken`, `role_name_taken`, `role_in_use`, `system_role`, `last_admin`, `self_action`, `concurrency_conflict`, `temporary_password` | Xem mục 6 |
| 409 | `sync_running` | (v1.4) Đang có một lần đồng bộ TOS chạy. Xem mục 12 |
| 502 | `sync_failed` | (v1.4) Đọc TOS hoặc ghi số đồng bộ lỗi; lần chạy được ghi `failed`. Xem mục 12 |
| 415 | `unsupported_media_type` | Body không phải `application/json` |
| 429 | `rate_limited` | Một IP gửi quá nhiều lần đăng nhập trong 1 phút, hoặc một người dùng gọi `/api/dashboard/*` và `/api/meta` quá `RateLimit:ApiPerMinute` (mặc định 300) trong 1 phút. Có `retryAfterSeconds` và header `Retry-After`. |

**`retryAfterSeconds`** (từ v1.1): extension của ProblemDetails, số nguyên ≥ 1, số giây còn phải chờ, làm tròn lên.
- `locked_out`: tính bằng `LockoutEnd` trừ thời điểm hiện tại.
- `rate_limited`: lấy từ metadata `RetryAfter` của lease trong `OnRejected`. Header `Retry-After` mang cùng giá trị.
- FE ghi "Thử lại sau N phút" (làm tròn lên theo phút) hoặc "sau N giây" khi dưới 1 phút. Thiếu trường này thì chỉ hiện `title`.

## 2. Phiên và CSRF
- **Cookie phiên `dvp.auth`**
  - HttpOnly, SameSite=Strict.
  - Secure: ở Development theo request, ở Production luôn bật.
  - Hết hạn trượt 60 phút. Không có "ghi nhớ đăng nhập". (v1.16) Thời hạn, trượt hay không, số lần sai và thời gian khoá tạm chỉnh ở màn Cài đặt (18.1); số ở đây là mặc định.
- **Làm mới quyền**
  - Claims được làm mới ít nhất mỗi phút (security stamp), nên đổi quyền có hiệu lực trong ≤ 1 phút.
  - Khoá tài khoản có hiệu lực ngay ở request kế tiếp: mọi request đã đăng nhập đều kiểm trạng thái khoá. Đặt lại mật khẩu huỷ phiên của người đó trong ≤ 1 phút.
  - Tài khoản đã bị khoá không bao giờ nhận được cookie mới: change-password trả 401 `disabled` và xoá cookie (VAN_DIJK C1: trước đây người bị khoá tự đổi mật khẩu trong 60 giây đầu là giữ được phiên).
  - Đăng xuất thu hồi phiên ở server: mọi phiên của người đó hết hiệu lực trong ≤ 1 phút, kể cả cookie đã bị sao lại.
- **XSRF**
  - Khi đã đăng nhập, `GET /api/auth/me` luôn đặt cookie `XSRF-TOKEN`: không HttpOnly, SameSite=Strict, Path=/.
  - Mọi POST/PUT/DELETE, trừ login, phải gửi header `X-XSRF-TOKEN` bằng giá trị cookie đó. Angular HttpClient tự làm việc này với URL tương đối.
- **Login:** `POST /api/auth/login` chỉ nhận `Content-Type: application/json`.
- **Bắt đổi mật khẩu:** khi `mustChangePassword = true`, chỉ gọi được 4 API sau; mọi API khác trả 403 `must_change_password`:
  - `POST /api/auth/login`: đăng nhập luôn được, vì chỉ thay phiên. Ví dụ trình duyệt còn cookie của A (đang bị bắt đổi), B đăng nhập thì B vào bình thường.
  - `GET /api/auth/me`
  - `POST /api/auth/change-password`
  - `POST /api/auth/logout`

## 3. Phòng ban
(v1.16: thành danh mục sửa được, xem 18.3; bảng dưới là 8 mã seed) (v1.6) Danh mục cố định trong code (`Data/DepartmentCatalog.cs`), seed vào bảng `port.Departments` khi khởi động nếu thiếu mã nào, không bao giờ xoá hay sửa tên đã có. Dùng cho tài khoản (`departmentCode`) và phạm vi `hr.scope.own` (trước v1.9: `tab:workforce:own`). Không phải số liệu, không lấy từ TOS.

| code | name |
|---|---|
| KTCT | Khai thác cầu tàu |
| KTB | Khai thác bãi |
| CG | Cơ giới |
| TVCT | Thương vụ – Chứng từ |
| KTVT | Kỹ thuật – Vật tư |
| ANC | An ninh – Cổng |
| TCKT | Tài chính – Kế toán |
| HCNS | Hành chính – Nhân sự |

## 4. Quyền
(v1.9) Quyền lưu dưới dạng role claim, type `perm`, **mỗi claim là 1 mã lá**. Không có wildcard: tick cấp module trên giao diện chỉ là thao tác UI, lưu thành các mã lá. Báo cáo mới thêm sau này phải kèm migration cấp quyền (mục 4.4), không tự mở cho ai.

Danh mục cố định trong code (`Auth/PermissionCatalog.cs`). So khớp mã **đúng từng ký tự** (phân biệt hoa thường, không trim).

### 4.1 Cây quyền
`V` = có mã `.view`, `X` = có mã `.export`. "Xem chi tiết" chưa có mã (mục 4.3).

| Module | Màn | Nút báo cáo (mã gốc) | Tên hiển thị | V | X | Mở gì |
|---|---|---|---|---|---|---|
| `container` Container | Sản lượng (`throughput`) | `container.tp_summary` | Chỉ tiêu và cảnh báo | ✓ | | KPI `teu`, `vessel_calls`, `boxes`, `teu_per_call`, `empty_ratio`; cảnh báo `empty_ratio` |
| | | `container.tp_monthly` | Sản lượng thông qua | ✓ | ✓ | báo cáo `tp_monthly`; ở Tổng quan: `ov_teu` |
| | | `container.tp_mix` | Cơ cấu sản lượng | ✓ | ✓ | `tp_mix` |
| | | `container.tp_lines` | Sản lượng theo hãng khai thác | ✓ | ✓ | `tp_lines` |
| | | `container.tp_calendar` | Sản lượng theo ngày | ✓ | ✓ | `tp_calendar` |
| | | `container.tp_calls` | Lượt tàu | ✓ | ✓ | `tp_calls` |
| | Hiệu suất khai thác (`operations`) | `container.op_summary` | Chỉ tiêu và cảnh báo | ✓ | | KPI `bph`, `port_stay`, `berth_occupancy`, `dwell_time`, `truck_turnaround`; cảnh báo `berth_occupancy` |
| | | `container.op_productivity` | Năng suất giải phóng tàu | ✓ | ✓ | `op_productivity` |
| | | `container.op_vessel_time` | Thời gian bình quân 1 lượt tàu ở cảng | ✓ | ✓ | `op_vessel_time` |
| | | `container.op_occupancy` | Chiếm dụng cầu bến | ✓ | ✓ | `op_occupancy` |
| | | `container.op_dwell` | Thời gian lưu bãi | ✓ | ✓ | `op_dwell` |
| | | `container.op_truck` | Thời gian xe qua cảng | ✓ | ✓ | `op_truck` |
| `roro` RoRo | RoRo (`roro`) | `roro.rr_summary` | Chỉ tiêu | ✓ | | KPI `roro_units`, `roro_tonnes`, `roro_calls`, `roro_units_per_call` |
| | | `roro.rr_units` | Số xe RoRo | ✓ | ✓ | `rr_units`; ở Tổng quan: `ov_roro_units` |
| | | `roro.rr_tonnes` | Khối lượng RoRo | ✓ | ✓ | `rr_tonnes` |
| | | `roro.rr_calls` | Lượt tàu RoRo | ✓ | ✓ | `rr_calls` |
| | | `roro.rr_mix` | Cơ cấu RoRo theo chiều | ✓ | ✓ | `rr_mix` |
| | | `roro.rr_operators` | RoRo theo hãng khai thác | ✓ | ✓ | `rr_operators` |
| `gate` Quản lý vào ra (v1.21, mục 22) | Quản lý vào ra (`gate`) | `gate.gt_history` | Lịch sử vào ra | ✓ | ✓ | `GET /api/gate/passes` (mục 22.4) |
| | | `gate.gt_stats` | Thống kê vào ra | ✓ | ✓ | `GET /api/gate/stats` (mục 22.4) |
| `bulk` Hàng rời | — | (chưa có) | Đang phát triển | | | Không mã nào (lý do dưới bảng) |
| `finance` Tài chính | Tài chính (`finance`) | `finance.fn_summary` | Chỉ tiêu | ✓ | | KPI `revenue`, `revenue_per_teu` |
| | | `finance.fn_revenue` | Doanh thu | ✓ | ✓ | `fn_revenue` |
| | | `finance.fn_unit` | Doanh thu trên mỗi TEU | ✓ | ✓ | `fn_unit` |
| `hr` Nhân sự | Nhân sự (`workforce`) | `hr.wf_summary` | Chỉ tiêu | ✓ | | KPI `headcount`, `teu_per_worker` |
| | | `hr.wf_productivity` | Năng suất lao động | ✓ | ✓ | `wf_productivity` |
| | | `hr.wf_headcount` | Lao động khối khai thác | ✓ | ✓ | `wf_headcount` |

Ví dụ mã lá: `container.tp_monthly.view`, `container.tp_monthly.export`, `roro.rr_summary.view`.

Mã ngoài cây báo cáo:

| code | Nhóm | Tên hiển thị |
|---|---|---|
| `hr.scope.all` | Nhân sự (phạm vi) | Tất cả phòng ban |
| `hr.scope.own` | Nhân sự (phạm vi) | Chỉ phòng mình |
| `data.sync` | Dữ liệu | Đồng bộ TOS, sửa kỳ ghi nhận |
| `admin:users` | Quản trị | Quản lý tài khoản |
| `admin:roles` | Quản trị | Quản lý vai trò |
| `admin:audit` | Quản trị | Xem nhật ký |

(v1.16: 52 mã, thêm 3 mã quản trị ở 18.6.) Tổng 49 mã: 22 Container, 11 RoRo, 5 Tài chính, 7 Nhân sự, 1 Dữ liệu, 3 Quản trị. Vai trò rộng nhất (Ban Giám đốc) có 44 claim.

- **Nút `*_summary` chỉ có `view`:** ô KPI không có nút tải. `*_summary.export` không có trong danh mục (400).
- **Tổng quan không có mã riêng.** KPI ở Tổng quan theo nút summary của màn gốc (bảng "KPI theo màn" mục 8). `ov_teu` theo `container.tp_monthly`, `ov_roro_units` theo `roro.rr_units`: cùng biểu đồ, cùng số.
- **Hàng rời chưa có mã:** chưa có báo cáo nào (mẫu Excel hàng rời đang chờ). Mã không mở gì là mã vô nghĩa admin vẫn tick được. Phase 5 thêm `bulk.<báo cáo>.view|export` (và quyền nhập Excel nếu cần) kèm migration. `bulk.*` gửi lên hiện giờ: 400.
- **`data.sync` không phải quyền `admin:*`:** không chịu các luật riêng của quyền quản trị ở mục 6, không mở màn nào. Bất biến: **không mã nào ngoài các mã quản trị (v1.16: 6 mã, 18.6) bắt đầu bằng `admin:`**, vì luật chống leo thang (mục 6) và các truy vấn kiểm quyền quản trị dựa trên tiền tố này.

### 4.2 Quyền hiệu lực
Hợp quyền của mọi vai trò tài khoản có (v1.16: gồm cả vai trò qua nhóm, 18.5).

| Trường | Cách tính |
|---|---|
| `workforceScope` | `"all"` nếu có `hr.scope.all`; `"own"` nếu có `hr.scope.own` **và** tài khoản có phòng ban; còn lại `null` |
| Màn `throughput` / `operations` / `roro` / `finance` xem được | Có ít nhất 1 mã `.view` của màn đó (cột "Màn" ở 4.1) |
| Màn `workforce` xem được | Có ít nhất 1 mã `hr.*.view` **và** `workforceScope` khác null |
| Màn `gate` xem được (v1.21) | Có ít nhất 1 mã `gate.*.view`, **hoặc** có `gate.scan` (mục 22.2) |
| `overview` | Có ít nhất 1 màn số liệu khác (như trước v1.9). **v1.26:** màn `gate` **không** tính (dù mở nhờ `gate.scan` hay mã `gate.*.view`): Tổng quan không có chỉ tiêu cổng |
| `tabs` | Các màn xem được, thứ tự `overview, throughput, roro, operations, workforce, finance` (không đổi) |
| `modules` (v1.9) | Module có ít nhất 1 màn xem được, thứ tự `container, roro, finance, hr`. Không có `bulk` |
| Báo cáo, KPI, cảnh báo | Mục 8 |
| `admin` | Tập con của `["users","roles","audit"]`, lấy từ các quyền `admin:*` (không đổi) |

Phạm vi Nhân sự tính theo tài khoản, không theo từng vai trò: vai trò A (`hr.scope.own` + `hr.wf_summary.view`) cộng vai trò B (`hr.scope.all` + `hr.wf_headcount.view`) thì `wf_summary` cũng xem mọi phòng. Giống luật `tab:workforce:*` trước v1.9.

### 4.3 Thao tác

| Thao tác | Mã | Trạng thái | Ghi chú |
|---|---|---|---|
| Xem | `.view` | Có | Server lọc: báo cáo không có `.view` thì không dựng, không có trong response |
| Xuất Excel/PDF (v1.15 đổi tên, trước là "Xuất Excel") | `.export` | Có | (v1.15) Quyết định cả nút "In / PDF" của từng thẻ (mục 17.4). ⚠ Hiện chỉ ẩn nút: Excel dựng ở trình duyệt từ số đã có trong response, nên **chưa phải ranh giới bảo mật** (người chỉ có `view` vẫn chép được bảng). Chặn thật khi có endpoint xuất phía server (phase 4). Giao diện vai trò ghi rõ điều này cạnh cột "Xuất Excel" |
| Xem chi tiết (drill-down) | chưa có | Đang phát triển | Chưa có tính năng nào nên chưa có mã. Khi làm drill-down: thêm mã `.detail` kèm migration (mặc định cấp cho ai đang có `.view` cùng báo cáo, trừ khi user chốt khác lúc đó) |
| Đồng bộ | `data.sync` | Có | Một quyền chung, không theo module (user chốt 17/12/2026) |

### 4.4 Migration `Rbac3Level` (DB auth)
Chạy trong 1 transaction. Với mỗi vai trò có mã cũ: thêm các mã mới (`INSERT … WHERE NOT EXISTS`), rồi xoá mã cũ. Mọi báo cáo được cấp cả `view` lẫn `export` (trước v1.9 ai xem màn cũng tải được Excel), nút summary cấp `view`.

| Mã cũ | Mã mới |
|---|---|
| `tab:throughput` | `container.tp_summary.view`; `container.tp_{monthly,mix,lines,calendar,calls}.{view,export}`; `roro.rr_summary.view`; `roro.rr_{units,tonnes,calls,mix,operators}.{view,export}` (v1.7: RoRo đi theo Sản lượng) |
| `tab:operations` | `container.op_summary.view`; `container.op_{productivity,vessel_time,occupancy,dwell,truck}.{view,export}` |
| `tab:finance` | `finance.fn_summary.view`; `finance.fn_{revenue,unit}.{view,export}` |
| `tab:workforce:all` | `hr.scope.all`; `hr.wf_summary.view`; `hr.wf_{productivity,headcount}.{view,export}` |
| `tab:workforce:own` | Như dòng trên, thay `hr.scope.all` bằng `hr.scope.own`. Vai trò có cả hai (không tạo được qua API, chỉ khi sửa tay DB) thì chỉ lấy `all`, như cách tính trước v1.9 |
| `data:sync` | `data.sync` |
| `admin:*` | Giữ nguyên |
| Mã lạ khác | Up giữ nguyên, không đụng. Mã lạ không mở gì (so khớp đúng từng ký tự) và không hiện trong `RoleDto`; admin lưu vai trò đó thì mã lạ bị bỏ (không 400), nhật ký `role.update` vẫn ghi danh sách cũ có mã lạ |

- **Idempotent:** chạy lại không còn mã cũ nên không làm gì; `NOT EXISTS` chống trùng.
- Vai trò bị đổi claim được đặt `ConcurrencyStamp` mới: form vai trò mở từ trước khi nâng cấp mà lưu lại thì nhận 409 `concurrency_conflict`.
- Không đổi `SecurityStamp` của tài khoản (đổi là đăng xuất mọi người). Phiên có cookie cấp chưa tới 1 phút trước khi nâng cấp có thể nhận 403 `forbidden_tab` tới lần làm mới claims (≤ 1 phút, mục 2); FE đã tải lại `me` khi gặp 403.
- Migration không ghi nhật ký.
- **Down** bỏ mất độ mịn và chỉ **thu hẹp**, không mở rộng quyền (CR7 chốt 17/12/2026):

| Vai trò có | Down thêm |
|---|---|
| Vai trò có **đủ** mọi mã `.view` của | Down thêm |
|---|---|
| `container.tp_*` **và** `roro.*` (mã cũ mở cả RoRo) | `tab:throughput` |
| `container.op_*` | `tab:operations` |
| `finance.*` | `tab:finance` |
| `hr.wf_*`, cùng `hr.scope.all` (hoặc `own`) | `tab:workforce:all` (hoặc `own`) |
| `data.sync` (1 mã) | `data:sync` |

Rồi xoá mọi mã mới. Thiếu dù 1 mã view của nhánh thì không được mã cũ của nhánh đó (vì mã cũ mở cả màn): ví dụ vai trò chỉ có `container.tp_monthly.view`, hay chỉ có `roro.*`, mất quyền màn đó khi Down. Sửa sau review VAN_DIJK 17/12/2026 (bản đầu cấp mã cũ khi có "ít nhất 1 mã" là mở rộng quyền).

DB đã có từ trước v1.4: migration thêm `data:sync` (v1.9: thành `data.sync`) một lần cho mọi vai trò hệ thống. Admin gỡ đi thì không tự thêm lại.

### 4.5 Vai trò mẫu
Vai trò mẫu chỉ được seed ở lần chạy đầu, khi bảng vai trò còn rỗng. Sau đó admin sửa quyền, đổi tên hay xoá vai trò thì lần khởi động sau không tạo lại, để vai trò quyền rộng không tự sống lại. Tài khoản admin và demo vẫn seed theo `userName`.

(v1.9) Quyền của vai trò mẫu bằng đúng kết quả migration của bảng trước v1.9, để DB mới và DB nâng cấp như nhau. "Mọi mã" = mọi mã lá trong danh mục của nhánh đó (view và export).

| Vai trò | Quyền | Hệ thống |
|---|---|---|
| Quản trị hệ thống | `admin:users`, `admin:roles`, `admin:audit`, `data.sync` | ✓ |
| Ban Giám đốc | Mọi mã `container.*`, `roro.*`, `finance.*`, `hr.wf_*`; `hr.scope.all` | |
| Khai thác | Mọi mã `container.*`, `roro.*` | |
| Kỹ thuật – Cơ giới | Mọi mã `container.op_*` | |
| Tài chính – Kế toán | Mọi mã `finance.*` | |
| Nhân sự | Mọi mã `hr.wf_*`; `hr.scope.all` | |
| Trưởng đơn vị | Mọi mã `hr.wf_*`; `hr.scope.own` | |

## 5. Endpoints đăng nhập
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `POST /api/auth/login` | `{ "userName", "password" }` | 200 `MeDto`, đặt cookie phiên | 400 validation, 401 invalid_credentials / locked_out / disabled, 429. `locked_out` và 429 có `retryAfterSeconds` (mục 1). |
| `POST /api/auth/logout` | (rỗng) | 204, xoá cookie | 400 xsrf_invalid |
| `GET /api/auth/me` | | 200 `MeDto` và đặt `XSRF-TOKEN` | 401 |
| `POST /api/auth/change-password` | `{ "currentPassword", "newPassword" }` | 204. Cấp lại cookie với `mustChangePassword=false` | 400 validation (`errors.currentPassword` hoặc `errors.newPassword`); 401 `disabled`; 401 `locked_out` khi sai mật khẩu hiện tại quá số lần, tính chung bộ đếm với login |

```json
// MeDto
{
  "userName": "tp.kythuat",
  "fullName": "Nguyễn Văn A",
  "department": { "code": "KTVT", "name": "Kỹ thuật – Vật tư" },
  "roles": ["Kỹ thuật – Cơ giới", "Trưởng đơn vị"],
  "mustChangePassword": false,
  "tabs": ["overview", "operations", "workforce"],
  "workforceScope": "own",
  "admin": [],
  "canSyncData": false,
  "permissions": ["container.op_summary.view", "container.op_productivity.view", "container.op_productivity.export", "…", "hr.scope.own"],
  "modules": ["container", "hr"]
}
```
- `department` là `null` khi tài khoản không thuộc phòng nào.
- `canSyncData` (v1.4; v1.9: = có `data.sync`): FE hiện nút "Đồng bộ" và màn kỳ ghi nhận khi là `true`. Giữ tới v2.0 để FE cũ không vỡ; FE mới đọc `permissions`.
- `permissions` (v1.9): mọi mã hiệu lực (hợp các vai trò), chỉ mã có trong danh mục (mục 4), theo thứ tự danh mục, không trùng. Có cả `admin:*`, `data.sync`. Nút tải Excel thì dùng `ReportDto.actions` (mục 8), không tự suy từ đây.
- `modules` (v1.9): mục 4.2. FE dựng menu module từ đây.
- `tabs`, `workforceScope`, `admin`: giữ, không bỏ. `tabs` là đơn vị route (mục 10); `workforceScope` phụ thuộc cả phòng ban nên không suy được từ `permissions`.
- **Mật khẩu** (v1.15, user 18/12: đơn giản hơn)
  - Dài ≥ 6 ký tự, có ít nhất 1 chữ viết hoa (kể cả có dấu, vd `Đ`) và 1 ký tự đặc biệt (không phải chữ, số, khoảng trắng, dấu tổ hợp hay ký tự vô hình; vd `@ # ! .`). Không bắt buộc chữ số.
  - Chỉ áp khi đặt mật khẩu mới; mật khẩu đang dùng theo luật cũ vẫn đăng nhập được.
  - Mật khẩu mới phải khác mật khẩu hiện tại.
  - Thông báo lỗi bằng tiếng Việt.
- **Mật khẩu tạm:** server sinh, dài 12 ký tự, có chữ hoa, chữ thường, chữ số và ít nhất 1 ký tự đặc biệt trong `@ # $ % & * ! ?`, không dùng các ký tự dễ nhầm `0 O 1 l I`.

## 6. Endpoints quản trị
| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/admin/departments` | admin:users | | `[{ "code", "name" }]` |
| `GET /api/admin/users?search=` | admin:users | | `UserSummaryDto[]` (tìm theo userName/fullName, không phân biệt hoa thường) |
| `POST /api/admin/users` | admin:users | `{ "userName", "fullName", "departmentCode", "roleIds" }` | 201 `{ "user": UserSummaryDto, "temporaryPassword" }` |
| `PUT /api/admin/users/{id}` | admin:users | `{ "fullName", "departmentCode", "roleIds", "concurrencyStamp" }` | 200 `UserSummaryDto` |
| `POST /api/admin/users/{id}/reset-password` | admin:users | | 200 `{ "temporaryPassword" }`. Gỡ cả khoá tạm, để mật khẩu tạm dùng được ngay. |
| `POST /api/admin/users/{id}/disable` | admin:users | | 204 |
| `POST /api/admin/users/{id}/enable` | admin:users | | 204 (gỡ cả khoá tạm) |
| `GET /api/admin/permissions` | admin:roles | | ⚠ (v1.9) `PermissionTreeDto`, xem dưới. Trước v1.9 là mảng phẳng `[{ "code", "group", "name" }]` |
| `GET /api/admin/roles` | admin:users **hoặc** admin:roles | | `RoleDto[]` |
| `POST /api/admin/roles` | admin:roles | `{ "name", "description", "permissions" }` | 201 `RoleDto` |
| `PUT /api/admin/roles/{id}` | admin:roles | như POST, thêm `concurrencyStamp` | 200 `RoleDto` |
| `DELETE /api/admin/roles/{id}` | admin:roles | | 204 |
| `GET /api/admin/audit` | admin:audit | query ở mục 7 | `{ "items": AuditDto[], "total" }` |

```json
// UserSummaryDto
{
  "id": "6f1c0a…",
  "userName": "tp.kythuat",
  "fullName": "Nguyễn Văn A",
  "department": { "code": "KTVT", "name": "Kỹ thuật – Vật tư" },
  "roles": [{ "id": "…", "name": "Trưởng đơn vị" }],
  "status": "active",
  "mustChangePassword": false,
  "lastLoginAt": "2026-12-16T13:05:00Z",
  "concurrencyStamp": "3f0c…"
}
// RoleDto
{ "id": "…", "name": "Trưởng đơn vị", "description": "…", "permissions": ["hr.wf_summary.view", "hr.wf_productivity.view", "hr.wf_productivity.export", "hr.wf_headcount.view", "hr.wf_headcount.export", "hr.scope.own"], "userCount": 3, "system": false, "concurrencyStamp": "9a1e…" }
```

**Cây quyền (v1.9), `GET /api/admin/permissions`**

```json
// PermissionTreeDto
{
  "actions": [
    { "code": "view", "name": "Xem", "status": "active" },
    { "code": "export", "name": "Xuất Excel", "status": "active" },
    { "code": "detail", "name": "Xem chi tiết", "status": "coming_soon" }
  ],
  "modules": [
    { "code": "container", "name": "Container", "status": "active",
      "screens": [
        { "code": "throughput", "name": "Sản lượng",
          "reports": [
            { "code": "container.tp_summary", "name": "Chỉ tiêu và cảnh báo",
              "permissions": [ { "code": "container.tp_summary.view", "action": "view" } ] },
            { "code": "container.tp_monthly", "name": "Sản lượng thông qua",
              "permissions": [ { "code": "container.tp_monthly.view", "action": "view" }, { "code": "container.tp_monthly.export", "action": "export" } ] }
          ] }
      ],
      "scope": null },
    { "code": "bulk", "name": "Hàng rời", "status": "coming_soon", "screens": [], "scope": null },
    { "code": "hr", "name": "Nhân sự", "status": "active", "screens": [ … ],
      "scope": [ { "code": "hr.scope.all", "name": "Tất cả phòng ban" }, { "code": "hr.scope.own", "name": "Chỉ phòng mình" } ] }
  ],
  "groups": [
    { "code": "data", "name": "Dữ liệu", "permissions": [ { "code": "data.sync", "name": "Đồng bộ TOS, sửa kỳ ghi nhận" } ] },
    { "code": "admin", "name": "Quản trị", "permissions": [ { "code": "admin:users", "name": "Quản lý tài khoản" }, … ] }
  ]
}
```
- Thứ tự mảng là thứ tự hiển thị, đúng mục 4.1. `status = "coming_soon"`: FE hiện mờ, không tick được, không có mã.
- `screens` chỉ để gom nhóm trên giao diện (Container có 2 màn); mã quyền không chứa màn.
- ⚠ FE bỏ `PERM`, `PERMISSIONS` chép tay trong `features/admin/admin.models.ts`, lấy cây từ endpoint này (một nguồn duy nhất).
- Giao diện vai trò:
  - module → màn → báo cáo, cột Xem / Xuất Excel / Xem chi tiết (mờ);
  - checkbox cấp module và cấp màn chọn mọi mã lá `view` và `export` của nhánh (tri-state);
  - tick Xuất tự tick Xem; bỏ Xem tự bỏ Xuất;
  - radio phạm vi Nhân sự; "Đồng bộ" ở nhóm Dữ liệu.
- `RoleDto.permissions`: mảng mã lá theo thứ tự danh mục.

**Trạng thái tài khoản (`status`)**
- `disabled`: Admin đã khoá.
- `locked`: đang bị khoá tạm vì nhập sai mật khẩu.
- `active`: các trường hợp còn lại.

`lastLoginAt` là `null` nếu tài khoản chưa đăng nhập lần nào.

**Validate (400 `validation`)**

*Tài khoản*

| Trường | Quy tắc |
|---|---|
| `userName` | 3–32 ký tự `[a-z0-9._-]`. Server tự chuyển về chữ thường. Không đổi được sau khi tạo. (v1.12) Không được là `auto`. |
| `fullName` | 1–100 ký tự, tính sau khi trim |
| `departmentCode` | `null` hoặc một mã có trong mục 3 |
| `roleIds` | Có ít nhất 1 vai trò, và vai trò nào cũng phải tồn tại |

Nếu tài khoản có vai trò chứa `hr.scope.own` (trước v1.9: `tab:workforce:own`) mà `departmentCode` là null, trả lỗi `errors.departmentCode`.

*Vai trò*

| Trường | Quy tắc |
|---|---|
| `name` | 2–64 ký tự |
| `description` | ≤ 200 ký tự |
| `permissions` | (v1.9) Theo bảng "Validate quyền của vai trò" dưới đây |

*Validate quyền của vai trò (v1.9).* 400 `validation`, mọi lỗi gom vào `errors.permissions` (mảng câu tiếng Việt, mỗi luật 1 câu, liệt kê mã vi phạm).

| Luật | Ví dụ bị từ chối | Câu lỗi |
|---|---|---|
| Mã phải có trong danh mục (mục 4), khớp đúng ký tự | `tab:throughput`, `data:sync`, `Container.tp_monthly.view`, `" container.tp_monthly.view"`, `container.tp_summary.export`, `container.tp_monthly.detail`, `bulk.x.view`, `container.*`, `null` | "Quyền không có trong danh mục: …" |
| `export` cần `view` cùng báo cáo | `container.tp_mix.export` thiếu `container.tp_mix.view` | "Quyền xuất Excel cần quyền xem cùng báo cáo: …" |
| Không cùng lúc 2 phạm vi Nhân sự | `hr.scope.all` + `hr.scope.own` | "Không chọn cùng lúc 'Tất cả phòng ban' và 'Chỉ phòng mình'." |
| Báo cáo Nhân sự cần phạm vi | `hr.wf_summary.view` không kèm `hr.scope.*` | "Quyền Nhân sự cần chọn phạm vi: tất cả phòng ban hoặc chỉ phòng mình." |

- Trùng mã: bỏ trùng, không lỗi. Danh sách rỗng: hợp lệ.
- `hr.scope.*` không kèm báo cáo Nhân sự nào: hợp lệ, không mở gì.

**Xung đột (409)**

| code | Khi nào |
|---|---|
| `username_taken` | userName đã có người dùng |
| `role_name_taken` | Tên vai trò bị trùng, không phân biệt hoa thường |
| `role_in_use` | Xoá vai trò vẫn còn người dùng |
| `system_role` | Xoá vai trò hệ thống, hoặc bỏ `admin:users` hay `admin:roles` khỏi nó |
| `last_admin` | Thao tác làm hệ thống không còn tài khoản đang hoạt động nào giữ vai trò hệ thống, như khoá tài khoản hoặc gỡ vai trò |
| `temporary_password` | (v1.2, đổi điều kiện ở v1.3) Cấp quyền `admin:*` cho tài khoản có mật khẩu do người **không** giữ vai trò hệ thống cấp: gán vai trò có quyền `admin:*` cho tài khoản đó (PUT tài khoản), hoặc thêm quyền `admin:*` mới vào vai trò mà ít nhất 1 tài khoản đang giữ ở tình trạng này, tính cả tài khoản bị khoá (PUT vai trò). Mật khẩu "do người không giữ vai trò hệ thống cấp" khi lần tạo tài khoản hoặc lần đặt lại mật khẩu gần nhất do người đó làm. Người dùng tự đổi mật khẩu **không** gỡ tình trạng này: người cấp vẫn có thể chính là người đã đăng nhập và đổi. Gỡ bằng cách để người giữ vai trò hệ thống đặt lại mật khẩu tài khoản đó; sau đó cấp quyền được ngay, kể cả khi người dùng chưa đổi mật khẩu tạm. Tài khoản seed trên DB mới và tài khoản do người giữ vai trò hệ thống tạo không bị chặn. Ngoại lệ khi nâng cấp DB đã có: migration bật tình trạng này cho mọi tài khoản không giữ vai trò hệ thống mà còn `mustChangePassword`, kể cả tài khoản seed ngoài Development; admin hệ thống đặt lại mật khẩu là gỡ được. Lý do: người cấp mật khẩu biết mật khẩu đó; cấp quyền quản trị lúc này thì người cấp đăng nhập thay được (VAN_DIJK I1, I1-bis). FE hiện title: title nói rõ cần quản trị hệ thống đặt lại mật khẩu trước. `mustChangePassword` không đổi ý nghĩa. |
| `self_action` | Admin tự khoá mình, tự mở khoá mình, hoặc tự đặt lại mật khẩu của mình. Đổi mật khẩu của mình thì dùng change-password. |
| `concurrency_conflict` | `concurrencyStamp` gửi lên khác bản đang lưu, tức tài khoản hoặc vai trò đã bị người khác sửa sau khi form được mở; hoặc hai lần lưu chồng nhau. PUT thiếu `concurrencyStamp` trả 400 `validation`. Lý do: không có trường này, admin A lưu form cũ sẽ âm thầm cấp lại quyền mà admin B vừa gỡ. FE báo "Tài khoản vừa được người khác sửa", tải lại dữ liệu rồi cho làm lại. |

Đổi vai trò hoặc phòng ban **không** huỷ phiên của người dùng; quyền mới có hiệu lực trong ≤ 1 phút.

**Tài khoản và vai trò có quyền quản trị:** người thao tác phải đang giữ vai trò hệ thống, không thì 403 `forbidden`, khi:
- thao tác bất kỳ (sửa thông tin, đổi vai trò, khoá, mở khoá, đặt lại mật khẩu) lên một tài khoản đang giữ quyền `admin:*` nào đó;
- gán hoặc gỡ một vai trò có chứa quyền `admin:*`;
- tạo, sửa hoặc xoá một vai trò có chứa quyền `admin:*`, tính cả trước và sau khi sửa.

Lý do: tài khoản chỉ có `admin:users` không được tự nâng mình lên quản trị hệ thống, kể cả đường vòng là đặt lại mật khẩu của quản trị hệ thống rồi đăng nhập thay (VAN_DIJK N1). FE hiện các lựa chọn đó ở dạng chỉ đọc kèm lý do khi người đang đăng nhập không giữ vai trò hệ thống.

Chấp nhận: người có `admin:users` gán được vai trò số liệu (kể cả Ban Giám đốc) cho tài khoản thường, và người có `admin:roles` sửa được quyền số liệu (`container.*`, `roro.*`, `finance.*`, `hr.*`) và `data.sync` của vai trò (v1.9). Luật chống leo thang ở trên giữ nguyên ở v1.9: vẫn dựa trên tiền tố `admin:`. Đó là bản chất của hai quyền này; nhật ký ghi lại mọi lần.

## 7. Nhật ký
`GET /api/admin/audit?from=2026-12-01&to=2026-12-16&user=kythuat&action=login&page=1&pageSize=50`

**Tham số**
- `from`, `to`:
  - định dạng `yyyy-MM-dd`, tính theo giờ Việt Nam (UTC+7);
  - lấy cả ngày đầu và ngày cuối;
  - mặc định là 7 ngày gần nhất.
- `user`: tìm userName có chứa chuỗi này, không phân biệt hoa thường.
- `action`: khớp đúng, hoặc khớp tiền tố trước dấu chấm. Ví dụ `login` khớp `login.failure`. (v1.6) Nhận nhiều mục cách nhau bằng dấu phẩy, ví dụ `action=login.failure,user.create`: kết quả là hợp các mục, mỗi mục khớp như trên. Mục rỗng (sau khi bỏ khoảng trắng) bỏ qua; tối đa 20 mục, quá thì 400 `validation`, `errors.action`. Một mục như trước vẫn chạy.
- `page`, `pageSize` (mặc định 50), `sort`, `dir` theo mục 14 (v1.6). `sort`: `at` (mặc định, `dir` mặc định `desc`), `userName`, `action`. Cùng giá trị sắp thì mới nhất trước.

**Kết quả** (v1.6): `{ items: AuditDto[], total, page, pageSize }` (mục 14); trước v1.6 chỉ có `items`, `total`. `AuditDto = { "at", "userName", "action", "detail", "ip" }`.
- `detail` viết bằng tiếng Việt và không bao giờ chứa mật khẩu.
- Đăng nhập sai với userName không tồn tại vẫn được ghi, với `userName` là chuỗi người dùng đã gõ, sau khi bỏ ký tự điều khiển và ký tự định dạng Unicode, cắt còn 64 ký tự.
- `view.workforce` và `view.finance`: cùng người, cùng IP, cùng kỳ, cùng phạm vi thì chỉ ghi 1 dòng mỗi 10 phút.
- `from`–`to` không hợp lệ hoặc dài hơn 366 ngày: 400 `validation`.

| action | Nhãn tiếng Việt (cho FE) |
|---|---|
| login.success | Đăng nhập |
| login.failure | Đăng nhập thất bại |
| login.locked | Tạm khoá do nhập sai |
| logout | Đăng xuất |
| password.change | Đổi mật khẩu |
| password.change_failed | Đổi mật khẩu thất bại |
| user.create | Tạo tài khoản |
| user.update | Sửa tài khoản |
| user.reset_password | Đặt lại mật khẩu |
| user.disable | Khoá tài khoản |
| user.enable | Mở khoá tài khoản |
| role.create | Tạo vai trò |
| role.update | Sửa vai trò |
| role.delete | Xoá vai trò |
| view.workforce | Xem Nhân sự & Lương |
| view.finance | Xem Tài chính |
| sync.tos | Đồng bộ TOS (v1.4) |
| vessel.period | Sửa kỳ ghi nhận chuyến tàu (v1.4) |
| sync.schedule | Sửa lịch đồng bộ tự động (v1.11). `detail`: `"Bật, mỗi 2 giờ"` hoặc `"Tắt"` |
| (v1.16) | Thêm 8 action ở 18.6: `settings.update`, `department.*`, `position.*`, `group.*` |

## 8. Dashboard theo quyền
- `GET /api/meta`: cần đăng nhập. `simulated` luôn `false` (v1.6).
- **Giới hạn kỳ báo cáo (v1.6):**
  - Ngày đầu (`meta.dataStart`): đầu tháng đầu tiên có thể có số đủ, tính từ ngày `E` = ngày sớm nhất trong `01/12/2024` và `from` của mọi lần đồng bộ thành công. `E` là ngày 1 thì tháng sau tháng chứa `E`; không thì tháng thứ hai sau tháng chứa `E` (vì một tháng cần cả tháng liền trước, xem "Độ phủ" dưới). Mặc định: `2025-01-01`.
  - Ngày cuối (`meta.dataEnd`): ngày `to` lớn nhất của các lần đồng bộ thành công; chưa đồng bộ lần nào thì hôm nay (giờ Việt Nam), mọi số là null.
  - `meta.defaultPeriod` và `DashboardDto.dataAsOf` theo ngày cuối. Kỳ chứa ngày cuối là kỳ lũy kế (`partial`).
  - Kỳ ngoài khoảng: 400 như cũ.
- **Độ phủ (v1.6, sửa N2):** số của một khoảng (kỳ, hoặc một tháng của biểu đồ) chỉ có khi hợp các khoảng đồng bộ thành công phủ liền từ **ngày 1 của tháng liền trước** ngày đầu khoảng tới ngày cuối khoảng (cắt ở ngày cuối có dữ liệu). Lý do: số theo tháng gom theo kỳ ghi nhận của chuyến, chuyến rời cầu tháng M có thể làm hàng từ tháng M−1. Thiếu một ngày cũng là chưa phủ: `value = null`, không phải 0. Áp chung cho mọi KPI, kể cả KPI theo ngày (cổng, doanh thu), để một quy tắc cho mọi thẻ.
- **So sánh (v1.7, thay v1.6):** `compare` nhận `yoy` (mặc định), `prev`, `plan` (xử lý như `yoy`); giá trị khác là 400. Chi tiết kỳ so sánh, nhãn, đường so sánh trên biểu đồ: mục 15.
- **Kiểu kỳ (v1.7):** `periodType` và tham số theo kiểu: mục 15. Độ phủ ở trên áp cho mọi kiểu kỳ, cả kỳ so sánh và từng ô của biểu đồ.
- `GET /api/dashboard/{tab}` kiểm tra theo thứ tự sau:
  1. 401;
  2. 403 `must_change_password`;
  3. 404 nếu tab không tồn tại;
  4. 403 `forbidden_tab` (màn không xem được theo mục 4.2);
  5. 400 nếu kỳ sai.

  Gọi tab workforce hoặc finance thành công thì ghi `view.workforce` hoặc `view.finance`, kèm kỳ và phạm vi.
- Mỗi lần gọi chỉ trả số của kỳ được hỏi, cộng chuỗi cần cho biểu đồ của kỳ đó (12 tháng của năm chứa kỳ, năm trước để so, xu hướng 12 tháng của ô KPI). Đổi kỳ thì gọi lại.

**`DashboardDto`**

- `alerts` là toàn bộ cảnh báo, nghiêm trọng trước, rồi tới mục lệch nhiều theo % so với ngưỡng. Hàng "Cần chú ý" hiện 4 mục, kèm "+N mục". (v1.10) Luôn `[]`: không còn ngưỡng.
- `scope: { departmentCode, departmentName } | null`: khác null khi `workforceScope = "own"` và tab là workforce (v1.6: kể cả khi màn trống, để FE giải thích lý do).
- `simulated`: luôn `false` (v1.6). `lastSyncAt`: giờ (UTC) lần đồng bộ thành công gần nhất, có ở mọi màn; null nếu chưa đồng bộ.
- `KpiValueDto.source`, `ReportDto.source`, `AlertDto.source`: luôn `"tos"` (v1.6).
- `KpiValueDto.target`: chỉ có ở KPI có ngưỡng cố định (`empty_ratio`, `berth_occupancy`), `targetSource = "fixed"`, `targetLabel = "Ngưỡng"`. KPI khác: `target = null`, `targetSource = null`, `status = "none"`. (v1.10) Không KPI nào có ngưỡng: mọi KPI như dòng "KPI khác".
- `KpiValueDto.previous`: số của kỳ so sánh (v1.7: `compareStart`–`compareEnd`, theo `compare`); null khi kỳ so sánh bắt đầu trước `dataStart` hoặc chưa phủ.

**KPI theo màn (v1.6, đổi ở v1.7).** Định nghĩa đầy đủ ở mục 12.2. Module Container = Sản lượng + Khai thác; module RoRo = màn `roro`.

| Màn | KPI giữ | KPI bỏ (lý do ở mục 13) |
|---|---|---|
| Tổng quan | (v1.7) `teu`, `vessel_calls`, `bph`, `port_stay`, `roro_units`, `roro_tonnes` | `gcr` (thay bằng `bph`), `profit`, `payroll`; (v1.7) `revenue`, `teu_per_worker`: Tổng quan chỉ còn Container và RoRo |
| RoRo (v1.7) | `roro_units`, `roro_tonnes`, `roro_calls`, `roro_units_per_call` | |
| Sản lượng | `teu`, `vessel_calls`, `boxes`, `teu_per_call`, `empty_ratio` | |
| Khai thác | `bph`, `port_stay`, `berth_occupancy`, `dwell_time`, `truck_turnaround` | `gcr`, `yard_occupancy`, `equipment_availability` |
| Nhân sự | `headcount`, `teu_per_worker` | `payroll`, `avg_income`, `payroll_per_teu`, `overtime_hours` |
| Tài chính | `revenue`, `revenue_per_teu` | `cost`, `profit`, `margin`, `cost_per_teu` |

**Báo cáo theo màn (v1.6).**

| Màn | Báo cáo | Thay đổi |
|---|---|---|
| Tổng quan | `ov_teu` → teu, `ov_roro_units` → roro_units (v1.7) | Bỏ `ov_profit` |
| Sản lượng | `tp_monthly` → teu, `tp_mix`, `tp_lines`, `tp_calendar`, `tp_calls` → vessel_calls | (v1.7) Bỏ `tp_roro_units`, `tp_roro_tonnes`: sang màn RoRo |
| RoRo (v1.7) | `rr_units` → roro_units, `rr_tonnes` → roro_tonnes, `rr_calls` → roro_calls, `rr_mix`, `rr_operators` | Mới. `rr_units`, `rr_tonnes`, `rr_calls` là `bar-vs-line`. `rr_mix` là `segments`: nhóm "Số xe" (xe) và "Khối lượng" (tấn), mỗi nhóm "Nhập" / "Xuất". `rr_operators` là `hbar` theo hãng (`OprID`), số xe, trả **đủ** mọi hãng sắp giảm dần (FE tự lấy Top 5 + "Khác"); cột bảng "Tỷ trọng" (%), "Khối lượng" (tấn), "Lượt tàu" (lượt) |
| Khai thác | `op_productivity` → bph, `op_vessel_time` → port_stay, `op_occupancy` → berth_occupancy, `op_dwell` → dwell_time (mới), `op_truck` → truck_turnaround (mới) | `op_productivity` thành `bar-vs-line` một KPI (trước là 2 đường gcr, bph). `op_vessel_time` còn 2 phần "Chờ cầu", "Làm hàng tại cầu". `op_occupancy` thành `bar-vs-line` một KPI (trước có thêm bãi). Bỏ `op_cranes`, `op_yard`, `op_equipment` |
| Nhân sự | `wf_productivity` → teu_per_worker, `wf_headcount` → headcount (mới) | Bỏ `wf_payroll_per_teu`, `wf_structure`, `wf_dept`, `wf_overtime` |
| Tài chính | `fn_revenue` → revenue, `fn_unit` → revenue_per_teu | `fn_unit` thành `bar-vs-line` một KPI. Bỏ `fn_profit`, `fn_waterfall`, `fn_revenue_mix`, `fn_cost_mix` |

Chưa gán `kpiCode`: `tp_mix`, `tp_lines`, `tp_calendar`, `rr_mix`, `rr_operators`.

**`AlertDto`** (v1.1). Giữ nguyên các trường. (v1.10) Không sinh cảnh báo nào; đoạn dưới là luật cũ, dùng lại khi có ngưỡng được duyệt. (v1.6) Chỉ còn cảnh báo KPI vượt ngưỡng cố định: `empty_ratio` (ngưỡng 25%, cảnh báo tới 27%, quá nữa là nghiêm trọng) và `berth_occupancy` (ngưỡng 70%, cảnh báo tới 80%). `referenceKind = "threshold"`, `reportId = null`. Bỏ cảnh báo so kế hoạch, cảnh báo khu bãi, cảnh báo cẩu. Không có cảnh báo so cùng kỳ (chưa có ngưỡng được duyệt, xem câu hỏi mở).
- `detail`: KPI dạng % ghi chênh lệch bằng điểm %, ví dụ `"31,2% · ngưỡng 25,0% (+6,2 điểm %)"`.
- **FE:** có `value` và `reference` thì tự định dạng theo mục 11. Liên kết sâu theo `kpiCode` (khớp `report.kpiCode`).

**Lọc theo quyền (v1.9, thay bản cũ)**

Tất cả làm ở server, **trước khi tính**: báo cáo không được xem thì không dựng.

| Khối | Có trong response khi |
|---|---|
| Báo cáo `X` ở màn của nó | Có `<module>.X.view` (mục 4.1) |
| `ov_teu` / `ov_roro_units` (Tổng quan) | Có `container.tp_monthly.view` / `roro.rr_units.view` |
| KPI, ở màn gốc và ở Tổng quan | Có `<module>.<màn>_summary.view` của màn gốc KPI (bảng "KPI theo màn" ở trên). KPI Nhân sự thêm điều kiện `workforceScope = "all"` (v1.6) |
| Cảnh báo (`alerts`, chỉ ở Tổng quan) | KPI của cảnh báo hiện được theo dòng trên |

- Màn xem được nhưng thiếu nút summary: `kpis = []`. Thiếu mọi báo cáo: `reports = []`. FE xử lý như màn trống.
- ⚠ Ô KPI hoặc cảnh báo có `kpiCode` mà người xem không có báo cáo tương ứng: FE không tìm thấy thẻ để nhảy tới thì chỉ chuyển sang màn (`tab`), không báo lỗi.
- Người chỉ có Tài chính hoặc Nhân sự vẫn có tab `overview` (mục 4.2) nhưng Tổng quan trống (`kpis = []`, `reports = []`), như v1.7.
- Response không bao giờ chứa id báo cáo, mã KPI hay cảnh báo ngoài quyền, ở mọi màn.
- Chấp nhận (không đổi): `revenue_per_teu`, `teu_per_worker` dùng TEU làm mẫu số, nên người có Tài chính hoặc Nhân sự suy được một phần sản lượng.

**`ReportDto.actions`** (v1.9): mảng con của `["view", "export"]`, luôn có `"view"`. Có `"export"` khi có mã `.export` của báo cáo (`ov_*` theo mã nguồn ở bảng trên). FE chỉ hiện nút tải Excel khi có `"export"`. Thêm `"detail"` khi có drill-down.

*Phạm vi `own` (v1.6):* số nhân sự lấy từ chấm công TOS (`PR_TIMEKEEPING_DATA`), bảng này không có phòng ban, chỉ có khối khai thác. Không lọc được theo phòng thì không trả số:
- màn workforce: `kpis = []`, `reports = []`, `scope` khác null;
- overview: không có KPI nhân sự nào (v1.7: Tổng quan không còn KPI nhân sự cho mọi phạm vi);
- không có cảnh báo nhân sự.
- Khi có nguồn nhân sự theo phòng (`IGREEN_QLNS`, mục 13) thì quay lại lọc theo phòng như trước v1.6.
- Response không bao giờ chứa tên hay mã của phòng khác.

## 9. Tài khoản demo (chỉ ở Development)
**Mật khẩu**
- Sinh ngẫu nhiên ở lần seed đầu.
- Ghi vào `backend/DvpDashboard.Api/App_Data/demo-accounts.txt`, file này gitignore.
- Cấu hình `Seed:DemoPassword` (tuỳ chọn) đặt cùng một mật khẩu cho mọi tài khoản demo. Test dùng cách này.
- Mật khẩu `admin` ở Development lấy theo thứ tự: `Seed:AdminPassword`, rồi `Seed:DemoPassword`, nếu không có thì sinh ngẫu nhiên và ghi vào cùng file trên.
- `mustChangePassword` của tài khoản seed: `false` ở Development, `true` ở mọi môi trường khác. Muốn thử luồng bắt đổi mật khẩu ở Development thì đặt lại mật khẩu một tài khoản từ trang quản trị.

| userName | Phòng | Vai trò | Thấy |
|---|---|---|---|
| admin | — | Quản trị hệ thống | Chỉ các trang quản trị |
| bgd | — | Ban Giám đốc | 5 màn, lương mọi phòng |
| tp.khaithac | KTCT | Khai thác, Trưởng đơn vị | Overview, throughput, operations, workforce (KTCT) |
| tp.kythuat | KTVT | Kỹ thuật – Cơ giới, Trưởng đơn vị | Overview, operations, workforce (KTVT) |
| tp.taichinh | TCKT | Tài chính – Kế toán, Trưởng đơn vị | Overview, finance, workforce (TCKT) |
| nhansu | HCNS | Nhân sự | Overview, workforce (mọi phòng) |

**Production**
- Không seed tài khoản demo.
- Tạo `admin` từ `Seed:AdminPassword` (biến môi trường `Seed__AdminPassword`), với `mustChangePassword = true`.
- Chưa có tài khoản nào mà cũng thiếu cấu hình này thì dừng khởi động và báo lỗi rõ ràng.

## 10. Route frontend
| Đường dẫn | Màn | Điều kiện |
|---|---|---|
| `/dang-nhap` | Đăng nhập (không có khung) | Chưa đăng nhập. Đã đăng nhập thì chuyển về trang đầu. |
| `/doi-mat-khau` | Đổi mật khẩu (không có khung) | Đã đăng nhập. Khi bị bắt đổi thì không có nút huỷ. |
| `/tong-quan` | Tổng quan | Tab `overview` |
| `/container` | Module Container | Chuyển sang màn con đầu tiên xem được (`throughput` rồi `operations`), giữ query của bộ lọc kỳ |
| `/container/san-luong`, `/container/khai-thac` | Sản lượng, Hiệu suất khai thác | Lần lượt tab `throughput`, `operations` |
| `/roro` (v1.7) | Màn RoRo | Tab `roro` |
| `/hang-roi` | (v1.15) Chuyển về trang đầu; không hiện trên menu | Không ai (chưa có mã `bulk.*`) |
| `/tai-chinh`, `/nhan-su` | Tài chính, Nhân sự: hiện là trang "Đang phát triển" (endpoint vẫn chạy) | Lần lượt tab `finance`, `workforce` |
| `/san-luong`, `/khai-thac`, `/ro-ro` | Đường dẫn cũ | Chuyển sang `/container/san-luong`, `/container/khai-thac`, `/roro`, để link đã chia sẻ còn dùng được |
| `/quan-tri/tai-khoan`, `/quan-tri/vai-tro`, `/quan-tri/nhat-ky` | Quản trị | Lần lượt cần `admin` users, roles, audit |
| `/quan-tri/dong-bo`, `/quan-tri/ky-ghi-nhan` | Lịch sử đồng bộ, kỳ ghi nhận chuyến tàu (v1.5.2) | Cần `data.sync` (v1.9: `me.permissions`; `me.canSyncData` vẫn đúng tới v2.0) |
| `/yeu-thich` (v1.15) | Báo cáo yêu thích (mục 17.3) | Đã đăng nhập và `me.tabs` có ít nhất 1 tab số liệu |
| `/khong-co-quyen` | "Bạn không có quyền xem màn này" | |
| `''` và `**` | Chuyển về trang đầu | |

- (v1.9) Route màn số liệu vẫn guard theo `me.tabs`. Menu theo module (Tổng quan · Container · RoRo · Tài chính · Nhân sự) dựng từ `me.modules`. (v1.15) Hàng rời không hiện với ai cho tới khi có mã `bulk.*`.

**Trang đầu** chọn theo thứ tự sau:
1. Tab đầu tiên trong `me.tabs`.
2. Nếu không có tab nào: trang quản trị đầu tiên được phép (v1.16: thứ tự ở 18.6; trước đó: tài khoản, vai trò, nhật ký, rồi `/quan-tri/dong-bo` nếu có `data.sync`).
3. Nếu cũng không có quyền quản trị: `/khong-co-quyen`.

**Chuyển trang và giữ trạng thái**
- **Đăng nhập thành công:** điều hướng cứng (`location.assign`) tới `returnUrl` hoặc trang đầu, để xoá sạch state của phiên trước.
  - `returnUrl` chỉ hợp lệ khi bắt đầu bằng `/`, không bắt đầu bằng `//` hay `/\`, và không trỏ về `/dang-nhap`.
- **Đăng xuất:** gọi logout, xong thì `location.assign('/dang-nhap')`.
- **Gặp 401** (trừ khi gọi login hoặc me): chuyển sang `/dang-nhap?returnUrl=<url hiện tại>`.
  - Từ v1.1: nếu trong phiên trang này đã tải được `me`, thêm `&reason=expired`. Trang đăng nhập khi đó ghi "Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại." thay vì để trống.
  - `reason` chỉ là tham số của FE; server không đọc. Giá trị lạ thì bỏ qua.
  - 401 `disabled` (phiên đang mở bị admin khoá): chuyển sang `/dang-nhap?reason=disabled`, ghi "Tài khoản của bạn đã bị khoá. Liên hệ quản trị hệ thống."
  - 401 `locked_out` từ change-password: không chuyển trang; hiện trong form kèm thời gian chờ.
- **Gặp 403 `must_change_password`:** chuyển sang `/doi-mat-khau`.
- **Gặp 403 khác:** tải lại `me` để menu cập nhật đúng quyền.

## 11. Định dạng số tiền (v1.1, BE và FE như nhau)
Áp dụng cho số có `format = "currency"`: ô KPI và bảng ở FE (`core/format.ts`, `formatParts`), chuỗi `detail` của cảnh báo ở BE (`Kpi/ValueFormat.cs`).

| Trị tuyệt đối | Hiển thị | Ví dụ |
|---|---|---|
| ≥ 999.950.000 | chia 1e9, đơn vị "tỷ" | 26.512.300.000 → "26,5 tỷ"; 999.960.000 → "1,00 tỷ" |
| ≥ 1.000.000 | chia 1e6, đơn vị "triệu" | 1.041.499 → "1,04 triệu" |
| nhỏ hơn | số nguyên đủ, đơn vị "đ" | 229.677 → "229.677 đ" |

- Mốc đổi sang "tỷ" là 999,95 triệu chứ không phải 1 tỷ, vì số sát 1 tỷ làm tròn lên sẽ thành "1.000,0 triệu".
- Chênh lệch giữa hai số tiền cũng theo bảng này. % và điểm % luôn tính từ giá trị thô, không từ số đã làm tròn.
- Sau khi chia: 2 chữ số thập phân nếu trị tuyệt đối nhỏ hơn 9,995, còn lại 1. Mốc 9,995 để 9,996 hiện "10,0" chứ không phải "10,00".
- Mục đích: hai số khác nhau không được hiện giống nhau. Trước v1.1, 1.041.499 và 1.046.261 đ/TEU cùng hiện "1,0 triệu".
- FE ghép đơn vị của KPI sau "tỷ"/"triệu", ví dụ "triệu đ/TEU". `detail` ở BE chỉ ghi "tỷ"/"triệu", vì câu đã nói rõ chỉ tiêu.
- Số đếm (TEU, lượt tàu, người) và số % không theo mục này; chúng dùng `decimals` của KPI.

## 12. Đồng bộ TOS (v1.4, mở rộng ở v1.6)
(v1.6) Mọi số của dashboard lấy từ TOS (`RTC_TEST`, chỉ đọc) về bảng tổng hợp trong DB dashboard. (v1.14) Đồng bộ chép dòng thô về schema `tos`, rồi tính bảng tổng hợp từ bản chép đó. Chạy khi người có quyền bấm, hoặc (v1.11) tự động theo lịch ở mục 12.5. Mọi endpoint mục này cần `data.sync` (v1.9; trước là `data:sync`), 403 `forbidden` nếu thiếu.

### 12.1 Endpoints
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `POST /api/sync/tos` | `{ "from"?: "2025-01-01", "to"?: "2026-12-17" }` | 200 `SyncRunDto` (`status = "succeeded"`), sau khi chạy xong | 400 `validation` (`errors.from`/`errors.to`); 409 `sync_running`; 502 `sync_failed` |
| `GET /api/sync/runs?page=1&pageSize=20` | (v1.6) Mục 14. `pageSize` mặc định 20. `sort`: `startedAt` (mặc định, `desc`). `limit` cũ bị bỏ qua | 200 `SyncStatusDto` | 400 `validation` |
| `GET /api/sync/vessels?month=2026-11&operator=MSC&q=ASTL&page=1&pageSize=50` | (v1.6) Mọi tham số tuỳ chọn. `month` (`yyyy-MM`): kỳ ghi nhận hoặc kỳ mặc định bằng tháng này. `operator`: hãng, khớp đúng, không phân biệt hoa thường. `q`: `shipKey` chứa chuỗi này. Mục 14: `pageSize` mặc định 50; `sort`: `atd` (mặc định, `asc`), `shipKey`, `operator`, `period` | 200 `{ items: VesselVisitDto[], total, page, pageSize }` (trước v1.6 là mảng) | 400 `validation` |
| `PUT /api/sync/vessels/{shipKey}/period` | `{ "period": "2026-12" \| null, "reason": "…" }` | 200 `VesselVisitDto` | 400 `validation` (`errors.period`/`errors.reason`); 404 `not_found` |

**POST `/api/sync/tos`**
- `from`, `to`: `yyyy-MM-dd`, theo ngày tác nghiệp ở cảng (giờ Việt Nam), lấy cả hai đầu.
  - Thiếu `from`: chưa có lần thành công nào thì `2024-12-01` (v1.6, trước là `2025-01-01`: tháng 1/2025 cần cả tháng 12/2024 mới đủ, xem mục 8 "Độ phủ"). Có rồi, gọi `lastTo` là `to` lớn nhất đã đồng bộ thành công:
    - `lookbackDays = null` (mục 12.5): ngày đầu của tháng **trước** tháng chứa `lastTo` (lấy lại 1 tháng để bắt số TOS sửa muộn).
    - (v1.13) `lookbackDays = N`: ngày sớm hơn trong hai ngày `hôm nay − N` và `lastTo`. Vế `lastTo` chống hở: lâu không đồng bộ thì vẫn lấy nối từ ngày cuối đã có.
    - (v1.14) Kết quả trước `2024-12-01` thì lấy `2024-12-01`: `from` mặc định không tự gây lỗi 400.
  - Thiếu `to`: hôm nay.
  - (v1.5) `from` mặc định mà lớn hơn `to` (chỉ gửi `to`, ngày cũ hơn lần đồng bộ gần nhất) thì lấy ngày đầu tháng của `to`.
  - Lỗi khi, theo thứ tự kiểm: sai định dạng; `to` sau hôm nay; (v1.14) chỉ gửi `to` mà `to` trước `2024-12-01` (`errors.to`); (v1.14) `from` trước `2024-12-01` (`errors.from`); `from > to`; khoảng dài hơn 1.096 ngày. Hai lỗi v1.14 cùng câu "Dữ liệu chỉ đồng bộ từ 01/12/2024." (trước v1.14 là `from` trước `2015-01-01`).
- Chạy đồng bộ trong request (2 năm số liệu mất vài giây), trả kết quả khi xong.
- **Idempotent:** mọi số tổng hợp có ngày tác nghiệp trong `[from, to]` bị thay bằng số mới tính lại, trong 1 transaction cùng với bản chép thô. Chạy lại cùng khoảng không nhân đôi. Lỗi giữa chừng thì cả bản chép thô lẫn số tổng hợp giữ nguyên, không có số dở dang. (v1.14) Doanh thu và số người chấm công không còn đồng bộ, không bị xoá.

**Cách chép (v1.14).** Bản chép ở schema `tos` của DB dashboard, mỗi bảng TOS một bảng cùng tên, chỉ các cột dưới đây, khoá chính theo khoá của TOS. Mọi dòng được chép, kể cả `Job_Status` khác `'C'`; lọc theo định nghĩa ở mục 12.2 khi tính. Cột chuỗi giữ collation của TOS (`SQL_Latin1_General_CP1_CI_AS`) để gom nhóm và nối bảng ra cùng kết quả như trên TOS.

| Bảng | Cột | Khoá | Ngày nghiệp vụ |
|---|---|---|---|
| `QUAYJOB` | `ID`, `Fdate`, `ShipKey`, `OprID`, `Job_Type_RF`, `CntrClass`, `Status`, `ISO_SZTP`, `Job_Status`, `update_time` | `ID` | `Fdate` |
| `RORO_QUAYJOB` | `rowguid`, `Fdate`, `MASTER_ROWGUID`, `Job_Type_RF`, `Job_Status`, `update_time` | `rowguid` | `Fdate` |
| `GATE_MONITOR` | `rowguid`, `TimeIn`, `TimeOut`, `update_time` | `rowguid` | `TimeIn` |
| `CNTR_DETAILS` | `ID`, `DateIn`, `DateOut`, `update_time` | `ID` | `DateOut` |
| `RORO_CARGO_DETAILS` | `rowguid`, `ShipKey`, `OprID`, `CargoClass`, `Weight`, `update_time` | `rowguid` | (danh mục, chép cả bảng) |
| `VESSEL_SCHEDULE` | `ShipKey`, `ShipID`, `ShipYear`, `ShipVoy`, `Opr_CD`, `BERTH_NO`, `ATA`, `BerthDate`, `ATD`, `update_time` | `ShipKey` | (danh mục, chép cả bảng) |

Mỗi lần chạy, đọc TOS xong mới mở transaction ghi:
Bất biến: bản chép của 4 bảng tác nghiệp đủ và liền mạch từ `2024-12-01` tới `copiedThrough` (ngày cuối đã chép đủ, lưu ở `tos.SyncWatermark`, ghi trong cùng transaction với bản chép). `copiedThrough` không nhỏ hơn `to` lớn nhất đã đồng bộ thành công.
1. **(a) Chép lại trọn khoảng** `[from', to']`: 4 bảng tác nghiệp, mọi dòng có ngày nghiệp vụ trong khoảng ở bản chép bị xoá rồi ghi lại từ TOS. Dòng TOS đã xoá thì mất khỏi bản chép.
   - Đã có `copiedThrough`: `from'` = ngày sớm hơn trong `from` và `copiedThrough + 1` (lấp khoảng hở khi `from` sau `copiedThrough + 1`); `to'` = `to`. `copiedThrough` mới = ngày muộn hơn trong `copiedThrough` cũ và `to`.
   - Lần đầu (chưa có `copiedThrough`, kể cả DB đã đồng bộ bằng bản trước v1.14): `from'` = `2024-12-01`; `to'` = ngày muộn hơn trong `to` và `to` lớn nhất đã đồng bộ thành công. `copiedThrough` = `to'`.
2. **(b) Dòng sửa muộn.** 4 bảng tác nghiệp: thêm các dòng có `update_time` sau mốc của bảng (`tos.SyncWatermark`) trừ 15 phút, ghi đè theo khoá. Không phụ thuộc `to` của lần chạy: giữ mọi dòng có ngày nghiệp vụ từ `2024-12-01` (không chặn trên); dòng đã có trong bản chép mà ngày mới trước `2024-12-01` (hoặc trống) thì bị xoá khỏi bản chép. Dòng có ở cả (a) và (b) (TOS sửa giữa 2 lần đọc) lấy bản của (b), đọc sau. Mốc mới = giờ của TOS (`GETDATE()`) lúc bắt đầu đọc. 15 phút bù cho dòng ghi `update_time` sớm hơn lúc TOS commit.
3. **Danh mục.** `VESSEL_SCHEDULE`, `RORO_CARGO_DETAILS` nhỏ (8.766 và 34.619 dòng ở 18/12/2026): chép cả bảng mỗi lần, so với bản chép để biết dòng nào thêm, sửa, xoá (không phụ thuộc `update_time`).
4. **Khoảng chép rộng hơn `[from, to]`** (lần đầu, lấp hở) chỉ để giữ bất biến, cho bước (b) về sau luôn có bản chép đủ của mọi ngày nó chạm. Lịch sử vẫn ghi `from`, `to` như người gọi gửi; độ phủ (mục 8) chỉ theo `[from, to]`; ngày chỉ được chép mà không trong `[from, to]` thì chưa dựng số (trừ khi bị dòng đổi chạm, bước 5).
5. **Tính lại**, trên bản chép, theo đúng định nghĩa mục 12.2: số container, RoRo, cổng, lưu bãi của mọi ngày trong `[from, to]` và mọi ngày cũ, ngày mới của dòng đổi (RoRo: cả ngày của dòng tác nghiệp nối tới chi tiết hàng vừa đổi), nếu ngày đó không sau `to` lớn nhất đã đồng bộ thành công (kể cả lần này). Theo bất biến, bản chép của các ngày đó đã đủ. Ngày sau đó chưa được phủ (mục 8), bản chép của nó chưa đủ: chưa dựng số, lần chạy có khoảng chứa ngày đó sẽ dựng. Chuyến tàu (12.3) của mọi `ShipKey` có trong số vừa tính lại, có dòng `VESSEL_SCHEDULE` đổi, hoặc có chi tiết hàng RoRo đổi, nếu chuyến có tác nghiệp xong trong bản chép. Tác nghiệp cuối (`lastWorkAt`) tính trên mọi ngày của bản chép.

**Đọc theo trang (v1.17).** Mọi lần đọc TOS ở bước (a), (b) và danh mục chia trang theo khoá của bảng (bảng trên; ở TOS cả 6 khoá đều NOT NULL, duy nhất, có chỉ mục): `SELECT TOP (5000) … WHERE <lọc> AND <khoá> > @sau ORDER BY <khoá>`, `@sau` là khoá dòng cuối của trang trước (trang đầu không có điều kiện này). Trang ít hơn 5.000 dòng là trang cuối. Giữa 2 trang nghỉ 200 ms để TOS không bị đọc dồn. Mỗi trang đổ vào bảng tạm ở DB dashboard; chỉ khi đọc xong mọi trang của mọi bảng mới mở transaction ghi (không đổi). Dòng TOS thêm hoặc sửa trong lúc đang đọc các trang có `update_time` sau mốc của lần chạy, lần sau bước (b) lấy lại; khoá không đổi nên không dòng có sẵn nào bị bỏ sót hay đọc 2 lần trong 1 lượt.

**Giả định (v1.14):** `update_time` của TOS ghi theo cùng đồng hồ với `GETDATE()` của TOS (giờ Việt Nam); lệch tới 15 phút được bù bằng phần chồng mốc. Lần chép đầu ghi khoảng 1,4 triệu dòng trong 1 transaction: file log của DB dashboard tăng khoảng 1 GB (đo 18/12 trên SQL Express; trần 10 GB của Express chỉ tính file dữ liệu).
- **Không chạy song song:** đang có lần chạy thì 409 `sync_running`, kể cả từ máy chủ khác cùng DB.
- Kỳ ghi nhận đã sửa tay (12.3) không bao giờ bị đồng bộ ghi đè.
- Mỗi lần chạy, thành công hay lỗi, đều có 1 dòng lịch sử và 1 dòng nhật ký `sync.tos`.
- FE: gọi xong (200, 409 hay 502) thì tải lại màn đang xem và lịch sử đồng bộ.

```json
// SyncRunDto
{ "id": 12, "startedAt": "2026-12-17T08:00:01Z", "finishedAt": "2026-12-17T08:00:04Z",
  "from": "2025-01-01", "to": "2026-12-17", "status": "succeeded", "requestedBy": "admin",
  "containerRows": 8232, "roroRows": 1210, "vesselRows": 812,
  "gateRows": 700, "dwellRows": 700, "revenueRows": 700, "staffRows": 24, "error": null }
// SyncStatusDto (v1.6)
{ "lastSuccessAt": "2026-12-17T08:00:04Z", "items": [ SyncRunDto, … ], "total": 31, "page": 1, "pageSize": 20 }
```
- `status`: `running` | `succeeded` | `failed`. Lần chạy bị ngắt (máy chủ tắt giữa chừng) được đổi thành `failed` ở lần chạy sau.
- `containerRows`, `roroRows`: số dòng tổng hợp đã ghi; `vesselRows`: số chuyến tàu đã cập nhật. (v1.6) `gateRows`, `dwellRows`: số ngày có số cổng, lưu bãi. (v1.14) Đếm trên các ngày đã tính lại (khoảng `[from, to]` cộng ngày chạm ở bước (b)). `revenueRows`, `staffRows` luôn `0` (thôi đồng bộ doanh thu, chấm công); giữ trường để FE cũ không vỡ.
- `error` (v1.5): khi `failed`, chỉ gồm loại lỗi và mã lỗi, ví dụ `"Lỗi SQL Server (mã 4060)."`, `"Quá thời gian chờ khi đồng bộ."`, `"Chưa cấu hình kết nối TOS."`. Không có tên đăng nhập, tên máy chủ, tên bảng hay tên cột. Chi tiết đầy đủ chỉ ghi vào log của máy chủ.
- `items` sắp mới nhất trước. `lastSuccessAt` là `finishedAt` của lần thành công gần nhất, null nếu chưa có.

### 12.5 Đồng bộ tự động (v1.11)
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `GET /api/sync/schedule` | | 200 `SyncScheduleDto` | 403 `forbidden` thiếu `data.sync` |
| `PUT /api/sync/schedule` | `{ "enabled": true, "intervalHours": 2, "lookbackDays": 7 }` | 200 `SyncScheduleDto` | 400 `validation` (`errors.intervalHours`, `errors.enabled`, `errors.lookbackDays`); 403 |

```json
// SyncScheduleDto
{ "enabled": true, "intervalHours": 2, "lookbackDays": null, "nextRunAt": "2026-12-17T10:00:00Z",
  "lastRunAt": "2026-12-17T08:00:01Z", "updatedBy": "admin", "updatedAt": "2026-12-17T07:59:00Z" }
```
- `intervalHours` ∈ {1, 2, 3, 4, 6, 8, 12, 24}; giá trị khác 400. `enabled` bắt buộc (thiếu: 400).
- (v1.13) `lookbackDays`: `null` hoặc không gửi = từ đầu tháng trước; hoặc ∈ {1, 3, 7, 15, 30, 45, 60, 90}, giá trị khác 400. Quyết định khoảng mặc định của mọi lần đồng bộ không gửi `from` (mục 12.1), bấm tay hay tự động, kể cả khi lịch đang tắt.
- Chưa cài lần nào: `enabled = false`, `intervalHours = 2`, `lookbackDays = null`, `updatedBy`, `updatedAt` null.
- `lastRunAt`: `startedAt` của lần chạy gần nhất, **bấm tay hay tự động, thành công hay lỗi**; null nếu chưa chạy lần nào.
- `nextRunAt`: null khi tắt. Khi bật: `lastRunAt + intervalHours`; chưa chạy lần nào hoặc mốc đó đã qua thì là lúc kiểm kế tiếp (trong vòng 1 phút). Giờ UTC.
- `PUT` lưu xong ghi nhật ký `sync.schedule`, trả trạng thái mới (đã tính lại `nextRunAt`). Gửi lại đúng cấu hình cũ vẫn 200 và vẫn ghi nhật ký.
- **Máy chủ chạy nền:** kiểm mỗi phút. Đến hạn khi `enabled` và (`lastRunAt` null hoặc `now ≥ lastRunAt + intervalHours`).
  - Chạy giống `POST /api/sync/tos` không gửi `from`, `to` (khoảng mặc định mục 12.1), timeout 10 phút, `requestedBy = "auto"`.
  - Đang có lần chạy khác: bỏ qua, phút sau kiểm lại. Lần chạy lỗi vẫn tính là một lần chạy: chờ hết `intervalHours` mới chạy lại, không dội TOS.
  - Lỗi trong vòng kiểm (DB, TOS) chỉ ghi log máy chủ, vòng kiểm không dừng. Không đọc lịch được thì coi như tắt ở phút đó.
- Nhiều máy chủ cùng DB: khoá chạy sẵn có (mục 12.1 "Không chạy song song") bảo đảm chỉ một máy chạy; máy kia nhận "đang chạy" và bỏ qua.
- FE: ô "Đồng bộ dữ liệu" có công tắc Bật/Tắt, ô chọn "Mỗi N giờ", (v1.13) ô chọn "Lấy lại" (Từ đầu tháng trước / N ngày gần nhất), dòng "Lần tới: …", nút Lưu; trang lịch sử đồng bộ hiện trạng thái lịch. `requestedBy = "auto"` hiện "Tự động".
- Test bắt buộc: đến hạn, chưa tới hạn, đang tắt, đang có lần chạy khác, vừa bấm tay thì chưa chạy, lần lỗi không chạy lại trước hạn (dùng `TimeProvider` giả, không chờ giờ thật); `PUT` sai giờ 400; thiếu `data.sync` 403 cả GET và PUT; có nhật ký `sync.schedule` và `sync.tos` với `userName = "auto"`.

### 12.2 Định nghĩa số liệu
Định nghĩa nằm ở 1 chỗ trong code (`Data/Tos/TosRules.cs`), có test.

| Số | Định nghĩa |
|---|---|
| Container: nguồn | `QUAYJOB` có `Job_Status = 'C'`, gom theo ngày `Fdate` × `ShipKey` × hãng khai thác (`OprID`) × tác nghiệp (`Job_Type_RF`) × `CntrClass` × hàng/rỗng (`Status`) × cỡ (ký tự đầu `ISO_SZTP`). Bảng tổng hợp không lưu từng container; (v1.14) dòng thô nằm ở bản chép `tos.QUAYJOB` (mục 12.1) |
| TEU | Cỡ `2` = 1 TEU; `4` và `L` (45') = 2 TEU; mã cỡ khác (vd `5`, có 1 cont ở dữ liệu thật) = 1 TEU |
| Sản lượng thông qua (`teu`, `boxes`) | Chỉ dỡ (`DS`) và xếp (`LD`). Đảo chuyển (`SD`, `SL`, `SS`) lưu riêng, không cộng vào sản lượng |
| Lượt tàu (`vessel_calls`) | Số `ShipKey` có dỡ hoặc xếp container, theo kỳ ghi nhận |
| Rỗng (`empty_ratio`) | `Status = 'E'` |
| RoRo: nguồn | `RORO_QUAYJOB` (`Job_Status = 'C'`) nối `RORO_CARGO_DETAILS` qua `MASTER_ROWGUID = rowguid`; gom theo ngày `Fdate` × `ShipKey` × hãng × tác nghiệp × `CargoClass`. Dòng không nối được vẫn đếm xe, mã loại để trống |
| RoRo: số xe | Số dòng tác nghiệp |
| RoRo: tấn | `Weight` tính bằng tấn; dòng có `Weight` > 100 coi là nhập theo kg, chia 1.000. Trống là 0 |
| RoRo `CargoClass` | `1` và `3`. Nhãn hiển thị tạm: xem câu hỏi mở trong bàn giao phase 2 |
| (v1.7) RoRo chiều Nhập / Xuất | Theo tác nghiệp `Job_Type_RF`: `DS` (dỡ) = Nhập, `LD` (xếp) = Xuất, mã khác = "Khác (mã …)". Dữ liệu thật 12/2024–12/2026: `DS` luôn đi với `CargoClass` 1, `LD` luôn đi với 3 (32.193 dòng), 66 dòng `DS` không nối được chi tiết; nên "theo tác nghiệp" và "theo chiều" là một, gộp thành `rr_mix` |
| (v1.7) `roro_units` Số xe RoRo | Số dòng tác nghiệp RoRo (mọi tác nghiệp), theo cách gom của kỳ (mục 15.3) |
| (v1.7) `roro_tonnes` Khối lượng RoRo | Σ tấn (định nghĩa "RoRo: tấn" ở trên) |
| (v1.7) `roro_calls` Lượt tàu RoRo | Số `ShipKey` khác rỗng có tác nghiệp RoRo, theo cách gom của kỳ (như `vessel_calls`). Dòng không nối được chi tiết hàng không có `ShipKey`: có trong số xe, không có trong lượt tàu |
| (v1.7) `roro_units_per_call` | `roro_units ÷ roro_calls` (cả dòng không có `ShipKey`) |
| Ngày tác nghiệp | Ngày của `Fdate` theo giờ TOS (giờ Việt Nam). Dùng cho báo cáo theo ngày (`tp_calendar`) |
| (v1.6) Chuyến hợp lệ cho số thời gian | Có `BerthDate` và `ATD`, `0 < ATD − BerthDate ≤ 168 giờ` (7 ngày). Ngoài khoảng là dữ liệu lỗi hoặc chuyến giả (ví dụ `SLAN…` sà lan gộp cả tháng, nằm cầu 700 giờ): bỏ khỏi `bph`, `port_stay`, `berth_occupancy`, `op_vessel_time` |
| `bph` Năng suất giải phóng tàu | Σ số lần nâng hạ ở cầu (`QUAYJOB` xong, **mọi** tác nghiệp kể cả đảo chuyển) của các chuyến hợp lệ có container ÷ Σ (`ATD − BerthDate`) của chính các chuyến đó. Chuyến theo kỳ ghi nhận. moves/giờ |
| `port_stay` Thời gian tàu ở cảng | Bình quân `ATD − ATA` (giờ) của các chuyến hợp lệ có `ATA ≤ BerthDate`, theo kỳ ghi nhận. `op_vessel_time` tách thành "Chờ cầu" (`BerthDate − ATA`) và "Làm hàng tại cầu" (`ATD − BerthDate`) |
| `berth_occupancy` Chiếm dụng cầu bến | Σ giờ nằm cầu của chuyến hợp lệ ở `BERTH1`, `BERTH2`, cắt theo khoảng ngày của kỳ ÷ (2 cầu × 24 × số ngày của kỳ tới ngày cuối có dữ liệu) × 100. Chỉ gồm chuyến có tác nghiệp container hoặc RoRo (tàu hàng rời chưa có, mục 13). (v1.10) Không ngưỡng |
| `truck_turnaround` Thời gian xe qua cảng | `GATE_MONITOR`, theo ngày của `TimeIn`: bình quân `TimeOut − TimeIn` (phút) của các lượt có `0 < TimeOut − TimeIn ≤ 24 giờ`. Mỗi dòng là một lượt xe với một cont |
| `dwell_time` Thời gian lưu bãi | `CNTR_DETAILS`, theo ngày của `DateOut`: bình quân `DateOut − DateIn` (ngày) của các cont có `0 < DateOut − DateIn ≤ 365 ngày` |
| `revenue` Doanh thu | (v1.14: thôi đồng bộ, dùng số đã có) `INV_VAT` theo ngày của `INV_DATE`: bỏ hoá đơn có `CancelDate` hoặc `PAYMENT_STATUS = 'C'`; `CURRENCYID = 'VND'` lấy `AMOUNT`, tiền khác lấy `AMOUNT × RATE`. Chưa VAT. Hoá đơn điều chỉnh (`AdjustmentType`) cộng theo dấu của `AMOUNT`. Hoá đơn VND trong TOS vẫn ghi `RATE` là tỷ giá USD, nên **không** nhân `RATE` với hoá đơn VND (công thức `AMOUNT × RATE` cho mọi dòng ở tài liệu DB làm ra 294 và 257 tỷ ở tháng 3, 6/2026) |
| `revenue_per_teu` | `revenue ÷ teu` trên cùng kỳ. Doanh thu theo ngày hoá đơn, TEU theo kỳ ghi nhận chuyến |
| `headcount` Lao động khối khai thác | (v1.14: thôi đồng bộ, dùng số đã có) Số `MaCanBo1` khác nhau có dòng trong `PR_TIMEKEEPING_DATA` của tháng (`ThuocNgay`), bình quân các tháng của kỳ. Chỉ khối khai thác (TOS không có chấm công văn phòng); ghi trong `formula` |
| `teu_per_worker` | `teu ÷ headcount` |

### 12.3 Kỳ ghi nhận chuyến tàu
Mỗi chuyến (`ShipKey`) có 1 kỳ ghi nhận (tháng). **Số theo tháng, quý, năm (v1.7: cả lũy kế; kỳ ngày, tuần, tuỳ chọn theo ngày tác nghiệp, mục 15.3) (KPI, `tp_monthly`, `tp_calls`, `tp_mix`, `tp_lines`, RoRo) gom theo kỳ ghi nhận của chuyến, không theo ngày tác nghiệp.** Riêng `tp_calendar` theo ngày tác nghiệp, nên tổng lịch của 1 tháng có thể lệch tổng tháng ở chuyến giáp tháng.
- Mặc định: tháng của ngày tàu rời cầu (`ATD`). Chưa có `ATD` thì tháng của lần tác nghiệp cuối (container hoặc RoRo). Mỗi lần đồng bộ tính lại mặc định.
- Sửa tay: `PUT …/period`. `period` là `yyyy-MM`, phải cách kỳ mặc định không quá 3 tháng **hoặc** (v1.5) nằm trong khoảng từ tháng tác nghiệp đầu tới tháng tác nghiệp cuối của chuyến (theo số đã đồng bộ và `lastWork` của TOS). Ví dụ `SLAN20241231233805` có ATD ghi nhầm sang 12/2025 nhưng làm hàng 01–02/2025, nên sửa về `2025-01` được; `null` để bỏ sửa tay, quay về mặc định. `reason` bắt buộc, 5–500 ký tự sau trim, kể cả khi bỏ sửa tay. Ghi nhật ký `vessel.period`.
- Chuyến không có trong `VESSEL_SCHEDULE` (không có ATD): kỳ ghi nhận theo tháng của lần tác nghiệp cuối, như chuyến chưa rời. Dòng tác nghiệp không có `ShipKey`: theo tháng của ngày tác nghiệp.

```json
// VesselVisitDto
{ "shipKey": "ASTL20261215120622", "shipId": "ASTL", "voyage": "2026/0123", "operator": "MSC", "berth": "BERTH1",
  "ata": "2026-11-29T01:00:00Z", "berthDate": "2026-11-29T03:00:00Z", "atd": "2026-12-01T05:00:00Z",
  "lastWorkAt": "2026-12-01T03:40:00Z", "defaultPeriod": "2026-12", "period": "2026-11", "isManual": true,
  "manualReason": "Tàu làm hàng chủ yếu trong tháng 11", "manualBy": "admin", "manualAt": "2026-12-17T08:10:00Z",
  "teu": 1520, "boxes": 980, "roroUnits": 0, "roroTonnes": 0 }
```
- `GET …/vessels?month=`: chuyến có kỳ ghi nhận hoặc kỳ mặc định bằng `month`, để thấy cả chuyến đã bị chuyển sang tháng khác. Sắp theo `atd`, rồi `lastWorkAt`.
- Giờ trong DTO là UTC (TOS lưu giờ Việt Nam, đổi bằng trừ 7 giờ). Trường không có ở TOS là null.
- `teu`, `boxes`: sản lượng thông qua (12.2) của chuyến, mọi ngày đã đồng bộ. `roroUnits`, `roroTonnes`: số xe và tấn RoRo.
- (v1.5, đổi ở v1.9) `teu`, `boxes` có số khi người gọi xem được màn `throughput`; `roroUnits`, `roroTonnes` có số khi xem được màn `roro` (mục 4.2); không thì `null`, kể cả ở response của `PUT`. Định danh chuyến, hãng, mốc giờ và kỳ ghi nhận vẫn trả đủ. Trước v1.9 cả 4 trường theo `tab:throughput`; sau migration kết quả như cũ.

### 12.4 Màn Sản lượng (đổi ở v1.4)
| Báo cáo | Thay đổi |
|---|---|
| `tp_mix` | Nhóm "Tác nghiệp": Dỡ / Xếp (TEU). "Tình trạng": Có hàng / Rỗng (TEU). "Kích cỡ": 20' / 40' / 45' (cont). Bỏ "Nội địa" vì TOS không có |
| `tp_lines` | Theo hãng khai thác (`OprID`), cột "Lượt tàu" đếm `ShipKey` |
| `tp_roro_units` (mới) | Cột chồng theo tháng, số xe RoRo theo `CargoClass`, unit "xe". (v1.7) Bỏ, xem màn RoRo |
| `tp_roro_tonnes` (mới) | Như trên, tính bằng tấn, unit "tấn". (v1.7) Bỏ |

## 13. Chờ nguồn dữ liệu (v1.6)
KPI và báo cáo bị bỏ khỏi response vì TOS (`RTC_TEST`) không có nguồn, hoặc nguồn không dùng được. Khi có nguồn thì thêm lại theo bản contract mới.

| Mục | Màn | Vì sao bỏ | Nguồn có thể |
|---|---|---|---|
| `cost`, `profit`, `margin`, `cost_per_teu`; `ov_profit`, `fn_profit`, `fn_waterfall`, `fn_cost_mix` | Tài chính, Tổng quan | TOS chỉ có doanh thu | Phần mềm kế toán (`IGREEN_QLNS.SoCai` có bảng nhưng rỗng) |
| `fn_revenue_mix` (doanh thu theo dịch vụ) | Tài chính | `INV_DFT_DTL` theo `TRF_CODE` chỉ cộng được khoảng một nửa doanh thu `INV_VAT` cùng kỳ (đã đo T1–T5/2026), chưa có bảng nhóm mã cước | Bảng nhóm mã cước do phòng Thương vụ/Kế toán duyệt |
| `payroll`, `avg_income`, `payroll_per_teu`; `wf_structure`, `wf_payroll_per_teu` | Nhân sự | TOS không có bảng lương; `PR_SHIFT_QUANTITY.PaymentOutput` chỉ vài trăm nghìn đồng mỗi tháng, không phải quỹ lương | `IGREEN_QLNS.BangLuong*` |
| `overtime_hours`, `wf_overtime` | Nhân sự | `PR_TIMEKEEPING_DATA` không có giờ công từ 07/2025, không có cột giờ làm thêm | `IGREEN_QLNS.ChamCong` |
| `wf_dept`, lọc `hr.scope.own` theo phòng | Nhân sự | Chấm công TOS không có phòng ban | `IGREEN_QLNS.CanBo.MaDonVi` |
| `gcr`, `op_cranes` | Khai thác, Tổng quan | `QUAYJOB.QCList` trống ở 99% dòng 2026, `StartDate` trống 75%: không biết cẩu nào làm, làm bao lâu | Hỏi quản trị TOS cột cẩu thật |
| `yard_occupancy`, `op_yard`, cảnh báo khu bãi | Khai thác | Không có sức chứa bãi | Sức chứa từng khu do phòng Khai thác cấp |
| `equipment_availability`, `op_equipment` | Khai thác | Không có giờ hỏng thiết bị | Hệ thống bảo trì |
| Kế hoạch (`compare=plan`, `target` kế hoạch, cảnh báo so kế hoạch) | Mọi màn | TOS không có kế hoạch | Kế hoạch năm do phòng Kế hoạch cấp |
| Tàu hàng rời trong `berth_occupancy` | Khai thác | Chỉ có chuyến có tác nghiệp container/RoRo | Phase 5 (hàng rời) |

## 14. Phân trang, lọc, sắp xếp ở server (v1.6)
Áp cho mọi danh sách dài: nhật ký (mục 7), lịch sử đồng bộ và danh sách chuyến (mục 12.1). Drill-down sau này dùng lại.

| Tham số | Kiểu | Quy tắc |
|---|---|---|
| `page` | số nguyên ≥ 1 | Mặc định 1. Trang vượt quá số trang: 200 với `items = []`, `total` đúng |
| `pageSize` | 1–100 | Mặc định theo endpoint. Ngoài khoảng (kể cả > 100): 400 `validation`, `errors.pageSize` |
| `sort` | tên trường | Theo danh sách của từng endpoint. Tên khác: 400 `validation`, `errors.sort` |
| `dir` | `asc` \| `desc` | Mặc định theo `sort` của endpoint. Giá trị khác: 400 `validation`, `errors.dir` |

- Response: `{ "items": [...], "total": 123, "page": 1, "pageSize": 50 }`. `total` là số dòng sau khi lọc. Endpoint có thể thêm trường riêng (ví dụ `lastSuccessAt` của lịch sử đồng bộ).
- Sắp xếp ổn định: cùng giá trị thì theo khoá phụ cố định của endpoint, để chuyển trang không lặp hay sót dòng.
- Lọc và sắp xếp chạy trong truy vấn DB, không tải hết rồi cắt.

## 15. Kỳ báo cáo và so sánh (v1.7, v1.8)
`GET /api/dashboard/{tab}?periodType=&year=&index=&date=&from=&to=&compare=`. Tham số không dùng cho kiểu kỳ đang chọn thì bỏ qua. Mọi ngày là `yyyy-MM-dd`, giờ Việt Nam.

### 15.1 Kiểu kỳ
| `periodType` | Tham số | Mặc định | Khoảng | `period.year` / `index` |
|---|---|---|---|---|
| `month` (mặc định) | `year`, `index` 1–12 | tháng chứa `dataEnd` | cả tháng | năm / tháng |
| `quarter` | `year`, `index` 1–4 | quý chứa `dataEnd` | cả quý | năm / quý |
| `year` | `year` | năm của `dataEnd` | cả năm | năm / 1 |
| `week` | `year` = **năm ISO**, `index` = tuần ISO 1–52 (53 nếu năm đó có) | tuần chứa `dataEnd` | thứ 2 – chủ nhật | năm ISO / tuần |
| `day` | `date` | `dataEnd` | 1 ngày | năm / số thứ tự ngày trong năm |
| `mtd` (lũy kế tháng, v1.8) | `date` | `dataEnd` | ngày 01 tháng của `date` → `date` | năm / tháng của `date` |
| `qtd` (lũy kế quý, v1.8) | `date` | `dataEnd` | ngày đầu quý của `date` → `date` | năm / quý của `date` |
| `ytd` (lũy kế) | `date` | `dataEnd` | 01/01 năm của `date` → `date` | năm / số thứ tự ngày của `date` |
| `custom` (tuỳ chọn) | `from`, `to` bắt buộc | | `from` → `to`, cả hai đầu, tối đa **366 ngày** | năm của `to` / 0 |
| `realtime`, `shift` | | | **Đang phát triển**: 400 `errors.periodType` "… đang phát triển". TOS đồng bộ tay, số theo ngày, không có ca | |

- `month`, `quarter`, `year`, `week`: kỳ phải chạm `[dataStart, dataEnd]`, rồi bị cắt vào khoảng đó; cắt ở `dataEnd` thì `partial = true` và nhãn "(lũy kế đến dd/MM)". Sai thì 400 như v1.6: `errors.year` (năm ngoài dữ liệu; tuần: năm ISO), `errors.index`.
- `day`, `mtd`, `qtd`, `ytd`: `date` phải nằm trong `[dataStart, dataEnd]`, không thì 400 `errors.date`. `mtd`, `qtd`, `ytd` cắt đầu ở `dataStart`. `partial = false`.
- `custom`: thiếu `from` → `errors.from`; thiếu `to`, `from > to` hoặc dài hơn 366 ngày → `errors.to`; `from < dataStart` → `errors.from`; `to > dataEnd` → `errors.to`. `partial = false`.
- Sai định dạng `date`/`from`/`to` → 400 trường đó. Thứ tự kiểm (chỉ báo 1 trường): `compare` → `periodType` realtime/shift → kiểu `year`, `index`, `date`, `from`, `to` → kỳ → `compare=prev` với `ytd`.
- Nhãn (`period.label`): "Ngày 16/12/2026"; "Tuần 51/2026 (14–20/12/2026)"; "Tuần 51/2026 (lũy kế đến 17/12)"; "Lũy kế năm 01/01–15/12/2026" (v1.8, trước là "Lũy kế 01/01–…"); `mtd` "Lũy kế tháng 12/2026 (01–17/12)"; `qtd` "Lũy kế quý 4/2026 (01/10–17/12)"; tuỳ chọn "01–07/12/2026". Tháng, quý, năm như v1.6.
- `period.basis` (mới): `"recording"` hoặc `"workDate"`, xem 15.3.

### 15.2 So sánh
| Kiểu kỳ | `compare=prev` (kỳ trước liền kề) | `compare=yoy` (cùng kỳ năm trước, mặc định) |
|---|---|---|
| `month`, `quarter` | tháng / quý liền trước, cùng ngày đầu–cuối: 01–17/12 (lũy kế) → 01–17/11; ngày cuối tháng giữ là ngày cuối tháng (01–31/03 → 01–28/02); tháng trước ngắn hơn thì cắt ở cuối tháng đó | lùi 1 năm theo lịch, ngày cuối tháng giữ là ngày cuối tháng (T2/2025 → 01–29/02/2024) |
| `year` | năm trước (cùng ngày như `yoy`) | như trên |
| `week` | 7 ngày liền trước (cùng thứ) | tuần cùng số của năm ISO trước, cùng các thứ; năm trước không có tuần 53 thì lấy tuần 52 |
| `day` | ngày liền trước | cùng ngày năm trước (29/02 → 28/02) |
| `custom` | khoảng cùng số ngày ngay trước `from` | lùi 1 năm theo lịch |
| `mtd` | tháng liền trước, từ ngày 01 tới cùng ngày (01–17/12 → 01–17/11); tháng trước ngắn hơn thì cắt ở cuối tháng đó (01–31/03 → 01–28/02) | lùi 1 năm theo lịch (29/02 → 28/02) |
| `qtd` | quý liền trước, từ ngày đầu quý tới cùng ngày trong quý (01/10–17/12 → 01/07–17/09); tháng đó ngắn hơn thì cắt ở cuối tháng | lùi 1 năm theo lịch |
| `ytd` | không có: 400 `errors.compare` | 01/01 → cùng ngày năm trước |
| `plan` | | Chưa có kế hoạch: xử lý như `yoy`, response `compare = "yoy"`. FE hiện lựa chọn "So kế hoạch" ở trạng thái "Đang phát triển", không gửi `plan` |

- Response: `compare` (`"prev"` \| `"yoy"`), `compareStart`, `compareEnd` (khoảng so sánh, luôn có), `compareLabel`:
  - `prev`: "Kỳ trước " + khoảng, ví dụ "Kỳ trước 01–17/11/2026", "Kỳ trước 15/12/2026".
  - `yoy` của tháng, quý, năm, lũy kế (`mtd`, `qtd`, `ytd`): "Cùng kỳ 2025" (như v1.6). Của tuần: "Cùng kỳ tuần 51/2025". Của ngày, tuỳ chọn: "Cùng kỳ " + khoảng, ví dụ "Cùng kỳ 01–07/12/2025".
  - Khoảng viết gọn: cùng tháng "01–07/12/2026", cùng năm "15/11–14/12/2026", khác năm "15/12/2025–14/01/2026", 1 ngày "16/12/2026".
- `KpiValueDto.previous` là số của khoảng so sánh, cùng cách gom với kỳ (15.3); null khi khoảng so sánh bắt đầu trước `dataStart` hoặc chưa phủ.
- Nhật ký `view.workforce`/`view.finance` ghi `compareLabel` thay cho "so cùng kỳ".

### 15.3 Cách gom số (`period.basis`)
| `basis` | Kiểu kỳ | Container, RoRo (`teu`, `boxes`, `vessel_calls`, `roro_*`, `tp_mix`, `tp_lines`, `rr_*`) | Số theo chuyến (`bph`, `port_stay`, `op_vessel_time`) |
|---|---|---|---|
| `recording` | `month`, `quarter`, `year`, `mtd`, `qtd`, `ytd` (và kỳ so sánh, ô tháng của biểu đồ) | Dòng có kỳ ghi nhận (12.3) thuộc các tháng của khoảng. Khoảng dừng giữa tháng (kỳ đang lũy kế, kỳ so sánh của nó, `ytd` tới một ngày giữa tháng): chỉ dòng có ngày tác nghiệp ≤ ngày cuối khoảng | Chuyến có kỳ ghi nhận thuộc khoảng; khoảng dừng giữa tháng thì chỉ chuyến có ATD ≤ ngày cuối |
| `workDate` | `day`, `week`, `custom` (và kỳ so sánh, ô của biểu đồ) | Dòng có ngày tác nghiệp trong khoảng. Lượt tàu = `ShipKey` có tác nghiệp trong khoảng. Kỳ sửa tay không áp dụng | Chuyến có ngày ATD (giờ TOS) trong khoảng |

- Số theo ngày (`berth_occupancy`, `dwell_time`, `truck_turnaround`, `revenue`) không đổi theo `basis`. `headcount`: bình quân các tháng chạm khoảng.
- Vì vậy tuỳ chọn 01–30/11 có thể lệch tháng 11 ở chuyến giáp tháng; tuần và ngày cộng lại không bằng tháng. FE ghi chú dưới bộ chọn kỳ: "Ngày, tuần, tuỳ chọn: theo ngày tác nghiệp; tháng, quý, năm, lũy kế: theo kỳ ghi nhận chuyến."
- Lý do: kỳ ghi nhận là theo tháng, không chia được cho ngày/tuần. Cắt "tác nghiệp ≤ ngày cuối" làm tháng đang chạy và cùng kỳ năm trước cùng độ dài (v1.6 so 01–17/12/2026 với trọn tháng 12/2025).

### 15.4 Trục biểu đồ (`bar-vs-line`, `stacked-bar`) và `DashboardDto.axis`
| Kiểu kỳ | Ô (`categories`) | `highlight` | Đường so sánh (`role = "compare"`) |
|---|---|---|---|
| `month`, `quarter`, `year`, `mtd`, `qtd`, `ytd` | 12 tháng của năm (`mtd`, `qtd`, `ytd`: năm của `date`), "T1"…"T12"; `axis = "month"` | các tháng thuộc kỳ | luôn năm trước, tên "Năm 2025" (như v1.6), bất kể `compare` |
| `day` | các ngày của tháng chứa `date`, "dd/MM"; `axis = "day"` | ngày đang chọn | cùng ngày năm trước, tên "Năm 2025" |
| `week`, `custom` ≤ 62 ngày | từng ngày của kỳ, "dd/MM"; `axis = "day"` | mọi ô | ngày tương ứng của khoảng so sánh, tên = `compareLabel` |
| `custom` > 62 ngày | từng tháng chạm kỳ, cắt theo kỳ (tháng đầu, cuối có thể thiếu ngày), "T1/26"; `axis = "month"` | mọi ô | ô tương ứng của khoảng so sánh, tên = `compareLabel` |

- Ô tháng chứa `dataEnd` bị cắt tại `dataEnd` (ví dụ 01–17/12), ô so sánh của nó cũng vậy (01–17/12 năm trước). Ô sau `dataEnd`: thực hiện null, đường so sánh vẫn là trọn tháng năm trước.
- Ô theo `basis` của kỳ. Ô chưa phủ hoặc sau `dataEnd` là null. `subtitle`: "Theo tháng năm 2026 · TEU", "Theo ngày tháng 12/2026 · TEU", "Theo ngày 14–20/12/2026 · TEU", "Theo tháng 15/01–20/06/2026 · TEU".
- `tp_calendar`: ngày tác nghiệp trong kỳ, mọi kiểu kỳ. Sparkline của ô KPI giữ như v1.6 (12 tháng kết thúc ở tháng của ngày cuối kỳ, theo kỳ ghi nhận).

### 15.5 `MetaDto` (thêm)
`periodTypes: ["day","week","month","quarter","year","mtd","qtd","ytd","custom"]` (v1.8 thêm `mtd`, `qtd`), `compareModes: ["prev","yoy"]`, `maxCustomDays: 366`. Bộ chọn ngày/tuần dùng `dataStart`, `dataEnd`: ngày chọn được trong `[dataStart, dataEnd]`; tuần chọn được khi chạm khoảng đó. `defaultPeriod` vẫn là tháng chứa `dataEnd`.

## 16. Test bắt buộc của phân quyền (v1.9)

| # | Test | Bắt lỗi gì |
|---|---|---|
| 1 | Migration tương đương: mọi tập con của 6 mã dữ liệu cũ (64 tổ hợp, gồm mọi vai trò mẫu) × có/không phòng ban: `tabs`, `workforceScope`, `canSyncData`, tập KPI/báo cáo/cảnh báo mỗi màn trước = sau. **Bảng kỳ vọng dựng bằng bản sao `AccessScope` v1.8 chạy thật, chỉ nằm trong project test, không chép tay** (chép tay sai thì migration sai mà test vẫn xanh) | Chuyển thừa/thiếu quyền |
| 2 | Up 2 lần không sinh claim trùng; Up → Down → Up ra cùng tập; Down của vai trò thiếu 1 mã view của nhánh (vd chỉ `container.tp_monthly.view`, chỉ `roro.*`) không thêm mã cũ; vai trò đủ mã thì có | Không idempotent, Down mở rộng quyền |
| 3 | Sau Up: vai trò bị đổi có `ConcurrencyStamp` mới; PUT với stamp cũ → 409 | Form cũ ghi đè |
| 4 | Không lộ: user chỉ có `container.tp_monthly.view` → throughput `reports = [tp_monthly]`, `kpis = []`; overview chỉ `ov_teu`, `kpis = []`, `alerts = []`; roro, operations 403. User chỉ có `container.tp_summary.view` → overview có `teu`, `vessel_calls`, có thể có cảnh báo `empty_ratio`, không có `ov_teu`. Kiểm bằng tìm chuỗi trên **toàn bộ JSON** (không có id/mã ngoài quyền) | Lộ dữ liệu, kể cả Tổng quan |
| 5 | `actions`: có/không `"export"` đúng theo mã; `ov_teu` theo `container.tp_monthly.export` | Nút tải sai |
| 6 | Validate: từng ví dụ ở bảng validate mục 6 → 400 `errors.permissions`; trùng mã được gộp; `hr.scope.own` thiếu phòng ở form tài khoản → `errors.departmentCode` | Mã giả, hoa thường, khoảng trắng, export thiếu view |
| 7 | Leo thang: chỉ `admin:users` gán vai trò có `admin:*` → 403; chỉ `admin:roles` tạo vai trò có `admin:*` → 403; chỉ `admin:roles` tạo vai trò toàn quyền số liệu + `data.sync` → 201 (chấp nhận); bất biến "chỉ 3 mã bắt đầu bằng `admin:`" | Luật tiền tố bị phá |
| 8 | Đồng bộ: chỉ có `data.sync` gọi API mục 12 → được; không có → 403; danh sách chuyến: chỉ xem được `throughput` → `teu` có số, `roroUnits` null; chỉ `roro` → ngược lại | Đồng bộ và số chuyến |
| 9 | Gỡ `container.tp_monthly.view` khỏi vai trò → request sau khoảng làm mới claims (test đặt 0 giây) không còn `tp_monthly` | Gỡ quyền ≤ 1 phút |
| 10 | Danh mục ↔ code: mọi id báo cáo `TabReports` dựng ra (người toàn quyền, mọi màn) có nút trong danh mục, và ngược lại; mọi KPI trong bảng "KPI theo màn" có màn gốc có nút summary | Thêm báo cáo quên danh mục thì không ai thấy (hoặc mã thừa) |
| 11 | Cookie: tài khoản có cả 49 mã, đo tổng độ dài header `Set-Cookie` sau login; assert < 8 KB, in số đo ra output | Header phình |
| 12 | `GET /api/admin/permissions`: mọi mã lá trong cây thuộc danh mục validate và ngược lại; `bulk` không có mã; cần `admin:roles` | Cây và validate lệch nhau |
| 13 | FE (spec `node --test`): tri-state module/màn; tick Xuất tự tick Xem; bỏ Xem bỏ Xuất; mục `coming_soon` không tick được; payload theo thứ tự cây | Giao diện gửi mã sai |

Test cũ dùng mã `tab:*`, `data:sync` đổi sang mã mới; ý nghĩa test giữ nguyên.

## 17. Bộ lọc đã lưu, yêu thích, In/PDF (v1.15)
Dữ liệu cá nhân của tài khoản đang đăng nhập: chỉ cần đăng nhập (không cần quyền riêng, kể cả khi `mustChangePassword` thì vẫn bị chặn như mọi API khác). Không có cách đọc/ghi của người khác: không nhận `userId` từ client. POST/PUT/DELETE cần XSRF như mục 2. Không ghi nhật ký (mục 7). Xoá tài khoản thì xoá theo (cascade). Lỗi dạng ProblemDetails như mục 1.

### 17.1 Bộ lọc đã lưu
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `GET /api/me/filters` | | 200 `SavedFilterDto[]` theo `name` (so sánh không phân biệt hoa thường, văn hoá vi-VN) | |
| `POST /api/me/filters` | `SavedFilterRequest` | 201 `SavedFilterDto` | 400 validation; 409 `filter_limit` (đã có 20); 409 `filter_name_taken` |
| `PUT /api/me/filters/{id}` | `SavedFilterRequest` | 200 `SavedFilterDto` | 404 (không có hoặc của người khác: cùng 404); 400; 409 `filter_name_taken` |
| `DELETE /api/me/filters/{id}` | | 204 | 404 |

```json
// SavedFilterRequest / SavedFilterDto (Dto thêm "id": number, "createdAt")
{ "name": "Tháng này, so cùng kỳ", "periodType": "month", "compare": "yoy", "latest": true,
  "year": null, "index": null, "date": null, "from": null, "to": null }
```
- `name`: trim, 1–60 ký tự; trùng tên (không phân biệt hoa thường, sau trim) trong cùng tài khoản → 409 `filter_name_taken`.
- `periodType` ∈ 9 kiểu ở 15.1 (không nhận `realtime`, `shift`); `compare` ∈ `prev`, `yoy`; `ytd` với `prev` → 400 `errors.compare` (như 15.1).
- `latest = true`: chỉ cho `month`, `quarter`, `year`, `week`, `day`, `mtd`, `qtd`, `ytd`; mọi tham số kỳ phải null. Áp = kỳ mặc định của kiểu đó (chứa `dataEnd`) lúc áp. `custom` với `latest = true` → 400 `errors.latest`.
- `latest = false`: tham số theo kiểu như 15.1 (`year`+`index`, `year` với `year`, `date`, `from`+`to`), thiếu → 400 trường đó; tham số thừa của kiểu khác bị bỏ (lưu null). Server chỉ kiểm định dạng và miền giá trị (tháng 1–12, quý 1–4, tuần 1–53, ngày đúng `yyyy-MM-dd`, `from ≤ to`, ≤ 366 ngày), **không** kiểm theo `dataStart/dataEnd` (dữ liệu đổi theo thời gian). Kỳ ngoài dữ liệu lúc áp → FE để `/api/dashboard` trả 400 như thường.
- `latest`, `compare` bắt buộc (thiếu → 400 trường đó). `latest = true` kèm tham số kỳ → 400 `errors.latest`. Chuỗi rỗng/khoảng trắng ở tham số kỳ coi như null. `periodType` so khớp Ordinal.
- Tối đa 20 bộ lọc mỗi tài khoản.
- FE: nút "Bộ lọc đã lưu" trên thanh lọc (cả bảng chọn kỳ trên điện thoại): danh sách để áp (điều hướng URL như 15), "Lưu bộ lọc hiện tại…" (tên, ô "Luôn lấy kỳ mới nhất" bật sẵn khi kiểu cho phép), đổi tên, xoá. Áp chỉ đổi query của URL, giữ màn đang xem.

### 17.2 Yêu thích
| Method, path | Request | Response | Lỗi |
|---|---|---|---|
| `GET /api/me/favorites` | | 200 `{ "reportIds": ["tp_monthly", "rr_units"] }` theo thứ tự người dùng xếp | |
| `PUT /api/me/favorites` | `{ "reportIds": [...] }` | 200 cùng dạng (sau khi chuẩn hoá) | 400 `errors.reportIds` |

- Ghi thay cả danh sách (thêm, bỏ, đổi thứ tự đều là PUT). Trùng id thì giữ lần đầu. Tối đa 50, đếm trên mảng gửi lên (trước khi gộp trùng).
- GET bỏ id đã không còn trong danh mục (để PUT lại danh sách cũ không bị 400 mãi).
- Mỗi id phải là báo cáo có trong danh mục (`PermissionCatalog.Report(id) != null`, so khớp Ordinal, không trim): gồm id báo cáo ở màn gốc và `ov_*`; **không** nhận `*_summary`, id lạ, hoa thường sai, khoảng trắng → 400.
- Không kiểm quyền xem khi lưu: id không phải bí mật, và quyền có thể đổi sau. Quyền được áp khi hiện (17.3).

### 17.3 Màn Yêu thích `/yeu-thich`
- Menu: mục "Yêu thích" ngay dưới Tổng quan, hiện khi `me.tabs` có ít nhất 1 tab số liệu.
- FE gọi `GET /api/dashboard/{tab}` (bộ lọc kỳ hiện tại, như 15) cho **các tab có chứa id yêu thích** (`ov_*` → `overview`; tab khác theo màn gốc trong cây quyền), chỉ tab có trong `me.tabs`; lấy đúng các báo cáo đó theo thứ tự yêu thích. Báo cáo không có trong response (mất quyền, tab 403) thì không hiện, không báo lỗi riêng.
- Trống: hướng dẫn "Mở menu ⋯ trên thẻ báo cáo, chọn 'Thêm vào Yêu thích'".
- Mục Yêu thích trong menu "⋯" của mọi thẻ báo cáo (không có trên ô KPI); thẻ đã yêu thích có ngôi sao cạnh tiêu đề (v1.30). Đổi thứ tự trên màn Yêu thích bằng nút lên/xuống (bàn phím dùng được).

### 17.4 In / PDF
- Không có endpoint. FE dùng `window.print()` với CSS `@media print`: khổ A4 ngang; ẩn menu, thanh lọc, nút; đầu trang: tên màn, nhãn kỳ (`period.label`), kiểu so sánh, "Cập nhật lúc" (`meta.lastSyncAt`), tên người in, thời điểm in. Biểu đồ vẽ lại theo khổ in trước khi in (`beforeprint`) và trả lại sau (`afterprint`).
- (Bỏ 18/12, user: chỉ in từng báo cáo) Không có nút in cả màn. Ctrl+P vẫn in cả màn theo CSS in (không chặn được).
- "In / PDF" trong menu "⋯" của thẻ (cạnh mục tải Excel) và nút ở bản phóng to (v1.30): chỉ in thẻ đó (kèm bảng số), hiện theo `ReportDto.actions` có `"export"` như nút Excel.
- Chọn "Lưu thành PDF" trong hộp in của trình duyệt là ra PDF; không cài gói.

### 17.5 Test bắt buộc (v1.15)
| # | Test |
|---|---|
| 1 | A không đọc/sửa/xoá được bộ lọc của B (cùng 404, B không đổi); GET chỉ trả của mình |
| 2 | Thiếu XSRF ở POST/PUT/DELETE → 400 `xsrf_invalid`; chưa đăng nhập → 401; `mustChangePassword` → 403 như mục 2 |
| 3 | Validate: tên rỗng/61 ký tự/trùng khác hoa thường; `latest` với `custom`; `latest=true` kèm tham số; thiếu tham số theo kiểu; `ytd`+`prev`; tháng 13; `from > to`; 367 ngày; `realtime` |
| 4 | Bộ lọc thứ 21 → 409 `filter_limit`; xoá 1 rồi thêm được |
| 5 | Yêu thích: id lạ, `tp_summary`, `TP_MONTHLY`, `" tp_monthly"`, 51 id → 400; trùng gộp giữ thứ tự; ghi rồi đọc ra đúng thứ tự; tài khoản khác không thấy |
| 6 | Xoá tài khoản → bộ lọc, yêu thích bị xoá theo |
| 7 | FE spec: suy tab từ id yêu thích; dựng URL áp bộ lọc (`latest` → không có tham số kỳ); kiểu nào cho `latest` |

## 18. Quản trị bổ sung (v1.16, Function List mục 1–2)
Plan `plans/261218-0845-quan-tri-dang-nhap-nguoi-dung`. "Quên mật khẩu" (A) **hoãn**, chưa có endpoint. Mọi POST/PUT/DELETE cần XSRF (mục 2), lỗi dạng ProblemDetails (mục 1). Chuỗi nhập vào: trim, bỏ ký tự điều khiển.

### 18.1 Cài đặt bảo mật (B)
| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/admin/settings` | admin:settings | | `SecuritySettingsDto` |
| `PUT /api/admin/settings` | admin:settings | `SecuritySettingsDto` (bỏ `updatedAt`, `updatedBy`) | 200 `SecuritySettingsDto`; 400 `validation` (lỗi theo từng trường); 409 `concurrency_conflict` |

```json
// SecuritySettingsDto
{ "sessionMinutes": 60, "slidingSession": true, "lockoutAttempts": 5, "lockoutMinutes": 15,
  "updatedAt": null, "updatedBy": null, "concurrencyStamp": "…" }
```
| Trường | Miền | Mặc định (bằng giá trị trước v1.16) | Có hiệu lực |
|---|---|---|---|
| `sessionMinutes` | 15–480, số nguyên | 60 | Cookie cấp **sau** khi lưu (đăng nhập, đổi mật khẩu, gia hạn trượt). Phiên đang mở có thể giữ hạn cũ tới lần cấp cookie kế tiếp |
| `slidingSession` | bool | `true` | Như trên. `false`: phiên hết hạn đúng `sessionMinutes` sau khi đăng nhập, dù đang dùng |
| `lockoutAttempts` | 3–10 | 5 | Lần nhập sai kế tiếp (login và change-password, chung bộ đếm như mục 5) |
| `lockoutMinutes` | 5–60 | 15 | Lần bị khoá tạm kế tiếp; khoá đang có giữ hạn cũ |

- Lưu 1 dòng trong DB auth; DB chưa có dòng thì dùng mặc định (GET trả mặc định, `updatedAt` null). Đọc có cache trong tiến trình, PUT xoá cache ngay.
- `concurrencyStamp` bắt buộc ở PUT (thiếu → 400); khác bản đang lưu → 409 như mục 6.
- Nhật ký `settings.update`, `detail` ghi giá trị cũ → mới của trường đổi, ví dụ `"Hết phiên: 60 → 30 phút; Khoá sau: 5 → 3 lần"`.
- Luật làm mới quyền (≤ 1 phút), khoá tài khoản, đăng xuất ở mục 2 không đổi.

### 18.2 Lịch sử đăng nhập (C)
Đọc từ nhật ký (mục 7), các action `login.success`, `login.failure`, `login.locked`, `logout`. Nhật ký thêm cột **User-Agent**: ghi cho mọi dòng có HTTP request, cắt 256 ký tự, bỏ ký tự điều khiển; dòng cũ là `null`. `AuditDto` thêm `"userAgent"`.

| Method, path | Quyền | Query | Response |
|---|---|---|---|
| `GET /api/admin/login-history` | admin:audit | `from`, `to`, `user`, `page`, `pageSize`, `sort`, `dir` như mục 7; thêm `result` ∈ `success`, `failure`, `locked`, `logout` (nhiều mục cách bằng dấu phẩy) | `{ items: LoginHistoryDto[], total, page, pageSize }` |
| `GET /api/me/login-history` | đăng nhập | `page`, `pageSize` (mặc định 20, tối đa 100) | Như trên, chỉ của chính mình, 90 ngày gần nhất, mới nhất trước |

```json
// LoginHistoryDto
{ "at": "2026-12-18T02:05:00Z", "userName": "bgd", "result": "success", "ip": "10.0.0.5", "userAgent": "Mozilla/5.0 …", "detail": "…" }
```
- `result`: `login.success` → `success`, `login.failure` → `failure`, `login.locked` → `locked`, `logout` → `logout`. Giá trị `result` lạ → 400 `errors.result`.
- `me/login-history` lọc theo `userName` của tài khoản (khớp đúng, không phân biệt hoa thường), gồm cả đăng nhập sai bằng tên mình. Không nhận tham số `user`.
- FE đổi User-Agent thành chữ dễ đọc ("Chrome trên Windows"); không đoán được thì hiện "Trình duyệt khác" kèm chuỗi gốc ở `title`.

### 18.3 Phòng ban (D)
Mục 3 thôi là danh mục cố định: bảng `port.Departments` thêm `Active` (bool, mặc định `true`) và `SortOrder`. Seed 8 mã ở mục 3 khi thiếu mã (như cũ): không sửa tên, không đổi `Active` của mã đã có.

| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/admin/departments` | admin:users **hoặc** admin:org | | ⚠ thêm trường: `[{ "code", "name", "active", "userCount" }]` theo `SortOrder`, rồi `code`. Có cả phòng ngừng dùng |
| `POST /api/admin/departments` | admin:org | `{ "code", "name" }` | 201 `DepartmentDto`; 409 `department_code_taken` |
| `PUT /api/admin/departments/{code}` | admin:org | `{ "name", "active" }` | 200 `DepartmentDto`; 404 |

- `code`: 2–16 ký tự `[A-Z0-9_-]`, server chuyển chữ hoa; không đổi sau khi tạo; trùng (không phân biệt hoa thường) → 409.
- `name`: 1–100 ký tự; trùng tên với phòng khác (không phân biệt hoa thường) → 400 `errors.name`.
- **Không có DELETE.** Thôi dùng thì đặt `active = false`; người đang thuộc phòng đó giữ nguyên, `hr.scope.own` vẫn chạy.
- Tài khoản (mục 6): `departmentCode` khi tạo phải là phòng đang dùng; khi sửa được giữ nguyên phòng hiện tại dù đã ngừng dùng, đổi sang phòng khác thì phòng đó phải đang dùng. Sai → 400 `errors.departmentCode`.
- `userCount`: số tài khoản thuộc phòng (gồm tài khoản bị khoá).
- Nhật ký `department.create`, `department.update`.

### 18.4 Chức vụ (E)
Bảng `auth.Positions` (`Code`, `Name`, `Active`, `SortOrder`). Seed khi bảng rỗng: `GD` Giám đốc, `PGD` Phó Giám đốc, `TP` Trưởng phòng, `PP` Phó phòng, `NV` Nhân viên. Chức vụ **không mang quyền**, chỉ để hiển thị và lọc.

| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/admin/positions` | admin:users **hoặc** admin:org | | `[{ "code", "name", "active", "userCount" }]` |
| `POST /api/admin/positions` | admin:org | `{ "code", "name" }` | 201; 409 `position_code_taken` |
| `PUT /api/admin/positions/{code}` | admin:org | `{ "name", "active" }` | 200; 404 |

Luật như 18.3 (mã, tên, không DELETE, chỉ gán chức vụ đang dùng). Nhật ký `position.create`, `position.update`.

Tài khoản thêm `positionCode` (`null` được):
- `POST/PUT /api/admin/users` nhận `"positionCode"`; **không gửi** trường này ở PUT = giữ nguyên (FE cũ không làm mất chức vụ).
- `UserSummaryDto`, `MeDto` thêm `"position": { "code", "name" } | null`.
- `GET /api/admin/users` nhận thêm `department`, `position` (mã, khớp đúng) để lọc.

### 18.5 Nhóm người dùng (F)
Bảng `auth.Groups` (`Id`, `Name`, `Description`, `ConcurrencyStamp`), `auth.GroupMembers` (`GroupId`, `UserId`), `auth.GroupRoles` (`GroupId`, `RoleId`). Một người ở nhiều nhóm; một nhóm gắn nhiều vai trò.

| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/admin/groups` | admin:groups **hoặc** admin:users | | `GroupDto[]` theo tên |
| `GET /api/admin/users`, `GET /api/admin/roles` | (mở rộng) thêm admin:groups | | Như mục 6, để form nhóm chọn được thành viên và vai trò. Chỉ đọc; ghi vẫn cần quyền như mục 6 |
| `POST /api/admin/groups` | admin:groups | `{ "name", "description", "roleIds", "userIds" }` | 201 `GroupDto` |
| `PUT /api/admin/groups/{id}` | admin:groups | như POST, thêm `concurrencyStamp` | 200 `GroupDto` |
| `DELETE /api/admin/groups/{id}` | admin:groups | | 204 (thành viên mất quyền từ nhóm) |

```json
// GroupDto
{ "id": "…", "name": "Trực ca khai thác", "description": "…",
  "roles": [{ "id": "…", "name": "Khai thác" }],
  "members": [{ "id": "…", "userName": "kt.moi1", "fullName": "…", "status": "active" }],
  "concurrencyStamp": "…" }
```
- **Quyền hiệu lực** (sửa mục 4.2): hợp quyền của vai trò gán thẳng **và** vai trò của mọi nhóm người đó thuộc. `MeDto.roles`: tên mọi vai trò hiệu lực, không trùng; `MeDto` thêm `"groups": ["Trực ca khai thác"]`. Phạm vi Nhân sự vẫn tính theo tài khoản (mục 4.2): `hr.scope.own` qua nhóm mà tài khoản không có phòng thì `workforceScope = null`, không báo lỗi.
- `UserSummaryDto` thêm `"groups": [{ "id", "name" }]` (chỉ đọc). Thành viên chỉ sửa ở form nhóm. `RoleDto` thêm `"groupCount"`.
- **Chống leo thang:**
  - Nhóm không được gắn vai trò có quyền `admin:*` → 409 `group_admin_role`. Quyền quản trị chỉ đi qua vai trò gán thẳng, nên mọi luật ở mục 6 (vai trò hệ thống, `last_admin`, `temporary_password`) không đổi.
  - Thêm quyền `admin:*` vào vai trò đang gắn với nhóm nào đó → 409 `role_in_group` (PUT vai trò).
  - Thêm hoặc bỏ một tài khoản đang giữ quyền `admin:*` khỏi nhóm: người thao tác phải giữ vai trò hệ thống, không thì 403 `forbidden` (như mục 6).
  - Xoá nhóm có thành viên đang giữ quyền `admin:*`: cũng cần vai trò hệ thống, không thì 403 `forbidden`.
- Xoá vai trò đang gắn với nhóm → 409 `role_in_use` (như khi còn người dùng). Xoá tài khoản thì xoá thành viên theo.
- Chấp nhận (như `admin:users` ở mục 6): người có `admin:groups` thêm được bất kỳ tài khoản thường nào, kể cả chính mình, vào nhóm mang vai trò số liệu; nhật ký ghi lại. Trùng tên nhóm so không phân biệt hoa thường nhưng **có** phân biệt dấu ("Ca đêm" khác "Cà đêm").
- Đổi nhóm, thành viên, vai trò của nhóm: quyền mới có hiệu lực trong ≤ 1 phút (mục 2), không huỷ phiên. Kiểm khi làm mới claims phải tính cả vai trò qua nhóm.
- Validate: `name` 2–64 ký tự, trùng (không phân biệt hoa thường) → 409 `group_name_taken`; `description` ≤ 200; `roleIds`, `userIds` có thể rỗng, mỗi id phải tồn tại (400 `errors.roleIds` / `errors.userIds`), trùng thì gộp; tối đa 500 thành viên.
- Cookie: số mã quyền hiệu lực vẫn ≤ số mã trong danh mục, nên test 11 mục 16 vẫn đúng; thêm 1 test tài khoản ở 20 nhóm.
- Nhật ký `group.create`, `group.update` (`detail` ghi vai trò và thành viên thêm/bớt), `group.delete`.

### 18.6 Quyền mới và màn
- Mã mới (nhóm "Quản trị", mục 4.1): `admin:settings` "Cài đặt bảo mật", `admin:org` "Phòng ban và chức vụ", `admin:groups` "Nhóm người dùng". Tổng danh mục 52 mã, **6 mã** bắt đầu bằng `admin:` (bất biến mục 4.1 đổi từ 3 thành 6). Mọi luật của quyền `admin:*` ở mục 6 áp cho cả 3 mã này.
- `MeDto.admin` thêm `"settings"`, `"org"`, `"groups"`.
- Migration Auth: thêm 3 mã cho vai trò hệ thống (`INSERT … WHERE NOT EXISTS`, đặt `ConcurrencyStamp` mới cho vai trò đó). Vai trò mẫu "Quản trị hệ thống" (4.5) có thêm 3 mã.

| Route (mục 10) | Màn | Điều kiện |
|---|---|---|
| `/quan-tri/cai-dat` | Cài đặt bảo mật | `admin` có `settings` |
| `/quan-tri/lich-su-dang-nhap` | Lịch sử đăng nhập | `admin` có `audit` |
| `/quan-tri/to-chuc` | Phòng ban và chức vụ (2 bảng trên một màn) | `admin` có `org` |
| `/quan-tri/nhom` | Nhóm người dùng | `admin` có `groups` |
| (menu tài khoản) | "Lịch sử đăng nhập của tôi": hộp thoại, gọi `/api/me/login-history` | Đã đăng nhập |

Thứ tự trang quản trị trong menu và cho "trang đầu" (mục 10): tài khoản, nhóm, vai trò, phòng ban và chức vụ, lịch sử đăng nhập, nhật ký, cài đặt, rồi đồng bộ. Form tài khoản thêm ô "Chức vụ" và dòng "Nhóm" chỉ đọc; danh sách tài khoản thêm lọc theo phòng, chức vụ.

| action (mục 7) | Nhãn |
|---|---|
| settings.update | Sửa cài đặt bảo mật |
| department.create / department.update | Thêm / sửa phòng ban |
| position.create / position.update | Thêm / sửa chức vụ |
| group.create / group.update / group.delete | Thêm / sửa / xoá nhóm |

### 18.7 Test bắt buộc (v1.16)
| # | Test |
|---|---|
| 1 | Cài đặt: từng trường ngoài miền → 400 đúng trường; stamp cũ → 409; đổi `lockoutAttempts` = 3 thì sai 3 lần bị khoá; đổi `sessionMinutes` thì cookie đăng nhập sau đó có hạn mới; `slidingSession = false` không gia hạn; thiếu quyền → 403; ghi nhật ký |
| 2 | Lịch sử: admin lọc theo `result`, `user`; `me/login-history` chỉ có dòng của mình (kể cả đăng nhập sai bằng tên mình), không có của người khác; User-Agent được ghi và cắt 256 |
| 3 | Phòng ban, chức vụ: tạo, đổi tên, ngừng dùng; mã trùng khác hoa thường → 409; không gán được phòng/chức vụ ngừng dùng cho tài khoản mới; sửa tài khoản giữ phòng ngừng dùng được; 8 mã cũ giữ nguyên sau migration; PUT tài khoản không gửi `positionCode` thì giữ chức vụ |
| 4 | Nhóm, leo thang: gắn vai trò có `admin:*` vào nhóm → 409; thêm `admin:*` vào vai trò đang gắn nhóm → 409; người chỉ có `admin:groups` thêm/bỏ tài khoản quản trị khỏi nhóm → 403 |
| 5 | Nhóm, quyền hiệu lực: vào nhóm có vai trò Khai thác → sau làm mới claims (test 0 giây) xem được `throughput`; bỏ khỏi nhóm / xoá nhóm / gỡ vai trò khỏi nhóm → mất quyền; xoá vai trò đang gắn nhóm → 409 `role_in_use`; tài khoản ở 20 nhóm: cookie < 8 KB |
| 6 | Quyền mới: thiếu `admin:org` / `admin:groups` / `admin:settings` → 403 ở endpoint ghi; vai trò hệ thống có đủ 3 mã sau migration; bất biến "6 mã `admin:`" |
| 7 | FE spec: đổi User-Agent thành chữ; thứ tự trang quản trị đầu; form tài khoản chỉ liệt kê phòng/chức vụ đang dùng (và giữ giá trị hiện tại) |

## 19. Gọi API bằng khoá bí mật (v1.18)

Dùng khi cần gọi API mà không đăng nhập (sự cố đăng nhập, script, máy gọi máy). Quyết định của chủ hệ thống: khoá **toàn quyền**.

**Cách gọi.** Gửi header `X-Api-Key: <khoá>` ở mọi request `/api/*`. Không cần cookie, không cần `X-XSRF-TOKEN`.
- Có header `X-Api-Key` thì **chỉ** xác thực bằng khoá: cookie đi kèm (nếu có) bị bỏ qua. Header rỗng hoặc chỉ có khoảng trắng tính là khoá sai.
- Không có header thì mọi thứ y như trước v1.18 (cookie, XSRF, `must_change_password`).

**Cấu hình** (User Secrets hoặc biến môi trường, không bao giờ trong repo). Mảng `ApiKeys`, mỗi phần tử:

| Trường | Bắt buộc | Ý nghĩa |
|---|---|---|
| `Name` | có | Tên khoá, duy nhất (không phân biệt hoa thường), ghi vào nhật ký |
| `KeyHash` | có | SHA-256 của khoá (chuỗi UTF-8), 64 ký tự hex. Không lưu khoá gốc |
| `UserName` | có | Tài khoản làm danh tính của khoá: tên trong nhật ký, chủ của bộ lọc và yêu thích (`/api/me/*`) |
| `AllowedIps` | không | Danh sách IP được dùng khoá. Trống hoặc thiếu = mọi IP |
| `ExpiresAt` | không | Ngày hết hạn (`yyyy-MM-dd`, hết hạn từ 00:00 giờ Việt Nam ngày đó) |

Cấu hình sai (thiếu trường, hash không đúng 64 hex, trùng `Name` hoặc trùng `KeyHash`) thì máy chủ không khởi động, báo rõ phần tử lỗi, không in hash. `ApiKeys` trống hoặc thiếu: mọi request có `X-Api-Key` nhận 401 `api_key_invalid`.

**Quyền của khoá: toàn quyền.** Request dùng khoá đúng có **mọi mã quyền** trong danh mục (mục 4.1, gồm 6 mã `admin:`, `data.sync`, `hr.scope.all`, mọi mã báo cáo), gọi được mọi endpoint kể cả ghi và `/api/admin/*`. Định danh (`NameIdentifier`, `Name`, phòng ban) lấy từ tài khoản `UserName`; quyền không lấy từ vai trò của tài khoản đó. `must_change_password` của tài khoản không áp cho khoá.
- Các luật chống leo thang (mục 6, 18.5: vai trò hệ thống, `self_action`, `last_admin`) đọc vai trò **thật** của tài khoản trong DB, không đọc quyền của khoá. Muốn khoá làm được mọi thao tác quản trị thì `UserName` nên là tài khoản giữ vai trò hệ thống; gắn tài khoản thường thì các thao tác đó vẫn 403.
- **Không dùng được cho phiên đăng nhập:** `POST /api/auth/login`, `/api/auth/logout`, `/api/auth/change-password` gọi bằng khoá đúng → 403 `forbidden` (không đăng nhập, không đổi security stamp, không đá phiên web của tài khoản `UserName`).

**Từ chối (401 `api_key_invalid`, cùng một câu, không nói lý do):** khoá không khớp hash nào; khoá hết hạn; IP không trong `AllowedIps`; tài khoản `UserName` không tồn tại hoặc bị khoá (khoá tài khoản là cách tắt khoá ngay). So hash bằng phép so thời gian hằng.

**Chống dò khoá.** Request có `X-Api-Key` sai tính vào hạn mức đăng nhập theo IP (cùng giới hạn với `POST /api/auth/login`); vượt hạn mức → 429 `rate_limited`. Request có khoá đúng dùng hạn mức API theo tài khoản như người đăng nhập.

**Nhật ký** (mục 7):
- `auth.apikey.failed`: mỗi lần khoá bị từ chối, kèm IP, path, lý do (chỉ trong nhật ký, không trả cho người gọi). Không ghi khoá hay hash.
- `auth.apikey`: lần đầu mỗi khoá được dùng **từ mỗi IP** trong mỗi 10 phút (theo `AuditLog.ViewDedupWindow`), kèm tên khoá, IP.
- Nhật ký xem số liệu (`view.workforce`, `view.finance`) chống lặp riêng cho khoá: lần xem bằng khoá luôn có dòng riêng, không gộp với lần xem bằng cookie của cùng tài khoản. Thao tác ghi (POST/PUT/DELETE) bằng khoá ghi nhật ký như thao tác của tài khoản `UserName`, `actor` = `UserName`, thêm `apiKey: <Name>` vào chi tiết.

**Test bắt buộc (v1.18):**

| # | Test |
|---|---|
| 1 | Khoá đúng: GET số liệu mọi màn, `GET /api/auth/me` trả đủ quyền, POST đồng bộ và POST quản trị chạy không cần XSRF |
| 2 | Khoá sai / rỗng / hết hạn / sai IP / tài khoản bị khoá / tài khoản không tồn tại → 401 `api_key_invalid`; có dòng `auth.apikey.failed` |
| 3 | Có `X-Api-Key` sai kèm cookie hợp lệ → vẫn 401 (không rơi về cookie) |
| 4 | Không có header: cookie, XSRF (POST thiếu token → 400), `must_change_password` y như cũ |
| 5 | Dò khoá: vượt hạn mức đăng nhập theo IP → 429 |
| 6 | Cấu hình sai → khởi động lỗi; `ApiKeys` trống → 401 |
| 7 | `/api/me/filters` bằng khoá lưu dưới tài khoản `UserName`; nhật ký ghi `actor` = `UserName` kèm tên khoá |
| 8 | Khoá đúng gọi login / logout / change-password → 403, phiên web của tài khoản vẫn dùng được; xem Nhân sự bằng cookie rồi bằng khoá (cùng IP) → 2 dòng `view.workforce` |

**Triển khai sau reverse proxy:** chưa bật ForwardedHeaders thì IP thấy được là IP của proxy: `AllowedIps` mất tác dụng và dò khoá dồn chung hạn mức đăng nhập của mọi người. Khi bật phải khai `KnownProxies`/`KnownNetworks`, không để trống (nếu không, `X-Forwarded-For` giả lách được `AllowedIps`).

## 20. Điều hành Container và Điều hành Ô tô (v1.19)

Bố cục theo trang mẫu Trung tâm ĐHKT (4 ảnh user gửi 21/12/2026), phong cách giao diện của dashboard này. Module Container và RoRo cũ giữ nguyên. Hàng bách hoá (hàng rời) không làm. Khảo sát dữ liệu: `plans/261221-1500-dhkt-dieu-hanh/khao-sat-du-lieu.md`.

**Nguyên tắc số liệu (user chốt 21/12/2026):** tính từ bản chép thô ở DB local, không đọc TOS. Không thêm luật làm sạch: tàu "đang ở cầu" = có `BerthDate`, chưa có `ATD`; xe "trong cảng" = có `TimeIn`, chưa có `TimeOut`; cont/xe "trong bãi" = `CMStatus` là `S` hoặc `Z`, có `DateIn`, chưa có `DateOut` (v1.29). DB test có hồ sơ chưa đóng nên số có thể vô lý; chấp nhận. Sức chứa bãi ô tô tính từ `RORO_BLOCK` (v1.29). Kế hoạch, định mức: nhập tay (20.5); chưa nhập thì số liên quan là null, FE ghi "Chưa nhập kế hoạch" / "Chưa nhập định mức".

### 20.1 Chép thô thêm (migration Port, idempotent)
| Bảng `tos.*` | Thêm cột (nullable, kiểu như TOS) |
|---|---|
| `QUAYJOB` | `DMethod_CD`, `StartDate` |
| `GATE_MONITOR` | `TruckNo`, `CntrNo`, `CJMode_CD`, `cBlock`, `cBay`, `cRow`, `cTier`, `EQU_NO` |
| `CNTR_DETAILS` | `CntrNo`, `ISO_SZTP`, `CARGO_TYPE`, `OprID`, `Status`, `cBlock` |
| `RORO_CARGO_DETAILS` | `Manufacturer`, `DateIn`, `DateOut` |
| `VESSEL_SCHEDULE` (chốt 21/12, bổ sung) | `DIS_QTY`, `LOAD_QTY`, `ETC` — TOS test trống ở mọi chuyến; làm sẵn để prod có số thì hiện. Bảng danh mục nên tự chép lại khi cột khác |
| `BLOCK` (bảng mới, chép cả bảng như danh mục, khoá `rowguid`) | `rowguid`, `BLOCK`, `CAPACITY`, `RFPLUG_NO`, `IS_VIRTUAL`, `update_time` |

Sau migration, lần đồng bộ kế tiếp phải chép lại đủ lịch sử 4 bảng có cột mới (dòng cũ đang trống cột mới): đặt lại mốc `copiedThrough` của các bảng đó, đọc theo trang 5.000 dòng như 12.1 (v1.17). `VESSEL_SCHEDULE`, `RORO_QUAYJOB` không chép lại. **Dòng đang mở của `CNTR_DETAILS` (chốt 21/12 sau khi MODRIC phát hiện):** bảng này chép theo `DateOut` nên cont chưa ra bãi (`DateOut IS NULL`, TOS test 24.409 dòng) không bao giờ về local. Mỗi lần đồng bộ thành công chép thêm **toàn bộ** dòng `DateOut IS NULL` như ảnh chụp (đọc theo trang 5.000 dòng): trong cùng transaction, xoá các dòng local có `DateOut IS NULL` rồi ghi ảnh chụp mới; dòng đã có `DateOut` vẫn theo luật cũ. Cont đã ra bãi sau đó được chép lại theo `DateOut` như thường.
### 20.1b Chép thô thêm (v1.28, migration Port `TosRawMoreV128`, idempotent)
Chỉ chép về, chưa dùng trong câu tính số (riêng `CMStatus`, danh mục `CARGO_TYPE` và `RORO_BLOCK` đã dùng cho tồn bãi từ v1.29; còn chờ anh em TOS chốt loại bãi, kế hoạch xuất, Local Size).

| Bảng `tos.*` | Thêm (nullable, kiểu như TOS) | Cách chép |
|---|---|---|
| `QUAYJOB` | `CntrNo`, `CARGO_TYPE`, `cMaLoaiPT1`, `DMethod_OUT_CD` | Như cũ; chép lại lịch sử 1 lần |
| `CNTR_DETAILS` | `CMStatus`, `LocalSZPT`, `CJMode_CD` | Như cũ, kể cả ảnh chụp dòng `DateOut IS NULL`; chép lại lịch sử 1 lần |
| `RORO_CARGO_DETAILS` | `CMStatus`, `cBlock` | Danh mục, tự chép lại khi cột khác |
| `VESSELS` (mới) | `ShipID`, `ShipName`, `VESSEL_TYPE`, `IsROROVessel`, `update_time` | Danh mục, chép cả bảng |
| `RORO_BLOCK` (mới) | khoá, tên khối, `MXBAY`, `MXROW`, `update_time` | Danh mục |
| `RORO_MNF_LD` (mới) | `rowguid`, `ShipKey`, `CargoClass`, `Manufacturer`, `VINNo`, `update_time` | Danh mục |
| `CARGO_TYPE` (mới) | mã, diễn giải | Danh mục |
| `EQUIPMENTS` (mới) | `EQU_NO`, loại, tên | Danh mục |

Tên cột chính xác của bảng mới theo TOS (kiểm `INFORMATION_SCHEMA` trên RTC_TEST); bảng không có `update_time` thì so cả dòng như danh mục khác. `CMStatus`: I Incoming, O Outgoing, S Stacking, D Delivered, B Baplie Reserved, R Reserved, Z Remarshalling (theo chú thích thủ tục TOS `APIService_BigData_VanHanh_contOps`).

Biển số (`TruckNo`) là dữ liệu cá nhân: chỉ ra khỏi API với quyền `opc.scope.plate`.

### 20.2 Mã quyền (thêm vào 4.1)
| Module | Màn (tab) | Mã gốc | Tên hiển thị | V | X |
|---|---|---|---|---|---|
| `opc` Điều hành Container | Hiện tại (`opc_now`) | `opc.now_summary` | Chỉ tiêu hiện tại | ✓ | |
| | | `opc.now_vessels` | Tàu đang khai thác tại cầu | ✓ | ✓ |
| | | `opc.now_compare` | So sánh hiện tại và bình quân | ✓ | ✓ |
| | | `opc.now_trucks` | Xe trong cảng quá chuẩn | ✓ | ✓ |
| | | `opc.now_occupancy` | Tỷ lệ lấp đầy bãi | ✓ | ✓ |
| | | `opc.now_stock_type` | Tồn bãi theo loại hàng | ✓ | ✓ |
| | | `opc.now_stock_line` | Tồn bãi theo hãng tàu | ✓ | ✓ |
| | Định kỳ (`opc_period`) | `opc.pd_summary` | Chỉ tiêu kỳ | ✓ | |
| | | `opc.pd_plan` | Sản lượng thực tế và kế hoạch | ✓ | ✓ |
| | | `opc.pd_lines` | Tỷ lệ sản lượng theo hãng | ✓ | ✓ |
| | | `opc.pd_productivity` | Năng suất nhập, xuất, bình quân | ✓ | ✓ |
| | | `opc.pd_cy` | Tỷ lệ CY / Shipside | ✓ | ✓ |
| `opr` Điều hành Ô tô | Hiện tại (`opr_now`) | `opr.now_summary` | Chỉ tiêu hiện tại | ✓ | |
| | | `opr.now_vessels` | Tàu đang làm hàng | ✓ | ✓ |
| | | `opr.now_occupancy` | Tỷ lệ lấp đầy bãi ô tô | ✓ | ✓ |
| | | `opr.now_stock_maker` | Tồn bãi theo hãng xe | ✓ | ✓ |
| | | `opr.now_compare` | Năng suất hiện tại và bình quân | ✓ | ✓ |
| | Định kỳ (`opr_period`) | `opr.pd_summary` | Chỉ tiêu kỳ | ✓ | |
| | | `opr.pd_plan` | Sản lượng thực tế và kế hoạch | ✓ | ✓ |
| | | `opr.pd_makers` | Sản lượng và tỷ trọng theo hãng xe | ✓ | ✓ |

Mã ngoài cây: `opc.scope.plate` "Xem biển số xe" (nhóm Điều hành Container); `data.targets` "Kế hoạch và định mức" (nhóm Dữ liệu). Không mã mới nào bắt đầu bằng `admin:`. Danh mục: 52 + 38 = **90 mã**.

- Màn, module, `tabs`, `modules` theo luật 4.2. Thứ tự `tabs`: `overview, throughput, roro, operations, opc_now, opc_period, opr_now, opr_period, workforce, finance`; `modules`: `container, roro, opc, opr, finance, hr`.
- **Migration Auth:** vai trò đang có `container.tp_summary.view` được thêm mọi mã `opc.*` (view, export) và `opc.scope.plate`; vai trò có `roro.rr_summary.view` được thêm mọi mã `opr.*`; vai trò hệ thống được thêm `data.targets`. `INSERT … WHERE NOT EXISTS`, đặt `ConcurrencyStamp` mới. Vai trò mẫu (4.5) theo đúng luật này. Down xoá các mã mới.

### 20.3 Chế độ Định kỳ: `GET /api/dashboard/opc_period`, `/api/dashboard/opr_period`
Như mục 8 và 15 (kỳ, so sánh, độ phủ, lọc theo quyền, `actions`, In/PDF, Yêu thích, Bộ lọc). FE chỉ đưa 4 nút Tuần, Tháng, Quý, Năm; server nhận mọi kiểu kỳ ở 15.1.

**Kế hoạch của một khoảng** = tổng kế hoạch tháng (20.5), tháng chỉ phủ một phần thì lấy kế hoạch tháng × số ngày phủ ÷ số ngày của tháng (**phân bổ đều theo ngày**, ghi ở `formula`/`note`). Thiếu kế hoạch của bất kỳ tháng nào chạm khoảng → null.

**Năng suất theo tác nghiệp** (dùng ở `pd_productivity`, `opr` và chế độ Hiện tại): với mỗi chuyến, số lần tác nghiệp ÷ số giờ từ lần đầu tới lần cuối của chính các tác nghiệp đó; gộp nhiều chuyến = Σ lần ÷ Σ giờ. Chuyến có < 2 lần hoặc 0 giờ không tính. Nhập = `DS`, Xuất = `LD`, Bình quân = mọi tác nghiệp tính sản lượng. Lấy tác nghiệp có ngày trong khoảng (`basis = workDate` cho số này, bất kể kiểu kỳ).

| Tab | KPI (`*.pd_summary`) | Báo cáo |
|---|---|---|
| `opc_period` | `teu` (như 12.2), `teu_plan` (kế hoạch TEU), `teu_plan_pct` (% hoàn thành = `teu` ÷ kế hoạch × 100), `bph` (như 12.2), `truck_turnaround` (như 12.2) | `pd_plan`: kind `plan-vs-actual`, ô theo 15.4; series `actual` (TEU), `plan` (kế hoạch, role `plan`), `ratio` (% hoàn thành, role `ratio`, unit %); null khi thiếu. `pd_lines`: kind `donut`, sản lượng TEU theo `OprID`, đủ mọi hãng giảm dần (FE gộp Top 5 + "Khác"). `pd_productivity`: kind `bar`, `categories = ["Nhập","Xuất","Bình quân"]`, moves/h, `thresholds = [{label:"Định mức", value}]` khi có định mức `container_bph`. `pd_cy`: kind `donut`, lần tác nghiệp dỡ/xếp theo `DMethod_CD`: "Qua bãi (CY)" = `TAU-BAI`, "Giao thẳng (Shipside)" = `TAU-XE`, "Khác" = còn lại; series `table` liệt kê từng mã gốc |
| `opr_period` | `roro_units` (như 12.2), `roro_plan`, `roro_plan_pct`, `roro_uph` (năng suất xe/h theo tác nghiệp), `roro_yard_avg` (tồn bãi bình quân: trung bình theo ngày của số xe trong bãi lúc 23:59) | `pd_plan`: như `opc`, đơn vị xe. `pd_makers`: kind `donut`, số xe đã làm (`RORO_QUAYJOB` nối `RORO_CARGO_DETAILS.Manufacturer`), đủ mọi hãng giảm dần; hãng trống → "Chưa rõ" |

### 20.4 Chế độ Hiện tại: `GET /api/live/{tab}`, `tab` = `opc_now` | `opr_now`
Kiểm như mục 8 (401, 403 `must_change_password`, 404 tab lạ, 403 `forbidden_tab`). Không có tham số kỳ. **`asOf`** = giờ của lần đồng bộ thành công gần nhất (giờ Việt Nam); chưa đồng bộ → mọi số null, mảng rỗng. Thời gian "đã ở" tính tới `asOf`. FE ghi "Số liệu lúc HH:mm dd/MM" và tự tải lại mỗi 5 phút.

```json
// LiveDto
{ "tab": "opc_now", "asOf": "2026-12-21T09:00:00+07:00", "lastSyncAt": "…",
  "kpis": [KpiValueDto],            // *.now_summary; previous = null; target = định mức (targetLabel "Định mức") hoặc null
  "vessels": [LiveVesselDto] | null, // *.now_vessels
  "trucks": LiveTrucksDto | null,    // opc.now_trucks
  "reports": [ReportDto] }           // các thẻ còn lại, có actions như mục 8
// LiveVesselDto
{ "shipKey", "shipId", "voyage", "operator", "berth", "berthDate", "lastMove",
  "discharged", "loaded", "total": null | n, "remaining": null | n,
  "dischargePlan": null | n, "loadPlan": null | n, "etc": null | "…",  // (bổ sung 21/12) container: DIS_QTY, LOAD_QTY (>0, không thì null), ETC; RoRo: số dòng chi tiết theo chiều (CargoClass 1 = nhập, 3 = xuất) hoặc null
  "productivity": null | n, "norm": null | n, "status": "ok" | "slow" | "none" }
// LiveTrucksDto
{ "thresholdMinutes": null | n, "total": n, "showPlate": bool,
  "rows": [{ "truckNo": null | "15C-…", "operation", "cntrNo", "location", "equipment", "timeIn", "minutes" }] }
```

| Tab | Khối | Định nghĩa |
|---|---|---|
| `opc_now` | KPI | `now_disch_bph`, `now_load_bph`, `now_bph`: năng suất theo tác nghiệp (20.3) của các tàu đang ở cầu, nhập/xuất/bình quân, moves/h, `target` = định mức `container_bph`. `now_truck_minutes`: thời gian xe qua cổng bình quân (phút) của lượt có `TimeOut` trong ngày (giờ VN) của `asOf`, cùng luật loại như `truck_turnaround`; `target` = `gate_minutes` |
| | `vessels` | Tàu đang ở cầu có ≥ 1 tác nghiệp container; `discharged`/`loaded` = số `DS`/`LD` đã làm; `total`, `remaining` = null (TOS không có số kế hoạch tàu); `productivity` = năng suất theo tác nghiệp của tàu; `status` = `ok` nếu ≥ định mức, `slow` nếu thấp hơn, `none` khi thiếu định mức hoặc năng suất. Sắp `berthDate` giảm dần |
| | `trucks` | Xe trong cảng ở `asOf` có số phút ≥ `gate_minutes`; thiếu định mức thì mọi xe trong cảng và `thresholdMinutes = null`. Sắp số phút giảm dần. (v1.30) Tối đa 200 dòng cho nhóm dưới 24 giờ và 200 dòng cho nhóm từ 24 giờ, để xe trong ngày không bị các lượt chưa ghi giờ ra đẩy khỏi danh sách; `total` = tổng số. `truckNo` chỉ có khi có `opc.scope.plate` (`showPlate`), không thì null. `location` = `cBlock`-`cBay`-`cRow`-`cTier` (bỏ phần trống), `operation` = `CJMode_CD` |
| | `now_compare` | 2 báo cáo kind `bar` cùng mã quyền `opc.now_compare`: `now_compare_bph` (moves/h) và `now_compare_gate` (phút). `categories = ["Hiện tại","BQ tuần","BQ tháng","BQ quý","BQ năm"]`: hiện tại = KPI ở trên; BQ = cùng công thức trên tuần/tháng/quý/năm chứa ngày `asOf` (tới `asOf`). `thresholds` = định mức |
| | `now_occupancy` | kind `gauge`: series `actual` 1 giá trị = TEU trong bãi ÷ Σ `CAPACITY` (block `IS_VIRTUAL = 0`) × 100. TEU theo ký tự đầu `ISO_SZTP` như 12.2. Series `table`: TEU trong bãi, sức chứa (ô 20'), số cont, số cont quá 90 ngày |
| | `now_stock_type` | (v1.29) kind `hbar`: mỗi mã `CNTR_DETAILS.CARGO_TYPE` là 1 loại, không gộp nhóm. Nhãn `mã · CARGO_TYPE.Description`; mã không có trong danh mục, hoặc diễn giải trống/trùng mã → chỉ ghi mã; trống → "Chưa rõ". Chỉ loại đang có tồn, giảm dần theo số cont |
| | `now_stock_line` | kind `hbar`, số cont trong bãi theo `OprID`, đủ mọi hãng giảm dần |
| `opr_now` | KPI | `now_uph`: năng suất xe/h theo tác nghiệp của tàu RoRo đang ở cầu, `target` = `roro_uph`. `now_yard_units`: số xe trong bãi |
| | `vessels` | Tàu đang ở cầu có ≥ 1 dòng `RORO_CARGO_DETAILS`; `total` = số dòng chi tiết của chuyến; `discharged`/`loaded` = số xe đã làm (`RORO_QUAYJOB` `DS`/`LD` nối chi tiết); `remaining` = `total` − đã làm (≥ 0) |
| | `now_occupancy` | kind `gauge`: số xe trong bãi ÷ Σ (`RORO_BLOCK.MXBAY × MXROW`) × 100 (v1.29); chưa có block hoặc tổng = 0 → null, series `table` vẫn có số xe |
| | `now_stock_maker` | kind `hbar`, số xe trong bãi theo `Manufacturer` ("Chưa rõ" khi trống) |
| | `now_compare` | kind `bar` như `opc` (xe/h), `thresholds` = `roro_uph` |

**Id báo cáo và KPI (chốt sau FE, 21/12):** id báo cáo = mã gốc 20.2 thay `.` bằng `_`, có tiền tố module để không trùng giữa 2 module (Yêu thích lưu theo id): `opc_now_vessels`, `opc_now_trucks`, `opc_now_occupancy`, `opc_now_stock_type`, `opc_now_stock_line`, `opc_now_compare_bph`, `opc_now_compare_gate`, `opc_pd_plan`, `opc_pd_lines`, `opc_pd_productivity`, `opc_pd_cy`, `opr_now_vessels`, `opr_now_occupancy`, `opr_now_stock_maker`, `opr_now_compare`, `opr_pd_plan`, `opr_pd_makers`. Mã KPI giữ như bảng trên (`teu_plan`, `now_bph`, …, không trùng giữa 2 module).
- `opc_now_stock_type`: kind `hbar` (v1.29), series `actual` = số cont theo mã; TEU là series `table` (chỉ ở bảng) — không cộng cont với TEU.
- `plan-vs-actual`: % hoàn thành không vẽ trục phải (một trục giá trị); có ở tooltip, bảng, ô KPI.
- Tự tải lại 5 phút ở chế độ Hiện tại và Chế độ TV là ngoại lệ có chủ đích của luật "không tự làm mới" trong báo cáo UX mục 4.

**Chi tiết tính (chốt theo code, 21/12):** container chỉ dùng tác nghiệp `DS`/`LD` đã xong (`Job_Status = C`), tàu ở cầu cần ≥ 1 tác nghiệp như vậy; RoRo tính mọi tác nghiệp đã xong, `remaining` = `total` − DS − LD (≥ 0); `opr_pd_makers` theo kỳ ghi nhận, `opc_pd_cy` theo ngày tác nghiệp; kế hoạch không phụ thuộc độ phủ đồng bộ; xe trong cảng thêm `TimeIn ≤ asOf`; BQ tuần/tháng/quý/năm của năng suất tính tới hết ngày `asOf`, của thời gian xe tới giờ `asOf`; `/api/live` dùng chung hạn mức với `/api/dashboard`; KPI có định mức đã nhập: `targetSource = "manual"`, chưa nhập: null; PUT targets không đổi ô nào vẫn ghi 1 dòng nhật ký "Năm N: Không đổi".

**Bộ nhớ tạm (chốt 21/12):** số của `/api/live/*` chỉ đổi khi có lần đồng bộ thành công mới hoặc khi lưu kế hoạch/định mức (20.5). Server tính một lần rồi giữ trong bộ nhớ theo khoá (`lastSyncAt`, phiên bản kế hoạch/định mức); khối nào trả cho ai vẫn lọc theo quyền của từng người như trước (bộ nhớ giữ số đã tính, không giữ response đã lọc). Đổi mốc đồng bộ hoặc lưu kế hoạch → tính lại. Chỉ đúng khi chạy 1 instance (như `AccountLocks`).

Nhật ký: không ghi lần xem (không có số lương, tài chính). Kind mới cho FE: `plan-vs-actual`, `donut`, `bar`, `gauge`. Excel/PDF của thẻ như 17.4; danh sách xe xuất theo đúng cột người xem thấy (không có biển số nếu thiếu `opc.scope.plate`).

### 20.5 Kế hoạch và định mức (nhập tay)
Bảng `port.OpsTargets` (`Key`, `Year`, `Month`, `Value`, `UpdatedBy`, `UpdatedAt`; duy nhất theo `Key, Year, Month`).

| `Key` | Loại | Đơn vị | Theo |
|---|---|---|---|
| `container_teu_plan` | Kế hoạch | TEU | tháng (`Year`, `Month` 1–12) |
| `roro_units_plan` | Kế hoạch | xe | tháng |
| `container_bph` | Định mức năng suất container | moves/h | chung (`Year = 0`, `Month = 0`) |
| `gate_minutes` | Chuẩn thời gian xe qua cảng | phút | chung |
| `roro_uph` | Định mức năng suất ô tô | xe/h | chung |

| Method, path | Quyền | Request | Response |
|---|---|---|---|
| `GET /api/targets?year=2026` | `data.targets` | | `{ "year", "plans": { "container_teu_plan": [12 số hoặc null], "roro_units_plan": [...] }, "norms": { "container_bph": n|null, … }, "updatedAt", "updatedBy" }` |
| `PUT /api/targets` | `data.targets`, XSRF | cùng dạng (một năm) | 200 như GET |

- Validate: số ≥ 0, ≤ 10.000.000, tối đa 2 chữ số thập phân; null = xoá. Sai → 400 `errors.<key>`. Năm 2020–2100.
- Nhật ký `targets.update` (nhãn "Sửa kế hoạch và định mức"), `detail` ghi các ô đổi (cũ → mới).
- Số ở màn Điều hành đổi ngay sau khi lưu (không cần đồng bộ).
- Route FE `/quan-tri/ke-hoach` "Kế hoạch và định mức", cần `data.targets`; trong menu quản trị sau "Đồng bộ".

### 20.6 Route frontend
| Đường dẫn | Màn | Điều kiện |
|---|---|---|
| `/dieu-hanh/container` | Chuyển sang `/dieu-hanh/container/hien-tai` hoặc `/dinh-ky` (màn đầu tiên xem được) | `opc_now` hoặc `opc_period` |
| `/dieu-hanh/container/hien-tai`, `/dieu-hanh/container/dinh-ky` | Điều hành Container | tab `opc_now`, `opc_period` |
| `/dieu-hanh/o-to`, `/dieu-hanh/o-to/hien-tai`, `/dieu-hanh/o-to/dinh-ky` | Điều hành Ô tô | tương tự với `opr_*` |

- Thanh trên màn: 2 tab module (Container, Ô tô) chỉ hiện module xem được; công tắc "Hiện tại (Điều hành ngày)" / "Định kỳ" (chỉ hiện chế độ xem được); ở Định kỳ có nút Tuần, Tháng, Quý, Năm; nút **Chế độ TV**: ẩn menu và khung, toàn màn hình, chữ lớn hơn, tự tải lại mỗi 5 phút, `Esc` để thoát.
- Menu: 2 mục "Điều hành Container", "Điều hành Ô tô" sau "RoRo".

### 20.7 Test bắt buộc (v1.19)
| # | Test |
|---|---|
| 1 | Migration Auth: vai trò có `container.tp_summary.view` nhận đủ `opc.*` và `opc.scope.plate`; `roro.rr_summary.view` nhận `opr.*`; vai trò hệ thống nhận `data.targets`; chạy lại không trùng |
| 2 | Lọc theo quyền: thiếu mã nào thì khối đó không có trong response (`/api/live/*`, `/api/dashboard/op*_period`); thiếu màn → 403 `forbidden_tab` |
| 3 | Biển số: không có `opc.scope.plate` → mọi `truckNo` null, `showPlate = false` (kể cả trong Excel) |
| 4 | Số Hiện tại trên dữ liệu giả: tàu ở cầu, năng suất theo tác nghiệp, xe quá chuẩn, lấp đầy bãi, tồn theo loại/hãng, tàu RoRo `total`/`remaining` đúng như tính tay |
| 5 | Kế hoạch: phân bổ theo ngày cho tuần cắt ngang 2 tháng; thiếu một tháng → null; % hoàn thành |
| 6 | `PUT /api/targets`: thiếu quyền 403, thiếu XSRF 400, giá trị sai 400, ghi nhật ký, số ở màn Điều hành đổi ngay |
| 7 | Chép thô: cột mới có giá trị sau đồng bộ; mốc của 4 bảng được đặt lại để chép lại lịch sử một lần; bảng `BLOCK` chép đủ |

## 21. Quản lý vào ra (v1.20, Đang phát triển; **thay bởi mục 22 từ v1.21**)

> v1.21: mã quyền 21.2, test 21.5 và migration `GatePermissionsV120` giữ làm lịch sử; danh mục hiện hành, endpoint và route ở mục 22. Mục 21.3 (`/api/dashboard/gate`, `/api/live/gate` trả 404) vẫn đúng: số liệu vào ra đi qua `/api/gate/*`, không qua `/api/dashboard`. Route `/vao-ra` không còn là trang "Đang phát triển" (22.5).

Module mới cho vào ra cổng cảng. Chưa có nguồn số liệu: có mã quyền và màn để admin phân quyền trước, FE hiện trang "Đang phát triển". Không có số giả.

### 21.1 Module, màn
- Module `gate` "Quản lý vào ra", 1 màn, tab `gate` "Quản lý vào ra". Khác `bulk`: `bulk` không có mã nào; `gate` có mã và có màn, `status` trên cây quyền không phải `coming_soon`.

### 21.2 Mã quyền (thêm vào 4.1)
| Module | Màn (tab) | Mã gốc | Tên hiển thị | V | X |
|---|---|---|---|---|---|
| `gate` Quản lý vào ra | Quản lý vào ra (`gate`) | `gate.gt_summary` | Chỉ tiêu | ✓ | |
| | | `gate.gt_trucks` | Xe vào ra cổng | ✓ | ✓ |
| | | `gate.gt_containers` | Container vào ra cổng | ✓ | ✓ |

Danh mục: 90 + 5 = **95 mã**. Trên cây, module `gate` đứng sau `opr`, trước `bulk`.

- Màn, `tabs`, `modules` theo luật 4.2 (có ít nhất 1 mã `gate.*.view` thì có tab `gate`, module `gate`; v1.26: không vì thế mà có `overview`). Thứ tự `tabs`: `overview, throughput, roro, operations, opc_now, opc_period, opr_now, opr_period, gate, workforce, finance`; `modules`: `container, roro, opc, opr, gate, finance, hr`.
- **Migration Auth `GatePermissionsV120`:** vai trò đang có `container.tp_summary.view` được thêm mọi mã `gate.*` (view, export). Như v1.19: mã chép cứng, so collation nhị phân, `INSERT … WHERE NOT EXISTS`, vai trò được thêm mã nhận `ConcurrencyStamp` mới. Down xoá mọi mã `gate.*`. Vai trò mẫu (4.5) theo đúng luật này: Ban Giám đốc, Khai thác.

### 21.3 Endpoint
- `GET /api/dashboard/gate`: chưa có handler, trả **404 `not_found` "Không có màn 'gate'."** như màn lạ, cho mọi người (trước bước kiểm quyền). `GET /api/live/gate`: 404 như màn lạ. Khi có số liệu: thêm handler, endpoint trả 200/403 như màn khác (đổi contract lúc đó).

### 21.4 Route frontend
| Đường dẫn | Màn | Điều kiện |
|---|---|---|
| `/vao-ra` | Quản lý vào ra: trang "Đang phát triển", không gọi `/api/dashboard/gate` | tab `gate` |

- Menu: mục "Quản lý vào ra" sau "Điều hành Ô tô", hiện khi `me.modules` có `gate`.

### 21.5 Test bắt buộc (v1.20)
| # | Test |
|---|---|
| 1 | Cây quyền có module `gate` sau `opr` với 3 nút; mã `gate.*` có trong danh mục |
| 2 | Migration Auth: vai trò có `container.tp_summary.view` nhận đủ `gate.*`; vai trò khác không; chạy lại không trùng; Down xoá `gate.*` |
| 3 | `me.tabs`, `me.modules` có `gate` đúng thứ tự |
| 4 | `/api/dashboard/gate`: 404 `not_found` với cả người có và không có quyền |

## 22. Quản lý vào ra: ghi lượt bằng CCCD (v1.21)

Bảo vệ ở cửa ra vào ghi lượt người vào/ra: nhập tay, hoặc chụp ảnh CCCD để trình duyệt đọc mã QR rồi tự điền (sửa được). Có tra lịch sử theo CCCD và thống kê cơ bản. **Độc lập TOS và biển số xe.** Ảnh CCCD không gửi lên server và không lưu; server chỉ nhận các trường chữ.

### 22.1 Dữ liệu (schema `gate`, DbContext riêng `GateDbContext`)
Bảng `gate.Passes`, mỗi dòng 1 lượt:

| Cột | Kiểu | Ghi chú |
|---|---|---|
| `Id` | bigint identity | |
| `IdNumber` | varchar(12) | Số giấy: CCCD đúng 12 chữ số; CMND (v1.27) 9 hoặc 12 chữ số |
| `DocType` | varchar(4) | v1.27: `CCCD` hoặc `CMND`, NOT NULL, mặc định `CCCD` |
| `FullName` | nvarchar(100) | |
| `DateOfBirth` | date null | |
| `Gender` | nvarchar(10) null | `"Nam"` hoặc `"Nữ"` |
| `Direction` | varchar(3) | `"in"` hoặc `"out"` |
| `Note` | nvarchar(500) null | Lý do vào/ra |
| `At` | datetimeoffset | Giờ server lúc lưu (UTC). Client không gửi giờ |
| `RecordedBy` | nvarchar(64) | Tên đăng nhập người ghi |
| `EditReason` | nvarchar(500) null | v1.24: lý do lần sửa gần nhất |
| `EditedBy` | nvarchar(256) null | v1.24: người sửa gần nhất |
| `EditedAt` | datetimeoffset null | v1.24: giờ server lúc sửa gần nhất (UTC) |

Chỉ mục `(IdNumber, At)`, `(At)`. Không lưu địa chỉ. Lượt đã ghi không xoá qua API; v1.24 sửa được qua `PUT` (mục 22.4), migration Gate `GateEditV124`.

**v1.27** migration Gate `GateDocTypeV127`: thêm `DocType` varchar(4) NOT NULL default `'CCCD'`, dòng cũ nhận `CCCD`. Down: xoá cột. Không gộp lượt của một người giữa số CMND và số CCCD: mọi thống kê, `last`, tra cứu tính theo `IdNumber` như cũ.

**v1.25 bảng `PassEdits`** (migration Gate `GatePassEditsV125`): `Id` bigint identity, `PassId` bigint FK → `Passes` (cascade), `Reason` nvarchar(500), `EditedBy` nvarchar(256), `EditedAt` datetimeoffset, `Changes` nvarchar(4000) (JSON mảng chuỗi `tên: 'cũ' → 'mới'`, như nhật ký). Chỉ mục `(PassId, EditedAt)`. Ghi cùng giao dịch với lần sửa. Migration chép các lượt đã sửa trước v1.25 thành 1 dòng (lý do/người/giờ gần nhất, `Changes` rỗng).

### 22.2 Mã quyền (thay 21.2)
| Module | Màn (tab) | Mã | Tên hiển thị | V | X |
|---|---|---|---|---|---|
| `gate` Quản lý vào ra | Quản lý vào ra (`gate`) | `gate.gt_history` | Lịch sử vào ra | ✓ | ✓ |
| | | `gate.gt_stats` | Thống kê vào ra | ✓ | ✓ |
| | (mã thao tác của module, như `opc.scope.plate`) | `gate.scan` | Ghi lượt vào ra | | |

- Màn `gate` không có nút `*_summary` (không có KPI/cảnh báo).
- Trên cây quyền (`GET /api/admin/permissions`) `gate.scan` nằm ở `scope` của module `gate`. Thứ tự danh mục: `gate.gt_history.view, gate.gt_history.export, gate.gt_stats.view, gate.gt_stats.export, gate.scan`.
- Danh mục: 95 − 5 + 5 = **95 mã**.
- Luật 4.2: có `gate.scan` (dù không có mã `.view` nào) thì `me.tabs` có `gate` và `me.modules` có `gate`, nhưng không vì thế mà có `overview`.
- **Migration Auth `GateCccdV121`** (khuôn như `GatePermissionsV120`: mã chép cứng, so collation nhị phân, `INSERT … WHERE NOT EXISTS`, vai trò bị đổi mã nhận `ConcurrencyStamp` mới):
  - vai trò đang có bất kỳ mã `gate.gt_summary.*`, `gate.gt_trucks.*`, `gate.gt_containers.*` nhận đủ `gate.gt_history.view/export`, `gate.gt_stats.view/export`;
  - xoá 5 mã cũ khỏi mọi vai trò;
  - vai trò hệ thống (`IsSystem`) nhận thêm `gate.scan`.
  - Down: vai trò có `gate.gt_history.*` hoặc `gate.gt_stats.*` nhận lại 5 mã v1.20; xoá `gate.gt_history.*`, `gate.gt_stats.*`, `gate.scan` khỏi mọi vai trò.
- Vai trò mẫu (4.5): Ban Giám đốc, Khai thác có `gate.gt_history.*`, `gate.gt_stats.*`; Quản trị hệ thống thêm `gate.scan`; thêm vai trò mẫu **"Bảo vệ"** chỉ có `gate.scan`.

### 22.3 Giờ, ngày
- `at` trả ISO 8601 UTC (`…Z`) như mọi thời điểm khác.
- Ngày (`from`, `to`, `byDay[].date`, `dateOfBirth`) là `yyyy-MM-dd`, theo giờ Việt Nam (+07:00): ngày `D` = `[D 00:00+07, D+1 00:00+07)`.

### 22.4 Endpoint
Mọi endpoint: cookie phiên (hoặc `X-Api-Key`, mục 19), POST cần XSRF header như các API khác, rate limit `api`. Thiếu phiên: 401 `unauthenticated`; thiếu quyền: 403 `forbidden`. Lỗi dữ liệu: 400 `validation` với `errors` theo tên trường.

**`POST /api/gate/passes`** — cần `gate.scan`.

Body:
```json
{ "idNumber": "001090012345", "fullName": "Nguyễn Văn A", "dateOfBirth": "1990-05-01", "gender": "Nam", "direction": "in", "note": "Giao hàng" }
```

| Trường | Luật |
|---|---|
| `docType` | v1.27. Tuỳ chọn, `"CCCD"` hoặc `"CMND"`; không gửi hoặc `null` = `"CCCD"`; giá trị khác: 400 `docType` |
| `idNumber` | Bắt buộc, bỏ khoảng trắng 2 đầu; `CCCD`: đúng 12 chữ số `0-9`; `CMND` (v1.27): 9 hoặc 12 chữ số. Sai: 400 `idNumber` |
| `fullName` | Bắt buộc, 1–100 ký tự sau khi bỏ khoảng trắng 2 đầu |
| `dateOfBirth` | Tuỳ chọn, `yyyy-MM-dd`, không sau hôm nay (giờ VN), từ năm 1900 |
| `gender` | Tuỳ chọn, `"Nam"` hoặc `"Nữ"` |
| `direction` | Bắt buộc, `"in"` hoặc `"out"` (bảo vệ chọn tay, server không tự suy) |
| `note` | Tuỳ chọn, ≤ 500 ký tự; chuỗi rỗng lưu là null |

Trả **201** + `PassDto`:
```json
{ "id": 1, "idNumber": "001090012345", "fullName": "Nguyễn Văn A", "dateOfBirth": "1990-05-01", "gender": "Nam", "direction": "in", "note": "Giao hàng", "at": "2026-12-21T03:00:00Z", "recordedBy": "baove1" }
```
Không chống ghi trùng: mỗi POST là 1 lượt (bảo vệ bấm 2 lần thì có 2 lượt). Không ghi nhật ký thao tác (bảng lượt đã có `recordedBy`, `at`).

**`PUT /api/gate/passes/{id}`** (v1.24) — cần **cả** `gate.scan` **và** `gate.gt_history.view` (thiếu 1: 403). XSRF, rate limit như POST. Body như POST cộng `editReason`:
```json
{ "idNumber": "001090012345", "fullName": "Nguyễn Văn A", "dateOfBirth": "1990-05-01", "gender": "Nam", "direction": "out", "note": "Giao hàng", "editReason": "Bảo vệ chọn nhầm Vào" }
```
- Luật các trường như POST; `editReason` bắt buộc 1–500 ký tự (sau trim), thiếu/sai: 400 `editReason`. Không có `id`: 404 `not_found`.
- Thay toàn bộ trường dữ liệu (client gửi lại đủ trường): `dateOfBirth`, `gender`, `note` không gửi hoặc rỗng nghĩa là **xoá về null**, không giữ giá trị cũ. **Không đổi** `at` (giờ ghi gốc) và `recordedBy`. Ghi `editReason`, `editedBy` (người sửa), `editedAt` (giờ server). Sửa nhiều lần: ghi đè lý do mới nhất.
- Mỗi lần sửa ghi nhật ký `gate.edit`: id, CCCD, các trường đổi `tên: 'cũ' → 'mới'`, lý do.
- Trả **200** + `PassDto`.

**`GET /api/gate/passes/{id}/edits`** (v1.25) — cần `gate.gt_history.view`. 200 + mảng `{reason, editedBy, editedAt, changes: string[]}` sắp `editedAt` giảm dần (mới nhất trước); lượt chưa sửa: `[]`; không có id: 404. Không ghi nhật ký xem (đã có `view.gate_person` khi tra).

**v1.24 `PassDto`** thêm `editReason`, `editedBy`, `editedAt` (ISO UTC), cả 3 `null` khi chưa sửa. `/passes/last` không đổi.

**v1.27:** `PassDto` thêm `docType`. `PUT` nhận `docType` như POST (không gửi = `CCCD`); đổi loại giấy ghi vào nhật ký `gate.edit` và `changes` là `loại giấy: 'CCCD' → 'CMND'`. `/passes/last` trả thêm `docType`, nhận `idNumber` 9 hoặc 12 chữ số. Tra cứu: `idNumber` 9 hoặc 12 chữ số; frontend đủ 9 hoặc 12 số gửi `idNumber`, còn lại gửi `q`.

**`GET /api/gate/passes/last?idNumber=`** — cần `gate.scan`. Lượt mới nhất của CCCD đó: 200 + `{direction, at, fullName, dateOfBirth, gender}` (không trả ghi chú, người ghi, id: dữ liệu tối thiểu cho bảo vệ), không có thì **204**. `idNumber` sai dạng: 400. Dùng để form gợi ý Vào/Ra và tự điền họ tên.

**`GET /api/gate/passes?idNumber=&q=&from=&to=&page=&pageSize=`** — cần `gate.gt_history.view`. Trả `PageDto<PassDto>` (mục 14: `items, total, page, pageSize`; `pageSize` mặc định 50, tối đa 100). Sắp `at` giảm dần (cùng giờ thì `id` giảm dần). Không có `sort`/`dir`. **v1.22:** `q` tuỳ chọn (≤100 ký tự, dài hơn: 400 `q`): toàn chữ số thì tìm theo một phần số CCCD, còn lại tìm một phần họ tên không phân biệt hoa thường và dấu (collation `Vietnamese_CI_AI`). Có `idNumber` hoặc `q` thì ghi nhật ký `view.gate_person`. **v1.23:** `gender` (`Nam`/`Nữ`) và `direction` (`in`/`out`) tuỳ chọn, bỏ trống = tất cả, giá trị khác: 400. Frontend: ô "CCCD hoặc họ tên", đủ 12 số gửi `idNumber`, còn lại gửi `q`.
- `idNumber` tuỳ chọn, có thì phải đúng 12 chữ số, lọc đúng số đó.
- `from`, `to` tuỳ chọn: mặc định `to` = hôm nay, `from` = `to` − 29 ngày; tối đa 366 ngày; năm 2000–2100; `from` ≤ `to`.
- Có `idNumber`: ghi nhật ký `view.gate_person` (chi tiết: số CCCD, khoảng ngày), cùng người/nội dung/IP chỉ 1 dòng mỗi 10 phút như `view.finance`.

**`GET /api/gate/stats?from=&to=`** — cần `gate.gt_stats.view`. Khoảng ngày như trên (mặc định 30 ngày gần nhất, tối đa 366).
```json
{ "from": "2026-11-22", "to": "2026-12-21", "totalIn": 120, "totalOut": 115, "people": 40, "insideNow": 5, "avgStayMinutes": 182.5,
  "byDay": [ { "date": "2026-11-22", "in": 3, "out": 3 } ] }
```
| Trường | Cách tính |
|---|---|
| `totalIn`, `totalOut` | Số lượt `in`/`out` có `at` trong khoảng |
| `people` | Số CCCD khác nhau có lượt trong khoảng |
| `insideNow` | Số CCCD có lượt mới nhất (mọi thời điểm, không theo khoảng) là `in` |
| `avgStayMinutes` | Trong khoảng, mỗi lượt `in` ghép với lượt kế tiếp cùng CCCD nếu lượt đó là `out` (và `out` cũng trong khoảng); trung bình số phút, làm tròn 1 chữ số thập phân; không có cặp nào thì `null` |
| `byDay` | Đủ mọi ngày từ `from` tới `to` (ngày không có lượt thì 0), tăng dần |

### 22.5 Route frontend
| Đường dẫn | Màn | Điều kiện |
|---|---|---|
| `/vao-ra` | Quản lý vào ra: form ghi lượt (khi có `gate.scan`), tra lịch sử (khi có `gate.gt_history.view`), thống kê (khi có `gate.gt_stats.view`) | tab `gate` |

### 22.6 Test bắt buộc (v1.21)
| # | Test |
|---|---|
| 1 | Validate POST: từng trường sai ra 400 đúng tên trường; hợp lệ ra 201 với `at` giờ server và `recordedBy` |
| 2 | Quyền từng endpoint: không phiên 401; thiếu mã 403 (`gate.scan` không mở lịch sử/thống kê và ngược lại) |
| 3 | Thống kê đúng trên dữ liệu mẫu (tổng, người, đang ở trong, thời gian ở lại TB, đủ ngày) |
| 4 | `passes/last`: 204 khi chưa có, trả lượt mới nhất khi có |
| 5 | Tra theo CCCD ghi `view.gate_person` 1 lần trong 10 phút |
| 6 | Migration Auth `GateCccdV121`: đổi mã đúng, `gate.scan` cho vai trò hệ thống, chạy lại không trùng, Down |
| 7 | `me.tabs`/`me.modules` của người chỉ có `gate.scan`: `["gate"]`, không `overview` |
| 9 | v1.25: sửa 2 lần thì `edits` trả 2 dòng, mới trước, có `changes`; thiếu `gt_history.view`: 403; id lạ: 404 |
| 8 | Kiến trúc: module `Gate` chỉ dùng `Public` của module khác, không dùng DbContext khác |
| 10 | v1.27: CMND 9 số và 12 số hợp lệ; CCCD 9 số: 400 `idNumber`; `docType` lạ: 400 `docType`; không gửi `docType` lưu `CCCD`; PUT đổi loại giấy có trong `changes`; `last` và tra cứu nhận 9 số |
