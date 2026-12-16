"""Tự kiểm C1 và F2 trên bản gộp: tài khoản bị khoá không giữ được phiên. Xong thì mở khoá lại."""
import sys, time, requests
base, pw = sys.argv[1], open(sys.argv[2], encoding="utf-8").read().strip()
Q = {"periodType": "month", "year": 2026, "index": 11, "compare": "plan"}

def session(user):
    s = requests.Session()
    r = s.post(f"{base}/api/auth/login", json={"userName": user, "password": pw}); assert r.status_code == 200, (user, r.status_code, r.text[:200])
    s.get(f"{base}/api/auth/me")
    s.headers["X-XSRF-TOKEN"] = s.cookies.get("XSRF-TOKEN")
    return s

for i in range(20):
    try:
        if requests.get(f"{base}/api/meta", timeout=2).status_code == 401: break
    except Exception: time.sleep(1)
admin, victim = session("admin"), session("tp.taichinh")
uid = next(u["id"] for u in admin.get(f"{base}/api/admin/users").json() if u["userName"] == "tp.taichinh")
print("trước khi khoá, finance:", victim.get(f"{base}/api/dashboard/finance", params=Q).status_code)
print("admin khoá:", admin.post(f"{base}/api/admin/users/{uid}/disable").status_code)
r = victim.post(f"{base}/api/auth/change-password", json={"currentPassword": pw, "newPassword": pw + "x9"})
print("người bị khoá đổi mật khẩu:", r.status_code, r.json().get("code") if r.headers.get("content-type", "").startswith("application/problem") else "")
print("người bị khoá gọi finance ngay sau đó:", victim.get(f"{base}/api/dashboard/finance", params=Q).status_code)
print("admin mở khoá lại:", admin.post(f"{base}/api/admin/users/{uid}/enable").status_code)
again = session("tp.taichinh")
print("đăng nhập lại bằng mật khẩu cũ, finance:", again.get(f"{base}/api/dashboard/finance", params=Q).status_code)
print("users có concurrencyStamp:", "concurrencyStamp" in admin.get(f"{base}/api/admin/users").json()[0])
