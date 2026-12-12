// Run after build.ps1 with Playwright and Edge. Only synthetic data, no account access.
const {chromium}=require('playwright');
const path=require('node:path'),assert=require('node:assert/strict');
const {pathToFileURL}=require('node:url');
const names=['Codex','Antigravity','Claude','Copilot','Cursor','Gemini','Grok Build','DeepSeek','Kimi Code','智谱 ZCode','MiniMax Code'];
const sample=(key,group,period,left)=>({key,group,period,left,reset:null});
const items=names.map((name,id)=>({id,name,via:'测试客户端',detected:true,note:'',plan:'',regions:[],rows:[]}));
items[0].rows=[sample('week','Pro','每周',85)];
items[1].rows=[sample('gemini-5h','Gemini','5 小时',90),sample('gemini-weekly','Gemini','每周',21),sample('third','Claude 与 GPT','5 小时',100)];
items[9].rows=[sample('cn','智谱 BigModel','每周',51),sample('global','Z.ai 海外','5 小时',80)];

items[7].balances=[{currency:'CNY',amount:'12.30'},{currency:'USD',amount:'0.001541'}];
const payload={items,busy:false,time:Math.floor(Date.now()/1000),dark:false,used:false,strip:true,interval:5,width:0,motion:true,hidden:[]};
const many=items.map(p=>p.id===7||p.rows.length?p:{...p,rows:[sample('month',p.name,'每月',60)]});
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 const page=await browser.newPage({viewport:{width:410,height:540}});
 const errors=[],external=[];
 page.setDefaultTimeout(4500);
 try{
 await page.route(/^https?:\/\//i,route=>{external.push(route.request().resourceType());return route.abort()});
 page.on('pageerror',e=>errors.push(e.message));
 await page.addInitScript(()=>{
   window.messages=[];
   window.chrome.webview={postMessage:m=>messages.push(m),addEventListener:()=>{}};
 });
 await page.goto(pathToFileURL(path.resolve(__dirname,'../build/panel.html')).href);
 await page.waitForFunction(()=>typeof window.receive==='function');
 const inject=async d=>page.evaluate(obj=>{
   window.receive(obj);
   return new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r())));
 },d);
 const el=k=>page.locator('[data-act="'+k+'"]').first();
 const click=k=>el(k).click();
 const sent=async m=>assert.ok(await page.evaluate(v=>messages.includes(v),m),m);
 const check=async()=>{
   const overflow=await page.evaluate(()=>[...document.querySelectorAll('header,footer,.detailActions,nav,.content,.item,.device,.pop')].filter(e=>e.scrollWidth>e.clientWidth+1).map(e=>[e.className,e.scrollWidth,e.clientWidth]));
   assert.deepEqual(overflow,[]);
 };
 await inject(payload);
 await page.waitForSelector('.quota-shell[data-glass-ready]',{timeout:13000});
 await sent('ready');
 await inject({...payload,busy:true,items:items.map(p=>p.id===1?{...p,rows:[],starting:true,pending:true}:p)});
 assert.match(await el('windows:1').innerText(),/读取中/);
 assert.equal(await el('windows:1').locator('.value').count(),0);
 await click('windows:1');await inject(payload);
 assert.equal(await page.locator('.periodrow .value').first().textContent(),'90%');
 await click('home');
 assert.equal(await page.evaluate(()=>messages.filter(x=>x==='refresh').length),0);
 const solo={...payload,items:items.map((q,i)=>i?{...q,rows:[],balances:[]}:q)};
 await inject(solo);await click('windows:0');
 assert.equal(await page.locator('.stage').evaluate(el=>getComputedStyle(el).backgroundImage),'none');
 await inject({...payload,items:items.slice(0,2)});
 assert.ok(await page.locator('nav').evaluate(el=>{
   const nav=el.getBoundingClientRect(),back=el.querySelector('[data-act=home]').getBoundingClientRect(),tabs=el.querySelector('.platformTabs').getBoundingClientRect()
   return back.left-nav.left<20&&tabs.left-back.right<=8&&tabs.width<=150
 }));
 await inject(solo);
 assert.equal(await page.locator('nav').count(),0);
 assert.equal(await page.locator('footer [data-act=home]').count(),1);
 for(const width of [260,336,410]){await page.setViewportSize({width,height:400});await check()}
 await inject(payload);assert.equal(await page.locator('nav').count(),1);
 await inject(solo);assert.equal(await page.locator('nav').count(),0);
 await click('home');await page.setViewportSize({width:410,height:540});
 const withLeft=left=>({...payload,items:items.map((p,i)=>i?p:{...p,rows:[sample('5h','Codex','5 小时',left)]})});
 const reading=()=>el('windows:0').locator('.value').textContent();
 await inject(withLeft(100));assert.equal(await reading(),'100%');
 await inject(withLeft(null));assert.equal(await reading(),'—');
 const accounts={...payload,items:items.map((p,i)=>i?p:{...p,account:'te•••r@example.invalid',plan:'Plus',otherAccounts:['se•••d@example.invalid'],updatedAt:payload.time,
   rows:[sample('other','Other','5 小时',100),sample('main','Codex','每周',76)],
   alternate:{name:'Codex',plan:'Pro',account:'de•••t@example.invalid',rows:[sample('main','Codex','5 小时',42)]}})};
 await inject(accounts);assert.equal(await reading(),'76%');
 await click('windows:0');
 assert.deepEqual(await page.locator('.accountLine span').allTextContents(),['te•••r@example.invalid','se•••d@example.invalid','de•••t@example.invalid']);
 assert.equal(await page.locator('.group h3').first().innerText(),'Codex');
 assert.equal(await page.locator('.inactive .value').count(),0);
 assert.equal(await page.locator('.alternate .value').textContent(),'42%');
 if(process.argv.includes('--preview')){
   await page.waitForTimeout(650);
   await page.screenshot({path:path.resolve(__dirname,'../build/checks/account-example.png')});
 }
 for(const width of [260,336,410]){await page.setViewportSize({width,height:540});await check()}
 await click('home');
 const slow={...accounts,items:accounts.items.map(p=>p.id===1?{...p,pending:true}:p)};
 await inject(slow);assert.equal(await reading(),'76%');assert.match(await page.locator('footer').innerText(),/AG 刷新中/);
 await click('windows:0');assert.doesNotMatch(await page.locator('.intro').innerText(),/刷新中/);await click('home');
 await inject({...payload,busy:true,items:withLeft(100).items.map(p=>({...p,pending:true}))});
 assert.equal(await reading(),'100%');assert.match(await el('windows:7').innerText(),/12\.30/);
 assert.equal(await page.locator('.rail').count(),3);
 await inject({...payload,failed:true,items:items.map(p=>({...p,stale:true,updatedAt:payload.time-10}))});
 assert.match(await el('windows:0').innerText(),/上次/);assert.equal(await reading(),'85%');
 await inject(withLeft(0));assert.equal(await reading(),'0%');
 await inject({...payload,failed:true,items:items.map((p,i)=>i?p:{...p,rows:[]})});
 assert.equal(await el('windows:0').count(),0);assert.match(await page.locator('footer').innerText(),/读取失败/);
 await inject({...payload,items:items.map((p,i)=>i?p:{...p,rows:[{...p.rows[0],reset:1}]})});
 assert.equal(await reading(),'—');
 await inject(payload);
 assert.equal(await page.locator('.summary').count(),4);
 assert.match(await el('windows:9').innerText(),/5 小时/);
 assert.equal(await el('windows:0').locator('.period').textContent(),'每周');
 assert.equal(await el('windows:1').locator('.value').textContent(),'90%');
 await click('windows:9');
 assert.equal(await page.locator('.group').count(),2);
 assert.equal(await page.locator('button.periodrow,[data-act^="pin:"]').count(),0);
 await page.locator('.periodrow').first().click();
 await click('home');
 assert.equal(await el('windows:9').locator('.value').textContent(),'80%');
 await page.locator('.mode [role=radio]').last().click();
 await sent('used:1');
 assert.equal(await el('windows:0').locator('.value').textContent(),'15%');
 assert.deepEqual(await el('windows:7').locator('.balance').allTextContents(),['¥12.30','$0.001541']);
 assert.equal(await el('windows:7').locator('.rail').count(),0);
 const barHeight=async selector=>page.locator(selector).evaluate(n=>n.offsetHeight);
 assert.equal(await barHeight('footer'),81);
 const coordinates=()=>page.locator('header .tool,header .mode').evaluateAll(nodes=>nodes.map(n=>[n.offsetLeft,n.offsetTop,n.offsetWidth,n.offsetHeight]));
 const homeTools=await coordinates();
 assert.equal(homeTools.length,3);
 await click('windows:7');assert.deepEqual(await coordinates(),homeTools);
 for(const width of [410,336,320,260]){
   await page.setViewportSize({width,height:540});
   assert.equal(await barHeight('nav'),81);
 }
 await page.setViewportSize({width:410,height:540});
 assert.deepEqual(await page.locator('.funds span').allTextContents(),['余额','余额']);
 assert.deepEqual(await page.locator('.funds strong').allTextContents(),['¥12.30','$0.001541']);
 assert.equal(await page.locator('.data .rail,.data .mode').count(),0);
 await click('home');
 await click('theme');assert.equal(await page.locator('html.dark').count(),1);
 await click('all');await click('info:1');await click('back');assert.equal(await page.locator('.device').count(),11);
 await click('visible:1');await sent('visible:1:0');await click('home');
 assert.equal(await el('windows:1').count(),0);
 await click('all');await click('visible:1');await sent('visible:1:1');
 for(const [id,region] of [[9,3],[8,1],[10,5],[7,6]]){
   await click('info:'+id);
   assert.equal(await page.locator('.portals button').count(),id===7?2:3);
   for(const act of ['authorize:'+id,'region:'+region]){await click(act);await sent(act)}
   assert.equal(await page.locator('input,form,textarea').count(),0);
   await click('back');
 }
 await click('home');await click('settings');
 for(const m of [10,15,1,5]){await click('interval');await sent('interval:'+m)}
 assert.doesNotMatch(await page.locator('.content').innerText(),/当前 Windows 用户/);
 await page.getByRole('radio',{name:'紧凑'}).click();await sent('width:336');
 await click('motion');await sent('motion:0');
 assert.equal(await el('strip').innerText(),'任务栏显示');await click('strip');await sent('strip:0');
 await click('home');
 await inject({...payload,busy:true,time:0,items:items.map(p=>p.id===7?{...p,balances:[]}:p)});
 assert.equal(await page.locator('.summary').count(),3);
 assert.equal(await el('windows:7').count(),0);
 await click('all');await click('info:7');await click('authorize:7');await click('home');
 await inject({...payload,hidden:[0,1]});assert.equal(await page.locator('.summary').count(),2);
 await inject({...payload,items:many});
 assert.equal(await el('windows:3').locator('.period').textContent(),'每月');
 for(const width of [410,336,320,260]){
    await page.setViewportSize({width,height:355});
    await check();await click('windows:1');await check();
    await page.locator('.moreBtn').click();
    const popup=page.locator('.platformPopup');
    await popup.waitFor();await page.waitForTimeout(270);
    assert.equal(await popup.getAttribute('data-side'),'top');
    const bounds=await popup.boundingBox();
    assert.ok(bounds.y>=0&&bounds.y+bounds.height<=(await page.locator('.moreBtn').boundingBox()).y);
    await check();
    assert.equal(await page.locator('.pop button').count(),many.length);
    await page.keyboard.press('Escape');
    await popup.waitFor({state:'hidden'});
    await click('home');await click('all');await check();await click('info:10');await check();await click('home');
 }
 await page.setViewportSize({width:410,height:540});
 await inject(payload);
 for(let n=0;n<12;n++){
   await page.locator('.mode [role=radio]').nth((n+1)%2).click();
   if(n===3){await inject({kind:'busy'});await inject(payload)}
 }
 assert.equal(await page.locator('.value').first().textContent(),'85%');
 for(let n=0;n<10;n++){
   await inject({kind:'hide'});await inject({kind:'open',id:n%2?-1:1});
   if(!(n%2))assert.equal(await page.locator('.periodrow').count(),3);
 }
 await page.waitForTimeout(620);
 assert.equal(await page.locator('.summary').count(),4);
 assert.equal(await page.locator('.value').first().textContent(),'85%');
 assert.equal(await page.evaluate(()=>document.getAnimations().filter(a=>a.animationName==='edge').length),1);
 await page.emulateMedia({reducedMotion:'reduce'});await inject({kind:'hide'});await inject({kind:'open'});
 assert.equal(await page.locator('.quota-shell').evaluate(e=>getComputedStyle(e,'::after').animationName),'none');
 await inject({...payload,items:[]});assert.equal(await page.locator('.rail').count(),0);
 await page.keyboard.press('Escape');await sent('hide');
 assert.deepEqual(external,[]);
 assert.deepEqual(errors,[]);console.log('Panel PASS: offline rendering, progressive results, auto periods, money, regions, visibility, settings, 260/320/336/410px, menu placement, 12 toggles, 10 reopen cycles, reduced motion, empty state');
 }catch(e){
   await page.screenshot({path:path.resolve(__dirname,'../build/panel-failure.png')});
   if(errors.length)console.error(errors.slice(0,3));
   throw e;
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
