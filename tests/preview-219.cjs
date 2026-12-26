// Run tools/preview.ps1 first. Synthetic media dimensions, no camera or personal files.
const {chromium}=require('playwright')
const assert=require('node:assert/strict')
const url=require('node:url').pathToFileURL(require('node:path').resolve('build/preview/game.html')).href
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
  for(const ratio of [1,2]){
   const p=await b.newPage({viewport:{width:1600/ratio,height:720/ratio},deviceScaleFactor:ratio,hasTouch:true})
   const errors=[]
   p.on('pageerror',e=>errors.push(e.message))
   p.setDefaultTimeout(5000)
   const load=async()=>{await p.goto(url);await p.waitForFunction(()=>typeof d==='object'&&d?.instruments&&page==='game'&&online);await p.evaluate(()=>document.fonts.ready.then(()=>true))}
   await load()
   const rows=await p.evaluate(()=>{
    const r=[],px=window.devicePixelRatio
    page='art';info.time='08:58';timer=0
    g.media=[{scene:3,id:'a',label:'Свой 1'},{scene:6,id:'b',label:'Свой 2'}]
    for(const slot of [3,6])for(const video of [true,false]){
     scene=slot;noClock=null
     $('root').innerHTML=artView()
     const el=document.createElement(video?'video':'img')
     for(const [dim,n] of [['Width',1920],['Height',1080]])Object.defineProperty(el,(video?'video':'natural')+dim,{value:n})
     $('media').append(el)
     for(const [left,right] of [[55,0],[0,55]])for(const dial of [0,1,2,3])for(const font of [0,1,2,3]){
      d.clock=dial;document.body.dataset.clock=dial;document.body.dataset.font=font
      window.dxeThermal(false,310,0,60,left,right);layoutAmbient()
      $('date').textContent='Пн, 28 сентября'
      for(const field of ['clock','date']){
       const range=document.createRange()
       range.selectNodeContents($(field))
       const rect=range.getBoundingClientRect()
       const nav=$('ambient').querySelector('.artnav').getBoundingClientRect()
       const dialSize=parseFloat(getComputedStyle($('ambient')).getPropertyValue('--dial'))*px
       r.push({slot,video,left,dial,font,field,x:rect.left*px,end:rect.right*px,w:rect.width*px,y:rect.top*px,bottom:rect.bottom*px,navX:nav.x*px,navY:nav.y*px,dialSize,media:$('media').getBoundingClientRect().left*px})
      }
     }
     noClock=true;layoutAmbient()
     if(!$('ambient').querySelector('.clocktext').hidden||Math.abs($('media').getBoundingClientRect().left*px-160)>1)throw Error('uncentered custom background')
    }
    return r
   })
   for(const row of rows)assert.ok(row.x>=0&&row.end<=320&&row.w>5&&row.y>8&&row.bottom<285&&row.bottom+8<row.navY&&row.navX>=row.left+8&&row.dialSize===320&&Math.abs(row.media-320)<1,JSON.stringify(row))
   console.log('OK custom slots, both cutout sides, DPR',ratio,rows.length,'rectangles, full size, minimum vertical clearance',Math.min(...rows.map(x=>301-x.bottom)))
   if(ratio===1){
    await p.evaluate(async src=>{
     page='art';scene=3;noClock=null;info.time='08:58';d.clock=0;d.night=false
     document.body.dataset.clock=0;document.body.dataset.font=0
     $('root').innerHTML=artView()
     const img=new Image()
     img.src=src;await img.decode()
     $('media').append(img)
     window.dxeThermal(false,310,0,60,55,0);layoutAmbient();updateLock()
     $('date').textContent='Пн, 28 сентября'
     await document.fonts.ready
    },'data:image/png;base64,'+require('node:fs').readFileSync('src/assets/horizon.png').toString('base64'))
    await p.screenshot({path:'build/personal-219.png'})
    await load()
    await p.evaluate(async()=>{
     toolView='diag';info.power={outside:300,loss:180,pcLock:true}
     api=async()=>JSON.stringify({running:false,lines:['Замер завершён','CPU 0,35 %   ·   среднее 168 МиБ   ·   пик 219 МиБ','Ранее   /   CPU 0,42 %   ·   среднее 185 МиБ   ·   пик 263 МиБ','Макс. 33 °C    ·    Видео   /   Пропущено 2 из 1800 кадров','Телефон 415 мс   →   USB 560 мс   →   Панель 1320 мс   →   Команда 1330 мс','Ответ USB 10 мс    ·    Выход заставки ПК 124 мс','Rust   /   Codex, метрики, ответы USB','Получено панелью']})
     await speed219()
    })
    await p.waitForTimeout(280)
    await p.screenshot({path:'build/speed-219.png'})
    await load()
    await p.evaluate(()=>{handSettings();handControl('tab3');hc.away=true;handControl('ownerOpen');handMode=1;owner218([1,1,-1,0,39,2,500,8,1,6,0,0,1,0,800,1,0,1]);handControl('ownerDetails')})
    await p.waitForTimeout(270)
    assert.ok(await p.locator('.observer219').evaluate(el=>el.scrollHeight<=el.clientHeight+1))
    await p.screenshot({path:'build/observer-219.png'})
   }
   assert.deepEqual(errors,[])
   await p.close()
  }
 }finally{await b.close()}
})().catch(err=>{console.error(err);process.exitCode=1})
