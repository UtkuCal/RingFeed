// Ortak yardımcılar (index.html ve admin.html tarafından kullanılır).

// API'den gelen metni HTML'e basmadan önce zararsız hale getirir.
// Böylece başlığa "<script>" veya "<img onerror=...>" yazılsa bile çalışmaz, düz metin görünür.
function escapeHtml(value) {
    return String(value ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

// Sadece http/https adreslerine izin verir ("javascript:" gibi tehlikeli şemaları engeller).
// Geçersizse boş string döner. Dönen değer HTML niteliği (attribute) içinde kullanılmaya hazırdır.
function safeUrl(value) {
    try {
        const url = new URL(String(value ?? ''));
        return (url.protocol === 'http:' || url.protocol === 'https:') ? escapeHtml(url.href) : '';
    } catch {
        return '';
    }
}

// Haber görseli adresi: tam http(s) adresi ya da API'ye yüklenmiş göreli yol (/uploads/...).
// Göreli yollar config.js'teki API adresine göre tamamlanır; böylece veritabanında sunucu adresi tutulmaz.
// Ham (kaçırılmamış) adresi ya da geçersizse '' döner: img.src gibi DOM özelliklerine atamak için.
function resolveMediaUrl(value) {
    const raw = String(value ?? '').trim();
    if (!raw) return '';
    try {
        const base = window.RINGFEED_CONFIG?.API_BASE ?? window.location.href;
        const url = raw.startsWith('/uploads/') ? new URL(raw, base) : new URL(raw);
        return (url.protocol === 'http:' || url.protocol === 'https:') ? url.href : '';
    } catch {
        return '';
    }
}

// HTML niteliği (attribute) içinde kullanılmaya hazır hâli
function mediaUrl(value) {
    return escapeHtml(resolveMediaUrl(value));
}
