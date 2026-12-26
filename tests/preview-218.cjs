// Run tools/preview.ps1 first. Uses only synthetic data and fake camera responses.
const fs=require('fs'),path=require('path'),assert=require('node:assert/strict')
const {chromium}=require('playwright')
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
  const p=await b.newPage({viewport:{width:1600,height:720},hasTouch:true}),errors=[]
  p.on('pageerror',e=>{errors.push(e.message);console.error(e.message)})
  p.setDefaultTimeout(4000)
  async function load(){
   await p.goto(require('url').pathToFileURL(path.resolve('build/preview/game.html')).href)
   await p.waitForFunction(()=>typeof d==='object'&&d?.instruments&&page==='game'&&online)
   await p.waitForTimeout(300)
  }
  async function picture(name){
    await p.waitForTimeout(250)
    await p.screenshot({path:'build/'+name+'.png'})
    const over=await p.evaluate(()=>Array.from(document.querySelectorAll('.handBody button,.handBody b,.handBody small')).filter(el=>el.clientWidth>0&&el.scrollWidth>el.clientWidth+4).map(el=>el.innerText))
    assert.deepEqual(over,[])
  }
  await load()
  await p.evaluate(()=>{
   const orig=api
   window.count218=0
   api=async(...args)=>{
    if(!args[0].startsWith('instruments/'))return orig(...args)
    const n=++window.count218
    return JSON.stringify([n,11,[1,104.2,2215,109,91,42,18,-2,13,121,18,45,36,13,35,11,180,180,0.3,180,180]])
   }
   switch217('p4')
  })
  await p.waitForFunction(()=>window.count218>3&&document.getElementById('feed218')?.textContent.includes('Rust'))
  await p.evaluate(()=>{switch217('demo')})
  await picture('flight-218')
  let n=await p.evaluate(()=>window.count218)
  await p.waitForTimeout(400)
  assert.equal(await p.evaluate(()=>window.count218),n)
  console.log('OK native snapshots, navball and stopped polling during demo')
  await p.evaluate(()=>{handSettings();handControl('tab3');hc.away=true;handControl('ownerOpen');owner218([0,0,-1,0,0,0,0])})
  await picture('owner-218')
  await p.evaluate(()=>{handMode=1;owner218([3,0,0,0,4,0,700])})
  await picture('enroll-218')
  await p.evaluate(()=>{owner218([6,1,-1,0,11,1,700])})
  await p.waitForFunction(()=>document.querySelector('#observe218')?.textContent.includes('Несколько'))
  await p.evaluate(()=>{handControl('ownerForget')})
  assert.match(await p.locator('.handBody').innerText(),/Удалить шаблон/i)
  assert.deepEqual(errors,[])
  console.log('OK observer off, enroll, ambiguous response and explicit erasure')
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exitCode=1})
