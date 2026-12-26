package app.tactdeck.panel;
import java.nio.*;
import java.util.*;
import org.tensorflow.lite.Interpreter;

/** Local BlazeFace. The optional observer cannot change the presence result. */
final class Presence implements AutoCloseable {
    private final Interpreter net;
    private final ByteBuffer input=ByteBuffer.allocateDirect(128*128*3*4).order(ByteOrder.nativeOrder());
    private final ByteBuffer scores=ByteBuffer.allocateDirect(896*4).order(ByteOrder.nativeOrder());
    private final float[] values=new float[128*128*3];
    private final Map<Integer,Object> output=new HashMap<>();
    Presence(ByteBuffer bytes){
        net=new Interpreter(bytes,new Interpreter.Options().setNumThreads(1).setUseXNNPACK(true));
        output.put(1,scores);
    }
    private float[] boxes;
    private final ByteBuffer bounds=ByteBuffer.allocateDirect(896*16*4).order(ByteOrder.nativeOrder());
    boolean visible(HandModel camera){return visible(camera,null,0);}
    boolean visible(HandModel camera,Owner observer,long now){
        int w=camera.width,h=camera.height,k=0;float scale=Math.max(w,h)/128f;
        input.clear();
        boolean watching=observer!=null&&observer.active();
        if(Pixels219.prepare(camera,input,128,w*.5f,h*.5f,scale,0,true)){
            if(watching)input.asFloatBuffer().get(values);
        }else{
        for(int y=0;y<128;y++)for(int x=0;x<128;x++){
            int ix=(int)((x-63.5f)*scale+w*.5f),iy=(int)((y-63.5f)*scale+h*.5f);
            int c=camera.pixel(ix,iy);
            values[k++]=((c>>16)&255)/127.5f-1;
            values[k++]=((c>>8)&255)/127.5f-1;
            values[k++]=(c&255)/127.5f-1;
        }
        input.asFloatBuffer().put(values);
        }
        input.rewind();scores.clear();
        if(watching){
            if(boxes==null)boxes=new float[896*16];
            bounds.clear();output.put(0,bounds);
        }else{output.remove(0);boxes=null;}
        try{net.runForMultipleInputsOutputs(new Object[]{input},output);}
        catch(RuntimeException e){
            if(!watching)throw e;
            observer.failed();output.remove(0);input.rewind();scores.clear();
            net.runForMultipleInputsOutputs(new Object[]{input},output);
        }
        int best=-1;float top=.42f;
        for(int i=0;i<896;i++)if(scores.getFloat(i*4)>top){top=scores.getFloat(i*4);best=i;}
        long started=watching?System.nanoTime():0;
        if(watching)try{bounds.rewind();bounds.asFloatBuffer().get(boxes);observer.observe(values,boxes,scores,best,now);}
        catch(Exception|LinkageError err){observer.failed();}
        finally{Arrays.fill(boxes,0);observer.spent(System.nanoTime()-started);}
        return best>=0;
    }
    public void close(){net.close();}
}
