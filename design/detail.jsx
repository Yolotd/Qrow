import {useState,useEffect,useRef} from 'react'
import {createRoot} from 'react-dom/client'
import {GlassCard} from '../src/ui/vendor/glass-card'
import {GlassTabs} from '../src/ui/vendor/glass-tabs'
import {GlassLayer} from '../src/ui/vendor/glass-layer'
import {Popover,PopoverTrigger,PopoverContent,PopoverTitle} from '@ui-sdk/react/popover'

const paths={
 back:'M14.5 5 7.5 12l7 7',next:'m9 5 7 7-7 7',down:'m5 9 7 7 7-7',
 refresh:'M20 10a8 8 0 1 0-.8 6M20 4v6h-6',
 moon:'M20.3 14.1A8.5 8.5 0 0 1 9.9 3.7a8.5 8.5 0 1 0 10.4 10.4Z',
 sun:'M16 12a4 4 0 1 1-8 0 4 4 0 0 1 8 0ZM12 2v2m0 16v2M2 12h2m16 0h2M5 5l1.5 1.5m11 11L19 19M5 19l1.5-1.5m11-11L19 5',
 gear:'m9.3 4 .6-2h4.2l.6 2 2.2 1.3 2.1-.5 2.1 3.6-1.5 1.6v3.6l1.5 1.9-2.1 3.6-2.1-.5-2.2 1.3-.6 2H10l-.7-2-2.2-1.3-2.1.5-2.1-3.6 1.5-1.9V10L3 8.4l2.1-3.6 2.1.5Z M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
 clock:'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM12 7v5l3 2',
 check:'m5 12 4 4 10-10',exit:'M12 3v9M6.5 5.5a8.5 8.5 0 1 0 11 0',
 info:'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM12 11v5M12 8h.01',
 more:'M5 12h.1M12 12h.1M19 12h.1',close:'M6 6l12 12M6 18 18 6',
 warn:'M12 3 1.8 20h20.4ZM12 9v4m0 3h.1'
}
const Icon=({n})=><svg className={'glyph '+n} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={n==='more'?3.5:1.7} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={paths[n]}/></svg>
const providers=[
 ['Codex','Pro',[['', '5 小时',76,'1 小时 24 分钟'],['','每周',38,'3 天 8 小时']]],
 ['Antigravity','Google AI Pro',[['Gemini','5 小时',88,'2 小时 18 分钟'],['Gemini','每周',64,'2 天 6 小时'],['Claude 与 GPT','5 小时',52,'46 分钟'],['Claude 与 GPT','每周',31,'4 天 5 小时']]],
 ['Claude','Max',[['','5 小时',16,'32 分钟'],['','每周',43,'1 天 9 小时']]],
 ['Copilot','Pro',[['','每月',62,'12 天']]],
 ['Cursor','Pro',[['','每月',49,'9 天']]],
 ['Kimi Code','海外',[['','每周',55,'2 天'],['','每月',81,'12 天']]],
 ['智谱 ZCode','国内',[['','5 小时',56,'2 小时'],['','每周',72,'6 天']]],
 ['MiniMax','国内',[['','5 小时',39,'1 小时'],['','每周',22,'3 天']]]
].map(([name,plan,rows],id)=>({id,name,plan,rows}))
const sizes=['自动','宽版','紧凑','窄版'],widths=[410,410,336,260]
const modes=[{value:'left',label:'剩余'},{value:'used',label:'已用'}]
const Logo=({id})=><img className={'logo '+([3,4,5].includes(id)?'mono':'')} src={logos[id]} alt=""/>
const Mark=()=> <span className="mark"><i/><i/><i/></span>
const buttonOptics={borderAlpha:.18,outlineAlpha:0,shadow:.08,light:.18,dispersion:0}
function ButtonGlass(){
 return <span className="pressGlass" data-glass-host="" aria-hidden="true"><GlassLayer material="tinted" trigger="button" pull={false} optics={buttonOptics}/></span>
}
function Action({children,className='',...props}){
 return <button className={'action '+className} {...props}>{!props.disabled&&<ButtonGlass/>}{children}</button>
}
const Choices=({label,options,value,change,cl=''})=><GlassTabs aria-label={label} size="sm" className={'controls '+cl} value={String(value)} onValueChange={v=>change(Number(v))} options={options.map((label,i)=>({value:String(i),label}))}/>
const Tool=({icon,name,act,cl=''})=><Action className={'tool '+cl} aria-label={name} title={name} onClick={act}><Icon n={icon}/></Action>
const opts={borderColor:'#fff',borderWidth:1,borderAlpha:.78,refraction:.45,bendDepth:.48,light:.07,shadow:0,dispersion:.015,dark:{borderAlpha:.26,tintColor:'#111d32',tint:.88}}
// Leave the radial edge and shadow to GlassCard. Only adjust the tint and saturation.
const frost={saturation:1.13,dark:{tintColor:'#101b34',tint:.7}}
const materials=[
 {name:'原版',tint:.88,blur:15,optics:opts},
 {name:'磨砂',tint:.58,blur:31,optics:frost},
 {name:'轻透',tint:.35,blur:19,optics:{...frost,dark:{...frost.dark,tint:.54}}}
]
function ReflectedLight(){
 return <svg aria-hidden="true" className="ambient" viewBox="0 0 1440 960" preserveAspectRatio="none">
  <defs>
   <linearGradient id="haze" x2="1" y2=".4"><stop stopColor="#8ccff7"/><stop offset=".5" stopColor="#b4d3ff"/><stop offset="1" stopColor="#d4c8fb"/></linearGradient>
   <linearGradient id="pearl" x1=".2" y1="0" x2=".65" y2="1"><stop stopColor="#fff" stopOpacity=".92"/><stop offset=".32" stopColor="#cee6ff" stopOpacity=".55"/><stop offset="1" stopColor="#408cd8" stopOpacity=".17"/></linearGradient>
   <linearGradient id="iris" x1="0" y1="0" x2=".8" y2=".55"><stop stopColor="#bae9ff"/><stop offset=".47" stopColor="#6d99f2"/><stop offset=".81" stopColor="#8590f4"/><stop offset="1" stopColor="#d1b6ff"/></linearGradient>
   <linearGradient id="ice" x1=".46" y1=".02" x2=".55" y2=".95"><stop stopColor="#bff5ff"/><stop offset=".34" stopColor="#6ec9ff"/><stop offset="1" stopColor="#5095e9"/></linearGradient>
  </defs>
  <path fill="url(#haze)" d="M0 0H1440V960H0Z"/>
  <path fill="url(#pearl)" d="M0 0H1440V290C859 564 750 72 0 438Z"/>
  <path fill="url(#iris)" d="M0 706C354 762 437 636 634 534C897 398 995 257 1185 218Q1349 178 1440 55V960H0Z"/>
  <path fill="url(#pearl)" opacity=".84" d="M0 80C243 199 321 401 728 442S1239 759 1440 544V960H0Z"/>
  <path fill="url(#ice)" d="M0 349C290 420 186 787 651 689S1170 491 1440 430V960H0Z"/>
  <path fill="url(#pearl)" d="M0 550C223 609 262 847 633 765S1107 586 1440 538V960H0Z"/>
  <path fill="url(#iris)" opacity=".87" d="M170 960C648 664 998 925 1440 644V960Z"/>
 </svg>
}
function Rail({value,low,stale=false}){
 return <span className={'rail '+(stale?'stale':low?'low':'')} aria-hidden="true"><i style={{'--p':value/100}}/></span>
}
const percent=n=><>{n}<em>%</em></>
function App(){
 const [active,setActive]=useState(1),[page,setPage]=useState('detail'),[both,setBoth]=useState(!singleTemplate)
 const [material,setMaterial]=useState(2)
 const {name:surface,...glass}=materials[material]
 const [size,setSize]=useState(0),[vw,setVw]=useState(innerWidth),[dark,setDark]=useState(false)
 const [mode,setMode]=useState('left'),[failure,setFailure]=useState(false)
 const [busy,setBusy]=useState(false),[stamp,setStamp]=useState('刚刚'),[menu,setMenu]=useState(false)
 const [enabled,setEnabled]=useState(providers.map(p=>p.id)),[closed,setClosed]=useState(false)
 const [motion,setMotion]=useState(!matchMedia('(prefers-reduced-motion: reduce)').matches)
 const dock=useRef(null),[space,setSpace]=useState(355)
 const nav=useRef(null),[listHeight,setListHeight]=useState(335)
 const [closing,setClosing]=useState(false)
 const width=Math.min(vw-26,size?widths[size]:vw>=900?410:vw>=726?336:vw>=590?260:vw>=440?410:vw>=366?336:260)
 const twin=both&&vw>=width*2+62
 const p=providers[active],left=mode==='left',val=r=>left?r[2]:100-r[2],pick=q=>q.rows.find(r=>r[1]==='5 小时')??q.rows.find(r=>r[1]==='每周')??q.rows[0]
 const visible=providers.filter(q=>enabled.includes(q.id))
 const turn=id=>{setClosing(false);setClosed(false);setActive(id);setMenu(false);setPage('detail')}
 const go=x=>{setClosing(false);setMenu(false);setPage(x);setClosed(false)}
 function measureMenu(){
  const trigger=nav.current?.querySelector('.moreBtn')
  if(!trigger)return setMenu(false)
  // Reserve the anchor gap (12), viewport margin (10), heading and padding (52).
  setListHeight(Math.max(37,Math.floor(trigger.getBoundingClientRect().top-12-10-52)))
 }
 function toggleMenu(open){
  if(open)measureMenu()
  setMenu(open)
 }
 useEffect(()=>{
  if(!menu)return
  const observer=new ResizeObserver(measureMenu)
  if(nav.current)observer.observe(nav.current)
  window.addEventListener('resize',measureMenu)
  return()=>{observer.disconnect();window.removeEventListener('resize',measureMenu)}
 },[menu])
 const dismiss=()=>{if(menu)setMenu(false);else if(page==='detail'&&!twin)go('home');else if(page!=='home'&&page!=='detail')go(twin?'detail':'home');else setClosed(true)}
 useEffect(()=>{const ev=()=>setVw(innerWidth);addEventListener('resize',ev);return()=>removeEventListener('resize',ev)},[])
 useEffect(()=>{
  if(closed)return
  const collapse=()=>{setMenu(false);setClosing(false);setClosed(true)}
  const outside=e=>{
   if(e.target.closest?.('.shell,.platformPopup,.studio,.dock button,.win'))return
   setMenu(false)
   if(motion)setClosing(true)
   else collapse()
  }
  const visibility=()=>{if(document.hidden)collapse()}
  document.addEventListener('pointerdown',outside,true)
  window.addEventListener('blur',collapse)
  document.addEventListener('visibilitychange',visibility)
  return()=>{
   document.removeEventListener('pointerdown',outside,true)
   window.removeEventListener('blur',collapse)
   document.removeEventListener('visibilitychange',visibility)
  }
 },[closed,motion])
 useEffect(()=>{
  if(!closing)return
  const t=setTimeout(()=>{setClosed(true);setClosing(false)},230)
  return()=>clearTimeout(t)
 },[closing])
 useEffect(()=>{
  // Let the popover handle Escape before any page navigation.
  const ev=e=>{if(e.key==='Escape'&&!menu&&!e.defaultPrevented&&!e.repeat)dismiss()}
  addEventListener('keydown',ev,true)
  return()=>removeEventListener('keydown',ev,true)
 })
 useEffect(()=>{document.documentElement.classList.toggle('dark',dark)},[dark])
 useEffect(()=>{const o=new ResizeObserver(([e])=>{const w=e.contentRect.width;setSpace(w)});o.observe(dock.current);return()=>o.disconnect()},[])
 const refresh=()=>{if(busy)return;setBusy(true);setTimeout(()=>{setBusy(false);setFailure(false);setStamp('刚刚')},850)}
 const tabs=<GlassTabs aria-label="额度显示" size="sm" className="mode" value={mode} options={modes} onValueChange={setMode}/>
 const reload=<Tool icon="refresh" name={failure?'重新连接':'刷新额度'} act={refresh} cl={busy?'spin':''}/>
 function overview(){
  return <GlassCard className="shell main" {...glass}>
   <span className="dust" aria-hidden="true"/>
   <header><h1><Mark/>AI 额度</h1>{tabs}<Tool icon={dark?'sun':'moon'} name="切换主题" act={()=>setDark(!dark)}/><Tool icon="gear" name="显示设置" act={()=>go('settings')}/></header>
   <div className="list scroll">
    {visible.map(q=>{
      const r=pick(q),extra=q.rows.find(t=>t!==r&&t[0]===r[0]),stale=failure&&q.id===1
      return <button key={q.id} className={'item '+(stale?'offline ':'')+(twin&&(page==='detail'||page==='home')&&active===q.id?'selected':'')} onClick={()=>turn(q.id)} title={q.name+' · '+(r[0]||q.plan)+' · '+r[1]+' · '+(stale?'上次读数':r[3]+'后重置')}>
       <span className="label"><Logo id={q.id}/><b>{q.name}</b><small>{r[0]||q.plan}</small></span>
       <span className="primary"><span className="period">{r[1]}</span><strong className={r[2]<=20?'low':''}>{stale?'≈ ':''}{percent(val(r))}</strong></span><Icon n="next"/>
       <Rail value={val(r)} low={r[2]<=20} stale={stale}/>
       <span className="meta">{stale?<><Icon n="warn"/>查询超时 · 8 分钟前</>:<><Icon n="clock"/><span className="reset">{r[3]}后重置</span></>}
        {!stale&&extra&&<span className={'secondary '+(extra[2]<=20?'low':'')}>{extra[1]} <b>{val(extra)}%</b></span>}</span>
      </button>
    })}
   </div>
   <footer><Action className="manage" onClick={()=>go('manage')}>我的 AI <span>{visible.length}</span><Icon n="next"/></Action><small>{busy?'刷新中…':failure?'1 项超时':stamp+'更新'}</small>{reload}</footer>
  </GlassCard>
 }
 const tabCount=width>=380?5:width>=316?4:3
 const top=visible.slice(0,tabCount)
 if(!top.includes(p))top[top.length-1]=p
 function detail(){
  const stale=failure&&active===1
  return <GlassCard {...glass} className="shell details">
    <span className="dust" aria-hidden="true"/>
    <div className="detailActions" role="group" aria-label="详情操作"><Action onClick={()=>go('settings')}><Icon n="gear"/>设置</Action><Action onClick={()=>go('about')}><Icon n="info"/>关于</Action><Tool icon="exit" name="退出预览" act={()=>setClosed(true)}/>{reload}</div>
    <div className="scroll data" key={active}>
     <section className="intro"><div><h2>{p.name}</h2><small>{p.plan} · {busy?'刷新中…':stale?'8 分钟前':stamp+'更新'}</small></div>{tabs}</section>
     {stale&&<div className="retry"><Icon n="warn"/>上次读数，查询超时<Action onClick={refresh}>{busy?'重试中':'重试'}</Action></div>}
     {[...new Set(p.rows.map(r=>r[0]))].map(group=><section key={group} className="block">
       {group&&<h3>{group}</h3>}
       {p.rows.map((r,i)=>r[0]===group&&<div className="periodrow" key={i}>
        <span className="heading">{r[1]}额度<strong className={r[2]<=20?'low':''}>{stale?'≈ ':''}{percent(val(r))}</strong></span>
        <Rail value={val(r)} low={r[2]<=20} stale={stale}/>
        <span className="meta"><Icon n="clock"/>{stale?'等待重新连接':r[3]+'后重置'}</span>
       </div>)}
     </section>)}
    </div>
    <nav ref={nav} aria-label="切换平台">{!twin&&<Tool icon="back" name="返回总览" act={()=>go('home')}/>}
    <GlassTabs aria-label="平台" className="platformTabs" size="sm" value={String(active)} onValueChange={v=>turn(Number(v))}
     options={top.map(q=>({value:String(q.id),'aria-label':q.name,label:<span className="provider" title={q.name}>
      <Logo id={q.id}/><span className="tabName" data-name={['Codex','AG','Claude','Copilot','Cursor','Kimi','ZCode','MiniMax'][q.id]}/>
      <Rail value={val(pick(q))} low={pick(q)[2]<=20} stale={failure&&q.id===1}/>
     </span>}))}/>
    {visible.length>tabCount&&<Popover open={menu} onOpenChange={toggleMenu}>
     <PopoverTrigger className="tool moreBtn action" aria-label="更多平台"><ButtonGlass/><Icon n="more"/></PopoverTrigger>
     <PopoverContent side="top" align="end" sideOffset={12} collisionPadding={8} style={{'--list-height':listHeight+'px'}} className={'platformPopup'+(motion?'':' still')}>
      <PopoverTitle>全部平台<span>{left?'剩余':'已用'}</span></PopoverTitle>
      <div className="pop scroll">{visible.map(q=>{
       const quota=pick(q)
       return <Action key={q.id} onClick={()=>turn(q.id)}><Logo id={q.id}/>{q.name}<span>{quota[1]}</span><b>{failure&&q.id===1?'≈ ':''}{val(quota)}%</b></Action>
      })}</div>
     </PopoverContent>
    </Popover>}</nav>
   </GlassCard>
 }
 function other(){
  return <GlassCard {...glass} className="shell other"><span className="dust" aria-hidden="true"/><header><Tool icon="back" name="返回" act={dismiss}/><h1>{{settings:'显示设置',manage:'我的 AI',about:'关于'}[page]}</h1><Action onClick={dismiss}>完成</Action></header>
   <div className="scroll forms">
   {page==='manage'?<><p>选择显示在总览和任务栏的平台</p>{providers.map(q=><Action key={q.id} disabled={visible.length===1&&enabled.includes(q.id)} onClick={()=>{if(enabled.includes(q.id)){const ids=enabled.filter(id=>id!==q.id);setEnabled(ids);if(active===q.id)setActive(ids[0])}else setEnabled([...enabled,q.id])}}><Logo id={q.id}/>{q.name}<span className={'switch '+(enabled.includes(q.id)?'on':'')}/></Action>)}</>:page==='settings'?<>
    <p>弹窗宽度</p><Choices label="弹窗宽度" options={sizes} value={size} change={setSize}/>
    <Action onClick={()=>setDark(!dark)}>深色模式<span className={'switch '+(dark?'on':'')}/></Action>
    <Action onClick={()=>setMotion(!motion)}>流光动效<span className={'switch '+(motion?'on':'')}/></Action>
    <Action onClick={()=>go('manage')}>我的 AI <Icon n="next"/></Action>
    <Action onClick={()=>go('about')}>关于 <Icon n="next"/></Action>
    </>:<div className="about"><Mark/><h2>AI 额度</h2><p>Windows 11 交互原型</p><p>全部为演示数据。此页面不连接账号，不查询网络，关闭后不保存操作。</p></div>}
   </div></GlassCard>
 }
 const showMain=twin||page==='home',showDetail=page==='detail'||(twin&&page==='home')
 const dockCount=space>=visible.length*63-2?visible.length:Math.max(0,Math.floor((space-36)/63))
 return <div className={'stage '+(!motion?'still ':'')+(twin?'paired':'single')} data-surface={surface} style={{'--w':width+'px'}}>
  <ReflectedLight/>
  <div className="studio">
   <div className="wordmark"><Mark/>AI 额度<span>交互原型</span></div>
   <Choices label="面板材质" cl="surface" options={materials.map(m=>m.name)} value={material} change={setMaterial}/>
   <Choices label="宽度" cl="sizes" options={sizes} value={size} change={setSize}/>
   <div className="actions"><Action aria-pressed={failure} onClick={()=>{if(!failure){setEnabled(a=>[...new Set([...a,1])]);turn(1)}setFailure(!failure)}}>{failure?'恢复连接':'模拟超时'}</Action>
    <Action disabled={vw<width*2+62} onClick={()=>{setBoth(!both);go(both?'home':'detail')}}>{twin?'单窗体验':'并排对照'}</Action><Tool icon={dark?'sun':'moon'} name="预览主题" act={()=>setDark(!dark)}/></div>
  </div>
  <main className={closing?'closing':''}>
   {!closed&&<>
   {showMain&&<div className="frame"><div className="caption">总览</div>{overview()}</div>}
   {(showDetail||!['detail','home'].includes(page))&&<div className="frame"><div className="caption">{showDetail?'平台详情':page==='manage'?'平台管理':page==='about'?'关于':'偏好设置'}</div>{showDetail?detail():other()}</div>}
   </>}
  </main>
  <div className="help">{closed?'点击任务栏图标重新打开':twin?'点击平台查看详情，默认显示五小时额度，其次显示周额度':'点任务栏图标查看对应平台，按 Esc 返回'}<span>示例数据</span></div>
  <div className="taskbar">
   <div className="weather"><svg viewBox="0 0 32 32" width="30"><circle cx="20" cy="11" r="8" fill="#ffb935"/><path d="M7 26a6 6 0 1 1 1-12 8 8 0 0 1 15 2 5 5 0 1 1 1 10Z" fill="#70b5fb"/></svg><div>19°C<small>多云</small></div></div>
   <div className="dock" ref={dock}>{visible.slice(0,dockCount).map(q=><Action className={q===p&&!closed&&showDetail?'hot':''} key={q.id} onClick={()=>turn(q.id)} title={q.name+' · '+pick(q)[1]+' · '+(left?'剩余':'已用')}>
    <Logo id={q.id}/><b className={failure&&q.id===1?'faded':pick(q)[2]<=20?'low':''}>{failure&&q.id===1?'≈':null}{val(pick(q))}%</b>
   </Action>)}{dockCount<visible.length&&<Action className="extra" title="打开 AI 额度总览" aria-label={'另有 '+(visible.length-dockCount)+' 个平台，打开 AI 额度总览'} onClick={()=>go('home')}>+{visible.length-dockCount}</Action>}</div>
   <Action className="win" onClick={()=>go(twin?'detail':'home')} title="额度总览" aria-label="额度总览"><i/><i/><i/><i/></Action>
   <div className="tray"><span>{left?'剩余':'已用'}</span><span>14:36<small>12/12</small></span></div>
  </div>
 </div>
}
createRoot(document.getElementById('root')).render(<App/>)
