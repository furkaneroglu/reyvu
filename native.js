let nativeChannel = null;
let nativeOrder = { field: null, direction: 1 };

function native() {
  const selected = channels.find(channel => channel.id === nativeChannel) ?? channels[0];
  nativeChannel = selected?.id ?? null;
  return `
    <section class="native" aria-label="Native konsepti">
      <div class="native-titlebar">
        <span class="native-brand-mark">${icon('play')}</span><strong>Vera</strong>
        <span class="native-title-label">Medya oynatıcı</span>
        <button type="button" class="native-top-search" data-search>${icon('search')}<span>İçerik ara</span></button>
      </div>
      <div class="native-shell">
        <aside class="native-sidebar">
          <span class="native-section-caption">Kütüphane</span>
          <nav aria-label="Kütüphane">
            <button type="button" aria-current="page" onclick="nativeReset()">${icon('tv')} Canlı TV</button>
            <button type="button" data-page="movies">${icon('film')} Filmler</button>
            <button type="button" data-page="series">${icon('clapperboard')} Diziler</button>
          </nav>
          <div class="native-source">
            <span class="native-source-icon">${icon('list')}</span>
            <div><strong>Vera Demo</strong><small>Örnek kaynak</small></div>
          </div>
        </aside>
        <div class="native-main">
          <div class="native-heading">
            <span>Kütüphane <span aria-hidden="true">/</span> Canlı TV</span>
            <h1>Canlı TV</h1>
          </div>
          <div class="native-content">
            <section class="native-list" aria-labelledby="native-list-title">
              <header class="native-pane-heading">
                <h2 id="native-list-title">Tüm kanallar</h2>
                <label class="native-filter">${icon('search')}<input oninput="nativeRenderTable()" placeholder="Kanal ara" aria-label="Kanal ara" /></label>
              </header>
              <div class="native-table-wrap">
                <table class="native-table">
                  <thead>
                    <tr>
                      <th scope="col" class="native-number">#</th>
                      ${nativeSortHeading('title', 'Kanal')}
                      ${nativeSortHeading('show', 'Yayındaki program')}
                    </tr>
                  </thead>
                  <tbody onkeydown="nativeNavigate(event)">${nativeRows('')}</tbody>
                </table>
                <p class="native-empty" hidden>Aramana uygun kanal bulunamadı.</p>
              </div>
              <footer class="native-list-footer" aria-live="polite">${channels.length} kanal</footer>
            </section>
            <section class="native-preview" aria-label="Seçili yayın">
              <header class="native-pane-heading"><h2>Yayın önizlemesi</h2>${icon('panel-right')}</header>
              <div class="native-preview-body">${nativePreview(selected)}</div>
            </section>
          </div>
        </div>
      </div>
      <footer class="native-status"><span><i></i> Örnek kaynak hazır</span><span>Vera Demo</span></footer>
    </section>`;
}

function nativeEscape(value) {
  const replacements = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
  return String(value ?? '').replace(/[&<>"']/g, character => replacements[character]);
}

function nativeFiltered(query) {
  const search = query.toLocaleLowerCase('tr').trim();
  const visible = channels.filter(channel => [channel.title, channel.show]
    .some(value => String(value ?? '').toLocaleLowerCase('tr').includes(search)));
  const { field, direction } = nativeOrder;
  if (field) {
    visible.sort((left, right) => direction * String(left[field] ?? '')
      .localeCompare(String(right[field] ?? ''), 'tr'));
  }
  return visible;
}

function nativeRows(query) {
  return nativeFiltered(query).map(channel => {
    const selected = channel.id === nativeChannel;
    const index = channels.indexOf(channel);
    return `<tr class="${selected ? 'native-selected' : ''}">
      <td class="native-number">${String(index + 1).padStart(2, '0')}</td>
      <td><button class="native-channel" type="button" data-native-index="${index}" onclick="nativeSelect(${index})" aria-pressed="${selected}">
        <img src="${nativeEscape(channel.logo)}" alt="" />
        <span>${nativeEscape(channel.title)}</span>
      </button></td>
      <td class="native-program">${nativeEscape(channel.show)}</td>
    </tr>`;
  }).join('');
}

function nativeSortHeading(field, label) {
  return `<th scope="col" aria-sort="${nativeSortDirection(field)}"><button type="button" data-native-sort="${field}" onclick="nativeSort('${field}')">${label} ${icon('arrow-up-down')}</button></th>`;
}

function nativeSortDirection(field) {
  if (nativeOrder.field !== field) return 'none';
  return nativeOrder.direction === 1 ? 'ascending' : 'descending';
}

function nativePreview(channel) {
  if (!channel) return '<p class="native-empty">Kaynakta kanal bulunamadı.</p>';
  const id = nativeEscape(channel.id);
  return `
    <div class="native-video">
      <img src="${nativeEscape(channel.img)}" alt="" />
      <span class="native-on-air"><i></i> Canlı</span>
      <button type="button" data-open="${id}" aria-label="Yayını oynat">${icon('play')}</button>
    </div>
    <div class="native-preview-info">
      <div class="native-station">
        <img src="${nativeEscape(channel.logo)}" alt="" />
        <div><small>${nativeEscape(channel.title)}</small><h3>${nativeEscape(channel.show)}</h3></div>
      </div>
      <button type="button" class="native-watch" data-open="${id}">${icon('play')} Yayını izle</button>
      <dl>
        <div><dt>Kaynak</dt><dd>Vera Demo</dd></div>
        <div><dt>İçerik türü</dt><dd>Canlı yayın</dd></div>
      </dl>
    </div>`;
}

function nativeRenderTable() {
  const root = document.querySelector('.native');
  if (!root) return;
  const query = root.querySelector('.native-filter input').value;
  const visible = nativeFiltered(query);
  root.querySelector('tbody').innerHTML = nativeRows(query);
  root.querySelector('.native-table-wrap .native-empty').hidden = Boolean(visible.length);
  root.querySelector('.native-list-footer').textContent = `${visible.length} kanal`;
  root.querySelectorAll('[data-native-sort]').forEach(button => {
    button.parentElement.setAttribute('aria-sort', nativeSortDirection(button.dataset.nativeSort));
  });
}

function nativeSort(field) {
  nativeOrder = { field, direction: nativeOrder.field === field ? -nativeOrder.direction : 1 };
  nativeRenderTable();
}

function nativeSelect(index) {
  const channel = channels[index];
  const root = document.querySelector('.native');
  if (!channel || !root) return;
  nativeChannel = channel.id;
  root.querySelectorAll('.native-channel').forEach(button => {
    const isSelected = Number(button.dataset.nativeIndex) === index;
    button.setAttribute('aria-pressed', String(isSelected));
    button.closest('tr').classList.toggle('native-selected', isSelected);
  });
  root.querySelector('.native-preview-body').innerHTML = nativePreview(channel);
}

function nativeNavigate(event) {
  if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;
  const buttons = [...event.currentTarget.querySelectorAll('.native-channel')];
  const current = buttons.indexOf(event.target);
  if (current === -1) return;
  event.preventDefault();
  const destinations = { ArrowDown: current + 1, ArrowUp: current - 1, Home: 0, End: buttons.length - 1 };
  buttons[Math.max(0, Math.min(buttons.length - 1, destinations[event.key]))].focus();
}

function nativeReset() {
  const filter = document.querySelector('.native-filter input');
  filter.value = '';
  nativeOrder = { field: null, direction: 1 };
  nativeRenderTable();
}
