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

// Şirket yönetimi: seçili şirket ve formun hangi kayıtla dolu olduğu
let companyMode = 'edit';          // 'edit' | 'new'
let selectedCompanyId = null;
let filledCompanyKey = null;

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
        renderCompanyManager();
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
async function deleteData(type, id, text = 'Bu kaydı kalıcı olarak sileceksin!') {
    const result = await Swal.fire({
        title: 'Emin misin?',
        text,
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
            const body = await response.json().catch(() => ({}));
            Swal.fire({ title: 'Silindi!', text: body.message || 'Kayıt başarıyla silindi.', icon: 'success', timer: 1800, showConfirmButton: false, ...SWAL_THEME });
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
    if (type === 'champion') return editChampion(id);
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
        document.getElementById('edit-news-upload-status').innerText = '';
        updateImagePreview('edit');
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
            if (sectionId) closeEditSection(sectionId);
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

// ==========================================
// 8. ŞİRKET / ŞAMPİYONLUK / KADRO YÖNETİMİ
// ==========================================
const currentCompany = () => allCompanies.find(c => c.id === selectedCompanyId) ?? null;

function renderCompanyManager(forceForm = false) {
    if (companyMode === 'edit' && !currentCompany()) selectedCompanyId = allCompanies[0]?.id ?? null;
    const company = companyMode === 'edit' ? currentCompany() : null;

    const picker = document.getElementById('company-picker');
    picker.innerHTML = (companyMode === 'new' ? '<option value="" selected>Yeni şirket ekleniyor…</option>' : '') +
        allCompanies.map(c => `<option value="${Number(c.id)}">${escapeHtml(c.name)} — ${escapeHtml(c.fullName)}</option>`).join('');
    if (company) picker.value = String(company.id);

    // Form yalnızca başka bir şirkete geçilince yeniden doldurulur: şampiyon/kadro eklerken
    // kaydedilmemiş bilgi değişiklikleri silinmesin.
    const key = company ? `edit-${company.id}` : 'new';
    if (forceForm || key !== filledCompanyKey) {
        fillCompanyForm(company);
        filledCompanyKey = key;
    }

    document.getElementById('company-details').style.display = company ? 'block' : 'none';
    document.getElementById('company-delete-btn').style.display = company ? 'inline-flex' : 'none';
    if (company) {
        renderChampionList(company);
        renderRosterList(company);
    }
}

function fillCompanyForm(company) {
    const s = company?.socials || {};
    setValues({
        'company-name': company?.name, 'company-fullname': company?.fullName, 'company-founded': company?.founded,
        'company-owner': company?.owner, 'company-description': company?.description,
        'company-website': s.website, 'company-youtube': s.youtube, 'company-instagram': s.instagram, 'company-x': s.x
    });
    document.getElementById('company-form-title').innerText = company ? `Şirket Bilgileri — ${company.name}` : 'Yeni Şirket';
    document.getElementById('company-save-btn').innerText = company ? 'Bilgileri Kaydet' : 'Şirketi Ekle';
}

function renderChampionList(company) {
    const champions = company.champions || [];
    document.getElementById('admin-champion-list').innerHTML = champions.length
        ? champions.map(ch => listItem('champion', ch.id, `<strong>${escapeHtml(ch.title)}</strong> — ${escapeHtml(ch.holder)}`)).join('')
        : '<li class="data-item">Henüz şampiyonluk yok.</li>';
}

function renderRosterList(company) {
    const roster = company.roster || [];
    document.getElementById('roster-count').innerText = `(${roster.length})`;
    document.getElementById('admin-roster-list').innerHTML = roster.length
        ? roster.map(r => `
            <span class="roster-chip">
                <button type="button" class="chip-name" data-roster-edit="${Number(r.id)}" aria-label="${escapeHtml(r.name)}: düzenle veya taşı">${escapeHtml(r.name)}</button>
                <button type="button" class="chip-remove" data-roster-remove="${Number(r.id)}" aria-label="${escapeHtml(r.name)}: kadrodan çıkar">&times;</button>
            </span>`).join('')
        : '<span class="field-hint" style="margin:0">Kadro boş.</span>';
}

function readCompany() {
    const opt = id => val(id).trim() || null;
    return {
        name: val('company-name'), fullName: val('company-fullname'), founded: num('company-founded') || 0,
        owner: val('company-owner'), description: val('company-description'),
        socials: { website: opt('company-website'), youtube: opt('company-youtube'), instagram: opt('company-instagram'), x: opt('company-x') }
    };
}

// JSON gönderir; başarılıysa cevap gövdesini, değilse null döner (hatayı kullanıcıya gösterir).
async function submitJson(method, path, data) {
    try {
        const response = await apiFetch(`${DATA_URL}/${path}`, {
            method,
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(data)
        });
        if (response.ok) return await response.json().catch(() => ({}));
        Swal.fire({ title: 'Hata!', text: await readError(response), icon: 'error', ...SWAL_THEME });
    } catch (error) {
        if (error.message !== 'unauthorized')
            Swal.fire({ title: 'Sunucu Hatası!', text: 'Bağlantı kurulamadı.', icon: 'error', ...SWAL_THEME });
    }
    return null;
}

function showSaved(text) {
    Swal.fire({ title: 'Kaydedildi!', text, icon: 'success', timer: 1800, showConfirmButton: false, ...SWAL_THEME });
}

document.getElementById('company-picker').addEventListener('change', (e) => {
    if (!e.target.value) return;
    companyMode = 'edit';
    selectedCompanyId = Number(e.target.value);
    renderCompanyManager();
});

document.getElementById('new-company-btn').addEventListener('click', () => {
    companyMode = 'new';
    renderCompanyManager();
    document.getElementById('company-name').focus();
});

document.getElementById('companyForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const isNew = companyMode === 'new';
    const body = await submitJson(isNew ? 'POST' : 'PUT', isNew ? 'company' : `company/${selectedCompanyId}`, readCompany());
    if (!body) return;
    if (isNew) {
        companyMode = 'edit';
        selectedCompanyId = body.id;
    }
    filledCompanyKey = null;      // kaydedilen hâli sunucudan tekrar doldur
    showSaved(body.message);
    fetchAllData();
});

document.getElementById('company-delete-btn').addEventListener('click', () => {
    const c = currentCompany();
    if (!c) return;
    deleteData('company', c.id,
        `${c.name} şirketi, ${c.champions?.length ?? 0} şampiyonluk ve ${c.roster?.length ?? 0} kadro kaydıyla birlikte kalıcı olarak silinecek.`);
});

document.getElementById('championForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const body = await submitJson('POST', 'champion', {
        companyId: selectedCompanyId, title: val('add-champion-title'), holder: val('add-champion-holder')
    });
    if (!body) return;
    e.target.reset();
    showSaved(body.message);
    fetchAllData();
});

