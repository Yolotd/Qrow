// Render only the synthetic examples shipped with website/. Never capture a desktop.
const { chromium } = require('playwright')
const assert = require('node:assert/strict')
const path = require('node:path')
const { pathToFileURL } = require('node:url')

const cover = `
.sky{position:relative;isolation:isolate;overflow:hidden;background:none}
.sky:before{content:"";position:absolute;inset:0;z-index:-2;transform:scaleX(-1);
  background:#d9ecff url(sky.svg) center / 100% 100% no-repeat}
.sky:after{content:"";position:absolute;inset:0;z-index:-1;
  background:linear-gradient(110deg,transparent 24%,#f2f9ff80 85%)}
.hero{width:100%;padding:0 52px 0 75px;grid-template-columns:450px auto}
.showcase{order:-1}
.copy{padding:0;text-align:center;color:#0d192e}
.copy h1{color:inherit;display:flex;gap:20px;align-items:center;justify-content:center;
  font-size:96px;font-weight:700;letter-spacing:-.055em;line-height:1.1}
.copy img{width:92px;height:92px;filter:drop-shadow(0 7px 12px #2036601c)}
.copy p{margin:22px 0 30px;font-size:37px;font-weight:600;line-height:1.38;color:inherit}
.copy small{display:flex;align-items:center;gap:8px;justify-content:center;
  font-size:18px;color:#354d6d;font-weight:500}
.copy svg{width:18px;height:18px}
.glass{width:426px;border-radius:18px}
.glass .rail i:after,.primary>svg{display:none}
.paneltop{font-size:19px}
.paneltop span{font-size:14px;color:var(--soft);margin-left:auto}
.primary b{font-size:17px}
.primary small,.meta{font-size:13px}
.primary img{width:26px;height:26px}
.tag strong{font-size:25px}
.row:last-child{min-height:68px}
#screen{min-height:0}
.taskbar{height:62px;gap:25px;backdrop-filter:blur(18px)}
#chips button{font-size:16px}
.start{transform:translateX(-50%)}
.dark .sky:before{filter:brightness(.39) saturate(1.5)}
.dark .sky:after{background:linear-gradient(100deg,#0059ba33,#071428ca 90%)}
.dark .copy,.dark .taskbar{color:#f1f7ff}
.dark .copy small{color:#b7cdea}
.dark .glass{border-color:#dbecff45;background:#0c1c38a8;box-shadow:0 16px 48px #0004}
.dark .taskbar{background:#09172ec7;border-top-color:#ffffff24}
.dark .start svg{color:#59aeff}
`

async function render() {
  const browser = await chromium.launch({channel:'msedge',headless:true})
  try {
    const page = await browser.newPage({
      viewport:{width:1120,height:524}, deviceScaleFactor:1.5,
      reducedMotion:'reduce', offline:true
    })
    const errors = []
    page.on('pageerror', e=>errors.push(e.message))
    page.on('requestfailed', req=>errors.push(req.url()))
    await page.route(/^https?:/, route=>route.abort())
    await page.goto(pathToFileURL(path.resolve(__dirname,'../website/index.html')).href)
    await page.evaluate(()=>{
      const select = q=>document.querySelector(q)
      select('.copy').replaceChildren(select('.copy h1'),select('.copy p'),select('.copy small'))
      select('h1').replaceChildren(select('.brand img'),'Qrow')
      select('.copy p').textContent='任务栏上的 AI 额度'
      select('.copy small').replaceChildren(select('.start svg').cloneNode(true),'Windows 11')
      select('.paneltop').replaceChildren(select('.mark'), select('#name'),select('.panelend span'))
      select('#name').textContent='剩余额度'
      document.querySelectorAll('header,footer,.section,.start span,.panelend').forEach(n=>n.remove())
    })
    await page.addStyleTag({content:cover})
    await page.evaluate(async()=>{
      await Promise.all([...document.images].map(i=>i.decode()))
      await document.fonts.ready
    })
    for (const theme of ['light','dark']) {
      await page.evaluate(dark=>{
        document.body.classList.toggle('dark',dark)
        document.querySelector('.glass').classList.toggle('night',dark)
      },theme==='dark')
      const rows = page.locator('#screen .row')
      assert.equal(await rows.count(),4)
      assert.equal(await page.locator('#chips button').count(),4)
      const panel = await page.locator('.glass').boundingBox()
      const taskbar = await page.locator('.taskbar').boundingBox()
      assert.ok(panel.y>0 && panel.y+panel.height<taskbar.y && taskbar.y+taskbar.height<=524)
      const file = path.join(__dirname,'../docs/media','qrow-'+theme+'.png')
      await page.screenshot({path:file})
      console.log(theme, panel, taskbar)
    }
    assert.deepEqual(errors,[])
  } finally {
    await browser.close()
  }
}
render().catch(e=>{ console.error(e); process.exitCode=1 })
