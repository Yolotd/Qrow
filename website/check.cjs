const {chromium}=require('playwright'),assert=require('node:assert/strict')
const path=require('node:path'),fs=require('node:fs'),{pathToFileURL}=require('node:url')
;(async()=>{
const browser=await chromium.launch({channel:'msedge',headless:true})
try{
 const dir=path.join(__dirname,'screenshots')
 fs.mkdirSync(dir,{recursive:true})
 const p=await browser.newPage({reducedMotion:'reduce'})
 const errors=[]
 p.on('pageerror',e=>errors.push(e.message))
 p.on('console',m=>{if(m.type()==='error')errors.push(m.text())})
 await p.route(/^https?:/,route=>{errors.push(route.request().url());route.abort()})
 await p.goto(pathToFileURL(path.join(__dirname,'public','index.html')).href)
 for(const [width,height] of [[1440,900],[1366,768],[1024,768],[768,1024],[390,844],[320,650]]){
  await p.setViewportSize({width,height});await p.evaluate(()=>window.scrollTo(0,0));await p.mouse.move(3,3);await p.waitForTimeout(180)
  const check=async()=>assert.deepEqual(await p.evaluate(()=>[...document.querySelectorAll('html,.row,.meta,.taskbar,.paneltop,.tag')].filter(x=>x.scrollWidth>x.clientWidth+1).map(x=>x.className||x.tagName)),[],String(width))
  await check()
  const repo=p.locator('header nav .repo')
  assert.equal(await repo.count(),1)
  assert.ok(await repo.isVisible())
  assert.equal(await repo.getAttribute('href'),'https://github.com/Yolotd/Qrow')
  assert.equal(await repo.getAttribute('target'),'_blank')
  assert.equal(await repo.getAttribute('rel'),'noopener noreferrer')
  assert.ok(await p.evaluate(()=>{
   const items=[...document.querySelectorAll('header a')].map(a=>a.getBoundingClientRect()).filter(r=>r.width)
   return items.every((r,i)=>r.left>=0 && r.right<=innerWidth && (!i||r.left>=items[i-1].right+4))
  }), 'Header overlap at '+width)
  await p.screenshot({path:path.join(dir,'website-'+width+'.png'),fullPage:width===390||width===1440})
  await p.click('.switch button:nth-child(2)')
  assert.equal(await p.locator('#chips span').first().textContent(),'24%')
  await p.click('.switch button:first-child')
  for(let i=0;i<4;i++){
   await p.click('#chips [data-pick="'+i+'"]')
   await check()
   await p.click('#back')
  }
 }
 await p.click('#theme')
 assert.equal(await p.getAttribute('#theme','aria-pressed'),'true')
 await p.click('#screen .row:first-child');await p.keyboard.press('Escape')
 assert.equal(await p.locator('#screen button').count(),4)
 assert.equal(await p.locator('img').evaluateAll(list=>list.every(i=>i.complete&&i.naturalWidth>0)),true)
 for(const a of await p.locator('a').all()){
   const link=await a.getAttribute('href')
   if(link.startsWith('#'))assert.equal(await p.locator(link).count(),1)
   else if(link==='https://github.com/Yolotd/Qrow')assert.equal(await a.getAttribute('class'),'repo')
   else assert.ok(fs.existsSync(path.join(__dirname,'public',link)))
 }
 await p.click('summary');assert.equal(await p.locator('details[open]').count(),1)
 assert.deepEqual(errors,[])
 console.log('PASS website interaction, responsive layouts, offline assets, download and navigation')
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
