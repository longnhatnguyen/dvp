# Phase 3b: Tinh chỉnh UX các màn số liệu

- **Người làm:** NEYMAR-B, trong một worktree riêng tạo từ commit tài liệu v1.1 (sau `3fb93c9`).
- **Chạy song song với:** phase 2 (MODRIC, backend) và [phase 3a](phase-03-frontend.md) (NEYMAR-A, đăng nhập, khung, quản trị).
- **Luật:** [contract.md](contract.md) v1.1, mục 8 và 11.
- **Sở hữu file:** chỉ sửa file ở cột 3b, bảng "Sở hữu file" trong [phase 3a](phase-03-frontend.md). Giữ nguyên "Giao diện giữa 3a và 3b" ghi ở đó.
- **UX:** [báo cáo nghiên cứu](../reports/ux-research-261216-executive-dashboard.md), mục 2–4.

## Mục tiêu của user
User viết: "thật tinh hoa, dễ sử dụng và trực quan; không cần màu mè, quan trọng là phải thông minh, dễ sử dụng". Người dùng là Ban lãnh đạo: mở ra trong 30 giây phải biết kỳ này tốt hay xấu, vì sao, cần nhìn vào đâu.

## Ràng buộc cứng
- Mọi ràng buộc ở mục "Ràng buộc cứng" của phase 3a cũng áp cho 3b: công nghệ, không thêm gói npm, contract, accessibility, chữ, build, test hàm thuần, worktree, server, commit.
- **Skill:** gọi `ui-ux-pro-max`, `frontend-design` trước khi viết; gọi `dataviz` trước khi sửa biểu đồ; tự rà bằng `web-design-guidelines` trước khi bàn giao.
- **Chạy được với cả API cũ lẫn API v1.1.** API đang chạy chưa có các trường v1.1 (`alert.kpiCode`, `alert.reportId`, `alert.value`, …) và chưa có `scope`. Có trường thì dùng, thiếu thì lùi về hành vi cũ, ví dụ hiện `alert.detail`.
- **Số tiền** theo contract mục 11. CR7 đã làm quy tắc này trong `core/format.ts`; giữ nguyên.
- **Chữ do API trả** (tiêu đề, phụ đề, đơn vị của báo cáo) là việc của backend. Cần đổi thì ghi vào bàn giao, CR7 làm khi gộp.

