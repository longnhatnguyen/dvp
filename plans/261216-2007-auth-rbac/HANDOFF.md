# Bàn giao phiên làm việc (tối 16/12/2026)

Dành cho người tiếp tục, kể cả Claude ở máy khác. Đọc file này trước, rồi [plan.md](plan.md) và [contract.md](contract.md).

## 1. Đang ở đâu
- **Code đã xong:**
  - Đăng nhập, phân quyền theo màn và theo phòng, 3 trang quản trị.
  - Làm lại 5 màn số liệu theo [báo cáo UX](../reports/ux-research-261216-executive-dashboard.md), đủ nhóm P0 và P1.
- **Nhánh:** tất cả nằm ở nhánh `feature/auth-rbac-ux`. `main` trên GitHub vẫn ở `030d1ab`; nhánh này chưa được gộp vào `main`.
- **Kiểm tra trên đúng commit được push** (chạy tối 16/12):
  - build backend và frontend: 0 warning;
  - `dotnet test`: 112/112;
  - spec frontend: 57/57.
- **Review:** mọi lỗi chặn merge đã tìm ra đều đã sửa. Còn **4 lượt soát lại bị dừng giữa chừng** khi user cho tạm nghỉ (mục 4). Phải chạy lại và không còn lỗi chặn merge thì mới gộp vào `main`.
- **Chế độ làm việc user đã đặt:** "cứ tự động làm, làm liên tục, P0–P1 không cần tôi quyết định". Chỉ push khi user bảo; lần push này user yêu cầu để mai làm tiếp ở máy khác.

## 2. Chạy trên máy mới
Cần .NET 10 SDK, Node 22 (npm 10.9), Chrome. Script kiểm tra cần thêm Python, `playwright` và `requests`.

```bash
git clone https://github.com/longnhatnguyen/dvp.git && cd dvp
git checkout feature/auth-rbac-ux

# Backend, http://localhost:5051. Lần chạy đầu tự tạo DB `DvpDashboard` trên `.\SQLEXPRESS` (từ 17/12/2026, thay SQLite) và seed 6 tài khoản demo.
cd backend/DvpDashboard.Api
dotnet run
#   Mật khẩu demo sinh ngẫu nhiên, ghi ở App_Data/demo-accounts.txt (đã gitignore).
#   Muốn đặt trước: biến Seed__DemoPassword, phải có trước lần chạy đầu (khi DB chưa có).
#   PowerShell: $env:Seed__DemoPassword = "..."

# Test backend
cd .. && dotnet test DvpDashboard.Tests

# Frontend, http://localhost:4200, mọi lời gọi /api chuyển sang :5051
cd ../frontend && npm ci && npx ng serve
```

**Spec frontend** chưa nối vào `npm test`, nên chạy tay. Các file: `core/format`, `core/period-summary`, `core/auth-rules`, `features/admin/visibility`, `shared/chart-options`. Lệnh cho từng file:
```bash
npx esbuild src/app/core/format.spec.ts --bundle --platform=node --format=esm --outfile=/tmp/x.mjs && node --test /tmp/x.mjs
```

**Tài khoản demo** (contract mục 9), dùng chung một mật khẩu:

| Tài khoản | Thấy gì |
|---|---|
| `bgd` | Cả 5 màn, lương mọi phòng |
| `tp.khaithac` | Tổng quan, Sản lượng, Khai thác, lương phòng KTCT |
| `tp.kythuat` | Tổng quan, Khai thác, lương phòng KTVT |
| `tp.taichinh` | Tổng quan, Tài chính, lương phòng TCKT |
| `nhansu` | Tổng quan, Nhân sự & Lương mọi phòng |
| `admin` | Chỉ 3 trang quản trị |

Script kiểm tra trên app thật nằm ở `scripts/e2e/` (xem README trong thư mục đó).

## 3. Trạng thái từng phần

