// Run tools/preview.ps1 first. Local, generated data only.
const {chromium}=require('playwright'),assert=require('node:assert/strict')
const uri=require('node:url').pathToFileURL(require('node:path').resolve('build/preview/tracker.html')).href
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1600,height:720},hasTouch:true})
 const errors=[]
 p.on('pageerror',e=>errors.push(String(e)))
 await p.goto(uri)
 await p.waitForFunction(()=>typeof ai==='object'&&ai?.tracker?.length)
 console.log(await p.evaluate(async()=>{
  const paint=()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))
  const metric=a=>{a.sort((x,y)=>x-y);return [0.5,.95].map(k=>+a[Math.ceil(k*a.length)-1].toFixed(2))}
  let swaps=[],dom=[],refresh=[],initial=performance.now(),orig=api
  api=async(...args)=>{if(args[0]==='codex')refresh.push(+(performance.now()-initial).toFixed(0));return orig(...args)}
  for(let n=0;n<40;n++){
    const start=performance.now();change(n%2?'tracker':'ai');dom.push(performance.now()-start)
    await paint();swaps.push(performance.now()-start)
  }
  refresh=[];initial=performance.now();nextAI=0;await refreshAI()
  await new Promise(r=>setTimeout(r,6400))
  return {tasks:ai.tasks.length,tracker:ai.tracker.length,dom:metric(dom),twoAnimationFrames:metric(swaps),refresh}
 }))
 assert.deepEqual(errors,[])
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exitCode=1})
