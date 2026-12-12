const panel=document.querySelector('#panel');
const host=window.chrome?.webview;
const send=message=>host?.postMessage(message);
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const paths={
 clock:'<circle cx="12" cy="12" r="9"/><path d="M12 6v6l4 3"/>',
 refresh:'<path d="M20 10a8.5 8.5 0 1 0 0 5M20 4v6h-6"/>',
 back:'<path d="M15 5l-7 7 7 7"/>',next:'<path d="M9 5l7 7-7 7"/>',
 moon:'<path d="M20 14A8 8 0 0 1 10 4a8.5 8.5 0 1 0 10 10Z"/>',
 sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M2 12h2M20 12h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1"/>',
 gear:'<circle cx="12" cy="12" r="3"/><path d="m9.3 4 .6-2h4.2l.6 2 2.2 1.3 2.1-.5 2.1 3.6-1.5 1.6v3.6l1.5 1.9-2.1 3.6-2.1-.5-2.2 1.3-.6 2h-4.2l-.6-2-2.2-1.3-2.1.5-2.1-3.6 1.5-1.9V10L2.9 8.4 5 4.8l2.1.5Z"/>'
};
const icon=(s,c='')=>'<svg class="'+c+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+paths[s]+'</svg>';
const mark='<span class="dotmark"><i></i><i></i><i></i></span>';
const brand=id=>'<img alt="" class="brand '+([3,4,6].includes(id)?'mono':'')+'" src="'+images[id]+'">';
const button=(act,body,cls='my-link',title='')=>'<button data-act="'+act+'" class="'+cls+'" '+(title?'aria-label="'+title+'" title="'+title+'"':'')+'>'+body+'</button>';
let items=[],busy=true,last=0,used=false,dark=false,screenName='home',active=0,origin='home',chosen={},strip=true,interval=5;
const stamp=t=>new Date(t*1000).toLocaleTimeString('zh-CN',{hour:'2-digit',minute:'2-digit',hour12:false});
function timing(t){
 if(!t)return '未提供重置时间';
 const mins=Math.ceil((t*1000-Date.now())/60000);
 if(mins<=0)return '已到重置时间';
 const days=Math.floor(mins/1440),h=Math.floor(mins%1440/60),m=mins%60;
 return (days?days+' 天 '+(h?h+' 小时':''):(h?h+' 小时 ':'')+(m?m+' 分钟':''))+'后重置';
}
const expired=r=>r.reset&&r.reset*1000<=Date.now();
const primary=p=>p.rows.find(x=>x.key===chosen[p.id])||p.rows.find(x=>x.key==='gemini-5h')||p.rows.find(x=>x.period==='5 小时')||p.rows[0];
function row(p,r,i){
 const n=Math.round(used?100-r.left:r.left),warn=r.left<=20;
 const label=p.plan||r.group;
 const action='windows:'+p.id;
 return button(action,'<span class="line"><span class="name">'+brand(p.id)+esc(p.name)+'<small>'+esc(label)+'</small></span><span class="value '+(warn?'low':'')+'">'+(expired(r)?'—':n+'<i>%</i>')+'</span>'+icon('next','chev')+'</span>'+
 (expired(r)?'':track(n,warn))+'<span class="info">'+icon('clock')+'<span data-t="'+(r.reset||'')+'">'+timing(r.reset)+'</span><span class="tail">'+esc(r.period)+'额度</span></span>','summary','查看 '+p.name+' 的全部额度');
}
function windows(p){
 if(!p.rows.length)return detail(p);
 const groups=[...new Set(p.rows.map(r=>r.group))];
 return groups.map(g=>'<section class="group"><h2>'+esc(g)+'</h2>'+p.rows.map((r,i)=>{
  if(g!==r.group)return '';
  const n=Math.round(used?100-r.left:r.left),sel=primary(p)===r,low=r.left<=20;
  return button('pin:'+p.id+':'+i,'<span class="line"><span class="radio-dot '+(sel?'picked':'')+'"></span><b>'+esc(r.period)+'额度</b><span class="value '+(low?'low':'')+'">'+(expired(r)?'—':n+'<i>%</i>')+'</span></span>'+
   (expired(r)?'':track(n,low))+'<span class="info"><span data-t="'+(r.reset||'')+'">'+timing(r.reset)+'</span>'+(sel?'<span class="tail tick">首页与任务栏</span>':'')+'</span>','summary subrow','选择 '+esc(g)+' '+esc(r.period));
 }).join('')+'</section>').join('');
}
function all(){
 return items.map(p=>button('info:'+p.id,brand(p.id)+'<span class="provider-name">'+p.name+'<small>'+esc(p.rows.length?p.via:p.detected?p.note:'未检测到支持的客户端')+'</small></span><span class="state-tag">'+(p.rows.length?p.rows.length+' 项额度':p.detected?'查看原因':p.id===7?'查看说明':'安装指引')+'</span>'+icon('next','chev'),'device compact')).join('');
}
function detail(p){
 const help=!p.rows.length?'<p class="reason">'+esc(p.note)+'</p>':'';
 const get=(!p.detected||p.id===1&&p.via.includes('缺少')||p.id===3&&p.note.includes('需要'))&&p.id!==7;
 return '<div class="explain"><div class="check"><span>'+esc(p.via)+'</span><span class="'+(p.detected?'yes':'')+'">'+(p.rows.length?'已连接':p.detected?'已识别':'未识别')+'</span></div>'+help+
 (get?button('link:'+p.id,[8,9].includes(p.id)?'前往官方套餐页面 ↗':'官方安装指引 ↗','primary wide'):'')+
 '<div class="live-tools">'+button('refresh','重新检测','ghost')+(p.rows.length?button('home','返回额度','primary'):'')+'</div></div>';
}
function settings(){
 return '<div class="explain"><div class="check">天气旁显示额度'+button('strip',strip?'已开启':'已关闭','ghost')+'</div><div class="check">自动刷新'+button('interval',interval+' 分钟','ghost')+'</div><p class="fine">仅在任务栏有空间时显示。右键托盘图标可退出。点击额度行可选择任务栏显示的周期。</p><div class="live-tools">'+button('all','管理 AI','ghost')+button('refresh','重新检测','ghost')+button('quit','退出程序','ghost')+'</div></div>';
}
function render(replay=false){
 document.documentElement.classList.toggle('dark',dark);
 const home=screenName==='home',p=items[active],drill=screenName==='windows';
 const right=home?button('theme',icon(dark?'sun':'moon'),'square','切换深浅色')+button('settings',icon('gear'),'square','设置'):button('home','完成');
 const left=(home?'':button('back',icon('back'),'square','返回'))+'<h1>'+(home?mark+'AI 额度':drill||screenName==='info'?brand(p.id)+p.name:screenName==='all'?'我的 AI':'显示设置')+'</h1>';
 const empty='<div class="welcome">'+(busy?'正在读取本机额度…':'暂无可显示的额度')+'<small>'+(busy?'查询在后台完成':'在「我的 AI」中查看检测结果和安装指引')+'</small></div>';
 const body=home?items.filter(x=>x.rows.length).map(x=>row(x,primary(x))).join('')||empty:drill?windows(p):screenName==='all'?all()||empty:screenName==='info'?detail(p):settings();
 const foot=button(screenName==='all'?'home':'all',screenName==='all'?'返回额度':'我的 AI'+icon('next','chev'),'link')+
 '<small>'+(busy?'正在刷新…':last?stamp(last)+' 更新':'暂未更新')+'</small>'+button('refresh',icon('refresh'),'square '+(busy?'spin':''),'刷新额度');
 quotaUI.render({left,right,body,foot,showMode:home||drill,used,onMode:v=>{if(v!==used)toggleValues(()=>{used=v;send('used:'+(used?1:0));render()})}});
 play(replay);
 resize();
}
let oldHeight=0;
function resize(){
 const c=panel.querySelector('.content');
 if(!c)return;
 const h=Math.ceil([...c.children].reduce((n,el)=>{const s=getComputedStyle(el);return n+el.offsetHeight+parseFloat(s.marginTop)+parseFloat(s.marginBottom)},0)+panel.querySelector('.top').offsetHeight+panel.querySelector('.bottom').offsetHeight+6);
 if(h!==oldHeight){oldHeight=h;send('height:'+h)}
}
function go(page){screenName=page;render(page==='home');panel.querySelector('.content').scrollTop=0}
document.addEventListener('click',e=>{
 const el=e.target.closest('[data-act]');if(!el)return;
 const [act,a,b]=el.dataset.act.split(':');
 if(act==='pin'){
  const r=items[+a].rows[+b];chosen[a]=r.key;send('pin:'+a+':'+r.key);
  go('home');
 }else if(act==='windows'){active=+a;go('windows')}
 else if(act==='info'){active=+a;go(items[active].rows.length?'windows':'info')}
 else if(act==='theme'){dark=!dark;send('dark:'+(dark?1:0));render()}
 else if(act==='strip'){strip=!strip;send('strip:'+(strip?1:0));render()}
 else if(act==='interval'){interval=interval===5?10:interval===10?15:5;send('interval:'+interval);render()}
 else if(act==='back')go(screenName==='info'?'all':'home');
 else if(['all','settings','home'].includes(act))go(act);
 else if(act==='refresh'){if(!busy)send('refresh')}
 else if(act==='link'||act==='quit')send(el.dataset.act);
});
document.addEventListener('keydown',e=>{if(e.key==='Escape'){if(screenName==='home')send('hide');else go(screenName==='info'?'all':'home')}});
window.receive=m=>{
 if(m.kind==='open'){panel.hidden=false;go('home');return}
 if(m.kind==='hide'){panel.hidden=true;return}
 if(m.kind==='busy'){busy=true;render();return}
 items=m.items;busy=m.busy;last=m.time;dark=m.dark;strip=m.strip;used=m.used;chosen=m.chosen;interval=m.interval;
 if(!items[active]&&['windows','info'].includes(screenName))screenName='home';
 render(!busy);
};
host?.addEventListener('message',e=>window.receive(e.data));
setInterval(()=>{if(!panel.hidden)for(const el of panel.querySelectorAll('[data-t]')){
 const t=Number(el.dataset.t);if(t&&t*1000<=Date.now()&&el.closest('.summary').querySelector('.rail')){render();break}
 el.textContent=timing(t);
}},15000);
render();send('ready');
