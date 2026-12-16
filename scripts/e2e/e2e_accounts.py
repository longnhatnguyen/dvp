"""E2E theo từng tài khoản demo (contract mục 9), chạy trên bản đã gộp.

Dùng: python e2e_accounts.py <base_url> <mật khẩu demo> <thư mục ảnh>
In ra bảng: tài khoản -> trang đầu, menu thấy được, tab nào vào được, có lộ tên phòng khác không.
"""
import pathlib, sys
from playwright.sync_api import sync_playwright

BASE, PASSWORD, OUT = sys.argv[1].rstrip("/"), sys.argv[2], pathlib.Path(sys.argv[3])
OUT.mkdir(parents=True, exist_ok=True)

TABS = {"overview": "/tong-quan", "throughput": "/san-luong", "operations": "/khai-thac",
        "workforce": "/nhan-su", "finance": "/tai-chinh"}
ADMIN = {"users": "/quan-tri/tai-khoan", "roles": "/quan-tri/vai-tro", "audit": "/quan-tri/nhat-ky"}
DEPTS = {"KTCT": "Khai thác cầu tàu", "KTB": "Khai thác bãi", "CG": "Cơ giới", "TVCT": "Thương vụ – Chứng từ",
         "KTVT": "Kỹ thuật – Vật tư", "ANC": "An ninh – Cổng", "TCKT": "Tài chính – Kế toán", "HCNS": "Hành chính – Nhân sự"}

# Kỳ vọng theo contract mục 9: (tab được xem, khu quản trị được vào, phòng của phạm vi "own" hoặc None)
EXPECT = {
    "admin": ([], ["users", "roles", "audit"], None),
    "bgd": (["overview", "throughput", "operations", "workforce", "finance"], [], None),
    "tp.khaithac": (["overview", "throughput", "operations", "workforce"], [], "KTCT"),
    "tp.kythuat": (["overview", "operations", "workforce"], [], "KTVT"),
    "tp.taichinh": (["overview", "finance", "workforce"], [], "TCKT"),
    "nhansu": (["overview", "workforce"], [], None),
}

def path_of(page):
    return page.url.replace(BASE, "").split("?")[0]

def login(page, user):
    page.goto(f"{BASE}/dang-nhap", wait_until="networkidle")
    page.get_by_label("Tên đăng nhập").fill(user)
    page.locator("input[autocomplete='current-password']").fill(PASSWORD)
    page.get_by_role("button", name="Đăng nhập").click()
    page.wait_for_url(lambda u: "/dang-nhap" not in u, timeout=15000)
    page.wait_for_load_state("networkidle")

def allowed(page, path):
    page.goto(f"{BASE}{path}", wait_until="networkidle")
    page.wait_for_timeout(400)
    return path_of(page) == path

failures = []
with sync_playwright() as p:
    browser = p.chromium.launch(channel="chrome", headless=True)
    for user, (tabs, admin, own) in EXPECT.items():
        ctx = browser.new_context(viewport={"width": 1440, "height": 900})
        page = ctx.new_page()
        try:
            login(page, user)
        except Exception as e:  # noqa: BLE001
            failures.append(f"{user}: không đăng nhập được ({type(e).__name__})")
            page.screenshot(path=str(OUT / f"{user}-login-fail.png")); ctx.close(); continue
        home = path_of(page)
        nav = [t.strip() for t in page.locator("nav a").all_inner_texts()]
        page.screenshot(path=str(OUT / f"{user}-home.png"))
        got_tabs = [t for t, path in TABS.items() if allowed(page, path)]
        got_admin = [a for a, path in ADMIN.items() if allowed(page, path)]
        leak = []
        if "workforce" in tabs:
            page.goto(f"{BASE}/nhan-su", wait_until="networkidle"); page.wait_for_timeout(800)
            body = page.locator("main").inner_text()
            page.screenshot(path=str(OUT / f"{user}-workforce.png"), full_page=True)
            if own:
                leak = [name for code, name in DEPTS.items() if code != own and name in body]
            elif not all(name in body for name in DEPTS.values()):
                failures.append(f"{user}: màn Nhân sự không đủ 8 phòng")
        print(f"{user:12} home={home:22} nav={nav}\n{'':12} tabs={got_tabs} admin={got_admin} lộ phòng khác={leak}")
        if got_tabs != tabs: failures.append(f"{user}: tab vào được {got_tabs}, kỳ vọng {tabs}")
        if got_admin != admin: failures.append(f"{user}: quản trị vào được {got_admin}, kỳ vọng {admin}")
        if leak: failures.append(f"{user}: lộ tên phòng khác {leak}")
        ctx.close()
    browser.close()

print("\nKẾT QUẢ:", "ĐẠT" if not failures else f"{len(failures)} lỗi")
for f in failures: print("  -", f)
sys.exit(1 if failures else 0)
