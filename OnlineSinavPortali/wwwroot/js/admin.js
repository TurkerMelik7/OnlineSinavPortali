// Yönetim paneli: silme onay penceresi (AJAX değil; onaydan sonra normal POST formu gönderilir)
document.addEventListener('click', function (e) {
    var btn = e.target.closest('[data-delete-url]');
    if (!btn) return;

    var modal = document.getElementById('deleteModal');
    if (!modal) return;

    modal.querySelector('form').setAttribute('action', btn.dataset.deleteUrl);
    modal.querySelector('[data-delete-name]').textContent = btn.dataset.deleteName || '';
    modal.querySelector('[data-delete-note]').textContent = btn.dataset.deleteNote || '';
    bootstrap.Modal.getOrCreateInstance(modal).show();
});

// ---------------------------------------------------------------------------
// AJAX: sınav aktif/pasif durumunu sayfayı yenilemeden değiştirme (Fetch API)
// ---------------------------------------------------------------------------

// Ekranın köşesinde Türkçe bildirim gösterir, 4 saniye sonra kaldırır.
function showToast(message, type) {
    var area = document.getElementById('toastArea');
    if (!area) return;

    var toast = document.createElement('div');
    toast.className = 'ap-toast is-' + type;   // is-success veya is-danger
    toast.textContent = message;               // textContent: HTML olarak yorumlanmaz (XSS koruması)
    area.appendChild(toast);
    setTimeout(function () { toast.remove(); }, 4000);
}

// Sunucudan gelen yeni duruma göre satırdaki rozet ve düğmeyi günceller.
function updateExamRow(form, isActive) {
    var row = form.closest('tr');
    var badge = row.querySelector('[data-status-badge]');
    var button = form.querySelector('[data-toggle-button]');
    var label = isActive ? 'Pasif yap' : 'Aktif yap';   // düğme bir sonraki işlemi anlatır

    badge.textContent = isActive ? 'Aktif' : 'Pasif';
    badge.classList.toggle('is-on', isActive);
    badge.classList.toggle('is-off', !isActive);

    button.title = label;
    button.setAttribute('aria-label', label);
}

document.addEventListener('submit', async function (e) {
    var form = e.target.closest('form[data-ajax-toggle]');
    if (!form) return;

    e.preventDefault();                                  // normal form gönderimini (sayfa yenileme) engelle
    var button = form.querySelector('[data-toggle-button]');
    var token = form.querySelector('input[name="__RequestVerificationToken"]').value;

    button.disabled = true;                              // işlem sürerken çift tıklamayı engelle
    button.classList.add('is-loading');

    try {
        var response = await fetch(form.action, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': token,       // antiforgery belirteci
                'X-Requested-With': 'XMLHttpRequest'     // sunucuya "bu bir AJAX isteği" der
            }
        });

        if (response.ok) {
            var result = await response.json();
            updateExamRow(form, result.isActive);
            showToast(result.message, 'success');
        } else if (response.status === 401 || response.status === 403) {
            showToast('Oturumunuz sona erdi. Lütfen yeniden giriş yapın.', 'danger');
        } else if (response.status === 400) {
            showToast('Güvenlik doğrulaması başarısız oldu. Sayfayı yenileyip tekrar deneyin.', 'danger');
        } else if (response.status === 404) {
            showToast(form.dataset.notFound || 'Kayıt bulunamadı. Silinmiş olabilir; sayfayı yenileyin.', 'danger');
        } else if (response.status === 409) {
            // İş kuralı reddi (örn. kendini pasife alma): sunucunun Türkçe mesajı gösterilir.
            var conflict = await response.json().catch(function () { return {}; });
            showToast(conflict.message || 'Bu işlem yapılamaz.', 'danger');
        } else {
            showToast('İşlem sırasında bir hata oluştu. Lütfen tekrar deneyin.', 'danger');
        }
    } catch (err) {
        showToast('Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.', 'danger');
    } finally {
        button.disabled = false;                         // başarılı da olsa hatalı da olsa düğmeyi geri aç
        button.classList.remove('is-loading');
    }
});

// ---------- Sonuçlar (öğrenciye göre): grup başlığına tıklayınca aç/kapat, "Tümünü aç / kapat" ----------
(function () {
    var container = document.getElementById('resultGroups');
    if (!container) return;

    var toggleAll = document.getElementById('groupsToggleAll');
    var panels = Array.prototype.slice.call(container.querySelectorAll('[data-group-panel]'));

    function instance(panel) { return bootstrap.Collapse.getOrCreateInstance(panel, { toggle: false }); }

    // Başlığın boş bir yerine tıklamak da grubu açar/kapatır (bağlantı ve düğme kendi işini yapar).
    container.addEventListener('click', function (e) {
        var head = e.target.closest('[data-group-head]');
        if (!head || e.target.closest('a, button')) return;
        instance(head.nextElementSibling).toggle();
    });

    function refreshLabel() {
        if (!toggleAll) return;
        var anyClosed = panels.some(function (p) { return !p.classList.contains('show'); });
        toggleAll.textContent = anyClosed ? toggleAll.dataset.openText : toggleAll.dataset.closeText;
    }

    if (toggleAll) {
        toggleAll.addEventListener('click', function () {
            var open = panels.some(function (p) { return !p.classList.contains('show'); });
            panels.forEach(function (p) { var c = instance(p); if (open) c.show(); else c.hide(); });
        });
        panels.forEach(function (p) {
            p.addEventListener('shown.bs.collapse', refreshLabel);
            p.addEventListener('hidden.bs.collapse', refreshLabel);
        });
        refreshLabel();
    }
})();