| Phần | Commit cuối | Bằng chứng |
|---|---|---|
| Backend: Identity, cookie, XSRF, lọc theo phòng, quản trị, nhật ký | `3dd65ec` | 112 test xanh. CR7 tự chạy lại kịch bản C1 (khoá tài khoản) và N1 (chiếm quyền qua reset-password) bằng request thật: đều bị chặn |
| Test backend `backend/DvpDashboard.Tests` | `956dc92` | 112 test. Người viết đã gài thử lỗi để chứng minh test bắt được |
| FE 3a: đăng nhập, khung, guard, interceptor, xử lý lỗi theo status | `ca426e9` | Spec 20/20. CR7 tự thử 4 kiểu `returnUrl` độc hại: không request nào ra ngoài |
| FE 3b: 5 màn số liệu | `4dcb2de` | Spec 25/25. Người viết báo đã quét tràn chữ ở 360–1940px; chưa ai kiểm lại |
| FE 3c: 3 trang quản trị | `7dd4177` | Spec 12/12. Mới thử trên dữ liệu giả, **chưa ai soát** |
| Gộp | `19c3355` (`integ`) | Route quản trị đã nối vào 3 trang thật; bỏ icon khai báo trùng |

## 4. Review: đã làm và còn dở

**Đã xong và đã sửa**
- **Backend, VAN_DIJK trên `210506f`:**
  - C1: tài khoản bị khoá giữ được phiên.
  - Đăng xuất không thu hồi phiên; nhật ký tràn trang.
- **Backend, review đối kháng trên `210506f`:**
  - F2: admin bị khoá tự mở khoá.
  - F3: khoá tạm hỏng khi request đồng thời.
  - F4: dò mật khẩu qua đổi mật khẩu.
  - F5: làm ngập nhật ký.
  - F7–F9: lỗi tham số, `userName` bẩn, rate limit theo IPv6.
- **Backend, VAN_DIJK soát lại `f160922`:**
  - N1 (Critical): chiếm quyền hệ thống qua reset-password.
  - N2, N3, N5, N7.
  - 2 chỗ lệch contract do KANTÉ tìm ra.
- **FE 3a trên `b79c509`:**
  - 2 Critical: open redirect qua `returnUrl`; bấm Back sau đăng xuất lộ số và mật khẩu (bfcache).
  - 3 Important: hai tab không đồng bộ; `me` 401 không về trang đăng nhập; `me` lỗi lúc khởi động.
  - 5 Minor.
- **FE 3b trên `92b104e`:**
  - 1 Critical: dòng so sánh tràn khỏi ô.
  - I1–I8: % tính trên số đã làm tròn, câu chữ khi lỗ, mốc 0, tiền sát 1 tỷ, huy hiệu, aria.

**Bị dừng, phải chạy lại.** Mỗi lượt chỉ soát phần chênh lệch:

| # | Lượt | Diff | Ghi chú |
|---|---|---|---|
| 1 | VAN_DIJK soát lại backend vòng 2 | `f160922..3dd65ec -- backend/DvpDashboard.Api` | Thử mọi đường vòng để tài khoản chỉ có `admin:users` hoặc `admin:roles` lên được quyền hệ thống. Kiểm `AppSecurityStampValidator` (thay phần lõi của Identity) có mở lại C1 không |
| 2 | Soát lại FE 3a | `b79c509..ca426e9 -- frontend` | Danh sách route cho phép có làm mất `returnUrl` hợp lệ không; vòng lặp `BroadcastChannel`; trạng thái che màn khi `pagehide`; đếm ngược khoá |
| 3 | Soát lại FE 3b | `92b104e..4dcb2de -- frontend` | Gồm phần mới chưa ai soát: cầu lợi nhuận, bảng lương theo phòng (dòng Tổng), tô màu theo ngưỡng, nút kỳ trước và kỳ sau, liên kết sâu, nhãn phòng |
| 4 | Soát lần đầu FE 3c với backend thật | `030d1ab..7dd4177 -- frontend` | Thao tác nguy hiểm (khoá nhầm, mất admin cuối, lưu form cũ), `concurrencyStamp`, hàm xem trước quyền `visibility.ts`, chèn nội dung trong nhật ký |

**Giới hạn vòng sửa:** backend đã dùng hết 2 vòng sửa. Nếu lượt 1 còn lỗi chặn merge thì **dừng và hỏi user**, không tự sửa tiếp. Ba phần frontend mỗi phần còn 1 vòng.

