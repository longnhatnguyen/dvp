"""Tự kiểm N1 trên bản gộp: tài khoản chỉ có admin:users không chạm được admin. Dọn dữ liệu thử sau khi xong."""
import sys, time, secrets, requests
base, pw = sys.argv[1], open(sys.argv[2], encoding="utf-8").read().strip()

def session(user, password):
    s = requests.Session()
    r = s.post(f"{base}/api/auth/login", json={"userName": user, "password": password})
    assert r.status_code == 200, (user, r.status_code, r.text[:200])
    s.get(f"{base}/api/auth/me"); s.headers["X-XSRF-TOKEN"] = s.cookies.get("XSRF-TOKEN")
    return s

for _ in range(30):
    try:
        if requests.get(f"{base}/api/meta", timeout=2).status_code == 401: break
    except Exception: time.sleep(1)
admin = session("admin", pw)
roles = admin.get(f"{base}/api/admin/roles").json()
tag = secrets.token_hex(3)
role = admin.post(f"{base}/api/admin/roles", json={"name": f"Hỗ trợ TK {tag}", "description": "thử N1", "permissions": ["admin:users"]}).json()
created = admin.post(f"{base}/api/admin/users", json={"userName": f"helpdesk.{tag}", "fullName": "Thử N1", "departmentCode": None, "roleIds": [role["id"]]}).json()
temp, hid = created["temporaryPassword"], created["user"]["id"]
h = session(f"helpdesk.{tag}", temp)
newpw = "Hd" + secrets.token_hex(5) + "9!"
h.post(f"{base}/api/auth/change-password", json={"currentPassword": temp, "newPassword": newpw})
h = session(f"helpdesk.{tag}", newpw)
users = h.get(f"{base}/api/admin/users").json()
admin_id = next(u["id"] for u in users if u["userName"] == "admin")
sys_role = next(r for r in roles if r["system"])
r1 = h.post(f"{base}/api/admin/users/{admin_id}/reset-password")
print("helpdesk đặt lại mật khẩu admin:", r1.status_code, "| có mật khẩu tạm trong response:", "temporaryPassword" in r1.text)
me = next(u for u in h.get(f"{base}/api/admin/users").json() if u["id"] == hid)
r2 = h.put(f"{base}/api/admin/users/{hid}", json={"fullName": me["fullName"], "departmentCode": None, "roleIds": [role["id"], sys_role["id"]], "concurrencyStamp": me["concurrencyStamp"]})
print("helpdesk tự gán vai trò hệ thống:", r2.status_code)
print("admin vẫn đăng nhập bằng mật khẩu cũ:", session("admin", pw).get(f"{base}/api/admin/users").status_code)
kt = next(u for u in users if u["userName"] == "tp.kythuat")
print("helpdesk khoá tp.kythuat (tài khoản thường):", h.post(f"{base}/api/admin/users/{kt['id']}/disable").status_code,
      "| mở lại:", h.post(f"{base}/api/admin/users/{kt['id']}/enable").status_code)
print("dọn: khoá tài khoản thử", admin.post(f"{base}/api/admin/users/{hid}/disable").status_code)
