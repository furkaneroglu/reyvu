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
 modal.querySelector('#results').innerHTML=allItems.filter(x=>norm(x.title+' '+(x.show||'')).includes(norm(q.trim()))).map(x=>`<button data-open="${x.id}"><img src="${x.logo||x.img}" alt="">${x.title}<small>${x.show|| (x.id[0]==='m'?'Film':'Dizi')}</small></button>`).join('')||'Sonuç bulunamadı.'
}
function details(id,season=progress[id]?.s||1){
 const x=byId(id),p=progress[id]
 if(x.logo)return navigate('live',id)
 popup(`<img class="cover" src="${x.img}" alt=""><div class="info"><h1>${x.title}</h1><small>${x.year}　·　${x.genre}　·　${x.time}</small><p>${x.desc}</p>
 <div class="actions"><button class="primary" data-play="${id}">${icon('play')}${p?.pos?episode(x)+'Devam et':'İzle'}</button>
 <button onclick="toggleSaved('${id}',${season})">${saved.includes(id)?icon('check')+' Listemde':icon('plus')+' Listeme ekle'}</button></div>
 ${id[0]==='s'?`<select aria-label="Sezon" onchange="details('${id}',+this.value)">${Array.from({length:x.duration},(_,j)=>`<option value="${j+1}" ${season===j+1?'selected':''}>${j+1}. Sezon</option>`).join('')}</select>
 <div class="episodes">${Array.from({length:8},(_,j)=>`<button onclick="play('${id}',${season},${j+1})">${icon('play')}${j+1}. Bölüm <small>${points[keyFor(id,season,j+1)]?'Devam et':'50 dk'}</small></button>`).join('')}</div>`:''}</div>`)
}
function toggleSaved(id,s){saved=saved.includes(id)?saved.filter(i=>i!==id):[...saved,id];save();details(id,s);if(page==='saved')root.innerHTML=collection()}
const timeText=t=>new Date(t*1000).toISOString().slice(11,19)
function play(id,s,e){
 const x=byId(id),p=progress[id]
 save()
 const point=s?{pos:points[keyFor(id,s,e)]||0,s,e}:p||{pos:0,s:1,e:1}
 progress[id]=point
 remember(id)
 popup(`<div class="stage" style="background-image:linear-gradient(0deg,#000e,transparent 47%,#0006),url(${x.img})">
 <span>Örnek oynatıcı</span><div><h2>${x.title}</h2><p>${x.show||episode(x).replace(' · ','')}</p>
 ${x.logo?'':`<input aria-label="İlerleme" type="range" max="${lengthOf(x)}" value="${progress[id].pos}" oninput="seek(+this.value)">`}
 <section><button id="pause" aria-label="Oynat veya duraklat" onclick="pause()"></button>
 <button title="10 saniye geri" onclick="seek(progress[active.id].pos-10)">${icon('rotate-ccw')}</button><button title="10 saniye ileri" onclick="seek(progress[active.id].pos+10)">${icon('rotate-cw')}</button><small id="clock"></small>
 <button id="volume" aria-label="Ses" onclick="toggleMute()"></button><input aria-label="Ses düzeyi" type="range" value="${volume}" oninput="volume=+this.value;muted=!volume;sync()">
 <button title="Tam ekran" onclick="document.fullscreenElement?document.exitFullscreen():this.closest('.stage').requestFullscreen()">${icon('maximize')}</button></section></div></div>`)
 modal.className='player';active=x;playing=true;sync();modal.querySelector('#pause').focus()
}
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
 modal.querySelector('[aria-label="Ses düzeyi"]').value=muted?0:volume
 modal.querySelector('#pause').innerHTML=icon(playing?'pause':'play')
 modal.querySelector('#volume').innerHTML=icon(muted?'volume-x':'volume-2')
 if(!x.logo){
 const pos=progress[x.id].pos
 modal.querySelector('input').value=pos
 modal.querySelector('#clock').textContent=timeText(pos)+' / '+timeText(lengthOf(x))
 }
}
setInterval(()=>{if(active&&playing&&!active.logo)seek(progress[active.id].pos+1)},1000)

function toggleMute(){muted=!muted;if(!muted&&!volume)volume=50;sync()}
modal.onclose=()=>{
 if(modal.open)return
 if(active&&(page==='home'||page==='recent')){
  const y=scrollY;root.innerHTML=page==='home'?dashboard():collection();scrollTo(0,y)
 }
 active=null;playing=false
}
document.addEventListener('click',ev=>{
 const b=ev.target.closest('button')
 if(!b)return
 const d=b.dataset
 if(d.open)details(d.open)
 if(d.play)play(d.play)
 if(d.page)navigate(d.page)
 if('search' in d)search()
})
document.addEventListener('keydown',ev=>{
 const k=ev.key.toLowerCase()
 if((ev.ctrlKey&&k==='k'||k==='/'&&!ev.target.matches('input'))&&!modal.open&&!document.fullscreenElement){ev.preventDefault();search();return}
 if(modal.open&&active){
 if(k===' '){ev.preventDefault();pause()}
 if(k==='m')toggleMute()
 if(k==='f')modal.querySelector('[title="Tam ekran"]').click()
 if(['arrowleft','arrowright'].includes(k)&&!ev.target.matches('input'))seek(progress[active.id].pos+(k==='arrowleft'?-10:10))
 }else if(!modal.open&&k==='escape'&&!document.fullscreenElement&&page!=='home'&&!ev.target.matches('input'))navigate('home')
})
save()
navigate('home')
