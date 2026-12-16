import sys, pathlib
from playwright.sync_api import sync_playwright
base, pw, out, user = sys.argv[1], sys.argv[2], pathlib.Path(sys.argv[3]), sys.argv[4]
pages = sys.argv[5:]
out.mkdir(parents=True, exist_ok=True)
with sync_playwright() as p:
    b = p.chromium.launch(channel="chrome", headless=True)
    page = b.new_context(viewport={"width": 1536, "height": 730}).new_page()
    errs = []
    page.on("console", lambda m: errs.append(m.text) if m.type == "error" else None)
    page.on("pageerror", lambda e: errs.append("PAGEERROR " + str(e)))
    page.goto(base + "/dang-nhap", wait_until="networkidle")
    page.get_by_label("Tên đăng nhập").fill(user)
    page.locator("input[autocomplete='current-password']").fill(pw)
    page.get_by_role("button", name="Đăng nhập").click()
    page.wait_for_url(lambda u: "/dang-nhap" not in u, timeout=15000)
    errs.clear()
    for path in pages:
        page.goto(base + "/" + path, wait_until="networkidle"); page.wait_for_timeout(1500)
        name = path.replace("/", "-")
        page.screenshot(path=str(out / f"{user}-{name}.png"), full_page=True)
        print(f"{path}: url={page.url.replace(base,'')} h1={page.locator('h1').first.inner_text() if page.locator('h1').count() else '-'} "
              f"tiles={page.locator('.tile__number').count()} cards={page.locator('.card').count()}")
    print("lỗi console sau đăng nhập:", len(errs)); [print("  ", e[:200]) for e in errs[:5]]
    b.close()
