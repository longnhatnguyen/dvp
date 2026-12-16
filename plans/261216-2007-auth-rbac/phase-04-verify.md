# Phase 4: Tích hợp, e2e, review, tài liệu, push

Người làm: CR7.

## Các bước
1. **Merge:**
   - Merge nhánh của MODRIC, rồi nhánh của NEYMAR, vào `main`.
   - Có xung đột thì tự giải quyết, không ghi đè.
2. **Build và test:**
   - Build backend (Debug) rồi chạy `dotnet test`.
   - Build frontend.
3. **Khởi động lại:**
   - Restart backend :5051. Task này do CR7 tạo nên CR7 dừng được.
   - Frontend dev server tự build lại.
4. **E2E bằng Playwright, chạy với từng tài khoản demo.**
   - Mật khẩu đọc từ `App_Data/demo-accounts.txt`, không in ra màn hình.
   - Với mỗi tài khoản, kiểm:
     - Đăng nhập được.
     - Menu chỉ có những mục đúng quyền.
     - Mở được màn được phép; màn không được phép thì bị chặn.
     - Trưởng phòng chỉ thấy lương phòng mình.
   - Riêng `admin`, chạy kịch bản:
     1. Tạo tài khoản mới.
     2. Đăng nhập bằng mật khẩu tạm; bị bắt đổi mật khẩu; đổi xong vào được.
     3. Khoá tài khoản; phiên của tài khoản đó bị huỷ trong ≤ 1 phút.
     4. Nhật ký ghi đủ các thao tác trên.
5. **Ảnh chụp:** các màn chính ở 1440 và 375px, cả nền sáng lẫn nền tối.
6. **Review:**
   - VAN_DIJK review, kèm một lượt review đối kháng. Bắt buộc vì có đụng tới auth.
   - Phạm vi: diff của phase 2 và phase 3.
   - Còn Critical thì sửa, tối đa 2 vòng.
7. **README:**
   - Thêm hướng dẫn: danh sách tài khoản demo và cách lấy mật khẩu; cấu hình Production (`Seed__AdminPassword`, HTTPS, chung origin, reverse proxy và ForwardedHeaders).
   - Xoá dòng "Chưa có đăng nhập".
8. **Kết thúc:**
   - Cập nhật trạng thái trong `plan.md`.
   - Commit rồi push.
