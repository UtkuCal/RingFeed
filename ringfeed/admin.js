// ==========================================
// RingFeed Yönetim Paneli
// ==========================================
const API_BASE = window.RINGFEED_CONFIG.API_BASE;
const DATA_URL = `${API_BASE}/data`;
const TOKEN_KEY = 'ringfeed_token';

let allNews = [];
let allRankings = [];
let allBlogs = [];
let allEvents = [];
let allCompanies = [];

const SWAL_THEME = { background: '#1e1e1e', color: '#fff' };

// ==========================================
// 1. OTURUM (LOGIN / LOGOUT)
// ==========================================
// Token sessionStorage'da tutulur: sekme kapanınca silinir.
function getToken() {
    return sessionStorage.getItem(TOKEN_KEY);
}

function showLogin(message = '') {
    sessionStorage.removeItem(TOKEN_KEY);
    document.getElementById('admin-view').style.display = 'none';
    document.getElementById('login-view').style.display = 'block';
    const status = document.getElementById('login-status');
    status.innerText = message;
    status.style.color = '#e74c3c';
    document.getElementById('login-password').value = '';
}

async function showPanel() {
    document.getElementById('login-view').style.display = 'none';
    document.getElementById('admin-view').style.display = 'block';
    await fetchAllData();
}

// Token'ı otomatik ekleyen fetch. Oturum düştüyse (401) giriş ekranına döner.
async function apiFetch(url, options = {}) {
    const headers = { ...(options.headers || {}) };
    const token = getToken();
    if (token) headers['Authorization'] = `Bearer ${token}`;

    const response = await fetch(url, { ...options, headers });
    if (response.status === 401) {
        showLogin('Oturumun sona erdi. Lütfen tekrar giriş yap.');
        throw new Error('unauthorized');
    }
    return response;
}

// API'den dönen hata mesajını okunur metne çevirir
async function readError(response) {
    try {
        const body = await response.json();
        if (body.errors) return Object.values(body.errors).flat().join('\n');
        if (body.message) return body.message;
    } catch { /* gövde JSON değil */ }
    if (response.status === 403) return 'Bu işlem için yetkin yok.';
    if (response.status === 429) return 'Çok fazla deneme yaptın. Biraz bekleyip tekrar dene.';
    return `İşlem başarısız (HTTP ${response.status}).`;
}

document.getElementById('loginForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const status = document.getElementById('login-status');
    status.innerText = 'Giriş yapılıyor...';
    status.style.color = '#f1c40f';

    try {
        const response = await fetch(`${API_BASE}/auth/login`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                username: document.getElementById('login-username').value,
                password: document.getElementById('login-password').value
            })
        });

        if (!response.ok) {
            status.innerText = await readError(response);
            status.style.color = '#e74c3c';
            return;
        }

        const data = await response.json();
        sessionStorage.setItem(TOKEN_KEY, data.accessToken);
        status.innerText = '';
        document.getElementById('login-password').value = '';
        await checkSession();
    } catch (error) {
        status.innerText = 'Sunucuya bağlanılamadı. Backend çalışıyor mu?';
        status.style.color = '#e74c3c';
    }
});

document.getElementById('logout-btn').addEventListener('click', () => showLogin());

// Sayfa açılışında mevcut token hâlâ geçerli mi kontrol et
async function checkSession() {
    if (!getToken()) return showLogin();
    try {
        const response = await apiFetch(`${API_BASE}/auth/me`);
        if (!response.ok) return showLogin();
        const me = await response.json();
        if (!me.roles.includes('Admin')) return showLogin('Bu hesabın yönetici yetkisi yok.');
        document.getElementById('current-user').innerText = me.username;
        await showPanel();
    } catch (error) {
        if (error.message !== 'unauthorized') showLogin('Sunucuya bağlanılamadı. Backend çalışıyor mu?');
    }
}

document.addEventListener('DOMContentLoaded', checkSession);

