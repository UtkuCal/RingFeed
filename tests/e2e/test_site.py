"""Herkese açık site: ana sayfa, güvenlik, gezinme, arama, tema, mobil, hata durumları."""
from playwright.sync_api import expect

from conftest import WEB_URL, horizontal_overflow, open_site


# ---------------- Ana sayfa ----------------

def test_ana_sayfa_bolumleri_dolu(page, test_data):
    open_site(page)
    assert page.locator("#home-lead .lead-card").count() == 1
    assert page.locator("#home-breaking a").count() >= 3
    assert page.locator("#home-news .mini-card").count() == 4
    assert page.locator(".podium-spot").count() == 3
    assert page.locator("#home-champions .champ-tile").count() >= 1
    assert page.locator("#countdown-container").is_visible()
    assert page.text_content("#event-name") == test_data["event_name"]
    assert not page.js_errors


def test_ana_sayfa_sirket_filtresi(page):
    open_site(page)
    page.click('#home-filters [data-home-filter="2"]')          # AEW
    metas = page.locator("#home-news .meta").all_inner_texts()
    assert metas and all(m.upper().startswith("AEW") for m in metas)
    assert page.get_attribute('#home-filters [data-home-filter="2"]', "aria-pressed") == "true"


def test_podyum_kategori_degistirir(page):
    open_site(page)
    men = page.inner_text(".podium-1 .podium-name")
    page.click('[data-rank-cat="women"]')
    assert page.inner_text(".podium-1 .podium-name") != men
    assert page.get_attribute('[data-rank-cat="women"]', "aria-pressed") == "true"


# ---------------- Güvenlik (XSS) ----------------

def test_xss_metin_olarak_gosterilir(page, test_data):
    open_site(page)
    lead = page.inner_text("#home-lead")
    assert "<img" in lead and "E2E XSS denemesi" in lead      # etiket metin olarak görünür
    assert page.locator("#home-lead img").count() == 0          # HTML olarak oluşmaz
    page.goto(f"{WEB_URL}/index.html#/haber/{test_data['news_id']}")
    page.wait_for_selector("#news-modal .modal-title")
    assert "<script>alert(2)</script>" in page.inner_text("#modal-body")
    assert not page.dialogs, f"alert() çalıştı: {page.dialogs}"


# ---------------- Gezinme (adres çubuğu) ----------------

def test_menu_adres_ve_geri_tusu(page):
    open_site(page)
    page.click('.main-nav .nav-link[data-target="news"]')
    assert page.url.endswith("#/haberler")
    expect(page).to_have_title("RingFeed | Haberler")   # başlığı route() hashchange sonrası değiştirir: bekle
    page.click('.main-nav .nav-link[data-target="rankings"]')
    page.go_back()
    page.wait_for_function("document.getElementById('news').classList.contains('active-section')")


def test_haber_modali_filtre_korunur_odak_doner(page):
    open_site(page, "#/haberler")
    page.click('#news-filters .filter-btn[data-id="2"]')
    card = page.locator("#news-list .news-card").first
    news_id = card.get_attribute("data-id")
    card.click()
    assert page.url.endswith(f"#/haber/{news_id}")
    page.wait_for_function("document.activeElement.classList.contains('modal-content')")   # odak modala geçer
    for _ in range(6):                                      # odak modalın dışına çıkmaz
        page.keyboard.press("Tab")
    assert page.evaluate("!!document.activeElement.closest('#news-modal')")
    page.keyboard.press("Escape")
    page.wait_for_function("getComputedStyle(document.getElementById('news-modal')).display === 'none'")
    assert "active-filter" in page.get_attribute('#news-filters .filter-btn[data-id="2"]', "class")
    assert page.evaluate("document.activeElement.classList.contains('news-card')")


