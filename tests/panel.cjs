// Run after build.ps1 with Playwright and Edge. Only synthetic data, no account access.
const {chromium}=require('playwright');
const path=require('node:path'),assert=require('node:assert/strict');
const {pathToFileURL}=require('node:url');
const names=['Codex','Antigravity','Claude','Copilot',null,null,'Grok','DeepSeek','Kimi Code','智谱 ZCode','MiniMax Code'];
const sample=(key,group,period,left)=>({key,group,period,left,reset:null});
const items=names.map((name,id)=>({id,name,via:'测试客户端',detected:true,note:'',plan:'',regions:[],rows:[]}));
items[0].rows=[sample('week','Pro','每周',85)];
items[1].rows=[sample('gemini-5h','Gemini','5 小时',90),sample('gemini-weekly','Gemini','每周',21),sample('third','Claude 与 GPT','5 小时',100)];
items[9].rows=[sample('cn','智谱 BigModel','每周',51),sample('global','Z.ai 海外','5 小时',80)];

items[7].balances=[{currency:'CNY',amount:'12.30'},{currency:'USD',amount:'0.001541'}];
items.splice(4,2);
const payload={items,busy:false,time:Math.floor(Date.now()/1000),dark:false,used:false,strip:true,interval:5,width:0,motion:true,hidden:[]};
const many=items.map(p=>p.id===7||p.rows.length?p:{...p,rows:[sample('month',p.name,'每月',60)]});
(async()=>{
 const browser=await chromium.launch({channel:'msedge',headless:true});
 const page=await browser.newPage({viewport:{width:410,height:540}});
 const errors=[],external=[];
 page.setDefaultTimeout(12000);
 try{
 await page.route(/^https?:\/\//i,route=>{external.push(route.request().resourceType());return route.abort()});
 page.on('pageerror',e=>errors.push(e.message));
 await page.addInitScript(()=>{
   window.messages=[];
   window.chrome.webview={postMessage:m=>{
     messages.push(m)
     const frame=/^height:\d+:(\d+)$/.exec(m)
     if(frame)setTimeout(()=>window.receive({kind:'heightAck',id:Number(frame[1])}),4)
   },addEventListener:()=>{}};
 });
 await page.goto(pathToFileURL(path.resolve(__dirname,'../build/panel.html')).href);
 await page.waitForFunction(()=>typeof window.receive==='function',null,{polling:100});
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
 await inject({kind:'open',settings:true});
 assert.equal(await el('autoStart').innerText(),'开机自启');
 assert.equal(await el('autoStart').getAttribute('aria-pressed'),'true');
 await click('autoStart');await sent('autoStart:0');
 await inject({...payload,autoStart:false});
 assert.equal(await el('autoStart').getAttribute('aria-pressed'),'false');
 await click('autoStart');await sent('autoStart:1');
 await click('back');await check();
 for(const lang of ['en','zh-Hant','ja','ko','zh-Hans']){
   await click('settings')
   const picker=el('language')
   await picker.selectOption(lang)
   await sent('language:'+lang)
   assert.equal(await page.locator('html').getAttribute('lang'),lang)
   assert.equal(await picker.inputValue(),lang)
   if(lang==='en')assert.match(await page.locator('.language').innerText(),/Language/)
   for(const width of [260,336,410]){
     await page.setViewportSize({width,height:540});await check()
   }
   await click('home')
   await inject({...payload,language:lang})
   await page.setViewportSize({width:260,height:540});await check()
   await click('windows:1');await check()
   await click('home');await click('all');await check()
   await click('home');await page.setViewportSize({width:410,height:540})
 }
 await inject({...payload,language:'auto',systemLanguage:'ja'})
 assert.equal(await page.locator('html').getAttribute('lang'),'ja')
 await inject(payload)
 console.log('Language selection and narrow panels PASS')
 // The card can be ready several frames before the individual button canvases.
 // Measure real glass after drawing, including the settled state and both click targets.
 let glassFrames=0
 for(const width of [260,336,410])for(const dark of [false,true]){
   await page.setViewportSize({width,height:540})
   await inject({...payload,items:many,language:dark?'en':'zh-Hant',dark})
   await click('settings');await click('all')
   const toggle=el('visible:0')
   await toggle.hover()
   await page.waitForFunction(()=>[...document.querySelector('.device').querySelectorAll('button [data-glass-ready] canvas')]
     .filter(c=>c.width>0&&c.height>0&&c.clientWidth>0&&c.clientHeight>0).length===2)
   const stats=await page.evaluate(async()=>{
     const rows=[...document.querySelectorAll('.device')]
     const buttons=[...rows[0].querySelectorAll('button')]
     const measured=[...rows,...document.querySelectorAll('.device button')]
     const start=performance.now()
     let frames=0,peak=0,misses=0,lit=false
     do{
       await new Promise(requestAnimationFrame)
       for(const el of measured)peak=Math.max(peak,el.scrollWidth-el.clientWidth)
       for(const button of buttons){
         const b=button.getBoundingClientRect()
         for(const x of [b.left+4,b.right-4]){
           if(document.elementFromPoint(x,b.top+b.height/2)?.closest('button')!==button)misses++
         }
       }
       const glass=buttons[1].querySelector('[data-glass-ready] canvas')
       if(glass&&Number(getComputedStyle(glass.closest('.pressGlass')).opacity)>0)lit=true
       frames++
     }while(frames<12||performance.now()-start<750)
     return {frames,peak,misses,lit}
   })
   assert.equal(stats.peak,0,`device overflow at ${width}px, dark=${dark}`)
   assert.equal(stats.misses,0);assert.ok(stats.lit)
   glassFrames+=stats.frames
   await toggle.click();assert.equal(await toggle.getAttribute('aria-pressed'),'false')
   await toggle.click();assert.equal(await toggle.getAttribute('aria-pressed'),'true')
   await click('info:0');await click('back');await click('home')
 }
 await inject(payload)
 console.log('Device glass, hit targets and visibility PASS:',glassFrames,'frames')
 await inject({...payload,items:items.map(q=>q.id===3?{...q,plan:'Free',account:'@s•••e',rows:[sample('chat','对话','每月',80)]}:q)});
 for(const width of [260,336,410]){
   await page.setViewportSize({width,height:540});await check();
   assert.match(await el('windows:3').innerText(),/Free/);
 }
 await click('windows:3');assert.match(await page.locator('.accountLine').innerText(),/Free/);
 await click('home');await click('all');assert.match(await el('info:3').innerText(),/Free/);
 const claudeState=async fields=>inject({...payload,items:items.map(q=>q.id!==2?q:{...q,via:'Claude',authenticated:true,...fields})})
 for(const [plan,note,label] of [['Free','未订阅','未订阅'],['','套餐未知','套餐未知'],['Ultra','未提供额度','Ultra']]){
   await claudeState({plan,note})
   assert.equal(await el('info:2').locator('.providerName small').textContent(),label)
   await click('info:2')
   const copy=await page.locator('.connection').innerText()
   assert.ok(copy.includes(label)&&!copy.includes('Free'))
   if(label!=='未订阅')assert.ok(!copy.includes('未订阅'))
   await click('back')
 }
 await claudeState({account:'te•••r@example.invalid',plan:'Free',note:'未订阅'})
 assert.match(await el('info:2').innerText(),/未订阅 · te/)
 await claudeState({authenticated:false,note:'未登录'})
 assert.equal(await el('info:2').locator('.providerName small').textContent(),'未登录')
 await click('home')
 await claudeState({plan:'Pro',rows:[sample('session','Claude','5 小时',0)]})
 assert.equal(await el('windows:2').locator('.value').textContent(),'0%')
 await inject({...payload,busy:true,items:items.map(p=>p.id===1?{...p,rows:[],starting:true,pending:true}:p)});
 assert.match(await el('windows:1').innerText(),/读取中/);
 assert.equal(await el('windows:1').locator('.value').count(),0);
 await click('windows:1');await inject(payload);
 assert.equal(await page.locator('.periodrow .value').first().textContent(),'90%');
 await click('home');
 assert.equal(await page.evaluate(()=>messages.filter(x=>x==='refresh').length),0);
 // Simulate the delay between switching to a taller account and the host resize.
 await page.setViewportSize({width:410,height:312});
 await click('windows:0');
 const edge=()=>page.locator('.details .data').evaluate(el=>el.getBoundingClientRect().right);
 const startEdge=await edge();
 await page.locator('.platformTabs button').nth(1).click();
 await page.waitForFunction(()=>document.querySelector('.intro h2')?.textContent==='Antigravity');
 assert.equal(await edge(),startEdge);
 assert.equal(await page.locator('.details .data').evaluate(el=>getComputedStyle(el).animationName),'none');
 await page.setViewportSize({width:410,height:540});
 assert.equal(await edge(),startEdge);
 await click('home');
 await click('all');
 await click('add');await click('add:0');
 assert.equal(await page.evaluate(()=>messages.includes('addAccount:0')),false);
 await click('back');await click('add:0');await click('addAccount');await sent('addAccount:0');
 await inject({kind:'login',id:0,waiting:true,message:'等待登录…'})
 assert.match(await page.locator('.loginStatus').innerText(),/Codex · 等待登录/)
 assert.ok(await el('add:0').isDisabled())
 await inject({kind:'hide'});await inject({kind:'open',id:-1})
 await click('all');await click('info:7')
 assert.equal(await el('cancelLogin').count(),0)
 assert.doesNotMatch(await page.locator('.forms').innerText(),/等待登录/)
 await click('back');await click('info:0')
 assert.match(await page.locator('.loginStatus').innerText(),/Codex · 等待登录/)
 await click('cancelLogin');await sent('cancelLogin:0')
 await inject({kind:'login',id:0,waiting:false,message:'已取消登录'})
 assert.equal(await el('cancelLogin').count(),0)
 await click('back');await click('add')
 await inject({...payload,items:items.map(q=>q.id===2?{...q,independent:true}:q)});
 await click('add:2');assert.match(await page.locator('header').innerText(),/Claude/);
 await click('addAccount');await sent('addAccount:2');
 assert.equal(await el('add:5').count(),0);await click('add:1');await sent('guide:1');
 assert.equal(await el('add:4').count(),0);
 await click('back');
 for(const id of [2,6]){
    await click('info:'+id);await click('usagePage');await sent('usagePage:'+id);await click('back')
 }
 await click('home');
 await inject({...payload,items:items.map(q=>q.id===6?{...q,note:'需登录 Grok CLI'}:q)})
 await click('all');await click('info:6');await click('addHere')
 assert.match(await page.locator('.release').innerText(),/更新 Grok CLI/)
 await click('back');assert.equal(await page.evaluate(()=>messages.includes('addAccount:6')),false)
 await click('addHere');await click('addAccount');await sent('addAccount:6');await click('home')
 const families={...payload,items:items.map(q=>q.id===6?{...q,plan:'Free',rows:[sample('grok-credits','Grok','每周',100)]}:q.id===8?{...q,plan:'Free',note:'未提供额度'}:q.id===10?{...q,credits:'0'}:q)}
 await inject(families)
 assert.equal(await el('windows:4').count(),0)
 assert.equal(await page.locator('[data-act="windows:6"]').count(),1)
 assert.match(await el('windows:6').innerText(),/Grok/)
 assert.equal(await el('windows:6').locator('.value').textContent(),'100%')
 assert.match(await el('windows:10').innerText(),/0 积分/)
 await click('windows:10');assert.match(await page.locator('.funds').innerText(),/剩余积分/);await click('home')
 await click('all');assert.equal(await el('info:4').count(),0)
 assert.equal(await el('info:8').locator('.providerName small').textContent(),'Free')
 await click('home')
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
 for(const [value,leftText,usedText] of [[0,'0%','100%'],[0.001,'<1%','>99%'],[0.31,'<1%','>99%'],[99.999,'>99%','<1%'],[100,'100%','0%']]){
   for(const used of [false,true]){
     await inject({...withLeft(value),used})
     assert.equal(await reading(),used?usedText:leftText)
   }
 }
 const accounts={...payload,items:items.map((p,i)=>i?p:{...p,account:'te•••r@example.invalid',plan:'Plus',otherAccounts:['se•••d@example.invalid'],updatedAt:payload.time,
   rows:[sample('other','Other','5 小时',100),sample('main','Codex','每周',76)],
   alternate:{name:'Codex',plan:'Pro',account:'de•••t@example.invalid',rows:[sample('main','Codex','5 小时',42)]}})};
 await inject(accounts);assert.equal(await reading(),'76%');
 await click('windows:0');
 assert.deepEqual(await page.locator('.accountLine span').allTextContents(),['te•••r@example.invalid','se•••d@example.invalid','de•••t@example.invalid']);
 assert.equal(await page.locator('.group h3').first().innerText(),'Codex');
 assert.equal(await page.locator('.inactive .value').count(),0);
 assert.equal(await page.locator('.alternate .value').textContent(),'42%');
 assert.equal(await page.locator('.accountLine:has(+.alternate)').evaluate(e=>getComputedStyle(e).borderBottomWidth),'0px');
 assert.equal(await page.locator('.alternate').evaluate(e=>getComputedStyle(e).borderTopWidth),'1px');
 if(process.argv.includes('--preview')){
   await page.waitForTimeout(650);
   await page.screenshot({path:path.resolve(__dirname,'../build/checks/account-example.png')});
 }
 for(const width of [260,336,410]){await page.setViewportSize({width,height:540});await check()}
 await click('home');
 const manage={...accounts,items:accounts.items.map(q=>q.id? q:{...q,via:'Codex',independent:true,entry:'main',selectable:true,
  alternate:{...q.alternate,id:0,entry:'secondary',selectable:true,removable:true,balances:[]}})}
 await inject(manage);await click('windows:0');await click('accounts')
 for(const width of [260,336,410]){await page.setViewportSize({width,height:540});await check()}
 assert.equal(await page.locator('.profile').count(),2)
 await click('addHere');await click('back');await click('remove:1');await click('cancelDetach')
 assert.equal(await page.evaluate(()=>messages.some(s=>s.startsWith('detach:'))),false)
 await click('display:1');await sent('display:0:secondary')
 const selected={...manage,items:manage.items.map(q=>q.id?q:{...q,displayEntry:'secondary',pinned:true})}
 await inject(selected)
 if(process.argv.includes('--preview'))await page.screenshot({path:path.resolve(__dirname,'../build/checks/profiles.png')})
 await click('back');assert.equal(await page.locator('.accountLine span').first().textContent(),'de•••t@example.invalid')
 await click('home');assert.equal(await reading(),'42%')
 const absent={...selected,items:selected.items.map(q=>q.id?q:{...q,alternate:null,unavailable:true,displayEntry:q.entry})}
 const pinnedStale={...selected,items:selected.items.map(q=>q.id?q:{...q,alternate:{...q.alternate,updatedAt:payload.time-1800,stale:true}})}
 for(const width of [410,336,260]){
   await page.setViewportSize({width,height:540})
   await inject(pinnedStale);await check()
   assert.equal(await reading(),'42%')
   assert.match(await el('windows:0').innerText(),/上次 \d\d:\d\d/)
   assert.match(await page.locator('footer').innerText(),/部分读取失败/)
   await inject(absent);await check()
   assert.match(await el('windows:0').innerText(),/固定账号不可用/)
   assert.match(await el('windows:0').innerText(),/Codex/)
   assert.match(await page.locator('footer').innerText(),/部分读取失败/)
 }
 await page.setViewportSize({width:410,height:540})
 await inject(selected)
 const unavailable=async()=>{
   await el('follow').waitFor()
   assert.match(await page.locator('.connection').innerText(),/固定账号不可用/)
   assert.equal(await page.locator('.natural.data').count(),0)
 }
 await click('windows:0');await inject(absent);await unavailable()
 await inject({kind:'open',id:0});await unavailable()
 await inject({kind:'open',id:1});await page.locator('.platformTabs button').first().click();await unavailable()
 await click('home')
 await inject(absent);assert.equal(await el('windows:0').locator('.value').count(),0)
 await click('windows:0');assert.match(await page.locator('.connection').innerText(),/固定账号不可用/)
 await inject(selected);await click('home');assert.equal(await reading(),'42%')
 await inject({kind:'open',id:0})
 assert.equal(await page.locator('.accountLine span').first().textContent(),'de•••t@example.invalid')
 await click('accounts');await click('follow');await sent('display:0:auto')
 await click('remove:1');await click('confirmDetach');await sent('detach:0:secondary')
 await click('home')
 assert.equal(await page.evaluate(()=>messages.filter(x=>x==='refresh').length),0)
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
 await click('all');await click('info:1');await click('back');assert.equal(await page.locator('.device').count(),9);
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
 await inject(payload);
 const slider=page.getByRole('slider',{name:'透明度'});
 const tint=()=>page.locator('.quota-shell').evaluate(e=>getComputedStyle(e).backgroundColor);
 const writes=()=>page.evaluate(()=>messages.filter(m=>m.startsWith('transparency:')));
 assert.equal(await slider.inputValue(),'65');
 const t0=await tint(),box=await slider.boundingBox();
 const drag=x=>page.mouse.move(box.x+box.width*x,box.y+box.height/2,{steps:6});
 await drag(.65);await page.mouse.down();await drag(.25);
 const t1=await tint();
 assert.notEqual(t0,t1);
 await inject({...payload,busy:true});
 assert.equal(await tint(),t1);
 await drag(.96);
 assert.notEqual(await tint(),t1);
 assert.deepEqual(await writes(),[]);
 await page.mouse.up();
 const saved=Number(await slider.inputValue());
 assert.ok(saved>90);
 assert.deepEqual(await writes(),['transparency:'+saved]);
 await click('home');
 await inject({...payload,transparency:saved,dark:true});
 await click('settings');
 assert.equal(await slider.inputValue(),String(saved));
 await slider.press('Home');await sent('transparency:0');
 assert.match(await tint(),/^rgb\(/);
 await slider.press('End');await sent('transparency:100');
 assert.match(await tint(),/, 0\)$/);
 await inject({...payload,glassEnabled:false});
 assert.ok(await slider.isDisabled());
 await inject(payload);
 for(const width of [260,336,410]){await page.setViewportSize({width,height:540});await check()}
 assert.doesNotMatch(await page.locator('.content').innerText(),/快照/);
 await click('checkUpdate');await sent('checkUpdate');
 const release={version:'1.0',tag:'v1.0.1',notes:'修复测试问题\n<img src=x>'};
 await inject({kind:'update',update:release});
 await click('checkUpdate');
 assert.equal(await page.locator('.release p').textContent(),release.notes);
 assert.equal(await page.locator('.release img').count(),0);
 await click('dismissUpdate');
 assert.ok(await page.evaluate(()=>!messages.some(m=>m.startsWith('installUpdate:'))));
 await click('home');
 for(const width of [410,336,320,260]){
   await page.setViewportSize({width,height:540});await check();
   assert.ok(await el('update').isVisible());
 }
 await click('update');await click('installUpdate');await sent('installUpdate:v1.0.1');
 await inject({kind:'update',update:{...release,downloading:true,message:'正在下载'}});
 await click('cancelUpdate');await sent('cancelUpdate');
 await inject({kind:'update',update:{version:'1.0',message:'已是最新版本'}});
 await page.setViewportSize({width:410,height:540});
 await click('home');await click('settings');
 await click('updates');await sent('updates:0');
 for(const m of [10,15,1,5]){await click('interval');await sent('interval:'+m)}
 assert.doesNotMatch(await page.locator('.content').innerText(),/当前 Windows 用户/);
 await page.getByRole('radio',{name:'紧凑'}).click();await sent('width:336');
 for(const [label,width] of [['窄版',260],['紧凑',336],['宽版',410],['紧凑',336],['宽版',410]]){
   await page.getByRole('radio',{name:label}).click()
   await page.setViewportSize({width,height:540})
   const aligned=await page.locator('.controls').evaluate(async root=>{
     for(let frame=0;frame<8;frame++){
       await new Promise(requestAnimationFrame)
       const selected=root.querySelector('[aria-checked=true]')
       const rect=selected.getBoundingClientRect()
       const glass=selected.querySelector('[data-glass-highlight]').getBoundingClientRect()
       if(root.hasAttribute('data-glass-moving')||Math.abs(rect.left+rect.width/2-glass.left-glass.width/2)>1)return false
     }
     return true
   })
   assert.ok(aligned,'Selected width highlight drifted')
 }
 await click('motion');await sent('motion:0');
 assert.equal(await el('strip').innerText(),'任务栏显示');await click('strip');await sent('strip:0');
 await click('home');
 await inject({...payload,busy:true,time:0,items:items.map(p=>p.id===7?{...p,balances:[]}:p)});
 assert.equal(await page.locator('.summary').count(),3);
 assert.equal(await el('windows:7').count(),0);
 await click('all');await click('info:7');await click('authorize:7');await click('home');
 await inject({...payload,hidden:[0,1]});assert.equal(await page.locator('.summary').count(),2);
 await inject(payload);await click('windows:1');await click('settings')
 await click('about');await click('back');assert.ok(await el('language').isVisible())
 await click('all');await click('info:7');await click('back');await click('back')
 assert.ok(await el('language').isVisible())
 await page.keyboard.press('Escape')
 assert.equal(await page.locator('.intro h2').innerText(),'Antigravity')
 await click('settings');await click('about');await click('home')
 assert.ok(await el('windows:1').isVisible())
 await click('settings')
 await inject({kind:'busy'})
 assert.ok(await el('refresh').isDisabled())
 assert.match(await el('refresh').innerText(),/正在刷新/)
 await inject(payload)
 assert.equal(await el('refresh').isDisabled(),false)
 await click('refresh');await sent('refresh')
 await inject({kind:'cooldown',seconds:11})
 assert.match(await el('refresh').innerText(),/11 秒后可刷新/)
 assert.ok(await el('refresh').isDisabled())
 await inject(payload)
 assert.ok(await el('refresh').isDisabled())
 await page.waitForFunction(()=>document.querySelector('[data-act="refresh"]').innerText.includes('10 秒后可刷新'))
 await inject({kind:'cooldown',seconds:1})
 await page.waitForFunction(()=>!document.querySelector('[data-act="refresh"]').disabled)
 await click('home')
 await inject({...payload,items:items.map(q=>q.id===1?{...q,rows:Array.from({length:10},(_,i)=>sample('id'+i,'Group '+i,'5 小时',40))}:q)})
 await click('windows:1')
 const detailScroll=page.locator('.details .content')
 await detailScroll.evaluate(el=>{el.scrollTop=158;return new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r())))})
 assert.equal(await detailScroll.evaluate(el=>el.scrollTop),158)
 await page.locator('.platformTabs button').first().click()
 assert.equal(await detailScroll.evaluate(el=>el.scrollTop),0)
 await page.locator('.platformTabs button').nth(1).click()
 assert.equal(await detailScroll.evaluate(el=>el.scrollTop),158)
 await click('home')
 const longMoney=[{currency:'CNY',amount:'1234.12345678'},{currency:'USD',amount:'0.00123456789012'}]
 await inject({...payload,items:items.map(q=>q.id===7?{...q,balances:longMoney}:q)})
 for(const width of [410,336,320,260]){
    await page.setViewportSize({width,height:540});await check()
    const balances=el('windows:7').locator('.balance')
    assert.deepEqual(await balances.allTextContents(),['¥1234.12345678','$0.00123456789012'])
    assert.ok(await balances.evaluateAll(nodes=>nodes.every(n=>n.scrollWidth<=n.clientWidth+1&&n.offsetHeight<=Math.ceil(parseFloat(getComputedStyle(n).lineHeight)))))
 }
 await inject({...payload,language:'en',items:items.map(q=>q.id===9?{...q,rows:[sample('t','智谱 BigModel · Token','5 小时',88),sample('c','智谱 BigModel · 积分','5 小时',35)]}:q)})
 await click('windows:9')
 assert.deepEqual(await page.locator('.group h3').allTextContents(),['BigModel · Token','BigModel · credits'])
 await click('home')
 console.log('Pinned account status, refresh feedback, navigation, sign-in isolation, scroll, long balances and GLM groups PASS')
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
 // Model the fixed native surface. Every height acknowledgement can arrive
 // after a second click, hide, or a fresh popup with a different target.
 await page.setViewportSize({width:336,height:670})
 await inject({kind:'hide'});await inject({...payload,surfaceLimit:670});await inject({kind:'open',id:0})
 const shell=page.locator('.quota-shell')
 const short=await shell.evaluate(e=>e.offsetHeight)
 const turn=idx=>page.locator('.platformTabs [role=radio]').nth(idx).evaluate(e=>e.click())
 await page.evaluate(()=>{window.heights=[];window.bottoms=[];window.sampler=setInterval(()=>{
    const panel=document.querySelector('.quota-shell'),nav=panel?.querySelector('nav')
    if(nav){heights.push(panel.offsetHeight);bottoms.push(nav.getBoundingClientRect().bottom)}
 },10)})
 await turn(1)
 await page.waitForFunction(h=>document.querySelector('.quota-shell').offsetHeight>h+20,short)
 await turn(0)
 await page.waitForFunction(h=>document.querySelector('.quota-shell').offsetHeight===h,short)
 const trace=await page.evaluate(()=>{clearInterval(sampler);return {heights,bottoms}})
 assert.ok(new Set(trace.heights).size>=3,'Height jumped directly to target')
 assert.ok(Math.max(...trace.bottoms)-Math.min(...trace.bottoms)<1,'Bottom navigation moved')
 const oldAccount={...items[0],account:'B',entry:'secondary',stale:true,updatedAt:payload.time-1800,note:'请求过于频繁，请稍后刷新'}
 const multi=many.map(q=>q.id===1?{...q,stale:true,updatedAt:payload.time-7200,rows:Array.from({length:10},(_,i)=>sample('slot'+i,'Model '+i,'每周',i+20))}:q.id===7?{...q,stale:true}:q)
 const popup=page.locator('.platformPopup')
 async function checkPlaceholder(selector){
   const row=page.locator('.quota-shell > '+selector)
   assert.ok(await row.evaluate(e=>e.inert&&e.getAttribute('aria-hidden')==='true'&&e.offsetHeight>0))
   assert.equal(await row.getByRole('button').count(),0)
   assert.equal(await row.getByRole('radio').count(),0)
   await page.locator('header button').first().focus()
   for(let i=0;i<24;i++){
     await page.keyboard.press('Tab')
     const tag=await page.evaluate(()=>document.activeElement.closest('nav,footer')?.tagName||document.activeElement.tagName)
     assert.ok(tag!=='NAV'&&tag!=='FOOTER','Tab reached a clipped '+tag)
     if(tag==='BODY')return
   }
   assert.fail('Tab did not exit the main document')
 }
 await inject({kind:'hide'})
 await page.setViewportSize({width:336,height:670})
 const paired={...payload,items:many,surfaceLimit:670,dockReady:true}
 await inject(paired);await inject({kind:'open'})
 await checkPlaceholder('footer')
 await inject({kind:'open',id:0});await checkPlaceholder('nav')
 await inject({kind:'dockAction',action:'more'})
 await popup.locator('.pop button:focus').waitFor()
 assert.equal(await popup.getByRole('button').count(),many.length)
 await page.keyboard.press('Escape');await popup.waitFor({state:'hidden'})
 await sent('focusMore')
 await inject({...paired,items:[many[0]]});await checkPlaceholder('footer')
 await inject({...paired,dockReady:false})
 const more=page.getByRole('button',{name:'更多平台'})
 await more.press('Enter');await popup.locator('.pop button:focus').waitFor()
 await page.keyboard.press('Escape');await popup.waitFor({state:'hidden'})
 assert.ok(await more.evaluate(b=>document.activeElement===b))
 await page.getByRole('button',{name:'返回总览'}).press('Enter')
 await page.locator('footer').getByRole('button',{name:/我的 AI/}).press('Enter')
 await page.locator('.other').waitFor()
 console.log('Visible-only keyboard and accessibility controls, menu focus and single-view fallback PASS')
 async function menuBounds(){
   await page.waitForTimeout(620)
   // Slow compositors can still be shrinking at this point. Keep the timed
   // observation, then synchronize on the host height, not on a passing menu.
   const sample=await page.evaluate(()=>{
    const shell=document.querySelector('.quota-shell')
    const nav=shell.querySelector('nav')
    const expected=Math.min(innerHeight,shell.querySelector('header').offsetHeight+
     shell.querySelector('.natural').offsetHeight+nav.offsetHeight+2)
    const overlap=document.querySelector('.platformPopup').getBoundingClientRect().bottom-nav.getBoundingClientRect().top
    return {width:innerWidth,height:shell.offsetHeight,expected,overlap}
   })
   if(sample.overlap>1)console.warn('Menu overlap at 620 ms',JSON.stringify(sample))
   await page.waitForFunction(expected=>{
    const last=messages.findLast(m=>m.startsWith('height:'))
    return document.querySelector('.quota-shell').offsetHeight===expected&&Number(last?.split(':')[1])===expected
   },sample.expected,{timeout:4000})
   // Allow the resize observer and the popover positioner to paint.
   await page.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>
    requestAnimationFrame(()=>requestAnimationFrame(()=>done())))))
   const bounds=await page.evaluate(()=>{
    const r=s=>document.querySelector(s).getBoundingClientRect()
    return [r('.quota-shell').top,r('.platformPopup').top,r('.platformPopup').bottom,r('nav').top]
   })
   assert.ok(bounds[0]<=bounds[1]+1&&bounds[2]<=bounds[3]+1,JSON.stringify(bounds))
   await check()
 }
 for(const width of [260,336,410]){
   await inject({kind:'hide'})
   await page.setViewportSize({width,height:540})
   const state={...payload,items:multi,surfaceLimit:540,dockReady:true}
   await inject(state);await inject({kind:'open'})
   await page.locator('.content').evaluate(e=>e.scrollTop=e.scrollHeight)
   await click('settings');await page.waitForTimeout(400)
   assert.equal(await page.locator('.content').evaluate(e=>e.scrollTop),0)
   await inject({...state,items:[{...multi[0],extraAccounts:[oldAccount,{...oldAccount,entry:'other',updatedAt:null}]},...multi.slice(1)]})
   await inject({kind:'open',id:0})
   const previous=await page.locator('.alternate .readingState').allTextContents()
   assert.match(previous[0],/上次 \d\d:\d\d/);assert.equal(previous[1],'上次')
   await inject(state)
   for(const delay of [80,180]){
     await inject({kind:'open',id:1});await page.waitForTimeout(500)
     await turn(0);await page.waitForTimeout(delay)
     await inject({kind:'dockAction',action:'more'});await menuBounds()
     const rows=popup.locator('.pop button')
     assert.match(await rows.nth(1).innerText(),/≈/)
     assert.match(await rows.nth(multi.findIndex(q=>q.id===7)).innerText(),/≈/)
     assert.equal(await page.locator('.platformTabs canvas').count(),0)
     if(delay===80)await rows.last().click()
     else await rows.first().click()
     await popup.waitFor({state:'hidden'})
     assert.equal(await page.locator('.intro h2').innerText(),delay===80?multi.at(-1).name:multi[0].name)
   }
   await inject({kind:'open',id:1});await page.waitForTimeout(500)
   await inject({kind:'dockAction',action:'more'});await popup.waitFor()
   await inject({...state,items:multi.map(q=>q.id===1?{...q,rows:q.rows.slice(0,1)}:q)})
   await menuBounds();await page.keyboard.press('Escape');await popup.waitFor({state:'hidden'})
 }
 console.log('Dock clipping, rapid menu, stale balances, independent timestamps and scroll reset PASS')
 await inject({kind:'hide'});await page.setViewportSize({width:336,height:670})
 await inject({...payload,surfaceLimit:670});await inject({kind:'open',id:0})
 await turn(1);await inject({kind:'hide'});await inject({kind:'open',id:0})
 await page.waitForTimeout(440);assert.equal(await shell.evaluate(e=>e.offsetHeight),short)
 await inject({...payload,surfaceLimit:670,motion:false})
 await turn(1)
 await page.waitForFunction(h=>document.querySelector('.quota-shell').offsetHeight>h+20,short)
 const tall=await shell.evaluate(e=>e.offsetHeight)
 assert.ok(tall>short+20)
 await turn(0);await page.waitForFunction(h=>document.querySelector('.quota-shell').offsetHeight===h,short)
 await page.emulateMedia({reducedMotion:'reduce'})
 await inject({...payload,surfaceLimit:670})
 await turn(1);await page.waitForFunction(h=>document.querySelector('.quota-shell').offsetHeight===h,tall)
 await page.emulateMedia({reducedMotion:'reduce'});await inject({kind:'hide'});await inject({kind:'open'});
 assert.equal(await page.locator('.quota-shell').evaluate(e=>getComputedStyle(e,'::after').animationName),'none');
 await inject({...payload,items:[]});assert.equal(await page.locator('.rail').count(),0);
 await page.keyboard.press('Escape');await sent('hide');
 const free={official:true,full:false,device:'QH1-AAAAAA-BBBBBB-CCCCCC-DDDDDD-EEEEEE',deadline:Math.floor(Date.now()/1000)+7200}
 const stateOf=member=>({...payload,member,items:[many[0],{...many[1],rows:[],switchable:true}],hidden:[1],update:{version:'1.1'}})
 await inject(stateOf(free));await inject({kind:'open'})
 assert.equal(await page.locator('.summary').count(),1)
 await click('all');await click('info:1');await sent('visible:1:1')
 await click('add');assert.equal(await page.locator('.offer strong').textContent(),'¥6')
 await click('copyMachine');await sent('copyMachine')
 await el('license').fill('Q1.invalid');await click('activate');await sent('activate:Q1.invalid')
 await inject(stateOf({...free,deadline:0,message:'激活码无效或不属于本机'}))
 assert.equal(await page.locator('.offer strong').textContent(),'¥10')
 assert.match(await page.locator('.membership').innerText(),/激活码无效/)
 await click('home');await click('settings')
 assert.match(await el('membership').innerText(),/未激活/)
 assert.equal(await el('updates').count(),0)
 for(const width of [260,336,410]){
  await page.setViewportSize({width,height:620})
  for(const language of ['zh-Hans','zh-Hant','en','ko','ja']){
   await inject({...stateOf(free),language,dark:width===336});await check()
   await click('membership');await check()
   assert.ok(await page.locator('.membership').evaluate(e=>e.scrollWidth<=e.clientWidth+1))
   await click('back')
  }
 }
 await inject(stateOf({...free,full:true,gift:true}))
 assert.match(await el('membership').innerText(),/已激活.*老用户永久免费/)
 await click('membership');assert.equal(await el('activate').count(),0)
 await click('back');await inject(stateOf({...free,full:true}))
 assert.match(await el('membership').innerText(),/已激活.*永久会员/)
 await inject(stateOf({official:false,full:false}))
 assert.equal(await el('checkUpdate').count(),0)
 for(const member of [free,{official:false,full:false},{official:true,full:true}]){
   const guides=[1,3].map(id=>({...items[id],note:'未登录',rows:[]}))
   await inject({...stateOf(member),items:[...guides,...[0,2].map(id=>({...items[id],independent:true,pinned:true,unavailable:true,rows:[],removalEntries:['saved'+id]}))]})
   await inject({kind:'open'});await click('all')
   for(const id of [1,3]){
     await click('info:'+id);await page.evaluate(()=>messages.length=0)
     await click('addHere');await sent('guide:'+id)
     assert.equal(await page.locator('.membership').count(),0);await click('back')
   }
   if(!member.full)for(const id of [0,2]){
     await click('info:'+id);await click('follow');await sent('display:'+id+':auto')
     assert.equal(await page.locator('[data-act^="display:"]').count(),0)
     await click('remove:1');await click('confirmDetach');await sent('detach:'+id+':saved'+id)
     await click('addHere');await page.waitForSelector('.membership');await click('back');await click('back')
   }
 }
 await inject({...stateOf(free),update:{version:'1.1',tag:'v1.3',manual:true,required:false}})
 await inject({kind:'open'});await click('update');assert.match(await el('installUpdate').innerText(),/手动下载/)
 await click('installUpdate');await sent('installUpdate:v1.3');await click('dismissUpdate')
 assert.equal(await page.locator('.summary').count(),1)
 await inject({...stateOf(free),update:{version:'1.1',required:true,tag:'v1.2'}})
 assert.equal(await el('dismissUpdate').count(),0)
 await page.keyboard.press('Escape');await inject({kind:'open',id:0})
 assert.equal(await page.locator('.summary,nav,footer,[data-act=home]').count(),0)
 await click('installUpdate');await sent('installUpdate:v1.2')
 console.log('Membership UI PASS: lifetime gift, activation, offer, 5 locales, switch, source build, mandatory update')
 assert.deepEqual(external,[]);
 assert.deepEqual(errors,[]);console.log('Panel PASS: offline rendering, progressive results, auto periods, money, regions, visibility, settings, 260/320/336/410px, menu placement, 12 toggles, 10 reopen cycles, reduced motion, empty state');
 }catch(e){
   await page.screenshot({path:path.resolve(__dirname,'../build/panel-failure.png'),timeout:3000}).catch(()=>{});
   if(errors.length)console.error(errors.slice(0,3));
   throw e;
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
