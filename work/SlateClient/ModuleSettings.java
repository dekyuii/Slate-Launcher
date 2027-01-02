package slate.client;

import java.awt.AlphaComposite;
import java.awt.Color;
import java.util.*;
import java.util.function.IntConsumer;
import static slate.client.Client.*;
import static slate.client.Client.Mod.*;
import static slate.client.Ui.*;

// Per-module controls share the menu's animation clock, input map and popup layer.
final class ModuleSettings {
 final Menu menu;
 final Ui ui;
 String filter="";
 boolean focused;
 String[] entries={},icons={};
 IntConsumer action;
 int checked=-1;
 static final int ROW=MenuRows.STEP;
 ModuleSettings(Menu menu){this.menu=menu;ui=menu.ui;}
 void clear(){focused=false;filter="";menu.reset();}
 void enter(){focused=false;filter="";ui.motion.reset("settingSearch",0);}
 void type(char c){
  if(!Character.isISOControl(c)&&filter.length()<48&&ui.measure(filter+c,BODY)<235){filter+=c;menu.reset();}
 }
 boolean match(String label){return filter.isBlank()||label.toLowerCase(Locale.ROOT).contains(filter.trim().toLowerCase(Locale.ROOT));}
 void popup(int right,int y,String[] names,String[] glyphs,int current,IntConsumer pick){
  entries=names;icons=glyphs;checked=current;action=pick;
  int height=names.length*MenuRows.HEIGHT+12;
  menu.menuX=Math.clamp(right-Design.n("MenuWidth"),218,menu.W-Design.n("MenuWidth")-19);
  menu.menuY=Math.clamp(y+height<menu.H-16?y:y-height-34,16,menu.H-height-16);
  menu.openPopup("settings",Math.max(0,current));
 }
 void iconButton(String id,String icon,int x,String tip,Runnable run){
  boolean over=ui.hit(x-16,26,32,32,tip,run,null,null);
  double v=ui.animate(id,over);
  ui.fill(x-16,26,32,32,7,new Color(255,255,255,(int)(11*v+14*ui.press(id,over))));
  if(icon.equals("more")){for(int i=-1;i<=1;i++)ui.dot(x+i*5.5,42,1.45,blend(SUB,FG,v));}
  else ui.icon(icon,x,42,18,blend(SUB,FG,v));
 }
 void header(){
  Mod m=menu.context;
  int w=menu.W;
  boolean show=focused||!filter.isEmpty();
  double v=ui.tween("settingSearch",show?1:0,Design.OPEN);
  var g=ui.g;var composite=g.getComposite();
  iconButton("settingsBack","back",240,"Back",menu::back);
  if(v<1){
   g.setComposite(AlphaComposite.SrcOver.derive((float)Math.max(0,1-Math.sqrt(v/2)*280/120)));
   ui.icon(m.icon,279,42,20,accent);
   ui.label(m.label,298,42,18,FG,true);
   if(!show)iconButton("settingsFind","search",w-112,"Find a setting   Ctrl F",()->focused=true);
  }
  if(v>0){
   int right=w-96,span=34+(int)Math.round((right-300)*v),left=right-span;
   g.setComposite(AlphaComposite.SrcOver.derive((float)Math.min(1,Math.sqrt(v/2)*280/145)));
   var clip=g.getClip();g.clipRect(left,24,span,36);
   ui.rect(left,25,span,34,R,CARD);ui.outline(left,25,span,34,R,blend(EDGE,accent,ui.selected("moduleSearch",focused)));
   ui.icon("search",left+17,42,16,SUB);ui.icon("close",right-16,42,15,SUB);
   g.clipRect(left+34,25,Math.max(0,span-66),34);
   ui.label(filter.isEmpty()?"Find a setting":filter+(focused?"|":""),left+34,42,BODY,filter.isEmpty()?DIM:FG,false);
   g.setClip(clip);
   if(show){
    ui.hit(left,25,span,34,"",()->focused=true,null,null);
    ui.highlight("clearSettings",ui.hit(right-32,25,32,34,"Clear search",this::clear,null,null),right-32,25,32,34);
   }
  }
  g.setComposite(composite);
  iconButton("settingsMore","more",w-77,"Module actions",()->{
   String[] names=m.widget()?new String[]{"Edit keybind","Edit HUD","Auto-place","Reset settings"}:new String[]{"Edit keybind","Reset settings"};
   String[] glyphs=m.widget()?new String[]{"keyboard","paint-move","expand","refresh-cw"}:new String[]{"keyboard","refresh-cw"};
   popup(w-62,62,names,glyphs,-1,i->{
    clear();
    if(i==0)menu.binding=m;
    else if(i==names.length-1){m.reset();save();menu.tools.open();menu.notifyUser(m.label+" reset");}
    else if(i==1)edit(m);
    else{m.placed=false;m.automatic=true;save();menu.notifyUser("Automatic placement enabled");}
   });
  });
 }
 void edit(Mod m){
  if(!m.on)menu.change(m);
  if(m.active()){menu.selected=m;menu.navigate(1);}
  else menu.notifyUser(m.compatibility());
 }
 interface Control{void draw(int l,int r,int center);}
 record Line(String name,Control control){}
 final class Group {
  final String name;
  final ArrayList<Line> lines=new ArrayList<>();
  Group(String title){name=title;}
  void add(String label,Control fn){add(label,"",fn);}
  void add(String label,String keywords,Control fn){
   if(match(name+" "+label+" "+keywords))lines.add(new Line(label,fn));
  }
  void toggle(String title,boolean state,Runnable fn){
   add(title,(l,r,y)->{
    int x=l-MenuRows.TEXT_X;
    ui.hit(x,y-16,r+MenuRows.END-x,MenuRows.HEIGHT,"",fn,null,null);
    ui.toggle("detail"+menu.context+title,r-36,y-10,state,fn);
   });
  }
  void slider(String title,int value,int min,int max,String suffix,IntConsumer update){
   add(title,(l,r,y)->{
    int x=Math.max(l+ui.measure(title,BODY)+14,r-125);
    ui.slider(x,y,r-50-x,(value-min)/(double)(max-min),f->update.accept(min+(int)Math.round(f*(max-min))));
    ui.label(value+suffix,r-ui.measure(value+suffix,SMALL),y,SMALL,FG,false);
   });
  }
  void select(String title,int value,String[] names,IntConsumer update){
   add(title,String.join(" ",names),(l,r,y)->{
    int x=l-MenuRows.TEXT_X;
    int anchor=y+ui.yOffset+17;
    boolean over=ui.hit(x,y-16,r+MenuRows.END-x,MenuRows.HEIGHT,"",()->popup(r,anchor,names,null,value,n->{update.accept(n);save();}),null,null);
    double hover=ui.animate("pick"+title,over);
    ui.label(names[value],r-21-ui.measure(names[value],BODY),y,BODY,blend(SUB,accent,hover),false);
    ui.icon("down",r-7,y,14,blend(SUB,accent,hover));
   });
  }
  void option(Mod m,int n){
   var o=m.options[n];
   if(o.choices!=null)select(o.name,o.value,o.choices,i->o.value=i);
   else if(o.max==1)toggle(o.name,o.value==1,()->{o.value=1-o.value;save();});
   else slider(o.name,o.value,o.min,o.max,"",i->o.value=i);
  }
  int paint(int x,int y,int width){
   if(lines.isEmpty())return y;
   MenuRows.heading(ui,name,x,y+11);
   int top=y+27;
   for(int i=0;i<lines.size();i++){
    Line line=lines.get(i);
    int center=top+ROW*i+ROW/2;
    // Each inline control owns its feedback. Inert labels never light up.
    double v=0;
    MenuRows.paint(ui,MenuRows.glyph(line.name),line.name,x,center,width,false,true,v);
    line.control.draw(x+MenuRows.TEXT_X,x+width-MenuRows.END,center);
   }
   return top+lines.size()*ROW+14;
  }
 }
 void inline(String key,String label,int right,int y,String tip,Runnable fn){
  int width=ui.measure(label,BODY);
  boolean over=ui.hit(right-Math.max(84,width+18),y-14,Math.max(84,width+18),28,label.equalsIgnoreCase(tip)?"":tip,fn,null,null);
  double v=ui.animate("inline"+key,over);
  if(key.startsWith("key")){
   ui.rect(right-width-16,y-11,width+16,22,5,blend(RAISED,ACTIVE,v));
   ui.label(label,right-width-8,y,BODY,label.equals("Press key")?accent:FG,false);
  }else{
   ui.label(label,right-width-21,y,BODY,blend(SUB,accent,v),false);
   ui.icon("chevron-right",right-7,y,14,blend(SUB,accent,v));
  }
 }
 void draw(){
  Mod m=menu.context;
  int space=menu.W-260;
  boolean wide=space>=554;
  int gap=22,col=wide?(space-gap)/2:space;
  Group main=new Group(m.tool()?"Shortcut":"General");
  if(!m.tool())main.toggle("Enabled",m.on,()->menu.change(m));
  main.add("Keybind","shortcut keyboard",(l,r,y)->inline("key",menu.binding==m?"Press key":Menu.bind(m),r,y,"Delete clears the binding",()->menu.binding=m));
  Group options=new Group(m==MARK?"Metrics":m.category.equals("View")?"Appearance":"Options");
  if(m==MARK){
   String[] names={"Frame rate","Ping","Local time"};
   for(int i=0;i<3;i++){
    int bit=1<<i;options.toggle(names[i],(metrics&bit)!=0,()->{metrics^=bit;save();});
   }
  }
  for(int i=0;i<m.options.length;i++)options.option(m,i);
  Group hud=new Group("HUD layout");
  if(m.widget()){
   hud.slider("Scale",Math.round(m.scale*100),60,180,"%",i->m.scale=i/100f);
   if(m==MARK)hud.slider("Background",plate,0,100,"%",i->plate=i);
   else{
    hud.slider("Opacity",m.alpha,10,100,"%",i->m.alpha=i);
    hud.select("Background",m.style,new String[]{"Global","On","Off"},i->m.style=i);
   }
   int pos=m.automatic?0:m.u<.02?1:m.u>.98?3:Math.abs(m.u-.5)<.01?2:4;
   hud.select("Alignment",pos,new String[]{"Automatic","Left","Centre","Right","Manual"},i->{
    Layout.roots.get(m).anchor=-1;m.placed=i!=0;m.automatic=i==0;
    if(i>0&&i<4)m.u=i==1?.015f:i==2?.5f:.985f;
   });
   hud.add("Position","edit hud move",(l,r,y)->inline("editHud","Edit HUD",r,y,"Reposition this widget",()->edit(m)));
  }
  boolean extra=m==BINDS||m==POINT||m==FILTER||m==COUNT||m.tool();
  boolean actions=extra&&(match(m.searchable())||m==BINDS&&Arrays.stream(mods).anyMatch(n->match(n.label)));
  if((main.lines.isEmpty()&&options.lines.isEmpty())||(m.widget()?hud.lines.isEmpty():main.lines.isEmpty()||options.lines.isEmpty()))col=space;
  // Keep a useful slider travel distance when a translated or long label takes more space.
  for(Group group:List.of(options,hud))for(Line line:group.lines)
   if(ui.measure(line.name,BODY)+MenuRows.TEXT_X+MenuRows.END+115>col)col=space;
  int y=99;
  ui.label(m.info,237,76,BODY,SUB,false);
  int left=main.paint(228,y,col);
  boolean paired=wide&&col<space;
  int rightX=paired?228+col+gap:228;
  int next=paired?y:left;
  int rightWidth=paired?space-col-gap:col;
  if(m.widget()){
   left=options.paint(228,left,col);
   next=hud.paint(rightX,paired?y:left,rightWidth);
  }else next=options.paint(rightX,next,rightWidth);
  int end=Math.max(left,next);
  if(end==y&&!filter.isEmpty()&&!actions)ui.center("No matching settings",228+space/2,end+22,BODY,SUB);
  end+=end==y&&!actions?51:4;
  ui.icon("info",245,end+8,16,DIM);ui.label(m.compatibility(),263,end+8,SMALL,DIM,false);
  end+=31;
  if(actions)menu.tools.draw(m,end);
  else if(menu.tools.bottom!=end+24){menu.tools.bottom=end+24;menu.dirty=true;}
 }
}