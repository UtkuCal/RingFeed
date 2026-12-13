"""Erişilebilirlik: axe-core ile her sayfa, iki temada da sıfır ihlal olmalı."""
import pytest

from conftest import WEB_URL, open_site, run_axe

PAGES = ["#/", "#/haberler", "#/sirketler", "#/blog", "#/siralamalar", "#/haber/1", "#/sirket/1"]


@pytest.mark.parametrize("light", [False, True], ids=["koyu", "acik"])
@pytest.mark.parametrize("hash_", PAGES)
def test_site_axe_ihlal_yok(make_page, hash_, light):
    page = make_page(light=light)
    open_site(page, hash_)
    assert run_axe(page) == []


def test_admin_giris_axe_ihlal_yok(make_page):
    page = make_page()
    page.goto(f"{WEB_URL}/admin.html")
    page.wait_for_selector("#login-view:visible")
    assert run_axe(page) == []


ADMIN_SECTIONS = ["haberler", "sirketler", "siralama", "etkinlikler", "blog"]


@pytest.mark.parametrize("light", [False, True], ids=["koyu", "acik"])
@pytest.mark.parametrize("slug", ADMIN_SECTIONS)
def test_admin_panel_axe_ihlal_yok(make_page, admin_token, slug, light):
    page = make_page(admin_token=admin_token, light=light)
    page.goto(f"{WEB_URL}/admin.html#{slug}")
    page.wait_for_selector("#admin-view:visible")
    page.wait_for_function("document.getElementById('count-news').innerText !== ''")
    assert page.locator(f'.admin-section[data-slug="{slug}"]').is_visible()
    assert run_axe(page) == []


def test_ekranda_tek_h1(page):
    for hash_ in ["#/", "#/haberler", "#/siralamalar"]:
        open_site(page, hash_)
        visible_h1 = page.evaluate("[...document.querySelectorAll('h1')].filter(e => e.offsetParent !== null).length")
        assert visible_h1 == 1, hash_
