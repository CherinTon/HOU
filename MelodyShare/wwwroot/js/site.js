/* =========================================================================
   MelodyShare — JavaScript phía client
   - Fetch API kèm token chống giả mạo (CSRF) cho mọi request POST
   - Trình phát nhạc có hàng đợi, lưu trạng thái trong sessionStorage
   - Các thao tác AJAX: yêu thích, playlist, bình luận, báo cáo, kiểm duyệt, phân quyền
   ========================================================================= */
(function () {
    'use strict';

    const $ = (sel, root = document) => root.querySelector(sel);
    const $$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));
    const csrf = () => $('meta[name="csrf-token"]')?.content ?? '';
    const signedIn = () => $('#player')?.dataset.signedIn === '1';
    const PLAYER_STORE = 'melodyshare.player';
    let loggingOut = false;
    // Đăng xuất thì xoá hàng đợi đã lưu (máy dùng chung không lộ bài người trước đang nghe).
    document.addEventListener('submit', e => {
        if (e.target.action?.includes('/Account/Logout')) {
            loggingOut = true;
            sessionStorage.removeItem(PLAYER_STORE);
        }
    }, true);

    // ---------------------------------------------------------------------
    // Thông báo (toast)
    // ---------------------------------------------------------------------
    function toast(message, kind = 'success') {
        const stack = $('#toastStack');
        if (!stack || !message) return;
        const icons = { success: 'bi-check-circle-fill', error: 'bi-exclamation-circle-fill', info: 'bi-info-circle-fill' };
        const el = document.createElement('div');
        el.className = `ms-toast ${kind}`;
        el.setAttribute('role', 'status');
        const icon = document.createElement('i');
        icon.className = `bi ${icons[kind] ?? icons.info}`;
        const text = document.createElement('div');
        text.textContent = message;               // textContent => không chèn HTML (chống XSS)
        el.append(icon, text);
        stack.append(el);
        setTimeout(() => { el.classList.add('hide'); setTimeout(() => el.remove(), 300); }, 3800);
    }

    // ---------------------------------------------------------------------
    // Fetch API: tự gắn header CSRF + X-Requested-With, xử lý 401/403 thống nhất
    // ---------------------------------------------------------------------
    async function request(url, { method = 'GET', data = null, expect = 'json' } = {}) {
        const options = {
            method,
            headers: { 'X-Requested-With': 'XMLHttpRequest' },
            credentials: 'same-origin'
        };
        if (method !== 'GET') {
            options.headers['RequestVerificationToken'] = csrf();
            if (data instanceof FormData) {
                options.body = data;
            } else if (data) {
                options.body = new URLSearchParams(data);
            }
        } else if (data) {
            url += (url.includes('?') ? '&' : '?') + new URLSearchParams(data).toString();
        }

        const res = await fetch(url, options);
        if (res.status === 401) {
            location.href = '/Account/Login?returnUrl=' + encodeURIComponent(location.pathname + location.search);
            throw new Error('unauthorized');
        }
        const type = res.headers.get('content-type') ?? '';
        const body = type.includes('application/json') ? await res.json() : await res.text();
        if (!res.ok) {
            const message = (body && body.message) || (res.status === 403 ? 'Bạn không có quyền thực hiện thao tác này.' : 'Có lỗi xảy ra, vui lòng thử lại.');
            toast(message, 'error');
            const err = new Error(message);
            err.status = res.status;
            throw err;
        }
        return body;
    }
    const post = (url, data) => request(url, { method: 'POST', data });
    const getHtml = (url, data) => request(url, { data, expect: 'html' });

    const debounce = (fn, ms = 300) => { let t; return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); }; };
    const fmtTime = s => { s = Math.max(0, Math.floor(s || 0)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`; };
    const compact = n => n >= 1e6 ? (n / 1e6).toFixed(1).replace('.0', '') + 'M' : n >= 1e3 ? (n / 1e3).toFixed(1).replace('.0', '') + 'K' : String(n);

    function requireLogin() {
        if (signedIn()) return true;
        location.href = '/Account/Login?returnUrl=' + encodeURIComponent(location.pathname + location.search);
        return false;
    }

    // ---------------------------------------------------------------------
    // Hộp thoại xác nhận (thay cho confirm() mặc định)
    // ---------------------------------------------------------------------
    function confirmDialog(message, okText = 'Xác nhận', danger = true) {
        return new Promise(resolve => {
            let modalEl = $('#confirmModal');
            if (!modalEl) {
                modalEl = document.createElement('div');
                modalEl.className = 'modal fade';
                modalEl.id = 'confirmModal';
                modalEl.tabIndex = -1;
                modalEl.innerHTML = `
                    <div class="modal-dialog modal-dialog-centered"><div class="modal-content">
                        <div class="modal-body p-4 d-flex gap-3">
                            <i class="bi bi-exclamation-triangle-fill text-warning fs-3"></i>
                            <div><h5 class="mb-1">Bạn chắc chắn?</h5><div class="js-msg text-body-secondary"></div></div>
                        </div>
                        <div class="modal-footer">
                            <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Huỷ</button>
                            <button type="button" class="btn js-ok"></button>
                        </div>
                    </div></div>`;
                document.body.append(modalEl);
            }
            $('.js-msg', modalEl).textContent = message;
            const ok = $('.js-ok', modalEl);
            ok.textContent = okText;
            ok.className = `btn js-ok ${danger ? 'btn-danger' : 'btn-primary'}`;
            const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
            let confirmed = false;
            ok.onclick = () => { confirmed = true; modal.hide(); };
            modalEl.addEventListener('hidden.bs.modal', () => resolve(confirmed), { once: true });
            modal.show();
        });
    }

    document.addEventListener('submit', async e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.dataset.confirm || form.dataset.confirmed) return;
        e.preventDefault();
        if (await confirmDialog(form.dataset.confirm, 'Xoá')) {
            form.dataset.confirmed = '1';
            form.submit();
        }
    });

    // ---------------------------------------------------------------------
    // Giao diện sáng / tối (cookie lưu ở server qua Fetch) + menu trên mobile
    // ---------------------------------------------------------------------
    $('#themeToggle')?.addEventListener('click', async () => {
        const root = document.documentElement;
        const next = root.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        root.setAttribute('data-bs-theme', next);
        $('#themeToggle i').className = `bi ${next === 'dark' ? 'bi-sun' : 'bi-moon-stars'}`;
        try { await post('/Home/SetTheme', { theme: next }); } catch { /* bỏ qua */ }
        document.dispatchEvent(new CustomEvent('ms:theme', { detail: next }));
    });
    $$('[data-toggle-sidebar]').forEach(b => b.addEventListener('click', () => document.body.classList.toggle('sidebar-open')));

    async function loadModerationBadge() {
        const badge = $('#moderationBadge');
        if (!badge) return;
        try {
            const { count } = await request('/Moderation/Badge');
            badge.textContent = count;
            badge.classList.toggle('d-none', !count);
        } catch { /* bỏ qua */ }
    }

    // =====================================================================
    // TRÌNH PHÁT NHẠC
    // =====================================================================
    const Player = (() => {
        const audio = $('#audio');
        if (!audio) return null;
        const el = {
            root: $('#player'), cover: $('#playerCover'), title: $('#playerTitle'), artist: $('#playerArtist'),
            play: $('#btnPlay'), prev: $('#btnPrev'), next: $('#btnNext'), shuffle: $('#btnShuffle'), repeat: $('#btnRepeat'),
            seek: $('#seek'), cur: $('#timeCurrent'), total: $('#timeTotal'), fav: $('#btnPlayerFav'), volume: $('#volume')
        };
        const STORE = PLAYER_STORE;
        const pageTitle = document.title;
        let queue = [], index = -1, shuffle = false, repeat = 'off';   // repeat: off | all | one
        let listened = 0, lastTick = 0, counted = false, seeking = false;

        const current = () => queue[index];

        function setRange(input, pct) { input.style.setProperty('--p', `${pct}%`); }

        function save() {
            if (loggingOut) return;
            try {
                sessionStorage.setItem(STORE, JSON.stringify({ queue, index, shuffle, repeat, time: audio.currentTime || 0, volume: audio.volume }));
            } catch { /* bộ nhớ đầy */ }
        }

        function highlight() {
            $$('.is-playing').forEach(x => x.classList.remove('is-playing'));
            const song = current();
            if (!song) return;
            $$(`[data-song][data-song-id="${song.id}"]`).forEach(x => x.classList.add('is-playing'));
        }

        function renderTrack() {
            const song = current();
            if (!song) return;
            el.title.textContent = song.title;
            el.title.href = song.url;
            el.artist.textContent = song.artist;
            el.cover.innerHTML = '';
            if (song.cover) {
                const img = new Image();
                img.src = song.cover;
                img.alt = '';
                el.cover.append(img);
            } else {
                const gen = document.createElement('div');
                gen.className = 'cover-gen';
                gen.style.setProperty('--c', song.color || '#8b5cf6');
                gen.style.setProperty('--hue', song.hue || 260);
                const span = document.createElement('span');
                span.textContent = song.initials || '♪';
                gen.append(span);
                el.cover.append(gen);
            }
            el.play.disabled = false;
            el.fav.disabled = !signedIn();
            setFavIcon(song.fav);
            highlight();
        }

        function setFavIcon(on) {
            el.fav.classList.toggle('on', !!on);
            el.fav.classList.toggle('js-fav', true);
            el.fav.innerHTML = `<i class="bi ${on ? 'bi-heart-fill' : 'bi-heart'}"></i>`;
        }

        function load(i, autoplay = true, startAt = 0) {
            if (i < 0 || i >= queue.length) return;
            index = i;
            listened = 0; counted = false; lastTick = 0;
            audio.src = queue[index].src;
            renderTrack();
            if (startAt) {
                audio.addEventListener('loadedmetadata', () => { audio.currentTime = startAt; }, { once: true });
            }
            if (autoplay) {
                audio.play().catch(() => toast('Không phát được bài hát này.', 'error'));
            }
            save();
        }

        function playList(songs, startIndex = 0, opts = {}) {
            if (!songs.length) return;
            queue = songs.slice();
            if (opts.shuffle) {
                shuffle = true;
                el.shuffle.classList.add('active');
                for (let i = queue.length - 1; i > 0; i--) {
                    const j = Math.floor(Math.random() * (i + 1));
                    [queue[i], queue[j]] = [queue[j], queue[i]];
                }
                startIndex = 0;
            }
            load(startIndex);
        }

        function toggle() {
            if (!current()) return;
            if (audio.paused) audio.play().catch(() => { }); else audio.pause();
        }

        function nextIndex(step) {
            if (!queue.length) return -1;
            if (shuffle && step > 0 && queue.length > 1) {
                let r;
                do { r = Math.floor(Math.random() * queue.length); } while (r === index);
                return r;
            }
            const n = index + step;
            if (n >= queue.length) return repeat === 'all' ? 0 : -1;
            if (n < 0) return repeat === 'all' ? queue.length - 1 : 0;
            return n;
        }

        function next() { const n = nextIndex(1); if (n >= 0) load(n); }
        function prev() {
            if (audio.currentTime > 3) { audio.currentTime = 0; return; }
            const n = nextIndex(-1);
            if (n >= 0) load(n);
        }

        // Ghi nhận lượt nghe sau khi đã nghe thật được ~5 giây (không tính khi tua).
        async function countPlay() {
            const song = current();
            if (!song || counted) return;
            counted = true;
            try {
                const res = await post('/Songs/Played', { id: song.id, t: song.token || '' });
                if (res.counted && typeof res.count === 'number') {
                    $$(`.js-play-count[data-song-id="${song.id}"]`).forEach(x => {
                        x.textContent = x.closest('.hero-meta') ? res.count.toLocaleString('vi-VN') : compact(res.count);
                    });
                }
            } catch { /* bỏ qua */ }
        }

        audio.addEventListener('play', () => {
            el.root.classList.add('playing');
            el.play.innerHTML = '<i class="bi bi-pause-fill"></i>';
            const song = current();
            if (song) document.title = `▶ ${song.title} · ${song.artist}`;
        });
        audio.addEventListener('pause', () => {
            el.root.classList.remove('playing');
            el.play.innerHTML = '<i class="bi bi-play-fill"></i>';
            document.title = pageTitle;
            save();
        });
        audio.addEventListener('loadedmetadata', () => { el.total.textContent = fmtTime(audio.duration); });
        audio.addEventListener('timeupdate', () => {
            const t = audio.currentTime;
            if (!seeking && audio.duration) {
                const pct = (t / audio.duration) * 100;
                el.seek.value = pct;
                setRange(el.seek, pct);
            }
            el.cur.textContent = fmtTime(t);
            if (!audio.paused && lastTick && t > lastTick && t - lastTick < 1.5) listened += t - lastTick;
            lastTick = t;
            if (listened >= 5) countPlay();
            if (Math.floor(t) % 5 === 0) save();
        });
        audio.addEventListener('ended', () => {
            if (repeat === 'one') { audio.currentTime = 0; counted = false; listened = 0; audio.play(); return; }
            const n = nextIndex(1);
            if (n >= 0) load(n); else { el.seek.value = 0; setRange(el.seek, 0); }
        });
        audio.addEventListener('error', () => { if (audio.src) toast('Không tải được file nhạc.', 'error'); });

        el.play.addEventListener('click', toggle);
        el.next.addEventListener('click', next);
        el.prev.addEventListener('click', prev);
        el.shuffle.addEventListener('click', () => { shuffle = !shuffle; el.shuffle.classList.toggle('active', shuffle); save(); });
        el.repeat.addEventListener('click', () => {
            repeat = repeat === 'off' ? 'all' : repeat === 'all' ? 'one' : 'off';
            el.repeat.classList.toggle('active', repeat !== 'off');
            el.repeat.classList.toggle('one', repeat === 'one');
            el.repeat.title = { off: 'Lặp lại: tắt', all: 'Lặp lại: cả danh sách', one: 'Lặp lại: một bài' }[repeat];
            save();
        });
        el.seek.addEventListener('input', () => { seeking = true; setRange(el.seek, el.seek.value); el.cur.textContent = fmtTime((el.seek.value / 100) * (audio.duration || 0)); });
        el.seek.addEventListener('change', () => { if (audio.duration) { audio.currentTime = (el.seek.value / 100) * audio.duration; lastTick = audio.currentTime; } seeking = false; });
        el.volume.addEventListener('input', () => { audio.volume = +el.volume.value; setRange(el.volume, el.volume.value * 100); save(); });

        document.addEventListener('keydown', e => {
            if (e.code !== 'Space' || e.target.closest('input, textarea, select, button, [contenteditable]')) return;
            if (!current()) return;
            e.preventDefault();
            toggle();
        });

        // Khôi phục trạng thái khi chuyển trang (không tự phát lại).
        try {
            const saved = JSON.parse(sessionStorage.getItem(STORE) || 'null');
            if (saved && saved.queue?.length) {
                queue = saved.queue; shuffle = saved.shuffle; repeat = saved.repeat || 'off';
                el.shuffle.classList.toggle('active', shuffle);
                el.repeat.classList.toggle('active', repeat !== 'off');
                el.repeat.classList.toggle('one', repeat === 'one');
                audio.volume = saved.volume ?? .8;
                load(saved.index, false, saved.time);
            }
        } catch { /* bỏ qua */ }
        el.volume.value = audio.volume;
        setRange(el.volume, audio.volume * 100);
        window.addEventListener('beforeunload', save);

        return {
            playList, toggle, current, highlight,
            isCurrent: id => current()?.id === id,
            paused: () => audio.paused,
            setFav(id, on) {
                queue.forEach(s => { if (s.id === id) s.fav = on; });
                if (current()?.id === id) setFavIcon(on);
                save();
            },
            playerFavButton: el.fav
        };
    })();

    const songOf = node => { try { return JSON.parse(node.dataset.song); } catch { return null; } };

    // Bấm nút phát trên thẻ / dòng bài hát: hàng đợi = các bài trong cùng khối [data-queue].
    document.addEventListener('click', e => {
        const btn = e.target.closest('.js-play');
        if (!btn || !Player) return;
        e.preventDefault();
        const scope = btn.closest('[data-queue]') ?? document;
        let item = btn.closest('[data-song]');
        if (!item && btn.dataset.targetSong) item = scope.querySelector(`[data-song][data-song-id="${btn.dataset.targetSong}"]`);
        if (!item) return;
        const id = +item.dataset.songId;
        if (Player.isCurrent(id)) { Player.toggle(); return; }
        const items = $$('[data-song]', scope);
        const songs = items.map(songOf).filter(Boolean);
        Player.playList(songs, Math.max(0, items.indexOf(item)));
    });

    document.addEventListener('click', e => {
        const btn = e.target.closest('.js-play-all');
        if (!btn || !Player) return;
        const list = $(btn.dataset.target);
        if (!list) return;
        Player.playList($$('[data-song]', list).map(songOf).filter(Boolean), 0, { shuffle: btn.dataset.shuffle === '1' });
    });

    // ---------------------------------------------------------------------
    // Yêu thích (thẻ, dòng, trang chi tiết, nút trên trình phát)
    // ---------------------------------------------------------------------
    document.addEventListener('click', async e => {
        const btn = e.target.closest('.js-fav');
        if (!btn || btn.disabled) return;
        e.preventDefault();
        if (!requireLogin()) return;
        const id = +(btn.dataset.songId || (btn === Player?.playerFavButton ? Player.current()?.id : 0));
        if (!id) return;
        btn.disabled = true;
        try {
            const res = await post('/Favorites/Toggle', { songId: id });
            $$(`.js-fav[data-song-id="${id}"]`).forEach(b => {
                b.classList.toggle('on', res.isFavorite);
                b.classList.add('pop');
                setTimeout(() => b.classList.remove('pop'), 400);
                const icon = b.querySelector('i');
                if (icon) icon.className = `bi ${res.isFavorite ? 'bi-heart-fill' : 'bi-heart'}`;
                const count = b.querySelector('.js-fav-count');
                if (count) count.textContent = res.count;
            });
            $$(`[data-song][data-song-id="${id}"]`).forEach(n => {
                const s = songOf(n);
                if (s) { s.fav = res.isFavorite; n.dataset.song = JSON.stringify(s); }
            });
            Player?.setFav(id, res.isFavorite);
            toast(res.message, res.isFavorite ? 'success' : 'info');
            if (!res.isFavorite) {
                const row = $(`[data-remove-on-unfav] [data-song-id="${id}"].song-row`);
                if (row) { row.classList.add('removing'); setTimeout(() => row.remove(), 260); }
            }
        } catch { /* đã báo lỗi */ } finally { btn.disabled = false; }
    });

    // ---------------------------------------------------------------------
    // Thêm vào playlist (modal + Fetch API)
    // ---------------------------------------------------------------------
    let playlistSongId = 0;
    async function openPlaylistModal(songId) {
        playlistSongId = songId;
        const modalEl = $('#playlistModal');
        const list = $('#playlistChoices');
        list.innerHTML = '<div class="text-center py-3 text-body-secondary"><span class="spinner-border spinner-border-sm"></span> Đang tải...</div>';
        bootstrap.Modal.getOrCreateInstance(modalEl).show();
        try {
            const items = await request('/Playlists/Mine', { data: { songId } });
            list.innerHTML = '';
            if (!items.length) {
                list.innerHTML = '<div class="text-body-secondary small py-2">Bạn chưa có playlist nào — hãy tạo mới bên dưới.</div>';
            }
            items.forEach(p => {
                const b = document.createElement('button');
                b.type = 'button';
                b.className = 'list-group-item list-group-item-action d-flex align-items-center gap-2';
                b.disabled = p.has;
                b.dataset.playlistId = p.id;
                const icon = document.createElement('i');
                icon.className = `bi ${p.has ? 'bi-check-circle-fill text-success' : 'bi-music-note-list'}`;
                const name = document.createElement('span');
                name.className = 'flex-grow-1 text-truncate';
                name.textContent = p.name;
                const count = document.createElement('small');
                count.className = 'text-body-secondary';
                count.textContent = p.has ? 'Đã có' : `${p.count} bài`;
                b.append(icon, name, count);
                list.append(b);
            });
        } catch { list.innerHTML = ''; }
    }

    document.addEventListener('click', e => {
        const btn = e.target.closest('.js-add-playlist');
        if (!btn) return;
        if (!requireLogin()) return;
        openPlaylistModal(+(btn.dataset.songId || btn.closest('[data-song-id]')?.dataset.songId));
    });

    $('#playlistChoices')?.addEventListener('click', async e => {
        const b = e.target.closest('[data-playlist-id]');
        if (!b || b.disabled) return;
        b.disabled = true;
        try {
            const res = await post('/Playlists/AddSong', { playlistId: b.dataset.playlistId, songId: playlistSongId });
            toast(res.message);
            bootstrap.Modal.getInstance($('#playlistModal'))?.hide();
        } catch { b.disabled = false; }
    });

    $('#quickPlaylistForm')?.addEventListener('submit', async e => {
        e.preventDefault();
        const form = e.target;
        const name = form.Name.value.trim();
        if (!name) return;
        try {
            const res = await post('/Playlists/Create', { Name: name, IsPublic: 'true', addSongId: playlistSongId });
            toast(res.message);
            form.reset();
            bootstrap.Modal.getInstance($('#playlistModal'))?.hide();
        } catch { /* đã báo lỗi */ }
    });

    // ---------------------------------------------------------------------
    // Lọc / tìm kiếm trực tiếp bằng AJAX (trả Partial View) + phân trang
    // ---------------------------------------------------------------------
    function initLiveFilter(form) {
        const target = $(form.dataset.target);
        if (!target) return;
        const pageInput = form.querySelector('input[name=page]');
        let seq = 0;

        async function reload(resetPage = true) {
            if (resetPage && pageInput) pageInput.value = 1;
            const params = new URLSearchParams(new FormData(form));
            for (const [k, v] of [...params]) if (!v || (k === 'page' && v === '1')) params.delete(k);
            const mine = ++seq;
            target.classList.add('loading');
            try {
                const html = await getHtml(form.dataset.url, params);
                if (mine !== seq) return;               // bỏ kết quả cũ nếu đã gõ tiếp
                target.innerHTML = html;
                history.replaceState(null, '', location.pathname + (params.toString() ? '?' + params : ''));
                Player?.highlight();
            } catch { /* đã báo lỗi */ } finally { if (mine === seq) target.classList.remove('loading'); }
        }

        form.addEventListener('submit', e => { e.preventDefault(); reload(); });
        form.addEventListener('input', debounce(e => { if (e.target.type === 'search' || e.target.type === 'text') reload(); }, 350));
        form.addEventListener('change', e => { if (e.target.tagName === 'SELECT') reload(); });
        target.addEventListener('click', e => {
            const b = e.target.closest('[data-page]');
            if (!b || b.disabled || !pageInput) return;
            pageInput.value = b.dataset.page;
            reload(false);
            form.scrollIntoView({ behavior: 'smooth', block: 'start' });
        });
        $('#resetFilter')?.addEventListener('click', () => { form.reset(); $$('input[type=search]', form).forEach(i => i.value = ''); $$('select', form).forEach(s => s.selectedIndex = 0); reload(); });
        $$('.js-recent').forEach(chip => chip.addEventListener('click', () => {
            const input = form.querySelector('input[name=keyword]');
            input.value = chip.dataset.keyword;
            reload();
        }));
    }
    $$('form.filter-bar[data-url]').forEach(initLiveFilter);

    // ---------------------------------------------------------------------
    // Sao chép link chia sẻ + đếm lượt chia sẻ
    // ---------------------------------------------------------------------
    async function copyText(text) {
        try {
            await navigator.clipboard.writeText(text);
        } catch {
            const tmp = document.createElement('textarea');
            tmp.value = text;
            document.body.append(tmp);
            tmp.select();
            document.execCommand('copy');
            tmp.remove();
        }
    }
    async function countShare(songId) {
        if (!songId) return;
        try {
            const res = await post('/Songs/ShareClicked', { id: songId });
            const c = $('#shareCount');
            if (c && res.count !== undefined) c.textContent = res.count;
        } catch { /* bỏ qua */ }
    }
    document.addEventListener('click', async e => {
        const btn = e.target.closest('.js-copy');
        if (btn) {
            const url = btn.dataset.source ? $(btn.dataset.source).value : btn.dataset.url;
            await copyText(url);
            toast('Đã sao chép link chia sẻ.');
            countShare(btn.dataset.songId);
            return;
        }
        const out = e.target.closest('.js-share-out');
        if (out) countShare(out.dataset.songId);
    });

    // =====================================================================
    // Khởi tạo theo từng trang
    // =====================================================================

    function initSongDetails() {
        const list = $('#commentList');
        const setList = html => {
            list.innerHTML = html;
            const count = $('#commentCount');
            if (count) count.textContent = $$('.comment', list).length;
        };
        const loadComments = async () => {
            try { setList(await getHtml(list.dataset.url)); } catch { list.innerHTML = ''; }
        };
        if (list) loadComments();

        const form = $('#commentForm');
        form?.addEventListener('submit', async e => {
            e.preventDefault();
            const content = form.content.value.trim();
            if (!content) return;
            const btn = form.querySelector('button');
            btn.disabled = true;
            try {
                setList(await request('/Comments/Create', { method: 'POST', data: { songId: form.dataset.songId, content, t: form.dataset.token || '' } }));
                form.reset();
                toast('Đã gửi bình luận.');
            } catch { /* đã báo lỗi */ } finally { btn.disabled = false; }
        });

        list?.addEventListener('click', async e => {
            const btn = e.target.closest('.js-comment-op');
            if (!btn) return;
            const op = btn.dataset.op;
            if (op === 'delete' && !(await confirmDialog('Xoá bình luận này?', 'Xoá'))) return;
            try {
                setList(await request('/Comments/Moderate', { method: 'POST', data: { id: btn.closest('[data-comment-id]').dataset.commentId, op } }));
                toast(op === 'delete' ? 'Đã xoá bình luận.' : 'Đã cập nhật bình luận.');
            } catch { /* đã báo lỗi */ }
        });

        const report = $('#reportForm');
        report?.addEventListener('submit', async e => {
            e.preventDefault();
            try {
                const res = await post('/Songs/Report', { id: report.dataset.songId, reason: report.reason.value, details: report.details.value });
                toast(res.message, res.ok ? 'success' : 'info');
                bootstrap.Modal.getInstance($('#reportModal'))?.hide();
                report.reset();
            } catch { /* đã báo lỗi */ }
        });
    }

    function initUpload() {
        const audioInput = $('#AudioFile');
        const drop = $('#audioDrop');
        if (audioInput && drop) {
            const maxMb = +audioInput.dataset.maxMb || 20;
            const allowed = ['.mp3', '.wav', '.ogg', '.m4a', '.flac'];
            const preview = $('#audioPreview');
            const showFile = file => {
                $('#audioInfo').classList.remove('d-none');
                $('#audioName').textContent = file.name;
                $('#audioSize').textContent = (file.size / 1048576).toFixed(2) + ' MB';
                drop.classList.add('has-file');
                const ext = file.name.slice(file.name.lastIndexOf('.')).toLowerCase();
                if (!allowed.includes(ext)) toast(`Định dạng ${ext} không được hỗ trợ.`, 'error');
                else if (file.size > maxMb * 1048576) toast(`File vượt quá ${maxMb} MB.`, 'error');
                if (preview.src) URL.revokeObjectURL(preview.src);
                preview.src = URL.createObjectURL(file);
                preview.onloadedmetadata = () => {
                    const d = Math.round(preview.duration);
                    if (isFinite(d)) { $('#DurationSeconds').value = d; $('#audioDuration').textContent = fmtTime(d); }
                };
                if (!$('#Title').value) $('#Title').value = file.name.replace(/\.[^.]+$/, '').replace(/[_-]+/g, ' ').trim();
            };
            audioInput.addEventListener('change', () => { if (audioInput.files[0]) showFile(audioInput.files[0]); });
            ['dragenter', 'dragover'].forEach(ev => drop.addEventListener(ev, e => { e.preventDefault(); drop.classList.add('dragover'); }));
            ['dragleave', 'drop'].forEach(ev => drop.addEventListener(ev, e => { e.preventDefault(); drop.classList.remove('dragover'); }));
            drop.addEventListener('drop', e => {
                if (!e.dataTransfer.files.length) return;
                audioInput.files = e.dataTransfer.files;
                showFile(e.dataTransfer.files[0]);
            });
        }

        const cover = $('#CoverFile');
        cover?.addEventListener('change', () => {
            const file = cover.files[0];
            const box = $('#coverPreview');
            if (!file) return;
            if (file.size > 2 * 1048576) toast('Ảnh bìa vượt quá 2 MB.', 'error');
            const img = new Image();
            img.src = URL.createObjectURL(file);
            img.alt = 'Xem trước ảnh bìa';
            box.innerHTML = '';
            box.append(img);
        });

        const form = $('#uploadForm');
        form?.addEventListener('submit', () => {
            if (window.jQuery && jQuery(form).valid && !jQuery(form).valid()) return;
            const btn = $('#uploadSubmit');
            btn.disabled = true;
            btn.innerHTML = '<span class="spinner-border spinner-border-sm"></span> Đang tải lên...';
        });
    }

    function initModeration() {
        const noteModalEl = $('#noteModal');
        const noteModal = noteModalEl ? bootstrap.Modal.getOrCreateInstance(noteModalEl) : null;
        let pending = null;

        function askNote(title, label, required) {
            return new Promise(resolve => {
                $('#noteTitle').textContent = title;
                $('#noteLabel').textContent = label;
                const text = $('#noteText');
                text.value = '';
                text.required = required;
                pending = resolve;
                noteModal.show();
                noteModalEl.addEventListener('shown.bs.modal', () => text.focus(), { once: true });
                noteModalEl.addEventListener('hidden.bs.modal', () => { if (pending) { pending(null); pending = null; } }, { once: true });
            });
        }
        $('#noteForm')?.addEventListener('submit', e => {
            e.preventDefault();
            const text = $('#noteText');
            if (text.required && !text.value.trim()) { text.focus(); return; }
            const r = pending; pending = null;
            noteModal.hide();
            r?.(text.value.trim());
        });

        document.addEventListener('click', async e => {
            const btn = e.target.closest('.js-mod');
            if (!btn) return;
            const item = btn.closest('.mod-item');
            const status = btn.dataset.status;
            let note = '';
            if (status !== 'Approved') {
                note = await askNote(status === 'Rejected' ? 'Từ chối bài hát' : 'Ẩn bài hát', 'Lý do (người đăng sẽ thấy)', true);
                if (note === null) return;
            }
            try {
                const res = await post('/Moderation/SetStatus', { id: item.dataset.songId, status, note });
                const badge = item.querySelector('.js-status-badge');
                badge.className = `badge js-status-badge ${res.badge}`;
                badge.textContent = res.label;
                const noteEl = item.querySelector('.js-note');
                noteEl.classList.toggle('d-none', !note);
                noteEl.querySelector('span').textContent = note;
                $$('.js-mod', item).forEach(b => b.disabled = b.dataset.status === res.status);
                item.classList.add('done');
                toast(res.message);
                loadModerationBadge();
            } catch { /* đã báo lỗi */ }
        });

        document.addEventListener('click', async e => {
            const btn = e.target.closest('.js-report');
            if (!btn) return;
            const row = btn.closest('[data-report-id]');
            const hide = btn.dataset.hide === 'true';
            const note = await askNote(hide ? 'Ẩn bài hát bị báo cáo' : 'Xử lý báo cáo', 'Ghi chú xử lý (không bắt buộc)', false);
            if (note === null) return;
            try {
                const res = await post('/Moderation/HandleReport', { id: row.dataset.reportId, status: btn.dataset.status, hideSong: hide, note });
                const cell = row.querySelector('.js-report-status');
                cell.innerHTML = '';
                const badge = document.createElement('span');
                badge.className = `badge ${btn.dataset.status === 'Resolved' ? 'badge-soft-success' : 'badge-soft-muted'}`;
                badge.textContent = res.label;
                cell.append(badge);
                row.querySelector('.js-report-actions').innerHTML = '';
                toast(res.message);
                loadModerationBadge();
            } catch { /* đã báo lỗi */ }
        });
    }

    function initUsers() {
        document.addEventListener('change', async e => {
            const select = e.target.closest('.js-role');
            if (!select) return;
            const row = select.closest('[data-user-id]');
            try {
                const res = await post('/Users/ChangeRole', { id: row.dataset.userId, role: select.value });
                select.dataset.current = select.value;
                toast(res.message);
            } catch { select.value = select.dataset.current; }
        });
        document.addEventListener('click', async e => {
            const btn = e.target.closest('.js-lock');
            if (!btn) return;
            const row = btn.closest('[data-user-id]');
            const locking = btn.classList.contains('btn-outline-danger');
            if (locking && !(await confirmDialog('Khoá tài khoản này? Người dùng sẽ bị đăng xuất và không đăng nhập được.', 'Khoá'))) return;
            try {
                const res = await post('/Users/ToggleLock', { id: row.dataset.userId });
                row.classList.toggle('is-locked', res.locked);
                btn.className = `btn btn-sm ${res.locked ? 'btn-outline-success' : 'btn-outline-danger'} js-lock`;
                btn.innerHTML = `<i class="bi ${res.locked ? 'bi-unlock' : 'bi-lock'}"></i> ${res.locked ? 'Mở khoá' : 'Khoá'}`;
                row.querySelector('.js-lock-label').innerHTML = res.locked
                    ? '<span class="badge badge-soft-danger"><i class="bi bi-lock"></i> Đã khoá</span>'
                    : '<span class="badge badge-soft-success">Hoạt động</span>';
                toast(res.message);
            } catch { /* đã báo lỗi */ }
        });
    }

    // Playlist của chủ sở hữu: sắp xếp, xoá bài, tạo lại link chia sẻ.
    (function initPlaylistOwner() {
        const list = $('[data-playlist-id]#playlistSongs');
        if (list) {
            const playlistId = list.dataset.playlistId;
            const renumber = () => $$('.song-row', list).forEach((r, i) => { const n = r.querySelector('.num'); if (n) n.textContent = i + 1; });
            list.addEventListener('click', async e => {
                const row = e.target.closest('.song-row');
                const move = e.target.closest('.js-pl-move');
                const remove = e.target.closest('.js-pl-remove');
                if (!row || (!move && !remove)) return;
                const songId = row.dataset.songId;
                try {
                    if (move) {
                        const dir = +move.dataset.dir;
                        const sibling = dir < 0 ? row.previousElementSibling : row.nextElementSibling;
                        if (!sibling) return;
                        await post('/Playlists/Move', { playlistId, songId, direction: dir });
                        if (dir < 0) sibling.before(row); else sibling.after(row);
                        renumber();
                    } else {
                        if (!(await confirmDialog('Bỏ bài này khỏi playlist?', 'Bỏ khỏi playlist'))) return;
                        const res = await post('/Playlists/RemoveSong', { playlistId, songId });
                        row.classList.add('removing');
                        setTimeout(() => { row.remove(); renumber(); }, 260);
                        toast(res.message);
                    }
                } catch { /* đã báo lỗi */ }
            });
        }

        $('#resetShareLink')?.addEventListener('click', async e => {
            if (!(await confirmDialog('Link cũ sẽ không mở được nữa. Tạo link mới?', 'Tạo link mới', false))) return;
            try {
                const res = await post('/Playlists/ResetShareLink', { id: e.currentTarget.dataset.id });
                $('#playlistShareUrl').value = res.url;
                toast(res.message, 'info');
            } catch { /* đã báo lỗi */ }
        });
    })();

    // ---------------------------------------------------------------------
    // Thống kê (Chart.js, dữ liệu lấy bằng Fetch)
    // ---------------------------------------------------------------------
    function initStatistics(dataUrl, refreshUrl) {
        const charts = [];
        const palette = ['#8b5cf6', '#ec4899', '#06b6d4', '#f59e0b', '#22c55e'];

        function themeColors() {
            const dark = document.documentElement.getAttribute('data-bs-theme') === 'dark';
            return { text: dark ? 'rgba(233,230,242,.75)' : '#4b4763', grid: dark ? 'rgba(255,255,255,.07)' : 'rgba(0,0,0,.07)' };
        }

        function draw(d) {
            charts.splice(0).forEach(c => c.destroy());
            const c = themeColors();
            Chart.defaults.color = c.text;
            Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
            const scales = { x: { grid: { color: c.grid } }, y: { beginAtZero: true, grid: { color: c.grid }, ticks: { precision: 0 } } };

            const ctx = $('#chartDays').getContext('2d');
            const grad = ctx.createLinearGradient(0, 0, 0, 280);
            grad.addColorStop(0, 'rgba(139,92,246,.45)');
            grad.addColorStop(1, 'rgba(139,92,246,0)');
            charts.push(new Chart(ctx, {
                type: 'line',
                data: { labels: d.dayLabels, datasets: [{ label: 'Lượt nghe', data: d.dayPlays, borderColor: '#8b5cf6', backgroundColor: grad, fill: true, tension: .35, pointRadius: 3, pointBackgroundColor: '#ec4899' }] },
                options: { maintainAspectRatio: false, plugins: { legend: { display: false } }, scales }
            }));
            charts.push(new Chart($('#chartGenres'), {
                type: 'doughnut',
                data: { labels: d.genreLabels, datasets: [{ data: d.genrePlays, backgroundColor: d.genreColors, borderWidth: 0 }] },
                options: { maintainAspectRatio: false, cutout: '62%', plugins: { legend: { position: 'bottom', labels: { boxWidth: 10, usePointStyle: true } } } }
            }));
            charts.push(new Chart($('#chartMonths'), {
                type: 'bar',
                data: { labels: d.monthLabels, datasets: [{ label: 'Bài hát mới', data: d.monthUploads, backgroundColor: '#06b6d4', borderRadius: 8, maxBarThickness: 42 }] },
                options: { maintainAspectRatio: false, plugins: { legend: { display: false } }, scales }
            }));
            charts.push(new Chart($('#chartTop'), {
                type: 'bar',
                data: { labels: d.topLabels, datasets: [{ label: 'Lượt nghe', data: d.topPlays, backgroundColor: palette, borderRadius: 8, maxBarThickness: 28 }] },
                options: { indexAxis: 'y', maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { x: scales.y, y: { grid: { display: false } } } }
            }));
        }

        let data = null;
        const load = async (bust = false) => {
            data = await request(dataUrl + (bust ? `?_=${Date.now()}` : ''));
            draw(data);
        };
        load();
        document.addEventListener('ms:theme', () => data && draw(data));
        $('#refreshStats')?.addEventListener('click', async e => {
            const btn = e.currentTarget;
            btn.disabled = true;
            try {
                const res = await post(refreshUrl);
                toast(res.message);
                setTimeout(() => location.reload(), 500);
            } catch { btn.disabled = false; }
        });
    }

    window.MelodyShare = { toast, request, post, confirmDialog, loadModerationBadge, initSongDetails, initUpload, initModeration, initUsers, initStatistics };
})();
