// Sınav çözme sayfası: geri sayım, AJAX cevap kaydı, soru gezinme, teslim.
// Kalan süre sunucudan (data-remaining) gelir; istemcinin mutlak saati kullanılmaz,
// yalnızca sayfa açıldığından beri geçen süre ölçülür. Asıl denetim her zaman sunucudadır.
(function () {
    'use strict';

    var root = document.getElementById('examRoot');
    if (!root) return;

    var saveUrl = root.dataset.saveUrl;
    var attemptId = parseInt(root.dataset.attemptId, 10);
    var total = parseInt(root.dataset.total, 10);
    var form = document.getElementById('submitForm');
    var token = form.querySelector('input[name="__RequestVerificationToken"]').value;

    var submitting = false;
    var pending = 0; // çalışmakta olan kayıt işleri

    // ---------- Yardımcılar ----------
    function sleep(ms) { return new Promise(function (r) { setTimeout(r, ms); }); }

    function showBanner(text) {
        var banner = document.getElementById('saveBanner');
        banner.textContent = text;
        banner.classList.remove('d-none');
    }

    function leaveTo(url) {
        submitting = true; // beforeunload uyarısı çıkmasın
        window.location.href = url;
    }

    // ---------- Geri sayım ----------
    var remaining = parseInt(root.dataset.remaining, 10);
    var loadedAt = Date.now();
    var lastElapsed = 0;
    var timerBox = document.getElementById('timer');
    var timerText = document.getElementById('timerText');

    function pad(n) { return n < 10 ? '0' + n : '' + n; }

    function formatTime(sec) {
        var h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
        return (h > 0 ? h + ':' + pad(m) : pad(m)) + ':' + pad(s);
    }

    function tick() {
        // Saat geriye alınsa bile süre geri sarmasın.
        lastElapsed = Math.max(lastElapsed, Date.now() - loadedAt);
        var left = Math.max(0, remaining - Math.floor(lastElapsed / 1000));

        timerText.textContent = formatTime(left);
        timerBox.classList.toggle('is-warning', left <= 300 && left > 60);
        timerBox.classList.toggle('is-danger', left <= 60);

        if (left <= 0 && !submitting) autoSubmit();
    }

    // ---------- Sorular ----------
    var questions = {};
    Array.prototype.forEach.call(document.querySelectorAll('.sp-question'), function (el) {
        var id = parseInt(el.dataset.questionId, 10);
        questions[id] = {
            id: id, el: el,
            stateEl: el.querySelector('[data-save-state]'),
            navEl: document.querySelector('[data-nav-for="' + id + '"]'),
            value: null, version: 0, sentVersion: 0, running: false
        };
    });

    function setState(q, kind, text) {
        q.stateEl.textContent = text;
        q.stateEl.className = 'sp-save-state is-' + kind;
    }

    function refreshProgress() {
        var answered = 0;
        Object.keys(questions).forEach(function (key) {
            var q = questions[key];
            var has = !!q.el.querySelector('input[type=radio]:checked');
            if (has) answered++;
            if (q.navEl) q.navEl.classList.toggle('is-answered', has);
        });
        document.getElementById('answeredCount').textContent = answered;
        return answered;
    }

    // ---------- Cevap kaydı (soru başına sıralı; ağ hatasında yeniden dener) ----------
    function queueSave(q, optionId) {
        q.value = optionId;
        q.version++;
        setState(q, 'saving', 'Kaydediliyor…');
        if (!q.running) runSaves(q);
    }

    async function runSaves(q) {
        q.running = true;
        pending++;
        try {
            while (q.sentVersion !== q.version) {
                var version = q.version, value = q.value;
                var outcome = await sendWithRetry(q, value, version);
                if (outcome === 'ok') q.sentVersion = version;
                else if (outcome === 'fatal') break;
                // 'superseded': daha yeni bir seçim var, döngü onu gönderir
            }
        } finally {
            q.running = false;
            pending--;
        }
    }

    async function sendWithRetry(q, optionId, version) {
        var attempt = 0;
        while (true) {
            if (q.version !== version) return 'superseded';

            try {
                var response = await fetch(saveUrl, {
                    method: 'POST',
                    credentials: 'same-origin',
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': token,
                        'X-Requested-With': 'XMLHttpRequest'
                    },
                    body: JSON.stringify({ attemptId: attemptId, questionId: q.id, optionId: optionId })
                });

                if (response.ok) {
                    if (q.version === version) setState(q, 'ok', 'Kaydedildi');
                    return 'ok';
                }

                var data = {};
                try { data = await response.json(); } catch (e) { /* gövde yok */ }

                // Sınav teslim edilmiş veya süresi dolmuş: sonuca git.
                if (response.status === 409 && data.resultUrl) { leaveTo(data.resultUrl); return 'fatal'; }

                if (response.status === 401 || response.status === 403) {
                    setState(q, 'error', 'Kaydedilemedi');
                    showBanner('Oturumunuz sona ermiş görünüyor. Cevaplarınız kaydedilemedi; lütfen yeniden giriş yapın.');
                    return 'fatal';
                }

                if (response.status >= 400 && response.status < 500) {
                    setState(q, 'error', 'Kaydedilemedi');
                    return 'fatal';
                }
                // 5xx: aşağıda yeniden denenir
            } catch (e) {
                // ağ hatası: yeniden denenir
            }

            attempt++;
            setState(q, 'retry', 'Kaydedilemedi, tekrar deneniyor…');
            await sleep(Math.min(1000 * Math.pow(2, attempt - 1), 10000));
        }
    }

    async function whenIdle(timeoutMs) {
        var waited = 0;
        while (pending > 0 && waited < timeoutMs) {
            await sleep(100);
            waited += 100;
        }
    }

    root.addEventListener('change', function (e) {
        var input = e.target;
        if (!input.matches('input[type=radio]')) return;
        var q = questions[parseInt(input.closest('.sp-question').dataset.questionId, 10)];
        refreshProgress();
        queueSave(q, parseInt(input.value, 10));
    });

    root.addEventListener('click', function (e) {
        var clear = e.target.closest('[data-clear]');
        if (clear) {
            var q = questions[parseInt(clear.closest('.sp-question').dataset.questionId, 10)];
            if (!q.el.querySelector('input[type=radio]:checked')) return;
            Array.prototype.forEach.call(q.el.querySelectorAll('input[type=radio]'), function (r) { r.checked = false; });
            refreshProgress();
            queueSave(q, null);
            return;
        }

        // Soru gezinme: ilgili soruya kaydır; mobilde paneli kapat.
        var nav = e.target.closest('.sp-qnav-btn');
        if (nav) {
            e.preventDefault();
            var target = document.getElementById('q-' + nav.dataset.navFor);
            if (target) target.scrollIntoView({ behavior: 'smooth', block: 'start' });
            var panel = document.getElementById('questionNav');
            var instance = window.bootstrap && bootstrap.Offcanvas.getInstance(panel);
            if (instance) instance.hide();
        }
    });

    // ---------- Teslim ----------
    async function submitNow(waitMs) {
        if (submitting) return;
        submitting = true;
        await whenIdle(waitMs);
        form.submit();
    }

    function autoSubmit() {
        document.getElementById('timeUpOverlay').classList.remove('d-none');
        submitNow(4000);
    }

    var modalEl = document.getElementById('finishModal');
    var modal = new bootstrap.Modal(modalEl);

    document.getElementById('finishButton').addEventListener('click', function () {
        var answered = refreshProgress();
        var empty = total - answered;
        document.getElementById('finishModalText').textContent = empty > 0
            ? empty + ' soruyu boş bıraktınız.'
            : 'Tüm soruları cevapladınız.';
        modal.show();
    });

    document.getElementById('confirmFinish').addEventListener('click', function () {
        this.disabled = true;
        submitNow(8000);
    });

    // Sayfadan yanlışlıkla ayrılma uyarısı (teslimde çıkmaz).
    window.addEventListener('beforeunload', function (e) {
        if (submitting) return;
        e.preventDefault();
        e.returnValue = '';
    });

    refreshProgress();
    tick();
    setInterval(tick, 250);
})();
