import {useState,useEffect,useRef,useLayoutEffect} from 'react'
import {createRoot} from 'react-dom/client'
import {GlassCard} from './vendor/glass-card'
import {GlassTabs} from './vendor/glass-tabs'
import {GlassLayer} from './vendor/glass-layer'
import {Popover,PopoverTrigger,PopoverContent,PopoverTitle} from '@ui-sdk/react/popover'

import {languages,t,useLanguagePreference} from './locale'
import {panelHeight} from './panel-height'
import {host,send,regions,shortNames,connected,money,primary,stamp,amount,percent,timing,defaults,payload} from './live'

const grokLogin=p=>p.id===6&&p.note==='需登录 Grok CLI'&&!p.pending
const accounts=p=>[p,p.alternate,...(p.extraAccounts||[])].filter(Boolean)
function deviceStatus(p){
 if(p.switchable)return ''
 const count=accounts(p).filter(a=>a.note!=='重复登录').length
 const a=shown(p)
 if(p.id===2&&!p.unavailable&&!connected(a)){
  const label=a.note==='未订阅'||a.plan==='Free'?'未订阅':a.plan||a.note||'套餐未知'
  return [count>1?count+' 个账号':'',label,a.account].filter(Boolean).map(t).join(' · ')
 }
 if(!connected(a)&&a.plan&&!p.unavailable)return [a.plan,a.account].filter(Boolean).map(t).join(' · ')
 const state=a.account||(connected(p)?(p.name===a.via?'':a.via):p.note||p.via)
 return [count>1?count+' 个账号':'',p.unavailable?'固定账号不可用':a.plan,p.unavailable?'':state].filter(Boolean).map(t).join(' · ')
}
function shown(p){
 const all=accounts(p).filter(a=>a.note!=='重复登录')
 const selected=all.find(a=>p.displayEntry&&a.entry===p.displayEntry&&connected(a))
 if(!selected||selected===p)return {...p,extraAccounts:p.extraAccounts?.filter(a=>a.note!=='重复登录')}
 return {...selected,id:p.id,name:p.name,pending:p.pending,alternate:null,extraAccounts:all.filter(a=>a!==selected)}
}
const paths={
 account:'M16 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0ZM4.5 21a7.5 7.5 0 0 1 15 0',
 update:'M12 4v11m-4-4 4 4 4-4M5 16v3a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-3',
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
const modes=[{value:'left',label:'剩余'},{value:'used',label:'已用'}]
const Logo=({id})=><img className={'logo '+([3,4,6].includes(id)?'mono':'')} src={logos[id]} alt=""/>
const Mark=()=> <img className="appIcon" alt="" src={logos[11]}/>
const buttonOptics={borderAlpha:.18,outlineAlpha:0,shadow:.08,light:.18,dispersion:0}
function ButtonGlass({clip}){
 const lens=<GlassLayer material="tinted" trigger="button" pull={false} optics={buttonOptics}/>
 return <span className="pressGlass" data-glass-host={clip?undefined:''} aria-hidden="true">
  {clip?<span data-glass-host="">{lens}</span>:lens}
 </span>
}
function Action({children,className='',clipGlass=false,...props}){
 return <button className={'action '+className} {...props}>{!props.disabled&&<ButtonGlass clip={clipGlass}/>}{children}</button>
}
const Choices=({label,options,value,change,cl=''})=><GlassTabs aria-label={t(label)} size="sm" className={'controls '+cl} value={String(value)} onValueChange={v=>change(Number(v))} options={options.map((label,i)=>({value:String(i),label:t(label)}))}/>
const Tool=({icon,name,act,cl='',action,...props})=><Action data-act={action} className={'tool '+cl} {...props} aria-label={t(name)} title={t(name)} onClick={act}><Icon n={icon}/></Action>

const glass={tint:.35,blur:19,optics:{saturation:1.13,dark:{tintColor:'#101b34',tint:.54}}}
const widthValues=[0,410,336,260]
const nowSeconds=()=>Math.floor(Date.now()/1000)
function Rail({r,used,now}){
 const value=amount(r,used,now)
 return value===null?null:<span className={'rail'+(r.left<=20?' low':'')} aria-hidden="true"><i style={{'--p':value/100}}/></span>
}
function Value({r,used,now}){
 const value=amount(r,used,now)
 return <strong className={'value'+(value!=null&&r.left<=20?' low':'')}>{value==null?'—':<>{percent(value)}<em>%</em></>}</strong>
}
function Balances({p}){
 if(p.starting&&p.pending)return <small>{t('读取中…')}</small>
 if(p.credits)return <span className="balances"><strong className="balance">{p.credits} {t('积分')}</strong></span>
 return <span className="balances">{p.balances.map(b=><strong className="balance amount" key={b.currency} title={money(b)} style={{'--digits':money(b).length}}>{money(b)}</strong>)}</span>
}
const previous=p=>p.updatedAt?'上次 '+stamp(p.updatedAt):'上次'
function ReadingState({p}){
 return <span className="readingState"><Icon n="warn"/>{t(p.unavailable?'固定账号不可用':previous(p))}</span>
}
function Summary({p,used,now,view}){
 if(p.unavailable)return <button className="summary item monetary unavailable" data-act={'windows:'+p.id} onClick={view}>
  <span className="label"><Logo id={p.id}/><b>{t(p.name)}</b></span><span>—</span><Icon n="next"/>
  <ReadingState p={p}/>
 </button>
 const r=primary(p)
 const extra=r&&p.rows.find(b=>b.group===r.group&&b.period!==r.period)
 const secondary=extra&&amount(extra,used,now)
 const subtitle=r?(r.group!==p.name?r.group:''):p.starting||p.credits?'':'余额'
 return <button className={'summary item'+(!r?' monetary':'')} data-act={'windows:'+p.id} onClick={view} title={t(p.name)+' · '+t(r?'全部额度':p.credits?'积分':'余额')}>
  <span className="label"><Logo id={p.id}/><b>{t(p.name)}</b><small title={[p.plan,p.account].filter(Boolean).map(t).join(' · ')||undefined}>{[p.plan||subtitle,p.account].filter(Boolean).map(t).join(' · ')}</small></span>
  {r?<span className="primary"><span className="period" data-period={r.period}>{t(r.period)}</span><Value {...{r,used,now}}/></span>:<Balances p={p}/>}<Icon n="next"/>
  {r&&<>
   <Rail {...{r,used,now}}/>
   <span className="meta">{p.plan&&<span className="compactPlan">{p.plan}</span>}<Icon n="clock"/><span className="reset">{t(timing(r.reset,now))}</span>
    {extra&&<span className={'secondary'+(extra.left<=20?' low':'')}>{t(extra.period)} <b>{secondary==null?'—':percent(secondary)+'%'}</b></span>}
   </span>
  </>}
  {p.stale&&<ReadingState p={p}/>}
 </button>
}
// The main view still needs the bottom row's geometry for sizing and the
// portal anchor. Only its visible counterpart should expose controls.
const layoutOnly={inert:true,'aria-hidden':true}
function PlatformNav({p,visible,used,now,motion,turn,back,menu,setMenu,docked=false,placeholder=false}){
 const [width,setWidth]=useState(innerWidth)
 const [listHeight,setListHeight]=useState(335)
 const [menuGap,setMenuGap]=useState(33)
 const nav=useRef(null)
 const tabCount=width>=380?5:width>=316?4:3
 const top=visible.slice(0,tabCount)
 if(!top.includes(p))top.splice(Math.max(0,top.length-1),1,p)
 function measureMenu(){
  const trigger=nav.current?.querySelector('.moreBtn')
  if(!trigger)return setMenu(false)
  const shell=trigger.closest('.quota-shell')
  const top=Math.max(0,shell.getBoundingClientRect().top)
  const boundary=nav.current.getBoundingClientRect().top
  // Native controls own the last 82px. Leave the list, including its
  // final clickable row, entirely above the separate bottom surface.
  setMenuGap(Math.ceil(trigger.getBoundingClientRect().top-boundary)+7)
  const space=boundary-top-7-12-52
  setListHeight(Math.max(25,Math.min(335,Math.floor(space))))
 }
 useLayoutEffect(()=>{
  const resize=()=>{setWidth(innerWidth);if(menu)measureMenu()}
  window.addEventListener('resize',resize)
  const observer=new ResizeObserver(measureMenu)
  if(menu){
   measureMenu()
   observer.observe(nav.current.closest('.quota-shell'))
   observer.observe(nav.current)
  }
  return()=>{observer.disconnect();window.removeEventListener('resize',resize)}
 },[menu,tabCount,visible.length])
 function changeMenu(value,{reason}){
  if(value)measureMenu()
  setMenu(value)
  if(placeholder&&!value&&reason==='escape-key')send('focusMore')
 }
 return <nav ref={nav} {...(placeholder&&layoutOnly)} aria-label={t('切换平台')}>
  <Tool icon="back" name="返回总览" action="home" act={back}/>
  <GlassTabs staticHighlight aria-label={t('平台')} className="platformTabs" size="sm" value={String(p.id)} onValueChange={v=>turn(Number(v))}
   options={top.map(q=>({value:String(q.id),'aria-label':t(q.name),label:<span className="provider" title={t(q.name)}>
    <Logo id={q.id}/><span className="tabName" data-name={shortNames[q.id]}/>
    {!q.unavailable&&primary(q)?<Rail r={primary(q)} {...{used,now}}/>:<span className="balanceSpacer"/>}
   </span>}))}/>
  {visible.length>tabCount&&(docked?<Tool icon="more" cl="moreBtn" name="更多平台" action="more" aria-haspopup="dialog" aria-expanded={!!menu} act={()=>send(menu?'closeMore':'more')}/>:<Popover open={menu} onOpenChange={changeMenu}>
   <PopoverTrigger className="tool moreBtn action" aria-label={t('更多平台')}><ButtonGlass/><Icon n="more"/></PopoverTrigger>
   <PopoverContent container={document.body} initialFocus=".pop button" finalFocus={placeholder?'none':'trigger'}
    side="top" align="end" sideOffset={menuGap} collisionPadding={8} style={{'--list-height':listHeight+'px'}} className={'platformPopup'+(motion?'':' still')}>
    <PopoverTitle>{t('全部平台')}<span>{t(used?'已用':'剩余')}</span></PopoverTitle>
    <div className="pop scroll">{visible.map(q=>{
     const quota=!q.unavailable&&primary(q),value=quota&&amount(quota,used,now)
     return <Action key={q.id} onClick={()=>{turn(q.id);if(placeholder)send('focusMore')}} title={q.stale?t(previous(q)):undefined}><Logo id={q.id}/>{t(q.name)}
      {q.stale&&!q.unavailable&&<em className="oldReading" aria-label={t(previous(q))}>≈</em>}
      {q.unavailable?<span>—</span>:quota?<><span>{t(quota.period)}</span><b>{value==null?'—':percent(value)+'%'}</b></>:<Balances p={q}/>}
     </Action>
    })}</div>
   </PopoverContent>
  </Popover>)}
 </nav>
}
function AccountLine({p,includePlan=false}){
 if(!p.account)return includePlan&&p.plan?<div className="accountLine"><span>{t('套餐')}</span><small>{p.plan}</small></div>:null
 return <div className="accountLine"><span>{t(p.account)}</span><small>{p.plan}</small></div>
}
function OtherAccounts({p}){
 return p.otherAccounts?.map((name,i)=><div key={i} className="accountLine inactive"><span>{t(name)}</span><small>{t('未激活')}</small></div>)
}
function Profiles({p,used,now,busy}){
 const [removing,confirm]=useState(null)
 const list=[...accounts(p),...(p.removalEntries||[]).map(entry=>({entry,removable:true,rows:[],note:'已暂停查询'}))]
 const choose=entry=>send('display:'+p.id+':'+entry)
 return <>
  {p.pinned&&<div className="line"><small>{t(p.unavailable?'固定账号不可用':'首页和任务栏')}</small><Action data-act="follow" onClick={()=>choose('auto')}>{t('跟随当前')}</Action></div>}
  {list.map((a,i)=>{
   const active=p.displayEntry?a.entry===p.displayEntry:i===0
   const r=primary(a),left=r&&amount(r,used,now)
   const quota=r?t(r.period)+' '+t(used?'已用':'剩余')+' '+(left==null?'—':percent(left)+'%'):a.credits?a.credits+' '+t('积分'):a.balances?.map(money).join(' / ')
   const plan=a.id===2&&a.note==='未订阅'?'':a.plan
   if(!a.account&&!plan&&!quota&&!a.removable&&(list.length===1||p.removalEntries?.length))return null
   return <section className="profile" key={a.entry||i}>
    <div className="profileName"><b>{t(a.account||(list.length>1?'账号 '+(i+1):a.via))}</b>
     {active&&!p.unavailable&&connected(a)&&<small className="displaying"><Icon n="check"/>{t(p.pinned&&!p.unavailable?'已固定':'展示中')}</small>}</div>
    <div className="profileMeta"><small>{[plan,quota,a.stale?'上次 '+stamp(a.updatedAt):a.note].filter(Boolean).map(t).join(' · ')}</small></div>
    {removing&&removing===a.entry?<div className="line removal">
     <span>{t('停止跟踪，保留官方登录？')}</span>
     <Action data-act="cancelDetach" onClick={()=>confirm(null)}>{t('取消')}</Action>
     <Action disabled={busy} data-act="confirmDetach" onClick={()=>{confirm(null);send('detach:'+p.id+':'+a.entry)}}>{t('确认移除')}</Action>
    </div>:<div className="profileTools">
     {!p.removalEntries&&a.selectable&&list.filter(connected).length>1&&!(active&&p.pinned&&!p.unavailable)&&<Action data-act={'display:'+i} onClick={()=>choose(a.entry)}>{t('固定展示')}</Action>}
     {a.removable&&<Action disabled={busy} data-act={'remove:'+i} onClick={()=>confirm(a.entry)}>{t('移除')}</Action>}
    </div>}
   </section>
  })}
  <OtherAccounts p={p}/>
 </>
}
function Connect({p,rescan,used,now,busy,add,loginBlocked,limited,join}){
 const routes=regions[p.id]
 const state=!connected(p)&&['未登录','未订阅','套餐未知','登录已过期','无查询权限','未安装','未连接','暂无额度数据','未获取到额度','未提供额度','未提供余额','已登录','仅历史账号','未安装额度查询组件','不限量'].includes(p.note)?p.note:''
 return <div className="connection">
  <div className="line"><b>{t(p.via)}</b><small>{t(connected(p)?'已连接':p.authenticated?'已登录':state||(p.detected?'已安装':'未检测到'))}</small></div>
  <Profiles {...{p,used,now,busy}}/>
  {(!state||p.authenticated)&&p.note&&!p.account&&(!p.plan||p.id===2&&p.note==='未订阅')&&!connected(p)&&accounts(p).length===1&&<p>{t(p.note)}</p>}
  {!routes&&p.detected&&<Action data-act="addHere" disabled={loginBlocked} onClick={add}>{t(grokLogin(p)?'登录 Grok':p.independent||p.id===0?'添加账号':'登录指引 ↗')}</Action>}
  {p.regions?.map(r=><p key={r.label}>{[r.label,r.plan!==p.plan&&r.plan,r.connected?'已连接':r.note||'未连接'].filter(Boolean).map(t).join(' · ')}</p>)}
  {routes?<><div className="portals">
   {routes.map(([id,label])=><Action key={id} data-act={'region:'+id} onClick={()=>send('region:'+id)}>{t(label)} ↗</Action>)}
   <Action className="accent" data-act={'authorize:'+p.id} onClick={()=>limited&&!p.hasLocal&&!connected(p)?join():send('authorize:'+p.id)}>{t(limited&&!p.hasLocal&&!connected(p)?'添加账号':'本机授权')}</Action>
  </div></>:
  p.action&&(!p.detected||p.note?.includes('未安装')||p.note==='未连接')&&<Action className="accent" data-act={'link:'+p.id} onClick={()=>send('link:'+p.id)}>{t('官方安装指引 ↗')}</Action>}
  {[2,6].includes(p.id)&&!connected(p)&&<Action data-act="usagePage" onClick={()=>send('usagePage:'+p.id)}>{t('官方用量 ↗')}</Action>}
  {rescan}
 </div>
}
function QuotaGroups({p,used,now}){
 const groups=[...new Set(p.rows.map(r=>r.group))]
 if(p.id===0&&groups.includes('Codex'))groups.unshift(...groups.splice(groups.indexOf('Codex'),1))
 return groups.map(group=><section key={group} className="block group">
  {group&&(groups.length>1||group!==p.name&&group!==p.plan)&&<h3>{t(group)}</h3>}
  {p.rows.filter(r=>r.group===group).map((r,i)=><div className="periodrow" key={r.key||i}>
   <span className="heading">{t(r.period+'额度')}<Value {...{r,used,now}}/></span>
   <Rail {...{r,used,now}}/>
   <span className="meta"><Icon n="clock"/>{t(timing(r.reset,now))}</span>
  </div>)}
 </section>)
}
function Alternate({p,used,now,title='默认目录'}){
 return <section className="alternate"><h3>{t(p.id>=7?p.account||title:title)}</h3>{!(p.id>=7)&&<AccountLine p={p.id===2&&p.note==='未订阅'?{...p,plan:''}:p} includePlan/>}
  {p.stale&&<ReadingState p={p}/>}
  {p.credits&&<div className="line funds"><span>{t('剩余积分')}</span><strong className="balance">{p.credits}</strong></div>}
  {p.balances?.map(b=><div className="line funds" key={b.currency}><span>{t('余额')}</span><strong className="balance">{money(b)}</strong></div>)}
  {p.note&&<p className="note">{t(p.note)}</p>}
  <QuotaGroups {...{p,used,now}}/><OtherAccounts p={p}/>
 </section>
}
function Details({p,visible,used,now,toolbar,reload,status,go,turn,menu,setMenu,motion,positions,placeholder}){
 const multiple=visible.length>1
 const scroller=useRef(null)
 useLayoutEffect(()=>{
  scroller.current.scrollTop=positions.current.get(p.id)||0
 },[p.id])
 return <>
  {toolbar}
  <div className="scroll content" key={p.id} ref={scroller} onScroll={e=>positions.current.set(p.id,e.currentTarget.scrollTop)}>
   <div className="natural data">
    <section className="intro"><div><h2>{t(p.name)}</h2><small>{[!p.account&&p.plan,status].filter(Boolean).map(t).join(' · ')}</small></div><div className="detailTools"><Tool icon="account" name="管理账号" action="accounts" act={()=>go('info')}/>{reload}</div></section>
    <AccountLine p={p}/>
    {p.note&&<p className="note">{t(p.note)}</p>}
    {p.credits&&<div className="line funds"><span>{t('剩余积分')}</span><strong className="balance">{p.credits}</strong></div>}
    {p.balances.map(b=><div className="line funds" key={b.currency}><span>{t('余额')}</span><strong className="balance">{money(b)}</strong></div>)}
    <QuotaGroups {...{p,used,now}}/><OtherAccounts p={p}/>
    {p.alternate&&<Alternate p={p.alternate} used={used} now={now}/>}
    {p.extraAccounts?.map((q,i)=><Alternate key={i} title={'账号 '+(i+2)} p={q} used={used} now={now}/>)}
   </div>
  </div>
  {multiple?<PlatformNav {...{p,visible,used,now,motion,turn,menu,setMenu,placeholder}} back={()=>go('home')}/>:<footer {...(placeholder&&layoutOnly)}><Action data-act="home" onClick={()=>go('home')}><Icon n="back"/>{t('返回总览')}</Action></footer>}
 </>
}

function Switch({on}){return <span aria-hidden="true" className={'switch'+(on?' on':'')}/>}
function Transparency({value,enabled,save}){
 const input=useRef(null)
 const [draft,preview]=useState(null)
 const level=draft??value
 useLayoutEffect(()=>{
  if(draft===null)return
  const surface=input.current.closest('.native')
  surface.style.setProperty('--preview',draft/100)
  return()=>surface.style.removeProperty('--preview')
 },[draft])
 // Native change commits once at the end of a drag. React onChange fires on every input.
 useLayoutEffect(()=>{
  const el=input.current
  const commit=()=>{preview(null);save('transparency',el.valueAsNumber)}
  el.addEventListener('change',commit)
  return()=>el.removeEventListener('change',commit)
 },[save])
 return <label className="transparency" style={{'--fill':level+'%'}}>
  <span>{t('透明度')}</span>
  <input ref={input} type="range" min="0" max="100" step="1" disabled={!enabled}
   aria-label={t('透明度')} aria-valuetext={level+'%'} value={level}
   onInput={e=>preview(e.currentTarget.valueAsNumber)} onPointerUp={e=>{if(e.currentTarget.valueAsNumber===value)preview(null)}} onPointerCancel={()=>preview(null)} onBlur={()=>preview(null)}/>
  <span aria-hidden="true">{enabled?level+'%':t('已关闭')}</span>
 </label>
}
// The native bottom surface needs only labels and primary progress.
// All state changes and the overflow menu stay in the main document.
function Dock(){
 const [model,setModel]=useState(null)
 useLayoutEffect(()=>{
  const receive=e=>{
   if(e.data==='focusMore')document.querySelector('.moreBtn')?.focus({preventScroll:true})
   else setModel(JSON.parse(e.data))
  }
  const keys=e=>{if(e.key==='Escape'&&!e.repeat)send('escape')}
  host.addEventListener('message',receive)
  window.addEventListener('keydown',keys)
  send('ready')
  return()=>{host.removeEventListener('message',receive);window.removeEventListener('keydown',keys)}
 },[])
 useLanguagePreference(model?.locale||'zh-Hans')
 useLayoutEffect(()=>{
  document.documentElement.classList.toggle('dark',!!model?.dark)
  document.documentElement.lang=model?.locale||'zh-Hans'
 },[model?.dark,model?.locale])
 if(!model)return null
 const {active,page,motion,used,now,visible,status,total,refreshStatus,busy,tint}=model
 const p=visible.find(q=>q.id===active)
 return <div className={'stage native dockSurface'+(motion?'':' still')} data-surface="轻透" style={{'--transparency':tint}}>
  <div className="frame"><div className={'quota-shell shell '+(page==='home'?'main':'details')}>
   {page==='home'?<footer><Action data-act="all" className="manage" onClick={()=>send('all')}>{t('我的 AI')} <span>{visible.length}/{total}</span><Icon n="next"/></Action><small>{t(status)}</small><Tool icon="refresh" action="refresh" name={refreshStatus||'刷新额度'} cl={busy?'spin':''} disabled={!!refreshStatus} act={()=>send('refresh')}/></footer>:
    p&&visible.length>1?<PlatformNav docked menu={model.menu} {...{p,visible,used,now,motion}} back={()=>send('home')} turn={id=>send(String(id))}/>:
    <footer><Action data-act="home" onClick={()=>send('home')}><Icon n="back"/>{t('返回总览')}</Action></footer>}
  </div></div>
 </div>
}
function MemberView({member}){
 const [code,setCode]=useState('')
 const [clock,setClock]=useState(nowSeconds)
 useEffect(()=>{
  if(member.full||!member.deadline)return
  const timer=setInterval(()=>setClock(nowSeconds()),1000)
  return()=>clearInterval(timer)
 },[member.deadline,member.full])
 const left=Math.max(0,(member.deadline||0)-clock)
 const remaining=[Math.floor(left/3600),Math.floor(left/60)%60,left%60].map(n=>String(n).padStart(2,'0')).join(':')
 return <section className="membership">
  <div className="pass">
   <div className="passHead"><Mark/>Qrow <b>{t(member.official?'永久会员':tier(member))}</b></div>
   {member.official&&!member.full&&<div className="offer"><strong>¥{left?6:10}</strong> {t('一次买断')}
    {!!left&&<small>{remaining}</small>}</div>}
   <div>{t(member.official?'多平台 · 多账号':'同时显示 1 个 AI')}</div>
   {member.official&&<small>{member.full?t('已激活')+' · '+t(tier(member)):t(left?'首装 48 小时内 ¥6，之后 ¥10':'一台电脑 · 永久使用')}</small>}
  </div>
  {member.official&&!member.full&&<>
   <div className="benefits">{t('免费版')}<small>{t('同时显示 1 个 AI')}</small></div>
   <div className="line"><b>{t('机器码')}</b><Action data-act="copyMachine" disabled={!member.device} onClick={()=>send('copyMachine')}>{t('复制')}</Action></div>
   <code dir="ltr">{member.device||t('无法读取机器码')}</code>
   <label>{t('激活码')}<input data-act="license" value={code} autoComplete="off" spellCheck={false} maxLength={128}
    onChange={e=>setCode(e.target.value)} onKeyDown={e=>{if(e.key==='Enter')e.currentTarget.closest('section').querySelector('[data-act=activate]').click()}}/></label>
   <Action className="accent" data-act="activate" disabled={!member.device||!code.trim()} onClick={()=>send('activate:'+code.trim())}>{t('激活')}</Action>
   <small>{t('一机一码。激活后不支持无理由退款，法定权利不受影响。')}</small>
  </>}
  {member.message&&<small role="status">{t(member.message)}</small>}
 </section>
}
const tier=m=>m.full?(m.gift?'老用户永久免费':'永久会员'):m.official?'免费版':'自编译版'
function App(){
 const [data,setData]=useState(defaults)
 const [route,setPage]=useState('home')
 const page=data.update?.required?'update':route
 const member=data.member
 const limited=member&&!member.full
 const join=()=>go('membership')
 const [error,setError]=useState('')
 const trail=useRef([])
 const positions=useRef(new Map())
 const [login,setLogin]=useState('')
 const [waiting,setWaiting]=useState(false)
 const [loginId,setLoginId]=useState(null)
 const update=data.update||{}
 const showUpdate=()=>go('update')
 const [active,setActive]=useState(0)
 const [menu,setMenu]=useState(false)
 const [open,setOpen]=useState(true)
 const [now,setNow]=useState(nowSeconds)
 const [cooldown,setCooldown]=useState('')
 const cooldownTimer=useRef(null)
 const [sizing]=useState(panelHeight)
 const {items,busy,time,used,dark,interval,strip,width,motion,hidden}=data
 const language=data.language||'auto'
 const locale=useLanguagePreference(language,data.systemLanguage)
 useLayoutEffect(()=>{document.documentElement.lang=locale;document.title='Qrow · '+t('AI 额度')},[locale])
 const overview=items.map(shown)
 const visible=overview.filter(q=>(q.unavailable||connected(q)||q.starting&&q.pending)&&!hidden.includes(q.id)).slice(0,limited?1:undefined)
 useLayoutEffect(()=>{if(visible.length<2)setMenu(false)},[visible.length])
 const p=(page==='detail'?overview:items).find(q=>q.id===active)
 const canView=!!p&&!p.unavailable&&visible.some(q=>q.id===active)
 function navigate(value){
  setError('');setMenu(false);setPage(value)
 }
 function go(value){
  if(value==='home'||value==='detail')trail.current=[]
  else if(page!==value)trail.current.push({page,active})
  navigate(value)
 }
 function back(){
  if(update.required)return send('hide')
  if(page==='home')return send('hide')
  const previous=trail.current.pop()
  if(previous)setActive(previous.active)
  navigate(previous?.page||'home')
 }
 const requiresLogin=q=>grokLogin(q)||q.independent||q.id===0
 function add(q){
  if(!requiresLogin(q)&&!regions[q.id])return send('guide:'+q.id)
  if(limited)return join()
  if(waiting&&requiresLogin(q))return
  if(requiresLogin(q)){setActive(q.id);go('confirmLogin')}
  else send('authorize:'+q.id)
 }
 const turn=id=>{setActive(id);go('detail')}
 const waitingForGoogle=!busy&&items.some(q=>q.id===1&&q.pending)&&!hidden.includes(1)
 const failed=data.failed||visible.some(q=>q.stale||q.unavailable)
 const refreshStatus=busy?'正在刷新…':cooldown
 const status=refreshStatus||(waitingForGoogle?'AG 刷新中':failed?'部分读取失败':time?(visible.some(connected)?stamp(time)+' 更新':'未读到额度'):'暂未更新')
 const detailStatus=p?.stale?previous(p):cooldown||(p?.updatedAt?stamp(p.updatedAt)+(p.pending?' · 刷新中':' 更新'):status)
 function pref(key,value){
  setData(old=>({...old,[key]:value}))
  send(key+':'+Number(value))
 }
 function toggle(id){
  if(limited){if(hidden.includes(id))send('visible:'+id+':1');return}
  const show=hidden.includes(id)
  setData(old=>({...old,hidden:show?old.hidden.filter(v=>v!==id):[...old.hidden,id]}))
  send('visible:'+id+':'+Number(show))
 }
 const refresh=()=>{if(!refreshStatus)send('refresh')}
 const dockAction=useRef(null)
 dockAction.current=action=>{
  if(!open)return
  if(action==='escape'){if(menu)setMenu(false);else back();return}
  if(page==='home'){
   if(action==='all')go('all')
   if(action==='refresh')refresh()
  }else if(page==='detail'){
   if(action==='home')go('home')
   else if(action==='closeMore')setMenu(false)
   else if(action==='more'&&!menu)document.querySelector('nav .moreBtn')?.click()
   else if(visible.some(q=>String(q.id)===action))turn(Number(action))
  }
 }
 const dockModel=data.dockReady&&open&&(page==='home'||page==='detail'&&canView)?JSON.stringify({
  locale,dark,active,page,menu,motion,used,now,status,total:items.length,refreshStatus,busy,
  tint:data.glassEnabled?data.transparency/100:0,
  visible:visible.map(q=>{
   const r=!q.unavailable&&primary(q)
   return {id:q.id,name:q.name,rows:r?[{left:r.left,reset:r.reset,pending:r.pending}]:[]}
  })
 }):''
 useLayoutEffect(()=>{if(data.dockReady)send('dock:'+dockModel)},[dockModel,data.dockReady])
 useLayoutEffect(()=>{
  function receive(m){
   if(m.kind==='dockAction')dockAction.current(m.action)
   else if(m.kind==='heightAck')sizing.ack(m.id)
   else if(m.kind==='open'){
    positions.current.clear()
    setNow(nowSeconds())
    if(m.settings){trail.current=[];navigate('settings')}
    else if(Number.isInteger(m.id)&&m.id>=0)turn(m.id)
    else go('home')
    setOpen(true)
   }else if(m.kind==='hide'){
    setMenu(false);setOpen(false)
   }else if(m.kind==='accountError'){setError(m.message)
   }else if(m.kind==='login'){
    setLoginId(Number.isInteger(m.id)?m.id:null)
    setLogin(m.message)
    setWaiting(!!m.waiting)
   }else if(m.kind==='update'||m.kind==='showUpdate'){
    setData(old=>({...old,update:m.update}))
    if(m.kind==='showUpdate'){trail.current=[];navigate('update');setOpen(true)}
   }else if(m.kind==='busy'){
    clearTimeout(cooldownTimer.current);setCooldown('')
    setData(old=>({...old,busy:true}))
   }else if(m.kind==='cooldown'){
    clearTimeout(cooldownTimer.current)
    const until=Date.now()+m.seconds*1000
    const tick=()=>{
     const remaining=Math.ceil((until-Date.now())/1000)
     setCooldown(remaining>0?remaining+' 秒后可刷新':'')
     if(remaining>0)cooldownTimer.current=setTimeout(tick,1000)
    }
    tick()
   }else if(Array.isArray(m.items)){
    if(m.busy){clearTimeout(cooldownTimer.current);setCooldown('')}
    setData(payload(m));setNow(nowSeconds())
   }
  }
  window.receive=receive
  host?.addEventListener('message',e=>receive(e.data))
  send('ready')
  return()=>clearTimeout(cooldownTimer.current)
 },[])
 useEffect(()=>{
  if(!open)return
  const timer=setInterval(()=>setNow(nowSeconds()),15000)
  return()=>clearInterval(timer)
 },[open])
 useLayoutEffect(()=>{document.documentElement.classList.toggle('dark',dark)},[dark])
 useLayoutEffect(()=>{
  if(page==='detail'&&!canView)navigate(p?'info':'home')
  if(!p&&page==='info')navigate('all')
 },[page,p,canView])
 useEffect(()=>{
  const key=e=>{if(e.key==='Escape'&&!e.defaultPrevented&&!e.repeat&&!menu)back()}
  window.addEventListener('keydown',key,true)
  return()=>window.removeEventListener('keydown',key,true)
 })
 useLayoutEffect(()=>{
  if(!open)return
  const shell=document.querySelector('.quota-shell')
  const natural=shell.querySelector('.natural')
  const measure=()=>{
   if(!shell.isConnected)return
   // Measure unbounded content, never a scroller already shrunk to host height.
   const max=innerWidth>=380?459:427
   const content=natural.offsetHeight
   let h=page==='home'?Math.min(max,content):content
   for(const el of shell.querySelectorAll(':scope > :is(header,footer,nav,.detailActions)'))h+=el.offsetHeight
   h=Math.max(145,Math.min(670,Math.ceil(h)+2))
   sizing.fit(shell,h,data.surfaceLimit,motion)
  }
  measure()
  const observer=new ResizeObserver(measure)
  observer.observe(natural)
  window.addEventListener('resize',measure)
  return()=>{observer.disconnect();window.removeEventListener('resize',measure)}
 },[open,page,active,data])
 useLayoutEffect(()=>()=>sizing.reset(),[open,sizing])
 const tabs=<GlassTabs aria-label={t('显示额度')} className="mode" size="sm" value={used?'used':'left'} options={modes.map(m=>({...m,label:t(m.label)}))} onValueChange={v=>pref('used',v==='used')}/>
 const reload=<Tool icon="refresh" action="refresh" name={refreshStatus||'刷新额度'} cl={busy?'spin':''} disabled={!!refreshStatus} act={refresh}/>
 const rescan=<Action data-act="refresh" disabled={!!refreshStatus} onClick={refresh}><span role="status">{t(refreshStatus||'重新检测')}</span></Action>
 const loginPlatform=items.find(q=>q.id===loginId)
 const loginStatus=login&&<div className="line loginStatus"><span role="status">{[loginPlatform?.name,login].filter(Boolean).map(t).join(' · ')}</span>{waiting&&loginPlatform&&<Action data-act="cancelLogin" onClick={()=>send('cancelLogin:'+loginId)}>{t('取消登录')}</Action>}</div>
 const empty=<div className="empty">{t(busy||waitingForGoogle?'正在读取本机额度…':'暂无可显示的额度')}<small>{t(busy||waitingForGoogle?'':'我的 AI · 连接状态')}</small></div>
 const title={membership:'会员',all:'我的 AI',settings:'显示设置',about:'关于',info:p?.name,update:update.required?'需要更新':'版本更新',add:'添加账号',confirmLogin:p?.id===6?'登录 Grok':t('添加账号')+' · '+t(p?.name)}
 const toolbar=<header><h1><Mark/>Qrow</h1>{update.tag&&<Tool action="update" icon="update" name={'更新至 '+update.tag} cl="newRelease" act={showUpdate}/>}{tabs}<Tool action="theme" icon={dark?'sun':'moon'} name="切换主题" act={()=>pref('dark',!dark)}/><Tool action="settings" icon="gear" name="显示设置" act={()=>go('settings')}/></header>
 function home(){
  return <>
   {toolbar}
   <div key="home" className="scroll content"><div className="natural list">{visible.length?
    visible.map(q=><Summary key={q.id} p={q} {...{now,used}} view={()=>turn(q.id)}/>):empty}
   </div></div>
   <footer {...(data.dockReady&&layoutOnly)}><Action data-act="all" className="manage" onClick={()=>go('all')}>{t('我的 AI')} <span>{visible.length}/{items.length}</span><Icon n="next"/></Action><small>{t(status)}</small>{reload}</footer>
  </>
 }
 function other(){
  return <>
   <header>{!update.required&&<Tool action="back" icon="back" name="返回" act={back}/>}<h1>{t(title[page])}</h1>{!update.required&&<Action data-act="home" onClick={()=>go('home')}>{t('完成')}</Action>}</header>
   <div key={page} className="scroll content"><div className="natural forms">
    {page==='membership'&&member&&<MemberView member={member}/>}
    {page==='all'&&<>{waiting&&loginStatus}<Action data-act="add" onClick={()=>limited?join():go('add')}>{t('添加账号')}{limited&&<small>{t('会员')}</small>}<Icon n="next"/></Action></>}
    {page==='add'&&<>
     {loginStatus}
     {items.map(q=><Action key={q.id} data-act={'add:'+q.id} disabled={waiting&&requiresLogin(q)} onClick={()=>add(q)}><Logo id={q.id}/>{t(q.name)}<small>{t(grokLogin(q)?'登录 Grok':q.independent||q.id===0?'独立登录':regions[q.id]?'本机授权':'登录指引 ↗')}</small></Action>)}
     {rescan}
    </>}
    {page==='confirmLogin'&&<section className="release">
     {p?.id===6?<p>{t('使用官方浏览器登录。完成后将更新 Grok CLI 的当前账号。')}</p>:<p>{t('用独立目录登录 {name}，保留当前账号。登录时请保持 Qrow 运行。').replace('{name}',p?.name)}</p>}
     <div className="line"><Action onClick={back}>{t('取消')}</Action>
      <Action className="accent" data-act="addAccount" onClick={()=>{setLoginId(p.id);setLogin('正在打开登录…');back();send('addAccount:'+p.id)}}>{t('继续登录')}</Action>
     </div>
    </section>}
    {page==='update'&&<section className="release">
     <div className="line"><b>Qrow {update.tag||update.version}</b><small>{t('当前版本')} {update.version}</small></div>
     {update.tag&&<><h3>{t('更新内容')}</h3><p dir="auto">{update.notes||t('未提供更新说明')}</p></>}
     {update.message&&<small role="status">{t(update.message)}</small>}
     <div className="line">
      {update.downloading?<Action disabled={update.message==='正在安装'} data-act="cancelUpdate" onClick={()=>send('cancelUpdate')}>{t('取消下载')}</Action>:<>
       {update.required?<Action data-act="quit" onClick={()=>send('quit')}>{t('退出程序')}</Action>:<Action data-act="dismissUpdate" onClick={back}>{t('取消')}</Action>}
       {update.tag&&<Action className="accent" disabled={update.checking} data-act="installUpdate" onClick={()=>send('installUpdate:'+update.tag)}>{t(update.manual?'手动下载 ↗':'确认更新')}</Action>}
      </>}
     </div>
    </section>}
    {page==='all'&&(items.length?<>
     {items.map(q=><div className="device" key={q.id}>
      <Action clipGlass data-act={'info:'+q.id} onClick={()=>{if(limited&&q.switchable)return toggle(q.id);setActive(q.id);go('info')}}><Logo id={q.id}/>
       <span className="providerName"><b>{t(q.name)}</b><small>{deviceStatus(q)}</small></span>
       {limited&&q.switchable?<span className="tag">{t('切换')}</span>:!connected(q)&&<span className="tag">{t(regions[q.id]?q.plan?'查看账号':'连接':q.id===2&&q.authenticated?'查看账号':q.detected?'查看原因':'安装指引')}</span>}<Icon n="next"/>
      </Action>
      {connected(q)&&(limited?<span className="tag">{t('展示中')}</span>:<Action clipGlass className="visibility" data-act={'visible:'+q.id} aria-label={t('显示')+' '+t(q.name)} aria-pressed={!hidden.includes(q.id)} onClick={()=>toggle(q.id)}><Switch on={!hidden.includes(q.id)}/></Action>)}
     </div>)}
    </>:empty)}
    {page==='info'&&p&&<>
     {canView&&connected(p)&&<Action onClick={()=>turn(p.id)}>{t('查看'+(p.id===7?'余额':p.credits&&!p.rows.length?'积分':'额度'))}<Icon n="next"/></Action>}
     {error&&<p role="alert">{t(error)}</p>}
     {p.id===loginId?loginStatus:waiting&&requiresLogin(p)&&loginPlatform&&<p role="status">{t(loginPlatform.name)} · {t(login)}</p>}
     <Connect {...{p,rescan,used,now,limited,join,busy:busy||items.some(q=>q.pending),add:()=>add(p),loginBlocked:waiting&&requiresLogin(p)}}/>
    </>}
    {page==='settings'&&<>
     {member&&<Action data-act="membership" onClick={join}>{t('会员')}<small>{member.full?t('已激活')+' · '+t(tier(member)):t(member.official?(locale==='zh-Hans'?'未激活':'未激活授权'):'自编译版')}</small><Icon n="next"/></Action>}
     <p>{t('弹窗宽度')}</p><Choices label="弹窗宽度" options={['自动','宽版','紧凑','窄版']} value={Math.max(0,widthValues.indexOf(width))} change={i=>pref('width',widthValues[i])}/>
     <label className="language"><span>{t('语言')}</span>
      <select aria-label={t('语言')} data-act="language" value={language} onChange={e=>{
        const code=e.target.value
        setData(old=>({...old,language:code}));send('language:'+code)
      }}>
       <option value="auto">{t('跟随系统')}</option>
       {Object.entries(languages).map(([code,label])=><option key={code} lang={code} value={code}>{label}</option>)}
      </select>
     </label>
     <Transparency value={data.transparency} enabled={data.glassEnabled} save={pref}/>
     {[['autoStart','开机自启',data.autoStart],['strip','任务栏显示',strip],['dark','深色模式',dark],['motion','流光动效',motion]].map(([key,label,on])=>
      <Action key={key} data-act={key} aria-pressed={on} onClick={()=>pref(key,!on)}>{t(label)}<Switch on={on}/></Action>)}
     <Action data-act="interval" onClick={()=>pref('interval',({1:5,5:10,10:15,15:1})[interval])}>{t('自动刷新')}<small>{t(interval+' 分钟')}</small></Action>
     <Action data-act="all" onClick={()=>go('all')}>{t('我的 AI')} <Icon n="next"/></Action>
     {!member&&<Action data-act="updates" aria-pressed={data.updates!==false} onClick={()=>pref('updates',data.updates===false)}>{t('自动检查更新')}<Switch on={data.updates!==false}/></Action>}
     {member?.official!==false&&<Action data-act="checkUpdate" disabled={update.checking} onClick={()=>update.tag?showUpdate():send('checkUpdate')}>{t('检查更新')}<small role="status">{t(update.checking?'正在检查…':update.tag||update.message||update.version)}</small></Action>}
     <Action data-act="about" onClick={()=>go('about')}>{t('关于')} <Icon n="next"/></Action>
     <div className="line">{rescan}<Action data-act="quit" onClick={()=>send('quit')}>{t('退出程序')}</Action></div>
    </>}
    {page==='about'&&<div className="about"><Mark/><h2>Qrow</h2><p>{update.version||'1.0'} · Windows 11</p></div>}
   </div></div>
  </>
 }
 if(!open)return null
 const detail=page==='detail'&&canView
 return <div className={'stage native'+(data.dockReady?' topSurface':'')+(motion?'':' still')} data-surface="轻透" style={{'--transparency':data.glassEnabled?data.transparency/100:0}}>
  <div className="frame">
   <GlassCard className={'quota-shell shell '+(page==='home'?'main':detail?'details':'other')} {...glass}>
    <span className="dust" aria-hidden="true"/>
    {page==='home'?home():detail?<Details {...{p,visible,used,now,toolbar,reload,go,turn,menu,setMenu,motion,positions}} placeholder={data.dockReady} status={detailStatus}/>:other()}
   </GlassCard>
  </div>
 </div>
}
createRoot(document.getElementById('panel')).render(document.documentElement.hasAttribute('data-dock')?<Dock/>:<App/>)
