const fs=require('node:fs'),path=require('node:path');
const root=path.resolve(__dirname,'..'), ui=path.join(root,'src/ui');
const esbuild=require(require.resolve('esbuild',{paths:[ui]}));
const read=p=>fs.readFileSync(path.join(root,p),'utf8');
const images=['codex-color','antigravity-color','claude-color','githubcopilot','cursor','kimi-color','zhipu-color','minimax-color','app'].map(x=>'data:image/png;base64,'+fs.readFileSync(path.join(root,'src/assets',x+'.png')).toString('base64'));
const js=esbuild.buildSync({entryPoints:[path.join(root,'design/detail.jsx')],bundle:true,write:false,minify:true,jsx:'automatic',target:'chrome120',nodePaths:[path.join(ui,'node_modules')],define:{'process.env.NODE_ENV':'"production"'},legalComments:'inline'}).outputFiles[0].text;
const out=path.join(root,'preview');fs.mkdirSync(out,{recursive:true});
const html='<!doctype html><html lang="zh-CN"><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta http-equiv="Content-Security-Policy" content="default-src \'none\'; img-src data: blob:; style-src \'unsafe-inline\'; script-src \'unsafe-inline\'; font-src data:"><title>Qrow · 自适应交互原型</title><style>'+read('src/ui/utility.css')+'\n'+read('design/detail.css')+'</style><body><div id="root"></div><script>const logos='+JSON.stringify(images)+';'+js.replaceAll('</script','<\\/script')+'</script><!--\n'+(read('src/ui/THIRD-PARTY-NOTICES.txt')+'\n'+read('src/assets/LICENSE-Lobe.txt')).replaceAll('--','—')+'\n--></body></html>';
fs.writeFileSync(path.join(out,'AI额度-自适应详情.html'),html);
