using System;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// No local paths, command destinations, clipboard permissions or keys cross the ABI.
internal static class Core219 {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string name,IntPtr file,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
    static extern IntPtr GetProcAddress(IntPtr lib,string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int ScanFn([In] byte[] bytes,UIntPtr n,UIntPtr stop,int phase,[Out] long[] result);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int OpeningFn([In] byte[] bytes,UIntPtr n,UIntPtr stop,long day,long reset,long best,[Out] long[] result);
    static readonly OpeningFn opening;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int SystemFn([In,Out] ulong[] result);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)]
    delegate int FrameFn([MarshalAs(UnmanagedType.LPWStr)] string body,UIntPtr n,[In] byte[] head,UIntPtr m,[Out] byte[] dest,UIntPtr len);
    static readonly ScanFn scan;
    static readonly FrameFn frame;
    static readonly SystemFn sample;
    internal static readonly bool Ready;
    internal static int Scans,Frames;
    [ThreadStatic] static long[] record;
    [ThreadStatic] static byte[] output;
    static Core219(){
        if(!Environment.Is64BitProcess || Environment.GetEnvironmentVariable("TAKTDEX_MANAGED")=="1")return;
        try{
            byte[] data;
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("core219.dll")){
                if(src==null||src.Length>Release.Limit)return;
                using(var reader=new BinaryReader(src))data=reader.ReadBytes((int)src.Length);
            }
            var dir=Directory.CreateDirectory(Path.Combine(Release.Root,"native"));
            var hash=Download.Hash(data);
            string file=Path.Combine(dir.FullName,"core-"+hash+".dll");
            if(!File.Exists(file)){
                string tmp=file+"."+Guid.NewGuid().ToString("N")+".part";
                try{File.WriteAllBytes(tmp,data);File.Move(tmp,file);}
                catch(IOException){if(!File.Exists(file))throw;}
                finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
            using(var s=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(s.Length!=data.Length||Download.Hash(File.ReadAllBytes(file))!=hash)return;
                var dll=LoadLibraryEx(file,IntPtr.Zero,0x800);
                if(dll==IntPtr.Zero)return;
                scan=(ScanFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,"td_scan"),typeof(ScanFn));
                opening=(OpeningFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,"td_opening"),typeof(OpeningFn));
                sample=(SystemFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,"td_system"),typeof(SystemFn));
                frame=(FrameFn)Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,"td_frame"),typeof(FrameFn));
                Ready=true;
            }
        }catch(Exception){Ready=false;}
    }
    static UIntPtr U(int n){return new UIntPtr((uint)n);}
    internal static long[] Scan(byte[] bytes,int n,int stop,bool phase){
        if(!Ready||n<=0||n>bytes.Length||stop<0||stop>n)return null;
        if(record==null)record=new long[16];
        Interlocked.Increment(ref Scans);
        return scan(bytes,U(n),U(stop),phase?1:0,record)==1?record:null;
    }
    internal static long[] Opening(byte[] bytes,int n,int stop,long day,long reset,long best){
        if(!Ready||n<=0||n>bytes.Length||stop<0||stop>n)return null;
        if(record==null)record=new long[16];
        return opening(bytes,U(n),U(stop),day,reset,best,record)==1?record:null;
    }
    internal static bool Metrics(ref ulong idle,ref ulong total,out int cpu,out uint load){
        cpu=0;load=0;
        if(!Ready)return false;
        ulong[] data={idle,total,0,0};
        if(sample(data)!=1)return false;
        idle=data[0];total=data[1];cpu=(int)data[2];load=(uint)data[3];return true;
    }
    internal static bool Send(NetworkStream stream,string body,byte[] prefix){
        if(!Ready||body.Length>2097152)return false;
        int need=prefix.Length+32+3*body.Length;
        var dest=need>98304?new byte[need]:output!=null&&output.Length>=need?output:(output=new byte[Math.Max(8192,need)]);
        int n=frame(body,U(body.Length),prefix,U(prefix.Length),dest,U(dest.Length));
        if(n<=0||n>dest.Length)return false;
        try{stream.Write(dest,0,n);Interlocked.Increment(ref Frames);return true;}
        finally{Array.Clear(dest,0,n);}
    }
}
