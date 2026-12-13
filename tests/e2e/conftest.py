"""
RingFeed tarayıcı (uçtan uca) testleri için ortak ayarlar.

Testler çalışan bir API'ye ve sitenin statik dosyalarına bağlanır:
  E2E_API_URL         API adresi                (varsayılan: http://localhost:5292/api)
  E2E_WEB_URL         Sitenin adresi            (varsayılan: http://127.0.0.1:5500)
  E2E_ADMIN_PASSWORD  admin kullanıcısının şifresi (zorunlu)
  E2E_LOCAL_ASSETS    (isteğe bağlı) internetsiz ortamda CDN dosyalarını yerelden vermek için
                      JSON: {"adresin bir parçası": "/yerel/dosya/yolu", ...}
"""
import json
import os
from datetime import datetime, timedelta, timezone
from pathlib import Path
from urllib import request as urlrequest
from urllib.error import HTTPError

import pytest

API_URL = os.environ.get("E2E_API_URL", "http://localhost:5292/api").rstrip("/")
WEB_URL = os.environ.get("E2E_WEB_URL", "http://127.0.0.1:5500").rstrip("/")
ADMIN_PASSWORD = os.environ.get("E2E_ADMIN_PASSWORD")
AXE_URL = "https://cdnjs.cloudflare.com/ajax/libs/axe-core/4.10.2/axe.min.js"
LOCAL_ASSETS = json.loads(os.environ.get("E2E_LOCAL_ASSETS", "{}"))


def api(method, path, body=None, token=None):
    """API'ye doğrudan istek (test verisini hazırlamak / temizlemek için)."""
    data = json.dumps(body).encode() if body is not None else None
    req = urlrequest.Request(f"{API_URL}{path}", data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", f"Bearer {token}")
    try:
        with urlrequest.urlopen(req, timeout=15) as res:
            text = res.read().decode()
            return json.loads(text) if text else None
    except HTTPError as e:
        raise AssertionError(f"{method} {path} -> HTTP {e.code}: {e.read().decode()[:300]}") from e


@pytest.fixture(scope="session")
def admin_token():
    if not ADMIN_PASSWORD:
        pytest.exit("E2E_ADMIN_PASSWORD ortam değişkeni tanımlı değil.", returncode=2)
    # Login uç noktasında dakikada 5 deneme sınırı var: token bütün oturum boyunca tekrar kullanılır
    return api("POST", "/auth/login", {"username": "admin", "password": ADMIN_PASSWORD})["accessToken"]


@pytest.fixture(scope="session", autouse=True)
def test_data(admin_token):
    """Her test oturumunda: XSS denemesi içeren bir haber ve yarına bir etkinlik ekler, sonda siler."""
    news = api("POST", "/data/news", {
        "companyId": 2,
        "headline": "<img src=x onerror=alert(1)> E2E XSS denemesi",
        "category": "<b>Test</b>",
        "date": "27 Kas 2026",
        "content": "<script>alert(2)</script> E2E içerik",
    }, admin_token)
    starts = (datetime.now(timezone.utc) + timedelta(hours=20)).isoformat()
    event = api("POST", "/data/event", {"name": "E2E Test Şovu", "startsAt": starts}, admin_token)
    yield {"news_id": news["id"], "event_name": "E2E Test Şovu"}
    api("DELETE", f"/data/news/{news['id']}", token=admin_token)
    api("DELETE", f"/data/event/{event['id']}", token=admin_token)


def _route_assets(context):
    """config.js'i test API'sine yönlendirir; istenirse CDN dosyalarını yerelden verir."""
    config = f"window.RINGFEED_CONFIG = {{ API_BASE: '{API_URL}' }};"

    def handle(route):
        url = route.request.url
        if url.endswith("/config.js"):
            return route.fulfill(body=config, content_type="application/javascript")
        for part, path in LOCAL_ASSETS.items():
            if part in url:
                target = Path(path)
                if target.is_dir():   # klasör verildiyse adresin devamını oradan bul
                    target = target / url.split(part, 1)[1].split("?")[0]
                return route.fulfill(path=str(target))
        return route.continue_()

    context.route("**/*", handle)


@pytest.fixture
def make_page(browser):
    """İstenen ekran boyutunda, isteğe bağlı açık temada yeni bir sayfa açar."""
    contexts = []

    def _make(width=1366, height=900, mobile=False, light=False, admin_token=None):
        ctx = browser.new_context(viewport={"width": width, "height": height},
                                  is_mobile=mobile, has_touch=mobile)
        _route_assets(ctx)
        if light:
            ctx.add_init_script("localStorage.setItem('ringfeed-theme', 'light')")
        if admin_token:
            ctx.add_init_script(f"sessionStorage.setItem('ringfeed_token', {json.dumps(admin_token)})")
        page = ctx.new_page()
        page.js_errors = []
        page.on("pageerror", lambda e: page.js_errors.append(str(e)))
        page.dialogs = []
        page.on("dialog", lambda d: (page.dialogs.append(d.message), d.dismiss()))
        contexts.append(ctx)
        return page

    yield _make
    for ctx in contexts:
        ctx.close()


@pytest.fixture
def page(make_page):
    return make_page()


def open_site(page, hash_=""):
    page.goto(f"{WEB_URL}/index.html{hash_}")
    # Veri yüklenince aktif sayfadaki gri iskelet kartlar kaybolur
    page.wait_for_function(
        "() => document.querySelector('.page-section.active-section') && "
        "!document.querySelector('.page-section.active-section .skeleton')", timeout=15000)
    page.wait_for_timeout(300)


def run_axe(page):
    page.add_script_tag(url=AXE_URL)
    return page.evaluate("""async () => (await axe.run()).violations.map(v =>
        `${v.id} (${v.nodes.length}): ${v.nodes.slice(0, 2).map(n => n.target.join(' ')).join(' | ')}`)""")


def horizontal_overflow(page):
    return page.evaluate("document.documentElement.scrollWidth - document.documentElement.clientWidth")
