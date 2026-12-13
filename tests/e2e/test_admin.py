"""Yönetim paneli: giriş, oturum, ekleme / düzenleme / silme, doğrulama mesajları."""
import base64
import re
import time
from urllib import request as urlrequest
from urllib.error import HTTPError

from conftest import API_URL, WEB_URL, api, open_site


def open_admin(page):
    page.goto(f"{WEB_URL}/admin.html")
    page.wait_for_selector("#login-view:visible, #admin-view:visible")


def test_once_giris_ekrani_sonra_panel(make_page):
    page = make_page()
    open_admin(page)
    assert page.locator("#login-view").is_visible()
    page.fill("#login-username", "admin")
    page.fill("#login-password", "kesinlikle-yanlis-sifre")
    page.click("#loginForm button")
    page.wait_for_function("document.getElementById('login-status').innerText.includes('hatalı')")


def test_gecersiz_token_giris_ekranina_doner(make_page):
    page = make_page(admin_token="bozuk-token")
    open_admin(page)
    assert page.locator("#login-view").is_visible()


def test_haber_ekle_duzenle_sil(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")
    assert page.locator("#add-news-company-id option").count() > 1

    page.select_option("#add-news-company-id", index=1)
    page.fill("#add-news-headline", "E2E panel haberi")
    page.fill("#add-news-category", "Duyuru")
    page.fill("#add-news-date", "27 Kas 2026")
    page.fill("#add-news-content", "Panelden eklendi")
    page.click("#newsForm button[type=submit]")
    page.wait_for_function("document.querySelector('#admin-news-list li')?.innerText.includes('E2E panel haberi')")

    page.locator("#admin-news-list li").first.locator(".btn-edit").click()
    page.fill("#edit-news-headline", "E2E panel haberi (düzenlendi)")
    page.click("#edit-news-section .btn-primary")
    page.wait_for_function("document.querySelector('#admin-news-list li')?.innerText.includes('(düzenlendi)')")

    page.locator("#admin-news-list li").first.locator(".btn-delete").click()
    page.click(".swal2-confirm")
    page.wait_for_function("!document.getElementById('admin-news-list').innerText.includes('E2E panel haberi')")


def test_dogrulama_hatasi_turkce_gosterilir(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")
    page.select_option("#add-news-company-id", index=1)
    for field in ["#add-news-headline", "#add-news-category", "#add-news-date", "#add-news-content"]:
        page.fill(field, "x")
    page.evaluate("document.getElementById('add-news-image').type = 'text'")   # tarayıcı kontrolünü atla
    page.fill("#add-news-image", "javascript:alert(1)")
    page.click("#newsForm button[type=submit]")
    page.wait_for_selector(".swal2-html-container")
    assert "http" in page.inner_text(".swal2-html-container")


# ---------------- Şirket / şampiyonluk / kadro ----------------

def open_section(page, slug):
    """Paneli açar ve soldaki menüden bölüme geçer (her bölüm ayrı görünür)."""
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")
    page.click(f'.admin-nav a[href="#{slug}"]')
    page.wait_for_selector(f'.admin-section[data-slug="{slug}"]:visible')


def open_company_manager(page):
    open_section(page, "sirketler")
    page.wait_for_selector("#admin-champion-list li")


def test_sampiyon_sahibi_degisir_ve_sitede_gorunur(make_page, admin_token):
    company = api("GET", "/data")["companies"][0]
    champion = company["champions"][0]
    page = make_page(admin_token=admin_token)
    open_company_manager(page)
    assert page.input_value("#company-picker") == str(company["id"])
    assert page.input_value("#company-name") == company["name"]

    try:
        page.locator("#admin-champion-list li").first.locator(".btn-edit").click()
        page.fill("#swal-champion-holder", "E2E Şampiyon")
        page.click(".swal2-confirm")
        page.wait_for_function("document.getElementById('admin-champion-list').innerText.includes('E2E Şampiyon')")

        site = make_page()
        site.goto(f"{WEB_URL}/index.html#/sirket/{company['id']}")
        site.wait_for_selector("#company-modal .champion-card")
        assert "E2E Şampiyon" in site.inner_text("#company-modal")
    finally:   # diğer testler seed verisini beklediği için eski hâline döndür
        api("PUT", f"/data/champion/{champion['id']}",
            {"companyId": company["id"], "title": champion["title"], "holder": champion["holder"]}, admin_token)


def test_kadroya_toplu_ekle_ve_cikar(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_company_manager(page)
    before = page.locator("#admin-roster-list .roster-chip").count()

    page.fill("#add-roster-names", "E2E Bir, E2E İki")
    page.click("#rosterForm button[type=submit]")
    page.wait_for_function(f"document.querySelectorAll('#admin-roster-list .roster-chip').length === {before + 2}")
    assert f"({before + 2})" in page.inner_text("#roster-count")

    for name in ["E2E Bir", "E2E İki"]:
        page.click(f'#admin-roster-list .chip-remove[aria-label="{name}: kadrodan çıkar"]')
        page.click(".swal2-confirm")
        page.wait_for_function(f"!document.getElementById('admin-roster-list').innerText.includes('{name}')")
    assert page.locator("#admin-roster-list .roster-chip").count() == before


def test_bagli_haberi_olan_sirket_silinemez(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_company_manager(page)
    page.click("#company-delete-btn")
    page.click(".swal2-confirm")
    page.wait_for_function("document.querySelector('.swal2-html-container')?.innerText.includes('haber')")
    assert page.input_value("#company-name") != ""          # şirket yerinde duruyor


# ---------------- Haber görseli ----------------

# 1x1 piksel geçerli PNG (tarayıcıdaki küçültme / yeniden kodlama adımından da geçer)
PNG_1X1 = base64.b64decode(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==")


def find_news(headline):
    return next((n for n in api("GET", "/data")["news"] if n["headline"] == headline), None)


def test_haber_gorseli_yukle_sitede_goster_sonra_kaldir(make_page, admin_token, tmp_path):
    image_file = tmp_path / "foto.png"
    image_file.write_bytes(PNG_1X1)
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")

    # 1) Yükle: alan sunucunun döndürdüğü göreli yolla dolar, önizleme görünür
    page.set_input_files("#add-news-file", str(image_file))
    page.wait_for_selector("#add-news-preview:not([hidden])")
    path = page.input_value("#add-news-image")
    assert re.fullmatch(r"/uploads/news/[a-f0-9]{32}\.(png|jpg)", path)
    assert "yüklendi" in page.inner_text("#add-news-upload-status")

    # 2) Haberi kaydet: form sıfırlanınca önizleme de temizlenir
    page.select_option("#add-news-company-id", index=1)
    page.fill("#add-news-headline", "E2E görselli haber")
    page.fill("#add-news-category", "Test")
    page.fill("#add-news-date", "14 Ara 2026")
    page.fill("#add-news-content", "Görsel yükleme testi")
    page.click("#newsForm button[type=submit]")
    page.wait_for_function("document.querySelector('#admin-news-list li')?.innerText.includes('E2E görselli haber')")
    assert page.locator("#add-news-preview").is_hidden()

    news = find_news("E2E görselli haber")
    try:
        assert news["image"] == path

        # 3) Sitede: en yeni haber manşette görselli, detayda da görsel var
        site = make_page()
        open_site(site)
        lead = site.locator(".lead-card")
        assert "has-image" in lead.get_attribute("class")
        assert path in (lead.get_attribute("style") or "")
        site.goto(f"{WEB_URL}/index.html#/haber/{news['id']}")
        site.wait_for_selector(".modal-image")
        assert site.get_attribute(".modal-image", "src").endswith(path)

        # 4) Panelden görseli kaldırıp kaydet: kayıt temizlenir, dosya sunucudan silinir
        page.locator("#admin-news-list li").first.locator(".btn-edit").click()
        page.wait_for_selector("#edit-news-preview:not([hidden])")
        page.click('[data-clear-target="edit"]')
        assert page.locator("#edit-news-preview").is_hidden()
        page.click("#edit-news-section .btn-primary")
        deadline = time.time() + 10
        while find_news("E2E görselli haber")["image"] is not None and time.time() < deadline:
            time.sleep(0.2)
        assert find_news("E2E görselli haber")["image"] is None

        image_url = API_URL[: -len("/api")] + path
        try:
            urlrequest.urlopen(image_url, timeout=10)
            raise AssertionError("Görsel dosyası silinmemiş")
        except HTTPError as e:
            assert e.code == 404
    finally:
        api("DELETE", f"/data/news/{news['id']}", token=admin_token)


# ---------------- Yeni panel düzeni: gezinme, tema, arama, sayfalama ----------------

def test_menu_ile_bolum_gecisi_ve_adres(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")
    # Varsayılan bölüm: haberler; diğerleri gizli
    assert page.locator("#news-section").is_visible()
    assert page.locator("#company-section").is_hidden()

    page.click('.admin-nav a[href="#sirketler"]')
    page.wait_for_selector("#company-section:visible")
    assert page.url.endswith("#sirketler")
    assert page.locator("#news-section").is_hidden()
    assert page.get_attribute('.admin-nav a[href="#sirketler"]', "aria-current") == "page"

    page.reload()   # yenileyince aynı bölümde kalınır
    page.wait_for_selector("#company-section:visible")

    page.go_back()  # geri tuşu önceki bölüme döner
    page.wait_for_selector("#news-section:visible")

    # Menüdeki sayı rozetleri dolu
    count = int(page.inner_text("#count-news"))
    assert count == len(api("GET", "/data")["news"])


def test_tema_dugmesi_panelde_calisir_ve_hatirlanir(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")
    assert page.evaluate("document.documentElement.dataset.theme") is None
    page.click("#admin-theme-toggle")
    assert page.evaluate("document.documentElement.dataset.theme") == "light"
    assert page.evaluate("localStorage.getItem('ringfeed-theme')") == "light"
    assert page.get_attribute("#admin-theme-toggle", "aria-label") == "Koyu temaya geç"
    page.reload()
    page.wait_for_selector("#admin-view:visible")
    assert page.evaluate("document.documentElement.dataset.theme") == "light"


def test_haber_listesinde_arama(make_page, admin_token):
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-news-list li")

    page.fill("#search-news", "ospreay")
    page.wait_for_function("document.querySelectorAll('#admin-news-list .data-item').length === 1")
    assert "Ospreay" in page.inner_text("#admin-news-list")

    # ı/i farkı aramayı engellemez: "ilja" yazınca "Ilja Dragunov" bulunur
    page.fill("#search-news", "ilja")
    page.wait_for_function("document.getElementById('admin-news-list').innerText.includes('Ilja Dragunov')")

    page.fill("#search-news", "kesinlikle-olmayan-bir-sey")
    page.wait_for_function("document.getElementById('admin-news-list').innerText.includes('eşleşen kayıt yok')")

    page.fill("#search-news", "")
    page.wait_for_function("document.querySelectorAll('#admin-news-list .data-item').length === 10")


def test_haber_listesinde_sayfalama(make_page, admin_token):
    total = len(api("GET", "/data")["news"])
    assert total > 10
    page = make_page(admin_token=admin_token)
    open_admin(page)
    page.wait_for_selector("#admin-news-list li")

    assert page.locator("#admin-news-list .data-item").count() == 10
    assert page.inner_text("#pager-news .pager-info") == f"1–10 / {total}"
    assert page.locator('#pager-news [data-step="-1"]').is_disabled()
    first_on_page1 = page.inner_text("#admin-news-list .data-item >> nth=0")

    page.click('#pager-news [data-step="1"]')
    assert page.inner_text("#pager-news .pager-info") == f"11–20 / {total}"
    assert page.inner_text("#admin-news-list .data-item >> nth=0") != first_on_page1
    assert page.locator('#pager-news [data-step="-1"]').is_enabled()
