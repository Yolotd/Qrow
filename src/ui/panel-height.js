import {send} from './live'

// One animation per popup, independent of React rerenders and data refreshes.
// Keep only one pending host acknowledgement. The separate bottom surface
// never needs to be laid out as the native document viewport changes.
export function panelHeight(){
 let displayed=0,goal=0,frame=0,posted=0,waiting=null,serial=0
 const reduced=matchMedia('(prefers-reduced-motion: reduce)')
 function reset(){
  cancelAnimationFrame(frame)
  frame=goal=displayed=posted=0
  waiting=null
 }
 function ack(id){
  if(waiting?.id===id){
   const next=waiting.next
   waiting=null
   next()
  }
 }
 function fit(shell,height,limit,motion){
  const next=Math.min(height,limit||670)
  const animate=limit&&motion&&!reduced.matches&&displayed>0&&!!shell.style.height
  if(goal===next&&(animate||posted===goal)&&(!limit||shell.style.height))return
  cancelAnimationFrame(frame)
  waiting=null
  goal=next
  const start=displayed,at=performance.now()
  const distance=Math.abs(next-start)
  const duration=Math.max(165,Math.min(320,125+distance*.55))
  let last=at,elapsed=0
  function commit(height,nextFrame){
   if(posted!==height){
    posted=height
    if(nextFrame){
     waiting={id:++serial,next:nextFrame}
     send('height:'+posted+':'+serial)
    }else send('height:'+posted)
   }else if(nextFrame){
    nextFrame()
   }
  }
  function paint(time){
   frame=0
   if(!shell.isConnected)return
   // Bound a dropped frame and ease only the ends of the trip. Long
   // switches otherwise race through the middle on busy desktop sessions.
   elapsed+=Math.max(0,Math.min(time-last,38))
   last=Math.max(last,time)
   const t=animate&&!reduced.matches?Math.min(1,elapsed/duration):1
   const ease=t<.15 ? t*t/.3 : t>.85 ? .85-(1-t)*(1-t)/.3 : t-.075
   const value=Math.round(start+(next-start)*ease/.85)
   // Chromium presents the last layout at the next vsync. Resize the
   // clipping HWND against that frame, not the as-yet-unpainted one.
   function schedule(){
    if(t<1||posted!==value)frame=requestAnimationFrame(paint)
   }
   if(animate)commit(displayed,schedule)
   if(value!==displayed||(limit&&!shell.style.height)){
    displayed=value
    if(limit)shell.style.height=value+'px'
   }
   if(!animate)commit(value)
  }
  if(limit&&displayed&&shell.style.height){
   if(!animate)commit(next)
   frame=requestAnimationFrame(paint)
  }else paint(at)
 }
 return {fit,reset,ack}
}
