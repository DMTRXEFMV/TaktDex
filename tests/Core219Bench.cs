// Framework64 csc /r:System.Web.Extensions.dll /out:build\Core219Bench.exe tests\Core219Bench.cs
// Run once per engine. No access to live conversations.
using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Web.Script.Serialization;
class Core219Bench {
    static object Field(object value,string name){return value.GetType().GetField(name).GetValue(value);}
    static void Main(string[] args){
        bool managed=args.Length>1&&args[1]=="managed";
        Environment.SetEnvironmentVariable("TAKTDEX_MANAGED",managed?"1":null);
        var a=Assembly.LoadFrom(Path.GetFullPath(args[0]));
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
        var core=a.GetType("Core219");
        bool native=core!=null&&(bool)core.GetField("Ready",flags).GetValue(null);
        if(native==managed)throw new Exception("Engine not available");
        var scan=a.GetType("CodexStats").GetMethod("Scan",flags);
        string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"td-cpu-"+Guid.NewGuid().ToString("N"))).FullName;
        var js=new JavaScriptSerializer();
        var rows=new object[10][];
        double[] times=new double[100];
        long cpu=0;
        using(var proc=Process.GetCurrentProcess()){
            try{
                for(int i=0;i<10;i++){
                    string f=Path.Combine(dir,i+".jsonl");
                    File.WriteAllText(f,"{}\n");
                    rows[i]=new object[]{f,js,null};
                }
                for(int j=0;j<110;j++){
                    var t=DateTimeOffset.FromUnixTimeSeconds(1767400000+j).ToString("o");
                    bool run=j%2==0;
                    var record=js.Serialize(new{timestamp=t,type="event_msg",payload=new{type=run?"task_started":"task_complete"}})+"\n"+
                        js.Serialize(new{timestamp=t,type="response_item",payload=new{type="function_call_output",output=new string('x',12288)}})+"\n"+
                        js.Serialize(new{timestamp=t,type="event_msg",payload=new{type="token_count",info=new{model_context_window=250000,last_token_usage=new{total_tokens=j+100}},rate_limits=new{limit_id="codex",secondary=new{used_percent=23.5,window_minutes=10080,resets_at=1767490000}}}})+"\n";
                    foreach(var row in rows)File.AppendAllText((string)row[0],record);
                    if(j==10)cpu=proc.TotalProcessorTime.Ticks;
                    var watch=Stopwatch.StartNew();
                    foreach(var row in rows)row[2]=scan.Invoke(null,row);
                    watch.Stop();
                    if(j>=10)times[j-10]=watch.Elapsed.TotalMilliseconds;
                    foreach(var row in rows){
                        object x=row[2];
                        if(Convert.ToInt64(Field(x,"Used"))!=j+100||Convert.ToInt64(Field(x,"Capacity"))!=250000||
                          (string)Field(x,"Phase")!=(run?"run":"done")||Field(x,"Second")==null)throw new Exception("Mismatch "+j);
                    }
                }
                Array.Sort(times);proc.Refresh();
                Console.WriteLine("{0}: p50={1:F3} p95={2:F3} ms; private={3:F1} MiB, total CPU incl.generate={4} ms; calls={5}",
                  native?"Rust":"C#",times[49],times[94],proc.PrivateMemorySize64/1048576d,(proc.TotalProcessorTime.Ticks-cpu)/10000,
                  core==null?0:core.GetField("Scans",flags).GetValue(null));
            }finally{
                foreach(var row in rows)if(row!=null)File.Delete((string)row[0]);
                Directory.Delete(dir);
            }
        }
    }
}
