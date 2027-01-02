package slate.client;
import java.awt.Color;
import net.minecraft.*;
import static slate.client.Client.*;
import static slate.client.Surface.*;

final class Overlay {
 static final Surface[] surfaces=new Surface[mods.length];
 static final Surface cross=new Surface("reticle");
 static final Ui ui=new Ui();
 static {for(Mod m:mods)surfaces[m.ordinal()]=new Surface("tile"+m.ordinal());}
 static void draw(class_332 g,boolean editing,Mod selected){
  int w=width(),h=height();
  if(w<=0||h<=0)return;
  ui.motion.begin(System.nanoTime());

  long now=System.nanoTime();
  for(int pass=0;pass<2;pass++)for(Mod m:mods){
   if(m.automatic!=(pass==1))continue;
   if(!m.widget())continue;
   Surface s=surfaces[m.ordinal()];
   boolean notice=m==Mod.NOTICE;
   if(!m.active()&&!(notice&&Mod.WARN.on&&Metrics.message.endsWith("% left"))||notice&&!editing&&now>=Metrics.until){
    if(s.texture!=null){s.dispose();if(m==Mod.MARK)ui.motion.reset("markIn",0);}continue;
   }
   if(m==Mod.MARK){watermark(g,s,m,editing,w,h);continue;}
   double focus=ui.motion.to(m.name(),editing&&Layout.selection.contains(Layout.roots.get(m))?1:0,Design.TOGGLE);
   if(s.texture==null||revision[m.ordinal()]!=Metrics.revision||editing||lastFocus[m.ordinal()]!=focus||lastWidth[m.ordinal()]!=w){
    revision[m.ordinal()]=Metrics.revision;lastFocus[m.ordinal()]=focus;lastWidth[m.ordinal()]=w;
    String text=stats(m);
    int[] series=m==Mod.FRAME?Metrics.frames:m==Mod.CLICKGRAPH?Metrics.rates:m==Mod.PING&&m.opt(0)==1?Metrics.pings:null;
    String[] lines=text.split("\n");
    int rows=m==Mod.POTIONS?Math.min(lines.length,m.opt(0)):1;
    boolean items=m==Mod.INV||m==Mod.GEAR;
    int length=items?(m==Mod.INV?192:132):series!=null?194:64;
    for(int i=0;i<rows;i++)length=Math.max(length,Ui.regular.deriveFont(14f).getStringBounds(lines[i],FONT).getBounds().width+44);
    length=Math.min(length,560);
    int height=m==Mod.INV?12+20*(3+m.opt(0)):series!=null?64:30+(rows-1)*20;
    double k=Math.min(scale()*m.scale,Math.min((double)w/length,(double)h/height));
    String stamp=focus+"|"+(m==Mod.POINT?Tools.pointColor():0)+"|"+text+"|"+k+"|"+panels+editing+accent+":"+opacity+":"+m.alpha+":"+m.style+":"+height+":"+(series==null?0:Metrics.revision);
    if(!stamp.equals(s.stamp)){
     m.w=(int)Math.ceil(length*k);m.h=(int)Math.ceil(height*k);
     var d=s.begin(m.w,m.h);d.scale(k,k);ui.g=d;
     int bg=editing?219:opacity*255/100;
     if((panels&&m.style==0)||m.style==1||editing)ui.fill(0,0,length,height,7,new Color(20,20,23,bg));
     if(focus>0)ui.outline(0,0,length,height,7,Ui.blend(Ui.BASE,accent,focus));
     if(!items){
      if(m!=Mod.POTIONS||text.equals("No effects"))ui.icon(m.icon,16,15,16,m==Mod.POINT?Tools.pointColor():accent);
      for(int i=0;i<rows;i++){
       ui.label(lines[i],30,16+20*i,14,0x121214,false);ui.label(lines[i],30,15+20*i,14,Ui.FG,false);
      }
     }
     if(series!=null){
      int ceiling=m==Mod.FRAME?m.opt(0):Math.max(10,java.util.Arrays.stream(series).max().orElse(0));
      for(int i=0;i<series.length;i++){
       double bh=Math.max(1,Math.min(28,28.*series[i]/ceiling));
       ui.rect(8+i*178./series.length,56-bh,178./series.length-.35,bh,0,bh>=28?0xff9977:accent);
      }
     }
     if(!editing&&m.alpha<100){d.setComposite(java.awt.AlphaComposite.DstIn.derive(m.alpha/100f));d.setColor(Color.WHITE);d.fillRect(0,0,length+1,height+1);}
     s.upload(d);s.stamp=stamp;
    }
   }
   if(!m.placed||m.automatic&&overlap(m,w,h)){place(m,w,h);}
   m.x=Math.round(m.u*Math.max(0,w-m.w));m.y=Math.round(m.v*Math.max(0,h-m.h));
   Layout.draw(g,m,s,editing);

  }

  Visual.crosshair(g,editing,cross,ui);
 }
 static final int[] revision=new int[mods.length],lastWidth=new int[mods.length];
 static final double[] lastFocus=new double[mods.length];
 static boolean overlap(Mod m,int w,int h){
  int x=Math.round(m.u*Math.max(0,w-m.w)),y=Math.round(m.v*Math.max(0,h-m.h));
  for(Mod other:mods)if(other!=m&&other.active()&&(!other.automatic||other.ordinal()<m.ordinal())&&surfaces[other.ordinal()].texture!=null&&x<other.x+other.w+2&&x+m.w+2>other.x&&y<other.y+other.h+2&&y+m.h+2>other.y)return true;
  return false;
 }
 static void place(Mod m,int w,int h){
  m.placed=true;
  int gap=(int)Math.ceil(6*scale()),ww=w-m.w,hh=h-m.h;
  for(int col=0;col<3;col++){
   int x=Math.max(0,col==0?gap:col==1?ww-gap:ww/2);
   for(int y=gap;y<=hh;y+=gap){
    boolean fits=true;
    for(Mod other:mods)if(other!=m&&other.active()&&other.placed&&surfaces[other.ordinal()].texture!=null&&(!other.automatic||other.ordinal()<m.ordinal())&&x<other.x+other.w+gap&&x+m.w+gap>other.x&&y<other.y+other.h+gap&&y+m.h+gap>other.y){fits=false;break;}
    if(fits){m.u=Math.min(1,x/(float)Math.max(1,ww));m.v=y/(float)Math.max(1,hh);return;}
   }
  }
 }
 static void nativeIcons(class_332 g,Mod m,int w,int h){
  var pose=g.method_51448();pose.pushMatrix();
  try{
   pose.scale(g.method_51421()/(float)w,g.method_51443()/(float)h);
   pose.translate(m.x,m.y);
   float k=m==Mod.POTIONS?(float)Math.min(m.scale*scale(),m.h/30.):m.w/(m==Mod.INV?192f:132f);
   pose.scale(k,k);
   if(m==Mod.POTIONS){
    int i=0;for(var e:mc().field_1724.method_6026()){
     if(!e.method_5592())continue;if(i>=m.opt(0))break;
     var id=e.method_5579().method_40230();
     if(id.isPresent()){var key=id.get().method_29177();g.method_52706(class_10799.field_56883,class_2960.method_60655(key.method_12836(),"mob_effect/"+key.method_12832()),8,7+20*i,16,16);}i++;
    }
   }else for(int i=0;i<(m==Mod.INV?27+9*m.opt(0):6);i++){
    var stack=m==Mod.INV?mc().field_1724.method_31548().method_5438((i+9)%36):Metrics.gear(i);
    if(stack.method_7960())continue;
    int x=8+i%9*20,y=7+i/9*20;g.method_51427(stack,x,y);g.method_51431(mc().field_1772,stack,x,y);
   }
  }finally{pose.popMatrix();}
 }
 static final java.time.format.DateTimeFormatter TIME=java.time.format.DateTimeFormatter.ofPattern("HH:mm");
 static long refresh;
 static String fps="",ping="",clock="";
 static void watermark(class_332 g,Surface s,Mod m,boolean editing,int w,int h){
  long now=System.nanoTime();
  if(now>=refresh||s.texture==null){
   refresh=now+200000000L;
   fps=mc().method_47599()+" FPS";ping=stats(Mod.PING);clock=java.time.LocalTime.now().format(TIME);
  }
  double focus=ui.motion.to("markFocus",editing&&Layout.selection.contains(Layout.roots.get(m))?1:0,Design.TOGGLE);
  double appear=ui.motion.to("markIn",1,Design.NAV);
  double k=scale()*m.scale;
  String stamp=metrics+"|"+fps+ping+clock+"|"+plate+"|"+accent+"|"+k+"|"+focus+"|"+appear+"|"+w;
  if(!stamp.equals(s.stamp)){
   String[] values={fps,ping,clock},icons={"FPS","PING","CLOCK"};
   int[] widths={0,0,0};
   int len=72;
   var font=Ui.regular.deriveFont(13f);
   for(int i=0;i<3;i++)if((metrics&(1<<i))!=0){
    widths[i]=41+Math.max(i==0?52:i==1?42:34,font.getStringBounds(values[i],FONT).getBounds().width);
    len+=widths[i];
   }
   k=Math.min(k,(double)w/len);
   m.w=(int)Math.ceil(len*k);m.h=(int)Math.ceil(32*k);
   var d=s.begin(m.w,m.h);d.scale(k,k);ui.g=d;
   d.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)appear));
   ui.fill(0,0,len,32,8,new Color(20,20,23,plate*255/100));
   if(focus>0)ui.outline(0,0,len,32,8,Ui.blend(Ui.BASE,accent,focus));
   ui.icon("MARK",17,16,18,accent);ui.label("Slate",31,16,14,Ui.FG,true);
   int x=72;
   for(int i=0;i<3;i++)if(widths[i]>0){
    ui.fill(x,9,1,14,0,new Color(255,255,255,52));
    ui.icon(icons[i],x+17,16,15,Ui.SUB);ui.label(values[i],x+30,16,13,Ui.FG,false);x+=widths[i];
   }
   s.upload(d);s.stamp=stamp;
  }
  if(!m.placed||m.automatic&&overlap(m,w,h))place(m,w,h);
  m.x=Math.round(m.u*Math.max(0,w-m.w));m.y=Math.round(m.v*Math.max(0,h-m.h));
  Layout.draw(g,m,s,editing);
 }
 static final java.awt.font.FontRenderContext FONT=new java.awt.font.FontRenderContext(null,true,true);
}