// Native messages contain public display fields only. Never handle API keys in this page.
export const host=window.chrome?.webview
export const send=message=>host?.postMessage(message)
export const regions={
 7:[[6,'DeepSeek 开发者平台']],
 8:[[0,'Kimi 国内'],[1,'Kimi 海外']],
 9:[[2,'智谱 BigModel'],[3,'Z.ai 海外']],
 10:[[4,'MiniMax 国内'],[5,'MiniMax 海外']]
}
export const shortNames=['Codex','AG','Claude','Copilot','Cursor','Gemini','Grok','DeepSeek','Kimi','ZCode','MiniMax']
export const connected=p=>!!(p.rows?.length||p.balances?.length)
export const money=b=>b.pending?'—':(b.currency==='CNY'?'¥':'$')+b.amount
export function primary(p){
 const main=p.id===0?p.rows.filter(r=>r.group==='Codex'):[]
 const rows=main.length?main:p.rows
 return rows.find(r=>r.key==='gemini-5h'&&r.period==='5 小时')||
  rows.find(r=>r.period==='5 小时')||rows.find(r=>r.period==='每周')||rows[0]
}
export const stamp=t=>new Date(t*1000).toLocaleTimeString('zh-CN',{hour:'2-digit',minute:'2-digit',hour12:false})
export const expired=(r,now)=>r.reset!=null&&r.reset<=now
export const amount=(r,used,now)=>r.pending||expired(r,now)||!Number.isFinite(r.left)||r.left<0||r.left>100?null:Math.round(used?100-r.left:r.left)
export function timing(t,now){
 if(t==null)return '未提供重置时间'
 const mins=Math.ceil((t-now)/60)
 if(mins<=0)return '已到重置时间'
 const days=Math.floor(mins/1440),h=Math.floor(mins%1440/60),m=mins%60
 return [days&&days+' 天',h&&h+' 小时',!days&&m&&m+' 分钟'].filter(Boolean).join(' ')+'后重置'
}
export const defaults={items:[],busy:true,time:0,used:false,dark:false,interval:5,strip:true,width:0,motion:true,hidden:[]}
export function payload(message){
 const data={...defaults,...message}
 data.items=data.items.map(p=>{
  const mark=v=>p.pending?{...v,pending:true}:v
  const alternate=p.alternate&&{...p.alternate,rows:(p.alternate.rows||[]).map(mark)}
  return {...p,alternate,rows:(p.rows||[]).map(mark),balances:(p.balances||[]).filter(b=>['CNY','USD'].includes(b.currency)&&/^-?\d+(\.\d+)?$/.test(b.amount)).map(mark)}
 })
 return data
}
