// From repo root after local release build. Optional "public" checks the actual update route.
// Framework64 csc /r:System.Web.Extensions.dll /out:build\Release219Bench.exe tests\Release219Bench.cs
using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Reflection;
using System.Threading;
using System.Linq;
using System.Net.Sockets;
using System.Web.Script.Serialization;
class ReleaseBench219 {
    static Assembly app;
    const BindingFlags Flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static object Call(string type,string method,params object[] args){
        return app.GetType(type).GetMethods(Flags).Single(m=>m.Name==method&&m.GetParameters().Length==args.Length).Invoke(null,args);
    }
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("OK "+label);
    }
    static void Race(){
        using(var udp=new UdpClient()){
            try{
                var js=new JavaScriptSerializer();
                var packet=new byte[331];packet[0]=1;packet[302]=4;
                BitConverter.GetBytes(25f).CopyTo(packet,244);
                var timer=Stopwatch.StartNew();
                double[] got=null;
                do{
                    Call("Telemetry","Read",3,0L,true);
                    packet[4]++;
                    udp.Send(packet,packet.Length,"127.0.0.1",20777);
                    Thread.Sleep(45);
                    var reply=js.Deserialize<object[]>((string)Call("Telemetry","Read",3,0L,true));
                    if(Convert.ToInt32(reply[0])>0)got=((object[])reply[2]).Select(x=>Convert.ToDouble(x)).ToArray();
                }while(got==null&&timer.ElapsedMilliseconds<8000);
                Check(got!=null&&got[1]==90&&got[2]==4,"Rust telemetry loopback 90 km/h P4");
                Thread.Sleep(1600);
                var end=js.Deserialize<object[]>((string)Call("Telemetry","Read",3,0L,true));
                Check(Convert.ToInt32(end[0])==0,"stale packet expired");
            }finally{Call("Telemetry","Retire",true);}
        }
    }
    static int Main(string[] args){
        try{
            app=Assembly.LoadFrom(Path.GetFullPath("app/DeckApp.exe"));
            string dir=Directory.CreateDirectory(Path.Combine("build","release-test-"+Guid.NewGuid().ToString("N"))).FullName;
            string cache=Directory.CreateDirectory(Path.Combine(dir,"packages")).FullName;
            const string id="DXG1";
            string prior="dist/releases/v2.18.0/DxE.deck";
            if(File.Exists(prior))File.Copy(prior,Path.Combine(cache,"DxE-00021800.deck"));
            byte[] local=File.ReadAllBytes("dist/DxE.deck");
            bool remote=args.Contains("public");
            Action<string> trace=Console.WriteLine;
            byte[] bytes=remote?(byte[])Call("Download","Background",21800,(Func<bool>)(()=>true),trace):local;
            Check(bytes.SequenceEqual(local),"exact package");
            Check((int)Call("GitHubUpdates","Stage",bytes,cache,21800)==21900,"signed upgrade");
            var bin=(string)Call("Release","Prepare",cache,21900,dir,id);
            foreach(string part in new[]{"DeckApp.exe","panel.html","DxE.apk"}){
                string expected=(part=="DxE.apk"?"dist/":"app/")+part;
                Check(File.ReadAllBytes(Path.Combine(bin,part)).SequenceEqual(File.ReadAllBytes(expected)),part);
            }
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(bin,"DeckApp.exe"),"--startup-check"){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
                Check(p.WaitForExit(30000)&&p.ExitCode==0,"unpacked host startup");
            }
            if(remote){
                var sw=Stopwatch.StartNew();
                Func<bool> valid=()=>(int)Call("Release","Verify",File.ReadAllBytes(Path.Combine(cache,"DxE-00021900.deck")),id)==21900;
                var skipped=(byte[])Call("Download","Background",21900,valid,trace);
                Check(skipped.Length==0,"verified current release, zero payload in "+sw.ElapsedMilliseconds+"ms");
            }else if(args.Contains("forza"))Race();
            if(File.Exists(prior)){
                File.WriteAllText(Path.Combine(cache,"DxE-00021900.deck.failed"),"test");
                Check((int)Call("Release","Cached",cache,id)==21800,"fallback to 21800");
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.GetBaseException().Message);return 1;}
    }
}
