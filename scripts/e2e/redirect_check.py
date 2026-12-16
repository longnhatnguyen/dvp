import sys
from playwright.sync_api import sync_playwright
base, pw = sys.argv[1], sys.argv[2]
cases = ["%2F.%2F%2Fevil.test%2Fdang-nhap", "%2F%252e%2F%2Fevil.test%2F", "%2Ftong-quan%2F..%2F%2Fevil.test%2Fx%3Fa%3D1", "%2F%2Fevil.test", "%2Ftai-chinh%3Fperiod%3Dquarter%26year%3D2026%26index%3D4"]
with sync_playwright() as p:
    b = p.chromium.launch(channel="chrome", headless=True)
    for c in cases:
        ctx = b.new_context(); page = ctx.new_page(); outside = []
        page.on("request", lambda r: outside.append(r.url) if not r.url.startswith(base) else None)
        page.goto(f"{base}/dang-nhap?returnUrl={c}", wait_until="networkidle")
        page.get_by_label("Tên đăng nhập").fill("bgd")
        page.locator("input[autocomplete='current-password']").fill(pw)
        page.get_by_role("button", name="Đăng nhập").click()
        page.wait_for_timeout(3500)
        print(f"{c[:44]:46} -> {page.url.replace(base, '')[:60]:60} request ra ngoài: {len(outside)}")
        ctx.close()
    b.close()