## Fixture
- Số liệu thật của API hiện tại, tài khoản thấy hết: `<scratchpad>\fixtures\`. Gồm `meta.json`, `<tab>-2026-11-<plan|yoy>.json` cho cả 5 tab, và Tổng quan, Tài chính theo quý 4 và cả năm 2026.
- Bản có trường v1.1: tự chép rồi sửa tay theo contract mục 8.
- Bản theo quyền: tự cắt từ bản thấy hết theo contract mục 8. Ở Tổng quan:

| Tài khoản | Ô KPI | Báo cáo | Ghi chú |
|---|---|---|---|
| bgd | 8 ô | `ov_teu`, `ov_profit` | Đủ cảnh báo |
| tp.khaithac | teu, vessel_calls, gcr, port_stay, payroll | `ov_teu` | `scope` = KTCT; payroll có `target` null |
| tp.kythuat | gcr, port_stay, payroll | — | `scope` = KTVT |
| tp.taichinh | revenue, profit, payroll | `ov_profit` | `scope` = TCKT |
| nhansu | payroll, teu_per_worker | — | `scope` null |

Cảnh báo KPI được giữ khi màn gốc của KPI được phép và KPI không bị bỏ do phạm vi `own` (contract mục 8), nên không chỉ gồm 8 KPI ở ô. Ví dụ tp.taichinh vẫn có cảnh báo Chi phí, Biên lợi nhuận. Số liệu theo một phòng không có cảnh báo KPI vì không có kế hoạch. Cảnh báo khu bãi và cẩu cần quyền operations.

## Việc phải làm
Mã lấy theo báo cáo UX. Nghiệm thu ở cột cuối là điều kiện để coi việc đó xong.

| # | Việc | Nghiệm thu |
|---|---|---|
| P0-1 | **Dòng kết luận kỳ** ở Tổng quan, sinh bằng mẫu câu, không dùng LLM. Hàm thuần `core/period-summary.ts` nhận `Dashboard`. Câu gồm: tối đa 3 vế về sản lượng, doanh thu, lợi nhuận (vế nào có trong payload mới nói), so theo kịch bản "So với" đang chọn; các mục chưa đạt; số cảnh báo theo mức. Không có ngoại lệ thì ghi "Tất cả chỉ tiêu đạt kế hoạch". Số trong câu dùng cùng hàm định dạng với ô. | Spec với 11/2026 (plan và yoy) và fixture tp.kythuat. Số trong câu trùng số trong ô. Tối đa 2 dòng ở 1440px. |
| P0-2 | **Ngoại lệ lên đầu.** Thứ tự đọc: kết luận, rồi hàng "Cần chú ý" (nghiêm trọng trước, cuối hàng có "+N mục"), rồi ô KPI thấp hơn với sparkline mảnh, biểu đồ đặt cuối. Điện thoại giữ đúng thứ tự này. | Ở 1536×730 và 390×844, kết luận và ít nhất 3 mục nghiêm trọng hiện ra mà không cần cuộn. Kiểm bằng Playwright. |
| P0-3 | **Chênh lệch ghi cả số tuyệt đối lẫn %.** KPI dạng % ghi "điểm %". Dòng cùng kỳ ghi thêm giá trị năm trước. Cảnh báo có `value` và `reference` thì tự định dạng theo cùng quy tắc với ô. | Biên LN hiện "KH 39,9% · −2,3 điểm %". Lợi nhuận hiện "−1,02 tỷ (−3,7%)" (số tiền theo contract mục 11). Với fixture v1.1, ô và cảnh báo ra cùng một số. |
| P0-4 | **Đạt thì không cần nổi.** Bỏ huy hiệu xanh, thay bằng chữ xám "✓ Đạt KH". Chỉ giữ huy hiệu màu cho "cần theo dõi" và "chưa đạt". | Ở Tổng quan 11/2026 chỉ ô chưa đạt có huy hiệu màu. Trình đọc màn hình vẫn đọc được trạng thái. |
| P0-5 | **"So với" có tác dụng thấy được.** Dòng so sánh đang chọn lên đầu ô và in đậm; câu kết luận và huy hiệu dùng đúng kịch bản đó ("so với KH" hoặc "so với cùng kỳ"). | Bấm "Cùng kỳ" thì nửa trên màn hình đổi theo. |
| P0-6 | **Bảng lao động và quỹ lương theo phòng** (`wf_dept`). Mặc định mở dạng bảng. Mỗi cột một đơn vị, ghi ở tiêu đề cột: quỹ lương tính bằng tỷ đ với 2 chữ số thập phân, thu nhập tính bằng triệu đ/người/tháng. Có dòng Tổng; cột bình quân không lấy trung bình cộng các phòng. Sắp xếp được. Cột Phòng đứng yên khi cuộn ngang. Đổi tiêu đề thẻ là việc BE, CR7 làm khi gộp. | Mỗi cột chỉ một đơn vị. Dòng Tổng khớp ô KPI sau làm tròn (918 người; 15,5 tỷ). Ở 390px vẫn thấy cột Phòng và Quỹ lương. |
| P0-8 (nội dung) | **Giao diện co theo quyền.** Khi `dashboard.scope` khác null, thẻ có số nhân sự hoặc lương ghi phòng ngay trong thẻ, ví dụ "Quỹ lương · Kỹ thuật – Vật tư". `kpi.tab = "workforce"` cho biết ô nào là số nhân sự, lương. Lưới Tổng quan co theo số ô (2, 3, 5 hay 8). "Cần chú ý" trải hết chiều ngang khi không có báo cáo. | Với 5 fixture theo quyền, không màn nào có vùng trống rộng hơn 1 cột. Mọi số thuộc phạm vi một phòng đều có nhãn phòng trong thẻ. |
| P1-1 | **Cầu lợi nhuận** ở đầu màn Tài chính: KH (hoặc cùng kỳ, theo "So với"), rồi chênh lệch Doanh thu, chênh lệch Chi phí, ra TH. Tính ở FE từ KPI `revenue`, `cost`, `profit`. Lệch giữa doanh thu − chi phí và lợi nhuận quá 0,1 tỷ thì thêm cột "Khác". Màu theo tác động tốt hay xấu, không theo dấu. Có dạng bảng như mọi thẻ. | Tổng các cột bằng TH − KH, sai số tối đa 0,1 tỷ. Với 11/2026: KH 27,5 tỷ, doanh thu +1,50 tỷ, chi phí −2,52 tỷ, TH 26,5 tỷ. |
| P1-2 | **Liên kết sâu.** Bấm ô KPI hoặc mục "Cần chú ý" thì sang tab tương ứng, cuộn tới thẻ (theo `reportId`, rồi `kpiCode`, như contract mục 8), viền nhấn 2 giây và đặt focus. Không có thẻ khớp thì chỉ chuyển tab. Tự cuộn trong `tab-page.ts` sau khi số liệu tải xong; không sửa `app.config.ts`. Liên kết giữ nguyên query của bộ lọc. Tôn trọng `prefers-reduced-motion`. | Với fixture v1.1, bấm cảnh báo "Khu A" thì thẻ "Chiếm dụng bãi theo khu" nằm trong khung nhìn và đang có focus. |
| P1-3 | Biểu đồ thanh chỉ tô màu cột vượt `thresholds`; cột đạt dùng màu trung tính. Waterfall và biểu đồ cơ cấu dùng màu xám. | Đỏ chỉ còn ở trạng thái và chênh lệch. Cẩu QC06 và khu A có màu kèm nhãn. |
| P1-5 | Nút ‹ › sang kỳ trước, kỳ sau. Danh sách kỳ nhóm theo năm. Chỉ sửa `layout/filter-bar.ts`, dùng `options()`, `selected()`, `setPeriod()` có sẵn. | Một lần bấm là sang kỳ trước. Ở kỳ đầu và kỳ cuối, nút tương ứng bị vô hiệu. |
| P1-6 (bộ lọc, ô) | Ở điện thoại, bộ lọc gọn trong một dòng. Vùng chạm ≥ 44px khi `pointer: coarse`. Chữ phụ trong ô ≥ 14px. Dòng so sánh không xuống dòng. Khung, topbar và "Số liệu đến" là việc của 3a. | Ở 390×844, bộ lọc cao tối đa 56px, không nút nào nhỏ hơn 44px. |
| P1-7 | Giữ quy tắc tiền của contract mục 11. Thêm `core/format.spec.ts` khoá lại các ví dụ ở mục 11. | Spec xanh. |
| P1-13 (thẻ) | Tiêu đề thẻ đổi sang `h2`. | Cây heading mỗi trang: một `h1`, các thẻ là `h2`. |

**Không làm ở 3b:**
- P1-4: chờ phòng Khai thác chốt ngưỡng dải tối ưu (câu hỏi Q4).
- Bullet graph "% KH năm" của P1-5, cầu lợi nhuận theo khoản mục của P1-1, cột so cùng kỳ theo phòng của P0-6: đều cần backend.
- P1-12 và nhóm P2.

## Các bước
1. Đọc contract mục 8 và 11, báo cáo UX, code hiện tại. Gọi các skill.
2. Viết `core/format.spec.ts`, `core/period-summary.ts` và spec của nó.
3. Tổng quan: P0-1, P0-2, P0-8.
4. Ô KPI: P0-3, P0-4, P0-5, phần ô của P1-6.
5. Thẻ, bảng, biểu đồ: P0-6, P1-3, P1-13, rồi cầu lợi nhuận P1-1.
6. Liên kết sâu P1-2, bộ lọc P1-5 và phần bộ lọc của P1-6.
7. Kiểm bằng Playwright ở 1536×730, 1440×900 và 390×844, nền sáng và tối: fixture cũ, fixture v1.1, 5 fixture theo quyền.
8. Build 0 warning, spec xanh, rồi commit.

## Tiêu chí hoàn thành
- Build 0 warning. Spec xanh. Từ 375 đến 1440px không trang nào tràn ngang.
- Mỗi mục P0 có ảnh chụp hoặc kết quả Playwright làm bằng chứng, lưu trong scratchpad.
- Chạy đúng với cả fixture cũ lẫn fixture v1.1.
- `git diff --stat` chỉ có file thuộc cột 3b.
- Bàn giao không quá 25 dòng, gồm: nhánh và commit, các file chính, ảnh, chỗ lệch so với contract, chữ cần backend đổi, việc chưa làm.
