// Render only the synthetic examples shipped with website/. Never capture a desktop.
const { chromium } = require('playwright')
const assert = require('node:assert/strict')
const path = require('node:path')
const { pathToFileURL } = require('node:url')

const cover = `
.sky{height:100vh;min-height:0}
.hero{width:100%;padding:0 60px;grid-template-columns:1fr 484px;gap:24px}
.copy{padding:0;text-align:center}
.copy h1{display:flex;gap:20px;align-items:center;justify-content:center;
  font-size:96px;font-weight:650;letter-spacing:-.055em;line-height:1.1;margin:0}
.copy img{width:92px;height:92px;filter:drop-shadow(0 7px 12px #2036601c)}
.copy p{margin:25px 0;font-size:36px;font-weight:500;line-height:1.38;color:inherit}
.copy small{display:flex;align-items:center;gap:8px;justify-content:center;
  font-size:18px;color:#ddecff;font-weight:500}
.copy svg{width:18px;height:18px}
.paneltop{font-size:19px}
.paneltop span{font-size:14px;color:var(--sub);margin-left:auto}
.primary>svg{display:none}
.tag strong{font-size:24px}
body:not(.dark) .sky:after{background:linear-gradient(100deg,#112542ae,transparent 75%)}
body:not(.dark) .taskbar{background:#f3f7ffcf;color:#132947}
body:not(.dark) .start{color:#1a60a6}
`

async function render() {
  const browser = await chromium.launch({channel:'msedge',headless:true})
  try {
    const page = await browser.newPage({
      viewport:{width:1120,height:600}, deviceScaleFactor:1.5,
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
      assert.ok(panel.y>0 && panel.y+panel.height<taskbar.y && taskbar.y+taskbar.height<=600)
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
