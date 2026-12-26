using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;

// A signed DeckApp contains the native executable. Keep DXG1 and its three payloads unchanged.
internal static class Telemetry {
    static readonly object gate=new object();
    static Process worker;
    static long received,requested,retry,sequence;
    static int source;
    static string latest;
    static readonly Stopwatch time=Stopwatch.StartNew();
    static string Materialize(){
        byte[] image;
        using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("telemetry.exe")){
            if(resource==null)throw new FileNotFoundException();
            using(var buf=new MemoryStream()){resource.CopyTo(buf);image=buf.ToArray();}
        }
        var dir=Path.Combine(Release.Root,"native");
        Directory.CreateDirectory(dir);
        string hash=Download.Hash(image),path=Path.Combine(dir,"telemetry-"+hash+".exe");
        if(!File.Exists(path)){
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllBytes(temp,image);
            File.Move(temp,path);
        }
        return path;
    }
    static void Clear(){
        var p=worker;worker=null;latest=null;received=0;
        if(p!=null){
            try{p.StandardInput.Close();}catch{}
            try{if(!p.HasExited)p.Kill();}catch{}
            p.Dispose();
        }
    }
    static void Start(int kind){
        Clear();source=kind;retry=time.ElapsedMilliseconds+5000;
        try{
            string exe=Materialize();
            var pi=new ProcessStartInfo(exe,kind==1?"ksp":"forza"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,WorkingDirectory=Path.GetDirectoryName(exe)
            };
            var proc=new Process{StartInfo=pi};
            proc.OutputDataReceived+=(s,e)=>{
                var line=e.Data;
                if(String.IsNullOrEmpty(line)||line.Length>2048||!line.StartsWith(kind==1?"[1.0,":"[3.0,",StringComparison.Ordinal))return;
                lock(gate){
                    if(worker!=proc)return;
                    latest=line;sequence++;received=time.ElapsedMilliseconds;Monitor.PulseAll(gate);
                }
            };
            using(var f=File.Open(exe,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(f.Length>Release.Limit||Path.GetFileName(exe)!="telemetry-"+Download.Hash(File.ReadAllBytes(exe))+".exe")throw new InvalidDataException();
                proc.Start();
            }
            worker=proc;proc.BeginOutputReadLine();
        }catch{Clear();}
    }
    internal static string Read(int kind,long after,bool enabled){
        lock(gate){
            long now=requested=time.ElapsedMilliseconds;
            if(enabled){
                if(source!=kind||((worker==null||worker.HasExited)&&now>=retry))Start(kind);
                if(latest!=null&&sequence==after&&now-received<800)Monitor.Wait(gate,45);
                long age=time.ElapsedMilliseconds-received;
                if(source==kind&&latest!=null&&age<1500&&worker!=null&&!worker.HasExited)
                    return "["+sequence+","+age+","+latest+"]";
            }else if(worker!=null)Clear();
        }
        var legacy=Games.ReadFlight() as double[];
        if(legacy!=null&&legacy[0]==kind)return "[0,-1,"+new JavaScriptSerializer().Serialize(legacy)+"]";
        return "[0,-1,null]";
    }
    internal static void Retire(bool stop){
        lock(gate){
            if(stop||time.ElapsedMilliseconds-requested>3500){
                if(worker!=null)Clear();
                source=0;retry=0;
            }
        }
    }
}