// Kemer el değiştirdiğinde: adı ve sahibini tek pencerede düzenle
async function editChampion(id) {
    const ch = currentCompany()?.champions.find(x => x.id === id);
    if (!ch) return;
    const { value } = await Swal.fire({
        title: 'Şampiyonluğu düzenle',
        html: `
            <label for="swal-champion-title" class="swal-label">Kemer adı</label>
            <input id="swal-champion-title" class="swal2-input" maxlength="100" value="${escapeHtml(ch.title)}">
            <label for="swal-champion-holder" class="swal-label">Şampiyon</label>
            <input id="swal-champion-holder" class="swal2-input" maxlength="150" value="${escapeHtml(ch.holder)}">`,
        focusConfirm: false,
        didOpen: () => document.getElementById('swal-champion-holder').select(),
        showCancelButton: true, confirmButtonText: 'Kaydet', cancelButtonText: 'İptal',
        preConfirm: () => ({
            companyId: selectedCompanyId,
            title: document.getElementById('swal-champion-title').value,
            holder: document.getElementById('swal-champion-holder').value
        }),
        ...SWAL_THEME
    });
    if (value) sendUpdateRequest('champion', id, value, null);
}

document.getElementById('rosterForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    const names = val('add-roster-names').split(/[,\n]/).map(n => n.trim()).filter(Boolean);
    if (!names.length) return;
    const body = await submitJson('POST', 'roster', { companyId: selectedCompanyId, names });
    if (!body) return;
    e.target.reset();
    showSaved(body.message);
    fetchAllData();
});

document.getElementById('admin-roster-list').addEventListener('click', (e) => {
    const editBtn = e.target.closest('[data-roster-edit]');
    const removeBtn = e.target.closest('[data-roster-remove]');
    const id = Number((editBtn || removeBtn)?.dataset.rosterEdit ?? (editBtn || removeBtn)?.dataset.rosterRemove);
    const member = currentCompany()?.roster.find(r => r.id === id);
    if (!member) return;
    if (removeBtn) deleteData('roster', id, `${member.name} kadrodan çıkarılacak.`);
    else editRoster(member);
});

// İsim düzeltme ya da başka şirkete transfer
async function editRoster(member) {
    const options = allCompanies
        .map(c => `<option value="${Number(c.id)}" ${c.id === selectedCompanyId ? 'selected' : ''}>${escapeHtml(c.name)}</option>`)
        .join('');
    const { value } = await Swal.fire({
        title: 'Kadro kaydını düzenle',
        html: `
            <label for="swal-roster-name" class="swal-label">Ad</label>
            <input id="swal-roster-name" class="swal2-input" maxlength="100" value="${escapeHtml(member.name)}">
            <label for="swal-roster-company" class="swal-label">Şirket (transfer için değiştir)</label>
            <select id="swal-roster-company" class="swal2-select">${options}</select>`,
        focusConfirm: false,
        showCancelButton: true, confirmButtonText: 'Kaydet', cancelButtonText: 'İptal',
        preConfirm: () => ({
            name: document.getElementById('swal-roster-name').value,
            companyId: Number(document.getElementById('swal-roster-company').value)
        }),
        ...SWAL_THEME
    });
    if (value) sendUpdateRequest('roster', member.id, value, null);
}

