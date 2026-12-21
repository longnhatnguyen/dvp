# Nghiên cứu UX: dashboard Ban Giám đốc Cảng Đình Vũ

Ngày: 2026-12-16 · Người làm: NEYMAR (frontend/UX) · Chỉ nghiên cứu, không sửa code.
Đầu vào: `plans/261216-1910-port-dashboard/plan.md`, `plans/reports/brainstorm-261216-port-dashboard.md`, `plans/261216-2007-auth-rbac/contract.md` (mục 4–10).

**Cách làm**
- **Nguồn:** 10 nguồn ở cuối báo cáo, đều đọc trực tiếp; nội dung PDF trích bằng PyMuPDF.
- **Trải nghiệm app đang chạy:** từ 20:31 đến 20:38, tổng 13 lần tải trang, dùng Playwright với Edge.
  - Kích thước: 1440×900; 1536×730 (laptop 1920×1080 đặt 125%, đã trừ thanh trình duyệt); 1920×940; 390×844.
  - Có giao diện sáng và tối, có dùng bàn phím.
  - Giả lập ngay trong trình duyệt, không đụng server: API lỗi, làm mới chậm, URL có kỳ sai, và Tổng quan của trưởng phòng Kỹ thuật theo contract mục 8.
- **Skill:**
  - `ui-ux-pro-max`: cho nền "Data-Dense/Executive Dashboard" và khuyên dùng bullet chart khi so với mục tiêu.
  - `web-design-guidelines`: checklist về a11y và form.
- **Giới hạn:**
  - Không test với người dùng thật, nên báo cáo không đưa ra số giây nào. Mốc "5 giây" được đánh giá bằng số khối người xem phải đọc.
  - CR7 sửa code song song. Ví dụ: nhãn kỳ cạnh tiêu đề bắt đầu xuất hiện từ 20:32.
  - Đã bỏ những lỗi CR7 đang sửa.

## 1. Nguyên tắc chọn lọc