## 5. Quyết định đã chốt
Toàn bộ luật nằm trong [contract.md](contract.md) v1.1. Danh sách thay đổi ở đầu file đó. Các điểm hay bị hỏi lại:
- **Giao diện:**
  - Huy hiệu "Đạt/Chưa đạt" luôn tính theo KH hoặc chỉ tiêu; chọn "So với: Cùng kỳ" không đổi huy hiệu.
  - "Cần chú ý" hiện 4 mục cộng "+N mục"; phần ẩn có mục nghiêm trọng thì nhãn ghi rõ.
- **Số:**
  - % và điểm % luôn tính từ số thô.
  - Tiền từ 999,95 triệu trở lên ghi theo "tỷ" (contract mục 11).
- **Bảo mật:**
  - Khoá tài khoản, đăng xuất, đặt lại mật khẩu có hiệu lực ngay ở request kế tiếp.
  - Thao tác lên tài khoản hay vai trò có quyền `admin:*` cần vai trò hệ thống.
  - `concurrencyStamp` bắt buộc khi sửa tài khoản và vai trò.
  - Rate limit theo người dùng 300 request/phút cho API số liệu.
- **Rủi ro đã chấp nhận:**
  - Admin hệ thống tự gán Ban Giám đốc cho mình (có nhật ký).
  - Người có `admin:users` gán được vai trò số liệu cho tài khoản thường; người có `admin:roles` sửa được quyền `tab:*`.
  - Khoá tạm có thể bị lợi dụng để chặn `admin`, nên cần ít nhất 2 tài khoản quản trị.
  - 409 giả khi người được sửa vừa đăng nhập.
  - Dòng chi phí "Nhân công" ở màn Tài chính là tổng toàn cảng.
- **Hoãn:**
  - P1-4 (ngưỡng dải tối ưu cho chiếm dụng; cần phòng Khai thác chốt, câu hỏi Q4).
  - P1-12, nhóm P2.
  - Bullet graph "% KH năm".
  - Cầu lợi nhuận theo từng khoản mục; cột so cùng kỳ theo phòng (cả hai cần backend).

## 6. Việc tiếp theo, theo thứ tự
1. Checkout nhánh, chạy theo mục 2, thử nhanh `bgd` và `admin`.
2. Chạy lại 4 lượt soát ở mục 4. Sửa lỗi chặn merge trong số vòng còn lại.
3. Chạy `scripts/e2e/e2e_accounts.py` lần đầu với đủ 6 tài khoản.
4. Cập nhật README, mục "Lưu ý trước khi dùng thật":
   - Các rủi ro đã chấp nhận ở mục 5.
   - Production đặt cookie Secure nên bắt buộc HTTPS; pipeline chưa có HttpsRedirection và HSTS.
   - Khoá Data Protection lưu không mã hoá: giới hạn quyền đọc thư mục `App_Data`, hoặc dùng `ProtectKeysWith*`.
   - Chạy sau reverse proxy phải bật ForwardedHeaders, nếu không rate limit theo IP thành một hạn mức chung cho mọi người.
   - `AccountLocks` và bộ gộp nhật ký nằm trong bộ nhớ tiến trình, nên chỉ đúng khi chạy 1 instance.
   - Máy chủ phục vụ frontend phải gửi `Cache-Control: no-store` cho `index.html`, để chặn tận gốc việc trình duyệt giữ trang khi bấm Back.
   - Nhật ký chưa có hạn lưu.
5. Cập nhật trạng thái các phase trong `plan.md`, rồi gộp `feature/auth-rbac-ux` vào `main`. **Push chỉ khi user bảo.**
6. Báo cáo cuối cho user, phải có:
   - nhắc nâng runtime lên bản 9.0.x mới nhất (máy dev đang chạy 9.0.9, dính CVE-2025-55315) và lên .NET 10 trước khi chạy thật;
   - đề xuất chạy `npm audit fix` (chưa được duyệt, chỉ đề xuất);
   - mục "Đề xuất cải thiện".

