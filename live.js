const liveCategories = ['Tümü', 'Belgesel', 'Haber', 'Spor', 'Kültür'];
let liveSelected = null;
let liveCategory = 'Tümü';
let liveQuery = '';

function liveCategoryOf(channel) {
  return channel.category || liveCategories[1 + channels.indexOf(channel) % (liveCategories.length - 1)];
}

function liveText(value) {
  return String(value ?? '').replace(/[&<>"']/g, char => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  })[char]);
}

function liveChannelItems() {
  const query = liveQuery.toLocaleLowerCase('tr');
  const list = channels.filter(channel =>
    (liveCategory === 'Tümü' || liveCategoryOf(channel) === liveCategory) &&
    (channel.title + ' ' + (channel.show || '')).toLocaleLowerCase('tr').includes(query)
  );
  return list.map(channel => {
    const selected = channel.id === liveSelected;
    const stationNumber = String(channels.indexOf(channel) + 1).padStart(2, '0');
    return `<button type="button" class="lv-station${selected ? ' is-on' : ''}" data-live-id="${liveText(channel.id)}" aria-pressed="${selected}" onclick="liveSelect(this)">
      <span class="lv-station-number">${stationNumber}</span>
      <span class="lv-station-logo">${channel.logo ? `<img src="${liveText(channel.logo)}" alt="">` : icon('radio')}</span>
      <span class="lv-station-label"><strong>${liveText(channel.title)}</strong><small>${liveText(channel.show || 'Canlı yayın')}</small></span>
      ${selected ? `<span class="lv-playing" aria-hidden="true"><i></i><i></i><i></i></span>` : ''}
    </button>`;
  }).join('') || '<p class="lv-empty">Aramana uygun kanal bulunamadı.</p>';
}

function liveSelect(control) {
  liveSelected = channels.find(channel => String(channel.id) === control.dataset.liveId)?.id;
  document.getElementById('lv-program').innerHTML = liveProgram();
  document.getElementById('lv-channel-items').innerHTML = liveChannelItems();
  Array.from(document.querySelectorAll('.lv-station')).find(button => button.dataset.liveId === String(liveSelected))?.focus();
}

function liveCategoryChange(control) {
  liveCategory = control.dataset.liveCategory;
  document.querySelectorAll('.lv-filter').forEach(filter => filter.setAttribute('aria-pressed', String(filter === control)));
  document.getElementById('lv-channel-items').innerHTML = liveChannelItems();
}

function liveFilter(input) {
  liveQuery = input.value.trim();
  document.getElementById('lv-channel-items').innerHTML = liveChannelItems();
}

function liveToggleVolume(button) {
  const muted = button.getAttribute('aria-pressed') === 'true';
  button.setAttribute('aria-pressed', String(!muted));
  button.setAttribute('aria-label', muted ? 'Sesi kapat' : 'Sesi aç');
  button.innerHTML = icon(muted ? 'volume-2' : 'volume-x');
}

function liveProgram() {
  const channel = channels.find(entry => entry.id === liveSelected) || channels[0];
  if (!channel) return '<p class="lv-empty">Kanal listesi boş.</p>';
  const category = liveCategoryOf(channel);
  const title = channel.show || 'Canlı yayın';
  const upcoming = {
    Belgesel: ['Yabanın İzinde', 'Doğanın Ritmi'],
    Haber: ['Günün Özeti', 'Gece Bülteni'],
    Spor: ['Maçın Ardından', 'Spor Gündemi'],
    Kültür: ['Kent ve Hafıza', 'Kültür Ajandası']
  }[category] || ['Sıradaki program', 'Gece yayını'];
  return `<div class="lv-now"><div><span class="lv-now-kicker">ŞİMDİ YAYINDA</span><h1>${liveText(title)}</h1><div class="lv-now-meta">${liveText(channel.title)} <span>·</span> ${liveText(category)} <span>·</span> 20.00–21.00</div></div>
    <button class="lv-primary" type="button" data-open="${liveText(channel.id)}">${icon('play')} İzle</button></div>
  <div class="lv-screen">
    <img class="lv-frame" src="${liveText(channel.img)}" alt="${liveText(title)} yayın önizlemesi">
    <div class="lv-screen-top"><span class="lv-bug">${channel.logo ? `<img src="${liveText(channel.logo)}" alt="">` : ''}${liveText(channel.title)}</span><span class="lv-on-air"><i></i> CANLI</span></div>
    <button class="lv-large-play" type="button" data-open="${liveText(channel.id)}" aria-label="${liveText(title)} yayını izle">${icon('play')}</button>
    <div class="lv-screen-controls">
      <div class="lv-video-progress"></div>
      <div class="lv-control-row">
        <button type="button" data-open="${liveText(channel.id)}" aria-label="Oynat">${icon('play')}</button>
        <button type="button" aria-label="Sesi kapat" aria-pressed="false" onclick="liveToggleVolume(this)">${icon('volume-2')}</button>
        <span class="lv-control-caption">CANLI YAYIN</span><span class="lv-hd">HD</span>
        <button type="button" onclick="this.closest('.lv-screen').requestFullscreen?.()" aria-label="Tam ekran">${icon('maximize')}</button>
      </div>
    </div>
  </div>
  <section class="lv-guide" aria-labelledby="lv-guide-title">
    <div class="lv-guide-head"><h2 id="lv-guide-title">Yayın akışı</h2><span>${icon('calendar-days')} Bugün</span></div>
    <div class="lv-guide-grid">
      <div class="lv-guide-item lv-guide-current"><div><time>20.00</time><span>YAYINDA</span></div><strong>${liveText(title)}</strong></div>
      <div class="lv-guide-item"><div><time>21.00</time></div><strong>${liveText(upcoming[0])}</strong></div>
      <div class="lv-guide-item"><div><time>22.00</time></div><strong>${liveText(upcoming[1])}</strong></div>
    </div>
  </section>`;
}

function live() {
  if (!channels.some(channel => channel.id === liveSelected)) liveSelected = channels[0]?.id;
  return `<section class="live">
    <header class="lv-header">
      <div class="lv-wordmark"><span>${icon('tv-minimal')}</span> Vera</div>
      <nav aria-label="İçerik türleri">
        <button type="button" class="lv-nav-active" onclick="document.getElementById('lv-channel-search').focus()">Canlı TV</button>
        <button type="button" data-page="movies">Filmler</button>
        <button type="button" data-page="series">Diziler</button>
      </nav>
      <button type="button" class="lv-header-search" data-search aria-label="İçerik ara">${icon('search')}</button>
    </header>
    <div class="lv-layout">
      <aside class="lv-sidebar" aria-label="Kanallar">
        <div class="lv-sidebar-top"><h2>Kanallar</h2><span>${channels.length}</span></div>
        <label class="lv-search" for="lv-channel-search">${icon('search')}<input id="lv-channel-search" type="search" placeholder="Kanal ara" value="${liveText(liveQuery)}" oninput="liveFilter(this)"></label>
        <div class="lv-filters" aria-label="Kanal türü">
          ${liveCategories.map(category => `<button type="button" class="lv-filter" data-live-category="${category}" aria-pressed="${liveCategory === category}" onclick="liveCategoryChange(this)">${category}</button>`).join('')}
        </div>
        <div class="lv-channel-items" id="lv-channel-items">${liveChannelItems()}</div>
      </aside>
      <div class="lv-program" id="lv-program">${liveProgram()}</div>
    </div>
  </section>`;
}
