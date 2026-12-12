import {strings} from './strings'

export const languages={'zh-Hans':'简体中文','zh-Hant':'繁體中文',en:'English',ja:'日本語',ko:'한국어'}
const codes=Object.keys(languages)
let column=-1
export function useLanguagePreference(language,system){
 const selected=language==='auto'?system:language
 const code=codes.includes(selected)?selected:'zh-Hans'
 column=codes.indexOf(code)-1
 return code
}
const units={
 '天':['天','d','日','일'],'小时':['小時','h','時間','시간'],'分钟':['分鐘','min','分','분'],
 '秒':['秒','s','秒','초']
}
function duration(s){
 return s.replace(/(\d+) (天|小时|分钟|秒)/g,(_,n,u)=>n+units[u][column])
}
export function t(s){
 if(column<0||typeof s!=='string'||!s)return s
 const exact=strings[s]?.[column]
 if(exact)return exact
 if(s.includes(' · '))return s.split(' · ').map(t).join(' · ')
 if(s.endsWith(' ↗'))return t(s.slice(0,-2))+' ↗'
 if(s.endsWith('后重置')){
   const time=duration(s.slice(0,-3))
   return [time+'後重置','Resets in '+time,time+'後にリセット',time+' 후 초기화'][column]
 }
 if(/^\d+ 秒后可刷新$/.test(s)){
   const time=duration(s.slice(0,-4))
   return [time+'後可重新整理','Retry in '+time,time+'後に再試行',time+' 후 재시도'][column]
 }
 if(/^\d+ (小时|分钟|天|秒)$/.test(s))return duration(s)
 if(s.endsWith('额度')&&s.length>2)return t(s.slice(0,-2))+' '+t('额度')
 if(/^账号 \d+$/.test(s))return t('账号')+' '+s.slice(3)
 if(/^\d+ 个账号$/.test(s))return s.split(' ')[0]+' '+t('个账号')
 if(/^\d\d:\d\d 更新$/.test(s))return t('更新')+' '+s.slice(0,5)
 if(s.startsWith('上次 '))return t('上次')+' '+s.slice(3)
 if(s.startsWith('更新至 '))return t('更新至')+' '+s.slice(4)
 return s
}
