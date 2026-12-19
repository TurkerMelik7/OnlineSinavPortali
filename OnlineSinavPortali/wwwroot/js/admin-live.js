// Yönetici paneli canlı güncelleme (SignalR).
// Tüm admin sayfalarında yüklenir: bağlantı rozeti + toast bildirimleri. Sayfaya özgü bölümler
// (Dashboard, Canlı İzleme, Sınav Sonuçları) yalnızca ilgili öğeler sayfada varsa çalışır.
// Sunucudan gelen metinler DAİMA textContent ile yazılır (innerHTML kullanılmaz: XSS koruması).
(function () {
    'use strict';

    var badge = document.getElementById('liveBadge');
    if (!badge || !window.signalR) return;

    var BASE = badge.dataset.base || '/';
    var HUB_URL = badge.dataset.hubUrl || (BASE + 'hubs/admin');
    var TR = 'tr-TR';

    // ------------------------------------------------------------------
    // Yardımcılar
    // ------------------------------------------------------------------

    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = text;
        return node;
    }

    function icon(id) {
        var svgNs = 'http://www.w3.org/2000/svg';
        var svg = document.createElementNS(svgNs, 'svg');
        svg.setAttribute('class', 'ap-icon');
        var use = document.createElementNS(svgNs, 'use');
        use.setAttribute('href', '#' + id);
        svg.appendChild(use);
        return svg;
    }

    function pad(n) { return n < 10 ? '0' + n : String(n); }

    // Sunucu zamanları Türkiye saatindedir ve saat dilimi eki yoktur ("2026-12-19T14:32:11"):
    // tarayıcının saat dilimine çevrilmesin diye metin olarak ayrıştırılır.
    function parts(value) {
        var m = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2})(?::(\d{2}))?/.exec(value || '');
        return m ? { y: m[1], mo: m[2], d: m[3], h: m[4], mi: m[5], s: m[6] || '00' } : null;
    }
    function fmtDateTime(value) { var p = parts(value); return p ? p.d + '.' + p.mo + '.' + p.y + ' ' + p.h + ':' + p.mi : '-'; }
    function fmtTime(value) { var p = parts(value); return p ? p.h + ':' + p.mi : ''; }
    function fmtNumber(n) { return Number(n).toLocaleString(TR, { maximumFractionDigits: 1 }); }
    function fmtPercent(n) { return '%' + fmtNumber(n); }
    function url(path) { return BASE + path; }

    function nowClock() {
        var d = new Date();
        return pad(d.getHours()) + ':' + pad(d.getMinutes());
    }

    // ------------------------------------------------------------------
    // Toast (sağ altta, en fazla 3 tane, birkaç saniyede kaybolur)
    // ------------------------------------------------------------------

    var toastArea = document.getElementById('liveToastArea');
    var MAX_TOASTS = 3;
    var TOAST_MS = 6000;

    function dismiss(toast) {
        if (!toast.parentNode) return;
        toast.classList.add('is-leaving');
        setTimeout(function () { toast.remove(); }, 260);
    }

    function toast(message, kind, iconId) {
        if (!toastArea) return;
        while (toastArea.children.length >= MAX_TOASTS) toastArea.firstElementChild.remove();

        var node = el('div', 'ap-live-toast' + (kind ? ' is-' + kind : ''));
        node.setAttribute('role', 'status');
        node.appendChild(icon(iconId || 'i-pulse'));
        node.appendChild(el('div', null, message));
        toastArea.appendChild(node);
        setTimeout(function () { dismiss(node); }, TOAST_MS);
    }

    // ------------------------------------------------------------------
    // Bağlantı rozeti
    // ------------------------------------------------------------------

    function setState(state, text) {
        badge.classList.remove('is-live', 'is-connecting', 'is-off');
        badge.classList.add('is-' + state);
        badge.querySelector('.ap-live-text').textContent = text;
    }

    // ------------------------------------------------------------------
    // Olay metinleri
    // ------------------------------------------------------------------

    function submittedText(e) {
        var verdict = e.isPassed ? 'Geçti' : 'Kaldı';
        return e.isAutoSubmitted
            ? e.studentName + ', ' + e.examTitle + ' sınavında süre dolduğu için otomatik teslim edildi: ' + fmtPercent(e.percentage) + ' — ' + verdict
            : e.studentName + ', ' + e.examTitle + ' sınavını teslim etti: ' + fmtPercent(e.percentage) + ' — ' + verdict;
    }

    // ------------------------------------------------------------------
    // Dashboard: sayaçlar, canlı akış, son listeler
    // ------------------------------------------------------------------

    var counters = {
        studentCount: { id: 'statStudents', format: String },
        attemptCount: { id: 'statAttempts', format: String },
        inProgressStudentCount: { id: 'statInProgress', format: String },
        averagePercentage: { id: 'statAverage', format: fmtPercent }
    };

    function updateStats(stats) {
        Object.keys(counters).forEach(function (key) {
            var c = counters[key];
            var node = document.getElementById(c.id);
            if (!node || stats[key] === undefined) return;

            var text = c.format(stats[key]);
            if (node.textContent === text) return;
            node.textContent = text;

            var card = node.closest('.ap-stat');
            if (card) {                      // kısa vurgu animasyonu (tekrar tetiklenebilsin diye sınıf sıfırlanır)
                card.classList.remove('is-flash');
                void card.offsetWidth;
                card.classList.add('is-flash');
            }
        });
    }

    var FEED_MAX = 15;

    function addFeed(iconId, tone, text) {
        var feed = document.getElementById('liveFeed');
        if (!feed) return;

        var empty = document.getElementById('liveFeedEmpty');
        if (empty) empty.hidden = true;

        var li = el('li');
        var iconBox = el('span', 'ap-feed-icon' + (tone ? ' is-' + tone : ''));
        iconBox.appendChild(icon(iconId));
        li.appendChild(iconBox);
        li.appendChild(el('span', 'ap-feed-text', text));
        li.appendChild(el('span', 'ap-feed-time', nowClock()));
        feed.insertBefore(li, feed.firstChild);
        while (feed.children.length > FEED_MAX) feed.lastElementChild.remove();
    }

    function verdictBadge(isPassed) {
        return el('span', 'ap-badge ' + (isPassed ? 'is-pass' : 'is-fail'), isPassed ? 'Geçti' : 'Kaldı');
    }

    function prependRow(tbody, row, max) {
        var existing = tbody.querySelector('tr[data-attempt-id="' + row.dataset.attemptId + '"]');
        if (existing) existing.remove();
        row.classList.add('is-new');
        tbody.insertBefore(row, tbody.firstChild);
        while (tbody.children.length > max) tbody.lastElementChild.remove();
    }

    function addRecentSubmission(e) {
        var tbody = document.getElementById('recentSubmissions');
        if (!tbody) return;

        var row = el('tr');
        row.dataset.attemptId = e.attemptId;
        row.appendChild(el('td', 'ap-cell-title', e.studentName));
        row.appendChild(el('td', null, e.examTitle));
        row.appendChild(el('td', 'text-center text-nowrap', e.score + ' / ' + e.totalPoints + ' (' + fmtPercent(e.percentage) + ')'));
        var verdict = el('td');
        verdict.appendChild(verdictBadge(e.isPassed));
        row.appendChild(verdict);
        row.appendChild(el('td', 'text-nowrap text-muted', fmtDateTime(e.submittedAt)));
        prependRow(tbody, row, 8);

        var empty = document.getElementById('recentSubmissionsEmpty');
        if (empty) empty.hidden = true;
    }

    function addRecentStudent(e) {
        var list = document.getElementById('recentStudents');
        if (!list) return;

        var li = el('li');
        li.dataset.userId = e.userId;
        var left = el('span', 'ap-cell-title');
        var link = el('a', 'ap-link-plain', e.fullName);
        link.href = url('Admin/Users/Details/' + encodeURIComponent(e.userId));
        left.appendChild(link);
        left.appendChild(el('span', 'ap-cell-sub', e.userName));
        li.appendChild(left);
        li.appendChild(el('span', 'text-muted text-nowrap small', fmtDateTime(e.at)));
        list.insertBefore(li, list.firstChild);
        while (list.children.length > 6) list.lastElementChild.remove();

        var empty = document.getElementById('recentStudentsEmpty');
        if (empty) empty.hidden = true;
    }

    // ------------------------------------------------------------------
    // Canlı İzleme sayfası
    // ------------------------------------------------------------------

    var liveBody = document.getElementById('liveAttempts');
    var liveRows = {};        // attemptId -> { tr, deadlineAt (performance.now ölçeği), total, bar, text, countdown }
    var expiredTimer = null;

    function liveVisibility() {
        var count = Object.keys(liveRows).length;
        var wrap = document.getElementById('liveTableWrap');
        var empty = document.getElementById('liveEmpty');
        var chip = document.getElementById('liveCount');
        if (wrap) wrap.hidden = count === 0;
        if (empty) empty.hidden = count !== 0;
        if (chip) chip.textContent = count + ' öğrenci';
    }

    function setProgress(row, answered, total) {
        var pct = total > 0 ? Math.min(100, Math.round(answered * 100 / total)) : 0;
        row.total = total;
        row.bar.style.width = pct + '%';
        row.text.textContent = answered + '/' + total;
    }

    function upsertLive(item, highlight) {
        if (!liveBody) return;
        var row = liveRows[item.attemptId];

        if (!row) {
            var tr = el('tr');
            tr.dataset.attemptId = item.attemptId;

            var who = el('td', 'ap-cell-title');
            var link = el('a', 'ap-link-plain', item.studentName);
            link.href = url('Admin/Users/Details/' + encodeURIComponent(item.userId));
            who.appendChild(link);
            who.appendChild(el('span', 'ap-cell-sub', item.userName));
            tr.appendChild(who);

            tr.appendChild(el('td', null, item.examTitle));

            var progress = el('td');
            var meter = el('div', 'ap-meter');
            var track = el('span', 'ap-meter-track');
            var bar = el('span', 'ap-meter-fill');
            track.appendChild(bar);
            var text = el('span', 'ap-meter-text');
            meter.appendChild(track);
            meter.appendChild(text);
            progress.appendChild(meter);
            tr.appendChild(progress);

            var countTd = el('td', 'text-center');
            var countdown = el('span', 'ap-countdown');
            countTd.appendChild(countdown);
            tr.appendChild(countTd);

            tr.appendChild(el('td', 'text-nowrap text-muted', fmtTime(item.startedAt)));

            if (highlight) tr.classList.add('is-new');
            liveBody.insertBefore(tr, liveBody.firstChild);
            row = liveRows[item.attemptId] = { tr: tr, bar: bar, text: text, countdown: countdown, track: track, deadlineAt: 0, total: 0, done: false };
        }

        // Kalan süre sunucudan gelir; istemci kendi monotonik saatiyle geri sayar (saat farkından etkilenmez).
        row.deadlineAt = performance.now() + item.remainingSeconds * 1000;
        setProgress(row, item.answered, item.totalQuestions);
        tickRow(row);
        liveVisibility();
    }

    function formatRemaining(seconds) {
        var h = Math.floor(seconds / 3600);
        var m = Math.floor((seconds % 3600) / 60);
        var s = seconds % 60;
        return (h > 0 ? h + ':' + pad(m) : pad(m)) + ':' + pad(s);
    }

    function tickRow(row) {
        if (row.done) return;
        var left = Math.max(0, Math.ceil((row.deadlineAt - performance.now()) / 1000));
        row.countdown.textContent = left > 0 ? formatRemaining(left) : 'Süre doldu';
        row.countdown.classList.toggle('is-warn', left > 0 && left <= 300 && left > 60);
        row.countdown.classList.toggle('is-danger', left <= 60);
        if (left === 0) scheduleExpiredSync();
    }

    // Süresi biten ama teslim bildirimi gelmeyen (öğrenci sekmeyi kapattı) denemeleri sunucu kapatır;
    // listeyi yenilemek hem onları kapatır hem de listeden düşürür.
    function scheduleExpiredSync() {
        if (expiredTimer) return;
        expiredTimer = setTimeout(function () { expiredTimer = null; syncLive(); }, 5000);
    }

    function removeLive(attemptId) {
        var row = liveRows[attemptId];
        if (!row) return;
        row.tr.remove();
        delete liveRows[attemptId];
        liveVisibility();
    }

    function finishLive(e) {
        var row = liveRows[e.attemptId];
        if (!row) return;
        row.done = true;
        row.tr.classList.add('is-done');
        row.bar.style.width = '100%';
        row.text.textContent = 'Teslim edildi ' + fmtPercent(e.percentage);
        row.countdown.textContent = e.isPassed ? 'Geçti' : 'Kaldı';
        row.countdown.classList.remove('is-warn', 'is-danger');
        setTimeout(function () { removeLive(e.attemptId); }, 6000);
    }

    // Sunucudaki güncel listeyle eşitler (ilk yükleme sonrası bağlantı kopmaları ve süre bitişleri için).
    function syncLive() {
        if (!liveBody) return Promise.resolve();
        return fetch(url('Admin/Live/Data'), { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (items) {
                if (!items) return;
                var seen = {};
                items.forEach(function (item) { seen[item.attemptId] = true; upsertLive(item, false); });
                Object.keys(liveRows).forEach(function (id) {
                    if (!seen[id] && !liveRows[id].done) removeLive(id);
                });
            })
            .catch(function () { /* ağ hatası: bir sonraki olay/yeniden bağlanmada tekrar denenir */ });
    }

    if (liveBody) {
        var initial = document.getElementById('liveInitial');
        try { (JSON.parse(initial ? initial.textContent : '[]') || []).forEach(function (i) { upsertLive(i, false); }); }
        catch (err) { /* bozuk JSON: boş liste gösterilir, olaylarla dolar */ }
        liveVisibility();
        setInterval(function () { Object.keys(liveRows).forEach(function (id) { tickRow(liveRows[id]); }); }, 1000);
    }

    // ------------------------------------------------------------------
    // Sınav Sonuçları sayfası: yeni teslim en üste eklenir (filtresiz, 1. sayfa)
    // ------------------------------------------------------------------

    function addResultRow(e) {
        var tbody = document.getElementById('resultsBody');
        if (!tbody || tbody.dataset.live !== 'true') return;

        var row = el('tr');
        row.dataset.attemptId = e.attemptId;

        var who = el('td', 'ap-cell-title');
        var link = el('a', 'ap-link-plain', e.studentName);
        link.href = url('Admin/Users/Details/' + encodeURIComponent(e.userId));
        who.appendChild(link);
        who.appendChild(el('span', 'ap-cell-sub', e.userName));
        row.appendChild(who);

        var exam = el('td', null, e.examTitle);
        exam.appendChild(el('span', 'ap-cell-sub', e.categoryName || '-'));
        row.appendChild(exam);

        row.appendChild(el('td', 'text-center text-nowrap', e.score + ' / ' + e.totalPoints));
        row.appendChild(el('td', 'text-center text-nowrap', fmtPercent(e.percentage)));
        var verdict = el('td');
        verdict.appendChild(verdictBadge(e.isPassed));
        row.appendChild(verdict);
        row.appendChild(el('td', 'text-nowrap text-muted', fmtDateTime(e.startedAt)));
        row.appendChild(el('td', 'text-nowrap text-muted', fmtDateTime(e.submittedAt)));
        var status = el('td');
        status.appendChild(e.isAutoSubmitted
            ? el('span', 'ap-badge is-warn', 'Süre doldu (otomatik teslim)')
            : el('span', 'ap-badge is-off', 'Teslim edildi'));
        row.appendChild(status);

        var actions = el('td');
        var box = el('div', 'ap-actions');
        var detail = el('a', 'ap-icon-btn');
        detail.href = url('Admin/Results/Details/' + e.attemptId);
        detail.title = 'Cevapları incele';
        detail.setAttribute('aria-label', e.studentName + ' ' + e.examTitle + ' sonucunu incele');
        detail.appendChild(icon('i-eye'));
        box.appendChild(detail);
        actions.appendChild(box);
        row.appendChild(actions);

        prependRow(tbody, row, parseInt(tbody.dataset.pageSize, 10) || 20);
    }

    // Öğrenciye göre görünümde satır eklenmez; bunun yerine "Yeni sonuçlar var — yenile" bilgisi gösterilir.
    function showResultsStaleNotice() {
        var notice = document.getElementById('resultsStaleNotice');
        if (notice) notice.classList.remove('d-none');
    }

    // ------------------------------------------------------------------
    // Olay işleyicileri
    // ------------------------------------------------------------------

    var connection = new signalR.HubConnectionBuilder()
        .withUrl(HUB_URL)
        .withAutomaticReconnect([0, 2000, 5000, 10000, 20000, 30000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    connection.on('StudentRegistered', function (e) {
        toast('Yeni öğrenci kaydı: ' + e.fullName, 'success', 'i-user-plus');
        addFeed('i-user-plus', 'violet', 'Yeni öğrenci kaydı: ' + e.fullName + ' (' + e.userName + ')');
        addRecentStudent(e);
    });

    connection.on('ExamStarted', function (e) {
        toast(e.studentName + ', ' + e.examTitle + ' sınavına başladı', null, 'i-play');
        addFeed('i-play', null, e.studentName + ', ' + e.examTitle + ' sınavına başladı');
        upsertLive(e, true);
    });

    connection.on('AnswerProgress', function (e) {
        var row = liveRows[e.attemptId];
        if (row && !row.done) setProgress(row, e.answered, e.total);
    });

    connection.on('ExamSubmitted', function (e) {
        toast(submittedText(e), e.isPassed ? 'success' : 'danger', 'i-check');
        addFeed('i-check', e.isPassed ? 'green' : 'red', submittedText(e));
        addRecentSubmission(e);
        addResultRow(e);
        showResultsStaleNotice();
        finishLive(e);
    });

    connection.on('StatsChanged', updateStats);

    // ------------------------------------------------------------------
    // Bağlantı yaşam döngüsü
    // ------------------------------------------------------------------

    connection.onreconnecting(function () { setState('connecting', 'Yeniden bağlanıyor'); });
    connection.onreconnected(function () {
        setState('live', 'Canlı');
        syncLive();                      // bağlantı koptuğu sürede kaçırılan olaylar için
    });
    connection.onclose(function () {
        setState('off', 'Bağlantı yok');
        retryStart(10000);
    });

    function isAuthError(err) { return /\b40[13]\b|Unauthorized|Forbidden/i.test(String(err && err.message || err)); }

    function retryStart(delay) {
        setTimeout(start, delay);
    }

    function start() {
        setState('connecting', 'Bağlanıyor…');
        connection.start().then(function () {
            setState('live', 'Canlı');
            syncLive();
        }).catch(function (err) {
            if (isAuthError(err)) {
                // Oturum bitmiş ya da yetki yok: yeniden denemenin anlamı yok.
                setState('off', 'Oturum süresi doldu');
                badge.title = 'Oturumunuz sona erdi; sayfayı yenileyip yeniden giriş yapın.';
                return;
            }
            setState('off', 'Bağlantı yok');
            retryStart(5000);
        });
    }

    start();
})();
