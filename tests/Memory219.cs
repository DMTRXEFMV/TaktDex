// Run on a dedicated STA. Exercise the actual WPF playback code on a hidden surface.
// No camera access or access to the user's desktop. Pass only test files.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Forms;
using System.Windows.Media;
class Bench219 {
    static Assembly a;
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static;
    static Type away;
    static object Call(string method,params object[] args){return away.GetMethod(method,Flags).Invoke(null,args);}
    static void Wait(int millis){
        var frame=new DispatcherFrame();
        var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(millis)};
        t.Tick+=(s,e)=>{t.Stop();frame.Continue=false;}; t.Start();Dispatcher.PushFrame(frame);
    }
    static void Report(int cycle,string phase){
        using(var p=Process.GetCurrentProcess()) Console.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7},{8}",
        cycle,phase,p.WorkingSet64,p.PrivateMemorySize64,p.PeakWorkingSet64,GC.GetTotalMemory(false),p.HandleCount,
        (long)p.TotalProcessorTime.TotalMilliseconds,DateTime.UtcNow.ToString("HH:mm:ss.fff"));
    }
    [STAThread] static void Main(string[] args){
        a=Assembly.LoadFrom(Path.GetFullPath(args[0]));away=a.GetType("AwayDesktop");
        var type=a.GetType("DeckConfig");object cfg=Activator.CreateInstance(type);
        var plan=type.GetProperty("AwayPlan").GetValue(cfg,null);
        var item=((Array)plan.GetType().GetProperty("Items").GetValue(plan,null)).GetValue(0);
        bool dark=args[1]=="dark",update=args[1].EndsWith(".deck");
        item.GetType().GetProperty("Kind").SetValue(item,dark?8:6,null);
        if(!dark)item.GetType().GetProperty("File").SetValue(item,Path.GetFullPath(args[1]),null);
        Console.WriteLine("cycle,phase,ws,private,peak,managed,handles,cpuMs,time");
        Report(0,"initial");
        bool loop=args.Length>3&&args[3]=="loop";
        bool separate=args.Length>3&&args[3]=="isolate";
        for(int i=1;i<=int.Parse(args[2]);i++){
            if(separate){
                var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                    "\""+args[0]+"\" \""+args[1]+"\" 1 child"){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true};
                using(var child=Process.Start(info)){
                    string report=child.StandardOutput.ReadToEnd();
                    child.WaitForExit();if(child.ExitCode!=0)throw new Exception("Worker failed");
                    foreach(string line in report.Split('\n').Where(x=>x.StartsWith("1,")&&!x.Contains("closed")))Console.WriteLine(i+",worker"+line.Substring(2).Trim());
                }
            }else
            if(update){
                a.GetType("GitHubUpdates").GetMethod("Stage",Flags).Invoke(null,new object[]{File.ReadAllBytes(args[1]),".",99999999});
                Report(i,"verified");Wait(300);
            }else{
                var screens=new[]{Screen.PrimaryScreen};
                Call("BeginScenes",cfg,screens,0);
                var b=screens[0].Bounds;
                using(var window=new HwndSource(new HwndSourceParameters("TaktDex memory test",b.Width,b.Height){WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080})){
                    window.RootVisual=(Visual)Call("AttachScene",0,screens,Matrix.Identity);
                    if(loop){
                        away.GetField("preview",Flags).SetValue(null,true);
                        away.GetField("windowCount",Flags).SetValue(null,1);
                        item.GetType().GetProperty("Effect").SetValue(item,3,null);
                    }
                    Call("StartFilms");Wait(1800);
                    var feeds=(System.Collections.IList)away.GetField("feeds",Flags).GetValue(null);
                    var f=feeds[0];var frame=f.GetType().GetField("Sample",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(f);
                    Report(i,frame==null?"blank":frame.GetType().Name);
                    if(loop){
                        var timer=Stopwatch.StartNew();var feed=f.GetType();
                        const BindingFlags ff=BindingFlags.NonPublic|BindingFlags.Instance;
                        var active=feed.GetField("Movie",ff);var alt=feed.GetField("overlap",ff);
                        if(alt!=null)alt.SetValue(f,a.GetType("HorizonFilm").GetMethod("Padded",Flags).Invoke(null,new object[]{args[1]}));
                        int handoffs=0,stalls=0;long prev=0,at=0;
                        int frames=0,darkFrames=0;long min=Int64.MaxValue,max=0;
                        var m=(MediaPlayer)active.GetValue(f);
                        while(timer.ElapsedMilliseconds<51000){
                            Wait(16);
                            var now=(MediaPlayer)active.GetValue(f);
                            long stamp=(long)now.Position.TotalMilliseconds;
                            if(args.Length>4 && (stamp>23600||stamp<400)){
                                var sample=new DrawingVisual();
                                using(var drawing=sample.RenderOpen())drawing.DrawVideo(now,new System.Windows.Rect(0,0,96,54));
                                var pixels=new System.Windows.Media.Imaging.RenderTargetBitmap(96,54,96,96,PixelFormats.Pbgra32);
                                pixels.Render(sample);
                                var rgb=new byte[96*54*4];pixels.CopyPixels(rgb,96*4,0);
                                long light=0;for(int z=0;z<rgb.Length;z+=4)light+=rgb[z]+rgb[z+1]+rgb[z+2];
                                if(light<96*54*3)darkFrames++;
                                frames++;min=Math.Min(min,light);max=Math.Max(max,light);
                            }
                            if(now!=m){Console.WriteLine("switch,"+prev+","+stamp+","+timer.ElapsedMilliseconds);m=now;handoffs++;}
                            if(stamp!=prev){if(timer.ElapsedMilliseconds-at>80)stalls++;at=timer.ElapsedMilliseconds;}
                            prev=stamp;
                        }
                        Console.WriteLine("handoffs,"+handoffs+",clock-stalls,"+stalls);
                        if(frames>0)Console.WriteLine("samples,"+frames+",dark,"+darkFrames+",min,"+min+",max,"+max);
                        Report(i,"looped");
                    }
                    Call("EndScenes");window.RootVisual=null;
                    if(loop)Console.WriteLine(away.GetField("Last217",Flags).GetValue(null));
                }
                Wait(300);
            }
            Report(i,"closed");
            if((args.Length==3||separate)&&(i==5||i==int.Parse(args[2]))){
                Wait(10000);Report(i,"10s");Wait(50000);Report(i,"60s");
                if(i==int.Parse(args[2])&&i>=30){Wait(120000);Report(i,"180s");}
            }
        }
    }
}
