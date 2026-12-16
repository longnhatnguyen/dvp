# Phase 3: Frontend đăng nhập, khung, guard, quản trị và tinh chỉnh UX

- **Người làm:** NEYMAR, trong một worktree riêng tạo từ commit phase 1.
- **Luật:** [contract.md](contract.md), các mục 2 và 4–10.
- **UX:** [báo cáo nghiên cứu](../reports/ux-research-261216-executive-dashboard.md). Những mục phải làm nằm ở cuối file này.

## Mục tiêu của user
- **Đăng nhập và phân quyền:** các phòng ban không xem được dữ liệu của nhau.
- **Giao diện:** user viết "thật tinh hoa, dễ sử dụng và trực quan; không cần màu mè, quan trọng là phải thông minh, dễ sử dụng". Người dùng là Ban lãnh đạo.

## Ràng buộc cứng
- **Công nghệ:** giữ nguyên những gì đang có. Angular 21 (standalone, zoneless, signals, `httpResource`, OnPush), ECharts 6, reactive forms của `@angular/forms`. **Không thêm gói npm.**
- **Phạm vi:** chỉ sửa `frontend/**`.
- **Contract là luật:** route, mã lỗi, shape dữ liệu. Thấy sai hoặc thiếu thì báo CR7, không tự đổi.
- **Skill:**
  - Gọi `ui-ux-pro-max` và `frontend-design` trước khi viết UI mới.
  - Trước khi bàn giao, tự rà bằng `web-design-guidelines`.
- **Giao diện:**
  - Dùng lại design token trong `src/styles.scss` (màu, bo góc, khoảng cách, sáng/tối).
  - Màu chỉ dùng khi mang ý nghĩa.
  - Icon lấy từ `shared/icon.ts`, không dùng emoji.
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
- **Worktree:** worktree không có `node_modules`. Tạo junction tới bản ở cây chính, không `npm install`:
  `cmd /c mklink /J "<worktree>\frontend\node_modules" "e:\tool Facebook, zalo\dvp\frontend\node_modules"`
- **Server:** không động tới server của user (:4200, :5051, :5052). Kiểm tra giao diện bằng Playwright, chặn mọi request và trả fixture theo contract. Mẫu: `C:\Users\nhatnl\AppData\Local\Temp\claude\f89e7410cd1a7d60\d4ee5660-8262-4185-a1f0-df008c57fc41\scratchpad\fe_verify.py`.
- **Commit:**
  - Commit trên nhánh worktree, không push.
  - Định dạng Conventional Commits, tiếng Việt có dấu, không trailer.
  - Dùng `git commit -F - <<'EOF'`.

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
  - Interceptor làm theo contract mục 10.
  - XSRF dùng cơ chế sẵn có của HttpClient: cookie `XSRF-TOKEN`, header `X-XSRF-TOKEN`.
  - Đăng nhập thành công và đăng xuất đều điều hướng cứng bằng `location.assign`, để không còn state của phiên trước.
- **Điều hướng**
  - Menu chỉ hiện những tab được phép.
  - Nhóm "Quản trị" chỉ hiện khi `me.admin` khác rỗng.
  - Bộ lọc kỳ chỉ có ở 5 màn số liệu.
- **Topbar:** menu người dùng gồm tên, phòng, "Đổi mật khẩu", "Đăng xuất". Dùng được bằng bàn phím.
- **Chip phạm vi:** khi `dashboard.scope` khác null thì hiện chip "Phạm vi: <phòng>".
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
   - các trang quản trị.
8. Build 0 warning, rồi commit.

## Tiêu chí hoàn thành
- Build 0 warning, không có trang nào tràn ngang.
- Có ảnh chụp các màn mới trong scratchpad.
- Mọi mã lỗi trong contract đều có thông báo tiếng Việt, hiện đúng chỗ.
- Bàn giao không quá 25 dòng, gồm: nhánh và commit, các file chính, ảnh, chỗ lệch so với contract, việc chưa làm.

## Danh sách UX phải làm
CR7 sẽ chốt danh sách này sau khi có báo cáo nghiên cứu UX.
