const channels=['National Geographic','TRT 1','NTV','Eurosport 1','BBC Earth','CNN Türk','Discovery','TV8','TRT Müzik','beIN Sports','Kanal D','Star TV'].map((title,i)=>({
 id:'c'+i,title,img:'assets/c'+i+'.jpg',logo:'data:image/svg+xml;charset=utf-8,'+encodeURIComponent(makeLogo(title,i)),
 category:['Belgesel','Kültür','Haber','Spor','Belgesel','Haber','Belgesel','Kültür','Kültür','Spor','Kültür','Kültür'][i],
 show:['Vahşi Doğa','İstanbul Sokakları','Akşam Haberleri','Atletizm','Yırtıcılar','Gündem','Zirveye Doğru','O Ses Türkiye','Akustik','Maç Zamanı','Uzak Şehir','Sahipsizler'][i]
}))
function catalog(type,rows){return rows.map(([title,year,genre,duration,desc],i)=>{
 const id=type+i
 return {id,title,year,genre,duration,desc,time:type==='m'?Math.floor(duration/60)+' sa '+duration%60+' dk':duration+' sezon',img:'assets/'+id+'.jpg',poster:'assets/'+id+'p.jpg'}
})}
const movies=catalog('m',[
['Dune: İkinci Bölüm',2024,'Bilim kurgu',166,'Paul Atreides, ailesinin intikamını almak için Chani ve Fremenlerle birlikte Arrakis çöllerinde savaşır.'],
['Yıldızlararası',2014,'Bilim kurgu',169,'Dünya yaşanmaz hâle gelirken bir grup astronot insanlığa yeni bir yuva aramak için yola çıkar.'],
['Oppenheimer',2023,'Biyografi',180,'Bir fizikçi dünyayı değiştiren bir projenin ardından kendi kararlarıyla yüzleşir.'],
['Blade Runner 2049',2017,'Bilim kurgu',164,'Bir memur, Los Angeles’ın karanlık sokaklarında geçmişe dair bir sırrın izini sürer.'],
['Başlangıç',2010,'Gerilim',148,'Rüyalara giren bir ekip bu kez bir düşünceyi zihne yerleştirmeyi dener.'],
['Dune',2021,'Macera',155,'Genç Paul ve ailesi çöl gezegeni Arrakis’e doğru yola çıkar.'],
['Örümcek-Adam: Örümcek-Evrenine Geçiş',2023,'Animasyon',140,'Miles, çoklu evrenin farklı köşelerinden gelen kahramanlarla karşılaşır.'],
['Top Gun: Maverick',2022,'Aksiyon',130,'Maverick, imkânsız görünen bir görev için genç pilotları eğitir.']])
const series=catalog('s',[
['Andor',2022,'Bilim kurgu',2,'İmparatorluğun gölgesinde, Cassian Andor’un geçmişini arayışı onu büyüyen bir isyanın kalbine sürükler.'],
['Severance',2022,'Gizem',2,'İş ve özel hayatlarına ait anıları ayrılan bir ekip, şirketin sırlarını araştırır.'],
['The Last of Us',2023,'Dram',2,'Joel ve Ellie, yıkılmış bir dünyanın ortasında hayatta kalmak için birbirine güvenmek zorundadır.'],
['Stranger Things',2016,'Gizem',5,'Hawkins’te bir çocuğun kaybolması, kasabayı başka bir dünyaya bağlayan kapıyı aralar.'],
['Breaking Bad',2008,'Dram',5,'Bir kimya öğretmeninin hayatı aldığı bir haberle yön değiştirir.'],
['Wednesday',2022,'Fantastik',2,'Wednesday, Nevermore Akademisi’nde bir dizi tuhaf olayı araştırır.'],
['House of the Dragon',2022,'Fantastik',2,'Targaryen ailesinin içinde taht kavgası başlar.'],
['Black Mirror',2011,'Bilim kurgu',7,'Teknolojinin gündelik hayatı değiştirdiği farklı geleceklerden öyküler.']])
const allItems=[...channels,...movies,...series], byId=id=>allItems.find(x=>x.id===id)
function icon(name){
 const key=name.replace(/(^|-)(\w)/g,(_,a,b)=>b.toUpperCase())
 return '<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">'+(lucide[key]||lucide.Circle).map(([tag,attrs])=>'<'+tag+' '+Object.entries(attrs).map(([k,v])=>k+'="'+v+'"').join(' ')+'/>').join('')+'</svg>'
}
