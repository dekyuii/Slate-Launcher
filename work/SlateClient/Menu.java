package slate.client;
import net.minecraft.*;
import java.awt.Color;
import java.util.*;
import java.util.function.DoubleConsumer;
import static slate.client.Client.*;
import static slate.client.Ui.*;
import static org.lwjgl.glfw.GLFW.*;

public final class Menu extends class_437 {
 static final String[] nav={"Modules","HUD editor","Appearance","Resource packs"};
 static final String[] categories={"All modules","System","World","Input","Gear","View","Social","Utilities","Performance"};

 void tool(Mod m){
  if(m==Mod.PACKS||m==Mod.STUDIO){navigate(3);packs.studio=m==Mod.STUDIO;return;}
  if(m==Mod.SEARCH){category=0;query="";navigate(0);search=true;return;}
  category=Arrays.asList(categories).indexOf(m.category);query="";context=m;navigate(4);tools.open();
 }
 int W,H;
 // Keep existing workspace drawing coordinates. Each surface has its own pixel origin.
 static final int OFFSET=197;
 final class Pane {
  final String id;
  final int minW,minH,maxW,maxH;
  int width,height,left,top,wantedW,wantedH;
  double fx,fy;
  Pane(String id,int minW,int minH,int maxW,int maxH){
   this.id=id;this.minW=minW;this.minH=minH;this.maxW=maxW;this.maxH=maxH;
   wantedW=readGlobal(id+".w",0,0,maxW);wantedH=readGlobal(id+".h",0,0,maxH);
   fx=readGlobal(id+".x",5000,0,10000)/10000.;fy=readGlobal(id+".y",5000,0,10000)/10000.;
  }
  void layout(int ww,int hh,int defaultX,int defaultY,int defaultW,int defaultH){
   width=Math.clamp(wantedW==0?defaultW:wantedW,minW,Math.min(maxW,ww));
   height=Math.clamp(wantedH==0?defaultH:wantedH,minH,Math.min(maxH,hh));
   left=wantedW==0?defaultX:(int)Math.round((ww-width)*fx);
   top=wantedH==0?defaultY:(int)Math.round((hh-height)*fy);
  }
  void remember(int ww,int hh){
   wantedW=width;wantedH=height;
   if(ww>width)fx=(double)left/(ww-width);
   if(hh>height)fy=(double)top/(hh-height);
  }
  void store(){
   prefs.setProperty(id+".w",""+wantedW);prefs.setProperty(id+".h",""+wantedH);
   prefs.setProperty(id+".x",""+Math.round(fx*10000));prefs.setProperty(id+".y",""+Math.round(fy*10000));
  }
  boolean contains(double a,double b){return a>=4&&b>=4&&a<=width-4&&b<=height-4;}
  int edge(double a,double b){
   if(!contains(a,b))return 0;
   boolean corner=(a<=25||a>=width-25)&&(b<=25||b>=height-25);
   int zone=corner?25:16;
   return (a<=zone?1:a>=width-zone?2:0)|(b<=zone?4:b>=height-zone?8:0);
  }
 }
 final Pane side=new Pane("sidebar",184,410,390,960),main=new Pane("workspace",443,300,1440,960);
 final Surface rail=new Surface("sidebar");
 final ArrayList<Ui.Hit> sideHits=new ArrayList<>();
 boolean front=readGlobal("sidebar.front",0,0,1)==1;
 int grip,startX,startY,startW,startH,sx,sy,ww,hh;
 Pane capture;
 double pressX,pressY;
 void storeWindow(){
  prefs.setProperty("sidebar.front",front?"1":"0");side.store();main.store();save();
 }
 void restore(){navigation.reset();
  side.wantedW=side.wantedH=main.wantedW=main.wantedH=0;front=false;
  for(String key:new String[]{"width","height","x","y"})prefs.remove("window."+key);
  storeWindow();notifyUser("Window layout reset");
 }
 void arrange(){
  ww=Math.max(640,(int)Math.floor(sw/scale+1e-6));hh=Math.max(476,(int)Math.floor(sh/scale+1e-6));
  int width=Math.min(ww,readGlobal("window.width",830,640,1440));
  int height=Math.min(hh,readGlobal("window.height",504,476,960));
  int l=(int)Math.round((ww-width)*readGlobal("window.x",5000,0,10000)/10000.);
  int t=(int)Math.round((hh-height)*readGlobal("window.y",5000,0,10000)/10000.);
  side.layout(ww,hh,l,t,205,height);
  main.layout(ww,hh,l+OFFSET,t,width-OFFSET,height);
 }
 void startMove(Pane pane,int action){
  capture=pane;grip=action;startX=pane.left;startY=pane.top;startW=pane.width;startH=pane.height;
 }
 void move(double a,double b){
  Pane p=capture;
  int du=(int)Math.round((a*sw/field_22789-pressX)/scale),dv=(int)Math.round((b*sh/field_22790-pressY)/scale);
  int l=startX,t=startY,r=l+startW,bottom=t+startH;
  if(grip==16){
   l=Math.clamp(l+du,0,ww-startW);t=Math.clamp(t+dv,0,hh-startH);
  }else{
   if((grip&1)!=0)l=Math.clamp(l+du,Math.max(0,r-p.maxW),r-p.minW);
   if((grip&2)!=0)r=Math.clamp(r+du,l+p.minW,Math.min(ww,l+p.maxW));
   if((grip&4)!=0)t=Math.clamp(t+dv,Math.max(0,bottom-p.maxH),bottom-p.minH);
   if((grip&8)!=0)bottom=Math.clamp(bottom+dv,t+p.minH,Math.min(hh,t+p.maxH));
   p.width=r-l;p.height=bottom-t;
  }
  p.left=l;p.top=t;p.remember(ww,hh);dirty=true;
 }
 Pane at(double a,double b){
  boolean overSide=side.contains((a-sx)/scale,(b-sy)/scale);
  boolean overMain=main.contains((a-x)/scale-OFFSET,(b-y)/scale);
  if(overSide&&(!overMain||front))return side;
  return overMain?main:null;
 }
 void handle(int r,int bottom,boolean hover,String id){
  double hot=ui.animate(id,hover);
  ui.g.setStroke(new java.awt.BasicStroke(1.4f,1,1));
  int color=blend(EDGE,accent,hot);
  ui.path(color,r-23,bottom-15,r-15,bottom-23);
  ui.path(color,r-18,bottom-15,r-15,bottom-18);
 }
 final Surface layer=new Surface("workspace");
 final Ui ui=new Ui();
 final Tools tools=new Tools(this);
 final ModuleSettings details=new ModuleSettings(this);
 double scale,scroll,target,mx,my,dx,dy;
 int page,category,x,y,sw,sh,menuX,menuY,maxScroll;
 String query="",popup="";
 Mod binding,drag,selected,context;
 DoubleConsumer slider;
 boolean search,dirty=true;
 long noticeAt;
 boolean closing;
 String notice="",visiblePopup="";

