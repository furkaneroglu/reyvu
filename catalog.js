const showcaseState = {
  movies: { slide: 0, genre: '', order: 'featured' },
  series: { slide: 1, genre: '', order: 'featured' }
};

function showcaseData(kind) {
  return kind === 'series' ? series : movies;
}

function showcaseEscape(value) {
  return String(value ?? '').replace(/[&<>"']/g, char => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  })[char]);
}

function showcaseMove(button, direction) {
  const container = button.closest('.showcase');
  const kind = container.dataset.catalog;
  const slides = showcaseData(kind).slice(0, 4);
  showcaseState[kind].slide = (showcaseState[kind].slide + direction + slides.length) % slides.length;
  container.querySelector('.showcase-hero').outerHTML = showcaseHero(kind);
  container.querySelector('[data-showcase-step="' + direction + '"]').focus({ preventScroll: true });
}

function showcaseFilter(control, field) {
  const container = control.closest('.showcase');
  const kind = container.dataset.catalog;
  showcaseState[kind][field] = control.value;
  const items = showcaseItems(kind);
  container.querySelector('.showcase-count').textContent = items.length + ' içerik';
  container.querySelector('.showcase-grid').innerHTML = items.map(showcaseCard).join('');
}

function showcaseItems(kind) {
  const { genre, order } = showcaseState[kind];
  const items = showcaseData(kind).filter(item => !genre || item.genre === genre);
  if (order === 'title') items.sort((a, b) => a.title.localeCompare(b.title, 'tr'));
  if (order === 'newest') items.sort((a, b) => b.year - a.year);
  return items;
}

function showcaseHero(kind) {
  const slides = showcaseData(kind).slice(0, 4);
  const index = showcaseState[kind].slide;
  const item = slides[index];
  const e = showcaseEscape;
  const title = item.id === 'm0' ? 'Dune <em>İkinci Bölüm</em>' : e(item.title);
  return `
    <section class="showcase-hero" aria-label="Öne çıkan içerikler">
      <img class="showcase-backdrop" src="${e(item.img)}" alt="" fetchpriority="high">
      <div class="showcase-copy" aria-live="polite">
        <p class="showcase-kicker">Öne çıkan ${kind === 'series' ? 'dizi' : 'film'}</p>
        <h2>${title}</h2>
        <p class="showcase-meta">${e(item.year)} <span>·</span> ${e(item.genre)} <span>·</span> ${e(item.time)}</p>
        <p class="showcase-description">${e(item.desc)}</p>
        <div class="showcase-actions">
          <button type="button" class="showcase-watch" data-play="${e(item.id)}">${icon('play')} İzle</button>
          <button type="button" class="showcase-details" data-open="${e(item.id)}">${icon('info')} Ayrıntılar</button>
        </div>
      </div>
      <div class="showcase-controls" aria-label="Öne çıkan içerikleri gez">
        <button type="button" aria-label="Önceki içerik" data-showcase-step="-1" onclick="showcaseMove(this, -1)">${icon('chevron-left')}</button>
        <span aria-label="${slides.length} içerikten ${index + 1}. içerik">${index + 1} <small>/</small> ${slides.length}</span>
        <button type="button" aria-label="Sonraki içerik" data-showcase-step="1" onclick="showcaseMove(this, 1)">${icon('chevron-right')}</button>
      </div>
    </section>`;
}

function showcaseCard(item) {
  const e = showcaseEscape;
  return `
    <button type="button" class="showcase-card" data-open="${e(item.id)}">
      <span class="showcase-poster">
        <img src="${e(item.poster)}" alt="" decoding="async" loading="lazy">
        <span class="showcase-poster-action" aria-hidden="true">${icon('arrow-up-right')}</span>
      </span>
      <strong title="${e(item.title)}">${e(item.title)}</strong>
      <small>${e(item.year)} · ${e(item.genre)}</small>
    </button>`;
}

function showcase(kind) {
  const { genre, order } = showcaseState[kind];
  const labels = kind === 'series' ? ['Diziler', 'Tüm diziler'] : ['Filmler', 'Tüm filmler'];
  const genres = [...new Set(showcaseData(kind).map(item => item.genre))].sort((a, b) => a.localeCompare(b, 'tr'));
  const items = showcaseItems(kind);
  const e = showcaseEscape;
  return `
    <div class="showcase" data-catalog="${kind}">

      ${showcaseHero(kind)}
      <section class="showcase-collection" aria-labelledby="showcase-collection-title">
        <div class="showcase-toolbar">
          <div class="showcase-collection-heading">
            <h2 id="showcase-collection-title">${labels[1]}</h2>
            <span class="showcase-count" role="status">${items.length} içerik</span>
          </div>
          <div class="showcase-filters">
            <label>${icon('list-filter')}
              <select aria-label="Tür" onchange="showcaseFilter(this, 'genre')"><option value="">Tüm türler</option>
                ${genres.map(value => `<option value="${e(value)}" ${genre === value ? 'selected' : ''}>${e(value)}</option>`).join('')}
              </select>
            </label>
            <label>${icon('arrow-down-up')}
              <select aria-label="Sıralama" onchange="showcaseFilter(this, 'order')">
                ${[['featured', 'Önerilen'], ['newest', 'En yeni'], ['title', 'Ada göre']].map(([value, label]) => `<option value="${value}" ${order === value ? 'selected' : ''}>${label}</option>`).join('')}
              </select>
            </label>
          </div>
        </div>
        <div class="showcase-grid">${items.map(showcaseCard).join('')}</div>
      </section>
    </div>`;
}

