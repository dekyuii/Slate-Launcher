package slate.client;
import java.util.*;
import net.minecraft.*;
import static slate.client.Client.*;
import static slate.client.Ui.*;

// Minecraft still owns discovery, compatibility, enabled order and resource reloads.
final class Packs {
 final List<String> active=new ArrayList<>();
 final List<class_3288> entries=new ArrayList<>();
 boolean studio;
 String confirm="",status="";
 void scan(){
  var manager=mc().method_1520();
  manager.method_14445();
  active.clear();
  for(var p:manager.method_14444())active.add(p.method_14463());
  entries.clear();entries.addAll(manager.method_14441());sort();
  confirm="";status="";
 }
 void sort(){entries.sort(Comparator.comparingInt(p->-active.indexOf(p.method_14463())));}
 void apply(Menu menu){
  var manager=mc().method_1520();
  if(active.stream().anyMatch(id->manager.method_14449(id)==null)){status="Pack list changed. Refresh first.";return;}
  manager.method_14447(active);
  mc().field_1690.method_49598(manager);
  menu.navigate(0);menu.notifyUser("Pack order saved");
 }
 boolean fixed(class_3288 p){return p.method_14464()||p.method_14465();}
 void shift(String id,int by){
  int i=active.indexOf(id),j=i+by;
  if(j<0||j>=active.size())return;
  var p=mc().method_1520().method_14449(active.get(j));
  if(p!=null&&!p.method_14465()){Collections.swap(active,i,j);sort();}
 }
 String shorten(Ui ui,String text,int max){
  text=text.replaceAll("[\\r\\n]+"," ");
  if(ui.measure(text,14)<=max)return text;
  int n=Math.min(60,text.length());while(n>1&&ui.measure(text.substring(0,n),14)>max-14)n--;
  return text.substring(0,n)+"…";
 }
 void draw(Menu menu){
  Ui ui=menu.ui;int d=menu.W-830;
  if(menu.W>=790||!status.isEmpty())ui.label(status.isEmpty()?(studio?"Installed Studio exports":"Highest priority first"):status,228,menu.W<790?66:94,13,SUB,false);
  ui.button("folder","Folder",516+d,76,80,35,"Open resource pack folder",()->class_156.method_668().method_60932(mc().method_1479()));
  ui.button("rescan","Refresh",605+d,76,89,35,"Rescan packs and discard pending changes",()->{scan();menu.reset();});
  ui.button("apply","Apply",702+d,76,96,35,"Apply pack order",()->apply(menu));
  var visible=studio?entries.stream().filter(p->p.method_14463().startsWith("file/Slate - ")).toList():entries;
  if(studio&&visible.isEmpty())ui.label("Install a pack from Pack Studio, then refresh.",228,153,13,SUB,false);
  menu.maxScroll=Math.max(0,visible.size()*60-menu.H+144);
  var old=ui.g.getClip();ui.g.clipRect(224,126,580+d,menu.H-148);
  int y=126-(int)menu.scroll;
  for(var p:visible){
   int top=y;y+=60;if(top+54<126||top>=menu.H-22)continue;
   String id=p.method_14463();boolean on=active.contains(id);
   ui.rect(228,top,570+d,54,9,CARD);ui.icon("Resource packs",254,top+27,21,blend(SUB,accent,ui.selected("pack"+id,on)));
   ui.label(shorten(ui,p.method_14457().getString(),325+d),276,top+18,14,FG,true);
   boolean compatible=p.method_14460().method_14437();
   ui.label(compatible?shorten(ui,p.method_14459().getString(),326+d):"Different Minecraft version",276,top+37,13,compatible?SUB:0xffbd83,false);
   if(fixed(p)){ui.label("Managed",716+d,top+27,13,SUB,false);continue;}
   if(on){
    ui.button("up"+id,"",640+d,top+12,31,30,"Raise priority",()->shift(id,1));
    ui.button("dn"+id,"",677+d,top+12,31,30,"Lower priority",()->shift(id,-1));
    ui.icon("up",655+d,top+27,16,FG);ui.icon("down",692+d,top+27,16,FG);
   }
   if(id.equals(confirm)){
    ui.button("confirm","Use anyway",682+d,top+12,100,30,"This pack may not render correctly",()->{active.add(id);confirm="";sort();});
   }else ui.toggle("pack"+id,746+d,top+16,on,()->{
    confirm="";
    if(on)active.remove(id);else if(compatible)active.add(id);else confirm=id;
    sort();
   });
  }
  ui.g.setClip(old);
  menu.fade();
 }
}