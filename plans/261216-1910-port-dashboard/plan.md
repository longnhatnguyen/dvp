# Plan — Dashboard BGĐ Cảng Đình Vũ (v1, data mock)

Đầu vào: [brainstorm-261216-port-dashboard.md](../reports/brainstorm-261216-port-dashboard.md). **Bỏ khung BC QLTS** (user 2026-12-16) — UX theo nghiên cứu riêng (mục UI).
Triage: **Lớn** (~40 file, >2.000 dòng). Làm cả 5 màn một lượt.

## Cấu trúc
```
dvp/
  backend/DvpDashboard.Api/   .NET Web API (minimal API, VSA)
    Kpi/ (KpiRegistry: mã, tên, đơn vị, công thức, chiều tốt, ngưỡng)
    Data/ (IPortDataSource, Mock/MockPortDataSource + MockGenerator seed cố định)
    Features/{Overview,Throughput,Operations,Workforce,Finance}/
    Contracts/ (DashboardDto: kpis[], reports[] — report có kind + series + table)
  frontend/                   Angular standalone + signals, ngx-echarts
    core/ (api client, filter store ↔ URL, format vi-VN, theme)
    shared/ (kpi-tile, report-card[chart|table], status-badge, chart-options factory theo kind)
    features/{overview,throughput,operations,workforce,finance}/ (lazy route)
```

## Quyết định UI (từ ui-ux-pro-max + dataviz)
- Style: **Executive Dashboard** (Tổng quan) + **Drill-down** (4 tab). Không trang trí, không gradient/glass.
- Font: **Inter** self-host (@fontsource) — có dấu tiếng Việt + tabular-nums; không phụ thuộc Google Fonts (mạng nội bộ cảng).
- Màu: brand navy hàng hải cho chrome; series theo palette dataviz đã validate (thứ tự cố định); status good/warning/critical **luôn kèm icon + nhãn**. Light + dark mode.
- Biểu đồ: **không dual-axis** (quỹ lương vs sản lượng → chỉ số lương/TEU hoặc index =100); không donut so sánh giá trị gần nhau → ranked bar / segmented bar; nhãn chọn lọc; mọi chart có **Bảng** tương ứng; tooltip mọi chart.
- Bộ lọc 1 hàng trên cùng (kỳ + so sánh KH/cùng kỳ), đồng bộ URL. Refetch giữ render cũ mờ, không skeleton nháy.
- Responsive 375/768/1024/1440; touch target ≥44px; focus ring; prefers-reduced-motion.

## Phases
| # | Phase | Trạng thái |
|---|---|---|
| 1 | Backend: scaffold, KpiRegistry, MockGenerator (fact ngày 2025-01→2026-12, mùa vụ Tết, tăng trưởng), IPortDataSource, 5 endpoint + `/api/kpi-definitions`, OutputCache, CORS dev | done |
| 2 | Frontend core: scaffold Angular, theme tokens light/dark, shell (sidebar/topbar/filter bar), filter store↔URL, api client, format vi-VN | done |
| 3 | Shared: kpi-tile (sparkline, % KH, Δ cùng kỳ, status), report-card (chart/table toggle, ⓘ công thức, xuất CSV), chart-options factory | done |
| 4 | 5 màn: Tổng quan (8 KPI + sản lượng vs KH + "Cần chú ý") · Sản lượng · Hiệu suất khai thác · Nhân sự & Lương (tổng hợp) · Tài chính | done |
| 5 | Verify: build BE+FE zero-warning, chạy thật + screenshot 1440/375 light/dark, sửa lỗi layout; review độc lập (culi-reviewer) | done: VAN_DIJK và review đối kháng, sửa lỗi ở [phase 1 của plan auth](../261216-2007-auth-rbac/phase-01-review-fixes.md) |

## Khác plan khi làm thật
- .NET 9 (máy có sẵn) thay .NET 10; Angular 21 thay 22 (Angular 22 cần Node ≥ 22.22, máy có 22.20).
- API gộp còn 2 endpoint: `GET /api/meta` và `GET /api/dashboard/{tab}`. Định nghĩa KPI (công thức, chỉ tiêu) đi kèm từng KPI, nên không cần `/api/kpi-definitions`. Dev dùng proxy của Angular thay CORS.
- Dữ liệu thực hiện 2024-01 → 2026-11, kế hoạch đến 2026-12; mock có 2 bến (thay 3) để chiếm dụng bến sát thực tế.
- Biểu đồ dùng directive ECharts tự viết (tree-shaken, SVG renderer) thay ngx-echarts. 4 màn chi tiết dùng chung 1 `TabPage` thay vì mỗi màn 1 thư mục.
- Lương chỉ có số tổng hợp theo phòng/đội (theo yêu cầu "làm sau").

## Kiểm chứng
- `dotnet build` 0 warning; `ng build` 0 warning; API trả số nhất quán (DT/TEU, lương/TEU hợp lý từng tháng).
- Screenshot từng màn: không tràn, không chồng nhãn, Tổng quan không cuộn ở 1080p.

## Nếu plan này sai, khả năng cao nhất ở đâu?
Bộ KPI/biểu đồ do tôi tự chọn, chưa qua phòng Khai thác/Tài chính — làm cả 5 màn một lượt nên sai định nghĩa sẽ lan rộng; đã giảm bằng KpiRegistry tập trung. Thứ hai: report DTO generic theo `kind` có thể không đủ cho chart đặc thù (waterfall, calendar heatmap) → chấp nhận mở rộng `kind`, không trừu tượng hoá thêm.
