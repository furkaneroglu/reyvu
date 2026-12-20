const {chromium}=require('playwright-core'),assert=require('node:assert/strict')
;(async()=>{
 const browser=await chromium.launch({channel:'chrome'})
 try{
 const p=await browser.newPage()
 p.setDefaultTimeout(2500)
 const errors=[]
 p.on('pageerror',e=>{console.log(e.message);errors.push(e)})
 await p.goto(require('url').pathToFileURL(require('path').resolve('Vera.html')).href)
 const click=s=>p.locator(s).first().click()
 const nav=k=>click('#rail [data-page="'+k+'"]')
 for(const width of [900,1440]){
 await p.setViewportSize({width,height:width===900?700:920})
 for(const k of ['home','live','movies','series','saved','recent']){
 await nav(k)
 await p.evaluate(async()=>{await document.fonts.ready;await Promise.all([...document.images].map(i=>i.decode()))})
 const w=await p.evaluate(()=>document.documentElement.scrollWidth)
 console.log(k,width,w)
 if(process.argv.includes('--capture'))await p.screenshot({path:process.env.TEMP+'/iptvcheck/'+k+width+'.jpg',quality:91})
 assert.equal(w,width)
 }}
 await nav('home');await click('.station');await p.keyboard.press('ArrowDown')
 console.log(await p.innerText('.tv-now'))
 await nav('recent');assert.ok(await p.locator('.resume b').count())
 await nav('series');await click('.showcase-card[data-open="s0"]')
 await p.selectOption('dialog select','2');await click('.episodes button:nth-child(3)')
 await click('[title="10 saniye ileri"]');await p.keyboard.press('Escape')
 await click('.showcase-card[data-open="s0"]');await click('.episodes button:nth-child(2)')
 await p.keyboard.press('Escape');await p.reload();await nav('series')
 await click('.showcase-card[data-open="s0"]');await click('.episodes button:nth-child(3)')
 assert.ok(+await p.inputValue('dialog input')>=10)
 await p.keyboard.press('Escape');await p.keyboard.press('Control+k');await p.fill('dialog input','yildizlararasi');await click('#results button')
 assert.match(await p.innerText('dialog'),/Yıldızlararası/)
 await p.keyboard.press('Escape')
 await p.evaluate(()=>localStorage.veraDesktop=JSON.stringify({progress:{},historyIds:[],saved:[]}))
 await p.reload();await nav('recent');assert.ok(await p.locator('.empty').count())
 assert.equal(errors.length,0);console.log('OK')
 }finally{await browser.close()}
})()