 int keyIndex=-1;
 double lastDropX,lastDropY;

 void notifyUser(String msg){notice=msg;noticeAt=System.nanoTime();ui.motion.reset("notice",0);dirty=true;}
 void reveal(){ui.motion.reset("page",0);dirty=true;}
 public Menu(){super(class_2561.method_43470("Slate"));ui.motion.reset("window",0);}
 public boolean method_25421(){return false;}
 public void method_25432(){if(grip!=0)storeWindow();if(drag!=null||slider!=null)save();hud.surface.dispose();rail.dispose();layer.dispose();super.method_25432();}
 void toggleWindow(){if(closing){closing=false;dirty=true;}else method_25419();}
 public void method_25419(){closing=true;dirty=true;popup="";save();}
 final Packs packs=new Packs();
 void fade(){
  if(maxScroll==0)return;int start=page==3?126:page==0?78:65;
  var clear=new Color(BASE);
  var zero=new Color(BASE,true);
  if(scroll>0){
   ui.g.setPaint(new java.awt.GradientPaint(0,start,clear,0,start+17,zero));
   ui.g.fillRect(224,start,W-250,17);
  }
  if(scroll<maxScroll){
   ui.g.setPaint(new java.awt.GradientPaint(0,H-39,zero,0,H-22,clear));
   ui.g.fillRect(224,H-39,W-250,17);
  }
 }
 void navigate(int tab){
  details.enter();tools.edit=false;popup="";search=false;binding=drag=null;slider=null;
  if(tab==3){packs.studio=false;packs.scan();}reset();
  page=tab;if(tab==1)hud.enter();else if(tab!=4)hud.returning=false;reveal();
 }
 static String bind(Mod m){
  if(m.key==0)return "Bind";
  String s=glfwGetKeyName(m.key,0);
  return s==null?"#"+m.key:s.toUpperCase(Locale.ROOT);
 }
 int viewHeight(){return page==1?66:H;}
 double localX(double x){return (x*Surface.width()/field_22789-this.x)/scale;}
 double localY(double y){return (y*Surface.height()/field_22790-this.y)/scale;}
 public void method_25394(class_332 g,int mouseX,int mouseY,float tick){
  // Release gameplay capture only while Slate owns the active screen.
  if(mc().field_1755==this&&mc().method_1569()){
   if(mc().field_1729.method_1613())mc().field_1729.method_1610();
   long handle=mc().method_22683().method_4490();
   if(glfwGetInputMode(handle,GLFW_CURSOR)!=GLFW_CURSOR_NORMAL)
    glfwSetInputMode(handle,GLFW_CURSOR,GLFW_CURSOR_NORMAL);
  }
  int w=Surface.width(),h=Surface.height();
  if(w<1||h<1)return;
  if(w!=sw||h!=sh){sw=w;sh=h;dirty=true;grip=0;capture=null;popup="";}
  scale=Math.min(Surface.scale(),Math.min(w/(page==1?830.:640.),h/476.));
  if(scale<=0)return;
  if(page!=1)arrange();
  W=page==1?830:main.width+OFFSET;H=main.height;
  int width=(int)Math.ceil((page==1?830:main.width)*scale),height=(int)Math.ceil(viewHeight()*scale);
  long now=System.nanoTime();
  ui.motion.begin(now);
  double open=ui.motion.to("window",closing?0:1,Design.OPEN);
  if(closing&&open==0){super.method_25419();return;}
  double arrival=ui.motion.to("page",1,Design.OPEN);
  int rise=(int)((1-open)*10*scale);
  x=page==1?(w-width)/2:(int)Math.round((main.left-OFFSET)*scale);
  y=(page==1?h-height-6:(int)Math.round(main.top*scale))+rise;
  sx=(int)Math.round(side.left*scale);sy=(int)Math.round(side.top*scale)+rise;
  double a=localX(mouseX),b=localY(mouseY);
  double ax=mouseX*(double)sw/field_22789,ay=mouseY*(double)sh/field_22790;
  Pane hovered=page==1?null:at(ax,ay);
  if(page==4&&tools.pending())dirty=true;
  if(page==1){if(selected!=null&&!selected.active())hud.sync();Overlay.draw(g,true,selected);}
  if(!ui.hint.isEmpty()&&ui.hoverStart!=0&&now-ui.hoverStart>=Design.HINT_DELAY){ui.hoverStart=0;dirty=true;}
  if(dirty||layer.texture==null||ui.motion.active||(!notice.isEmpty()&&now-noticeAt>1900000000L)||ui.moving||a!=mx||b!=my||target!=scroll){
   scroll=ui.motion.to("scroll",target,Design.NAV);
   dirty=ui.motion.active;mx=a;my=b;
   // Reuse the texture during small consecutive resize steps.
   int tw=grip>0&&grip<16?(width+95)/96*96:width;
   int th=grip>0&&grip<16?(height+95)/96*96:height;
   String menu=popup.isEmpty()?visiblePopup:popup;
   boolean profileMenu=Sidebar.popup(menu);
   if(page!=1){
    var left=rail.begin((int)Math.ceil(side.width*scale),(int)Math.ceil(side.height*scale));
    left.scale(scale,scale);
    boolean live=hovered==side&&(popup.isEmpty()||profileMenu);
    ui.start(left,live?(ax-sx)/scale:-1,live?(ay-sy)/scale:-1);
    double hx=ui.mx,hy=ui.my;
    if(profileMenu){ui.mx=ui.my=-1;}
    navigation.render();
    ui.mx=hx;ui.my=hy;
    if(profileMenu)dropdown();
    sideHits.clear();sideHits.addAll(ui.hits);
    if(open<1){
     left.setComposite(java.awt.AlphaComposite.DstIn.derive((float)open));left.setColor(Color.WHITE);
     left.fillRect(0,0,side.width+1,side.height+1);
    }
    rail.upload(left);dirty|=ui.moving;
   }
   var canvas=layer.begin(tw,th);canvas.scale(scale,scale);
   if(page!=1)canvas.translate(-OFFSET,0);
   boolean live=page==1||hovered==main&&popup.isEmpty();
   ui.start(canvas,live?mx:-1,live?my:-1);
   if(page==1)editor();else{
    workspace();var position=canvas.getTransform();
    canvas.translate(0,6*(1-arrival));canvas.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)(.38+.62*arrival)));
    if(page==0)browser();else if(page==3)packs.draw(this);else settings();
    canvas.setTransform(position);canvas.setComposite(java.awt.AlphaComposite.SrcOver);
    if(!notice.isEmpty()){
     double a1=ui.tween("notice",now-noticeAt<1900000000L?1:0,Design.DROP);
     if(a1==0&&now-noticeAt>=1900000000L)notice="";
     int nw=ui.measure(notice,BODY)+48,ny=H-60+(int)((1-a1)*8);
     canvas.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)a1));
     ui.rect((W+196)/2-nw/2,ny,nw,34,9,Design.color("Notice"));ui.outline((W+196)/2-nw/2,ny,nw,34,9,Design.color("NoticeLine"));
     ui.icon("circle-check",(W+234)/2-nw/2,ny+17,16,accent);ui.label(notice,(W+260)/2-nw/2,ny+17,BODY,FG,false);
     canvas.setComposite(java.awt.AlphaComposite.SrcOver);
    }
    if(!menu.isEmpty()){if(!profileMenu){ui.mx=mx;ui.my=my;dropdown();}}else ui.tooltip(W,H);
   }
   if(!error.isEmpty())ui.label(error,226,H-24,12,0xff8289,false);
   if(open<1){
    canvas.setComposite(java.awt.AlphaComposite.DstIn.derive((float)open));canvas.setColor(Color.WHITE);
    canvas.fillRect(0,0,W+1,viewHeight()+1);
   }
   layer.upload(canvas);
  }
  if(page!=1&&!front)navigation.draw(g,open);
  layer.draw(g,page==1?x:x+(int)Math.round(OFFSET*scale),y);
  if(page!=1&&front)navigation.draw(g,open);else if(page==1)hud.render(g,ax,ay);
  if(drag!=null){
   int cx=g.method_51421()/2,cy=g.method_51443()/2;
   g.method_25294(cx,0,cx+1,cy*2,0x77ffffff);g.method_25294(0,cy,cx*2,cy+1,0x77ffffff);
  }
 }
 void panel(int x,int y,int w,int h,int color){
  for(int i=1;i<7;i++)ui.fill(x-i,y-i+2,w+i*2,h+i*2,14+i,new Color(0,0,0,12));
  if(page==4&&x==205)ui.fill(x,y,w,h,Design.n("PanelRadius"),new Color(22,22,23,234));
  else ui.rect(x,y,w,h,Design.n("PanelRadius"),color);
  ui.outline(x,y,w,h,Design.n("PanelRadius"),Design.color("PanelLine"));
 }
 final Sidebar navigation=new Sidebar(this);
 void workspace(){
  panel(205,8,W-213,H-16,BASE);
  handle(W,H,ui.mx>W-28&&ui.my>H-28,"mainGrip");
  if(page==4)details.header();
  else if(page!=0)ui.label(page==3&&packs.studio?"Pack Studio":nav[page],228,43,Design.n("Heading"),FG,true);
  ui.highlight("close",ui.hit(W-58,26,32,32,"Close   Esc",this::method_25419,null,null),W-58,26,32,32);
  ui.icon("close",W-42,42,19,SUB);
 }
 void openPopup(String kind,int focus){
  popup=kind;keyIndex=focus;search=false;binding=null;dirty=true;
 }
 void layout(boolean list,int left){
  int w=Design.n("LayoutWidth"),h=Design.n("LayoutHeight");
  boolean over=ui.hit(left,27,w,h,list?"List view":"Grid view",()->{
   if(grid==list){grid=!list;reset();save();}
  },null,null);
  double v=ui.animate("hoverLayout"+list,over);
  double selected=ui.selected("layout"+list,grid!=list);
  if(selected>0||v>0)ui.rect(left,27,w,h,R,blend(blend(BASE,RAISED,v),ACTIVE,selected));
  int ink=blend(SUB,accent,selected);
  for(int i=0;i<(list?3:4);i++){
   ui.rect(left+8+(list?0:1+8*(i%2)),34+(list?1+5*i:1+8*(i/2)),list?3:6,list?3:6,1,ink);
   if(list)ui.rect(left+13,35.7+i*5,11,1.6,1,ink);
  }
 }
 void browser(){

  boolean show=search||!query.isEmpty();
  double progress=ui.tween("searchWidth",show?1:0,Design.OPEN);
  var composite=ui.g.getComposite();
  if(progress<1){
   ui.g.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)Math.max(0,1-Math.sqrt(progress/2)*280/120)));
   ui.label(category==0?"Modules":categories[category],228,43,Design.n("Heading"),FG,true);

   ui.icon("search",W-154,42,18,FG);
   if(!show){
    ui.highlight("search",ui.hit(W-171,25,34,34,"Search   Ctrl F",()->search=true,null,null),W-171,25,34,34);
    layout(false,W-134);layout(true,W-99);
   }
  }
  if(progress>0){
   int width=34+(int)Math.round((W-328)*progress),left=W-66-width;
   ui.g.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)Math.min(1,Math.sqrt(progress/2)*280/145)));
   var clip=ui.g.getClip();ui.g.clipRect(left,24,width,36);
   ui.rect(left,24,width,36,R,CARD);ui.outline(left,24,width,36,R,blend(EDGE,accent,ui.selected("search",search)));
   ui.icon("search",left+18,42,ICON,SUB);
   ui.icon("close",W-83,42,15,SUB);
   ui.g.clipRect(left+35,24,Math.max(0,width-68),36);
   ui.label(query.isEmpty()?"Search modules":query+(search?"|":""),left+35,42,BODY,query.isEmpty()?DIM:FG,false);
   ui.g.setClip(clip);
   if(show){
    ui.hit(left,24,width,36,"",()->search=true,null,null);
    ui.highlight("clearSearch",ui.hit(W-100,24,34,36,"Close search",this::dismiss,null,null),W-100,24,34,36);
   }
  }
  ui.g.setComposite(composite);
  var list=Arrays.stream(mods).filter(m->(category==0||categories[category].equals(m.category))&&m.searchable().toLowerCase(Locale.ROOT).contains(query.toLowerCase(Locale.ROOT))).toList();
  double enter=ui.tween("results",1,Design.DROP);
  var old=ui.g.getClip();ui.g.clipRect(224,78,W-250,H-100);
  var alpha=ui.g.getComposite();
  ui.g.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)(.42+.58*enter)));
  int top=78-(int)Math.round(scroll)+(int)Math.round(5*(1-enter));
  if(list.isEmpty())ui.center("No matching modules",(W+196)/2,H/2,16,SUB);
  int space=W-260,columns=grid?Math.max(1,(space+GAP)/192):1,base=grid?108:80,gap=GAP;
  int rows=(list.size()+columns-1)/columns;
  for(int i=0;i<list.size();i++){
   int col=i%columns,t=top+i/columns*(base+gap);
   int l=col*(space+gap)/columns,r=(col+1)*(space+gap)/columns-gap;
   if(t+base>=78&&t<H-22)row(list.get(i),228+l,t,r-l,base);
  }
  maxScroll=Math.max(0,rows*(base+gap)-gap-(H-100));
  if(target>maxScroll){target=maxScroll;dirty=true;}
  ui.g.setComposite(alpha);ui.g.setClip(old);fade();
 }
 void reset(){ui.motion.reset("scroll",0);target=scroll=0;ui.motion.reset("results",0);dirty=true;}
 void change(Mod m){if(m.tool()){tool(m);return;}
  if(!m.on&&m.solo()&&!mc().method_1542()){notifyUser("Singleplayer only");return;}
  if(!m.on&&m.location()&&mc().method_1555()){notifyUser("Reduced debug information is enabled");return;}
  m.on=!m.on;save();dirty=true;}
 void dismiss(){query="";search=false;reset();}
 void row(Mod m,int left,int top,int w,int base){
  boolean over=ui.hit(left,top,w,base,m.info,()->tool(m),()->{
   context=m;menuX=(int)Math.clamp(mx,218,W-Design.n("MenuWidth")-22);
   menuY=(int)Math.clamp(my,20,H-132);openPopup("context",0);
  },null);
  double hover=ui.animate("hoverrow"+m,over);
  ui.rect(left,top,w,base,10,blend(blend(CARD,RAISED,.64*hover),BASE,.15*ui.press("hoverrow"+m,over)));
  ui.outline(left,top,w,base,10,blend(EDGE,accent,.23*hover));
  int cx=left+w/2;
  new Artwork(ui.g).draw(m,cx,top+(grid?40:28),grid?48:36);
  int size=ui.measure(m.label,14)>w-18?12:14;
  ui.label(m.label,cx-ui.measure(m.label,size)*.5,top+base-20,size,FG,true);
 }
 final HudEdit hud=new HudEdit(this);
 void back(){navigate(hud.returning?1:0);}
 String[] choices(String kind){
  if(kind.equals("account"))return new String[]{"Profiles","Copy username"};
  if(kind.equals("settings"))return details.entries;
  return kind.equals("profile")?new String[]{profiles[0],profiles[1],profiles[2],"Manage profiles"}:new String[]{"Configure","Edit keybind","Reset settings"};
 }
 void choose(int i){
  String kind=popup;popup="";dirty=true;
  if(kind.equals("settings")){details.action.accept(i);return;}
  if(kind.equals("account")){
   if(i==0)openPopup("profile",profile);
   else{glfwSetClipboardString(mc().method_22683().method_4490(),navigation.username);notifyUser("Username copied");}
   return;
  }
  if(kind.equals("profile")&&i==3){front=false;tool(Mod.PROFILES);return;}
  if(kind.equals("profile")){load(i);save();selected=null;reset();notifyUser(profiles[i]+" profile active");}
  else if(i==2){context.reset();save();notifyUser(context.label+" reset");}
  else{navigate(4);tools.open();if(i==1)binding=context;}
 }
 void settings(){
  maxScroll=Math.max(0,(page==2?470:tools.bottom)-H);
  target=Math.min(target,maxScroll);
  int offset=(int)Math.min(maxScroll,Math.round(scroll));
  var g=ui.g;var clip=g.getClip();var tx=g.getTransform();
  g.clipRect(222,65,W-246,H-84);
  g.translate(0,-offset);ui.yOffset=-offset;
  if(page==4)configure();else appearance();
  ui.yOffset=0;g.setTransform(tx);g.setClip(clip);
  if(maxScroll>0)fade();
 }
 void configure(){details.draw();}
 void dropdown(){
  if(!popup.isEmpty()&&!popup.equals(visiblePopup)){
   visiblePopup=popup;ui.motion.reset("popup",0);
  }
  double k=ui.tween("popup",popup.isEmpty()?0:1,Design.DROP);
  if(k==0&&popup.isEmpty()){visiblePopup="";return;}
  boolean profileMenu=Sidebar.popup(visiblePopup),account=visiblePopup.equals("account");
  String[] options=choices(visiblePopup);
  int row=MenuRows.HEIGHT;
  int left=profileMenu?Sidebar.LEFT:menuX,height=options.length*row+12,top=profileMenu?side.height-Sidebar.FOOT-height-5:Math.clamp(menuY,8,Math.max(8,H-height-8));
  int width=profileMenu?side.width-2*Sidebar.LEFT:Design.n("MenuWidth");
  var g=ui.g;var clip=g.getClip();var alpha=g.getComposite();var tx=g.getTransform();
  g.setComposite(java.awt.AlphaComposite.SrcOver.derive((float)k));
  g.translate(left+width*.5,profileMenu?top+height:top);g.scale(.965+.035*k,.965+.035*k);g.translate(-left-width*.5,profileMenu?-top-height:-top);
  g.clipRect(left-6,top-6,width+12,height+14);
  for(int i=1;i<6;i++)ui.fill(left-i,top-i+2,width+2*i,height+2*i,10+i,new Color(0,0,0,18));
  MenuRows.surface(ui,left,top,width,height);
  if(!popup.isEmpty()){ui.hits.clear();ui.hint="";}
  int old=ui.hits.size();
  for(int i=0;i<options.length;i++){
   int n=i,t=top+6+row*i;
   boolean custom=visiblePopup.equals("settings");
   boolean active=custom?details.checked==i:profileMenu&&!account&&profile==i;
   boolean over=ui.hit(left+6,t,width-12,row,"",()->choose(n),null,null);
   double level=ui.animate("hover"+visiblePopup+i,over);
   if(i==0&&(lastDropX!=ui.mx||lastDropY!=ui.my)){
    lastDropX=ui.mx;lastDropY=ui.my;
    int hovered=(int)Math.floor((ui.my-top-6)/row);
    if(ui.mx>=left+6&&ui.mx<left+width-6&&hovered>=0&&hovered<options.length)keyIndex=hovered;
   }
   boolean focus=keyIndex==i;
   int mid=t+row/2;
   MenuRows.indicator(ui,"popup"+i,active||focus,left+6,mid,width-12);
   String icon=custom?(details.icons==null?MenuRows.glyph(options[i]):details.icons[i]):account?(i==0?"layers":"copy"):profileMenu?(i==3?"settings":new String[]{"person","moon","paint-brush"}[i]):i==0?"settings":i==1?"keyboard":"refresh-cw";
   String label=options[i];
   if(profileMenu)while(label.length()>2&&ui.measure(label,BODY)>width-(active?63:53))label=label.substring(0,label.length()-2)+"â€¦";
   double down=ui.press("hover"+visiblePopup+i,over);
   MenuRows.paint(ui,icon,label,left+6,mid,width-12,active||focus,true,level*.7+down*.3);
   if(account&&i==0)ui.icon("chevron-right",left+width-18,mid,14,SUB);
   if(active)ui.dot(left+width-19,mid,2.5,accent);
  }
  if(popup.isEmpty())ui.hits.subList(old,ui.hits.size()).clear();
  g.setTransform(tx);g.setClip(clip);g.setComposite(alpha);
 }
 void appearance(){
  ui.label("Customise the interface for "+profiles[profile]+".",229,78,14,SUB,false);
  ui.rect(228,108,W-260,154,10,CARD);ui.outline(228,108,W-260,154,10,EDGE);
  ui.icon("color-fan",253,133,16,accent);ui.label("Accent colour",270,133,16,FG,true);
  ui.label(String.format("#%06X",accent),W-112,133,13,SUB,false);
  int[] colors={Design.color("Accent"),0x79adff,0x67d9ce,0x8edd9f,0xffcb7b,0xff927c,0xf596c2,0xe7e7ef};
  for(int i=0;i<colors.length;i++){
   int k=colors[i],cx=260+i*42;
   double ring=ui.selected("color"+i,k==accent); if(ring>0)ui.outline(cx-16,158,32,32,16,blend(CARD,FG,ring));
   ui.hit(cx-16,158,32,32,"",()->{accent=k;save();},null,null);ui.dot(cx,174,12,k);
  }
  for(int i=0;i<W-306;i++)ui.rect(246+i,212,1,18,0,Color.HSBtoRGB(i/(float)(W-306),.48f,1));
  float[] hsb=Color.RGBtoHSB(accent>>16,(accent>>8)&255,accent&255,null);
  if(Math.abs(hsb[1]-.48)<.01&&hsb[2]>.99)ui.outline(242+hsb[0]*(W-306),210,9,22,4,FG);
  ui.hit(246,207,W-306,28,"Choose a custom hue",null,null,x->accent=Color.HSBtoRGB((float)Math.clamp((x-246)/(W-306.),0,1),.48f,1)&0xffffff);
  ui.rect(228,276,W-260,124,10,CARD);ui.outline(228,276,W-260,124,10,EDGE);
  ui.icon("layers",253,305,16,accent);ui.label("HUD backgrounds",270,305,15,FG,true);
  ui.toggle("plates",W-90,295,panels,()->{panels=!panels;save();});
  ui.icon("Appearance",253,365,16,SUB);ui.label("Opacity",270,365,14,SUB,false);ui.label(opacity+"%",W-99,365,14,FG,true);
  ui.slider(360,365,W-492,(opacity-15)/85.,v->opacity=15+(int)Math.round(v*85));
  ui.button("reset","Reset window layout",228,416,156,32,"Restore window size and position",this::restore);
 }
 void editor(){
  panel(96,7,638,50,BASE);
  ui.icon("back",121,32,18,FG);ui.label("Modules",139,32,14,FG,true);
  ui.hit(99,9,109,46,"",()->navigate(0),null,null);
  ui.icon(selected==null?"paint-move":"expand",219,32,16,accent);
  if(selected==null)ui.center("Shift-click to select more  Â·  Right-click for actions",422,32,14,SUB);
  else{
   ui.label(Layout.selection.size()>1?Layout.selection.size()+" selected":selected.label,237,32,14,FG,true);
   if(hud.mutable())ui.slider(375,32,157,(hud.first().size()-.6)/1.2,v->hud.scale(.6+v*1.2));else ui.label("Locked",398,32,13,SUB,false);
   ui.label(Math.round(hud.first().size()*100)+"%",551,32,13,SUB,false);
  }
  ui.button("done","Done",639,16,82,32,"",this::method_25419);
 }
 public boolean method_25402(double a,double b,int button){
  if(closing)return true;
  double u=localX(a),v=localY(b);dirty=true;binding=null;search=false;tools.edit=false;details.focused=false;
  pressX=a*sw/field_22789;pressY=b*sh/field_22790;
  if(page==1&&hud.shown){hud.apply(hud.hit(pressX,pressY));return true;}
  if(page==1&&button==1){hud.press(pressX,pressY,button,false);return true;}
  Pane pane=page==1?null:at(pressX,pressY);
  boolean sidebar=pane==side;
  if(page!=1){
   if(!popup.isEmpty()&&(pane==null||sidebar!=Sidebar.popup(popup))){popup="";return true;}
   if(pane==null)return true;
   front=sidebar;
   if(sidebar){u=(pressX-sx)/scale;v=(pressY-sy)/scale;}
   int edge=pane.edge(sidebar?u:u-OFFSET,v);
   if(popup.isEmpty()&&button==0&&edge!=0){startMove(pane,edge);return true;}
  }
  var hits=sidebar?sideHits:ui.hits;
  for(int i=hits.size()-1;i>=0;i--){
   var hit=hits.get(i);if(!hit.area().contains(u,v))continue;
   ui.pressed=hit.area();
   if(button==1){if(hit.right()==null)continue;hit.right().run();}
   else if(button==0){if(hit.slider()!=null){slider=hit.slider();slider.accept(u);}else hit.click().run();}
   return true;
  }
  if(popup.isEmpty()&&page!=1&&v>=14&&v<65){
   if(button==0)startMove(pane,16);
   else if(button==1)restore();
  }
  popup="";
  if(page==1&&button==0)hud.press(pressX,pressY,button,held(GLFW_KEY_LEFT_SHIFT)||held(GLFW_KEY_RIGHT_SHIFT)||held(GLFW_KEY_LEFT_CONTROL));
  return true;
 }
 static float snap(double value,int span){
  if(span<=0||value<6)return 0;
  if(value>span-6)return 1;
  return Math.abs(value-span*.5)<5?.5f:(float)value/span;
 }
 public boolean method_25403(double a,double b,int button,double ax,double ay){
  if(grip!=0){move(a,b);return true;}
  if(slider!=null){slider.accept(localX(a));dirty=true;}
  if(drag!=null)hud.drag(a*sw/field_22789,b*sh/field_22790);
  return true;
 }
 public boolean method_25406(double a,double b,int button){
  hud.release();ui.pressed=null;dirty=true;if(grip!=0&&button==0){move(a,b);grip=0;capture=null;storeWindow();}
  if(drag!=null||slider!=null){drag=null;slider=null;save();dirty=true;}return true;
 }
 public boolean method_25401(double a,double b,double horizontal,double vertical){
  if(page==1&&hud.shown){hud.offset-=(int)Math.signum(vertical);hud.bounds();return true;}
  if(page!=1&&popup.isEmpty()&&at(a*sw/field_22789,b*sh/field_22790)==side){
   double y=(b*sh/field_22790-sy)/scale;
   if(y>=Sidebar.TOP&&y<navigation.bottom())navigation.wheel(vertical);
   return true;
  }
  if(page!=1&&popup.isEmpty()&&at(a*sw/field_22789,b*sh/field_22790)==main){target=Math.clamp(target-vertical*67,0,maxScroll);dirty=true;}return true;
 }
 public boolean method_25400(char c,int mods){
  if(page==4&&details.focused){details.type(c);return true;}
  if(tools.edit){tools.type(c);return true;}
  if(search&&query.length()<64&&!Character.isISOControl(c)&&ui.measure(query+c,BODY)<213){query+=c;reset();}return true;
 }
 public boolean method_25404(int key,int sc,int flags){
  if(page==1&&hud.key(key,flags))return true;
  dirty=true;
  if(!popup.isEmpty()){
   int count=choices(popup).length;
   switch(key){
    case GLFW_KEY_UP -> keyIndex=Math.floorMod(keyIndex-1,count);
    case GLFW_KEY_DOWN,GLFW_KEY_TAB -> keyIndex=(keyIndex+1)%count;
    case GLFW_KEY_HOME -> keyIndex=0;
    case GLFW_KEY_END -> keyIndex=count-1;
    case GLFW_KEY_ENTER,GLFW_KEY_KP_ENTER,GLFW_KEY_SPACE -> choose(keyIndex);
    case GLFW_KEY_RIGHT -> {if(popup.equals("account")&&keyIndex==0)choose(0);}
    case GLFW_KEY_LEFT -> {if(popup.equals("profile"))openPopup("account",0);}
    case GLFW_KEY_ESCAPE -> {if(popup.equals("profile"))openPopup("account",0);else popup="";}
   }
   return true;
  }
  if(page==4&&binding==null){
   if(key==GLFW_KEY_F&&(flags&GLFW_MOD_CONTROL)!=0){tools.edit=false;details.focused=true;return true;}
   if(!tools.edit&&key==GLFW_KEY_ESCAPE&&(details.focused||!details.filter.isEmpty())){details.clear();return true;}
   if(details.focused){
    if(key==GLFW_KEY_BACKSPACE&&!details.filter.isEmpty()){details.filter=details.filter.substring(0,details.filter.length()-1);reset();}
    if(key==GLFW_KEY_V&&(flags&GLFW_MOD_CONTROL)!=0){
     String clip=glfwGetClipboardString(mc().method_22683().method_4490());
     if(clip!=null)clip.chars().limit(48).forEach(c->details.type((char)c));
    }
    return true;
   }
  }
  if(tools.edit){tools.key(key,flags);return true;}
  if(!search&&binding==null&&key==GLFW_KEY_F&&(flags&GLFW_MOD_CONTROL)!=0){if(page!=0)navigate(0);search=true;return true;}
  if(key==GLFW_KEY_ESCAPE){
   if(binding!=null){binding=null;return true;}
   if(page==4){back();return true;}
   if(page==0&&(search||!query.isEmpty())){dismiss();return true;}
  }
  if(key==GLFW_KEY_RIGHT_SHIFT||key==GLFW_KEY_ESCAPE){method_25419();return true;}
  if(search&&key==GLFW_KEY_V&&(flags&GLFW_MOD_CONTROL)!=0){
   String clip=glfwGetClipboardString(mc().method_22683().method_4490());
   if(clip!=null)for(int i=0;i<Math.min(clip.length(),80);i++)method_25400(clip.charAt(i),flags);
   return true;
  }
  if(binding!=null&&key>=32){
   if(key==GLFW_KEY_DELETE)key=0;
   if(key!=0){String conflict=Tools.conflict(binding,key);if(!conflict.isEmpty()){notifyUser("Already bound Â· "+conflict);return true;}}
   binding.key=key;notifyUser(binding.label+(key==0?" unbound":"  Â·  "+bind(binding)));binding=null;save();
  }else if(search&&key==GLFW_KEY_BACKSPACE&&!query.isEmpty()){query=query.substring(0,query.length()-1);reset();}
  return true;
 }
}