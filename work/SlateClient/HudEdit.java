package slate.client;
import java.util.*;
import net.minecraft.*;
import static slate.client.Client.*;
import static slate.client.Layout.*;
import static slate.client.Ui.*;
import static org.lwjgl.glfw.GLFW.*;

final class HudEdit {
 final Menu menu;
 final Surface surface=new Surface("hudmenu");
 final Ui ui=new Ui();
 boolean returning;
 int owner=-1;
 final ArrayList<Properties> history=new ArrayList<>();
 int cursor;
 HudEdit(Menu m){menu=m;}
 void enter(){
  if(owner!=profile){owner=profile;history.clear();cursor=-1;clip=List.of();}
  if(!returning){selection.clear();if(menu.selected!=null&&menu.selected.active())selection.add(roots.get(menu.selected));}
  returning=false;sync();save();
 }
 void sync(){
  selection.removeIf(t->!tiles.contains(t)||!t.visible());
  menu.selected=selection.isEmpty()?null:first().mod;menu.dirty=true;
 }
 Tile first(){return selection.iterator().next();}
 boolean belongs(String k){
  String prefix=owner+".";if(!k.startsWith(prefix))return false;
  String name=k.substring(prefix.length());if(name.equals(KEY))return true;
  int dot=name.indexOf('.');if(dot<0)return false;
  try{return Mod.valueOf(name.substring(0,dot)).widget();}catch(Exception bad){return false;}
 }
 void record(){
  if(owner!=profile)return;
  Properties p=new Properties();for(String k:prefs.stringPropertyNames())if(belongs(k))p.put(k,prefs.get(k));
  if(cursor>=0&&history.get(cursor).equals(p))return;
  history.subList(cursor+1,history.size()).clear();history.add(p);
  if(history.size()>128)history.remove(1);
  cursor=history.size()-1;
 }
 void restore(int index){
  cursor=index; prefs.stringPropertyNames().stream().filter(this::belongs).toList().forEach(prefs::remove);
  prefs.putAll(history.get(cursor));for(Mod m:mods)if(m.widget())m.load();
  loadTiles();sync();save();
 }
 record Place(Tile t,int x,int y,double scale){}
 List<Place> origins=List.of();
 double startX,startY;
 List<Place> positions(){return selection.stream().map(t->new Place(t,t.x,t.y,t.size())).toList();}
 boolean mutable(){return !selection.isEmpty()&&selection.stream().noneMatch(t->t.locked);}
 void scale(double value){
  if(!mutable())return;
  if(origins.isEmpty())origins=positions();
  Place p=origins.getFirst();double ratio=value/p.scale;
  for(Place o:origins)ratio=Math.clamp(ratio,.6/o.scale,1.8/o.scale);
  for(Place o:origins){
   o.t.scale(o.scale*ratio);
   if(origins.size()>1)o.t.set(p.x+(o.x-p.x)*ratio,p.y+(o.y-p.y)*ratio);
  }
 }
 void release(){origins=List.of();}
 void drag(double x,double y){
  if(origins.isEmpty())return;
  double dx=x-startX,dy=y-startY;
  if(!held(GLFW_KEY_LEFT_ALT)&&origins.size()==1){
   Place o=origins.getFirst();Tile t=o.t;double gap=6*Surface.scale(),l=o.x+dx,b=o.y+dy;
   for(Tile a:tiles)if(a!=t&&a.visible()){
    if(l<a.x+a.w&&l+t.w>a.x){if(Math.abs(b-a.y-a.h-gap)<gap*2)dy=a.y+a.h+gap-o.y;else if(Math.abs(b+t.h+gap-a.y)<gap*2)dy=a.y-t.h-gap-o.y;}
    if(b<a.y+a.h&&b+t.h>a.y){if(Math.abs(l-a.x-a.w-gap)<gap*2)dx=a.x+a.w+gap-o.x;else if(Math.abs(l+t.w+gap-a.x)<gap*2)dx=a.x-t.w-gap-o.x;}
   }
   int w=menu.sw-t.w,h=menu.sh-t.h;
   dx=Menu.snap(o.x+dx,w)*w-o.x;dy=Menu.snap(o.y+dy,h)*h-o.y;
  }
  for(Place o:origins){dx=Math.clamp(dx,-o.x,Math.max(0,menu.sw-o.x-o.t.w));dy=Math.clamp(dy,-o.y,Math.max(0,menu.sh-o.y-o.t.h));}
  for(Place o:origins)o.t.set(o.x+dx,o.y+dy);
 }
 void press(double x,double y,int button,boolean multi){
  Tile hit=null;
  for(Tile t:tiles)if(t.visible()&&x>=t.x&&x<t.x+t.w&&y>=t.y&&y<t.y+t.h)hit=t;
  if(hit==null){if(!multi)selection.clear();}
  else if(multi||!selection.contains(hit)){
   if(!multi)selection.clear();boolean remove=selection.contains(hit);
   for(Tile t:tiles)if(t.visible()&&(hit==t||hit.group>0&&t.group==hit.group&&!held(GLFW_KEY_LEFT_ALT))){
    if(remove)selection.remove(t);else selection.add(t);
   }
  }
  sync();
  if(button==1){px=x;py=y;open("HUD");}
  else if(hit!=null&&button==0&&mutable()){startX=x;startY=y;origins=positions();menu.drag=first().mod;}
 }
 record Copy(Mod mod,int x,int y,int w,int h,double scale,int group){}
 List<Copy> clip=List.of();
 int cutAt=-1;
 void copy(boolean cut){
  clip=selection.stream().map(t->new Copy(t.mod,t.x,t.y,t.w,t.h,t.size(),t.group)).toList();
  cutAt=cut?cursor+1:-1;
 }
 void hide(){
  for(Tile t:selection){
   if(t.primary){t.hidden=true;t.group=0;}else tiles.remove(t);
   if(tiles.stream().noneMatch(a->a.mod==t.mod&&!a.hidden)){t.mod.on=false;roots.get(t.mod).hidden=false;}
  }
  selection.clear();
 }
 boolean valid(List<Copy> list){
  if(list.isEmpty())return false;int count=tiles.size();
  for(Copy c:list){
   if(!c.mod.widget()||!Double.isFinite(c.scale)||c.scale<.599||c.scale>1.801||c.w<=0||c.h<=0||
    c.mod.solo()&&!mc().method_1542()||c.mod.location()&&mc().method_1555())return false;
   if(c.mod.on&&!roots.get(c.mod).hidden||list.stream().filter(a->a.mod==c.mod).findFirst().get()!=c)count++;
  }
  return count<=MAX;
 }
 int groupId(){int n=1;for(;n<=MAX;n++){int id=n;if(tiles.stream().noneMatch(t->t.group==id))break;}return n;}
 boolean fits(List<Copy> data,int dx,int dy){
  for(Copy c:data){
   int x=c.x+dx,y=c.y+dy;
   if(x<0||y<0||x+c.w>menu.sw||y+c.h>menu.sh)return false;
   if(y+c.h>menu.y&&x<menu.x+735*menu.scale&&x+c.w>menu.x+95*menu.scale)return false;
   for(Tile t:tiles)if(t.visible()&&x<t.x+t.w+5&&x+c.w+5>t.x&&y<t.y+t.h+5&&y+c.h+5>t.y)return false;
  }
  return true;
 }
 void paste(List<Copy> data,boolean cut){
  if(!valid(data))return;
  selection.clear();Map<Integer,Integer> groups=new HashMap<>();
  int dx=26,dy=38;
  if(!cut){
   int step=Math.max(8,(int)(12*Surface.scale()));
   // Search outward as one rigid shape so a copied group keeps its spacing.
   find:for(int r=1;r<=Math.max(menu.sw,menu.sh)/step;r++)for(int side=0;side<4;side++)
    for(int j=0;j<2*r;j++){
     int v=(j%2==0?j/2:-(j+1)/2)*step;
     int a=switch(side){case 0,2->v;case 1->r*step;default->-r*step;};
     int b=switch(side){case 0->r*step;case 2->-r*step;default->v;};
     if(fits(data,a,b)){dx=a;dy=b;break find;}
    }
  }
  for(Copy c:data){
   Tile t=roots.get(c.mod);
   if(c.mod.on&&!t.hidden){t=new Tile(c.mod,false);tiles.add(t);}
   c.mod.on=true;t.hidden=false;t.locked=false;t.w=c.w;t.h=c.h;t.scale(c.scale);
   t.group=c.group==0?0:groups.computeIfAbsent(c.group,k->groupId());
   t.set(c.x+(cut?0:dx),c.y+(cut?0:dy));t.position();selection.add(t);
  }
  cutAt=-1;
 }
 void align(int id,boolean pin){
  int l=menu.sw,r=0,top=menu.sh,b=0;
  for(Tile t:selection){l=Math.min(l,t.x);r=Math.max(r,t.x+t.w);top=Math.min(top,t.y);b=Math.max(b,t.y+t.h);}
  int dx=(menu.sw-r+l)*(id%3)/2-l,dy=(menu.sh-b+top)*(id/3)/2-top;
  if(id>=9){Tile a=first();a.anchor=id;dy=(int)a.base(false)-(id==11?top:b-a.h);}
  for(Tile t:selection){
   if(pin)t.anchor(id,t.x+dx,t.y+dy);
   else t.set(id<3?(menu.sw-t.w)*id/2:t.x,id>=3?(menu.sh-t.h)*(id-3)/2:t.y);
  }
 }
 record Action(String name,String icon,String key,boolean enabled,Runnable run){}
 List<Action> rows=new ArrayList<>();
 String page="";
 int index,left,top;
 double px,py,unit;
 boolean shown;
 static final int WIDTH=242,ROW=MenuRows.HEIGHT;
 void add(String name,String icon,String key,boolean enabled,Runnable run){rows.add(new Action(name,icon,key,enabled,run));}
 void actions(String kind){
  rows=new ArrayList<>();boolean some=!selection.isEmpty(),ok=mutable();
  switch(kind){
   case "Align","Anchor"->{
    String[] options=kind.equals("Align")?new String[]{"Left","Centre","Right","Top","Middle","Bottom"}:new String[]{"Top left","Top centre","Top right","Left edge","Screen centre","Right edge","Bottom left","Bottom centre","Bottom right"};
    for(int i=0;i<options.length;i++){int j=i;add(options[i],kind.equals("Align")?"paint-move":"pin","",ok,()->align(j,kind.equals("Anchor")));}
   }
   case "Group"->{
    add("New group","plus","",ok,()->{int id=groupId();selection.forEach(t->t.group=id);});
    for(int i=1;i<=MAX;i++){int j=i;if(tiles.stream().anyMatch(t->t.group==j))add("Group "+i,"layers","",ok,()->selection.forEach(t->t.group=j));}
    add("Ungroup","unlink","",ok&&selection.stream().anyMatch(t->t.group!=0),()->selection.forEach(t->t.group=0));
    add("Attach to hotbar","panel-top","",ok,()->align(9,true));
    add("Attach to title","file-text","",ok,()->align(10,true));
    add("Attach to subtitle","comment","",ok,()->align(11,true));
   }
   default->{
    add("Settings","settings","E",selection.size()==1,()->{returning=true;menu.tool(first().mod);});
    add("Hide","paint-hidden","H",ok,this::hide);
    add(some&&!ok?"Unlock":"Lock","lock","L",some,()->{for(Tile t:selection){t.locked=ok;if(ok&&t.primary&&t.mod.automatic)t.set(t.x,t.y);}});
    for(String k:new String[]{"Align","Anchor","Group"})add(k,k.equals("Align")?"paint-move":k.equals("Anchor")?"pin":"layers",">",ok,()->open(k));
    add("Copy","copy","C",some,()->copy(false));
    add("Cut","scissors","X",ok,()->{copy(true);hide();});
    add("Paste","clipboard","V",valid(clip),()->paste(clip,cutAt==cursor));
    add("Duplicate","file-plus","D",some&&tiles.size()+selection.size()<=MAX,()->{var old=clip;int cut=cutAt;copy(false);paste(clip,false);clip=old;cutAt=cut;});
    add("Undo","undo","Z",cursor>0,()->restore(cursor-1));
    add("Redo","redo","Shift+Z",cursor+1<history.size(),()->restore(cursor+1));
    add("Undo all","history","",cursor>0,()->restore(0));
    add("Reset position","restore","",ok,()->{for(Tile t:selection){
     t.anchor=-1;if(t.primary){Mod m=t.mod;m.placed=m==Mod.MARK||m.ordinal()<4;m.automatic=!m.placed;m.u=m==Mod.MARK?.985f:.015f;m.v=m==Mod.MARK?.018f:.024f+m.ordinal()*.118f;}
     else t.set(t.mod.x,t.mod.y+t.mod.h+6);
    }});
    add("Reset HUD settings","refresh-cw","R",ok,()->{for(Tile t:selection){
     Mod m=t.mod;for(var opt:m.options)opt.value=opt.initial;
     m.alpha=100;m.style=m.align=0;t.scale(1);if(m==Mod.MARK){plate=84;metrics=7;}
    }});
   }
  }
 }
 void open(String kind){
  prevX=px;prevY=py;
  surface.stamp=null;page=kind;actions(kind);shown=true;index=0;offset=0;
  while(index<rows.size()-1&&!rows.get(index).enabled)index++;
  ui.motion.reset("popup",0);bounds();
 }
 int offset,visible;
 void bounds(){
  unit=Math.min(menu.scale,menu.sh/480.);visible=Math.min(rows.size(),(int)((menu.sh/unit-20)/ROW));
  left=Math.clamp((int)px,2,Math.max(2,menu.sw-(int)Math.ceil(WIDTH*unit)-2));
  top=Math.clamp((int)py,2,Math.max(2,menu.sh-(int)Math.ceil((visible*ROW+12)*unit)-2));
  offset=Math.clamp(offset,0,rows.size()-visible);
 }
 int hit(double x,double y){
  double a=(x-left)/unit,b=(y-top)/unit-6;
  return a<5||a>=WIDTH-5||b<0||b>=visible*ROW?-1:offset+(int)b/ROW;
 }
 void apply(int i){
  if(i<0){shown=false;return;}
  Action a=rows.get(i);if(!a.enabled)return;
  shown=false;a.run.run();sync();if(!shown)save();
 }
 boolean key(int k,int flags){
  if((flags&GLFW_MOD_CONTROL)!=0&&k>=65&&k<=90){
   String key=(k==90&&(flags&GLFW_MOD_SHIFT)!=0?"Shift+":"")+(char)k;
   actions("HUD");shown=false;
   for(int i=0;i<rows.size();i++)if(rows.get(i).key.equals(key)){apply(i);break;}
   return true;
  }
  if(!shown)return false;
  if(k==GLFW_KEY_ESCAPE)shown=false;
  if(k==GLFW_KEY_LEFT||k==GLFW_KEY_BACKSPACE){if(page.equals("HUD"))shown=false;else open("HUD");}
  if(k==GLFW_KEY_ENTER||k==GLFW_KEY_KP_ENTER||k==GLFW_KEY_SPACE||k==GLFW_KEY_RIGHT&&rows.get(index).key.equals(">"))apply(index);
  if(k==GLFW_KEY_UP||k==GLFW_KEY_DOWN||k==GLFW_KEY_TAB){
   for(int n=0;n<rows.size();n++){index=Math.floorMod(index+(k==GLFW_KEY_UP?-1:1),rows.size());if(rows.get(index).enabled)break;}
   offset=Math.clamp(offset,index-visible+1,index);
  }
  return true;
 }
 double prevX,prevY;
 void render(class_332 ctx,double x,double y){
  if(!shown&&page.isEmpty())return;
  ui.motion.begin(System.nanoTime());double a=ui.tween("popup",shown?1:0,Design.DROP);
  if(!shown&&a==0){page="";return;}
  bounds();int hot=hit(x,y);
  if((prevX!=x||prevY!=y)&&hot>=0)index=hot;
  String stamp=page+"|"+index+"|"+a+"|"+offset+"|"+unit;
  if(!ui.moving&&stamp.equals(surface.stamp)){surface.draw(ctx,left,top);return;}
  prevX=x;prevY=y;
  int height=visible*ROW+12;
  var g=surface.begin((int)Math.ceil(WIDTH*unit),(int)Math.ceil(height*unit));
  g.scale(unit,unit);g.translate(0,5*(1-a));ui.start(g,x,y);
  MenuRows.surface(ui,0,0,WIDTH,height);
  for(int i=offset;i<offset+visible;i++){
   var r=rows.get(i);int mid=6+ROW/2+(i-offset)*ROW;
   boolean active=i==index&&r.enabled;
   MenuRows.indicator(ui,"hud"+i,active,6,mid,WIDTH-12);
   int ink=MenuRows.paint(ui,r.icon,r.name,6,mid,WIDTH-12,active,r.enabled,0);
   if(r.key.equals(">"))ui.icon("chevron-right",WIDTH-21,mid,14,ink);
   else if(!r.key.isEmpty()){String s="Ctrl+"+r.key;ui.label(s,WIDTH-16-ui.measure(s,12),mid,12,r.enabled?SUB:ink,false);}
  }
  g.setComposite(java.awt.AlphaComposite.DstIn.derive((float)a));g.setColor(java.awt.Color.WHITE);g.fillRect(0,-6,WIDTH,height+8);
  surface.upload(g);surface.stamp=stamp;surface.draw(ctx,left,top);
 }
}