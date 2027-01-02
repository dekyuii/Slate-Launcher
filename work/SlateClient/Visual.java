package slate.client;
import net.minecraft.*;
import java.util.*;
import static slate.client.Client.*;
import static slate.client.Client.Mod.*;

public final class Visual {
 static final Design.Motion ease=new Design.Motion();
 static final IdentityHashMap<Object,Object> values=new IdentityHashMap<>();
 static boolean ready;
 static int signature;
 public static boolean replacesEffects(){
  var c=mc();
  return ready&&POTIONS.on&&c.field_1724!=null&&c.field_1724.method_6026().size()<=POTIONS.opt(0);
 }
 static int zoomLevel;
 static void update(){
  var o=mc().field_1690;
  int sig=profile+1;
  for(Mod m:SETTINGS){sig=sig*31+(m.active()?1:0);for(var v:m.options)sig=sig*31+v.value;}
  if(ready&&signature==sig)return;
  signature=sig;ready=true;values.clear();
  if(LIGHT.active())values.put(o.method_42473(),LIGHT.opt(0)/100.);
  if(PART.active())values.put(o.method_42475(),new class_4066[]{class_4066.field_18197,class_4066.field_18198,class_4066.field_18199}[PART.opt(0)]);
  if(MOTION.active()){values.put(o.method_42454(),MOTION.opt(0)/100.);values.put(o.method_42453(),MOTION.opt(1)/100.);}
  if(CHAT.on){
   values.put(o.method_42554(),CHAT.opt(0)/100.);values.put(o.method_42546(),CHAT.opt(1)/100.);
   values.put(o.method_42556(),CHAT.opt(2)/100.);values.put(o.method_41801(),CHAT.opt(3)/100.);
   values.put(o.method_42550(),CHAT.opt(4)/100.);
  }
 }
 static final Mod[] SETTINGS={LIGHT,PART,MOTION,CHAT};
 public static Object option(Object key){
  if(!ready)return null;
  var c=mc();if(c==null||c.field_1724==null||c.field_1755!=null&&!menuOpen()&&!(c.field_1755 instanceof class_408))return null;
  return values.get(key);
 }
 public static int limit(int old){
  if(mc()==null||mc().field_1724==null)return old;
  int cap=PRESET.on?new int[]{45,90,240}[PRESET.opt(0)]:old;
  if(LIMIT.on&&!mc().method_1569())cap=Math.min(cap,LIMIT.opt(0));
  return Math.min(old,cap);
 }
 public static float fov(float value){
  if(!ready)return value;
  boolean active=zoom();long now=System.nanoTime();
  if(!active)zoomLevel=0;
  if(zoomLevel==0)zoomLevel=ZOOM.opt(0);
  ease.begin(now);
  return (float)(value*ease.to("magnify",active?1./zoomLevel:1,ZOOM.opt(1)));
 }
 public static boolean scroll(double amount){
  if(!zoom()||amount==0)return false;
  zoomLevel=Math.clamp((zoomLevel==0?ZOOM.opt(0):zoomLevel)+(amount>0?1:-1),2,10);return true;
 }
 public static boolean smoothing(){return ready&&SMOOTH.active();}
 public static float bob(){return ready&&BOB.active()?BOB.opt(0)/100f:1;}
 public static boolean weather(){return ready&&WEATHER.active()&&WEATHER.opt(0)==0;}
 public static boolean reticle(){return ready&&CROSS.on&&mc().field_1690.method_31044().method_31034()&&!mc().method_53526().method_53536();}
 public static void hand(class_4587 stack){
  stack.method_22903();
  if(!ready||!HAND.active())return;
  stack.method_46416(HAND.opt(0)*.01f,HAND.opt(1)*.01f,0);
  stack.method_22907(new org.joml.Quaternionf().rotateZ((float)Math.toRadians(HAND.opt(2))));
  float scale=HAND.opt(3)*.01f;stack.method_22905(scale,scale,scale);
 }
 public static void fire(class_4587 stack){
  stack.method_22903();if(ready&&FIRE.active())stack.method_46416(0,-FIRE.opt(0)*.01f,0);
 }
 static void crosshair(class_332 g,boolean editing,Surface cross,Ui ui){
  if(editing)return;
  if(DAMAGE.on&&mc().field_1724.field_6235>0){
   int alpha=Math.min(255,mc().field_1724.field_6235*DAMAGE.opt(0)*255/1000);
   g.method_25294(0,0,g.method_51421(),g.method_51443(),(alpha<<24)|new int[]{0xff435a,0xffab40,accent}[DAMAGE.opt(1)]);
  }
  if(!reticle()||!playing())return;
  int radius=CROSS.opt(1),color=new int[]{accent,0xffffff,0x8cff62,0xff5454}[CROSS.opt(2)];
  int side=(int)Math.round(60*Surface.scale());
  int cooldown=(int)(mc().field_1724.method_7261(0)*14);
  String stamp=side+"/"+radius+"/"+color+"/"+CROSS.opt(0)+"/"+CROSS.opt(3)+"/"+CROSS.opt(4)+"/"+cooldown;
  if(!stamp.equals(cross.stamp)){
   var d=cross.begin(side,side);d.scale(side/60.,side/60.);ui.g=d;
   for(int i=CROSS.opt(4);i>=0;i--){
    int col=i==1?0x101012:color;
    d.setColor(Ui.c(col));d.setStroke(new java.awt.BasicStroke(2+2*i));
    switch(CROSS.opt(0)){
     case 0->{for(int j=0;j<4;j++){ui.path(col,30,28,30,30-radius);d.rotate(Math.PI/2,30,30);}}
     case 1->ui.dot(30,30,radius*.4+i,col);
     case 2->d.drawOval(30-radius,30-radius,2*radius,2*radius);
    }
   }
   if(cooldown<14)ui.rect(23,56,cooldown,2,1,color);
   d.setComposite(java.awt.AlphaComposite.DstIn.derive(CROSS.opt(3)/100f));d.fillRect(0,0,60,60);
   cross.upload(d);cross.stamp=stamp;
  }
  cross.draw(g,(Surface.width()-side)/2,(Surface.height()-side)/2);
 }
}