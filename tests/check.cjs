const {chromium}=require('playwright-core'),assert=require('node:assert/strict')
;(async()=>{
const browser=await chromium.launch({channel:'chrome'})
try{
const p=await browser.newPage({viewport:{width:1440,height:920}})
p.setDefaultTimeout(3000)
const errors=[]
p.on('pageerror',e=>{console.log(e.message);errors.push(e)})
await p.goto(require('url').pathToFileURL(require('path').resolve('index.html')).href)
const click=s=>p.locator(s).first().click()
for(let i=0;i<5;i++){
 const go=()=>click('#switcher button:nth-child('+(i+2)+')')
 for(const width of [900,1440]){
 await p.setViewportSize({width,height:width===900?700:920})
 await go()
 await p.evaluate(async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode().catch(()=>{})))})
 assert.equal(await p.evaluate(()=>document.documentElement.scrollWidth),width);assert.equal(await p.evaluate(()=>[...document.images].filter(i=>!i.naturalWidth).length),0);console.log(i,width,await p.evaluate(()=>[document.documentElement.scrollWidth,document.images.length,[...document.images].filter(i=>!i.naturalWidth).length]))
 if(width===1440&&process.argv.includes('--capture'))await p.screenshot({path:'assets/view'+i+'.jpg',quality:86})
 }
 if(process.argv.includes('--quick'))continue
 await p.keyboard.press('Control+k')
 await p.fill('dialog input','xyz123')
 assert.match(await p.innerText('dialog'),/Sonuç bulunamadı/)
 await p.fill('dialog input','ntv');await click('#results button')
 await click('[title="Sonraki kanal"]')
 assert.match(await p.innerText('dialog'),/Eurosport/)
 await p.keyboard.press('Escape')
 await click('[data-page="movies"]');await click('.grid .tile');await click('dialog [data-play]')
 await click('#pause');await p.keyboard.press('Escape')
 await click('[data-page="home"]');await click('[data-page="series"]');await click('.grid .tile')
 await p.selectOption('dialog select','2');await click('.episodes button:nth-child(3)');await click('[title="10 saniye ileri"]');const pos=await p.inputValue('dialog input')
 await p.keyboard.press('Escape');await click('.grid .tile');assert.match(await p.innerText('dialog'),/S2 B3/)
 await click('dialog [data-play]');assert.ok(+await p.inputValue('dialog input')>=+pos && +pos>=10)
 await p.keyboard.press('Escape');await click('#switcher button')
 assert.equal(await p.locator('.compare img').count(),5)
 }
 assert.equal(errors.length,0)
}finally{await browser.close()}
})()

