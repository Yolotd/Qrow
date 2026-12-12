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
const payload={items,busy:false,time:Math.floor(Date.now()/1000),dark:false,used:false,strip:true,interval:5,chosen:{}};
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 try{
 const page=await browser.newPage({viewport:{width:410,height:540}});
 const errors=[];
 const external=[];
 await page.route(/^https?:\/\//i,route=>{external.push(route.request().resourceType());return route.abort()});
 page.on('pageerror',e=>errors.push(e.message));
 await page.addInitScript(()=>{
   window.messages=[];
   window.chrome.webview={postMessage:m=>messages.push(m),addEventListener:()=>{}};
   window.shines=[];
   document.addEventListener('animationstart',e=>{if(e.animationName==='edge-once')shines.push(e.animationName)});
 });
 await page.goto(pathToFileURL(path.resolve(__dirname,'../build/panel.html')).href);
 const inject=async d=>page.evaluate(obj=>window.receive(obj),d);
 const click=k=>page.locator('[data-act="'+k+'"]').first().click({timeout:3500});
 const check=async()=>assert.equal(await page.evaluate(()=>[document.querySelector('.top'),document.querySelector('.bottom'),document.querySelector('.content')].every(el=>el.scrollWidth<=el.clientWidth+1)&&document.querySelector('#panel').getBoundingClientRect().left>=0),true);
 await inject(payload);
 await page.waitForSelector('.quota-shell[data-glass-ready]',{timeout:13000});
 await page.waitForTimeout(1100);
 assert.equal(await page.locator('.summary').count(),3);
 assert.match(await page.locator('[data-act="windows:9"]').innerText(),/5 小时/);
 await click('windows:9');assert.equal(await page.locator('.group').count(),2);
 await click('pin:9:0');assert.match(await page.locator('[data-act="windows:9"]').innerText(),/51/);
 await click('theme');assert.equal(await page.locator('html.dark').count(),1);
 await click('all');await click('info:1');await click('back');assert.equal(await page.locator('.device').count(),11);
 await click('info:9');assert.equal(await page.locator('.portals button').count(),3);
 await click('authorize:9');assert.equal(await page.evaluate(()=>messages.includes('authorize:9')),true);
 await click('region:3');assert.equal(await page.evaluate(()=>messages.includes('region:3')),true);
 await click('back');
 await click('info:8');await click('region:1');
 assert.equal(await page.evaluate(()=>messages.includes('region:1')),true);
 assert.equal(await page.locator('input,form,textarea').count(),0);
 await click('home');
 await click('settings');
 assert.match(await page.locator('.content').innerText(),/当前 Windows 用户/);
 await click('home');
 await inject({...payload,busy:true,time:0,items:items.map(p=>p.id===1?{...p,rows:[]}:p)});
 assert.equal(await page.locator('.summary').count(),2);
 await inject(payload);
 assert.equal(await page.locator('.summary').count(),3);
 for(const width of [410,360,320]){
    await page.setViewportSize({width,height:470});
    await check();await click('windows:1');await check();await click('back');
    await click('all');await check();await click('info:10');await check();await click('home');
 }
 await page.setViewportSize({width:410,height:540});
 await inject(payload);
 for(let n=0;n<12;n++){
   await page.locator('[role=radio]').nth((n+1)%2).click({timeout:2200});
   if(n===3){await inject({kind:'busy'});await inject(payload)}
 }
 await page.waitForTimeout(960);
 assert.equal(await page.locator('.value').first().innerText(),'85%');
 for(let n=0;n<10;n++){
   await inject({kind:'hide'});await inject({kind:'open'});
   await page.waitForTimeout(75);
 }
 await page.waitForTimeout(1100);
 assert.equal(await page.locator('.summary').count(),3);
 assert.equal(await page.locator('.value').first().innerText(),'85%');
 assert.equal(await page.evaluate(()=>document.getAnimations().filter(a=>a.animationName==='edge-once').length),1);
 await page.emulateMedia({reducedMotion:'reduce'});await inject({kind:'hide'});await inject({kind:'open'});
 assert.equal(await page.locator('.quota-shell').evaluate(e=>getComputedStyle(e,'::after').animationName),'none');
 await inject({...payload,items:[]});assert.equal(await page.locator('.rail').count(),0);
 assert.deepEqual(external,[]);
 assert.deepEqual(errors,[]);console.log('Panel PASS: no HTTP(S) page requests, progressive results, grouping, pin, regions, dark, navigation, 320/360/410px, 12 toggles, mid-refresh, 10 reopen cycles, reduced motion, empty state');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
