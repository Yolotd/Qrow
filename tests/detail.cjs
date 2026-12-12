const {chromium}=require('playwright'), assert=require('node:assert/strict')
const {pathToFileURL}=require('node:url'),path=require('node:path')
;(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true})
 try{
 const p=await browser.newPage({viewport:{width:1100,height:846},deviceScaleFactor:1})
 const errors=[],external=[]
 p.on('pageerror',err=>errors.push(err.message))
 await p.route(/^https?:/i,r=>{external.push(r.request().url());return r.abort()})
 const settle=async()=>p.waitForTimeout(560)
 const shot=async n=>{await settle();await p.screenshot({path:'preview/'+n+'.png',fullPage:true})}
 const click=async s=>p.locator(s).first().click({timeout:4000})
 const text=async s=>p.locator(s).first().innerText({timeout:3500})
 const checkPeriods=async()=>assert.equal(await p.locator('.periodrow').evaluateAll(rows=>rows.length>0&&rows.every(el=>{
   const css=getComputedStyle(el)
   return !el.matches('button,[role],[aria-pressed],[aria-selected],[tabindex]')&&css.backgroundColor==='rgba(0, 0, 0, 0)'&&css.boxShadow==='none'&&css.cursor!=='pointer'
 })),true)
 const check=async()=>{
  await settle()
  const overflow=await p.evaluate(()=>{
   const issues=[...document.querySelectorAll('html,.list,.data,header,nav,footer,.detailActions,.item,.primary,.label,.heading,.dock,.taskbar,.studio,.meta,.provider,.intro')]
    .filter(el=>el.scrollWidth>el.clientWidth+1).map(el=>[el.className,el.scrollWidth,el.clientWidth])
   // The lens canvas includes transparent padding for its spring. Check actual options.
   for(const group of document.querySelectorAll('.controls,.platformTabs,.mode')){
    const bounds=group.getBoundingClientRect()
    for(const button of group.querySelectorAll('button')){
     const rect=button.getBoundingClientRect()
     if(rect.left<bounds.left-1||rect.right>bounds.right+1||button.scrollWidth>button.clientWidth+1)issues.push([group.className,button.innerText])
    }
   }
   return issues
  })
  assert.deepEqual(overflow,[])
 }
 await p.goto(pathToFileURL(path.resolve('preview/AI额度-自适应详情.html')).href)
 await p.waitForSelector('.shell',{timeout:6000})
 await p.waitForTimeout(1100)
 await shot('01-总览与详情');await checkPeriods()
 const checkPrimary=async()=>{
  const summaries=await p.locator('.item').evaluateAll(items=>items.map(item=>{
   const main=item.querySelector('.primary'), extra=item.querySelector('.secondary')
   const period=main.querySelector('.period').getBoundingClientRect(), value=main.querySelector('strong').getBoundingClientRect()
   return [main.textContent.replace(/\s/g,''),extra?.textContent.replace(/\s/g,'')??'',period.right<=value.left&&value.left-period.right<=6&&period.top<value.bottom&&period.bottom>value.top]
  }))
  assert.deepEqual(summaries[0],['每周38%','',true])
  assert.deepEqual(summaries[3],['每月62%','',true])
  assert.deepEqual(summaries[5],['每周55%','每月81%',true])
  assert.ok(summaries.every(row=>row[2]))
  assert.equal(await p.locator('.meta .period').count(),0)
 }
 await checkPrimary()
 await check()
 assert.equal(await p.locator('.stage').getAttribute('data-surface'),'轻透')
 await click('.surface button:nth-of-type(3)');await check();await shot('08-轻透')
 await click('.surface button:first-of-type');await check()
 await click('.surface button:nth-of-type(2)');await check()
 await click('.sizes button:nth-of-type(3)');await shot('02-紧凑');await check();await checkPrimary()
 await click('.sizes button:nth-of-type(4)');await shot('03-窄版');await check();await checkPrimary()
 await click('.actions button:first-child');await shot('04-超时');await check();assert.match(await text('.offline .primary'),/5 小时/)
 await click('.retry button');await p.waitForTimeout(950);assert.equal(await p.locator('.retry').count(),0)
 await click('.sizes button:first-of-type');await settle();await click('.actions .tool');await shot('05-深色');await check();await checkPeriods()
 await click('.item:nth-child(1)');assert.equal(await text('.intro h2'),'Codex');assert.equal(await p.locator('.details .periodrow').count(),1);assert.doesNotMatch(await text('.details .data'),/5 小时/)
 assert.equal(await p.locator('button.periodrow,.radio').count(),0)
 await click('.periodrow:last-child');assert.match(await text('.item strong'),/38/);assert.match(await text('.dock button'),/38/)
 assert.match(await text('.item:nth-child(6) strong'),/55/);assert.match(await text('.item:nth-child(4) strong'),/62/)
 await p.locator('.main [role=radio]').nth(1).click({timeout:3500});await settle();assert.match(await text('.dock button'),/62/)
 assert.match(await text('.item .primary'),/每周\s*62%/)
 assert.equal(await p.locator('.item:first-child .secondary').count(),0)
 await click('[aria-label="更多平台"]');await shot('09-玻璃菜单');await click('.pop button:nth-child(7)');assert.match(await text('.intro h2'),/ZCode/)
 await click('.actions button:nth-child(2)');await check();assert.equal(await p.locator('.shell').count(),1)
 await click('.item:nth-child(2)');await check();assert.equal(await p.locator('.periodrow').count(),4)
 await shot('06-单窗详情');await click('[aria-label="返回总览"]')
 await click('.manage');await click('.forms button:nth-of-type(1)');await click('.other header button:last-child');assert.equal(await p.locator('.item').count(),7)
 await click('[aria-label="显示设置"]');await click('.forms button:nth-of-type(2)');await click('.other header button:last-child')
 for(const width of [890,726,600,420,360,320]){
  await p.setViewportSize({width,height:765});await check();await click('.item:first-child');await check();await click('[aria-label="返回总览"]')
 }
 await p.setViewportSize({width:1000,height:780})
 await p.goto(pathToFileURL(path.resolve('preview/AI额度-单窗模板.html')).href)
 await p.waitForSelector('.details')
 await check()
 assert.equal(await p.locator('.item .pressGlass,.periodrow .pressGlass,.rail .pressGlass,.meta .pressGlass').count(),0)
 assert.equal(await p.locator('button.action:enabled:not(:has(> .pressGlass))').count(),0)
 const navY=async()=>Math.round((await p.locator('.moreBtn').boundingBox()).y)
 const anchorY=await navY()
 assert.ok((await p.locator('.detailActions').boundingBox()).y<(await p.locator('.intro').boundingBox()).y)
 await click('.platformTabs [aria-label="Claude"]')
 assert.equal(await text('.intro h2'),'Claude')
 await settle()
 assert.equal(await navY(),anchorY)
 await click('.platformTabs [aria-label="Codex"]')
 await shot('13-底部平台切换')
 assert.equal(await navY(),anchorY)
 assert.ok(await p.locator('.platformTabs').evaluate(el=>{
  const lens=Number(getComputedStyle(el.querySelector('canvas')).zIndex)
  return [...el.querySelectorAll('.logo,.rail,.tabName')].every(n=>Number(getComputedStyle(n).zIndex)>lens)
 }))
 await click('.platformTabs [aria-label="Antigravity"]')
 assert.equal(await text('.intro h2'),'Antigravity')
 await check()
 const checkMenu=async()=>{
  await click('[aria-label="更多平台"]')
  await p.waitForSelector('.platformPopup .pop button',{timeout:3500})
  assert.equal(await p.locator('.platformPopup .pop button').count(),8)
  assert.equal(await p.locator('.platformPopup .pop').evaluate(list=>{
   for(let node=list;node;node=node.parentElement){
    const style=getComputedStyle(node)
    if(style.opacity==='0'||style.visibility==='hidden'||style.clipPath!=='none')return false
   }
   return list.clientHeight>0&&list.scrollWidth<=list.clientWidth+1&&getComputedStyle(list).overflowX==='hidden'
  }),true)
  assert.equal(await p.locator('.platformPopup').getAttribute('data-side'),'top')
  const menuRect=await p.locator('.platformPopup').boundingBox()
  assert.ok(menuRect.y>=0&&menuRect.y+menuRect.height<anchorY)
  assert.match(await text('.platformPopup .pop button'),/每周\s*38%/)
 }
 await checkMenu()
 await shot('12-全部平台')
 await p.keyboard.press('Escape')
 await settle()
 assert.equal(await p.locator('.platformPopup').count(),0)
 assert.equal(await text('.intro h2'),'Antigravity')
 await checkMenu()
 await p.mouse.click(850,350)
 await settle()
 assert.equal(await p.locator('.platformPopup').count(),0)
 assert.equal(await p.locator('.shell').count(),0)
 await click('.dock button:nth-child(3)')
 assert.equal(await text('.intro h2'),'Claude')
 await click('[aria-label="退出预览"]');await click('.dock button:nth-child(2)')
 assert.equal(await text('.intro h2'),'Antigravity')
 await shot('07-单窗浅色')
 const openHome=async()=>{
  await click('.dock .extra')
  assert.equal(await text('.main h1'),'Qrow')
  assert.equal(await p.locator('.main .item').count(),8)
  assert.equal(await p.locator('.other,.details,.forms').count(),0)
 }
 assert.equal(await text('.dock .extra'),'+4')
 await openHome()
 await click('[aria-label="切换主题"]')
 await check()
 await p.mouse.click(850,350)
 await p.waitForSelector('.shell',{state:'detached',timeout:2500})
 await openHome()
 await click('[aria-label="切换主题"]')
 await p.evaluate(()=>window.dispatchEvent(new Event('blur')))
 await p.waitForSelector('.shell',{state:'detached',timeout:2500})
 await openHome()
 await click('.manage')
 await openHome()
 await p.keyboard.press('Escape')
 await p.waitForSelector('.shell',{state:'detached',timeout:2500})
 await openHome()
 await p.mouse.move(850,150)
 await check()
 const panel=p.locator('.main.shell')
 const edge=await panel.evaluate(el=>({
  tint:Math.round(parseFloat(el.style.getPropertyValue('--glass-card-tint'))),
  blur:el.style.getPropertyValue('--glass-card-blur'),
  overlay:getComputedStyle(el,'::before').content,
  border:getComputedStyle(el).borderLeftColor,
  shadowClipped:getComputedStyle(el).overflow!=='visible',
  shine:getComputedStyle(el,'::after').paddingLeft
 }))
 assert.deepEqual(edge,{tint:35,blur:'19px',overlay:'none',border:'rgba(0, 0, 0, 0)',shadowClipped:false,shine:'1px'})
 await panel.evaluate(el=>Promise.all(el.getAnimations({subtree:true})
  .filter(a=>Number.isFinite(a.effect.getComputedTiming().endTime)).map(a=>a.finished)))
 const box=await panel.boundingBox()
 await p.screenshot({path:'preview/11-after.png',clip:{
  x:Math.floor(box.x)-24,y:Math.floor(box.y)-20,width:Math.ceil(box.width)+48,height:Math.ceil(box.height)+28
 }})
 assert.deepEqual(errors,[]);assert.deepEqual(external,[])
 console.log('PASS linked overview, provider tabs, visible popup and dismissal, +4 opens home, frosted edge, 5-hour/weekly/monthly labels, quota mode, widths, error recovery, management, theme, single panel, 320-1100, no HTTP(S)')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