// ==========================================
// 2. VERİLERİ ÇEKME VE LİSTELEME (READ)
// ==========================================
async function fetchAllData() {
    try {
        const response = await fetch(DATA_URL);
        if (!response.ok) throw new Error('Sunucudan veri alınamadı.');
        const data = await response.json();

        allNews = data.news || [];
        allRankings = data.powerRankings || [];
        allBlogs = data.blogs || [];
        allEvents = data.events || [];
        allCompanies = data.companies || [];

        fillCompanySelects();
        renderEventList();
        renderBlogList();
        renderNewsList();
        renderRankingList();
    } catch (error) {
        console.error('Veri çekme hatası:', error);
        Swal.fire({ title: 'Bağlantı Hatası', text: 'Veriler yüklenirken bir sorun oluştu.', icon: 'error', ...SWAL_THEME });
    }
}

function companyName(id) {
    return allCompanies.find(c => c.id === id)?.name ?? `#${id}`;
}

// Şirket ID'sini elle yazmak yerine açılır listeden seçilir
function fillCompanySelects() {
    const options = allCompanies
        .map(c => `<option value="${Number(c.id)}">${escapeHtml(c.name)} — ${escapeHtml(c.fullName)}</option>`)
        .join('');
    document.querySelectorAll('.company-select').forEach(select => {
        const current = select.value;
        select.innerHTML = `<option value="" disabled ${current ? '' : 'selected'}>Şirket Seçiniz</option>` + options;
        if (current) select.value = current;
    });
}

function listItem(type, id, labelHtml, extraClass = '') {
    return `
        <li class="data-item ${extraClass}">
            <span title="${labelHtml.replace(/<[^>]+>/g, '')}">${labelHtml}</span>
            <div style="display:flex; gap:5px;">
                <button type="button" onclick="openEdit('${type}', ${Number(id)})" class="action-btn btn-edit">Düzenle</button>
                <button type="button" onclick="deleteData('${type}', ${Number(id)})" class="action-btn btn-delete">Sil</button>
            </div>
        </li>`;
}

function renderEventList() {
    const now = Date.now();
    document.getElementById('admin-event-list').innerHTML = allEvents.length
        ? allEvents.map(ev => {
            const date = new Date(ev.date);
            const past = date.getTime() < now;
            const label = `<strong>${escapeHtml(ev.name)}</strong> | ${escapeHtml(date.toLocaleString('tr-TR'))}${past ? ' <em>(geçti)</em>' : ''}`;
            return listItem('event', ev.id, label, past ? 'past-event' : '');
        }).join('')
        : '<li class="data-item">Henüz etkinlik yok.</li>';
}

function renderBlogList() {
    document.getElementById('admin-blog-list').innerHTML = allBlogs
        .map(item => listItem('blog', item.id, `<strong>ID: ${Number(item.id)}</strong> | ${escapeHtml(item.title)} - <em>${escapeHtml(item.author)}</em>`))
        .join('');
}

function renderNewsList() {
    document.getElementById('admin-news-list').innerHTML = allNews
        .map(item => listItem('news', item.id, `<strong>ID: ${Number(item.id)}</strong> | [${escapeHtml(companyName(item.companyId))}] ${escapeHtml(item.headline)}`))
        .join('');
}

function renderRankingList() {
    const label = { men: 'Erkek', women: 'Kadın' };
    document.getElementById('admin-ranking-list').innerHTML = allRankings
        .map(item => listItem('ranking', item.id,
            `<strong>${escapeHtml(label[item.category] ?? item.category)} #${Number(item.rank)}</strong> | ${escapeHtml(item.name)} (${escapeHtml(companyName(item.companyId))})`))
        .join('');
}

