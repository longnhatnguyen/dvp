# Phase 2: Backend Identity, đăng nhập, chặn quyền, lọc phòng, nhật ký, test

- **Lead:** MODRIC, làm trong worktree riêng tạo từ commit của phase 1.
- **Luật:** [contract.md](contract.md). Mọi quyết định về contract do CR7 đưa ra.

## Mục tiêu của user
- Có đăng nhập, tạo tài khoản và phân quyền đầy đủ.
- "Các phòng ban không được xem data của nhau":
  - chặn theo màn;
  - ở màn Nhân sự & Lương, lọc theo phòng;
  - server lọc trước khi tính.

## Ràng buộc cứng
- **Framework và gói**
  - Giữ `net9.0`.
  - Chỉ được thêm các gói sau. Cần gói khác thì hỏi CR7.

    | Nhóm | Gói |
    |---|---|
    | Identity, DB | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 9.0.x, `Microsoft.EntityFrameworkCore.Sqlite` 9.0.x, `Microsoft.EntityFrameworkCore.Design` 9.0.x (PrivateAssets all) |
    | Tool | `dotnet-ef` 9.0.x, cài qua local tool manifest |
    | Test | `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing` 9.0.x |
- **Phạm vi sửa:** chỉ `backend/**` và `.gitignore`.
- **Contract:** làm đúng contract. Thấy sai hoặc thiếu thì báo CR7, không tự đổi.
- **Bí mật**
  - Không để mật khẩu mặc định trong code, repo hay fixture.
  - DB, khoá Data Protection và `demo-accounts.txt` nằm trong `backend/DvpDashboard.Api/App_Data/` và phải có trong `.gitignore`.
- **Lọc phòng ở một điểm duy nhất, trước khi tổng hợp.** Không báo cáo hay KPI nào được đọc `IPortDataSource.Workforce` mà không đi qua accessor có phạm vi.
- **Build và test:** build 0 warning, `dotnet test` xanh.
- **Server:** không động tới server của user (:5051, :4200, :5052). Muốn chạy thử thì dùng cổng 5061.
- **Commit**
  - Commit trên nhánh worktree, không push.
  - Định dạng Conventional Commits, tiếng Việt có dấu, không trailer.
  - Viết message bằng `git commit -F - <<'EOF'`.

## Thiết kế hiện tại
Được phép phản biện. Thấy chỗ nào sai thì báo CR7 kèm kịch bản lỗi cụ thể.

**Identity và cookie**
- Đăng ký bằng `AddIdentityCore<AppUser>().AddRoles<AppRole>().AddEntityFrameworkStores<AuthDbContext>().AddSignInManager()`, cùng `AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies()`.
- Cookie `dvp.auth`. Sự kiện cookie trả 401/403 kèm ProblemDetails, không redirect.
- `AppUser` có: `FullName`, `DepartmentCode?`, `IsDisabled`, `MustChangePassword`, `LastLoginAt`.
- `AppRole` có: `Description`, `IsSystem`. Quyền lưu dưới dạng role claim `perm`.
- Claims principal factory thêm các claim: `full_name`, `department`, `must_change_password`.

**Phiên**
- `SecurityStampValidatorOptions.ValidationInterval` đọc từ `Auth:ClaimsRefreshSeconds`, mặc định 60. Test đặt 0 để kiểm đổi quyền.
- Khoá tài khoản và đặt lại mật khẩu đều gọi `UpdateSecurityStampAsync`.

**Đăng nhập**
- Trình tự:
  1. `FindByNameAsync`.
  2. `CheckPasswordSignInAsync(..., lockoutOnFailure: true)`.
  3. Mật khẩu đúng mà tài khoản `IsDisabled` thì trả `disabled`.
  4. `SignInAsync(isPersistent: false)`.
  5. Ghi `LastLoginAt`.
- Khoá 15 phút sau 5 lần sai.
- Mật khẩu: `RequiredLength` 10, `RequireDigit`, thêm validator bắt có chữ cái; tắt các yêu cầu khác.
- Dùng `IdentityErrorDescriber` tiếng Việt cho các lỗi có dùng tới.

**Bảo vệ request**
- **Rate limit:** policy `login`, cửa sổ cố định theo IP. Số lần lấy từ `RateLimit:LoginPerMinute`, mặc định 10; test nâng lên.
- **Antiforgery:**
  - Cấu hình `HeaderName = "X-XSRF-TOKEN"`.
  - Một middleware đặt **sau** `UseAuthorization` kiểm POST/PUT/PATCH/DELETE trên `/api/*`, trừ login. Sai thì trả 400 `xsrf_invalid`. Đặt sau để phiên hết hạn trả 401, không trả 400.
  - `GET /api/auth/me` gọi `GetAndStoreTokens` rồi đặt cookie `XSRF-TOKEN`.
- **Bắt đổi mật khẩu:** middleware cũng đặt sau `UseAuthorization`, dựa vào claim `must_change_password`.
- **Thứ tự pipeline:**
  1. HttpLogging
  2. ExceptionHandler
  3. StatusCodePages
  4. no-store
  5. RateLimiter
  6. Authentication
  7. Authorization
  8. Bắt đổi mật khẩu
  9. Antiforgery
  10. Endpoints

**Lưu trữ**
- Khoá Data Protection: `PersistKeysToFileSystem(App_Data/keys)`, để cookie còn hiệu lực sau khi restart.
- DB:
  - `ConnectionStrings:Auth`, mặc định `Data Source=App_Data/dvp-auth.db`.
  - Gọi `MigrateAsync()` khi khởi động.
  - Migration đầu tiên tên `InitialAuth`.

