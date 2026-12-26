using System;
using System.IO;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using System.Threading;

// One short-lived STA per presentation. Decoder, WPF composition and all displays
// are owned by this process. No session tokens or private profile on the command line.
internal static partial class AwayDesktop {
    sealed class Job219 {
        public DisplayPlan plan;
        public uint tick;
        public bool power;
        public int scene;
        public string panelFile;
    }
    static Process film;
    static long launched;
    static bool showing;
    static string localPanelFile;
    static long lastPulse;
    static void Show(DeckConfig cfg,uint tick,bool test,int scene=0){
        if(!test){
            var preset=cfg.SceneSets.FirstOrDefault(x=>x.Matches(DateTime.Now.Hour));
            if(preset!=null){cfg=DeckConfig.Read(cfg.Json());cfg.AwayPlan=preset.Plan;}
        }
        var selected=AwayScene(cfg,scene);
        var job=new Job219{plan=cfg.AwayPlan,power=!test&&cfg.PcAwayPower,scene=selected,tick=tick,
            panelFile=(selected==3||selected==6)?Games.Copy().FileFor(selected):null};
        var pi=new ProcessStartInfo(Application.ExecutablePath,"--display-worker"){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        var p=new Process{StartInfo=pi};
        p.OutputDataReceived+=(s,e)=>{
            var line=e.Data;
            if(line==null||line.Length>350)return;
            Post(()=>{
                if(film!=p)return;
                int count;
                if(line.StartsWith("ready ")&&Int32.TryParse(line.Substring(6),out count)&&count>0){
                    windowCount=count;opened=Now;shows++;showing=true;
                    if(!preview)Note("Показ · "+count+" экр.");
                    Status="Заставка · "+count+" экр.";Snapshot();
                }else if(line.StartsWith("frames "))Last217=line.Substring(7);
            });
        };
        preview=test;baseline=tick;topology=Screens();launched=Now;
        Status="Открываем заставку";showing=false;
        film=p;
        try{
            p.Start();p.BeginOutputReadLine();
            p.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(job))));
            p.StandardInput.Flush();lastPulse=Now;
        }catch{CloseFilm();throw;}
    }
    static void CloseFilm(){
        var p=film;film=null;showing=false;
        if(p==null)return;
        long at=Now;
        try{p.StandardInput.Close();}catch{}
        ThreadPool.QueueUserWorkItem(_=>{
            try{
                if(!p.WaitForExit(900)){p.Kill();p.WaitForExit(900);}
                if(p.HasExited)Interlocked.Exchange(ref lastExitMs,Now-at);
            }catch{}finally{p.Dispose();}
        });
    }
    static long lastExitMs=-1;
    internal static long ExitTime {get{return Interlocked.Read(ref lastExitMs);}}
    internal static bool Child {get{return inWorker;}}
    static bool inWorker;
    internal static int RunWorker(){
        if(!Console.IsInputRedirected||!Console.IsOutputRedirected)return 2;
        try{
            inWorker=true;
            var input=Console.ReadLine();
            if(String.IsNullOrEmpty(input)||input.Length>65536)return 2;
            var job=new JavaScriptSerializer().Deserialize<Job219>(Encoding.UTF8.GetString(Convert.FromBase64String(input)));
            job.plan.Validate();
            uint t;
            if(!InputTime(out t)||t!=job.tick)return 3;
            localPanelFile=job.panelFile;
            try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            dispatcher=Dispatcher.CurrentDispatcher;
            long pulse=Now;
            var reader=new Thread(()=>{
                try{while(Console.ReadLine()=="beat")Interlocked.Exchange(ref pulse,Now);}catch{}
                Interlocked.Exchange(ref pulse,-10000);
                try{dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);}catch{}
            }){IsBackground=true};
            reader.Start();
            if(Interlocked.Read(ref pulse)<0)return 0;
            var cfg=new DeckConfig{AwayPlan=job.plan,PcAwayPower=job.power};
            ShowLocal(cfg,job.tick,false,job.scene);
            if(!Visible)return 3;
            Console.WriteLine("ready "+windowCount);
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};
            long last=Now;
            timer.Tick+=(s,e)=>{
                uint tick;
                if(Now-Interlocked.Read(ref pulse)>4000||!InputTime(out tick)||tick!=baseline||Screens()!=topology){
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);return;
                }
                UpdateScenes();
                if(Now-last>=500){
                    last=Now;
                    Console.WriteLine("frames WPF "+count217+" / >38 ms "+over217+" / max "+gap217+" ms / "+feeds.Count(x=>x.Playing)+" video");
                }
            };
            timer.Start();Dispatcher.Run();timer.Stop();return 0;
        }catch{return 4;}
        finally{try{Hide("Выход");}catch{}}
    }
}
