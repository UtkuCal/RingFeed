// =====================================================================
// RingFeed — herkese açık site
// Bölümler:
//  1. Durum ve yardımcılar
//  2. Veri yükleme (iskelet, hata, tekrar dene)
//  3. Ana sayfa
//  4. Haberler sayfası (filtre, arama, sayfalama)
//  5. Şirketler, blog, sıralama sayfaları
//  6. Modallar (detay pencereleri)
//  7. Yönlendirme (#/haberler, #/haber/42 ...)
//  8. Menü ve tema
//  9. Olaylar ve başlangıç
// =====================================================================
document.addEventListener('DOMContentLoaded', () => {

    // ---------------------------------------------------------------
    // 1. DURUM VE YARDIMCILAR
    // ---------------------------------------------------------------
    const API_BASE = window.RINGFEED_CONFIG.API_BASE;

    const state = {
        companies: [],
        news: [],
        powerRankings: [],
        blogs: [],
        loaded: false,
        activePage: undefined,
        // Haberler sayfası
        currentNewsData: [],
        visibleCount: 5,
        currentPage: 1,
        itemsPerPage: 9,
        // Ana sayfa
        homeFilter: 'all',
        homeRankCategory: 'men'
    };

    const $ = id => document.getElementById(id);
    const DOM = {
        homeLead: $('home-lead'),
        homeBreaking: $('home-breaking'),
        homeFilters: $('home-filters'),
        homeNews: $('home-news'),
        homeRanking: $('home-ranking'),
        homeChampions: $('home-champions'),
        homeBlog: $('home-blog'),
        countdown: $('countdown-container'),
        companyContainer: $('company-cards'),
        newsContainer: $('news-list'),
        blogContainer: $('blog-container'),
        rankingMen: $('ranking-list-men'),
        rankingWomen: $('ranking-list-women'),
        filterContainer: $('news-filters'),
        loadMore: $('load-more-container'),
        searchInput: $('news-search'),
        newsModal: $('news-modal'),
        newsModalBody: $('modal-body'),
        companyModal: $('company-modal'),
        companyModalBody: $('company-modal-body')
    };

    // Türkçe harf kurallarıyla küçük harfe çevir (İ -> i, I -> ı)
    const trLower = text => String(text ?? '').toLocaleLowerCase('tr');

    function debounce(fn, wait = 300) {
        let timer;
        return (...args) => { clearTimeout(timer); timer = setTimeout(() => fn(...args), wait); };
    }

    const companyById = id => state.companies.find(c => c.id === id);
    const companyName = id => companyById(id)?.name ?? '';
    // Şirket renk sınıfı: "WWE" -> "co-wwe" (style.css'teki renkler)
    const companyClass = id => {
        const name = companyName(id);
        return name ? 'co-' + name.toLowerCase().replace(/[^a-z0-9]/g, '') : '';
    };

    const shorten = (text, limit) => {
        const t = String(text ?? '');
        return t.length > limit ? t.slice(0, limit).trimEnd() + '…' : t;
    };

    // Bilgi / hata kutusu (boş liste, bağlantı hatası vb.)
    function stateBox(icon, title, text, withRetry = false) {
        return `<div class="state-box" role="status">
            <i class="fas ${icon}" aria-hidden="true"></i>
            <strong>${escapeHtml(title)}</strong>
            <span>${escapeHtml(text)}</span>
            ${withRetry ? '<br><button type="button" class="btn-secondary retry-btn">Tekrar dene</button>' : ''}
        </div>`;
    }

    // Sıralamadaki yükseliş / düşüş göstergesi
    function trendHTML(p) {
        if (p.previousRank === 0) return `<span class="trend-box trend-new"><i class="fas fa-star" aria-hidden="true"></i> YENİ</span>`;
        if (p.previousRank > p.rank) return `<span class="trend-box trend-up"><i class="fas fa-caret-up" aria-hidden="true"></i> ${p.previousRank - p.rank}<span class="sr-only"> sıra yükseldi</span></span>`;
        if (p.previousRank < p.rank) return `<span class="trend-box trend-down"><i class="fas fa-caret-down" aria-hidden="true"></i> ${p.rank - p.previousRank}<span class="sr-only"> sıra düştü</span></span>`;
        return `<span class="trend-box trend-same"><i class="fas fa-minus" aria-hidden="true"></i><span class="sr-only">değişmedi</span></span>`;
    }

    const rankingsOf = category => state.powerRankings
        .filter(p => p.category === category)
        .sort((a, b) => a.rank - b.rank);

    // ---------------------------------------------------------------
    // 2. VERİ YÜKLEME
    // ---------------------------------------------------------------
    function renderSkeletons() {
        const cards = n => Array.from({ length: n }, () => '<div class="skeleton" aria-hidden="true"></div>').join('');
        const rows = n => Array.from({ length: n }, () => '<div class="skeleton row" aria-hidden="true"></div>').join('');
        DOM.homeLead.innerHTML = '<div class="skeleton tall" aria-hidden="true"></div>';
        DOM.homeBreaking.innerHTML = rows(3);
        DOM.homeNews.innerHTML = cards(4);
        DOM.homeRanking.innerHTML = rows(5);
        DOM.homeChampions.innerHTML = rows(4);
        DOM.homeBlog.innerHTML = '';
        DOM.homeFilters.innerHTML = '';
        DOM.newsContainer.className = 'list-layout-standard';
        DOM.newsContainer.innerHTML = cards(6);
        DOM.companyContainer.innerHTML = cards(3);
        DOM.blogContainer.innerHTML = cards(2);
        DOM.rankingMen.innerHTML = rows(5);
        DOM.rankingWomen.innerHTML = rows(5);
        DOM.loadMore.style.display = 'none';
    }

    function renderLoadError() {
        const box = stateBox('fa-plug-circle-xmark', 'Veriler yüklenemedi',
            'Sunucuya şu an ulaşılamıyor. Biraz sonra tekrar deneyin.', true);
        [DOM.homeLead, DOM.newsContainer, DOM.companyContainer, DOM.blogContainer, DOM.rankingMen, DOM.rankingWomen]
            .forEach(el => { el.innerHTML = box; });
        [DOM.homeBreaking, DOM.homeNews, DOM.homeRanking, DOM.homeChampions, DOM.homeBlog, DOM.homeFilters, DOM.filterContainer]
            .forEach(el => { el.innerHTML = ''; });
        DOM.loadMore.style.display = 'none';
        document.querySelectorAll('.retry-btn').forEach(btn => btn.addEventListener('click', loadData));
    }

    async function loadData() {
        state.loaded = false;
        renderSkeletons();
        try {
            const response = await fetch(`${API_BASE}/data`);
            if (!response.ok) throw new Error(`HTTP ${response.status}`);
            const data = await response.json();

            state.companies = data.companies || [];
            state.news = data.news || [];
            state.powerRankings = data.powerRankings || [];
            state.blogs = data.blogs || [];
            state.loaded = true;

            startCountdown(data.nextEvent);
            renderHome();
            renderCompanies();
            createNewsFilters();
            renderBlogs();
            renderRankingsPage();
            state.visibleCount = 5;
            resetNewsView(state.news, true);

            // Detay linkiyle gelindiyse (#/haber/42) artık veri hazır: modalı aç
            route();
        } catch (error) {
            console.error('Veri yükleme hatası:', error);
            renderLoadError();
        }
    }

    // ---------------------------------------------------------------
    // 3. ANA SAYFA
    // ---------------------------------------------------------------
    let countdownTimer = null;

    function startCountdown(eventData) {
        clearInterval(countdownTimer);
        DOM.countdown.hidden = !eventData;
        if (!eventData) return;

        $('event-name').textContent = eventData.name;
        const target = new Date(eventData.date).getTime();
        const pad = n => String(n).padStart(2, '0');

        const tick = () => {
            const gap = target - Date.now();
            if (gap <= 0) {
                clearInterval(countdownTimer);
                DOM.countdown.querySelector('.timer-flex').innerHTML =
                    '<div class="time-box" style="grid-column:1/-1"><span class="time-num" style="color:var(--accent-text)">ŞOV BAŞLADI!</span></div>';
                return;
            }
            $('days').textContent = pad(Math.floor(gap / 86400000));
            $('hours').textContent = pad(Math.floor(gap % 86400000 / 3600000));
            $('minutes').textContent = pad(Math.floor(gap % 3600000 / 60000));
            $('seconds').textContent = pad(Math.floor(gap % 60000 / 1000));
        };
        tick();
        countdownTimer = setInterval(tick, 1000);
    }

    function renderHome() {
        const news = state.news;
        if (news.length === 0) {
            DOM.homeLead.innerHTML = stateBox('fa-newspaper', 'Henüz haber yok', 'İlk haber yayınlandığında burada görünecek.');
            DOM.homeBreaking.innerHTML = '';
        } else {
            renderHomeLead(news[0]);
            // Geri sayım yoksa yan sütunu doldurmak için daha fazla başlık göster
            const breakingCount = DOM.countdown.hidden ? 6 : 3;
            DOM.homeBreaking.innerHTML = news.slice(1, 1 + breakingCount).map(item => `
                <li><a href="#/haber/${Number(item.id)}" class="${companyClass(item.companyId)}" data-detail>
                    <span class="dot" aria-hidden="true"></span>
                    <span>${escapeHtml(item.headline)}<span class="sr-only"> (${escapeHtml(companyName(item.companyId))})</span></span>
                </a></li>`).join('');
        }
        renderHomeFilters();
        renderHomeNews();
        renderHomeRanking();
        renderHomeChampions();
        renderHomeBlog();
    }

    function renderHomeLead(item) {
        const image = mediaUrl(item.image);
        DOM.homeLead.innerHTML = `
            <a href="#/haber/${Number(item.id)}" data-detail
               class="lead-card ${companyClass(item.companyId)} ${image ? 'has-image' : ''}"
               ${image ? `style="background-image:url(&quot;${image}&quot;)"` : ''}>
                <div class="lead-tags">
                    <span class="tag tag-accent">Manşet</span>
                    <span class="tag"><span class="dot" aria-hidden="true"></span>${escapeHtml(companyName(item.companyId))} · ${escapeHtml(item.category)}</span>
                </div>
                <div class="lead-body">
                    <span class="lead-date">${escapeHtml(item.date)}</span>
                    <h2 class="lead-title">${escapeHtml(item.headline)}</h2>
                    <p class="lead-text">${escapeHtml(shorten(item.content, 220))}</p>
                    <span class="text-link">Haberi oku →</span>
                </div>
            </a>`;
    }

    function renderHomeFilters() {
        const withNews = state.companies.filter(c => state.news.some(n => n.companyId === c.id));
        DOM.homeFilters.innerHTML =
            `<button type="button" class="filter-btn ${state.homeFilter === 'all' ? 'active-filter' : ''}" data-home-filter="all" aria-pressed="${state.homeFilter === 'all'}">Tümü</button>` +
            withNews.map(c => {
                const active = state.homeFilter === c.id;
                return `<button type="button" class="filter-btn ${companyClass(c.id)} ${active ? 'active-filter' : ''}" data-home-filter="${Number(c.id)}" aria-pressed="${active}">
                    <span class="dot" aria-hidden="true"></span>${escapeHtml(c.name)}</button>`;
            }).join('');
    }

    function renderHomeNews() {
        let items;
        if (state.homeFilter === 'all') {
            // Manşette ve son dakikada gösterilenlerden sonrakiler
            const shown = 1 + (DOM.countdown.hidden ? 6 : 3);
            items = state.news.slice(shown, shown + 4);
            if (items.length === 0) items = state.news.slice(0, 4);
        } else {
            items = state.news.filter(n => n.companyId === state.homeFilter).slice(0, 4);
        }
        DOM.homeNews.innerHTML = items.length
            ? items.map(item => `
                <a href="#/haber/${Number(item.id)}" data-detail class="card card-link mini-card ${companyClass(item.companyId)}">
                    <span class="meta">${escapeHtml(companyName(item.companyId))} · ${escapeHtml(item.category)} · ${escapeHtml(item.date)}</span>
                    <h3>${escapeHtml(item.headline)}</h3>
                    <p>${escapeHtml(shorten(item.content, 90))}</p>
                </a>`).join('')
            : stateBox('fa-newspaper', 'Haber yok', 'Bu şirkete ait haber bulunmuyor.');
    }

    function renderHomeRanking() {
        document.querySelectorAll('[data-rank-cat]').forEach(btn =>
            btn.setAttribute('aria-pressed', String(btn.dataset.rankCat === state.homeRankCategory)));

        const list = rankingsOf(state.homeRankCategory);
        if (list.length === 0) {
            DOM.homeRanking.innerHTML = stateBox('fa-ranking-star', 'Sıralama yok', 'Bu hafta sıralama yayınlanmadı.');
            return;
        }

        const spot = (p, place) => p ? `
            <div class="podium-spot podium-${place} ${companyClass(p.companyId)}">
                <div>
                    ${place === 1 ? '<span class="crown">1 NUMARA</span>' : ''}
                    <div class="podium-name" lang="en">${escapeHtml(p.name)}</div>
                    <div class="podium-sub">${escapeHtml(companyName(p.companyId))} · ${trendHTML(p)}</div>
                </div>
                <div class="podium-block" aria-hidden="true">${place}</div>
            </div>` : '<div></div>';

        // Görsel sıra 2-1-3; ekran okuyucu için ayrıca sıralı liste var
        DOM.homeRanking.innerHTML = `
            <div class="podium" aria-hidden="true">${spot(list[1], 2)}${spot(list[0], 1)}${spot(list[2], 3)}</div>
            <ol class="sr-only">${list.slice(0, 3).map(p => `<li>${p.rank}. ${escapeHtml(p.name)} (${escapeHtml(companyName(p.companyId))})</li>`).join('')}</ol>
            <ul class="rank-rest">${list.slice(3, 5).map(p => `
                <li class="${companyClass(p.companyId)}">
                    <span class="num">${Number(p.rank)}</span>
                    <span class="who">${escapeHtml(p.name)}</span>
                    <span class="co"><span class="dot" aria-hidden="true"></span>${escapeHtml(companyName(p.companyId))}</span>
                    ${trendHTML(p)}
                </li>`).join('')}</ul>`;
    }

    function renderHomeChampions() {
        // Her şirketin ilk (ana) kemeri
        const tiles = state.companies
            .filter(c => c.champions && c.champions.length)
            .slice(0, 6)
            .map(c => `
                <a href="#/sirket/${Number(c.id)}" data-detail class="champ-tile ${companyClass(c.id)}">
                    <span class="title" lang="en">${escapeHtml(c.name)} · ${escapeHtml(c.champions[0].title)}</span>
                    <span class="holder">${escapeHtml(c.champions[0].holder)}</span>
                </a>`);
        DOM.homeChampions.innerHTML = tiles.length ? tiles.join('')
            : stateBox('fa-trophy', 'Şampiyon bilgisi yok', 'Şirketlere kemer bilgisi eklendiğinde burada görünecek.');
    }

    function renderHomeBlog() {
        const blog = state.blogs[0];
        DOM.homeBlog.innerHTML = blog ? `
            <section class="card blog-teaser" aria-labelledby="home-blog-title">
                <div class="text">
                    <span class="eyebrow">Blog · ${escapeHtml(blog.category)}</span>
                    <h2 id="home-blog-title">${escapeHtml(blog.title)}</h2>
                    <p>${escapeHtml(shorten(blog.excerpt, 200))}</p>
                    <span class="meta">${escapeHtml(blog.author)} · ${escapeHtml(blog.date)}</span>
                </div>
                <a href="#/blog/${Number(blog.id)}" data-detail class="btn-primary">Yazıyı oku</a>
            </section>` : '';
    }

    // ---------------------------------------------------------------
    // 4. HABERLER SAYFASI
    // ---------------------------------------------------------------
    function createNewsFilters() {
        DOM.filterContainer.innerHTML =
            `<button type="button" class="filter-btn active-filter" data-id="all" aria-pressed="true">Tümü</button>` +
            state.companies.map(c => `
                <button type="button" class="filter-btn ${companyClass(c.id)}" data-id="${Number(c.id)}" aria-pressed="false">
                    <span class="dot" aria-hidden="true"></span>${escapeHtml(c.name)}</button>`).join('');
    }

    function setActiveNewsFilter(id) {
        DOM.filterContainer.querySelectorAll('.filter-btn').forEach(btn => {
            const active = id !== null && btn.dataset.id === String(id);
            btn.classList.toggle('active-filter', active);
            btn.setAttribute('aria-pressed', String(active));
        });
    }

    function filterNews(companyId) {
        if (!state.loaded) return;
        const id = companyId === 'all' ? 'all' : Number(companyId);
        DOM.searchInput.value = '';
        setActiveNewsFilter(id);
        state.visibleCount = id === 'all' ? 5 : 6;
        resetNewsView(id === 'all' ? state.news : state.news.filter(n => n.companyId === id), true);
    }

    const handleSearch = debounce(e => {
        if (!state.loaded) return;
        const term = trLower(e.target.value.trim());
        if (term === '') { resetNewsFilters(); return; }
        setActiveNewsFilter(null);
        const results = state.news.filter(item =>
            trLower(item.headline).includes(term) ||
            trLower(item.content).includes(term) ||
            trLower(item.category).includes(term));
        resetNewsView(results, false);
    }, 300);

    function resetNewsFilters() {
        setActiveNewsFilter('all');
        DOM.searchInput.value = '';
        state.visibleCount = 5;
        resetNewsView(state.news, true);
    }

    function resetNewsView(dataSet, isFromFilter = false) {
        state.currentNewsData = dataSet;
        if (!isFromFilter) state.visibleCount = 5;
        state.currentPage = 1;
        updateNewsUI();
    }

    function newsCardHTML(item, featured) {
        const image = featured ? mediaUrl(item.image) : '';
        const classes = ['card', 'card-link', 'news-card', 'clickable-card', companyClass(item.companyId)];
        if (featured) classes.push('featured-card');
        if (image) classes.push('has-image');
        return `
            <a href="#/haber/${Number(item.id)}" data-detail data-id="${Number(item.id)}" class="${classes.join(' ')}"
               ${image ? `style="background-image:url(&quot;${image}&quot;)"` : ''}>
                ${featured ? '<span class="tag tag-accent">Öne çıkan</span>' : ''}
                <span class="meta">${escapeHtml(companyName(item.companyId))} · ${escapeHtml(item.category)} · ${escapeHtml(item.date)}</span>
                <h2>${escapeHtml(item.headline)}</h2>
                <p>${escapeHtml(shorten(item.content, featured ? 160 : 90))}</p>
                <span class="read-more">Devamını oku →</span>
            </a>`;
    }

    function updateNewsUI() {
        const total = state.currentNewsData.length;
        const start = state.currentPage === 1 ? 0 : (state.currentPage - 1) * state.itemsPerPage;
        const count = state.currentPage === 1 ? Math.min(state.visibleCount, state.itemsPerPage) : state.itemsPerPage;
        const pageItems = state.currentNewsData.slice(start, start + count);

        $('news-result-info').textContent = `${total} haber listeleniyor.`;

        if (pageItems.length === 0) {
            DOM.newsContainer.className = 'list-layout-standard';
            const term = DOM.searchInput.value.trim();
            DOM.newsContainer.innerHTML = term
                ? stateBox('fa-magnifying-glass', 'Sonuç bulunamadı', `"${term}" ile eşleşen haber yok. Farklı bir kelime deneyin.`)
                : stateBox('fa-newspaper', 'Henüz haber yok', 'Bu kategoride yayınlanmış haber bulunmuyor.');
            DOM.loadMore.style.display = 'none';
            return;
        }

        const allActive = DOM.filterContainer.querySelector('.filter-btn[data-id="all"]')?.classList.contains('active-filter');
        const showFeatured = allActive && !DOM.searchInput.value.trim() && state.currentPage === 1;
        DOM.newsContainer.className = showFeatured ? '' : 'list-layout-standard';
        DOM.newsContainer.innerHTML = pageItems.map((item, i) => newsCardHTML(item, showFeatured && i === 0)).join('');
        updatePagination(total);
    }

    function updatePagination(total) {
        const totalPages = Math.ceil(total / state.itemsPerPage);
        const buttons = [];
        if (state.currentPage > 1)
            buttons.push(`<button type="button" class="btn-secondary" data-page="prev"><i class="fas fa-arrow-left" aria-hidden="true"></i> Önceki sayfa</button>`);
        if (state.currentPage === 1 && state.visibleCount < state.itemsPerPage && state.visibleCount < total)
            buttons.push(`<button type="button" class="btn-secondary" data-page="more">Daha fazla göster <i class="fas fa-chevron-down" aria-hidden="true"></i></button>`);
        else if (state.currentPage < totalPages)
            buttons.push(`<button type="button" class="btn-secondary" data-page="next">Sonraki sayfa <i class="fas fa-arrow-right" aria-hidden="true"></i></button>`);
        DOM.loadMore.innerHTML = buttons.join('');
        DOM.loadMore.style.display = buttons.length ? 'flex' : 'none';
    }

    function onPaginationClick(e) {
        const action = e.target.closest('[data-page]')?.dataset.page;
        if (!action) return;
        if (action === 'more') { state.visibleCount = state.itemsPerPage; updateNewsUI(); return; }
        state.currentPage += action === 'next' ? 1 : -1;
        state.visibleCount = state.itemsPerPage;
        updateNewsUI();
        window.scrollTo({ top: $('news').offsetTop - 90, behavior: 'smooth' });
    }

    // ---------------------------------------------------------------
    // 5. ŞİRKETLER, BLOG, SIRALAMA SAYFALARI
    // ---------------------------------------------------------------
    function renderCompanies() {
        DOM.companyContainer.innerHTML = state.companies.length
            ? state.companies.map(c => `
                <a href="#/sirket/${Number(c.id)}" data-detail data-id="${Number(c.id)}"
                   class="card card-link company-card trigger-company-modal ${companyClass(c.id)}">
                    <span class="tag">${escapeHtml(c.founded)}</span>
                    <h2>${escapeHtml(c.name)}</h2>
                    <p class="full">${escapeHtml(c.fullName)}</p>
                    <p>${escapeHtml(c.description)}</p>
                    <span class="more"><i class="fas fa-users" aria-hidden="true"></i> Kadroyu ve şampiyonları gör →</span>
                </a>`).join('')
            : stateBox('fa-building', 'Henüz şirket yok', 'Şirket bilgileri eklendiğinde burada görünecek.');
    }

    function renderBlogs() {
        DOM.blogContainer.innerHTML = state.blogs.length
            ? state.blogs.map(b => `
                <a href="#/blog/${Number(b.id)}" data-detail data-id="${Number(b.id)}" class="card card-link blog-card clickable-blog">
                    <span class="tag">${escapeHtml(b.category)}</span>
                    <h2>${escapeHtml(b.title)}</h2>
                    <p>${escapeHtml(b.excerpt)}</p>
                    <span class="byline"><span><i class="fas fa-user-pen" aria-hidden="true"></i> ${escapeHtml(b.author)}</span><span>${escapeHtml(b.date)}</span></span>
                </a>`).join('')
            : stateBox('fa-pen-nib', 'Henüz blog yazısı yok', 'Yeni yazılar yayınlandığında burada görünecek.');
    }

    function renderRankingsPage() {
        const rows = list => list.length
            ? list.map(p => {
                const rankClass = 'rank-num' + (p.rank <= 3 ? ' top-3' : '') + (p.rank === 1 ? ' rank-1' : '');
                return `
                    <div class="ranking-row ${companyClass(p.companyId)}">
                        <div class="${rankClass}">${Number(p.rank)}</div>
                        <div><span class="rank-name">${escapeHtml(p.name)}</span><span class="co-name">${escapeHtml(companyName(p.companyId))}</span></div>
                        <div style="text-align:right">${trendHTML(p)}</div>
                    </div>`;
            }).join('')
            : '<div class="ranking-row" style="color:var(--muted)"><span></span><span>Bu hafta sıralama yayınlanmadı.</span><span></span></div>';
        DOM.rankingMen.innerHTML = rows(rankingsOf('men'));
        DOM.rankingWomen.innerHTML = rows(rankingsOf('women'));
    }

    // ---------------------------------------------------------------
    // 6. MODALLAR
    // ---------------------------------------------------------------
    function openNewsModal(id) {
        const item = state.news.find(n => n.id === id);
        if (!item) return false;
        const image = mediaUrl(item.image);
        DOM.newsModalBody.innerHTML = `
            ${image ? `<img src="${image}" alt="" class="modal-image" loading="lazy">` : ''}
            <span class="modal-date">${escapeHtml(item.date)} · ${escapeHtml(companyName(item.companyId))} · ${escapeHtml(item.category)}</span>
            <h2 class="modal-title" id="modal-heading">${escapeHtml(item.headline)}</h2>
            <div class="modal-text">${escapeHtml(item.content)}</div>`;
        showModal(DOM.newsModal);
        return true;
    }

    function openBlogModal(id) {
        const blog = state.blogs.find(b => b.id === id);
        if (!blog) return false;
        DOM.newsModalBody.innerHTML = `
            <span class="modal-date">${escapeHtml(blog.date)} · ${escapeHtml(blog.category)}</span>
            <h2 class="modal-title" id="modal-heading">${escapeHtml(blog.title)}</h2>
            <p class="modal-author">Yazar: ${escapeHtml(blog.author)}</p>
            <div class="modal-text">${escapeHtml(blog.content)}</div>`;
        showModal(DOM.newsModal);
        return true;
    }

    function openCompanyModal(id) {
        const c = companyById(id);
        if (!c) return false;

        const s = c.socials || {};
        const links = [
            [safeUrl(s.website), 'website', 'fas fa-globe', 'Website', 'Website'],
            [safeUrl(s.youtube), 'youtube', 'fab fa-youtube', 'YouTube', ''],
            [safeUrl(s.instagram), 'instagram', 'fab fa-instagram', 'Instagram', ''],
            [safeUrl(s.x), 'x-twitter', 'fab fa-x-twitter', 'X (Twitter)', '']
        ].filter(([url]) => url);
        const socialsHTML = links.length ? `<div class="social-links-container">${links.map(([url, cls, icon, label, text]) =>
            `<a href="${url}" target="_blank" rel="noopener noreferrer" class="social-btn ${cls}" aria-label="${label} (yeni sekmede açılır)">
                <i class="${icon}" aria-hidden="true"></i>${text ? ' ' + text : ''}</a>`).join('')}</div>` : '';

        const champions = c.champions || [];
        const roster = c.roster || [];
        DOM.companyModalBody.innerHTML = `
            <h2 class="modal-title" id="modal-heading-company" style="margin-bottom:4px">${escapeHtml(c.name)}</h2>
            <p class="modal-sub">${escapeHtml(c.fullName)} · ${escapeHtml(c.founded)}</p>
            ${socialsHTML}
            <p class="modal-desc">${escapeHtml(c.description)}</p>
            <h3 class="modal-section-title">ŞAMPİYONLAR</h3>
            ${champions.length ? `<div class="champions-grid">${champions.map(ch => `
                <div class="champion-card">
                    <div class="icon-circle"><i class="fas fa-trophy" aria-hidden="true"></i></div>
                    <div><div class="champ-title" lang="en">${escapeHtml(ch.title)}</div><div class="champ-name">${escapeHtml(ch.holder)}</div></div>
                </div>`).join('')}</div>` : '<p style="color:var(--muted)">Veri yok.</p>'}
            <h3 class="modal-section-title">ÖNE ÇIKAN KADRO</h3>
            ${roster.length ? `<div class="roster-list">${roster.map(r => `<span class="roster-badge">${escapeHtml(r.name)}</span>`).join('')}</div>` : '<p style="color:var(--muted)">Veri yok.</p>'}`;
        showModal(DOM.companyModal);
        return true;
    }

    // ---- Modal aç/kapa: odak yönetimi ve klavye tuzağı ----
    let openModalEl = null;
    let lastFocused = null;

    function showModal(modal) {
        if (openModalEl && openModalEl !== modal) hideModal(false);
        if (openModalEl !== modal) lastFocused = document.activeElement;
        openModalEl = modal;
        modal.style.display = 'flex';
        document.body.style.overflow = 'hidden';
        const content = modal.querySelector('.modal-content');
        content.scrollTop = 0;
        requestAnimationFrame(() => content.focus());   // ekran okuyucu başlığı okur
    }

    function hideModal(restoreFocus = true) {
        if (!openModalEl) return;
        openModalEl.style.display = 'none';
        openModalEl = null;
        document.body.style.overflow = '';
        if (restoreFocus && lastFocused && document.body.contains(lastFocused)) lastFocused.focus();
    }

    // Tab tuşu modal açıkken modalın dışına çıkmasın
    function trapFocus(e) {
        if (!openModalEl || e.key !== 'Tab') return;
        const focusables = [...openModalEl.querySelectorAll('a[href], button, [tabindex]:not([tabindex="-1"])')]
            .filter(el => el.offsetParent !== null);
        if (focusables.length === 0) return;
        const first = focusables[0], last = focusables[focusables.length - 1];
        const content = openModalEl.querySelector('.modal-content');
        if (e.shiftKey && (document.activeElement === first || document.activeElement === content)) { e.preventDefault(); last.focus(); }
        else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    }

    // ---------------------------------------------------------------
    // 7. YÖNLENDİRME (HASH ROUTING)
    // Adres çubuğu sayfayı temsil eder: #/haberler, #/haber/42, #/sirket/1 ...
    // Böylece tarayıcının geri tuşu çalışır ve bir haberin linki paylaşılabilir.
    // ---------------------------------------------------------------
    const PAGES = {
        '':            { id: 'home',      title: 'Güreşin Kalbi' },
        'sirketler':   { id: 'companies', title: 'Şirketler' },
        'haberler':    { id: 'news',      title: 'Haberler' },
        'blog':        { id: 'blogs',     title: 'Blog' },
        'siralamalar': { id: 'rankings',  title: 'Güç Sıralamaları' }
    };
    const DETAILS = {
        'haber':  { page: 'haberler',  open: openNewsModal,    title: id => state.news.find(n => n.id === id)?.headline },
        'sirket': { page: 'sirketler', open: openCompanyModal, title: id => companyById(id)?.name },
        'blog':   { page: 'blog',      open: openBlogModal,    title: id => state.blogs.find(b => b.id === id)?.title }
    };

    let modalPushed = false;   // modal site içinden mi açıldı (geri tuşu ile kapatılabilir mi)?

    function parseHash() {
        const parts = location.hash.replace(/^#\/?/, '').split('/').filter(Boolean);
        return { key: parts[0] || '', id: parts[1] ? Number(parts[1]) : null };
    }

    function route() {
        const { key, id } = parseHash();
        const detail = DETAILS[key] && Number.isInteger(id) ? DETAILS[key] : null;
        // Detay ana sayfadan açıldıysa arkada ana sayfa kalsın
        const pageKey = detail ? (modalPushed && state.activePage === 'home' ? '' : detail.page) : (key in PAGES ? key : '');
        const page = PAGES[pageKey];

        const previous = state.activePage;
        showPage(page.id);
        setActiveNav(page.id);
        if (page.id === 'news' && previous !== 'news' && state.loaded) resetNewsFilters();

        if (detail) {
            if (!state.loaded) return;        // veri gelince route() tekrar çağrılır
            if (detail.open(id)) { document.title = `${detail.title(id)} | RingFeed`; return; }
            history.replaceState(null, '', `#/${detail.page}`);   // böyle bir kayıt yok
            return route();
        }
        hideModal(previous !== undefined && openModalEl !== null);
        modalPushed = false;
        document.title = `RingFeed | ${page.title}`;
    }

    function closeDetail() {
        if (!openModalEl) return;
        if (modalPushed) { history.back(); return; }   // önceki adrese dön, route() modalı kapatır
        // Detay linkiyle doğrudan gelindiyse: siteden çıkmadan listeye dön
        const pageKey = DETAILS[parseHash().key]?.page ?? '';
        history.replaceState(null, '', `#/${pageKey}`);
        route();
    }

    function showPage(pageId) {
        if (state.activePage === pageId) return;
        state.activePage = pageId;
        document.querySelectorAll('.page-section').forEach(s => s.classList.toggle('active-section', s.id === pageId));
        window.scrollTo(0, 0);
        closeMobileMenu();
        // Sayfa değişince ekran okuyucu yeni başlığı okusun (ilk açılışta değil)
        if (state.pageShownOnce) $(pageId)?.querySelector('.section-header h1')?.focus({ preventScroll: true });
        state.pageShownOnce = true;
    }

    function setActiveNav(pageId) {
        document.querySelectorAll('.main-nav .nav-link').forEach(link => {
            const active = link.dataset.target === pageId;
            link.classList.toggle('active', active);
            if (active) link.setAttribute('aria-current', 'page'); else link.removeAttribute('aria-current');
        });
    }

    // ---------------------------------------------------------------
    // 8. MENÜ VE TEMA
    // ---------------------------------------------------------------
    const menuToggle = $('menu-toggle');
    const mainNav = $('main-nav');

    function setMenu(open) {
        mainNav.classList.toggle('open', open);
        menuToggle.setAttribute('aria-expanded', String(open));
        menuToggle.setAttribute('aria-label', open ? 'Menüyü kapat' : 'Menüyü aç');
        menuToggle.innerHTML = `<i class="fas ${open ? 'fa-xmark' : 'fa-bars'}" aria-hidden="true"></i>`;
    }
    const closeMobileMenu = () => { if (mainNav.classList.contains('open')) setMenu(false); };

    const themeToggle = $('theme-toggle');
    function applyTheme(theme, save) {
        const light = theme === 'light';
        if (light) document.documentElement.dataset.theme = 'light';
        else delete document.documentElement.dataset.theme;
        themeToggle.setAttribute('aria-label', light ? 'Koyu temaya geç' : 'Açık temaya geç');
        themeToggle.innerHTML = `<i class="fas ${light ? 'fa-moon' : 'fa-sun'}" aria-hidden="true"></i>`;
        document.querySelector('meta[name="theme-color"]')?.setAttribute('content', light ? '#ffffff' : '#0f0f0f');
        if (save) { try { localStorage.setItem('ringfeed-theme', theme); } catch { /* depolama kapalı */ } }
    }

    // ---------------------------------------------------------------
    // 9. OLAYLAR VE BAŞLANGIÇ
    // ---------------------------------------------------------------
    function setupEventListeners() {
        window.addEventListener('hashchange', route);

        menuToggle.addEventListener('click', () => setMenu(!mainNav.classList.contains('open')));
        mainNav.addEventListener('click', e => { if (e.target.closest('a')) closeMobileMenu(); });

        applyTheme(document.documentElement.dataset.theme === 'light' ? 'light' : 'dark', false);
        themeToggle.addEventListener('click', () =>
            applyTheme(document.documentElement.dataset.theme === 'light' ? 'dark' : 'light', true));

        // Detay bağlantısına site içinden tıklandı: kapatınca geri tuşu ile listeye dönülebilir
        document.addEventListener('click', e => {
            const link = e.target.closest('a[data-detail]');
            if (link && !e.ctrlKey && !e.metaKey && !e.shiftKey && e.button === 0) modalPushed = true;
        });

        // Ana sayfa filtreleri ve sıralama kategorisi
        DOM.homeFilters.addEventListener('click', e => {
            const btn = e.target.closest('[data-home-filter]');
            if (!btn) return;
            state.homeFilter = btn.dataset.homeFilter === 'all' ? 'all' : Number(btn.dataset.homeFilter);
            renderHomeFilters();
            renderHomeNews();
        });
        document.querySelectorAll('[data-rank-cat]').forEach(btn => btn.addEventListener('click', () => {
            state.homeRankCategory = btn.dataset.rankCat;
            if (state.loaded) renderHomeRanking();
        }));

        // Haberler sayfası
        DOM.searchInput.addEventListener('input', handleSearch);   // yazma, yapıştırma ve silmeyi yakalar
        DOM.filterContainer.addEventListener('click', e => {
            const btn = e.target.closest('.filter-btn');
            if (btn) filterNews(btn.dataset.id);
        });
        DOM.loadMore.addEventListener('click', onPaginationClick);

        // Modallar
        document.querySelectorAll('.close-modal').forEach(btn => btn.addEventListener('click', closeDetail));
        document.querySelectorAll('.modal-overlay').forEach(m => m.addEventListener('click', e => { if (e.target === m) closeDetail(); }));
        document.addEventListener('keydown', e => {
            if (e.key === 'Escape') { if (openModalEl) closeDetail(); else closeMobileMenu(); }
            trapFocus(e);
        });
    }

    setupEventListeners();
    route();        // adres çubuğundaki sayfayı hemen göster (veri beklemeden)
    loadData();
});
