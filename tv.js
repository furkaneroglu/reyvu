let tvSelected = null;
let tvPlaying = false;
let tvCategory = 'Tümü';
let tvQuery = '';

const tvUpcoming = {
  Belgesel: ['Yabanın İzinde', 'Doğanın Ritmi'],
  Haber: ['Günün Özeti', 'Gece Bülteni'],
  Spor: ['Maçın Ardından', 'Spor Gündemi'],
  Kültür: ['Kent ve Hafıza', 'Kültür Ajandası']
};

function tvEscape(value) {
  return String(value ?? '').replace(/[&<>"']/g, char => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  })[char]);
}

function tvMatchingChannels() {
  return channels.filter(channel =>
    (tvCategory === 'Tümü' || channel.category === tvCategory) &&
    norm(channel.title + ' ' + channel.show).includes(norm(tvQuery))
  );
}

function tvChannelRows() {
  return tvMatchingChannels().map(channel => {
    const selected = channel.id === tvSelected;
    const number = String(channels.indexOf(channel) + 1).padStart(2, '0');
    return `<button type="button" class="tv-station${selected ? ' is-on' : ''}" aria-pressed="${selected}" data-tv-station="${tvEscape(channel.id)}" onclick="tune(this.dataset.tvStation,true,true)">
      <span class="tv-station-number">${number}</span>
      <span class="tv-station-logo"><img src="${tvEscape(channel.logo)}" alt=""></span>
      <span class="tv-station-label"><strong>${tvEscape(channel.title)}</strong><small>${tvEscape(channel.show)}</small></span>
      ${selected && tvPlaying ? '<span class="tv-playing" aria-hidden="true"><i></i><i></i><i></i></span>' : ''}
    </button>`;
  }).join('') || '<p class="tv-empty">Aramana uygun kanal bulunamadı.</p>';
}

function tvRefreshRows() {
  const rows = document.getElementById('tv-channel-items');
  if (rows) rows.innerHTML = tvChannelRows();
}

function tvCategoryChange(button) {
  tvCategory = button.dataset.tvCategory;
  document.querySelectorAll('.tv-filter').forEach(filter => filter.setAttribute('aria-pressed', String(button === filter)));
  tvRefreshRows();
}

function tvFilter(input) {
  tvQuery = input.value.trim();
  tvRefreshRows();
}

function tvUpdatePlayer() {
  const player = document.querySelector('.tv-screen');
  if (!player) return;
  player.classList.toggle('is-playing', tvPlaying);
  const playLabel = tvPlaying ? 'Duraklat' : 'Oynat';
  const playIcon = icon(tvPlaying ? 'pause' : 'play');
  document.querySelectorAll('[data-tv-play]').forEach(button => {
    button.setAttribute('aria-label', playLabel);
    button.innerHTML = playIcon + (button.classList.contains('tv-primary') ? ' ' + playLabel : '');
  });
  const volumeControl = player.querySelector('.tv-volume');
  const silent = muted || Number(volume) === 0;
  volumeControl.innerHTML = icon(silent ? 'volume-x' : 'volume-2');
  volumeControl.setAttribute('aria-pressed', String(silent));
  volumeControl.setAttribute('aria-label', silent ? 'Sesi aç' : 'Sesi kapat');
  player.querySelector('input[type="range"]').value = muted ? 0 : volume;
  player.querySelector('.tv-player-caption').textContent = tvPlaying ? 'YAYIN SİMÜLASYONU' : 'DURAKLATILDI';
}

function tune(id, autoplay = false, restoreFocus = false) {
  const next = channels.find(channel => channel.id === id) || channels[0];
  if (!next) return;
  tvSelected = next.id;
  tvPlaying = autoplay;
  if (autoplay) rememberChannel(tvSelected);
  const program = document.getElementById('tv-program');
  if (program) {
    const screen = program.querySelector('.tv-screen');
    if (screen && document.fullscreenElement === screen) {
      const draft = document.createElement('div');
      draft.innerHTML = tvProgram(next);
      const replacement = draft.querySelector('.tv-screen');
      screen.replaceChildren(...replacement.childNodes);
      const [heading, guide] = [draft.firstElementChild, draft.lastElementChild];
      screen.previousElementSibling.replaceWith(heading);
      screen.nextElementSibling.replaceWith(guide);
    } else {
      program.innerHTML = tvProgram(next);
    }
  }
  tvRefreshRows();
  tvUpdatePlayer();
  if (restoreFocus && !document.fullscreenElement) Array.from(document.querySelectorAll('[data-tv-station]')).find(button => button.dataset.tvStation === tvSelected)?.focus();
}

function tvTogglePlayback() {
  tvPlaying = !tvPlaying;
  if (tvPlaying && tvSelected) rememberChannel(tvSelected);
  const restoreFocus = document.activeElement?.matches('[data-tv-station]');
  tvUpdatePlayer();
  tvRefreshRows();
  if (restoreFocus && !document.fullscreenElement) Array.from(document.querySelectorAll('[data-tv-station]')).find(button => button.dataset.tvStation === tvSelected)?.focus();
}

function tvToggleVolume() {
  if (Number(volume) === 0) {
    volume = 65;
    muted = false;
  } else {
    muted = !muted;
  }
  tvUpdatePlayer();
}

function tvChangeVolume(value) {
  volume = Number(value);
  muted = false;
  tvUpdatePlayer();
}

function tvFullscreen() {
  const frame = document.querySelector('.tv-screen');
  if (!frame) return;
  if (document.fullscreenElement) document.exitFullscreen().catch(() => {});
  else frame.requestFullscreen?.().catch(() => {});
}

function tvProgram(channel) {
  if (!channel) return '<p class="tv-empty">Kanal listesi boş.</p>';
  const title = tvEscape(channel.show);
  const upcoming = tvUpcoming[channel.category] || ['Sıradaki program', 'Gece yayını'];
  return `<div class="tv-now">
    <div><span class="tv-now-kicker">ŞİMDİ YAYINDA</span><h1>${title}</h1><p class="tv-now-meta">${tvEscape(channel.title)} <span>·</span> ${tvEscape(channel.category)} <span>·</span> 20.00–21.00</p></div>
  </div>
  <div class="tv-screen">
    <img class="tv-frame" onclick="tvTogglePlayback()" src="${tvEscape(channel.img)}" alt="${title} örnek yayın görüntüsü">
    <div class="tv-screen-top"><span class="tv-bug"><img src="${tvEscape(channel.logo)}" alt="">${tvEscape(channel.title)}</span><span class="tv-on-air"><i></i> CANLI</span></div>
    <div class="tv-screen-controls">
      <div class="tv-control-row">
        <button type="button" data-tv-play aria-label="Oynat" onclick="tvTogglePlayback()">${icon('play')}</button>
        <button type="button" class="tv-volume" aria-label="Sesi kapat" aria-pressed="false" onclick="tvToggleVolume()">${icon('volume-2')}</button>
        <input type="range" min="0" max="100" value="${muted ? 0 : volume}" aria-label="Ses düzeyi" oninput="tvChangeVolume(this.value)">
        <span class="tv-player-caption">${tvPlaying ? 'YAYIN SİMÜLASYONU' : 'DURAKLATILDI'}</span><span class="tv-hd">HD</span>
        <button type="button" onclick="tvFullscreen()" aria-label="Tam ekran">${icon('maximize')}</button>
      </div>
    </div>
  </div>
  <section class="tv-guide" aria-labelledby="tv-guide-title">
    <div class="tv-guide-head"><h2 id="tv-guide-title">Yayın akışı</h2><span>${icon('calendar-days')} Bugün · Örnek program</span></div>
    <div class="tv-guide-grid">
      <div class="tv-guide-item tv-guide-current"><div><time datetime="20:00">20.00</time><span>YAYINDA</span></div><strong>${title}</strong></div>
      <div class="tv-guide-item"><div><time datetime="21:00">21.00</time></div><strong>${tvEscape(upcoming[0])}</strong></div>
      <div class="tv-guide-item"><div><time datetime="22:00">22.00</time></div><strong>${tvEscape(upcoming[1])}</strong></div>
    </div>
  </section>`;
}

function tv() {
  const current = channels.find(channel => channel.id === lastChannel) || channels[0];
  tvSelected = current?.id;
  tvPlaying = false;
  tvCategory = 'Tümü';
  tvQuery = '';
  const categories = ['Tümü', ...new Set(channels.map(channel => channel.category).filter(Boolean))];
  return `<section class="tv-view">
    <aside class="tv-sidebar" aria-label="Kanallar">
      <div class="tv-sidebar-top"><h2>Kanallar</h2><span>${channels.length}</span></div>
      <label class="tv-search" for="tv-channel-search">${icon('search')}<input id="tv-channel-search" type="search" aria-label="Kanal ara" placeholder="Kanal ara" oninput="tvFilter(this)"></label>
      <div class="tv-filters" aria-label="Kanal türü">
        ${categories.map(category => `<button type="button" class="tv-filter" data-tv-category="${tvEscape(category)}" aria-pressed="${tvCategory === category}" onclick="tvCategoryChange(this)">${tvEscape(category)}</button>`).join('')}
      </div>
      <div class="tv-channel-items" id="tv-channel-items">${tvChannelRows()}</div>
    </aside>
    <div class="tv-program" id="tv-program">${tvProgram(current)}</div>
  </section>`;
}

document.addEventListener('keydown', event => {
  if (!document.querySelector('.tv-view') || modal.open || event.defaultPrevented ||
      event.ctrlKey || event.altKey || event.metaKey || event.target.closest?.('input,textarea,select,[contenteditable]')) return;
  if (event.key === 'ArrowUp' || event.key === 'ArrowDown') {
    const list = tvMatchingChannels();
    if (!list.length) return;
    const current = list.findIndex(channel => channel.id === tvSelected);
    const offset = event.key === 'ArrowDown' ? 1 : -1;
    const next = current < 0 ? (offset === 1 ? 0 : list.length - 1) : (current + offset + list.length) % list.length;
    event.preventDefault();
    tune(list[next].id, true, true);
  } else if (event.key.toLowerCase() === 'm') {
    event.preventDefault();
    tvToggleVolume();
  } else if (event.key.toLowerCase() === 'f') {
    event.preventDefault();
    tvFullscreen();
  } else if (event.key === ' ' && !event.target.closest?.('.tv-filter,.tv-volume')) {
    event.preventDefault();
    tvTogglePlayback();
  }
});
