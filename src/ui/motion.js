const reduced=matchMedia("(prefers-reduced-motion: reduce)");
let anim=0;
function track(percent,low){
 return '<span class="rail'+(low?' low':'')+'" data-n="'+percent+'" aria-hidden="true"><i></i></span>';
}
function play(replay=false,from=[]){
 cancelAnimationFrame(anim);
 const list=[...panel.querySelectorAll('.rail')].map((el,i)=>{
  const number=el.closest('.summary,.metric').querySelector('.value').firstChild;
  el.dataset.effect="glow";
  const end=Number(el.dataset.n);
  const start=replay?0:from[i]??end;
  const ink=el.querySelector('i');ink.classList.remove('sweep');
  return {el,ink,number,end,start};
 });
 if(!list.length)return;
 const startAt=performance.now(),duration=650;
 function frame(now){
  let more=false;
  list.forEach(({el,ink,number,end,start},idx)=>{
   const p=reduced.matches||end===start?1:Math.min(1,Math.max(0,(now-startAt-Math.min(idx,4)*36)/duration));
   const t=1-Math.pow(1-p,3.6);
   const n=start+(end-start)*t;
   el.dataset.current=n.toFixed(3);
   ink.style.width=n+'%';
   const text=String(replay||p===1?end:Math.round(n));
   if(number.nodeValue!==text)number.nodeValue=text;
   if(p<1&&p>.08)ink.classList.add('sweep');
   if(p<1)more=true;
  });
  if(more)anim=requestAnimationFrame(frame);
 }
 frame(startAt);
}
function toggleValues(change){
 const old=[...panel.querySelectorAll('.rail')].map(t=>Number(t.dataset.current??t.dataset.n));
 const from=panel.querySelector('.tabs [aria-pressed=true]')?.getBoundingClientRect();
 change();play(false,old);
 const to=panel.querySelector('.tabs [aria-pressed=true]');
 if(from&&to&&!reduced.matches){
  const dx=from.left-to.getBoundingClientRect().left;
  if(dx){
   const pill=document.createElement('span');
   pill.className='lens';
   to.append(pill);
   to.classList.add('travel');
   pill.animate([{transform:'translateX('+dx+'px)'},{transform:'translateX('+(-dx*.04)+'px)',offset:.78},{transform:'translateX(0)'}],{duration:280,easing:'cubic-bezier(.18,.74,.25,1)'}).finished.then(()=>{to.classList.remove('travel');pill.remove()});
  }
 }
}