def test_dogrudan_link_ve_kapatinca_siteden_cikmaz(page):
    open_site(page, "#/blog/1")
    page.wait_for_selector("#news-modal .modal-title")
    assert "active-section" in page.get_attribute("#blogs", "class")
    page.click("#news-modal .close-modal")
    page.wait_for_function("location.hash === '#/blog'")
    assert not page.locator("#news-modal").is_visible()


def test_olmayan_kayit_listeye_yonlenir(page):
    open_site(page, "#/haber/99999999")
    page.wait_for_timeout(500)
    assert page.url.endswith("#/haberler")
    assert not page.locator("#news-modal").is_visible()


# ---------------- Arama ----------------

def test_turkce_arama_ve_sonuc_yok_mesaji(page):
    open_site(page, "#/haberler")
    # Küçük harfle "için" yazınca "İçin" ile başlayan başlık bulunmalı (Türkçe İ/i kuralı)
    page.fill("#news-search", "için onur gecesi")
    page.wait_for_timeout(500)
    assert "İçin Onur Gecesi" in page.inner_text("#news-list")
    page.fill("#news-search", "qqqzzzxxx")
    page.wait_for_timeout(500)
    assert "Sonuç bulunamadı" in page.inner_text("#news-list")
    page.fill("#news-search", "")
    page.wait_for_timeout(500)
    assert page.locator(".featured-card").count() == 1


# ---------------- Tema ----------------

def test_tema_degisir_ve_hatirlanir(page):
    open_site(page)
    assert page.get_attribute("#theme-toggle", "aria-label") == "Açık temaya geç"
    page.click("#theme-toggle")
    assert page.evaluate("document.documentElement.dataset.theme") == "light"
    # renk geçişi animasyonlu: bitmesini bekle
    page.wait_for_function("getComputedStyle(document.body).backgroundColor === 'rgb(255, 255, 255)'")
    page.reload()
    page.wait_for_timeout(500)
    assert page.evaluate("document.documentElement.dataset.theme") == "light"
    page.click("#theme-toggle")
    assert page.evaluate("document.documentElement.dataset.theme") is None


# ---------------- Mobil ----------------

def test_mobil_menu_ve_tasma_yok(make_page):
    page = make_page(390, 844, mobile=True)
    open_site(page)
    assert horizontal_overflow(page) == 0
    assert page.locator("#menu-toggle").is_visible()
    for target in ["blogs", "rankings", "companies", "news"]:
        page.tap("#menu-toggle")
        page.wait_for_timeout(350)
        page.tap(f'.main-nav .nav-link[data-target="{target}"]')
        page.wait_for_timeout(350)
        assert "active-section" in page.get_attribute(f"#{target}", "class")
        assert "open" not in (page.get_attribute("#main-nav", "class") or "")
        assert horizontal_overflow(page) == 0


def test_mobil_modal_ekrana_sigar(make_page):
    page = make_page(390, 844, mobile=True)
    open_site(page, "#/sirket/1")
    page.wait_for_selector("#company-modal .modal-title")
    inside = page.evaluate("""() => ['#company-modal .modal-content', '#company-modal .close-modal'].every(s => {
        const r = document.querySelector(s).getBoundingClientRect();
        return r.left >= 0 && r.right <= innerWidth + 0.5 && r.top >= 0; })""")
    assert inside


# ---------------- Hata durumu ----------------

def test_api_kapaliyken_hata_ve_tekrar_dene(make_page):
    page = make_page()
    state = {"down": True}
    page.context.route("**/api/data", lambda r: r.abort() if state["down"] else r.continue_())
    page.goto(f"{WEB_URL}/index.html#/sirketler")
    page.wait_for_selector("#company-cards .state-box")
    assert "Veriler yüklenemedi" in page.inner_text("#company-cards")
    page.click('.main-nav .nav-link[data-target="news"]')
    assert "Veriler yüklenemedi" in page.inner_text("#news-list")
    state["down"] = False
    page.click("#news-list .retry-btn")
    page.wait_for_selector("#news-list .news-card")
