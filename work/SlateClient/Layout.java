package slate.client;
import java.util.*;
import net.minecraft.*;
import static slate.client.Client.*;

// Placement is independent of the live module data and cached raster.
final class Layout {
 static final int MAX=64;
 static final ArrayList<Tile> tiles=new ArrayList<>();
 static final EnumMap<Mod,Tile> roots=new EnumMap<>(Mod.class);
 static final LinkedHashSet<Tile> selection=new LinkedHashSet<>();
 static final String KEY="hudTiles";
 static class Tile {
  final Mod mod; final boolean primary;
  boolean locked,hidden;
  int group,anchor=-1,x,y,w,h;
  double u,v,size=1,ox,oy;
  Tile(Mod mod,boolean primary){this.mod=mod;this.primary=primary;}
  double size(){return primary?mod.scale:size;}
  void scale(double n){size=Math.clamp(n,.6,1.8);if(primary)mod.scale=(float)size;}
  boolean visible(){return mod.active()&&!hidden;}
  void set(double left,double top){
   int ww=Math.max(0,Surface.width()-w),hh=Math.max(0,Surface.height()-h);
   u=Math.clamp(left/Math.max(1,ww),0,1);v=Math.clamp(top/Math.max(1,hh),0,1);
   if(primary){mod.automatic=false;mod.placed=true;mod.u=(float)u;mod.v=(float)v;}
   anchor=-1;
  }
  void anchor(int id,double left,double top){
   set(left,top);anchor=id;
   ox=(left-base(true))/Surface.scale();oy=(top-base(false))/Surface.scale();
  }
  double base(boolean horizontal){
   int W=Surface.width(),H=Surface.height();
   if(anchor<9)return horizontal?(W-w)*(anchor%3)*.5:(H-h)*(anchor/3)*.5;
   if(horizontal)return (W-w)*.5;
   double unit=H/(double)Math.max(1,mc().method_22683().method_4502());
   return switch(anchor){case 9->H-24*unit-h;case 10->H*.5-46*unit-h;default->H*.5+26*unit;};
  }
  void position(){
   if(primary){u=mod.u;v=mod.v;w=mod.w;h=mod.h;if(mod.automatic)anchor=-1;}
   else{double k=Math.min(size/mod.scale,Math.min(Surface.width()/(double)mod.w,Surface.height()/(double)mod.h));w=(int)Math.round(mod.w*k);h=(int)Math.round(mod.h*k);}
   int W=Math.max(0,Surface.width()-w),H=Math.max(0,Surface.height()-h);
   x=Math.clamp(Math.round(anchor<0?u*W:base(true)+ox*Surface.scale()),0,W);
   y=Math.clamp(Math.round(anchor<0?v*H:base(false)+oy*Surface.scale()),0,H);
   if(primary){mod.x=x;mod.y=y;}
  }
  String encode(){
   return mod.name()+","+primary+","+locked+","+hidden+","+group+","+anchor+","+ox+","+oy+","+(primary?"0,0,1":u+","+v+","+size);
  }
 }
 static double num(String s,double min,double max){double n=Double.parseDouble(s);if(!Double.isFinite(n)||n<min||n>max)throw new IllegalArgumentException();return n;}
 static void loadTiles(){
  selection.clear();tiles.clear();roots.clear();
  for(Mod m:mods)if(m.widget()){var t=new Tile(m,true);tiles.add(t);roots.put(m,t);}
  String data=prefs.getProperty(profile+"."+KEY,"");
  if(data.length()>20000)data="";
  for(String line:data.split(";"))try{
   String[] p=line.split(",");if(p.length!=11)continue;
   Mod m=Mod.valueOf(p[0]);if(!m.widget())continue;
   boolean main=Boolean.parseBoolean(p[1]);Tile t=new Tile(m,main);
   t.locked=Boolean.parseBoolean(p[2]);t.hidden=Boolean.parseBoolean(p[3]);
   t.group=(int)num(p[4],0,MAX);t.anchor=(int)num(p[5],-1,11);
   t.ox=num(p[6],-65536,65536);t.oy=num(p[7],-65536,65536);
   t.u=num(p[8],0,1);t.v=num(p[9],0,1);t.size=num(p[10],.6,1.8);
   if(main){tiles.set(tiles.indexOf(roots.put(m,t)),t);}else if(tiles.size()<MAX)tiles.add(t);
  }catch(IllegalArgumentException ignored){}
  for(Tile t:tiles)if(t.mod.w>0&&t.mod.h>0)t.position();
 }
 static void store(){
  StringJoiner out=new StringJoiner(";");
  for(Tile t:tiles)if(!t.primary||t.hidden||t.locked||t.anchor>=0||t.group!=0)out.add(t.encode());
  prefs.setProperty(profile+"."+KEY,out.toString());
 }
 static void draw(class_332 g,Mod m,Surface s,boolean editing){
  Tile root=roots.get(m);root.position();
  for(Tile t:tiles)if(t.mod==m&&!t.hidden){
   if(!t.primary)t.position();
   var pose=g.method_51448();pose.pushMatrix();
   try{
    if(!t.primary){
     pose.translate((float)t.x*g.method_51421()/Surface.width(),(float)t.y*g.method_51443()/Surface.height());
     pose.scale(t.w/(float)m.w,t.h/(float)m.h);
     pose.translate(-(float)m.x*g.method_51421()/Surface.width(),-(float)m.y*g.method_51443()/Surface.height());
    }
    s.draw(g,m.x,m.y);
    if(m==Mod.INV||m==Mod.GEAR||m==Mod.POTIONS)Overlay.nativeIcons(g,m,Surface.width(),Surface.height());
   }finally{pose.popMatrix();}
   if(editing&&selection.contains(t)){
    pose.pushMatrix();pose.scale(g.method_51421()/(float)Surface.width(),g.method_51443()/(float)Surface.height());
    int color=0xff000000|(t.locked?0xffbe7a:accent);
    for(int x:new int[]{t.x,t.x+t.w})for(int y:new int[]{t.y,t.y+t.h})g.method_25294(x-2,y-2,x+2,y+2,color);
    pose.popMatrix();
   }
  }
 }
}