// ==========================================
// 9. HABER GÖRSELİ YÜKLEME
// ==========================================
const UPLOAD_URL = `${API_BASE}/upload/image`;
const IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp'];
const IMAGE_MAX_SIDE = 1600;               // px: manşet kartı için yeterli, dosya boyutu düşük
const IMAGE_MAX_BYTES = 5 * 1024 * 1024;   // sunucudaki sınırla aynı

// Önizleme ve "Görseli kaldır" düğmesi, görsel alanının değerine göre güncellenir
function updateImagePreview(prefix) {
    const value = val(`${prefix}-news-image`).trim();
    const url = resolveMediaUrl(value);
    const preview = document.getElementById(`${prefix}-news-preview`);
    preview.hidden = !url;
    if (url) preview.src = url;
    else preview.removeAttribute('src');
    document.querySelector(`[data-clear-target="${prefix}"]`).hidden = !value;
}

// Tarayıcıda küçültüp yeniden kodlar: dosya boyutu düşer, EXIF (konum, cihaz) bilgileri silinir.
// Sunucu kendi kontrollerini bundan bağımsız olarak yine yapar.
async function prepareImage(file) {
    let bitmap;
    try {
        bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
    } catch {
        throw new Error('Görsel okunamadı. Dosya bozuk olabilir.');
    }
    const scale = Math.min(1, IMAGE_MAX_SIDE / Math.max(bitmap.width, bitmap.height));
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(bitmap.width * scale));
    canvas.height = Math.max(1, Math.round(bitmap.height * scale));
    canvas.getContext('2d').drawImage(bitmap, 0, 0, canvas.width, canvas.height);
    bitmap.close?.();

    const encode = type => new Promise(resolve => canvas.toBlob(resolve, type, 0.85));
    // PNG saydamlığı korunur; fotoğraflar (ve sınırı aşan PNG'ler) JPEG'e çevrilir
    let type = file.type === 'image/png' ? 'image/png' : 'image/jpeg';
    let blob = await encode(type);
    if (blob && type === 'image/png' && blob.size > IMAGE_MAX_BYTES) {
        type = 'image/jpeg';
        blob = await encode(type);
    }
    if (!blob) throw new Error('Görsel işlenemedi.');
    return { blob, name: type === 'image/png' ? 'gorsel.png' : 'gorsel.jpg' };
}

async function uploadNewsImage(prefix, file) {
    const status = document.getElementById(`${prefix}-news-upload-status`);
    const button = document.querySelector(`[data-upload-target="${prefix}"]`);
    if (!IMAGE_TYPES.includes(file.type)) {
        Swal.fire({ title: 'Desteklenmeyen dosya', text: 'Yalnızca JPEG, PNG veya WebP görseller yüklenebilir.', icon: 'error', ...SWAL_THEME });
        return;
    }

    button.disabled = true;
    status.innerText = 'Görsel hazırlanıyor...';
    try {
        const { blob, name } = await prepareImage(file);
        if (blob.size > IMAGE_MAX_BYTES) throw new Error('Görsel küçültüldükten sonra da 5 MB\'tan büyük.');

        status.innerText = 'Yükleniyor...';
        const form = new FormData();
        form.append('file', blob, name);
        const response = await apiFetch(UPLOAD_URL, { method: 'POST', body: form });   // Content-Type'ı tarayıcı belirler
        if (!response.ok) throw new Error(await readError(response));

        const body = await response.json();
        document.getElementById(`${prefix}-news-image`).value = body.path;
        updateImagePreview(prefix);
        status.innerText = 'Görsel yüklendi. Kaydetmeyi unutma.';
    } catch (error) {
        status.innerText = '';
        if (error.message !== 'unauthorized') {
            const text = error instanceof TypeError ? 'Sunucuya bağlanılamadı.' : error.message;
            Swal.fire({ title: 'Görsel yüklenemedi', text, icon: 'error', ...SWAL_THEME });
        }
    } finally {
        button.disabled = false;
    }
}

['add', 'edit'].forEach(prefix => {
    const fileInput = document.getElementById(`${prefix}-news-file`);
    document.querySelector(`[data-upload-target="${prefix}"]`).addEventListener('click', () => fileInput.click());
    fileInput.addEventListener('change', () => {
        const file = fileInput.files[0];
        fileInput.value = '';   // aynı dosya tekrar seçilebilsin
        if (file) uploadNewsImage(prefix, file);
    });
    document.querySelector(`[data-clear-target="${prefix}"]`).addEventListener('click', () => {
        document.getElementById(`${prefix}-news-image`).value = '';
        document.getElementById(`${prefix}-news-upload-status`).innerText = '';
        updateImagePreview(prefix);
    });
    document.getElementById(`${prefix}-news-image`).addEventListener('input', () => updateImagePreview(prefix));
    // Kırık bir adres yapıştırılırsa önizleme gizlensin
    document.getElementById(`${prefix}-news-preview`).addEventListener('error', e => { e.target.hidden = true; });
});

// Haber eklendikten sonra form sıfırlanınca önizleme de temizlensin
document.getElementById('newsForm').addEventListener('reset', () => setTimeout(() => {
    document.getElementById('add-news-upload-status').innerText = '';
    updateImagePreview('add');
}));
