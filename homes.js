const sections={home:'Ana sayfa',live:'Canlı TV',movies:'Filmler',series:'Diziler',saved:'Listem',recent:'İzlemeye devam et'}
const glyphs={home:'house',live:'tv',movies:'film',series:'clapperboard',saved:'bookmark',recent:'history'}
const mark='<span class="mark"><i></i><i></i></span>vera'
const navBtn=k=>`<button data-page="${k}">${icon(glyphs[k])}${sections[k]}</button>`
function row(title,k,html){
 return `<section class="shelf"><header><h2>${title}</h2><button data-page="${k}">Tümü ${icon('chevron-right')}</button></header><div class="tiles ${k}row">${html}</div></section>`
}
function tile(x){
 const p=progress[x.id]
 return `<button class="tile" data-open="${x.id}"><img src="${x.logo||x.poster}" alt=""><strong>${x.title}</strong><small>${x.show||x.year+' · '+x.genre}</small></button>`
}
let featured=0, flowAt=0
function hub(){
 const heroes=[series[0],movies[3],series[2],movies[7]],x=heroes[featured]
 return `<div class="hub"><aside><div class="word">${mark}</div>
 ${['home','live','movies','series'].map(navBtn).join('')}<hr>${navBtn('saved')}${navBtn('recent')}
 <footer>${icon('circle-user-round')} Kişisel profil</footer></aside>
 <div class="hubmain"><header><h2>Ana sayfa</h2><button class="find" data-search>${icon('search')} Kanal, film veya dizi ara <kbd>Ctrl K</kbd></button></header>
 <section class="feature" style="background-image:linear-gradient(90deg,#0a0e12e8,transparent 87%),linear-gradient(0deg,#080c1280,transparent 60%),url(${x.img})">
 <div class="eyebrow">ÖNE ÇIKAN ${x.id[0]=='s'?'DİZİ':'FİLM'}</div><h1>${x.title}</h1><span>${x.year}　·　${x.genre}　·　${x.time}</span><p>${x.desc}</p>
 <div class="actions"><button class="primary" data-play="${x.id}">${icon('play')} İzle</button><button data-open="${x.id}">${icon('info')} Ayrıntılar</button></div>
 <div class="dots">${heroes.map((h,i)=>`<button aria-label="${h.title}" aria-pressed="${i===featured}" onclick="featured=${i};render()"> </button>`).join('')}</div></section>
 ${row('Canlı TV','live',channels.slice(0,7).map(tile).join(''))}
 ${row('İzlemeye devam et','recent',recent().slice(0,4).map(resumeTile).join(''))}
 ${row('Filmler','movies',movies.map(tile).join(''))}
 ${row('Diziler','series',series.map(tile).join(''))}</div></div>`
}
function resumeTile(x){
 const p=progress[x.id]
 return `<button data-play="${x.id}" class="resume"><div><img src="${x.img}" alt=""><i style="width:${p.pos/lengthOf(x)*100}%"></i></div><strong>${x.title}</strong><small>${episode(x)}${Math.ceil((lengthOf(x)-p.pos)/60)} dk kaldı</small></button>`
}
function flow(){
 const list=recent(),x=list[flowAt%list.length],p=progress[x.id]
 return `<div class="flow" style="background-image:linear-gradient(0deg,#080b12 1%,transparent 80%),linear-gradient(90deg,#080b12aa,transparent),url(${x.img})">
 <header><div class="word">${mark}</div><nav>${['live','movies','series','saved'].map(navBtn).join('')}</nav><button data-search aria-label="Ara">${icon('search')}</button></header>
 <div class="focus"><div class="eyebrow">KALDIĞIN YERDEN</div><h1>${x.title}</h1><p>${episode(x)}${Math.ceil((lengthOf(x)-p.pos)/60)} dakika kaldı</p>
 <div class="track"><i style="width:${p.pos/lengthOf(x)*100}%"></i></div><div class="actions"><button class="primary" data-play="${x.id}">${icon('play')} Devam et</button><button data-open="${x.id}">${icon('info')} Ayrıntılar</button></div></div>
 <section><h3>Son izlediklerin</h3><div class="recentline">${list.map((h,i)=>`<button aria-pressed="${h===x}" onclick="flowAt=${i};render()"><img src="${h.img}" alt=""><b>${h.title}</b></button>`).join('')}</div></section></div>`
}