// ==========================================
// 3. ORTAK SİLME FONKSİYONU
// ==========================================
async function deleteData(type, id) {
    const result = await Swal.fire({
        title: 'Emin misin?',
        text: 'Bu kaydı kalıcı olarak sileceksin!',
        icon: 'warning',
        showCancelButton: true,
        confirmButtonColor: '#e74c3c',
        cancelButtonColor: '#7f8c8d',
        confirmButtonText: 'Evet, Sil!',
        cancelButtonText: 'İptal',
        ...SWAL_THEME
    });
    if (!result.isConfirmed) return;

    try {
        const response = await apiFetch(`${DATA_URL}/${type}/${id}`, { method: 'DELETE' });
        if (response.ok) {
            Swal.fire({ title: 'Silindi!', text: 'Kayıt başarıyla silindi.', icon: 'success', timer: 1500, showConfirmButton: false, ...SWAL_THEME });
            fetchAllData();
        } else {
            Swal.fire({ title: 'Hata!', text: await readError(response), icon: 'error', ...SWAL_THEME });
        }
    } catch (error) {
        if (error.message !== 'unauthorized')
            Swal.fire({ title: 'Sunucu Hatası!', text: 'Bağlantı kurulamadı.', icon: 'error', ...SWAL_THEME });
    }
}

// ==========================================
// 4. DÜZENLEME PANELİNİ AÇMA
// ==========================================
function closeEditSection(sectionId) {
    document.getElementById(sectionId).style.display = 'none';
}

function setValues(values) {
    Object.entries(values).forEach(([id, value]) => { document.getElementById(id).value = value ?? ''; });
}

// Date -> <input type="datetime-local"> değeri ("2026-11-27T21:00", yerel saat)
function toLocalInputValue(date) {
    const pad = n => String(n).padStart(2, '0');
    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function openEdit(type, id) {
    let sectionId;
    if (type === 'event') {
        const item = allEvents.find(x => x.id === id);
        if (!item) return;
        sectionId = 'edit-event-section';
        setValues({ 'edit-event-id': item.id, 'edit-event-name': item.name, 'edit-event-date': toLocalInputValue(new Date(item.date)) });
    } else if (type === 'blog') {
        const item = allBlogs.find(x => x.id === id);
        if (!item) return;
        sectionId = 'edit-blog-section';
        setValues({
            'edit-blog-id': item.id, 'edit-blog-author': item.author, 'edit-blog-category': item.category,
            'edit-blog-date': item.date, 'edit-blog-title': item.title, 'edit-blog-excerpt': item.excerpt,
            'edit-blog-content': item.content
        });
    } else if (type === 'news') {
        const item = allNews.find(x => x.id === id);
        if (!item) return;
        sectionId = 'edit-news-section';
        setValues({
            'edit-news-id': item.id, 'edit-news-company-id': item.companyId, 'edit-news-headline': item.headline,
            'edit-news-category': item.category, 'edit-news-date': item.date, 'edit-news-image': item.image,
            'edit-news-content': item.content
        });
    } else if (type === 'ranking') {
        const item = allRankings.find(x => x.id === id);
        if (!item) return;
        sectionId = 'edit-ranking-section';
        setValues({
            'edit-ranking-id': item.id, 'edit-ranking-company-id': item.companyId, 'edit-ranking-position': item.rank,
            'edit-ranking-previous': item.previousRank, 'edit-ranking-wrestler': item.name, 'edit-ranking-category': item.category
        });
    }
    const section = document.getElementById(sectionId);
    section.style.display = 'block';
    section.scrollIntoView({ behavior: 'smooth' });
}

// ==========================================
// 5. FORM VERİLERİNİ OKUMA
// ==========================================
const val = id => document.getElementById(id).value;
const num = id => parseInt(document.getElementById(id).value, 10);

function readEvent(prefix) {
    const raw = val(`${prefix}-event-date`);
    return { name: val(`${prefix}-event-name`), startsAt: raw ? new Date(raw).toISOString() : null };
}

function readBlog(prefix) {
    return {
        author: val(`${prefix}-blog-author`), category: val(`${prefix}-blog-category`), date: val(`${prefix}-blog-date`),
        title: val(`${prefix}-blog-title`), excerpt: val(`${prefix}-blog-excerpt`), content: val(`${prefix}-blog-content`)
    };
}

function readNews(prefix) {
    return {
        companyId: num(`${prefix}-news-company-id`), headline: val(`${prefix}-news-headline`),
        category: val(`${prefix}-news-category`), date: val(`${prefix}-news-date`),
        image: val(`${prefix}-news-image`) || null, content: val(`${prefix}-news-content`)
    };
}

function readRanking(idPrefix) {
    return {
        companyId: num(`${idPrefix}-company-id`), rank: num(`${idPrefix}-position`), previousRank: num(`${idPrefix}-previous`),
        name: val(`${idPrefix}-wrestler`), category: val(`${idPrefix}-category`)
    };
}

// ==========================================
// 6. GÜNCELLEMELERİ KAYDETME (PUT)
// ==========================================
const saveUpdatedEvent = () => sendUpdateRequest('event', val('edit-event-id'), readEvent('edit'), 'edit-event-section');
const saveUpdatedBlog = () => sendUpdateRequest('blog', val('edit-blog-id'), readBlog('edit'), 'edit-blog-section');
const saveUpdatedNews = () => sendUpdateRequest('news', val('edit-news-id'), readNews('edit'), 'edit-news-section');
const saveUpdatedRanking = () => sendUpdateRequest('ranking', val('edit-ranking-id'), readRanking('edit-ranking'), 'edit-ranking-section');

async function sendUpdateRequest(type, id, data, sectionId) {
    try {
        const response = await apiFetch(`${DATA_URL}/${type}/${id}`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(data)
        });
        if (response.ok) {
            Swal.fire({ title: 'Güncellendi!', text: 'Kayıt başarıyla düzenlendi.', icon: 'success', timer: 1500, showConfirmButton: false, ...SWAL_THEME });
            closeEditSection(sectionId);
            fetchAllData();
        } else {
            Swal.fire({ title: 'Hata!', text: await readError(response), icon: 'error', ...SWAL_THEME });
        }
    } catch (error) {
        if (error.message !== 'unauthorized')
            Swal.fire({ title: 'Sunucu Hatası!', text: 'Bağlantı kurulamadı.', icon: 'error', ...SWAL_THEME });
    }
}

