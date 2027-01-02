package slate.client;
import net.minecraft.*;
import java.awt.*;
import java.awt.image.*;
import java.nio.IntBuffer;
import org.lwjgl.system.MemoryUtil;
import static slate.client.Client.mc;

// One reusable physical-pixel texture per independently changing surface.
final class Surface {
 final class_2960 id;
 class_1043 texture;
 BufferedImage image;
 IntBuffer pixels;
 int w,h;
 String stamp;
 Surface(String name){id=class_2960.method_60655("slate","ui/"+name);}
 static int width(){return mc().method_22683().method_4489();}
 static int height(){return mc().method_22683().method_4506();}
 static double scale(){return Math.clamp(Math.min(width()/1440.,height()/900.),1,3);}
 void dispose(){
  if(texture!=null)mc().method_1531().method_4615(id);
  texture=null;pixels=null;image=null;stamp=null;
 }
 Graphics2D begin(int width,int height){
  if(texture==null||w!=width||h!=height){
   dispose();w=width;h=height;
   image=new BufferedImage(w,h,BufferedImage.TYPE_INT_ARGB);
   texture=new class_1043("Slate",w,h,false);
   mc().method_1531().method_4616(id,texture);
   pixels=MemoryUtil.memIntBuffer(texture.method_4525().method_67769(),w*h);
  }
  Graphics2D g=image.createGraphics();
  g.setComposite(AlphaComposite.Clear);g.fillRect(0,0,w,h);g.setComposite(AlphaComposite.SrcOver);
  g.setRenderingHint(RenderingHints.KEY_ANTIALIASING,RenderingHints.VALUE_ANTIALIAS_ON);
  g.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING,RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
  g.setRenderingHint(RenderingHints.KEY_FRACTIONALMETRICS,RenderingHints.VALUE_FRACTIONALMETRICS_ON);
  return g;
 }
 void upload(Graphics2D g){
  g.dispose();
  int[] argb=((DataBufferInt)image.getRaster().getDataBuffer()).getData();
  for(int i=0;i<argb.length;i++){
   int p=argb[i];pixels.put(i,(p&0xff00ff00)|((p&255)<<16)|((p>>>16)&255));
  }
  texture.method_4524();
 }
 void draw(class_332 ctx,int x,int y){
  var m=ctx.method_51448();m.pushMatrix();
  try{
   m.scale(ctx.method_51421()/(float)width(),ctx.method_51443()/(float)height());
   ctx.method_25290(class_10799.field_56883,id,x,y,0f,0f,w,h,w,h);
  }finally{m.popMatrix();}
 }
}