package app.tactdeck.panel;
import android.graphics.*;
import java.io.*;

/** A public test portrait and negative fixtures only. Does not open any camera. */
public class PresenceTest {
    public static void main(String[] args) throws Exception{
        System.load(new File("libtensorflowlite_jni.so").getAbsolutePath());
        try(HandModel m=new HandModel(HandModel.read(new FileInputStream("palm_detection_lite.tflite")),
              HandModel.read(new FileInputStream("hand_landmark_lite.tflite")));
            Presence p=new Presence(HandModel.read(new FileInputStream("blaze_face_short_range.tflite")))){
            for(String file:new String[]{"portrait.jpg","cats_and_dogs.jpg","fist.jpg"}){
                Bitmap b=BitmapFactory.decodeFile(file);
                int w=m.width=b.getWidth(),h=m.height=b.getHeight();
                m.test=new int[w*h];b.getPixels(m.test,0,w,0,0,w,h);b.recycle();
                long start=System.nanoTime();
                for(int i=0;i<8;i++)if(p.visible(m)!=file.equals("portrait.jpg"))throw new AssertionError(file);
                long ms=(System.nanoTime()-start)/8000000;
                if(file.equals("portrait.jpg")){
                    Owner o=new Owner();
                    if(!p.visible(m,o,1000)||o.testCount()!=1)throw new AssertionError("Owner sample");
                    long t=System.nanoTime();
                    for(int i=0;i<30;i++)if(!p.visible(m,o,2000+i*720))throw new AssertionError("Presence");
                    System.out.println("Owner with detector ms="+(System.nanoTime()-t)/30000000);
                    float[] blank=new float[128*128*3];
                    if(Owner.descriptor(blank,new float[]{64,64,40,52,54,76,54})!=null)throw new AssertionError("Flat image");
                }
                System.out.println("OK "+file+" ms="+ms);
            }
        }
    }
}
