package app.tactdeck.panel;
import java.nio.*;
import java.util.Arrays;
import java.util.Random;
public final class Pixels219Test {
    public static void main(String[] args) throws Exception{
        System.load(new java.io.File("libtdpixels.so").getAbsolutePath());
        int w=640,h=480;
        byte[] raw=new byte[w*h*3/2];new Random(4).nextBytes(raw);
        for(int dim:new int[]{128,192,224}){
            ByteBuffer dst=ByteBuffer.allocateDirect(dim*dim*12).order(ByteOrder.nativeOrder());
            float[] rgb=new float[dim*dim*3];
            boolean face=dim==128;
            float a=face?5:1.75f,b=face?0:.15f;
            int k=0;
            for(int flip=0;flip<2;flip++){
                k=0;
                for(int y=0;y<dim;y++){
                    float u=.5f-dim*.5f,v=y+u,xx=w/2+a*u-b*v,yy=h/2+b*u+a*v;
                    for(int x=0;x<dim;x++,xx+=a,yy+=b){
                        int ix=(int)xx,iy=(int)yy;
                        int color=ix<0||iy<0||ix>=w||iy>=h?0:HandModel.sample(raw,w,h,flip!=0,ix,iy);
                        for(int c=16;c>=0;c-=8)rgb[k++]=((color>>c)&255)/(face?127.5f:255f)-(face?1:0);
                    }
                }
                if(Pixels219.fill(raw,w,h,flip,dst,dim,w/2,h/2,a,b,face?1:0)!=1)throw new AssertionError("JNI");
                float[] copy=new float[rgb.length];dst.asFloatBuffer().get(copy);
                if(!Arrays.equals(rgb,copy))throw new AssertionError("mismatch "+dim);
            }
            if(Pixels219.fill(new byte[8],w,h,1,dst,dim,w/2,h/2,a,b,face?1:0)!=0)throw new AssertionError("size");
            long t=System.nanoTime();
            for(int i=0;i<100;i++)Pixels219.fill(raw,w,h,1,dst,dim,w/2,h/2,a,b,face?1:0);
            System.out.println("OK "+dim+" exact both orientations, Rust us/frame "+(System.nanoTime()-t)/100000);
        }
    }
}
