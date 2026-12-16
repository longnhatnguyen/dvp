# Phase 3a: Frontend đăng nhập, khung, guard, quản trị

- **Người làm:** NEYMAR-A, trong một worktree riêng tạo từ commit tài liệu v1.1 (sau `3fb93c9`).
- **Chạy song song với:** phase 2 (MODRIC, backend) và [phase 3b](phase-03b-ux-refine.md) (NEYMAR-B, tinh chỉnh UX các màn số liệu). Hai bên frontend sửa hai bộ file tách rời, xem mục "Sở hữu file".
- **Luật:** [contract.md](contract.md) v1.1, các mục 1, 2 và 4–11.
- **UX:** [báo cáo nghiên cứu](../reports/ux-research-261216-executive-dashboard.md). Việc của 3a nằm ở cuối file này.

## Mục tiêu của user
- **Đăng nhập và phân quyền:** các phòng ban không xem được dữ liệu của nhau.
- **Giao diện:** user viết "thật tinh hoa, dễ sử dụng và trực quan; không cần màu mè, quan trọng là phải thông minh, dễ sử dụng". Người dùng là Ban lãnh đạo.

## Ràng buộc cứng
- **Công nghệ:** giữ nguyên những gì đang có. Angular 21 (standalone, zoneless, signals, `httpResource`, OnPush), ECharts 6, reactive forms của `@angular/forms`. **Không thêm gói npm.**
- **Phạm vi:** chỉ sửa file thuộc 3a ở mục "Sở hữu file". Cần sửa file khác thì báo CR7.
- **Contract là luật:** route, mã lỗi, shape dữ liệu. Thấy sai hoặc thiếu thì báo CR7, không tự đổi.
- **Skill:**
  - Gọi `ui-ux-pro-max` và `frontend-design` trước khi viết UI mới.
  - Trước khi bàn giao, tự rà bằng `web-design-guidelines`.
- **Giao diện:**
  - Dùng lại design token trong `src/styles.scss` (màu, bo góc, khoảng cách, sáng/tối).
  - Màu chỉ dùng khi mang ý nghĩa.
  - Icon lấy từ `shared/icon.ts`, không dùng emoji.
  - Mục 4 "Không nên làm với BGĐ" của báo cáo UX là ràng buộc.
- **Accessibility:**
  - Mọi input có label.
  - Focus nhìn thấy rõ.
  - Phím Esc đóng dialog và menu.
  - Thông báo lỗi đặt trong `role="alert"` hoặc `aria-live`.
  - Vùng chạm ≥ 44px.
  - Từ 375 đến 1440px không bị tràn ngang.
  - Tôn trọng `prefers-reduced-motion`.
- **Chữ:** tiếng Việt có dấu.
- **Build:** `npx ng build` 0 warning.
- **Test hàm thuần:** đặt trong `*.spec.ts` (bản build app đã loại các file này). Chạy bằng esbuild có sẵn trong `node_modules` và `node:test`, không thêm gói. Từ `frontend/`:
  `npx esbuild src/app/<file>.spec.ts --bundle --platform=node --format=esm --outfile=<scratchpad>/<file>.mjs && node --test <scratchpad>/<file>.mjs`
- **Worktree:** worktree không có `node_modules`. Tạo junction tới bản ở cây chính, không `npm install`:
  `cmd /c mklink /J "<worktree>\frontend\node_modules" "e:\tool Facebook, zalo\dvp\frontend\node_modules"`
