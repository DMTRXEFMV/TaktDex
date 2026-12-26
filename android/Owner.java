package app.tactdeck.panel;
import android.content.Context;
import android.security.keystore.*;
import android.util.AtomicFile;
import java.io.*;
import java.util.Arrays;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import java.security.KeyStore;

// Optional local experiment. No authority over presence, commands, lock or unlock.
// Three manually approved views. No frames, names or observations on disk.
final class Owner {
    static final int OFF=0, SAME=1, OTHER=2, UNKNOWN=3, EMPTY=4, UNAVAILABLE=5, MANY=6, DARK=7, FAILED=8;
    private static final String ALIAS="taktdex.owner.v1";
    private static final int N=32, DIM=8*8*8;
    private final AtomicFile file;
    private final android.content.SharedPreferences prefs;
    private byte[] enrolled,pending;
    private volatile boolean enabled;
    private int count,hits,previous,observed,ambiguous;
    private long lastFrame, extraMicros;
    synchronized void spent(long ns){extraMicros+=Math.max(0,ns/1000);}
    private long started,last;
    private boolean capture;
    // One trial per approach (>= 1.8 s absence) or explicit next trial. Local session only.
    private int trials,unsure,correct,falseMatch,falseReject,low,multiple,rated,decision;
    private long trialStart,absentSince;
    private final long[] times=new long[64];
    private int timed;
    private void nextTrial(){decision=rated=0;trialStart=absentSince=0;}
    private void clearStats(){
        nextTrial();observed=ambiguous=trials=unsure=correct=falseMatch=falseReject=low=multiple=timed=0;
        extraMicros=0;Arrays.fill(times,0);
    }
    private void record(long now){
        if(pending!=null||enrolled==null&&count>0)return;
        if(state==EMPTY){
            if(absentSince==0)absentSince=now;
            if(now-absentSince>=1800)nextTrial();
            return;
        }
        absentSince=0;
        if(decision!=0)return;
        if(trialStart==0)trialStart=now;
        if(state!=SAME&&state!=OTHER&&now-trialStart<3000)return;
        trials++;decision=state;
        if(state==DARK)low++;
        if(state==MANY)multiple++;
        if(state!=SAME&&state!=OTHER)unsure++;
        else times[timed++%times.length]=Math.max(0,now-trialStart);
    }
    private long percentile(){
        if(timed==0)return -1;
        long[] sorted=Arrays.copyOf(times,Math.min(timed,times.length));
        Arrays.sort(sorted);return sorted[(sorted.length*95-1)/100];
    }
    private int state=OFF;
    // In-memory test instance, with no camera or storage access.
    Owner(){file=null;prefs=null;enabled=true;pending=new byte[3*DIM];capture=true;}
    int testCount(){return count;}
    Owner(Context ctx){
        file=new AtomicFile(new File(ctx.getNoBackupFilesDir(),"owner.v1"));
        prefs=ctx.getSharedPreferences("owner",0);
        enabled=file.getBaseFile().exists()&&prefs.getBoolean("on",false);
    }
    boolean active(){return enabled;}
    private static KeyStore store() throws Exception{
        KeyStore k=KeyStore.getInstance("AndroidKeyStore");k.load(null);return k;
    }
    private static SecretKey key(boolean create)throws Exception{
        KeyStore ks=store();
        if(ks.containsAlias(ALIAS))return (SecretKey)ks.getKey(ALIAS,null);
        if(!create)throw new IOException();
        KeyGenerator g=KeyGenerator.getInstance("AES","AndroidKeyStore");
        g.init(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).build());
        return g.generateKey();
    }
    private void save()throws Exception{
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");c.init(Cipher.ENCRYPT_MODE,key(true));
        byte[] iv=c.getIV(),data=c.doFinal(pending);
        if(iv.length!=12)throw new IOException();
        FileOutputStream out=file.startWrite();
        try{out.write(iv);out.write(data);file.finishWrite(out);}
        catch(Exception e){file.failWrite(out);throw e;}
    }
    private byte[] load()throws Exception{
        byte[] b=file.readFully();
        if(b.length!=3*DIM+28)throw new IOException();
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
        c.init(Cipher.DECRYPT_MODE,key(false),new GCMParameterSpec(128,b,0,12));
        return c.doFinal(b,12,b.length-12);
    }
    private static void wipe(byte[] data){if(data!=null)Arrays.fill(data,(byte)0);}
    synchronized void reset(){
        if(pending!=null&&file!=null)enabled=file.getBaseFile().exists()&&prefs.getBoolean("on",false);
        wipe(pending);wipe(enrolled);enrolled=pending=null;
        nextTrial();capture=false;count=hits=previous=0;last=0;state=enabled?UNAVAILABLE:OFF;
    }
    synchronized boolean command(String cmd,boolean training){
        switch(cmd){
        case "owner:stats":clearStats();return true;
        case "owner:next":if(!enabled||pending!=null)return false;nextTrial();hits=0;state=UNKNOWN;return true;
        case "owner:yes":case "owner:no":
            if(!enabled||rated!=0||(decision!=SAME&&decision!=OTHER))return false;
            if(cmd.equals("owner:yes"))correct++;else if(decision==SAME)falseMatch++;else falseReject++;
            rated=1;return true;
        case "owner:clear":
            reset();enabled=false;state=OFF;prefs.edit().clear().apply();clearStats();
            try{file.delete();store().deleteEntry(ALIAS);if(file.getBaseFile().exists())throw new IOException();}
            catch(Exception e){state=FAILED;return false;}
            return true;
        case "owner:off":reset();enabled=false;state=OFF;prefs.edit().putBoolean("on",false).apply();return true;
        case "owner:on":
            if(!file.getBaseFile().exists())return false;
            reset();enabled=true;state=UNAVAILABLE;prefs.edit().putBoolean("on",true).apply();return true;
        case "owner:start":
            if(!training)return false;
            reset();pending=new byte[DIM*3];enabled=true;state=UNKNOWN;return true;
        case "owner:take":
            if(!training||pending==null||capture)return false;
            capture=true;return true;
        case "owner:cancel":
            reset();enabled=file.getBaseFile().exists()&&prefs.getBoolean("on",false);return true;
        default:return false;
        }
    }
    synchronized String summary(boolean running){
        int status=state==FAILED?FAILED:!enabled?OFF:!running||android.os.SystemClock.elapsedRealtime()-lastFrame>4000?UNAVAILABLE:state;
        return "["+status+","+(file.getBaseFile().exists()?1:0)+","+(pending==null?-1:count)+","+(capture?1:0)+","+observed+","+ambiguous+","+(extraMicros/Math.max(1,observed))+
          ","+trials+","+unsure+","+correct+","+falseMatch+","+falseReject+","+low+","+multiple+","+percentile()+","+decision+","+rated+","+(Pixels219.available?1:0)+"]";
    }
    synchronized boolean enrolling(){return pending!=null;}
    synchronized void failed(){reset();enabled=false;state=FAILED;}
    // Detect separate face clusters in the 16x16 and 8x8 BlazeFace grids.
    static float[] box(int i,float[] raw){
        int side=i<512?16:8,cell=i<512?i/2:(i-512)/6,o=i*16;
        float x=(cell%side+.5f)*128/side,y=(cell/side+.5f)*128/side;
        return new float[]{x+raw[o],y+raw[o+1],raw[o+2],x+raw[o+4],y+raw[o+5],x+raw[o+6],y+raw[o+7]};
    }
    // Eye-aligned, contrast-normalised gradient histograms. No identity model weights.
    static byte[] descriptor(float[] img,float[] b){
        float x=(b[3]+b[5])/2,y=(b[4]+b[6])/2;
        float dx=b[5]-b[3],dy=b[6]-b[4];
        if(dx<0){dx=-dx;dy=-dy;}
        if(dx<9||Math.abs(dy)>dx*.65f||b[2]<26)return null;
        float[] p=new float[N*N],hist=new float[DIM];float sum=0,sq=0;
        for(int j=0;j<N;j++)for(int i=0;i<N;i++){
            float u=(i-15.5f)/15,v=(j-10f)/15;
            float xx=x+dx*u-dy*v,yy=y+dy*u+dx*v;
            if(xx<0||yy<0||xx>=127||yy>=127)return null;
            int k=((int)yy*128+(int)xx)*3;
            float fx=xx-(int)xx,fy=yy-(int)yy;
            float a=(img[k+1]*(1-fx)+img[k+4]*fx)*(1-fy)+(img[k+385]*(1-fx)+img[k+388]*fx)*fy;
            p[j*N+i]=a;sum+=a;sq+=a*a;
        }
        float avg=sum/p.length;
        if(avg<-.79||avg>.87||sq/p.length-avg*avg<.005)return null;
        for(int j=1;j<N-1;j++)for(int i=1;i<N-1;i++){
            int t=j*N+i,offset=(j/4*8+i/4)*8;
            float gx=p[t+1]-p[t-1],gy=p[t+N]-p[t-N];
            double theta=(Math.atan2(gy,gx)+Math.PI)*4/Math.PI;
            int bin=(int)theta;float weight=(float)(theta-bin),mag=(float)Math.hypot(gx,gy);
            hist[offset+(bin&7)]+=mag*(1-weight);hist[offset+((bin+1)&7)]+=mag*weight;
        }
        byte[] out=new byte[DIM];
        for(int k=0;k<DIM;k+=8){
            double norm=.02;
            for(int j=k;j<k+8;j++)norm+=hist[j]*hist[j];
            for(int j=k;j<k+8;j++)out[j]=(byte)Math.round(127*hist[j]/Math.sqrt(norm));
        }
        Arrays.fill(p,0);Arrays.fill(hist,0);return out;
    }
    static double score(byte[] a,byte[] b,int offset){
        double dot=0,s=0,t=0;
        for(int i=0;i<a.length;i++){int x=a[i],y=b[offset+i];dot+=x*y;s+=x*x;t+=y*y;}
        return dot/Math.sqrt(Math.max(1,s*t));
    }
    synchronized void observe(float[] img,float[] raw,java.nio.ByteBuffer scores,int best,long now)throws Exception{
        if(!enabled)return;
        boolean trial=pending==null;
        try{observeFrame(img,raw,scores,best,now);}
        finally{if(trial)record(now);}
    }
    private void observeFrame(float[] img,float[] raw,java.nio.ByteBuffer scores,int best,long now)throws Exception{
        observed++;lastFrame=now;
        boolean take=capture;capture=false;
        if(best<0){state=EMPTY;hits=0;return;}
        float[] b=box(best,raw);
        for(int i=0;i<896;i++)if(i!=best&&scores.getFloat(i*4)>.42f){
            float[] z=box(i,raw);
            if(Math.hypot(b[0]-z[0],b[1]-z[1])>.55*Math.max(b[2],z[2])){state=MANY;hits=0;ambiguous++;return;}
        }
        byte[] v=descriptor(img,b);
        if(v==null||scores.getFloat(best*4)<1.5f){state=DARK;ambiguous++;hits=0;wipe(v);return;}
        try{
            if(pending!=null){
                state=UNKNOWN;
                if(take){
                    if(count>0&&score(v,pending,0)<.59){ambiguous++;return;}
                    System.arraycopy(v,0,pending,count*DIM,DIM);
                    if(++count==3){
                        save();clearStats();enrolled=pending;pending=null;count=0;
                        prefs.edit().putBoolean("on",true).apply();
                    }
                }
                return;
            }
            if(enrolled==null)enrolled=load();
            double match=0;
            for(int i=0;i<3;i++)match=Math.max(match,score(v,enrolled,i*DIM));
            int next=match>=.79?SAME:match<.63?OTHER:UNKNOWN;
            if(hits==0||previous!=next||now-last>1800){started=now;hits=0;}
            previous=next;last=now;hits++;
            state=hits>=2&&now-started>=(next==SAME?650:1800)?next:UNKNOWN;
            if(next==UNKNOWN)ambiguous++;
        }finally{wipe(v);}
    }
}
