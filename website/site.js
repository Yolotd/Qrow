// Self-contained examples. These values never come from the visitor's computer.
const services = [
 ['Codex','codex-color','Plus',[['5 小时',76,'1 小时 24 分钟'],['每周',38,'3 天 8 小时']]],
 ['Antigravity','antigravity-color','Gemini',[['5 小时',88,'2 小时 18 分钟'],['每周',64,'2 天 6 小时'],['5 小时',52,'46 分钟','Claude 与 GPT']]],
 ['Claude','claude-color','Max',[['5 小时',16,'32 分钟'],['每周',43,'1 天 5 小时']]],
 ['DeepSeek','deepseek-color','余额',[]],
 ['GitHub Copilot','githubcopilot'],['Grok','grok'],['Kimi Code','kimi-color'],['智谱 ZCode','zhipu-color'],['MiniMax Code','minimax-color']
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
 const title=summary?logo(id)+'<b>'+name+'</b><small>'+plan+'</small>':'<b>'+(group?group+' · ':'')+(label?label+'额度':'余额')+'</b>'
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
 updateChips()
 if(overview)el('screen').innerHTML=demo.map((item,i)=>row(i,item[3][0])).join('')
 else{
  const [name,,plan,limits]=services[active]
  el('screen').innerHTML='<div class="detail">'+logo(active)+'<strong>'+(active===3?'API 余额':plan)+'</strong></div>'+(limits.length?limits:[null]).map((period,i)=>row(active,period,i)).join('')
 }
}
function updateChips(){
 chips.querySelectorAll('button').forEach((b,i)=>{
  const limits=services[i][3]
  const value=limits.length?amount(limits[0][1])+'%':currency
  b.querySelector('span').textContent=value
  b.classList.toggle('active',i===active)
  b.setAttribute('aria-pressed',String(i===active))
  b.setAttribute('aria-label',services[i][0]+' '+(limits.length?(used?'已用':'剩余'):'余额')+value)
 })
}
const reduce=matchMedia('(prefers-reduced-motion: reduce)')
const still=()=>reduce.matches||document.body.classList.contains('paused')
const animate=(node,keyframes,duration)=>{
 if(still())return
 return node.animate(keyframes,{duration,easing:'cubic-bezier(.2,.85,.24,1)'})
}
let pop
function show(i){
 const wasInside=el('screen').contains(document.activeElement)||el('back')===document.activeElement
 const last=active
 active=i
 render()
 pop?.cancel()
 const rect=card.getBoundingClientRect()
 const source=chips.children[i>=0?i:last]
 if(source){
  const from=source.getBoundingClientRect()
  card.style.transformOrigin=(from.left+from.width/2-rect.left)+'px 100%'
  pop=animate(card,[{transform:'scale(.928) translateY(9px)'},{transform:'scale(1.007)'},{transform:'scale(1)'}],450)
 }
 if(wasInside)(active<0?get('#screen [data-pick="'+last+'"]'):el('back'))?.focus({preventScroll:true})
}
el('try').onclick=()=>{
 const i=active===1?0:1
 show(i)
 chips.children[i].focus({preventScroll:true})
 const bottom=chips.getBoundingClientRect().bottom
 if(bottom>innerHeight-18||card.getBoundingClientRect().top<0)
  chips.scrollIntoView({block:'end',behavior:still()?'instant':'smooth'})
}
el('overview').onclick=()=>show(active<0?0:-1)
el('back').onclick=()=>show(-1)
document.querySelectorAll('.switch button').forEach((b,i)=>b.onclick=()=>{
 if(used===!!i)return
 // Keep icons in place when the meter changes.
 used=!!i
 card.classList.toggle('used',used)
 document.querySelectorAll('.switch button').forEach((item,n)=>item.setAttribute('aria-pressed',String(n===i)))
 const rows=el('screen').querySelectorAll('.row')
 const update=(node,value)=>{
  if(!node)return
  node.firstChild.nodeValue=value
  animate(node,[{opacity:.55,translate:'0 5px'},{opacity:1,translate:'0 0'}],320)
 }
 rows.forEach((node,n)=>{
  const limits=services[active===-1?n:active][3]
  const period=limits[active===-1?0:n]
  if(!period)return
  const value=amount(period[1])
  node.querySelector('.rail i').style.width=value+'%'
  update(node.querySelector('.tag strong'),String(value))
  if(limits[1])update(node.querySelector('.meta span'),'每周 '+amount(limits[1][1])+'%')
 })
 updateChips()
})
const linked=target=>{
 document.querySelectorAll('.linked').forEach(n=>n.classList.remove('linked'))
 const pick=target.closest('[data-pick]')
 if(!pick||active>=0)return
 document.querySelectorAll('[data-pick="'+pick.dataset.pick+'"]').forEach(n=>n.classList.add('linked'))
}
for(const event of ['pointerover','focusin'])document.addEventListener(event,e=>linked(e.target))
card.addEventListener('pointermove',e=>{
 if(still()||e.pointerType!=='mouse')return
 const rect=card.getBoundingClientRect()
 card.style.setProperty('--x',(e.clientX-rect.left)+'px')
 card.style.setProperty('--y',(e.clientY-rect.top)+'px')
})
document.addEventListener('click',event=>{
 if(film.open||event.target.closest('#watch, #film'))return
 const pick=event.target.closest('[data-pick]')
 if(pick)show(+pick.dataset.pick===active?-1:+pick.dataset.pick)
 else if(active>=0&&!card.contains(event.target)&&!event.target.closest('#try')&&!event.composedPath().includes(card))show(-1)
})
document.addEventListener('keydown',e=>{
 if(e.key!=='Escape'||film.open)return
 if(anchor)closeGuide(true)
 else if(active>=0)show(-1)
})
el('theme').onclick=()=>{
 const night=card.classList.toggle('night')
 el('theme').setAttribute('aria-pressed',String(night))
 el('theme').innerHTML=icon(night?'sun':'moon')
}
el('pause').onclick=()=>{
 const paused=document.body.classList.toggle('paused')
 el('pause').setAttribute('aria-pressed',String(paused))
 el('pause').textContent=paused?'继续动效':'暂停动效'
 if(paused){
  pop?.cancel()
  card.getAnimations({subtree:true}).filter(a=>!a.animationName).forEach(a=>a.cancel())
 }
}
get('.copy small a').onclick=()=>{
 if(!el('verify').hidden)el('verify').open=true
}
el('copyHash').onclick=async()=>{
 const digest=el('digest')
 try{
  await navigator.clipboard.writeText(digest.textContent)
  el('copied').textContent='已复制'
 }catch{
  const range=document.createRange()
  range.selectNodeContents(digest)
  const selection=window.getSelection()
  selection.removeAllRanges()
  selection.addRange(range)
  el('copied').textContent='已选中，请手动复制'
 }
}
const notes=[
 '打开并登录 Codex。Qrow 读取当前账号的额度和套餐，详情页可核对脱敏邮箱。',
 '在官方 Antigravity CLI 登录后查询。详情按模型组显示各自的周期和重置时间。',
 '在 Claude Code 登录。只有官方客户端返回有效额度窗口时才显示读数。',
 '在「我的 AI」中授权 DeepSeek。人民币和美元余额分别显示，切换到「已用」也保留原金额。',
 '需要在 GitHub CLI 登录。账号权限或计费方式可能影响可用读数。',
 '请先在官方 Grok CLI 登录。Grok Build、Grok Bot 和 CLI 共用一个入口。',
 '在「我的 AI」选择 Kimi Code，打开本机授权，按订阅地区配置查询密钥。',
 '在「我的 AI」中选择智谱，按套餐所属地区授权 BigModel 或 Z.ai。',
 '在「我的 AI」选择 MiniMax，按订阅地区授权套餐查询。'
]
const guide=el('guide')
let anchor=null,motion
function placeGuide(){
 if(!anchor)return
 const area=el('support').getBoundingClientRect(),trigger=anchor.getBoundingClientRect()
 const width=guide.offsetWidth,height=guide.offsetHeight
 const center=trigger.left+trigger.width/2-area.left
 const left=Math.max(0,Math.min(area.width-width,center-width/2))
 const above=innerHeight-trigger.bottom<height+18&&trigger.top>height+18
 guide.style.left=left+'px'
 guide.style.top=((above?trigger.top-height-9:trigger.bottom+9)-area.top)+'px'
 guide.style.setProperty('--origin',(center-left)+'px '+(above?'100%':'0%'))
}
function closeGuide(restore=false){
 if(!anchor)return
 const previous=anchor
 anchor=null
 previous.setAttribute('aria-expanded','false')
 if(restore)previous.focus({preventScroll:true})
 motion?.cancel()
 motion=animate(guide,[{opacity:1,transform:'scale(1)'},{opacity:0,transform:'scale(.87)'}],210)
 if(motion)motion.onfinish=()=>{if(!anchor)guide.hidden=true}
 else guide.hidden=true
}
function openGuide(button,i){
 if(anchor===button)return closeGuide()
 closeGuide()
 motion?.cancel()
 anchor=button
 anchor.setAttribute('aria-expanded','true')
 el('guideTitle').textContent=services[i][0]
 guide.querySelector('p').textContent=notes[i]
 guide.hidden=false
 placeGuide()
 motion=animate(guide,[{opacity:0,transform:'scale(.83)'},{opacity:1,transform:'scale(1)'}],320)
}
document.querySelectorAll('[data-logos]').forEach(group=>{
 for(const i of group.dataset.logos.split(',')){
  const b=document.createElement('button')
  b.innerHTML=logo(i)+services[i][0]
  b.setAttribute('aria-expanded','false')
  b.setAttribute('aria-controls','guide')
  b.onclick=e=>{
   openGuide(b,i)
   if(e.detail===0&&anchor===b)get('#guide button').focus({preventScroll:true})
  }
  group.append(b)
 }
})
get('#guide button').onclick=()=>closeGuide(true)
for(const event of ['pointerdown','focusin'])document.addEventListener(event,e=>{
 if(!anchor||anchor.contains(e.target)||guide.contains(e.target))return
 closeGuide()
})
window.addEventListener('resize',()=>{if(anchor)closeGuide()})
render()

// The film is optional. Keep the desktop and its controls usable without downloading it.
const film=el('film')
const movie=film.querySelector('video')
const notice=el('film-status')
el('watch').onclick=()=>{
 film.showModal()
 notice.hidden=true
 if(!movie.hasAttribute('src')||movie.error)movie.src=movie.dataset.src
 if(movie.ended)movie.currentTime=0
 movie.play().catch(error=>{
  if(!film.open||error.name==='AbortError')return
  notice.textContent=movie.error?'视频暂时无法播放。关闭后可直接试用页面上的面板。':'请使用播放器的播放按钮。'
  notice.hidden=false
 })
}
movie.addEventListener('playing',()=>{notice.hidden=true})
movie.addEventListener('error',()=>{
 if(!film.open)return
 notice.textContent='视频加载失败。请关闭后重试，或直接试用页面上的面板。'
 notice.hidden=false
})
el('close-film').onclick=()=>film.close()
film.addEventListener('click',e=>{if(e.target===film)film.close()})
film.addEventListener('close',()=>{
 // A queued close event can arrive after the dialog was reopened.
 if(film.open)return
 movie.pause()
 el('watch').focus({preventScroll:true})
})
