// Self-contained examples. These values never come from the visitor's computer.
const services = [
 ['Codex','codex-color','Plus',[['5 小时',76,'1 小时 24 分钟'],['每周',38,'3 天 8 小时']]],
 ['Antigravity','antigravity-color','Gemini',[['5 小时',88,'2 小时 18 分钟'],['每周',64,'2 天 6 小时'],['5 小时',52,'46 分钟','Claude 与 GPT']]],
 ['Claude Code','claude-color','Max',[['5 小时',16,'32 分钟'],['每周',43,'1 天 5 小时']]],
 ['DeepSeek','deepseek-color','API 余额',[]],
 ['GitHub Copilot','githubcopilot'],['Grok Build','grok'],['Kimi Code','kimi-color'],['智谱 ZCode','zhipu-color'],['MiniMax Code','minimax-color'],['Cursor','cursor'],['Gemini CLI','gemini-color']
]
const get = q=>document.querySelector(q)
const el = id => document.getElementById(id)
const icon = id=>'<svg aria-hidden="true"><use href="#'+id+'"/></svg>'
const logo = id=>'<img src="../src/assets/'+services[id][1]+'.png" alt="">'
const amount = left=> used ? 100-left : left
const currency = '¥ 36.50'
const arrow = icon('chev')
let used=false, active=-1
const card=get('.glass')
const row = (id,period,index=-1)=>{
 const [name,,plan,limits]=services[id]
 const [label,left,time,group]=period||[]
 const summary=index<0
 const tag=summary?'button':'div'
 const title=summary?logo(id)+'<b>'+name+'</b><small>'+plan+'</small>':'<b>'+(group?group+' · ':'')+(label?label+'额度':'人民币余额')+'</b>'
 const metric=period?'<strong>'+amount(left)+'<i>%</i></strong>':'<strong>'+currency+'</strong>'
 let html='<'+tag+' class="row'+(left<=20?' low':'')+'"'+(summary?' data-pick="'+id+'"':'')+'><span class="primary">'+title+'<span class="tag">'+(summary&&label?'<small>'+label+'</small>':'')+metric+'</span>'+(summary?arrow:'')+'</span>'
 if(period){
  html+='<span class="rail"><i style="width:'+amount(left)+'%"></i></span><span class="meta">'+icon('clock')+time+'后重置'
  if(summary&&limits[1])html+='<span>每周 '+amount(limits[1][1])+'%</span>'
  html+='</span>'
 }
 return html+'</'+tag+'>'
}
const chips=el('chips')
const demo=services.slice(0,4)
chips.innerHTML=demo.map(([name],i)=>'<button data-pick="'+i+'" aria-label="'+name+' 详情">'+logo(i)+'<span></span></button>').join('')
function render(){
 const overview=active===-1
 el('name').textContent=overview?'Qrow':services[active][0]
 el('back').hidden=overview
 get('.mark').hidden=!overview
 get('.switch').hidden=active===3
 card.classList.toggle('used',used)
 document.querySelectorAll('.switch button').forEach((b,i)=>b.setAttribute('aria-pressed',String(!!i===used)))
 el('overview').innerHTML=overview?'查看详情 '+arrow:'返回总览 '+arrow
 chips.querySelectorAll('button').forEach((b,i)=>{
  const limits=services[i][3]
  const value=limits.length?amount(limits[0][1])+'%':currency
  b.querySelector('span').textContent=value
  b.classList.toggle('active',i===active)
  b.setAttribute('aria-pressed',String(i===active))
  b.setAttribute('aria-label',services[i][0]+' '+(limits.length?(used?'已用':'剩余'):'余额')+value)
 })
 if(overview)el('screen').innerHTML=demo.map((item,i)=>row(i,item[3][0])).join('')
 else{
  const [name,,plan,limits]=services[active]
  el('screen').innerHTML='<div class="detail"><strong>'+name+'</strong><p>'+plan+'</p></div>'+(limits.length?limits:[null]).map((period,i)=>row(active,period,i)).join('')
 }
}
function show(i){
 const wasInside=el('screen').contains(document.activeElement)||el('back')===document.activeElement
 const last=active
 active=i
 render()
 if(wasInside)(active<0?get('#screen [data-pick="'+last+'"]'):el('back'))?.focus({preventScroll:true})
}
el('overview').onclick=()=>show(active<0?0:-1)
el('back').onclick=()=>show(-1)
document.querySelectorAll('.switch button').forEach((b,i)=>b.onclick=()=>{used=!!i;render()})
document.addEventListener('click',event=>{
 const pick=event.target.closest('[data-pick]')
 if(pick)show(+pick.dataset.pick===active?-1:+pick.dataset.pick)
})
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&active>=0)show(-1)})
el('theme').onclick=()=>{
 const night=card.classList.toggle('night')
 el('theme').setAttribute('aria-pressed',String(night))
 el('theme').innerHTML=icon(night?'sun':'moon')
}
document.querySelectorAll('[data-logos]').forEach(group=>{
 group.innerHTML=group.dataset.logos.split(',').map(i=>'<span>'+logo(i)+services[i][0]+'</span>').join('')
})
render()
