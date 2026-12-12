import React,{useState} from 'react'
import {createRoot} from 'react-dom/client'
import {flushSync} from 'react-dom'
import {GlassCard} from './vendor/glass-card'
import {GlassTabs} from './vendor/glass-tabs'
import {GlassPopover,GlassPopoverTrigger,GlassPopoverContent,GlassPopoverTitle} from './vendor/glass-popover'
const panel=document.getElementById('panel'), main=createRoot(panel)
// Let the first WebGL frame settle before starting the one-shot edge animation.
let stamp=0
function queueEdge(){
 const ticket=++stamp
 panel.classList.remove('edge-ready')
 if(panel.hidden)return
 const started=performance.now()
 const step=()=>{
  if(ticket!==stamp||panel.hidden)return
  if(!panel.querySelector('.quota-shell[data-glass-ready]')&&performance.now()-started<2000){requestAnimationFrame(step);return}
  requestAnimationFrame(()=>requestAnimationFrame(()=>{
   if(ticket===stamp&&!panel.hidden)panel.classList.add('edge-ready')
  }))
 }
 requestAnimationFrame(step)
}
new MutationObserver(queueEdge).observe(panel,{attributes:true,attributeFilter:['hidden']})
queueEdge()
const tabs=[{value:'0',label:'剩余'},{value:'1',label:'已用'}]
const slot=__html=>({__html})
const optics={borderColor:'#ffffff',borderAlpha:.51,borderWidth:.95,refraction:.52,bendDepth:.48,saturation:1.08,light:.085,shadow:0,dispersion:.015,dark:{borderAlpha:.24,tintColor:'#111b2a',tint:.82}}
function Window({left,right,body,foot,used,onMode,showMode}){
 return <GlassCard className="quota-shell rounded-[14px]" tint={.82} blur={13} optics={optics}>
   <header className="top">
    <div className="through" dangerouslySetInnerHTML={slot(left)}/>
    {showMode&&<GlassTabs aria-label="显示额度" size="sm" className="quota-mode" options={tabs} value={String(Number(used))} onValueChange={v=>onMode(v==='1')}/>}
    <div className="through" dangerouslySetInnerHTML={slot(right)}/>
   </header>
   <div className="content" dangerouslySetInnerHTML={slot(body)}/>
   <footer className="bottom" dangerouslySetInnerHTML={slot(foot)}/>
 </GlassCard>
}
function Overflow({items,onOpen,onPick}){
 const [opened,setOpen]=useState(false)
 function pick(id){setOpen(false);onPick(id)}
 return <GlassPopover tempo="quick" open={opened} onOpenChange={next=>{setOpen(next);if(next)onOpen()}}>
  <GlassPopoverTrigger className="more" aria-label={'其他 '+items.length+' 个 AI'}>{'+'+items.length}</GlassPopoverTrigger>
  <GlassPopoverContent over="edge" side="top" sideOffset={10} align="center" className="quicklist">
   <GlassPopoverTitle>其他 AI</GlassPopoverTitle>
   <div className="options">{items.map(item=><button key={item.id} onClick={()=>pick(item.id)}>
     <img src={item.img} className={item.mono?'mono':''} alt=""/>{item.name}<b>{item.text}</b>
   </button>)}</div>
   <button className="manage" onClick={()=>pick(-1)}>管理全部 AI</button>
  </GlassPopoverContent>
 </GlassPopover>
}
let moreRoot
window.quotaUI={
 render(props){
  flushSync(()=>main.render(<Window {...props}/>))
 },
 overflow(props){
  if(!moreRoot)moreRoot=createRoot(document.querySelector('#overflow'))
  flushSync(()=>moreRoot.render(<Overflow {...props}/>))
 }
}