// ==========================================
// 7. YENİ VERİ EKLEME (POST)
// ==========================================
document.getElementById('eventForm').addEventListener('submit', (e) => {
    e.preventDefault();
    sendAddRequest('event', readEvent('add'), 'eventForm', 'event-status');
});

document.getElementById('blogForm').addEventListener('submit', (e) => {
    e.preventDefault();
    sendAddRequest('blog', readBlog('add'), 'blogForm', 'blog-status');
});

document.getElementById('newsForm').addEventListener('submit', (e) => {
    e.preventDefault();
    sendAddRequest('news', readNews('add'), 'newsForm', 'news-status');
});

document.getElementById('rankingForm').addEventListener('submit', (e) => {
    e.preventDefault();
    sendAddRequest('ranking', readRanking('add-rank'), 'rankingForm', 'rank-status');
});

async function sendAddRequest(type, data, formId, statusId) {
    const statusMsg = document.getElementById(statusId);
    statusMsg.innerText = 'Gönderiliyor...';
    statusMsg.style.color = '#f1c40f';

    try {
        const response = await apiFetch(`${DATA_URL}/${type}`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(data)
        });
        statusMsg.innerText = '';
        if (response.ok) {
            Swal.fire({ title: 'Eklendi!', text: 'Yeni kayıt başarıyla sisteme işlendi.', icon: 'success', timer: 1500, showConfirmButton: false, ...SWAL_THEME });
            document.getElementById(formId).reset();
            fetchAllData();
        } else {
            Swal.fire({ title: 'Hata!', text: await readError(response), icon: 'error', ...SWAL_THEME });
        }
    } catch (error) {
        statusMsg.innerText = '';
        if (error.message !== 'unauthorized')
            Swal.fire({ title: 'Sunucu Hatası!', text: 'Bağlantı kurulamadı.', icon: 'error', ...SWAL_THEME });
    }
}
