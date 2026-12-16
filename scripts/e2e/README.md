# Script kiểm tra end-to-end

Các script này chạy trên app thật đang chạy, không dùng dữ liệu giả.

**Cần có**
- Python, gói `playwright` (`pip install playwright`) và `requests`.
- Chrome đã cài sẵn trên máy.
- Một file văn bản chứa mật khẩu demo, ví dụ `pw.txt`. Lấy mật khẩu từ `backend/DvpDashboard.Api/App_Data/demo-accounts.txt`, hoặc dùng giá trị `Seed__DemoPassword` bạn đã đặt khi chạy API.

| Script | Kiểm gì | Cách chạy |
|---|---|---|
| `check_c1.py` | Admin khoá một tài khoản; người đó đổi mật khẩu bằng phiên cũ phải nhận 401 `disabled` và mất phiên. Chạy xong script mở khoá lại. | `python check_c1.py http://localhost:5051 pw.txt` |
| `check_n1.py` | Tài khoản chỉ có `admin:users` không được đặt lại mật khẩu của admin, cũng không được tự gán vai trò hệ thống. Script tạo một vai trò và một tài khoản thử, xong thì khoá tài khoản thử. | `python check_n1.py http://localhost:5051 pw.txt` |
| `redirect_check.py` | `returnUrl` độc hại sau khi đăng nhập không đưa người dùng ra trang ngoài; `returnUrl` hợp lệ vẫn giữ được bộ lọc. | `python redirect_check.py http://localhost:4200 <mật khẩu>` |
| `tour.py` | Đăng nhập một tài khoản, đi qua các trang, chụp ảnh và đếm lỗi console. | `python tour.py http://localhost:4200 <mật khẩu> <thư mục ảnh> bgd tong-quan tai-chinh` |
| `e2e_accounts.py` | Lần lượt đủ 6 tài khoản demo: menu, các màn được và không được vào, có lộ tên phòng khác không. **Chưa chạy lần nào.** | `python e2e_accounts.py http://localhost:4200 <mật khẩu> <thư mục ảnh>` |

`../dedupe_icons.py` xoá các icon một dòng bị khai báo trùng tên trong `frontend/src/app/shared/icon.ts`. Dùng khi gộp hai nhánh frontend cùng thêm một icon.
