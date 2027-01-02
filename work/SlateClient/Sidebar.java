package slate.client;

import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.class_155;
import net.minecraft.class_332;
import net.minecraft.class_7532;
import java.awt.*;
import java.awt.geom.*;
import static slate.client.Client.*;
import static slate.client.Ui.*;

final class Sidebar {
 static final int EDGE_INSET=8,LEFT=EDGE_INSET+MenuRows.INSET,TOP=56,FOOT=LEFT+50,ROW=MenuRows.HEIGHT,STEP=ROW,GROUP=28;
 static final int END=TOP+2*GROUP+12*STEP+MenuRows.INSET;
 final Menu menu;
 final Ui ui;
 final String username=mc().method_1548().method_1676();
 final String runtime=FabricLoader.getInstance().getModContainer("fabricloader")
   .map(container->container.getMetadata().getName().replaceFirst("(?i) Loader$",""))
   .orElse("")+" "+class_155.method_16673().comp_4025();
 double position,target;
 int selected=-1,lastHeight;
 Sidebar(Menu menu){this.menu=menu;ui=menu.ui;}
 static boolean popup(String kind){return kind.equals("account")||kind.equals("profile");}
 int bottom(){return menu.side.height-FOOT-MenuRows.INSET;}
 int limit(){return Math.max(0,END-bottom());}
 int row(int n){return TOP+GROUP+n*STEP+(n>=9?GROUP:0);}
 void wheel(double amount){
  target=Math.clamp(target-amount*STEP*1.5,0,limit());
  menu.dirty=true;
 }
 void reset(){position=target=0;selected=-1;ui.motion.reset("sidebarScroll",0);}
 void render(){
  int h=menu.side.height,w=menu.side.width,inner=w-2*LEFT;
  MenuRows.surface(ui,EDGE_INSET,EDGE_INSET,w-2*EDGE_INSET,h-2*EDGE_INSET);
  ui.icon("MARK",LEFT+MenuRows.ICON_X,33,23,FG);
  ui.label("Slate",LEFT+MenuRows.TEXT_X,33,17,FG,true);
  ui.hit(LEFT,14,inner,40,"",()->menu.startMove(menu.side,16),menu::restore,null);
  int active=menu.page==0||menu.page==4?menu.category:menu.page+8;
  if(active!=selected||lastHeight!=h){
   selected=active;lastHeight=h;
   int y=row(active);
   if(y-target<TOP+12)target=y-TOP-12;
   if(y+ROW-target>bottom()-12)target=y+ROW-bottom()+12;
   if(active==0)target=0;
   if(active==9&&bottom()-TOP>=STEP*3+GROUP+12)target=limit();
  }
  target=Math.clamp(target,0,limit());
  position=Math.clamp(ui.tween("sidebarScroll",target,Design.NAV),0,limit());
  var g=ui.g;var old=g.getClip();
  g.clipRect(LEFT,TOP,inner,bottom()-TOP);
  MenuRows.heading(ui,"Modules",LEFT,TOP+13-position);
  MenuRows.heading(ui,"Workspace",LEFT,row(9)-14-position);
  double highlight=ui.tween("nav",row(active),Design.NAV)-position;
  MenuRows.selected(ui,LEFT,highlight+ROW*.5,inner);
  for(int i=0;i<12;i++){
   int tab=i;double y=row(i)-position;
   String title=i<9?Menu.categories[i]:Menu.nav[i-8];
   boolean over=ui.hit(LEFT,y,inner,ROW,"",()->{
    if(tab<9){menu.category=tab;menu.query="";menu.navigate(0);}
    else menu.navigate(tab-8);
   },null,null);
   double v=ui.animate("hovernav"+i,over);
   double center=y+ROW*.5;
   int ink=MenuRows.paint(ui,null,title,LEFT,center,inner,active==i,true,v);
   glyph(i,LEFT+MenuRows.ICON_X,center,ink);
  }
  if(position>0)fade(TOP,inner,true,position);
  if(position<limit())fade(bottom()-14,inner,false,limit()-position);
  g.setClip(old);
  int y=h-FOOT;
  boolean over=ui.hit(LEFT,y,inner,50,"",()->menu.openPopup("account",0),()->menu.openPopup("account",0),null);
  double hover=ui.animate("accountHover",over||popup(menu.popup));
  ui.rect(LEFT,y,inner,50,R,blend(blend(Design.color("Menu"),ACTIVE,hover),accent,.14*ui.press("accountHover",over)));
  fit(username,LEFT+44,y+17,inner-76,BODY,FG,true);
  fit(runtime,LEFT+44,y+33,inner-76,12,SUB,false);
  ui.icon(popup(menu.popup)?"up":"down",w-LEFT-MenuRows.ICON_X,y+25,14,SUB);
  menu.handle(w,h,ui.mx>w-28&&ui.my>h-28,"sideGrip");
 }
 void fit(String text,int x,int y,int width,int size,int color,boolean bold){
  var g=ui.g;var old=g.getTransform();
  int len=g.getFontMetrics((bold?Ui.bold:Ui.regular).deriveFont((float)size)).stringWidth(text);
  double ratio=Math.min(1.,width/(double)Math.max(1,len));
  g.translate(x,y);g.scale(ratio,Math.max(.82,ratio));ui.label(text,0,0,size,color,bold);
  g.setTransform(old);
 }
 void fade(int y,int width,boolean top,double distance){
  Color full=new Color((Design.color("Menu")&0xffffff)|((int)(255*Math.min(1,distance/12))<<24),true);
  Color clear=new Color(Design.color("Menu"),true);
  ui.g.setPaint(new GradientPaint(0,y,top?full:clear,0,y+14,top?clear:full));
  ui.g.fillRect(LEFT,y,width,14);
 }
 void draw(class_332 ctx,double opacity){
  menu.rail.draw(ctx,menu.sx,menu.sy);
  var player=mc().field_1724;
  if(player==null||opacity<=0)return;
  var mat=ctx.method_51448();mat.pushMatrix();
  try{
   mat.scale(ctx.method_51421()/(float)Surface.width(),ctx.method_51443()/(float)Surface.height());
   int x=menu.sx+(int)Math.round((LEFT+6)*menu.scale),y=menu.sy+(int)Math.round((menu.side.height-FOOT+11)*menu.scale);
   class_7532.method_44443(ctx,player.method_52814(),x,y,(int)Math.round(28*menu.scale),((int)Math.round(opacity*255)<<24)|0xffffff);
  }finally{mat.popMatrix();}
 }
 void glyph(int id,double x,double y,int color){
  var g=ui.g;var tx=g.getTransform();var pen=g.getStroke();
  double k=MenuRows.SIZE/24.;g.translate(x-MenuRows.SIZE*.5,y-MenuRows.SIZE*.5);g.scale(k,k);g.setStroke(Ui.stroke);g.setColor(new Color(color));
  switch(id){
   case 0->{for(int i=0;i<4;i++)g.drawRoundRect(3+11*(i%2),3+11*(i/2),7,7,3,3);}
   case 1->{g.drawRoundRect(5,5,14,14,4,4);g.drawRect(9,9,6,6);
    for(int i=0;i<4;i++){for(int j=8;j<=16;j+=4)g.drawLine(j,2,j,5);g.rotate(Math.PI/2,12,12);}}
   case 2->{g.drawOval(2,2,20,20);g.drawOval(8,2,8,20);g.drawLine(2,12,22,12);}
   case 3->{g.drawRoundRect(1,5,22,14,5,5);for(double i=5;i<21;i+=3.5)for(int j=9;j<=12;j+=3)ui.dot(i,j,.85,color);g.drawLine(8,16,16,16);}
   case 4->{Path2D p=new Path2D.Float();p.moveTo(12,2);p.lineTo(21,6);p.curveTo(21,15,20,18,12,22);p.curveTo(4,18,3,15,3,6);p.closePath();g.draw(p);}
   case 5->{g.draw(new CubicCurve2D.Double(1.5,12,7,2,17,2,22.5,12));g.draw(new CubicCurve2D.Double(1.5,12,7,22,17,22,22.5,12));g.drawOval(9,9,6,6);}
   case 6->{g.drawOval(5,3,8,8);g.draw(new CubicCurve2D.Double(2,20,2,12,16,12,16,20));g.drawArc(12,3,7,8,-70,140);g.drawArc(13,14,9,11,0,76);}
   case 7->{Path2D p=new Path2D.Float();p.moveTo(15,3);p.lineTo(12,7);p.lineTo(17,12);p.lineTo(21,8);p.curveTo(22,13,18,16,13,15);p.lineTo(7,21);p.curveTo(4,24,0,20,3,17);p.lineTo(9,11);p.curveTo(8,6,11,2,15,3);p.closePath();g.draw(p);}
   case 8->{g.drawArc(2,4,20,20,-30,240);ui.path(color,3.5,19,20.5,19);g.drawLine(12,14,17,9);ui.dot(12,14,1.6,color);}
   case 9->{g.drawRoundRect(2,3,20,18,5,5);g.drawLine(9,3,9,21);g.drawLine(9,11,22,11);}
   case 10->{Path2D p=new Path2D.Float();p.moveTo(12,2);p.curveTo(26,2,25,17,16,15);p.curveTo(9,13,20,23,11,22);p.curveTo(-1,21,-1,3,12,2);p.closePath();g.draw(p);
    ui.dot(6,13,1.25,color);ui.dot(8,8,1.25,color);ui.dot(13,6,1.25,color);ui.dot(18,9,1.25,color);}
   case 11->{ui.path(color,2,7,12,2,22,7,12,12,2,7);for(int j=12;j<=17;j+=5)ui.path(color,2,j,12,j+5,22,j);}
  }
  g.setTransform(tx);g.setStroke(pen);
 }
}