- **Server:** không động tới server của user (:4200, :5051, :5052).
  - `<scratchpad>` là thư mục tạm của phiên CR7 trên máy dev, không nằm trong repo. Đường dẫn đầy đủ có trong brief giao việc.
  - Kiểm tra giao diện bằng Playwright: build ra scratchpad, chặn mọi request và trả fixture theo contract. Mẫu: `<scratchpad>\fe_verify.py`.
  - Fixture số liệu thật của API hiện tại (tài khoản thấy hết, chưa có trường v1.1) nằm ở `...\scratchpad\fixtures\`. Fixture auth (MeDto, lỗi, trang quản trị) tự dựng theo contract.
- **Commit:**
  - Commit trên nhánh worktree, không push.
  - Định dạng Conventional Commits, tiếng Việt có dấu, không trailer.
  - Dùng `git commit -F - <<'EOF'`.

## Sở hữu file
Đường dẫn tính từ `frontend/src/app/`.

| | 3a (NEYMAR-A) | 3b (NEYMAR-B) |
|---|---|---|
| Được sửa | `app.*`, `app.config.ts`, `app.routes.ts`, `layout/shell*` (mới), `core/auth*` (mới), `core/dashboard-state.ts`, `shared/page-state.ts`, `features/auth/**`, `features/admin/**`, `features/forbidden/**` (mới) | `features/overview-page.*`, `features/tab-page.ts`, `shared/kpi-tile.*`, `shared/report-card.*`, `shared/report-table.ts`, `shared/chart-options.ts`, `shared/echart.ts`, `core/format.ts`, `core/tabs.ts`, `core/period-summary.ts` (mới), `layout/filter-bar.ts` |
| Dùng chung, chỉ thêm | `shared/icon.ts`: thêm ngay dưới dòng `// --- phase 3a ---`. `src/styles.scss`: thêm dưới dòng `// ===== Phase 3a =====` | `shared/icon.ts`: dưới `// --- phase 3b ---`. `src/styles.scss`: dưới `// ===== Phase 3b =====` |
| Rule có sẵn trong `styles.scss` được sửa | Nhóm Base (`html`, `body`, `.skip-link`, `.sr-only`), `.error-box*`, `.btn`, `.icon-btn` | `.page-head*`, `.page-body*`, `.kpi-grid*`, `.report-grid`, `.card*`, `.badge*`, `.delta*`, `.data-table`, `.skeleton__*`, `.seg`, `.select` |

- Không ai sửa: design token ở đầu `styles.scss`, `core/models.ts` (CR7 giữ), `core/theme.ts`, `main.ts`, `index.html`. Cần đổi thì báo CR7.
- **Giao diện giữa 3a và 3b**, để khi gộp không vỡ. 3a chỉ được thêm, không đổi hay bỏ:
  - `DashboardState.dashboard(tab)` vẫn trả `{ resource, data }`; `resource` vẫn có `isLoading`, `error`, `reload`.
  - `<app-page-state>` giữ các input `resource`, `hasData`, `title`, `periodLabel` và vẫn chiếu nội dung con.
  - Route data `tab` vẫn bind vào input `tab` của `TabPage`.
  - `TABS` và `tabPath()` trong `core/tabs.ts` là của 3b. 3a đọc và lọc menu theo quyền ở shell, không sửa file.

## Thiết kế hiện tại
Được phép phản biện. Thấy chỗ nào không ổn thì báo CR7 kèm kịch bản lỗi cụ thể.

- **Khung và route**
  - `App` chỉ còn `<router-outlet/>`.
  - Sidebar, topbar và bộ lọc chuyển sang `layout/shell.ts`. Shell là route cha, gắn `authGuard` và `mustChangeGuard`.
- **`core/auth.ts`**
  - `AuthService` có: signal `me`, `load()`, `login()`, `logout()`, `changePassword()`, `canView(tab)`, `homePath()`.
  - Nạp bằng `provideAppInitializer`.
- **Guards**
  - `authGuard`, `mustChangeGuard`.
  - `guestGuard` cho trang `/dang-nhap`.
  - `tabGuard`: không có quyền thì chuyển sang `/khong-co-quyen`.
  - `adminGuard(area)`.
  - Route `''` và `**` chuyển về `homePath()`.
- **Interceptor và XSRF**
  - Interceptor làm theo contract mục 10, kể cả `reason=expired` (v1.1).
  - XSRF dùng cơ chế sẵn có của HttpClient: cookie `XSRF-TOKEN`, header `X-XSRF-TOKEN`.
  - Đăng nhập thành công và đăng xuất đều điều hướng cứng bằng `location.assign`, để không còn state của phiên trước.
- **Lỗi khi tải số liệu, xử lý theo status** (VAN_DIJK R1: ép 403 thì số lương tháng trước vẫn đọc được dưới lớp mờ, bấm "Thử lại" lỗi mãi)
  - 401: interceptor chuyển sang `/dang-nhap?returnUrl=…` theo contract mục 10.
  - 403 `must_change_password`: chuyển sang `/doi-mat-khau`.
  - 403 `forbidden` hoặc `forbidden_tab`:
    - xoá ngay số cũ trên màn, không giữ dữ liệu kỳ trước như khi lỗi mạng;
    - nạp lại `me`, rồi chuyển sang tab còn được xem, hoặc `/khong-co-quyen`;
    - không có nút "Thử lại".
  - Lỗi mạng và 5xx: giữ cách hiện tại (banner, số cũ làm mờ, nút "Thử lại").
  - Lần tải đầu mà gặp 4xx thì không được hiện câu "Kiểm tra kết nối tới máy chủ".
  - Chỗ sửa: `core/dashboard-state.ts`, nơi `linkedSignal` đang giữ dữ liệu cũ với mọi loại lỗi, và `shared/page-state.ts`.
- **Điều hướng**
  - Menu chỉ hiện những tab được phép.
  - Nhóm "Quản trị" chỉ hiện khi `me.admin` khác rỗng.
  - Bộ lọc kỳ chỉ có ở 5 màn số liệu.
- **Topbar:** menu người dùng gồm tên, phòng, "Đổi mật khẩu", "Đăng xuất". Dùng được bằng bàn phím.
- **Chip phạm vi:** tính từ `me`, không cần số liệu của trang. Khi `workforceScope = "own"` và đang ở Tổng quan hoặc Nhân sự & Lương thì hiện "Lương: chỉ <tên phòng>". Nhãn phòng trong từng thẻ là việc của 3b.
- **Trang quản trị** (tải lười)
  - **Tài khoản:**
    - Bảng có ô tìm kiếm.
    - Tạo và sửa trong `<dialog>`.
    - Đặt lại mật khẩu: mật khẩu tạm chỉ hiện một lần, có nút sao chép.
    - Khoá và mở khoá tài khoản.
    - Khi chọn vai trò, xem trước tài khoản sẽ thấy gì ("Tài khoản này sẽ thấy: …").
    - Cảnh báo nếu chọn vai trò có quyền xem lương phòng mình (`tab:workforce:own`) mà chưa chọn phòng.
  - **Vai trò:**
    - Ma trận quyền.
    - Nhân sự & Lương chọn bằng radio: Không / Phòng mình / Tất cả.
    - Vai trò hệ thống bị khoá các ô quyền quản trị.
  - **Nhật ký:** lọc theo ngày, người, hành động; có phân trang.

## Các bước
1. Đọc contract, báo cáo UX và code hiện tại. Gọi các skill UI.
2. Làm lõi auth: service, guards, interceptor, initializer, models.
3. Làm shell và routes: nav theo quyền, menu người dùng, chip phạm vi.
4. Làm 3 trang: đăng nhập, đổi mật khẩu, không có quyền.
5. Làm 3 trang quản trị.
6. Làm các mục UX trong danh sách cuối file.
7. Kiểm bằng Playwright với fixture, ở 1440 và 375px, cả nền sáng lẫn nền tối:
   - đăng nhập, mỗi mã lỗi một lần;
   - bị bắt đổi mật khẩu;
   - menu của bgd, tp.kythuat và admin;
   - 403 `forbidden_tab` khi đang xem Nhân sự & Lương: số cũ biến mất, không có nút "Thử lại";
   - các trang quản trị.
8. Build 0 warning, spec hàm thuần xanh, rồi commit.

## Tiêu chí hoàn thành
- Build 0 warning, không có trang nào tràn ngang.
- Có ảnh chụp các màn mới trong scratchpad.
- Mọi mã lỗi trong contract đều có thông báo tiếng Việt, hiện đúng chỗ.
- Không đổi giao diện giữa 3a và 3b đã ghi ở trên.
- Bàn giao không quá 25 dòng, gồm: nhánh và commit, các file chính, ảnh, chỗ lệch so với contract, việc chưa làm.

## Danh sách UX phải làm (CR7 chốt ngày 16/12)
Mã lấy theo báo cáo UX. Nghiệm thu ở cột cuối là điều kiện để coi việc đó xong.

| # | Việc | Nghiệm thu |
|---|---|---|
| P0-7 | Đăng nhập và đổi mật khẩu theo checklist mục 3.4 của báo cáo. Thêm từ contract v1.1: có `retryAfterSeconds` thì ghi "Thử lại sau N phút" (dưới 1 phút ghi theo giây); có `reason=expired` thì ghi "Phiên làm việc đã hết hạn. Vui lòng đăng nhập lại." | Đạt toàn bộ checklist 3.4, ở 390px, bằng bàn phím, nền sáng và tối. Mỗi mã lỗi đăng nhập có một ảnh. |
| P0-8 (khung) | Sidebar và thanh đáy chỉ có mục được phép, không có mục xám. Thanh đáy co số cột theo số mục. Chip phạm vi như ở mục Thiết kế. | Với 6 tài khoản demo, menu khớp cột "Thấy" ở contract mục 9. |
| P0-9 | Quản trị an toàn: thao tác không đảo ngược được thì hiện câu hậu quả và hỏi xác nhận (ví dụ "Phiên của {tên} bị huỷ trong ≤ 1 phút"). Mỗi mã 409 có thông điệp tiếng Việt riêng. Mật khẩu tạm chỉ hiện một lần, có nút "Sao chép". Ẩn thao tác chắc chắn bị chặn (tự khoá mình, tự đặt lại mật khẩu). | Không có đường nào dẫn tới lỗi `self_action`. |
| P1-6 (khung) | Topbar dính khi cuộn. "Số liệu đến" vẫn hiện trên điện thoại. Vùng chạm ≥ 44px khi `pointer: coarse` cho nav, menu người dùng, nút đổi giao diện. Bên trong bộ lọc là việc của 3b. | Ở 390×844 không nút nào của khung nhỏ hơn 44px; phần dính trên cùng không quá 2 hàng. |
| P1-8 | Ma trận quyền: vai trò × quyền, nhóm theo contract mục 4, dùng tên hiển thị. Phạm vi Nhân sự chọn bằng radio. Vai trò hệ thống có biểu tượng khoá kèm lý do. Trước khi lưu, hiện thay đổi, số tài khoản bị ảnh hưởng và dòng "hiệu lực trong ≤ 1 phút". Không có nút xoá khi `userCount > 0`. | Ở 1440px thấy đủ 7 vai trò × 8 quyền, không cuộn ngang. |
| P1-9 | Xem trước "tài khoản này sẽ thấy gì" khi gán vai trò và phòng. Hàm thuần chạy theo contract mục 4 và 8, có spec. Không cần endpoint. | Với 6 tài khoản ở mục 9, xem trước khớp cột "Thấy". |
| P1-10 | Nhật ký: lọc theo ngày (mặc định 7 ngày, nút nhanh Hôm nay/7/30 ngày), người dùng và nhóm hành động. Bộ lọc lưu trên URL. Hiện giờ Việt Nam. Sự kiện an ninh có icon kèm chữ. Khi trống thì phân biệt "không có hoạt động" với "không khớp bộ lọc". | Nút Back giữ nguyên bộ lọc. Khi trống có nút "Mở rộng 30 ngày". |
| P1-11 | Trang không có quyền nói rõ lý do, liệt kê các màn được xem và cách xin thêm quyền. | Luôn có ít nhất 1 liên kết để đi tiếp. |
| P1-13 (khung) | `scroll-padding-top` bằng chiều cao phần dính trên cùng. | Shift+Tab không còn bị thanh dính che. |

**Không làm ở 3a:** P1-12 (nhớ kiểu kỳ theo người dùng) và nhóm P2.
