using System;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Threading;
using System.Linq;

// Only session totals. No clipboard contents, window names, frames, or device identifiers.
internal static class Performance219 {
    static readonly object gate=new object();
    static readonly Stopwatch clock=Stopwatch.StartNew();
    static long zero,seen=-1,channel=-1,answered=-1,confirmed=-1;
    static int trip=-1;
    static string summary="Готов к замеру",previous="",video="Нет данных",temp="Нет данных";
    static long started=-1,cpu,peak,total;
    static int count,highest,frames,drops;
    internal static volatile bool Running;
    static string latest="Нет замера смены фона";
    internal static void Transition(string scene,int cover,int first){
        if(first<=0||cover<0||first>30000)return;
        lock(gate){
            latest="Фон   /   обложка "+Ms(cover)+"   ·   видео "+Ms(first);
            if(Environment.GetEnvironmentVariable("TAKTDEX_MONITOR_TEST")=="1"){
                try{System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"TaktDex-switch-"+Process.GetCurrentProcess().Id+".csv"),scene+","+cover+","+first+Environment.NewLine);}catch{}
            }
        }
    }
    internal static void BeginRoute(){lock(gate){zero=clock.ElapsedMilliseconds;seen=channel=answered=confirmed=trip=-1;}}
    internal static void Found(){
        lock(gate){if(confirmed>=0)BeginRoute();if(seen<0)seen=clock.ElapsedMilliseconds-zero;}
    }
    internal static void Tunnel(){lock(gate){if(channel<0)channel=clock.ElapsedMilliseconds-zero;}}
    internal static void Panel(){lock(gate){if(answered<0)answered=clock.ElapsedMilliseconds-zero;}}
    internal static string Confirm(int ms){
        lock(gate){
            if(confirmed<0)confirmed=clock.ElapsedMilliseconds-zero;
            trip=ms;return "ok";
        }
    }
    static string Ms(long n){return n<0?"—":n+" мс";}
    static string Route(){
        return "Телефон "+Ms(seen)+"   →   USB "+Ms(channel)+"   →   Панель "+Ms(answered)+"   →   Команда "+Ms(confirmed);
    }
    internal static void Begin(){
        lock(gate){
            if(Running)return;
            using(var p=Process.GetCurrentProcess())cpu=p.TotalProcessorTime.Ticks;
            if(started>=0)previous=summary;
            started=clock.ElapsedMilliseconds;peak=total=count=frames=drops=0;highest=-1000;
            summary="Идёт замер…";temp=video="Нет данных";Running=true;
        }
    }
    internal static void Video(int n,int lost){
        if(!Running||n<=0||n>5000||lost<0||lost>n)return;
        lock(gate){if(Running){frames+=n;drops+=lost;video="Пропущено "+drops+" из "+frames+" кадров";}}
    }
    internal static void Tick(int temperature){
        if(!Running)return;
        lock(gate){
            long time=clock.ElapsedMilliseconds-started;
            using(var p=Process.GetCurrentProcess()){
                long ws=p.WorkingSet64;
                peak=Math.Max(peak,ws);total+=ws;count++;
                double use=(p.TotalProcessorTime.Ticks-cpu)/100.0/Math.Max(time,1)/Environment.ProcessorCount;
                if(temperature>=-500&&temperature<1100)highest=Math.Max(highest,temperature);
                if(highest>-1000)temp="Макс. "+(highest/10.0).ToString("0.#")+" °C";
                summary="CPU "+use.ToString("0.00")+" %   ·   среднее "+(total/count/1048576)+" МиБ   ·   пик "+(peak/1048576)+" МиБ";
            }
            if(time>=60000)Running=false;
        }
    }
    internal static string[] Lines(){
        lock(gate){
            long ms=AwayDesktop.ExitTime;
            return new[]{Running?"Осталось "+Math.Max(0,60-(clock.ElapsedMilliseconds-started)/1000)+" с":started<0?"Последняя минута":"Замер завершён",
                summary,previous==""?"Сравнение появится после второго замера":"Ранее   /   "+previous,
                temp+"    ·    Видео   /   "+video,Route(),
                "Ответ USB "+Ms(trip)+"    ·    Выход заставки ПК "+Ms(ms),
                Core219.Ready?"Rust   /   Codex, метрики, ответы USB":"Резервная обработка C#",
                DeckHost.SyncStatus219(),latest+"    /    "+AwayDesktop.Last217};
        }
    }
    internal static string Json(){
        return new JavaScriptSerializer().Serialize(new{lines=Lines(),running=Running});
    }
}
