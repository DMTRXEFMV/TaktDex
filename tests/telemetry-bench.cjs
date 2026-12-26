// Run from the checkout after cargo build --release --manifest-path native/Cargo.toml.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),udp=require('node:dgram'),{spawn}=require('node:child_process'),{createInterface}=require('node:readline')
const pause=ms=>new Promise(r=>setTimeout(r,ms)), now=()=>performance.now()
const root=fs.mkdtempSync(path.join(os.tmpdir(),'td218-'))
const src=fs.readFileSync('tools/Forza217.ps1','utf8')
function stats(a){a.sort((x,y)=>x-y);return [0.5,0.95].map(k=>+a[Math.ceil(a.length*k)-1].toFixed(2))}
async function test(mode,port){
 const rust=mode.startsWith('rust'),file=path.join(root,'DxE','telemetry.json'),script=path.join(root,mode+'.ps1')
 const socket=udp.createSocket('udp4')
 fs.writeFileSync(script,mode==='stock'?src:src.replace('-lt 100)','-lt 12)'))
 fs.rmSync(file,{force:true})
 const t0=now(),child=spawn(rust?'native/target/release/taktdex-telemetry.exe':'pwsh',rust?['forza',String(port)]:['-NoProfile','-File',script,'-Port',String(port)],{windowsHide:true,env:{...process.env,LOCALAPPDATA:root}})
 let last=0,startup=0,stamp=0,seen=[],times=[],bytes=0
 const consume=a=>{
  const id=a[8]
  if(!startup)startup=now()-t0
  if(!id||id<=last||!times[id])return
  last=id;seen.push(now()-times[id])
 }
 child.stderr.on('data',s=>process.stderr.write(s))
 const reader=createInterface({input:child.stdout})
 reader.on('line',s=>{if(rust){if(mode==='rust-file'){
 const tmp=file+'.tmp';fs.writeFileSync(tmp,s);fs.renameSync(tmp,file)
 }else consume(JSON.parse(s))}})
 const timer=mode==='rust-pipe'?null:fs.watch(path.dirname(file),(_ev,n)=>{if(n==='telemetry.json')setTimeout(()=>{try{const s=fs.readFileSync(file,'utf8');bytes+=s.length;consume(JSON.parse(s))}catch{}},1)})
 function send(id){const b=Buffer.alloc(331);b[0]=1;b.writeUInt32LE(++stamp,4);b.writeFloatLE(25,244);b.writeFloatLE(id,292);times[id]=now();socket.send(b,port,'127.0.0.1')}
 try{
 while(!startup&&now()-t0<6000){send(0);await pause(20)}
 if(!startup)throw Error('No packets '+mode)
 const t=now()
 for(let i=1;i<=240;i++){const deadline=t+i*1000/60;await pause(Math.max(0,deadline-now()-3));while(now()<deadline){}send(i)}
 await pause(120)
 if(child.exitCode!==null)throw Error('Bridge exited early: '+mode);console.log({mode,startup:Math.round(startup),samples:seen.length,hz:seen.length/4,latencyMs:stats(seen),bytes})
 }finally{timer?.close();socket.close();reader.close();child.kill()}
}
;(async()=>{fs.mkdirSync(path.join(root,'DxE'))
let port=42000+Math.floor(Math.random()*8000)
for(const name of ['stock','faster','rust-file','rust-pipe']) await test(name,port++)
})().catch(e=>{console.error(e);process.exitCode=1})