**Seed** (chạy lại nhiều lần không sinh trùng)
- Tạo 7 vai trò mẫu theo tên nếu chưa có.
- Tạo tài khoản `admin`.
- Tạo tài khoản demo khi chạy Development, hoặc khi `Seed:DemoUsers=true`.
- Mật khẩu lấy từ `Seed:AdminPassword` và `Seed:DemoPassword`. Thiếu thì sinh ngẫu nhiên và ghi vào `App_Data/demo-accounts.txt`.
- Production: chưa có tài khoản nào mà thiếu `AdminPassword` thì dừng khởi động.

**Phạm vi dữ liệu**
- `AccessScope` (các tab được xem, phạm vi workforce, phòng ban) tính từ claims.
- `PortMetrics` đổi thành bản theo từng request, có phạm vi.
- Accessor `Workforce(range)`:
  - phạm vi `own`: lọc theo `DepartmentCode`;
  - không có quyền: trả rỗng.
- `DashboardService.Build(tab, period, yoy, scope)` lọc KPI, báo cáo và cảnh báo theo contract mục 8, rồi điền `DashboardDto.Scope`.

**Dữ liệu nguồn:** thêm `IPortDataSource.Departments` (Code, Name) và `WorkforceMonth.DepartmentCode`. Mock gán mã theo contract mục 3.

**Nhật ký**
- Bảng `AuditEntries` gồm: `Id`, `AtUtc`, `UserName`, `Action`, `Detail` (≤ 500 ký tự), `Ip`.
- Một service ghi nhật ký. Endpoint đọc có lọc và phân trang theo contract mục 7.

## Các bước
1. **Dữ liệu:** Departments và DepartmentCode.
2. **Phạm vi:** `AccessScope`, `PortMetrics` có phạm vi, lọc trong `DashboardService` và `TabReports`. Dùng grep chứng minh không còn chỗ nào đọc lương trực tiếp.
3. **Lưu trữ:** Identity, DB, migration, seed, Data Protection.
4. **Endpoint đăng nhập:** endpoint auth, sự kiện cookie, bắt đổi mật khẩu, antiforgery, rate limit.
5. **Quản trị:** endpoint quản trị, các guardrail, nhật ký.
6. **Test:** làm project test, xem mục dưới.
7. **Hoàn tất:** build 0 warning, test xanh, commit.

## Test bắt buộc
Dùng xUnit với `WebApplicationFactory<Program>`. Mỗi lớp test dùng một file SQLite tạm, và `Seed:DemoPassword` được sinh ngẫu nhiên khi chạy test.

| # | Nhóm | Kịch bản và kết quả mong đợi |
|---|---|---|
| 1 | Ẩn danh | Mọi `/api/*`, trừ login, đều trả 401. |
| 2 | Ma trận quyền | 6 tài khoản demo × 5 tab: trả 200 hoặc 403 đúng contract mục 9. |
| 3 | Overview | Tập mã KPI của từng tài khoản đúng quyền.<br>`ov_teu` và `ov_profit` có hay không đúng quyền.<br>Cảnh báo ô bãi và cẩu chỉ có khi tài khoản có quyền operations. |
| 4 | Lọc phòng | tp.kythuat mở workforce:<br>– `scope.departmentCode` là `KTVT`;<br>– headcount bằng tổng headcount của KTVT tính thẳng từ data source;<br>– JSON không chứa tên hay mã của 7 phòng còn lại;<br>– không có `payroll_per_teu` và `teu_per_worker`;<br>– báo cáo chỉ còn `wf_structure`;<br>– target là null. |
| 5 | Xem toàn bộ | nhansu và bgd thấy đủ 8 phòng. |
| 6 | Hồi quy A1 | 2 user và 1 người ẩn danh gọi cùng một URL; không ai nhận response của người khác. |
| 7 | XSRF | POST thiếu header trả 400 `xsrf_invalid`.<br>Có header lấy từ `GET me` thì qua. |
| 8 | Lockout | Sai 5 lần thì lần thứ 6, dù đúng mật khẩu, trả 401 `locked_out`. |
| 9 | Bắt đổi mật khẩu | Tài khoản mới tạo gọi `/api/meta` thì nhận 403 `must_change_password`.<br>Đổi mật khẩu xong thì nhận 200. |
| 10 | Guardrail | Tự khoá mình: 409 `self_action`.<br>Khoá admin cuối cùng: 409 `last_admin`.<br>Xoá vai trò hệ thống: 409 `system_role`.<br>Xoá vai trò đang dùng: 409 `role_in_use`. |
| 11 | Đổi quyền | Bỏ quyền finance khỏi vai trò, rồi gọi lại bằng phiên cũ: nhận 403. |
| 12 | Hồi quy V2 | Tháng 2/2025, chế độ yoy: `previous.teu` bằng `value.teu` của tháng 2/2024. |
| 13 | Nhật ký | Đăng nhập sai, đăng nhập đúng, tạo user, xem workforce đều có bản ghi với đúng action. |

## Tiêu chí hoàn thành
- Test xanh, build 0 warning, có migration `InitialAuth`.
- Kết quả grep cho thấy dữ liệu lương chỉ được đọc qua accessor có phạm vi (ngoài data source và mock).
- Chạy thử API ở cổng 5061, đăng nhập bằng tài khoản trong `demo-accounts.txt`, gọi được `me` và `dashboard`.
- Bàn giao không quá 25 dòng, gồm:
  - nhánh và commit;
  - các file chính;
  - lệnh chạy test và kết quả;
  - những chỗ lệch contract (đã báo CR7 chưa);
  - rủi ro còn lại.