| # | Nguyên tắc | Nguồn | Áp dụng vào app |
|---|---|---|---|
| N1 | Kết luận trước, chi tiết sau | [IBCS: thông điệp đặt đầu báo cáo (Unify 2.1)](https://www.ibcs.com/wp-content/uploads/2018/12/IBCSWorkingGroup-Mandatory-vs-optional_2018-12-13_jf.pdf); [Power BI smart narrative: tóm tắt có số động, tự cập nhật theo bộ lọc](https://learn.microsoft.com/en-us/power-bi/visuals/power-bi-visualization-smart-narrative) | Đặt một dòng "Kết luận kỳ" ở đầu Tổng quan, sinh bằng mẫu câu (P0-1) |
| N2 | Một màn hình, đọc trong một cái liếc | [Few: "monitored at a glance"](https://www.perceptualedge.com/articles/Whitepapers/Common_Pitfalls.pdf); [NN/g: dashboard để liếc là hành động được, gói trong một màn](https://www.nngroup.com/articles/dashboards-preattentive/) | Kết luận và các mục lệch phải hiện ngay, không cần cuộn, ở 1536×730 và 390×844 (P0-2) |
| N3 | Số phải đi kèm ngữ cảnh | [Few, pitfall #2: "Compared to what? Is this good or bad? How good or bad?"](https://www.perceptualedge.com/articles/Whitepapers/Common_Pitfalls.pdf) | Mỗi ô ghi giá trị tham chiếu, chênh lệch tuyệt đối và chênh lệch tương đối (P0-3) |
| N4 | Thể hiện chênh lệch trực tiếp | Few, pitfall #4: thể hiện chênh lệch quanh mốc 0%; [IBCS: biểu đồ chênh lệch](https://www.ibcs.com/standards/) | Làm cầu lợi nhuận đi từ KH sang TH (P1-1). Chỉ tiêu dạng % thì ghi chênh lệch bằng "điểm %" |
| N5 | Quản lý theo ngoại lệ | Few, pitfall #10: "everything visually prominent… no clue where to focus"; [Carbon: bỏ chỉ báo khi không cần hành động](https://carbondesignsystem.com/patterns/status-indicator-pattern/) | Bỏ huy hiệu xanh "Đạt". Chỉ tô màu những cột vượt ngưỡng (P0-4, P1-3) |
| N6 | Màu có nghĩa cố định, và không bao giờ đứng một mình | IBCS: đỏ là xấu, xanh là tốt, xét theo tác động chứ không theo chiều tăng hay giảm; [NN/g: không dùng màu để thể hiện độ lớn; ghép màu với hình](https://www.nngroup.com/articles/dashboards-preattentive/) | Màu đỏ chỉ dành cho "xấu". Biểu đồ cấu trúc dùng màu trung tính. Mọi trạng thái đều có icon và chữ |
| N7 | Ký hiệu kịch bản thống nhất | IBCS 3.2: AC tô đặc, PL tô viền, kỳ trước màu xám. IBCS 3.4: trục thời gian nằm ngang, cơ cấu xếp dọc | Áp cùng một bộ ký hiệu cho cả 5 màn và cầu lợi nhuận |
| N8 | Dùng biểu đồ tuyến tính thay biểu đồ tròn | [Few, Bullet Graph spec: thay gauge, 2–5 dải cùng một sắc độ](https://www.perceptualedge.com/articles/misc/Bullet_Graph_Design_Spec.pdf); NN/g: gauge tốn chỗ và khó đọc | Thể hiện tiến độ so với KH năm bằng bullet graph (P1-5) |
| N9 | Bảng phải phục vụ 4 việc | [NN/g Data Tables](https://www.nngroup.com/articles/data-tables/): tìm, so sánh, xem hoặc sửa 1 dòng, thao tác. Bộ lọc phải dễ thấy; hàng tiêu đề và cột đầu phải đứng yên khi cuộn | Áp cho bảng lương theo phòng, bảng tài khoản và nhật ký |
| N10 | Form và thông báo lỗi không làm khó người dùng | [GOV.UK passwords](https://design-system.service.gov.uk/patterns/passwords/), [password input](https://design-system.service.gov.uk/components/password-input/); [Carbon login](https://carbondesignsystem.com/patterns/login-pattern/); [NN/g error messages](https://www.nngroup.com/articles/error-message-guidelines/); [Carbon empty states: "Don't lead the user into a dead end"](https://carbondesignsystem.com/patterns/empty-states-pattern/) | Áp cho màn đăng nhập, đổi mật khẩu, lỗi 409 và trang "không có quyền" |

**Nền design system**

`ui-ux-pro-max` cho nền chung; dưới đây là phần giữ và phần chỉnh cho app này.

| Hạng mục | Giữ | Chỉnh |
|---|---|---|
| Phong cách | Executive kèm drill-down, mật độ dữ liệu vừa phải | Không dùng count-up hay nhấp nháy, dù skill gợi ý cho kiểu "Executive Dashboard" |
| Màu | Khung màu navy. Một màu nhấn cho kỳ đang xem. Xanh, vàng, đỏ chỉ dùng cho trạng thái và chênh lệch | Cấu trúc và chi phí dùng màu xám. Chỉ mục lệch mới có màu |
| Chữ | Inter tự host: đủ dấu tiếng Việt, có `tabular-nums`. Không đổi sang Fira như skill gợi ý | Chữ phụ tối thiểu 13px trên máy tính và 14px trên điện thoại; hiện tại là 12px |
| Biểu đồ | Cột, đường, thanh; biểu đồ nào cũng có Bảng tương ứng | Thêm bullet graph, biểu đồ chênh lệch và ký hiệu IBCS |

## 2. Đánh giá app hiện tại

Mọi ảnh nằm trong `<scratchpad>\ux\shots\`: thư mục tạm của phiên làm việc trên máy dev, không nằm trong repo.

### 2.1 Năm câu hỏi thật của BGĐ

| Câu hỏi | Đường đi hiện tại | Vướng ở đâu |
|---|---|---|
| Tháng này cảng có ổn không? | Mở Tổng quan | Không có câu kết luận. Người xem phải đọc 8 ô và 7 cảnh báo (15 khối) rồi tự gộp. 6/8 ô có huy hiệu xanh, trong khi có 4 mục nghiêm trọng là chi phí, biên lợi nhuận, tăng ca và khu A, và không mục nào trong đó có ô riêng. |
| Vì sao lợi nhuận giảm? | Bấm ô Lợi nhuận, sang Tài chính | Thấy Chi phí vượt KH 6,1%, nhưng không thấy lợi nhuận hụt bao nhiêu tỷ và do khoản nào. Waterfall chỉ cho thấy cơ cấu của tháng. Lợi nhuận thực ra tăng 7,5% so với cùng kỳ, chỉ thấp hơn KH, nhưng app không nói rõ đang so với cái gì. |
| Lương phòng X bao nhiêu? | Vào Nhân sự, cuộn xuống thẻ "Lao động theo phòng/đội", bấm Bảng | Tên thẻ không có chữ "lương". Biểu đồ chỉ có số người. Trong bảng, một cột trộn nhiều đơn vị. Trên điện thoại phải cuộn ngang. |
| So với cùng kỳ năm ngoái thì sao? | Ô KPI đã có dòng "Cùng kỳ ±%" | Bấm "So với: Cùng kỳ" thì 8 ô, trạng thái và cảnh báo vẫn giữ nguyên; chỉ 2 biểu đồ thay đổi. Dòng "Cùng kỳ" không ghi giá trị năm trước. |
| Đổi kỳ, dùng điện thoại | Chọn Tháng/Quý/Năm, rồi chọn trong danh sách 35 kỳ | Không có nút sang kỳ trước hoặc kỳ sau. Năm lũy kế chỉ so với KH lũy kế, không có "% KH năm". Trên điện thoại, "Cần chú ý" nằm cuối trang. |

### 2.2 Phát hiện

| # | Phát hiện | Mức | Ảnh (đường dẫn đầy đủ) |
|---|---|---|---|
| F1 | Tổng quan không có câu kết luận. Bề ngoài toàn xanh, nhưng 4 cảnh báo nghiêm trọng lại nằm ở góc phải dưới, nên người xem nhận tín hiệu trái ngược. | Cao | `<scratchpad>\ux\shots\d1-overview-1440-light-fold.png` |
| F2 | "Cần chú ý" đứng cuối trong thứ tự đọc. Ở 1536×730 chỉ thấy 1/7 mục khi chưa cuộn. Ở 1920×940 trang cao 973px, nên vẫn phải cuộn, tức tiêu chí "1080p không cuộn" chưa đạt. Trên điện thoại, danh sách bắt đầu ở pixel 2018 trong trang cao 2585. | Cao | `<scratchpad>\ux\shots\d2-overview-1536x730-fold.png` |
| F3 | Chỉ tiêu dạng % lại báo chênh lệch tương đối. Biên LN ghi "−5,8%" trong khi thực tế là −2,3 điểm %. Chiếm dụng cầu bến so với cùng kỳ ghi "+25,5%" trong khi thực tế là +13,7 điểm %. Ô và cảnh báo cũng lệch nhau, một bên +4,6%, một bên +4,5%. Người đọc tài chính sẽ hiểu sai. | Cao | `<scratchpad>\ux\shots\d2-finance-1440-light-full.png` |
| F4 | Chênh lệch chỉ có %, không có số tuyệt đối; ví dụ không ghi "−1,0 tỷ". Không có màn nào cho biết chênh lệch theo từng khoản mục, nên không trả lời được câu "vì sao". | Cao | `<scratchpad>\ux\shots\d2-finance-waterfall.png` |
| F5 | Lương theo phòng khó tìm và khó so sánh. Cùng một cột trộn "5,4 tỷ đ" với "721,7 triệu đ", và "20,3 triệu đ" với "9.622.064 đ". Bảng không có dòng tổng; tiêu đề cột là "Hạng mục" và "người". Ở 390px bảng rộng 490px trong khung 330px. | Cao | `<scratchpad>\ux\shots\d2-workforce-dept-table.png` · `<scratchpad>\ux\shots\m3-workforce-dept-table-390.png` |
| F6 | Giả lập quyền của tp.kythuat: 3 ô nằm trong lưới 4 cột; thẻ "Cần chú ý" chỉ rộng 1/3, để trống 2/3 màn. Ô "Quỹ lương 785,8 triệu" không ghi đó là số của riêng một phòng. | Cao (phase 3) | `<scratchpad>\ux\shots\d4-overview-scope-ktvt-fold.png` |
| F7 | Ô đạt cũng mang huy hiệu xanh, nên màu xanh phủ khắp màn và mục lệch không nổi lên. | TB | `<scratchpad>\ux\shots\d1-overview-1440-light-fold.png` |
| F8 | Nút "So với" toàn cục chỉ đổi biểu đồ, nên người dùng tưởng bấm mà không có tác dụng. | TB | `<scratchpad>\ux\shots\d1-overview-1440-light-yoy-fold.png` |
| F9 | Waterfall tô đỏ mọi khoản chi phí, trong khi màu đỏ đang mang nghĩa "Chưa đạt". | TB | `<scratchpad>\ux\shots\d2-finance-waterfall.png` |
| F10 | Mục lệch trong biểu đồ thanh không được tô màu: cẩu QC06 20,8 thấp hơn mốc 26, khu A 88,4% vượt mốc 85%, mà vẫn cùng màu xanh với các cột đạt. Ngưỡng đã có sẵn trong `thresholds` của DTO. | TB | `<scratchpad>\ux\shots\d2-operations-1440-light-full.png` |
| F11 | Chiếm dụng là KPI có dải tối ưu, nhưng đang bị coi là "càng thấp càng tốt". Vì vậy cầu bến tăng từ 53,4% lên 67,0%, vẫn dưới mốc 70%, mà bị tô đỏ. | TB | (ảnh F10) |
| F12 | Bấm vào ô hoặc cảnh báo chỉ đưa về đầu tab, không tới biểu đồ liên quan. Ví dụ "Chiếm dụng bãi theo khu" nằm ở y≈971. | TB | `<scratchpad>\ux\shots\d2-operations-1440-light-full.png` |
| F13 | Trên điện thoại: bộ lọc cao 161px và không dính khi cuộn; dòng "Số liệu đến" bị ẩn; nút phân đoạn chỉ cao 30px, thấp hơn mốc 44px mà plan đặt ra; dòng so sánh trong ô bị xuống dòng; chữ phụ 12px. | TB | `<scratchpad>\ux\shots\m1-overview-390-light-fold.png` |
| F14 | Chế độ năm lũy kế chỉ so với KH lũy kế. BGĐ thường hỏi đã đạt bao nhiêu % KH năm. | TB | `<scratchpad>\ux\shots\d2-overview-year-fold.png` |
| F15 | Số quá nhiều chữ số: "1.041.499 đ/TEU", "229.677 đ/TEU" (Few, pitfall #3). | Thấp | `<scratchpad>\ux\shots\d2-finance-1440-light-full.png` |
| F16 | Câu chữ chưa thống nhất: "chỉ tiêu 26" thiếu đơn vị và chữ số thập phân; trục ghi "1,1 tr" còn ô ghi "triệu đ"; bảng waterfall dùng gạch nối "-18,9" thay cho dấu trừ "−". Tiêu đề nhảy từ h1 xuống thẳng h3. | Thấp | `<scratchpad>\ux\shots\d1-overview-1440-light-full.png` |
| F17 | Bấm Shift+Tab ngược lên thì nút "Tải CSV" nằm nửa dưới thanh lọc dính. | Thấp | `<scratchpad>\ux\shots\d5-focus-under-sticky-topbar.png` |
| F18 | Cột các tháng trước bị làm mờ (opacity 0,38), tương phản khoảng 1,6:1 so với nền trắng, dưới mức 3:1 cho đồ hoạ. Mở URL có kỳ không có dữ liệu (2019) thì app lặng lẽ hiện tháng 11/2026. | Thấp | (ảnh F1) |

**Nên giữ:**
- Trạng thái luôn có icon kèm chữ.
- Số định dạng theo vi-VN, dấu trừ chuẩn.
- Có nhãn "(lũy kế)" và dòng "Số liệu đến".
- Khi làm mới, số cũ vẫn hiện nhưng mờ đi, kèm chữ "Đang cập nhật…" (`<scratchpad>\ux\shots\d4-overview-refreshing-fold.png`).
- Thông báo lỗi rõ ràng, có nút "Thử lại".
- Có skip link; thứ tự Tab hợp lý.
- Tương phản chữ từ 5,3:1 trở lên ở cả giao diện sáng và tối.
- Bộ lọc lưu trên URL và được giữ khi chuyển tab.
- Biểu đồ nào cũng có Bảng tương ứng.

## 3. Đề xuất xếp ưu tiên

Quy ước:
- Công sức ghi theo 3 mức: Thấp, TB, Cao.
- **(BE)**: cần sửa backend.
- **(CR7)**: chạm tới contract, cần CR7 quyết.
- File nằm dưới `frontend/src/app/`.

Bố cục Tổng quan đề xuất (P0-1, P0-2):
```
Tổng quan · Tháng 11/2026 · so với Kế hoạch                                Số liệu đến 30/11/2026
[Kết luận] Sản lượng vượt KH 2,6%, doanh thu vượt 2,2%; lợi nhuận 26,5 tỷ, thấp hơn KH 1,0 tỷ (−3,7%),
           cao hơn cùng kỳ 7,5%.
[Cần chú ý] (x) Chi phí +6,1% · (x) Biên LN −2,3 điểm % · (x) Giờ tăng ca +12,3% · (x) Khu A 88,4%   +3 mục ›
[8 ô KPI gọn: tên · giá trị · "KH 27,5 tỷ  −1,0 tỷ (−3,7%)" · "CK +7,5%" · sparkline mảnh]
[Sản lượng theo tháng]  [Lợi nhuận theo tháng]
```

### P0: làm ngay

| # | Nhóm | Làm gì | Ở đâu | Vì sao | Nghiệm thu | Công sức |
|---|---|---|---|---|---|---|
| P0-1 | C | **Dòng kết luận kỳ**, sinh bằng mẫu câu chứ không dùng LLM. Câu gồm: tên kỳ; tối đa 3 vế về sản lượng, doanh thu và lợi nhuận (vế nào hiện được tuỳ theo payload); danh sách mục chưa đạt; số cảnh báo theo mức. | Hàm thuần `core/period-summary.ts`, gọi từ `features/overview-page.html` | N1, N2; F1 | Có unit test dùng fixture 11/2026 và ra đúng câu mẫu. Số trong câu trùng với số trong ô. Câu dài tối đa 2 dòng ở 1440px. Câu đi theo bộ lọc; nếu không có ngoại lệ thì ghi "Tất cả chỉ tiêu đạt kế hoạch". Muốn có vế "vì sao" (chi phí vượt bao nhiêu tỷ) thì cần (BE), xem Q3. | TB |
| P0-2 | B | **Đưa ngoại lệ lên đầu.** "Cần chú ý" thành một hàng gọn ngay dưới câu kết luận: các mục nghiêm trọng trước, cuối hàng có "+N mục". Ô KPI thấp lại, sparkline mảnh hơn. Biểu đồ đặt cuối. Trên điện thoại cũng giữ đúng thứ tự này. | `overview-page.html/.scss`, `kpi-tile.scss` | N2; F2 | Ở 1536×730 và 390×844, kết luận và ít nhất 3 mục nghiêm trọng hiện ra mà không cần cuộn. Kiểm bằng Playwright. | TB |
| P0-3 | B | **Chênh lệch ghi cả số tuyệt đối lẫn %.** Chỉ tiêu dạng % thì ghi "điểm %". Dòng cùng kỳ ghi thêm giá trị năm trước. | `shared/kpi-tile.ts` (`compareTo`), `core/format.ts`; chuỗi `alert.detail` thuộc **(BE)** | N3, N4; F3, F4 | Biên LN hiện "KH 39,9% · −2,3 điểm %". Lợi nhuận hiện "−1,0 tỷ (−3,7%)". Ô và cảnh báo ra cùng một số. | Thấp (FE) |
| P0-4 | B | **Đạt thì không cần nổi.** Bỏ huy hiệu xanh, thay bằng chữ xám "✓ Đạt KH". Chỉ giữ huy hiệu màu cho "cần theo dõi" và "chưa đạt". | `shared/kpi-tile.html/.scss` | N5, N6; F7 | Ở Tổng quan 11/2026, chỉ ô chưa đạt có huy hiệu màu. Trình đọc màn hình vẫn đọc được trạng thái. | Thấp |
| P0-5 | B | **Làm "So với" có tác dụng thấy được.** Dòng so sánh đang chọn lên đầu ô và in đậm. Câu kết luận dùng đúng kịch bản đó. Huy hiệu ghi rõ "so với KH". | `kpi-tile`, `layout/filter-bar.ts` | F8 | Bấm "Cùng kỳ" thì nửa trên màn hình đổi theo. | Thấp |
| P0-6 | B | **Đổi thẻ thành "Lao động và quỹ lương theo phòng/đội" và mặc định mở dạng bảng.** Mỗi cột dùng một đơn vị: quỹ lương tính bằng tỷ đ với 2 chữ số thập phân, thu nhập tính bằng triệu đ/người/tháng; đơn vị ghi ở tiêu đề cột. Thêm dòng Tổng. Cho phép sắp xếp. Cột Phòng đứng yên khi cuộn ngang. | `shared/report-table.ts`, `report-card.html`, `core/format.ts`; thêm cột so với cùng kỳ theo phòng thì cần **(BE)** | N9; F5 | Mỗi cột chỉ một đơn vị. Dòng Tổng khớp ô KPI (918 người; 15,5 tỷ). Ở 390px vẫn thấy cột Phòng và Quỹ lương. | TB |
| P0-7 | A | **Đăng nhập và đổi mật khẩu** làm theo GOV.UK/Carbon; chi tiết ở mục 3.4. | Phase 3: `features/auth/*` (mới) | N10; contract mục 2, 5 | Đạt toàn bộ checklist ở mục 3.4. | TB |
| P0-8 | A | **Giao diện co theo quyền:** ẩn hẳn tab không có quyền, cả ở sidebar và thanh đáy, và số cột của thanh đáy co theo số mục. Lưới Tổng quan co theo số ô. "Cần chú ý" trải hết chiều ngang khi không có báo cáo. Số chỉ tính trên một phòng phải ghi phòng ngay trong thẻ, ví dụ "Quỹ lương · phòng Kỹ thuật – Vật tư", ngoài chip "Phạm vi" ở thanh trên. | `app.html/.scss`, `overview-page`, `kpi-tile`, `report-card` | F6; contract mục 8, 10 | Với 6 tài khoản demo (mục 9), không màn nào có vùng trống rộng hơn 1 cột. Mọi số thuộc phạm vi "own" đều có nhãn phòng ngay trong thẻ. | TB |
| P0-9 | A | **Quản trị an toàn:** thao tác không đảo ngược được phải hiện câu hậu quả và hỏi xác nhận, ví dụ "Phiên của {tên} bị huỷ trong ≤1 phút". Đủ thông điệp tiếng Việt cho 6 mã 409. Mật khẩu tạm chỉ hiện một lần, có nút "Sao chép". Ẩn những thao tác chắc chắn bị chặn (tự khoá mình, tự đặt lại mật khẩu) thay vì để báo lỗi. | Phase 3: `features/admin/users` (mới) | N10; contract mục 6 | Mỗi mã 409 có thông điệp riêng. Không có đường nào dẫn tới lỗi `self_action`. | TB |

### P1: nên làm

| # | Nhóm | Làm gì | Ở đâu | Vì sao | Nghiệm thu |
|---|---|---|---|---|---|
| P1-1 | B | **Cầu lợi nhuận** đi từ KH (hoặc cùng kỳ, theo lựa chọn "So với") sang TH: Doanh thu +1,5 tỷ, Chi phí −2,5 tỷ, ra −1,0 tỷ. Cấp tổng thì FE tự tính từ KPI Tài chính. Cấp khoản mục cần **(BE)** trả KH và cùng kỳ của từng khoản chi phí. | Tài chính; `shared/chart-options.ts` | N4, N7; F4 | Tổng các cột bằng TH − KH, sai số tối đa 0,1 tỷ. Màu xanh hay đỏ theo tác động. |
| P1-2 | B | **Liên kết sâu** từ ô hoặc cảnh báo tới đúng thẻ biểu đồ: cuộn tới, viền nhấn 2 giây và đặt focus. FE dùng `report.kpiCode`, đã có cho 6 KPI. **(BE)** cần thêm `kpiCode` cho các báo cáo khai thác. **(CR7)** cần thêm `kpiCode`/`reportId` vào Alert. | `core/tabs.ts`, `features/tab-page.ts` | F12 | Bấm "Chiếm dụng bãi" thì thẻ theo khu nằm trong khung nhìn và đang có focus. |
| P1-3 | B | Tô màu mục lệch trong biểu đồ thanh theo `thresholds`. Cột đạt dùng màu trung tính. Waterfall và biểu đồ cơ cấu dùng màu xám. | `shared/chart-options.ts` | N5, N6; F9, F10 | Đỏ chỉ còn xuất hiện ở trạng thái và chênh lệch. QC06 và khu A có màu cùng nhãn. |
| P1-4 | B | **(BE + nghiệp vụ)** Thêm chiều "dải tối ưu" cho KPI chiếm dụng: chỉ tô màu theo ngưỡng, không theo chiều tăng hay giảm. | `KpiRegistry`, `kpi-tile` | F11 | Tăng từ 53% lên 67%, vẫn dưới 70%, thì không bị tô đỏ. |
| P1-5 | B | Thêm nút ‹ › để sang kỳ trước hoặc kỳ sau. Danh sách kỳ nhóm theo năm. Chế độ năm có thêm bullet graph "% KH năm"; phần này cần **(BE)** trả chỉ tiêu cả năm. | `layout/filter-bar.ts`, `kpi-tile` | N8; F14 | Một lần bấm là sang kỳ trước. Bullet graph đúng spec của Few. |
| P1-6 | B | Trên điện thoại: bộ lọc gọn thành một dòng và dính khi cuộn; hiện "Số liệu đến"; vùng chạm tối thiểu 44px khi `pointer: coarse`; chữ phụ tối thiểu 14px; dòng so sánh không xuống dòng. | `app.scss`, `filter-bar`, `kpi-tile.scss` | F13 | Ở 390×844, bộ lọc cao tối đa 56px và không nút nào nhỏ hơn 44px. |
| P1-7 | B | Hiện tối đa 4 chữ số có nghĩa, ví dụ "1,04 triệu đ/TEU". Riêng số đếm như TEU hay số người thì giữ nguyên. | `core/format.ts` | Few, pitfall #3; F15 | Không còn ô nào có 7 chữ số. |
| P1-8 | A | **Ma trận quyền:** vai trò × quyền, nhóm theo mục 4. Phạm vi Nhân sự chọn bằng radio (Không / Chỉ phòng mình / Tất cả) nên không thể chọn cả `all` lẫn `own`. Vai trò hệ thống có biểu tượng khoá kèm lý do. Trước khi lưu, hiện thay đổi, số tài khoản bị ảnh hưởng và dòng "hiệu lực trong ≤1 phút". Không có ô xoá khi `userCount > 0`. | `features/admin/roles` (mới) | N9; mục 4, 6 | Ở 1440px nhìn đủ 7 vai trò × 8 quyền mà không cuộn ngang. |
| P1-9 | C | **Xem trước "tài khoản này sẽ thấy gì"** ngay khi gán vai trò và phòng, theo mẫu [Atlassian Permission Helper](https://support.atlassian.com/jira-cloud-administration/docs/use-the-jira-admin-helper). Có hai cách: hàm thuần chạy theo mục 4 và 8, hoặc **(BE)** làm endpoint riêng. | Panel sửa tài khoản | Contract mục 4, 8 | Với 6 tài khoản ở mục 9, nội dung xem trước khớp cột "Thấy". |
| P1-10 | A | **Nhật ký:** lọc theo ngày (mặc định 7 ngày, kèm nút nhanh Hôm nay/7/30 ngày), theo người dùng, và theo hành động gom nhóm. Bộ lọc lưu trên URL. Hiện giờ Việt Nam. Sự kiện an ninh có icon kèm chữ. Khi trống thì phân biệt "không có hoạt động" với "không khớp bộ lọc". | `features/admin/audit` (mới) | N9, N10; mục 7 | Nút Back giữ nguyên bộ lọc. Khi trống có nút "Mở rộng 30 ngày". |
| P1-11 | A | **Trang không có quyền** nói rõ lý do, liệt kê các màn được xem và cách xin thêm quyền. | `features/forbidden` (mới) | Carbon empty states | Luôn có ít nhất 1 liên kết để đi tiếp. |
| P1-12 | C | **Nhớ kiểu kỳ và kịch bản so sánh theo từng người dùng, nhưng không nhớ kỳ cụ thể.** Mở link của kỳ cũ thì hiện dải "Đang xem Tháng 8/2026 · Về kỳ mới nhất". | `core/dashboard-state.ts` | F18 | Mở app sau 1 tháng thì thấy kỳ mới nhất, đúng kiểu kỳ đã chọn. |
| P1-13 | B | Đặt `scroll-padding-top` bằng chiều cao thanh lọc. Đổi tiêu đề thẻ sang h2. | `styles.scss`, các template thẻ | F16, F17 | Shift+Tab không còn bị thanh lọc che. |

### P2: để sau
| # | Làm gì | Ghi chú |
|---|---|---|
| P2-1 | Cơ cấu doanh thu, chi phí và hãng tàu, kèm chênh lệch so với KH và cùng kỳ cho từng dòng | (BE) |
| P2-2 | Chuẩn hoá thời gian tàu ở cảng theo cỡ lượt tàu, hoặc thêm chú thích khi TEU/lượt đổi mạnh (hiện −13,5% so với cùng kỳ) | (BE). [CPPI](https://www.worldbank.org/en/topic/transport/publication/cppi) chuẩn hoá theo cỡ tàu và số move mỗi lượt |
| P2-3 | Thay lịch nhiệt theo ngày bằng biểu đồ cột theo ngày kèm đường trung bình | NN/g: không dùng màu để thể hiện độ lớn |
| P2-4 | Đổi "Sẵn sàng thiết bị" sang biểu đồ chênh lệch so với mốc 93%; thanh 0–100% hiện tại không cho thấy khác biệt | IBCS |
| P2-5 | Thêm phần "Có gì mới từ lần xem trước": cảnh báo nào mới xuất hiện, cảnh báo nào đã hết | FE, lưu localStorage theo người dùng |
| P2-6 | Bản in một trang của Tổng quan cho họp giao ban | CSS print |
| P2-7 | So cùng kỳ bằng cột xám chồng phía sau cột TH | IBCS 4.1 |
| P2-8 | Đếm số người làm thêm quá 40 giờ/tháng | (BE) và cần nghiệp vụ xác nhận |

### 3.4 Checklist cho đăng nhập và đổi mật khẩu (nghiệm thu P0-7)

- **Bố cục:** một thẻ giữa màn, gồm logo và dòng "Dashboard điều hành". Không ảnh nền, không có "Ghi nhớ đăng nhập" (contract mục 2).
- **Làm một bước:** không tách "nhập tên trước" như Carbon, vì app không có SSO.
- **Ô tên đăng nhập:** `autocomplete="username"`, `autocapitalize="none"`, `spellcheck="false"`.
- **Ô mật khẩu:**
  - `autocomplete="current-password"`.
  - Nút "Hiện mật khẩu"/"Ẩn mật khẩu", có `aria-controls`.
  - Báo khi Caps Lock đang bật.
- **Khi lỗi:**
  - Hiện `title` của server trong vùng `role="alert"`.
  - Giữ tên đăng nhập, xoá mật khẩu, đưa focus về ô mật khẩu.
  - Không nói rõ ô nào sai.
  - Với `disabled`: hướng dẫn liên hệ quản trị.
- **Nút đăng nhập:**
  - Nút vẫn bấm được cho tới khi bắt đầu gửi, sau đó hiện "Đang đăng nhập…" và chặn bấm lặp.
  - "Quên mật khẩu?" chỉ là dòng chữ hướng dẫn liên hệ quản trị, vì app không có luồng tự đặt lại.
- **Đổi mật khẩu:**
  - Hai ô: mật khẩu hiện tại và mật khẩu mới (`new-password`). Không có ô nhập lại (GOV.UK).
  - Các quy tắc hiện sẵn dưới dạng checklist ✓/○ và cập nhật khi gõ: tối thiểu 10 ký tự, có chữ, có số, khác mật khẩu cũ.
  - Lỗi trong `errors.*` gắn đúng vào ô tương ứng.
  - Khi bị bắt đổi thì không có nút Huỷ, nhưng có nút Đăng xuất.
- **Phạm vi kiểm:** đạt ở 390px, với bàn phím, với trình đọc màn hình, cả giao diện sáng và tối.

## 4. Không nên làm với BGĐ

| Không làm | Vì sao |
|---|---|
| Số chạy (count-up), cảnh báo nhấp nháy | Làm chậm việc đọc và gây xao nhãng (Few, pitfall #11). `ui-ux-pro-max` có gợi ý hai thứ này, nhưng đã loại. |
| Đồng hồ (gauge), donut, 3D, gradient, glass, ảnh trang trí | NN/g và Few đều khuyên tránh; dùng bullet graph thay thế |
| Tự sắp xếp lại các ô KPI theo mức xấu | Người dùng mất trí nhớ vị trí. Để phần "Cần chú ý" làm việc này. |
| Tô đỏ số âm hoặc chi phí | Màu đỏ chỉ dành cho "xấu" (IBCS) |
| Viết tóm tắt bằng LLM, hoặc gửi số lương, số tài chính ra ngoài | Không truy vết được nguồn số và có rủi ro lộ dữ liệu. Dùng mẫu câu có số. |
| Để thông tin chỉ nằm trong tooltip hoặc khi rê chuột | Điện thoại không có thao tác rê chuột |
| Hiện menu xám (bị khoá) cho màn không có quyền; hiện mã quyền thô như `tab:workforce:own` | Ẩn hẳn những màn đó. Dùng tên hiển thị ở mục 4. |
| Ô nhập lại mật khẩu, luật mật khẩu chặt hơn contract, bắt đổi định kỳ, CAPTCHA | GOV.UK khuyên không làm |
| Toast là phản hồi lỗi duy nhất trong form quản trị; modal lồng modal | NN/g: lỗi phải hiện gần chỗ sai |
| Thêm bộ lọc phòng hay hãng tàu vào thanh lọc chung; tự làm mới theo thời gian thực | Giữ thanh lọc một hàng. Số liệu theo tháng, có dòng "Số liệu đến" là đủ. |

**Ngoại lệ (contract v1.19 mục 20.4, 20.6, 21/12/2026):** màn Điều hành ở chế độ Hiện tại và Chế độ TV tự tải lại mỗi 5 phút, ghi "Số liệu lúc HH:mm dd/MM"; các màn khác vẫn không tự làm mới.

## 5. Giả định và câu hỏi mở cho CR7

**Câu hỏi mở**
- **Q1 (contract mục 5):** `locked_out` và 429 không trả về thời điểm được thử lại, nên UI không thể nói "thử lại sau X phút". Đề xuất: `title` có ghi thời gian, hoặc thêm trường `retryAfterSeconds`.
- **Q2 (contract mục 10):** khi bị 401 thì chuyển về `/dang-nhap` mà không phân biệt "hết phiên" với "chưa đăng nhập". Đề xuất thêm tham số `reason=expired` để hiện câu giải thích.
- **Q3 (contract mục 8):** Alert chỉ có chuỗi `detail`. Vì vậy FE không định dạng đồng bộ được (điểm %, số tuyệt đối) và không làm được liên kết sâu. Đề xuất Alert có thêm `kpiCode`/`reportId`, `value`, `reference`, `unit`, `format`. Nếu có thêm số chi phí và KH chi phí, P0-1 sẽ viết được cả vế "vì sao".
- **Q4:** ngưỡng của KPI dải tối ưu (chiếm dụng) cần phòng Khai thác xác nhận.

**Giả định**
- BGĐ chủ yếu dùng laptop Windows đặt 125% (khung nhìn khoảng 1536×730) và điện thoại.
- Giả định này chưa được kiểm với người dùng thật. Sau khi xong P0, nên cho 5 người làm 5 câu hỏi ở mục 2.1.

## Nguồn

1. Stephen Few, Perceptual Edge:
   - [Common Pitfalls in Dashboard Design](https://www.perceptualedge.com/articles/Whitepapers/Common_Pitfalls.pdf) (02/2006)
   - [Bullet Graph Design Specification](https://www.perceptualedge.com/articles/misc/Bullet_Graph_Design_Spec.pdf) (sửa 10/2013)
2. NN/g, Laubheimer (2017): [Dashboards: Making Charts and Graphs Easier to Understand](https://www.nngroup.com/articles/dashboards-preattentive/)
3. NN/g, Laubheimer (2022): [Data Tables: Four Major User Tasks](https://www.nngroup.com/articles/data-tables/)
4. NN/g, Neusesser và Sunwall (2023): [Error-Message Guidelines](https://www.nngroup.com/articles/error-message-guidelines/)
5. IBCS:
   - [Standards 2.0](https://www.ibcs.com/standards/) (06/2026, đồng bộ với ISO 24896)
   - [Working Group: Mandatory vs optional notation](https://www.ibcs.com/wp-content/uploads/2018/12/IBCSWorkingGroup-Mandatory-vs-optional_2018-12-13_jf.pdf) (12/2018)
6. GOV.UK Design System:
   - [Passwords](https://design-system.service.gov.uk/patterns/passwords/)
   - [Password input](https://design-system.service.gov.uk/components/password-input/)
7. Carbon Design System:
   - [Login](https://carbondesignsystem.com/patterns/login-pattern/)
   - [Status indicators](https://carbondesignsystem.com/patterns/status-indicator-pattern/)
   - [Empty states](https://carbondesignsystem.com/patterns/empty-states-pattern/)
8. Microsoft Learn (cập nhật 27/11/2026): [Smart narrative](https://learn.microsoft.com/en-us/power-bi/visuals/power-bi-visualization-smart-narrative)
9. Atlassian: [Jira Admin Helper / Permission helper](https://support.atlassian.com/jira-cloud-administration/docs/use-the-jira-admin-helper)
10. World Bank:
    - [CPPI](https://www.worldbank.org/en/topic/transport/publication/cppi)
    - [Methodology Note](https://thedocs.worldbank.org/en/doc/aac122f6df85534428d66a7b9af4b7f6-0400012026/original/CPPI-Methodology-Note.pdf) (10/06/2026): chuẩn hoá theo cỡ tàu và số move mỗi lượt
