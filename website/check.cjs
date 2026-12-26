const {chromium}=require('playwright'),assert=require('node:assert/strict')
const path=require('node:path'),fs=require('node:fs'),{pathToFileURL}=require('node:url')
async function checkFilm(p,escape){
 const movie=p.locator('#film video')
 const start=await movie.evaluate(v=>v.currentTime)
 await p.click('#watch')
 await p.waitForFunction(start=>{
  const v=document.querySelector('#film video')
  const quality=v.getVideoPlaybackQuality()
  return v.error||(!v.paused&&v.readyState>=2&&v.currentTime>start+.1&&quality.totalVideoFrames>quality.droppedVideoFrames)
 },start,{timeout:15000})
 const state=await movie.evaluate(v=>({
  error:v.error?.message||null,src:v.currentSrc,size:[v.videoWidth,v.videoHeight],duration:v.duration
 }))
 assert.equal(state.error,null)
 assert.equal(state.src,new URL('media/qrow.mp4',p.url()).href)
 assert.ok([[1920,1080],[1280,720]].some(([w,h])=>state.size[0]===w&&state.size[1]===h),String(state.size))
 assert.ok(Math.abs(state.duration-24)<.3,String(state.duration))
 assert.ok(await p.isHidden('#film-status'))
 if(!escape){
  const before=await movie.evaluate(v=>{
   document.querySelector('#film').close()
   document.querySelector('#watch').click()
   return v.currentTime
  })
  await p.waitForFunction(t=>{
   const v=document.querySelector('#film[open] video')
   return v&&!v.paused&&v.currentTime>t+.2
  },before,{timeout:5000})
 }
 for(const selector of ['#film[open]','#film video','#close-film']){
  assert.ok(await p.locator(selector).evaluate(e=>{
   const r=e.getBoundingClientRect()
   return r.width>0&&r.height>0&&r.left>=0&&r.top>=0&&r.right<=innerWidth&&r.bottom<=innerHeight
  }),selector+' outside '+JSON.stringify(p.viewportSize()))
 }
 if(escape)await p.keyboard.press('Escape')
 else await p.click('#close-film')
 await p.waitForFunction(()=>!document.querySelector('#film').open&&document.querySelector('#film video').paused&&document.activeElement.id==='watch')
}
;(async()=>{
const browser=await chromium.launch({channel:'msedge',headless:true})
try{
 const dir=path.join(__dirname,'screenshots')
 fs.mkdirSync(dir,{recursive:true})
 const p=await browser.newPage({reducedMotion:'reduce'})
 const errors=[]
 let movieRequested=false
 p.on('request',r=>{if(/\.mp4(?:[?#]|$)/i.test(r.url()))movieRequested=true})
 p.on('pageerror',e=>errors.push(e.message))
 p.on('console',m=>{if(m.type()==='error')errors.push(m.text())})
 await p.route(/^https?:/,route=>{errors.push(route.request().url());route.abort()})
 await p.goto(pathToFileURL(path.join(__dirname,'public','index.html')).href)
 for(const file of ['dawn.webp','poster.webp','qrow.mp4']){
  const built=fs.readFileSync(path.join(__dirname,'public','media',file))
  assert.ok(built.length&&built.equals(fs.readFileSync(path.join(__dirname,'media',file))),file+' build mismatch')
 }
 assert.equal(await p.getAttribute('meta[property="og:image"]','content'),'https://yolotd.github.io/Qrow/media/poster.webp')
 assert.match(await p.locator('.sky').evaluate(e=>getComputedStyle(e,'::before').backgroundImage),/media\/dawn\.webp/)
 for(const file of ['dawn.webp','poster.webp']){
  assert.ok(await p.evaluate(async file=>{
   const image=new Image()
   image.src='media/'+file
   await image.decode()
   return image.naturalWidth>0&&image.naturalHeight>0
  },file),file)
 }
 assert.ok(await p.locator('#film video').evaluate(v=>v.preload==='none'&&!v.hasAttribute('src')&&!v.currentSrc&&v.readyState===0))
 assert.equal(movieRequested,false)
 const digest=require('node:crypto').createHash('sha256').update(fs.readFileSync(path.join(__dirname,'public','Qrow-Setup.exe'))).digest('hex')
 assert.equal(await p.textContent('#digest'),digest)
 assert.equal(await p.locator('a[download][href="Qrow-Setup.exe"]').count(),2)
 await p.keyboard.press('Tab')
 assert.ok(await p.locator('.skip:focus').count())
 await p.keyboard.press('Enter')
 assert.ok(await p.locator('#demo:focus').count())
 await p.locator('.copy small a').click()
 assert.ok(await p.locator('#verify[open] code').isVisible())
 // Keep the tester's clipboard intact. Exercise the denial path as well.
 await p.evaluate(()=>Object.defineProperty(navigator,'clipboard',{value:{writeText:async text=>{window.copiedText=text}},configurable:true}))
 await p.click('#copyHash')
 assert.equal(await p.evaluate(()=>window.copiedText),digest)
 await p.evaluate(()=>Object.defineProperty(navigator,'clipboard',{value:undefined}))
 await p.click('#copyHash')
 assert.equal(await p.evaluate(()=>getSelection().toString()),digest)
 await p.click('#verify summary')
 for(const [width,height] of [[1440,900],[1366,768],[1024,768],[820,1180],[768,1024],[390,844],[320,650]]){
  await p.setViewportSize({width,height});await p.evaluate(()=>window.scrollTo(0,0));await p.mouse.move(3,3);await p.waitForTimeout(180)
  const check=async()=>assert.deepEqual(await p.evaluate(()=>[...document.querySelectorAll('html,.actions,.row,.meta,.taskbar,.paneltop,.tag')].filter(x=>x.scrollWidth>x.clientWidth+1).map(x=>x.className||x.tagName)),[],String(width))
  await check()
  const repo=p.locator('header nav .repo')
  assert.equal(await repo.count(),1)
  assert.ok(await repo.isVisible())
  assert.equal(await repo.getAttribute('href'),'https://github.com/Yolotd/Qrow')
  assert.equal(await repo.getAttribute('target'),'_blank')
  assert.equal(await repo.getAttribute('rel'),'noopener noreferrer')
  assert.ok(await p.evaluate(()=>{
   const items=[...document.querySelectorAll('header a,header button')].map(a=>a.getBoundingClientRect()).filter(r=>r.width)
   return items.every((r,i)=>r.left>=0 && r.right<=innerWidth && (!i||r.left>=items[i-1].right+4))
  }), 'Header overlap at '+width)
  await p.screenshot({path:path.join(dir,'website-'+width+'.png'),fullPage:width===390||width===1440})
  if(width===1440||width===320){
   if(width===1440)assert.equal(movieRequested,false)
   await checkFilm(p,false)
   if(width===320)await p.setViewportSize({width:height,height:width})
   await checkFilm(p,true)
   if(width===320){
    await p.setViewportSize({width:600,height:240})
    await checkFilm(p,false)
    await p.setViewportSize({width,height})
   }
   await check()
  }
  await p.hover('#chips button:first-child')
  assert.ok(await p.locator('#screen .row:first-child').evaluate(e=>e.classList.contains('linked')))
  await p.click('#try')
  assert.equal(await p.textContent('#name'),'Antigravity')
  assert.equal(await p.locator('.glass').evaluate(e=>e.getAnimations({subtree:true}).length),0)
  assert.equal(await p.getAttribute('#theme','aria-pressed'),'true')
  assert.ok(await p.isVisible('#demo.night'))
  if(width===1366)await p.screenshot({path:path.join(dir,'website-dark.png')})
  await p.click('#theme')
  assert.equal(await p.getAttribute('#theme','aria-pressed'),'false')
  assert.ok(await p.isVisible('#demo:not(.night)'))
  if(width===1366)await p.screenshot({path:path.join(dir,'website-light.png')})
  await p.click('#theme')
  assert.equal(await p.getAttribute('#theme','aria-pressed'),'true')
  assert.ok(await p.isVisible('#demo.night'))
  await p.keyboard.press('Escape')
  await p.click('.switch button:nth-child(2)')
  assert.equal(await p.locator('#chips span').first().textContent(),'24%')
  assert.equal(await p.textContent('#screen .row:first-child .tag strong'),'24%')
  assert.equal(await p.textContent('#screen .row:first-child .meta span'),'每周 62%')
  assert.equal(await p.textContent('#screen .row:last-child .tag strong'),'¥ 36.50')
  await p.click('.switch button:first-child')
  for(let i=0;i<4;i++){
   await p.click('#chips [data-pick="'+i+'"]')
   await check()
   await p.click('#back')
  }
  const platforms=p.locator('.logos button')
  assert.equal(await platforms.count(),9)
  for(let i=0;i<9;i++){
    const b=platforms.nth(i)
    await b.evaluate(e=>e.scrollIntoView({block:'center'}))
    await b.click()
    assert.equal(await p.textContent('#guideTitle'),await b.textContent())
    const rect=await p.locator('#guide').boundingBox()
    assert.ok(rect.x>=0&&rect.x+rect.width<=width&&rect.y>=0&&rect.y+rect.height<=height)
    await p.keyboard.press('Escape')
    assert.ok(!await p.isVisible('#guide'))
  }
 }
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
 await p.setViewportSize({width:1366,height:768})
 await p.emulateMedia({reducedMotion:'no-preference'})
 await p.evaluate(()=>window.scrollTo({top:0,behavior:'instant'}))
 await p.click('#pause')
 assert.equal(await p.getAttribute('#pause','aria-pressed'),'true')
 assert.ok(await p.locator('.glass').evaluate(e=>e.getAnimations({subtree:true}).filter(a=>a.animationName).every(a=>a.playState==='paused')))
 await p.click('#pause')
 await p.hover('#screen .row:first-child')
 assert.ok(await p.locator('.glass').evaluate(e=>e.style.getPropertyValue('--x')))
 assert.ok(await p.locator('.glass').evaluate(e=>e.getAnimations({subtree:true}).some(a=>a.animationName==='rim')))
 await p.click('#try')
 await p.waitForTimeout(510)
 await p.screenshot({path:path.join(dir,'website-detail.png')})
 await p.locator('.logos button').first().click()
 await p.waitForTimeout(360)
 await p.screenshot({path:path.join(dir,'website-popover.png')})
 await p.click('#support h2')
 await p.waitForSelector('#guide',{state:'hidden'})
 assert.deepEqual(errors,[])
 console.log('PASS website interaction, responsive layouts, offline assets, video playback, download and navigation')
}finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
