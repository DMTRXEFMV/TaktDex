package app.tactdeck.panel;
import java.nio.ByteBuffer;

// Only the current frame and a preallocated TFLite buffer cross JNI.
final class Pixels219 {
    static boolean available;
    static {try{System.loadLibrary("tdpixels");available=true;}catch(LinkageError|SecurityException ignored){}}
    static native int fill(byte[] frame,int w,int h,int flip,ByteBuffer out,int dim,float cx,float cy,float a,float b,int face);
    static boolean prepare(HandModel m,ByteBuffer out,int dim,float cx,float cy,float a,float b,boolean face){
        if(!available||m.test!=null||m.frame==null)return false;
        try{return fill(m.frame,m.width,m.height,m.flip?1:0,out,dim,cx,cy,a,b,face?1:0)==1;}
        catch(LinkageError e){available=false;return false;}
    }
}
