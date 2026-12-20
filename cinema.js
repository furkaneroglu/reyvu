let cinemaSlide = 0;
let cinemaCategory = 'movies';

function cinemaEscape(value) {
  return String(value ?? '').replace(/[&<>"']/g, char => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  })[char]);
}

function cinemaSelectSlide(next) {
  const featured = cinemaCategory === 'movies' ? movies : series;
  if (!featured.length) return;
  cinemaSlide = (next + featured.length) % featured.length;
  const old = document.querySelector('.cinema');
  if (!old) return;
  old.querySelector('.cinema-hero').outerHTML = cinemaHero();
  old.querySelector('.cinema-hero [data-slide-active]')?.focus({ preventScroll: true });
}

function cinemaSelectCategory(next) {
  if (cinemaCategory === next) return;
  cinemaCategory = next;
  cinemaSlide = 0;
  const old = document.querySelector('.cinema');
  if (!old) return;
  old.outerHTML = cinema();
  document.querySelector('.cinema [aria-current="page"]')?.focus({ preventScroll: true });
}

function cinemaHero() {
  const featured = cinemaCategory === 'movies' ? movies : series;
  const item = featured[cinemaSlide] ?? featured[0];
  if (!item) return '<section class="cinema-hero"></section>';
  const e = cinemaEscape;
  const isDune = /dune/i.test(item.title);
  return `
    <section class="cinema-hero" aria-label="Öne çıkan içerik" aria-roledescription="karusel">
      <img class="cinema-backdrop" src="${e(item.img)}" alt="" fetchpriority="high">
      <div class="cinema-hero-content">
        <p class="cinema-eyebrow"><span></span> ${cinemaCategory === 'movies' ? 'ÖNE ÇIKAN FİLM' : 'ÖNE ÇIKAN DİZİ'}</p>
        <h1>${isDune ? 'Dune<small>İkinci Bölüm</small>' : e(item.title)}</h1>
        <div class="cinema-meta">${[item.year, item.genre, item.time].filter(Boolean).map(v => `<span>${e(v)}</span>`).join('')}</div>
        <p class="cinema-summary">${e(item.desc)}</p>
        <div class="cinema-actions">
          <button class="cinema-primary" data-play="${e(item.id)}" type="button">${icon('play')} Şimdi izle</button>
          <button class="cinema-secondary" data-open="${e(item.id)}" type="button">${icon('info')} Ayrıntılar</button>
        </div>
      </div>
      <div class="cinema-carousel" aria-label="Öne çıkan içeriği değiştir">
        <button type="button" class="cinema-arrow" aria-label="Önceki içerik" onclick="cinemaSelectSlide(cinemaSlide - 1)">${icon('chevron-left')}</button>
        ${featured.map((entry, index) => `<button type="button" class="cinema-dot" aria-label="${e(entry.title)}" aria-pressed="${cinemaSlide === index}" ${cinemaSlide === index ? 'data-slide-active' : ''} onclick="cinemaSelectSlide(${index})"></button>`).join('')}
        <button type="button" class="cinema-arrow" aria-label="Sonraki içerik" onclick="cinemaSelectSlide(cinemaSlide + 1)">${icon('chevron-right')}</button>
      </div>
    </section>`;
}

function cinemaPoster(item) {
  const e = cinemaEscape;
  return `
    <button type="button" class="cinema-poster" data-open="${e(item.id)}">
      <span class="cinema-poster-art"><img src="${e(item.poster || item.img)}" alt=""><span class="cinema-poster-play" aria-hidden="true">${icon('play')}</span></span>
      <strong>${e(item.title)}</strong>
      <small>${[item.year, item.genre].filter(Boolean).map(e).join(' · ')}</small>
    </button>`;
}

function cinema() {
  const featuredFilms = cinemaCategory === 'movies';
  const shelf = featuredFilms ? movies : series;
  const shelfTitle = featuredFilms ? 'Öne çıkan filmler' : 'Öne çıkan diziler';
  return `
    <div class="cinema">
      <header class="cinema-nav">
        <div class="cinema-brand" aria-label="Vera"><span class="cinema-brand-mark" aria-hidden="true">V</span><span>VERA</span></div>
        <nav aria-label="İçerik türleri">
          <button type="button" onclick="cinemaSelectCategory('movies')" ${featuredFilms ? 'aria-current="page"' : ''}>Filmler</button>
          <button type="button" onclick="cinemaSelectCategory('series')" ${featuredFilms ? '' : 'aria-current="page"'}>Diziler</button>
          <button type="button" data-page="live">Canlı TV</button>
        </nav>
        <button type="button" data-search class="cinema-search" aria-label="İçerik ara">${icon('search')} <span>Ara</span><kbd>/</kbd></button>
      </header>
      ${cinemaHero()}
      <main class="cinema-library">
        <div class="cinema-row-heading">
          <h2>${shelfTitle}</h2>
          <button type="button" data-page="${cinemaCategory}">Tümünü gör ${icon('arrow-right')}</button>
        </div>
        <div class="cinema-posters">${shelf.map(cinemaPoster).join('')}</div>
        <div class="cinema-row-heading cinema-other-heading">
          <h2>${featuredFilms ? 'Diziler' : 'Filmler'}</h2>
          <button type="button" data-page="${featuredFilms ? 'series' : 'movies'}">Tümünü gör ${icon('arrow-right')}</button>
        </div>
        <div class="cinema-posters">${(featuredFilms ? series : movies).map(cinemaPoster).join('')}</div>
      </main>
    </div>`;
}

