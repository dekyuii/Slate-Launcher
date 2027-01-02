package slate.client;

import static slate.client.Client.accent;
import static slate.client.Ui.*;

// All coordinates are logical pixels. x starts at the rounded highlight, not the popup edge.
final class MenuRows {
 static final int HEIGHT=Design.n("RowHeight"), STEP=36, INSET=6, ICON_X=16, TEXT_X=36, SIZE=16, END=12;
 static void surface(Ui ui,int x,int y,int w,int h){
  ui.rect(x,y,w,h,10,Design.color("Menu"));
  ui.outline(x,y,w,h,10,Design.color("MenuLine"));
 }
 static void selected(Ui ui,double x,double mid,int width){
  ui.rect(x,mid-HEIGHT/2,width,HEIGHT,R,ACTIVE);
 }
 static void indicator(Ui ui,String key,boolean selected,double x,double mid,int width){
  double v=ui.selected("indicator:"+key,selected);
  if(v>0)ui.fill(x,mid-HEIGHT/2,width,HEIGHT,R,new java.awt.Color((ACTIVE&0xffffff)|((int)(255*v)<<24),true));
 }
 static void heading(Ui ui,String name,int x,double mid){
  ui.label(name.toUpperCase(java.util.Locale.ROOT),x+9,mid,11,SUB,true);
 }
 static boolean over(Ui ui,int x,int y,int w){
  return ui.mx>=x&&ui.mx<x+w&&ui.my>=y+ui.yOffset-HEIGHT/2&&ui.my<y+ui.yOffset+HEIGHT/2;
 }
 static int paint(Ui ui,String icon,String title,int x,double mid,int width,
                  boolean active,boolean enabled,double hover){
  if(enabled&&hover>0){
   double down=ui.press("row:"+x+":"+title,over(ui,(int)x,(int)mid,width));
   if(down>0)ui.fill(x,mid-HEIGHT/2,width,HEIGHT,R,new java.awt.Color((accent&0xffffff)|((int)(18*down)<<24),true));
  }
  if(hover>0&&enabled)ui.fill(x,mid-HEIGHT/2,width,HEIGHT,R,new java.awt.Color(255,255,255,(int)(hover*11)));
  double amount=ui.selected((icon==null?"nav:":"row:"+x+":")+title,active);
  int ink=!enabled?0x79797d:blend(FG,accent,amount);
  if(icon!=null)ui.icon(icon,x+ICON_X,mid,SIZE,ink);
  ui.label(title,x+TEXT_X,mid,BODY,ink,false);
  return ink;
 }
 static String glyph(String name){
  return switch(name){
   case "Enabled","On"->"power";
   case "Keybind"->"keyboard";
   case "Scale","Size %","Text scale %","Magnification"->"expand";
   case "Background","Background %"->"layers";
   case "Alignment","Horizontal","Width %"->"flip-horizontal";
   case "Position","Manual"->"paint-move";
   case "Opacity","Colour","Accent","White","Red","Lime","Blue","Gold","Rose"->"color-fan";
   case "History","Transition ms","Duration s","Seconds"->"history";
   case "Frame rate","FPS limit","Graph ceiling ms"->"FPS";
   case "Ping"->"PING";
   case "Local time"->"CLOCK";
   case "Dimension","Chunk","Include hotbar"->"box";
   case "Degrees","Rotation"->"rotate-right";
   case "Mouse buttons","Right button"->"CPS";
   case "Percentage","Threshold %","Battery"->"DURABILITY";
   case "Max effects"->"POTIONS";
   case "Distance"->"pin";
   case "Keys shown"->"keyboard";
   case "Shape","Radius","Ring"->"paint-oval";
   case "Outline","Dot"->"square";
   case "Include vertical","Vertical","Height %","Line spacing %","Lower by %"->"flip-vertical";
   case "Density","Amount %","Strength %","Balanced"->"sort";
   case "FOV effects %","Distortion %"->"orbit";
   case "Show precipitation"->"rain";
   case "Brightness %"->"sunlight";
   case "Repeated messages"->"comment";
   case "Updates per second","Responsive"->"refresh-cw";
   case "Preset"->"settings";
   case "Left","Centre","Right"->"align"+name;
   case "Automatic"->"expand";
   case "Global"->"layers";
   case "Off"->"paint-hidden";
   case "Plus"->"plus";
   case "All","Decreased","Minimal"->"paint-grid";
   default->"settings";
  };
 }
}