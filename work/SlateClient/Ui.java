package slate.client;
import java.awt.*;
import java.awt.geom.*;
import java.util.*;
import java.util.function.DoubleConsumer;
import static slate.client.Client.*;

final class Ui {
 static final int FG=Design.color("Ink"),SUB=Design.color("Muted"),DIM=SUB,BASE=Design.color("Paper"),CARD=Design.color("Field"),EDGE=Design.color("FieldLine"),ACTIVE=Design.color("Active"),RAISED=Design.color("Raised");
 static final int BODY=Design.n("Body"),SMALL=Design.n("Caption"),R=Design.n("ControlRadius"),GAP=Design.n("Gap"),ICON=Design.n("IconSize");
 static final Font regular=Design.face("Regular"),bold=Design.face("SemiBold");
 static final BasicStroke stroke=new BasicStroke(Design.n("IconStroke"),1,1);
 static int blend(int a,int b,double v){
  int out=0;for(int i=0;i<24;i+=8)out|=(int)Math.round(((a>>i)&255)*(1-v)+((b>>i)&255)*v)<<i;
  return out;
 }
 final Design.Motion motion=new Design.Motion();
 Rectangle2D pressed;
 double tween(String key,double value,int ms){
  double v=motion.to(key,value,ms);moving|=motion.active;return v;
 }
 static Color c(int rgb){return new Color(rgb);}
 Graphics2D g;
 double mx,my;
 int yOffset;
 record Hit(Rectangle2D area,Runnable click,Runnable right,DoubleConsumer slider,String tip){}
 final ArrayList<Hit> hits=new ArrayList<>();
 boolean moving;
 long hoverStart;
 int tipX,tipY;
 String hint="",prior="";
 void start(Graphics2D graphics,double x,double y){
  g=graphics;mx=x;my=y;hits.clear();moving=false;hint="";
  g.setRenderingHint(RenderingHints.KEY_STROKE_CONTROL,RenderingHints.VALUE_STROKE_PURE);
 }
 double animate(String key,boolean target){double hover=tween("hover:"+key,target?1:0,Design.HOVER);
  return hover+(1-hover)*press(key,target);
 }
 double press(String key,boolean over){
  return tween("down:"+key,over&&pressed!=null&&pressed.contains(mx,my)?1:0,Design.PRESS);
 }
 double selected(String key,boolean on){return tween("selected:"+key,on?1:0,Design.SELECT);}
 void highlight(String key,boolean over,int x,int y,int w,int h){
  double v=animate("hover"+key,over);
  if(v>0)fill(x,y,w,h,R,new Color(255,255,255,(int)(v*11+press("hover"+key,over)*14)));
 }
 void fill(double x,double y,double w,double h,double r,Color color){
  g.setColor(color);g.fill(new RoundRectangle2D.Double(x,y,w,h,2*r,2*r));
 }
 void rect(double x,double y,double w,double h,double r,int rgb){fill(x,y,w,h,r,c(rgb));}
 void outline(double x,double y,double w,double h,double r,int col){
  g.setStroke(new BasicStroke(1));g.setColor(c(col));g.draw(new RoundRectangle2D.Double(x+.5,y+.5,w-1,h-1,r*2,r*2));
 }
 void dot(double x,double y,double r,int col){g.setColor(c(col));g.fill(new Ellipse2D.Double(x-r,y-r,r*2,r*2));}
 void label(String s,double x,double y,int size,int col,boolean strong){
  g.setFont((strong?bold:regular).deriveFont((float)size));g.setColor(c(col));g.drawString(s,(float)x,(float)(y+size*.35));
 }
 int measure(String s,int size){return g.getFontMetrics(regular.deriveFont((float)size)).stringWidth(s);}
 void center(String s,double x,double y,int size,int col){label(s,x-measure(s,size)/2.,y,size,col,false);}
 void path(int col,double... p){
  Path2D line=new Path2D.Double();line.moveTo(p[0],p[1]);
  for(int i=2;i<p.length;i+=2)line.lineTo(p[i],p[i+1]);g.setColor(c(col));g.draw(line);
 }
 void logo(int x,int y){
  var t=g.getTransform();g.translate(x,y);g.scale(.33,.33);
  int[][] coords={{16,28,35,23,84,55,84,73,65,78,16,46},{16,28,53,7,85,25,69,34,53,25,16,46},{84,73,47,94,15,76,31,67,47,76,84,55}};
  for(int k=0;k<3;k++){
   Polygon p=new Polygon();for(int j=0;j<12;j+=2)p.addPoint(coords[k][j],coords[k][j+1]);
   g.setColor(c(k==0?accent:k==1?blend(accent,0xffffff,.68):blend(accent,0xffffff,.2)));g.fill(p);
  }g.setTransform(t);
 }
 void icon(String name,double x,double y,double size,int col){
  var t=g.getTransform();g.translate(x-size/2,y-size/2);g.scale(size/24,size/24);g.setColor(c(col));g.setStroke(stroke);
  Path2D path=Design.vector(name);
  if(path!=null){g.draw(path);g.setTransform(t);return;}
  switch(name){
   case "MARK"->{g.scale(.72,.72);logo(0,0);}
   case "power"->{g.drawArc(3,3,18,18,125,290);path(col,12,2,12,12);}
   case "lock"->{g.drawRoundRect(4,10,16,11,4,4);g.drawArc(7,2,10,15,0,180);}
   case "rain"->{g.drawArc(3,7,8,8,90,180);g.drawArc(7,3,11,11,0,180);g.drawArc(14,7,8,8,-90,180);path(col,7,15,18,15);for(int i=8;i<20;i+=5)path(col,i,18,i-2,22);}
   case "alignLeft","alignRight","alignCentre"->{for(int i=0;i<4;i++){int w=i%2==0?18:11,ax=name.endsWith("Left")?3:name.endsWith("Right")?21-w:12-w/2;path(col,ax,5+i*5,ax+w,5+i*5);}}
   case "FPS"->{g.drawArc(2,4,20,20,-30,240);path(col,12,14,17,9);dot(12,14,1.6,col);}
   case "PING"->{for(int i=0;i<4;i++)path(col,4+i*5,19,4+i*5,16-i*4);}
   case "XYZ"->{g.drawOval(4,4,16,16);g.drawOval(10,10,4,4);for(int i=0;i<4;i++){path(col,12,2,12,5);g.rotate(Math.PI/2,12,12);}}
   case "DIR"->{g.drawOval(2,2,20,20);path(col,7,17,10,10,17,7,14,14,7,17);}

   case "CPS"->{g.drawRoundRect(5,2,14,20,13,13);path(col,12,6,12,10);}
   case "ARMOUR"->path(col,3,6,12,2,21,6,20,15,17,19,12,22,7,19,4,15,3,6);
   case "POTIONS"->path(col,8,3,16,3,14,3,14,10,21,20,3,20,10,10,10,3);
   case "DURABILITY"->{g.drawRoundRect(2,7,18,10,3,3);path(col,22,10,22,14);g.fillRect(5,10,9,4);}
   case "SESSION","CLOCK"->{g.drawOval(3,3,18,18);path(col,12,7,12,12,16,14);}
   case "ZOOM"->{g.drawOval(3,3,14,14);path(col,15,15,21,21);path(col,7,10,13,10);path(col,10,7,10,13);}
   default->{g.drawOval(6,6,12,12);for(int i=0;i<4;i++){path(col,12,2,12,8);g.rotate(Math.PI/2,12,12);}}
  }
  g.setTransform(t);
 }
 boolean hit(double x,double y,double w,double h,String tip,Runnable press,Runnable right,DoubleConsumer slider){
  Rectangle2D r=new Rectangle2D.Double(x,y,w,h);
  if(g.getClip()!=null)r=r.createIntersection(g.getClipBounds());
  if(yOffset!=0)r.setRect(r.getX(),r.getY()+yOffset,r.getWidth(),r.getHeight());
  hits.add(new Hit(r,press,right,slider,tip));
  if(r.contains(mx,my)){hint=tip;return true;}return false;
 }
 void button(String key,String title,int x,int y,int w,int h,String tip,Runnable click){
  boolean over=hit(x,y,w,h,title.equalsIgnoreCase(tip)?"":tip,click,null,null);
  double v=animate("hover"+key,over);
  int face=blend(RAISED,0x343434,v);
  face=blend(face,BASE,.15*press("hover"+key,over));
  rect(x,y,w,h,R,face);outline(x,y,w,h,R,Design.color("ButtonLine"));
  if(title.equals("Remove")){
   icon("trash-2",x+17,y+h*.5,16,0xff8289);center(title,x+w*.5+10,y+h*.5,BODY,0xff8289);
  }else if(key.equals("folder")||key.equals("rescan")||key.equals("apply")){
   icon(key.equals("folder")?"folder":key.equals("rescan")?"refresh-cw":"check",x+17,y+h*.5,16,FG);
   center(title,x+w*.5+10,y+h*.5,BODY,FG);
  }else if(key.equals("done")){icon("check",x+18,y+h*.5,16,accent);center(title,x+w*.5+8,y+h*.5,BODY,FG);}
  else if(key.startsWith("bind")){
   icon("keyboard",x+14,y+h*.5,15,SUB);center(title,x+w*.5+9,y+h*.5,SMALL,FG);
  }else center(title,x+w*.5,y+h*.5,BODY,FG);
 }
 void toggle(String key,int x,int y,boolean on,Runnable change){
  boolean over=hit(x-6,y-6,48,32,"",change,null,null);
  double v=tween("toggle"+key,on?1:0,Design.TOGGLE);
  int w=Design.n("SwitchWidth"),h=Design.n("SwitchHeight");
  double hover=animate("hoverToggle"+key,over);
  rect(x,y,w,h,h*.5,blend(blend(Design.color("SwitchOff"),accent,v),FG,.09*hover+.12*press("hoverToggle"+key,over)));
  dot(x+h*.5+(w-h)*v,y+h*.5,Design.n("Knob")*.5,blend(FG,Design.color("SwitchDot"),v));
 }
 void slider(int x,int y,int w,double value,DoubleConsumer set){
  boolean over=hit(x-6,y-13,w+12,26,"",null,null,a->set.accept(Math.clamp((a-x)/w,0,1)));
  double hot=animate("hoverSlider"+x+"-"+y,over);
  value=tween("slider"+x+"-"+y,value,Design.HOVER);
  rect(x,y-2,w,4,2,0x414145);rect(x,y-2,w*value,4,2,accent);dot(x+w*value,y,6,blend(FG,accent,.26*hot));

 }
 void tooltip(int w,int h){
  // Restart the delay after leaving a target, even on immediate re-entry.
  if(hint.isEmpty()||pressed!=null){
   prior="";hoverStart=0;motion.reset("tooltip",0);return;
  }
  if(!hint.equals(prior)){
   prior=hint;hoverStart=motion.now;motion.reset("tooltip",0);
   tipX=(int)mx+12;tipY=(int)my+16;
  }
  boolean ready=hoverStart==0||motion.now-hoverStart>=Design.HINT_DELAY;
  double a=tween("tooltip",ready?1:0,Design.TIP);
  if(a==0)return;
  int width=measure(prior,SMALL)+24,x=Math.max(4,Math.min(tipX,w-width-8)),y=Math.min(tipY,h-36);
  var old=g.getComposite();g.setComposite(AlphaComposite.SrcOver.derive((float)a));
  rect(x,y,width,28,R,Design.color("Menu"));outline(x,y,width,28,R,Design.color("MenuLine"));label(prior,x+12,y+14,SMALL,FG,false);
  g.setComposite(old);
 }
}