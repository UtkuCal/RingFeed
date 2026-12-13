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
