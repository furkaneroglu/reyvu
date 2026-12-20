const root=document.querySelector('#root'),modal=document.querySelector('#modal'),switcher=document.querySelector('#switcher')
const modes=['Hub','Live','Cinema','Native','Flow'], views=[hub,live,cinema,native,flow]
const blurbs=['Medya merkezi','Canlı yayın','Sinema kataloğu','Windows masaüstü','Kaldığın yerden']
let mode=0, page='home', active=null, playing=false, muted=false, volume=65
let progress={m1:{pos:4080},s2:{pos:1260,s:1,e:4},s1:{pos:2190,s:1,e:2},m3:{pos:2700}}, saved=['s0','m0']
try{const state=JSON.parse(localStorage.vera1); progress=state.progress;saved=state.saved}catch{}
function save(){try{localStorage.vera1=JSON.stringify({progress,saved})}catch{}}
const recent=()=>Object.keys(progress).map(byId)
const lengthOf=x=>(x.id[0]=='s'?50:x.duration)*60
const episode=x=>x.id[0]=='s'?`S${progress[x.id]?.s||1} B${progress[x.id]?.e||1} · `:''
function change(i){
 modal.close();mode=i;page='home';flowAt=0
 document.body.dataset.theme=modes[i]||'all'
 switcher.innerHTML=`<button onclick="change(-1)" aria-pressed="${i<0}">${icon('layout-grid')}<span>Karşılaştır</span></button>`+modes.map((m,j)=>`<button onclick="change(${j})" aria-pressed="${i===j}"><small>0${j+1}</small>${m}</button>`).join('')
 render()
}
function render(){
 root.innerHTML=mode<0?`<section class="compare"><div class="word">${mark}</div><h1>Tasarım karşılaştırması</h1><div>${modes.map((m,i)=>`<button onclick="change(${i})"><img src="assets/view${i}.jpg" alt=""><strong>0${i+1}　${m}</strong> · ${blurbs[i]}</button>`).join('')}</div></section>`:page==='home'?views[mode]():library()
 window.scrollTo(0,0)
}
function library(){
 const list=({live:channels,movies,series,recent:recent(),saved:saved.map(byId)})[page]
 return `<div class="library"><header><button data-page="home">${icon('arrow-left')} ${modes[mode]}</button><button data-search>${icon('search')} Ara</button></header><h1>${sections[page]}</h1><div class="grid ${page}grid">${list.map(page==='recent'?resumeTile:tile).join('')||'Listen boş. Film veya dizi ayrıntılarından içerik ekleyebilirsin.'}</div></div>`
}
function popup(html){
 playing=false;active=null
 modal.className='';modal.innerHTML=`<button class="close" aria-label="Kapat" onclick="modal.close()">${icon('x')}</button>`+html
 if(!modal.open)modal.showModal()
 modal.scrollTop=0
}
function search(){
 popup(`<div class="searchbox"><input type="search" placeholder="Kanal, film veya dizi ara" aria-label="Ara" oninput="results(this.value)"><div id="results"></div></div>`)
 results('');modal.querySelector('input').focus()
}
function results(q){
 const norm=t=>t.toLocaleLowerCase('tr').normalize('NFD').replace(/[\u0300-\u036f]/g,'').replaceAll('ı','i')
 modal.querySelector('#results').innerHTML=allItems.filter(x=>norm(x.title+' '+(x.show||'')).includes(norm(q.trim()))).map(x=>`<button data-open="${x.id}"><img src="${x.logo||x.img}" alt="">${x.title}<small>${x.show|| (x.id[0]==='m'?'Film':'Dizi')}</small></button>`).join('')||'Sonuç bulunamadı.'
}
function details(id,season=progress[id]?.s||1){
 const x=byId(id),p=progress[id]
 if(x.logo)return play(id)
 popup(`<img class="cover" src="${x.img}" alt=""><div class="info"><h1>${x.title}</h1><small>${x.year}　·　${x.genre}　·　${x.time}</small><p>${x.desc}</p>
 <div class="actions"><button class="primary" data-play="${id}">${icon('play')}${p?.pos?episode(x)+'Devam et':'İzle'}</button>
 <button onclick="toggleSaved('${id}',${season})">${saved.includes(id)?icon('check')+' Listemde':icon('plus')+' Listeme ekle'}</button></div>
 ${id[0]==='s'?`<select aria-label="Sezon" onchange="details('${id}',+this.value)">${Array.from({length:x.duration},(_,j)=>`<option value="${j+1}" ${season===j+1?'selected':''}>${j+1}. Sezon</option>`).join('')}</select>
 <div class="episodes">${Array.from({length:8},(_,j)=>`<button onclick="play('${id}',${season},${j+1})">${icon('play')}${j+1}. Bölüm <small>${p?.s===season&&p?.e===j+1?'Devam et':'50 dk'}</small></button>`).join('')}</div>`:''}</div>`)
}
function toggleSaved(id,s){saved=saved.includes(id)?saved.filter(i=>i!==id):[...saved,id];save();details(id,s);if(page==='saved')render()}
const timeText=t=>new Date(t*1000).toISOString().slice(11,19)
function play(id,s,e){
 const x=byId(id),p=progress[id]
 if(!x.logo){
 const point=(p&&(!s||p.s===s&&p.e===e))?p:{pos:0,s:s||1,e:e||1}
 delete progress[id];progress={[id]:point,...progress};save()
 }
 popup(`<div class="stage" style="background-image:linear-gradient(0deg,#000e,transparent 47%,#0006),url(${x.img})">
 <span>Örnek oynatıcı</span><div><h2>${x.title}</h2><p>${x.show||episode(x).replace(' · ','')}</p>
 ${x.logo?'':`<input aria-label="İlerleme" type="range" max="${lengthOf(x)}" value="${progress[id].pos}" oninput="seek(+this.value)">`}
 <section><button id="pause" aria-label="Oynat veya duraklat" onclick="pause()"></button>
 ${x.logo?`<button title="Önceki kanal" onclick="zap(-1)">${icon('skip-back')}</button><button title="Sonraki kanal" onclick="zap(1)">${icon('skip-forward')}</button><b>● CANLI</b>`:`<button title="10 saniye geri" onclick="seek(progress[active.id].pos-10)">${icon('rotate-ccw')}</button><button title="10 saniye ileri" onclick="seek(progress[active.id].pos+10)">${icon('rotate-cw')}</button><small id="clock"></small>`}
 <button id="volume" aria-label="Ses" onclick="muted=!muted;sync()"></button><input aria-label="Ses düzeyi" type="range" value="${volume}" oninput="volume=+this.value;muted=!volume;sync()">
 <button title="Tam ekran" onclick="document.fullscreenElement?document.exitFullscreen():this.closest('.stage').requestFullscreen()">${icon('maximize')}</button></section></div></div>`)
 modal.className='player';active=x;playing=true;sync();modal.querySelector('#pause').focus()
}
function zap(n){play(channels[(channels.indexOf(active)+n+channels.length)%channels.length].id)}
function pause(){playing=!playing;sync()}
function seek(t){
 const max=lengthOf(active)
 progress[active.id].pos=Math.max(0,Math.min(max,t))
 if(t>=max){playing=false;progress[active.id].pos=0}
 save();sync()
}
function sync(){
 const x=active
 if(!x)return
 modal.querySelector('#pause').innerHTML=icon(playing?'pause':'play')
 modal.querySelector('#volume').innerHTML=icon(muted?'volume-x':'volume-2')
 if(!x.logo){
 const pos=progress[x.id].pos
 modal.querySelector('input').value=pos
 modal.querySelector('#clock').textContent=timeText(pos)+' / '+timeText(lengthOf(x))
 }
}
setInterval(()=>{if(active&&playing&&!active.logo)seek(progress[active.id].pos+1)},1000)
modal.onclose=()=>{if(active&&!active.logo&&mode>=0&&(page==='recent'||page==='home'&&[0,4].includes(mode))){const y=scrollY;flowAt=0;render();scrollTo(0,y)}active=null;playing=false}
document.addEventListener('click',ev=>{
 const b=ev.target.closest('button')
 if(!b)return
 const d=b.dataset
 if(d.open){if(document.fullscreenElement)document.exitFullscreen();details(d.open)}
 if(d.play)play(d.play)
 if(d.page){page=d.page;render()}
 if('search' in d)search()
})
document.addEventListener('keydown',ev=>{
 const k=ev.key
 if((ev.ctrlKey&&k.toLowerCase()==='k'||k==='/'&&!modal.open&&!ev.target.matches('input'))&&mode>=0){ev.preventDefault();search();return}
 if(modal.open){
 if(active&&k===' '&&!ev.target.matches('button:not(.close)')){ev.preventDefault();pause()}
 if(active&&['ArrowLeft','ArrowRight'].includes(k)&&!ev.target.matches('input')){
 const n=k==='ArrowLeft'?-1:1
 active.logo?zap(n):seek(progress[active.id].pos+n*10)
 }
 }else if(k==='Escape'){if(page!=='home'){page='home';render()}else change(-1)}
})
change(-1)


