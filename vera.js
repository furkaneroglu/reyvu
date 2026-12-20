const root=document.querySelector('#root'),modal=document.querySelector('#modal')
const labels={home:'Ana sayfa',live:'Canlı TV',movies:'Filmler',series:'Diziler',saved:'Listem',recent:'İzleme geçmişi'}
const symbols={home:'house',live:'tv',movies:'film',series:'clapperboard',saved:'bookmark',recent:'history'}
const norm=t=>t.toLocaleLowerCase('tr').normalize('NFD').replace(/[\u0300-\u036f]/g,'').replaceAll('ı','i')
let page='home',featured=0,active=null,playing=false,muted=false,volume=65
let state={}
try{state=JSON.parse(localStorage.veraDesktop)||{}}catch{}
let progress=state.progress??{m1:{pos:4080},s2:{pos:1260,s:1,e:4},s1:{pos:2190,s:1,e:2},m3:{pos:2700}}
let saved=state.saved??['s0','m0'],historyIds=state.historyIds??Object.keys(progress),points=state.points??{}
let lastChannel=historyIds.find(id=>id.startsWith('c'))||'c0'
const keyFor=(id,s,e)=>[id,s,e].join('-')
function save(){
 for(const [id,p] of Object.entries(progress))if(id.startsWith('s'))points[keyFor(id,p.s,p.e)]=p.pos
 try{localStorage.veraDesktop=JSON.stringify({progress,saved,historyIds,points})}catch{}
}
function remember(id){historyIds=[id,...historyIds.filter(i=>i!==id)];save()}
function rememberChannel(id){lastChannel=id;remember(id)}
function recent(){return historyIds.map(byId).filter(Boolean)}
const lengthOf=x=>(x.id[0]=='s'?50:x.duration)*60
const episode=x=>x.id[0]=='s'?`S${progress[x.id]?.s||1} B${progress[x.id]?.e||1} · `:''
const rail=document.querySelector('#rail'),bar=document.querySelector('#bar')
const navItem=k=>`<button data-page="${k}" title="${labels[k]}">${icon(symbols[k])}<span>${labels[k]}</span></button>`
rail.innerHTML=`<div class="word"><span class="mark"><i></i><i></i></span><span>vera</span></div>
${['home','live','movies','series'].map(navItem).join('')}<hr>${navItem('saved')}${navItem('recent')}
<button id="keys" title="Klavye kısayolları" onclick="shortcuts()">${icon('keyboard')}<span>Kısayollar</span></button>`
bar.innerHTML=`<h1></h1><button class="find" data-search>${icon('search')} Kanal, film veya dizi ara <kbd>Ctrl K</kbd></button>`
function shortcuts(){
 popup('<div class="info"><h2>Klavye kısayolları</h2>'+[['Arama','Ctrl K  /'],['Oynat veya duraklat','Boşluk'],['Tam ekran','F'],['Sesi aç veya kapat','M'],['Film ve dizide 10 saniye atla','←  →'],['Kanal değiştir','↑  ↓'],['Geri dön','Esc']].map(([t,k])=>'<p class="keyline">'+t+'<kbd>'+k+'</kbd></p>').join('')+'</div>')
}
function navigate(to,id){
 if(modal.open)modal.close()
 page=to
 for(const b of rail.querySelectorAll('[data-page]'))b.setAttribute('aria-current',b.dataset.page===page?'page':'false')
 document.title='Vera · '+labels[page];bar.querySelector('h1').textContent=labels[page]
 root.dataset.page=page
 root.innerHTML=page==='home'?dashboard():page==='live'?tv():['movies','series'].includes(page)?showcase(page):collection()
 if(page==='live')tune(id||lastChannel,!!id)
 scrollTo(0,0)
}
function card(x){
 return `<button class="tile" data-open="${x.id}"><img src="${x.poster}" alt=""><strong>${x.title}</strong><small>${x.year} · ${x.genre}</small></button>`
}
function historyTile(x){
 const p=progress[x.id]
 return `<button class="resume" data-${x.logo?'open':'play'}="${x.id}"><div><img src="${x.img}" alt="">${x.logo?'<b>● CANLI</b>':'<i style="width:'+p.pos/lengthOf(x)*100+'%"></i>'}</div><strong>${x.title}</strong><small>${x.show||episode(x)+(p.pos?Math.ceil((lengthOf(x)-p.pos)/60)+' dk kaldı':'Baştan izle')}</small></button>`
}
function collection(){
 const list=page==='saved'?saved.map(byId):recent()
 return list.length?`<section class="grid ${page}grid">${list.map(page==='saved'?card:historyTile).join('')}</section>`:`<section class="empty">${icon(symbols[page])}<h2>${page==='saved'?'Listen henüz boş':'Henüz izlediğin içerik yok'}</h2><button data-page="movies">Filmlere göz at →</button></section>`
}
function hero(){
 const list=[series[0],movies[3],series[2],movies[7]],x=list[featured]
 return `<section class="feature" style="background-image:linear-gradient(90deg,#0a0e12ef,transparent 82%),linear-gradient(0deg,#080c1266,transparent 70%),url(${x.img})">
 <div class="eyebrow">ÖNE ÇIKAN ${x.id[0]==='s'?'DİZİ':'FİLM'}</div><h1>${x.title}</h1><span>${x.year}　·　${x.genre}　·　${x.time}</span><p>${x.desc}</p>
 <div class="actions"><button class="primary" data-play="${x.id}">${icon('play')} ${progress[x.id]?.pos?'Devam et':'İzle'}</button><button data-open="${x.id}">${icon('info')} Ayrıntılar</button></div>
 <div class="dots">${list.map((h,i)=>`<button aria-label="${h.title}" aria-pressed="${i===featured}" onclick="slide(${i})"></button>`).join('')}</div></section>`
}
function slide(i){
 featured=i;root.querySelector('.feature').outerHTML=hero()
 root.querySelector('.dots [aria-pressed=true]').focus({preventScroll:true})
}
function shelf(title,to,items){
 return `<section class="shelf"><header><h2>${title}</h2><button data-page="${to}">Tümü ${icon('chevron-right')}</button></header><div class="tiles ${to}row">${items.join('')}</div></section>`
}
function dashboard(){
 const stations=channels.slice(0,6).map(x=>`<button class="station" data-open="${x.id}"><img src="${x.logo}" alt=""><span><strong>${x.id==="c0"?"Nat Geo":x.title}</strong><small>${x.show}</small></span></button>`)
 return hero()+shelf('<i class="onair"></i>Canlı TV','live',stations)+(recent().length?shelf('İzlemeye devam et','recent',recent().slice(0,4).map(historyTile)):'')+shelf('Filmler','movies',movies.map(card))+shelf('Diziler','series',series.map(card))
}
