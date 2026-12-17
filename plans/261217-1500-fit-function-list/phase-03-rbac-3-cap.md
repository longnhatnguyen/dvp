# Phase 3: Phân quyền 3 cấp (thiết kế, 17/12/2026)

Trạng thái: thiết kế xong, chờ v1.7 gộp + user chốt độ mịn. Chỉ đọc code ở nhánh tích hợp `81b6f07`.

## Mô hình
- Vẫn role claim `perm` (auth.AspNetRoleClaims); danh mục cây cố định `Auth/PermissionCatalog.cs` thay `Permissions.All`.
- Mã `<module>.<report>.<action>`; module container|roro|bulk|finance|hr; action view|detail|export; module action `*.sync`; `hr.scope.all|own` thay `tab:workforce:*`.
- Không wildcard: tick cấp module chỉ là UI, lưu thành mã lá; báo cáo mới kèm migration cấp quyền.
- Nút summary cho KPI/cảnh báo: container.tp_summary, container.op_summary, finance.fn_summary, hr.wf_summary.
- Validate: detail/export thiếu view → 400; cả hai hr.scope → 400; mã ngoài danh mục (gồm tab:*, data:sync) → 400; báo cáo hr cần scope.
- Giữ nguyên `admin:*` (luật chống leo thang dựa trên tiền tố, kể cả SQL AdminEndpoints 67–83).
- Nhóm (phase 6): auth.Groups/GroupMembers/GroupRoles, nhóm chỉ gắn vai trò; cấm vai trò admin:* qua nhóm (409 admin_role_via_group). Chức vụ chỉ hiển thị/lọc.

## Migration `Rbac3Level`
| Cũ | Mới (mỗi báo cáo view+detail+export) |
|---|---|
| tab:throughput | container.tp_summary + tp_monthly/mix/lines/calendar/calls; mọi roro.* |
| tab:operations | container.op_summary + op_productivity/vessel_time/occupancy/dwell/truck |
| tab:finance | finance.fn_summary/fn_revenue/fn_unit |
| tab:workforce:all / own | hr.scope.all / own + hr.wf_summary/wf_productivity/wf_headcount |
| data:sync | container.sync + roro.sync |
| admin:* | giữ nguyên |
Idempotent (NOT EXISTS), Down đảo ngược. Test so AccessScope cũ vs mới cho mọi vai trò mẫu và mọi tổ hợp 2 quyền cũ.

## Backend
AccessScope.Can/ReportActions/Modules; DashboardService lọc ReportSpec TRƯỚC khi Build; ReportDto.actions; KpiOwner thay HomeTab; RequireReportAction cho /reports/{id}/export|detail (id lạ 404 trước khi kiểm quyền); sync cần cả container.sync và roro.sync; MeDto thêm permissions + modules (giữ trường cũ tới v1.9).

## Frontend
role-form cây tri-state (Xem/Chi tiết/Xuất, Đồng bộ ở hàng module, Đang phát triển mờ, radio phạm vi Nhân sự); can()/visibleModules(); guard theo module; nút tải theo report.actions.

## Test bắt buộc
Chuyển quyền không thừa/thiếu; chạy migration 2 lần; response không lộ báo cáo/KPI/cảnh báo ngoài quyền (cả Tổng quan); leo thang (admin:users gán admin role, mã giả/hoa thường/khoảng trắng, export thiếu view, chỉ roro.sync gọi sync → 403, gỡ quyền ≤60s); cookie ~90 claim dưới giới hạn header.

## Rủi ro / Nếu sai, khả năng cao nhất ở đâu?
- Độ mịn: công ty có thể muốn phân quyền theo màn, không theo từng thẻ (~90 ô phải tick) → cần user duyệt cây mẫu.
- "Xuất" hiện chỉ ẩn nút (CSV dựng ở trình duyệt); chặn thật khi có endpoint export phase 4.
- Đồng bộ thực tế phủ toàn TOS → có thể nên 1 quyền data.sync.
- Cookie phình → chuyển tra quyền phía server nếu > ~4 KB.

## User chốt (17/12)
- Độ mịn: từng thẻ báo cáo (Module → báo cáo → Xem/Chi tiết/Xuất), có nút chọn cả module.
- Đồng bộ: MỘT quyền chung `data.sync` (nhóm Dữ liệu), không tách theo module. `data:sync` cũ → `data.sync`; mọi endpoint sync dùng quyền này.
