"""Yönetim paneli: giriş, oturum, ekleme / düzenleme / silme, doğrulama mesajları."""
from conftest import WEB_URL, api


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

def open_company_manager(page):
    open_admin(page)
    page.wait_for_selector("#admin-view:visible")
    page.wait_for_selector("#admin-champion-list li")
    page.locator("#company-section").scroll_into_view_if_needed()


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