**Việc nhỏ còn treo**, theo báo cáo của người làm:
- **3b:** cột đầu bảng lương ghi cứng "Phòng/đội", vì `ReportDto` chưa có nhãn cho cột này. Nên giao 3a: nút đổi giao diện mới 36px; chưa bật `scrollPositionRestoration`, nên đổi tab trên điện thoại vẫn giữ vị trí cuộn cũ.
- **3a:**
  - `/khong-co-quyen` với tài khoản không có màn nào chỉ có nút, không có liên kết.
  - Caps Lock mới kiểm bằng sự kiện giả lập.
  - Chưa thử iOS Safari thật.
- **3c:**
  - Esc đóng dialog mà không cảnh báo thay đổi chưa lưu.
  - Ô ngày theo locale của trình duyệt.
  - Không gọi `GET /api/admin/permissions`.

## 7. Quy ước làm việc với user này
- **Trả lời:** tiếng Việt, ngắn gọn.
- **Commit:**
  - Conventional Commits, tiếng Anh hoặc tiếng Việt **có dấu**.
  - Ghi message bằng `git commit -F - <<'EOF'`.
  - **Không thêm trailer Co-Authored-By.**
- **Push:** chỉ khi user bảo. Không bao giờ đưa `Update BC QLTS.zip` lên. Không commit `App_Data/` (DB, khoá, `demo-accounts.txt`) và không để mật khẩu mặc định trong code.
- **Gói:** cài hay gỡ cần user duyệt. NuGet chỉ dùng danh sách đã duyệt trong `phase-02-backend.md`. Chưa được duyệt: `npm audit fix`, cài .NET 10 SDK, nâng runtime. User muốn xem app ổn trước rồi mới nâng; chỉ nhắc trong báo cáo cuối.
- **Gu giao diện:** cho Ban lãnh đạo, "tinh hoa, dễ sử dụng, trực quan; không màu mè, thông minh". Nghiên cứu và trải nghiệm UX trước khi làm. Mục 4 của báo cáo UX liệt kê những thứ không được làm.
- **Đội agent (mô hình SLP):**
  - CR7 điều phối và giữ contract.
  - MODRIC làm backend, NEYMAR làm frontend, KANTÉ viết test, VAN_DIJK soát độc lập, `culi-reviewer` làm review đối kháng.
  - Các agent type này chỉ có khi máy mới cũng có cấu hình `~/.claude` của user. Cấu hình đó không nằm trong repo. Thiếu thì dùng `general-purpose` và dán vai trò vào prompt.

## 8. Bài học kỹ thuật đáng giữ
- **Worktree của agent:** `isolation: "worktree"` có thể tạo worktree từ `origin/main`, không phải HEAD ở máy. Push trước khi spawn, hoặc bắt agent làm "Bước 0": kiểm `git log -1` rồi `git merge --ff-only <sha>`.
- **`node_modules` trong worktree:**
  - Worktree không có `node_modules`; tạo junction tới bản ở cây chính, không `npm install`.
  - Junction khác ổ đĩa thì build cần `ng build --preserve-symlinks`.
  - Khi dọn, chạy `cmd /c rmdir <junction>` **trước** `git worktree remove`.
- **Gộp các nhánh frontend:** hai nhánh cùng thêm một tên icon làm vỡ build vì trùng khoá. Dùng `scripts/dedupe_icons.py`.
- **Test API:**
  - JSON escape tiếng Việt thành `\uXXXX`; phải giải mã trước khi kiểm "không chứa tên phòng", nếu không test pass giả.
  - Kiểm phiên đã bị thu hồi thì phải gửi lại cookie đã sao chép ở mỗi request, vì cookie jar làm theo lệnh xoá của server.
  - Cấu hình cho test của minimal API truyền bằng `UseSetting`.
- **Frontend:**
  - Playwright bản sync: dùng `wait_for_timeout`, không dùng `time.sleep`, vì sleep chặn luôn route handler.
  - App zoneless: `afterNextRender` gọi trong effect có thể không bao giờ chạy; dùng `requestAnimationFrame` và thử lại vài khung hình.
- **Cache:** OutputCache làm lộ response giữa các user; đã bỏ hẳn, mọi `/api` trả `Cache-Control: no-store`.
