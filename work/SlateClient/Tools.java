package slate.client;
import net.minecraft.*;
import static slate.client.Client.*;
import static slate.client.Client.Mod.*;
import static slate.client.Ui.*;
import static org.lwjgl.glfw.GLFW.*;
import java.util.*;
import java.io.*;
import java.nio.file.*;
import java.time.LocalTime;
import java.util.concurrent.CompletableFuture;
import java.awt.image.BufferedImage;

public final class Tools{
 final Menu menu;
 final Ui ui;
 int bottom=300,shot;
 boolean edit,confirm;
 String input="";
 List<Path> images=List.of();
 CompletableFuture<BufferedImage> picture;
 BufferedImage preview;
 static String previous="";
 static long lastChat;
 static final Path transfers=Path.of("config","slate-profiles");
 public interface ChatAccess{List<class_303> slateLines();}
 Tools(Menu menu){this.menu=menu;ui=menu.ui;}
 static void reset(){previous="";lastChat=0;Visual.ready=false;}
 public static class_2561 decorate(class_2561 line){
  if(mc().field_1724==null||!(FILTER.on||STAMP.on||MENTION.on))return line;
  String text=line.getString().toLowerCase(Locale.ROOT);
  long time=System.nanoTime();
  if(FILTER.on){
   for(String part:FILTER.text.toLowerCase(Locale.ROOT).split(","))if(!part.isBlank()&&text.contains(part.trim()))return null;
   if(FILTER.opt(0)==1&&text.equals(previous)&&time-lastChat<5000000000L)return null;
   lastChat=time;previous=text;
  }
  boolean mention=MENTION.on&&text.contains(mc().field_1724.method_7334().getName().toLowerCase(Locale.ROOT));
  String prefix=(STAMP.on?"["+LocalTime.now().format(STAMP.opt(0)==1?Metrics.longTime:Metrics.shortTime)+"] ":"")+(mention?"@ ":"");
  if(mention)Metrics.notice("Mention in chat");
  return prefix.isEmpty()?line:class_2561.method_43470("").method_10852(class_2561.method_43470(prefix).method_54663(mention?accent:SUB)).method_10852(line);
 }
 static String conflict(Mod m,int key){
  if(key==0)return "";
  if(key==GLFW_KEY_RIGHT_SHIFT)return "Slate menu";
  for(Mod n:mods)if(n!=m&&n.key==key)return n.label;
  for(var k:mc().field_1690.field_1839)if(k.method_1417(key,0))return class_2561.method_43471(k.method_1431()).getString();
  return "";
 }
 static String scope(){
  var srv=mc().method_1576();
  if(srv==null||!mc().method_1542()||mc().method_1555())return "";
  return profile+".locations."+UUID.nameUUIDFromBytes(srv.method_27050(class_5218.field_24188).toAbsolutePath().normalize().toString().getBytes(java.nio.charset.StandardCharsets.UTF_8))+"."+Metrics.dimension()+".";
 }
 record Point(String name,int x,int y,int z,int color){}
 static Point point(int i){
  String value=prefs.getProperty(scope()+i,"");if(value.isEmpty())return null;
  try{var p=value.split(";",5);return new Point(p[4],Integer.parseInt(p[0]),Integer.parseInt(p[1]),Integer.parseInt(p[2]),Integer.parseInt(p[3]));}catch(RuntimeException ex){return null;}
 }
 static int pointColor(){Point p=point(readGlobal(scope()+"active",0,0,19));return p==null?accent:p.color;}
 static String distance(){
  Point q=point(readGlobal(scope()+"active",0,0,19));
  if(q==null)return "No active waypoint";
  var p=mc().field_1724;
  return q.name+"   "+q.x+" "+q.y+" "+q.z+(POINT.opt(0)==0?"":"   "+Math.round(Math.hypot(Math.hypot(q.x-p.method_23317(),q.z-p.method_23321()),q.y-p.method_23318()))+" m");
 }
 void addPoint(){
  if(scope().isEmpty()){menu.notifyUser("Singleplayer only");return;}
  var p=mc().field_1724;
  for(int i=0;i<20;i++)if(point(i)==null){
   int color=new int[]{accent,0x79adff,0xffcb7b,0xff927c}[POINT.opt(1)];
   prefs.setProperty(scope()+i,(int)Math.floor(p.method_23317())+";"+(int)Math.floor(p.method_23318())+";"+(int)Math.floor(p.method_23321())+";"+color+";"+(input.isBlank()?"Point "+(i+1):input));
   prefs.setProperty(scope()+"active",""+i);POINT.on=true;input="";save();menu.notifyUser("Location saved");return;
  }menu.notifyUser("20 locations per dimension");
 }
 void open(){
  edit=false;confirm=false;input=switch(menu.context){case FILTER->FILTER.text;case PROFILES->profiles[profile];default->"";};
  bottom=300;
  if(menu.context==SHOTS){
   Path dir=mc().field_1697.toPath().resolve("screenshots");shot=0;
   try(var files=Files.list(dir)){images=files.filter(f->Files.isRegularFile(f,LinkOption.NOFOLLOW_LINKS)&&f.toString().toLowerCase(Locale.ROOT).endsWith(".png")).sorted(Comparator.<Path,Boolean>comparing(f->prefs.containsKey("star."+f.getFileName())).thenComparing(Comparator.naturalOrder()).reversed()).toList();}
   catch(IOException ex){images=List.of();}
   image(0);
  }
 }
 void image(int by){
  preview=null;if(images.isEmpty())return;
  shot=Math.floorMod(shot+by,images.size());Path file=images.get(shot);
  picture=CompletableFuture.supplyAsync(()->{
   try(var in=javax.imageio.ImageIO.createImageInputStream(file.toFile())){
    var reader=javax.imageio.ImageIO.getImageReadersByFormatName("png").next();
    try{reader.setInput(in);int w=reader.getWidth(0),h=reader.getHeight(0);
     if(w>16384||h>16384||w<=0||h<=0)return null;
     var param=reader.getDefaultReadParam();int k=Math.max(1,Math.max(w,h)/760);param.setSourceSubsampling(k,k,0,0);return reader.read(0,param);
    }finally{reader.dispose();}
   }catch(Exception e){return null;}
  });
 }
 boolean pending(){if(picture==null||!picture.isDone())return false;preview=picture.getNow(null);picture=null;return true;}
 void type(char c){if(!Character.isISOControl(c)&&input.length()<64&&ui.measure(input+c,BODY)<menu.W-435)input+=c;menu.dirty=true;}
 void key(int k,int flags){
  if(k==GLFW_KEY_BACKSPACE&&!input.isEmpty())input=input.substring(0,input.length()-1);
  if(k==GLFW_KEY_ESCAPE||k==GLFW_KEY_ENTER)edit=false;
  if(k==GLFW_KEY_V&&(flags&GLFW_MOD_CONTROL)!=0){
   String clip=glfwGetClipboardString(mc().method_22683().method_4490());if(clip!=null)clip.chars().limit(64).forEach(c->type((char)c));
  }
 }
 void field(int y,String hint,String label,Runnable run){
  int w=menu.W-390;
  ui.rect(228,y,w,32,R,CARD);ui.outline(228,y,w,32,R,blend(EDGE,accent,ui.selected("toolField",edit)));
  ui.label(input.isEmpty()&&!edit?hint:input+(edit?"|":""),239,y+16,BODY,edit?FG:SUB,false);
  ui.hit(228,y,w,32,"",()->edit=true,null,null);
  ui.button("submit",label,menu.W-153,y,120,32,"",run);
 }
 void entry(String id,String icon,String label,int y,int width,boolean current,String tip,Runnable action){
  boolean over=ui.hit(228,y,width,MenuRows.HEIGHT,tip,action,null,null);
  MenuRows.indicator(ui,"entry"+id,current,228,y+16,width);
  MenuRows.paint(ui,icon,label,228,y+16,width,current,true,ui.animate("entry"+id,over));
 }
 void button(String title,int y,Runnable run){
  boolean current=title.endsWith("  ·  active");
  String label=current?title.substring(0,title.length()-"  ·  active".length()):title;
  String icon=menu.context==PROFILES?"person":menu.context==COUNT?"box":title.startsWith("Export")?"upload":title.startsWith("Open")?"folder":"download";
  int width=menu.W-260;
  entry(title,icon,label,y,width,current,"",run);
  if(current)ui.dot(228+width-17,y+16,2.5,accent);
  else ui.icon("chevron-right",228+width-19,y+16,14,SUB);
 }
 void row(String label,int y){ui.label(label,236,y+16,BODY,FG,false);}
 static String preference(int n){return "quick."+n;}
 Mod quick(int n){return mods[read(preference(n),new Mod[]{PACKS,PROFILES,SHOTS,BINDS}[n].ordinal(),0,mods.length-1)];}
 void draw(Mod m,int y){
  int w=menu.W;

  switch(m){
   case COUNT->{
    button("Track held item",y,()->{var a=Metrics.gear(4);if(a.method_7960()){menu.notifyUser("Hold an item first");return;}m.text=Metrics.id(a);m.on=true;save();});
    y+=36;row(m.text.isEmpty()?"No item selected":m.text,y);y+=40;
   }
   case POINT->{
    if(!mc().method_1542()||mc().method_1555()){row("Singleplayer with full debug information required",y);y+=40;break;}
    field(y,"Location name","Save here",this::addPoint);y+=42;
    for(int i=0;i<20;i++){var p=point(i);if(p==null)continue;int index=i;
     ui.dot(237,y+16,5,p.color);
     ui.button("pt"+i,menu.packs.shorten(ui,(readGlobal(scope()+"active",0,0,19)==i?"Active · ":"")+p.name,w-440),250,y,w-420,30,"Show on HUD",()->{prefs.setProperty(scope()+"active",""+index);m.on=true;save();});
     ui.button("del"+i,"Remove",w-151,y,116,32,"Delete location",()->{prefs.remove(scope()+index);save();});y+=36;
    }
   }
   case FILTER->{field(y,"Terms separated by commas","Save filter",()->{m.text=input;save();menu.notifyUser("Filter saved");});y+=40;}
   case FIND->{
    field(y,"Search visible chat","Clear",()->input="");y+=40;
    var lines=((ChatAccess)mc().field_1705.method_1743()).slateLines();int start=y;
    for(var msg:lines){String text=msg.comp_893().getString();if(!text.toLowerCase(Locale.ROOT).contains(input.toLowerCase(Locale.ROOT)))continue;
     row(menu.packs.shorten(ui,text,w-275),y);y+=32;}
    if(start==y){row("No matching messages",y);y+=36;}
   }
   case BINDS->{
    for(Mod n:mods){
     if(!menu.details.match(n.label)&&!menu.details.match(m.label))continue;
     String conflict=conflict(n,n.key);
     entry("bind"+n,n.icon,n.label,y,w-260,false,conflict,()->menu.binding=n);
     if(!conflict.isEmpty())ui.icon("triangle-alert",w-185,y+16,16,0xffbe70);
     menu.details.inline("key"+n,menu.binding==n?"Press key":Menu.bind(n),w-44,y+16,conflict,()->menu.binding=n);y+=36;
    }
   }
   case PROFILES->{
    field(y,"Preset name","Rename",()->{if(input.isBlank())return;profiles[profile]=input.substring(0,Math.min(input.length(),13));prefs.setProperty("name"+profile,profiles[profile]);save();});y+=42;
    for(int i=0;i<3;i++){int j=i;button(profiles[i]+(profile==i?"  ·  active":""),y,()->{load(j);save();input=profiles[j];menu.selected=null;menu.notifyUser("Profile switched");});y+=40;}
   }
   case QUICK->{
    for(int i=0;i<4;i++){int j=i;Mod action=quick(i);
     entry("quick"+i,action.icon,action.label,y,w-360,false,"Run action",()->menu.change(action));
     menu.details.inline("next"+i,"Change",w-44,y+16,"Cycle shortcuts",()->{
      Mod[] list={PACKS,PROFILES,SHOTS,BINDS,SEARCH,FIND,TRANSFER,POINT,INV,MARK,PRESET,NOTICE};
      int next=(Arrays.asList(list).indexOf(action)+1)%list.length;prefs.setProperty(profile+"."+preference(j),""+list[next].ordinal());save();
     });y+=40;
    }
   }
   case TRANSFER->{
    row("Exchange file    config/slate-profiles/slate.properties",y);y+=40;
    button("Export active profile",y,()->transfer(false));y+=40;
    button(confirm?"Confirm replace active profile":"Import into active profile",y,()->{if(confirm)transfer(true);confirm=!confirm;});y+=40;
    button("Open profile folder",y,()->{try{Files.createDirectories(transfers);class_156.method_668().method_60932(transfers);}catch(Exception e){menu.notifyUser("Folder unavailable");}});y+=40;
   }
   case SHOTS->{
    if(images.isEmpty()){row("No screenshots in this instance",y);y+=40;break;}
    Path file=images.get(shot);String key="star."+file.getFileName();
    row((shot+1)+" / "+images.size()+"   "+menu.packs.shorten(ui,file.getFileName().toString(),w-380),y);y+=38;
    ui.button("prev","Previous",228,y,85,30,"",()->image(-1));
    ui.button("next","Next",320,y,65,30,"",()->image(1));
    ui.button("star",prefs.containsKey(key)?"Unstar":"Star",392,y,73,30,"",()->{if(prefs.containsKey(key))prefs.remove(key);else prefs.setProperty(key,"1");save();});
    ui.button("open","Open",472,y,70,30,"Open in system viewer",()->class_156.method_668().method_60932(file));y+=40;
    if(preview!=null){
     double k=Math.min((w-260.)/preview.getWidth(),300./preview.getHeight());int height=(int)(preview.getHeight()*k);
     ui.g.drawImage(preview,228,y,(int)(preview.getWidth()*k),height,null);y+=height+10;
    }else{row(picture==null?"Image unavailable":"Loading…",y);y+=40;}
   }
   case PACKS,STUDIO,SEARCH->{button("Open "+m.label,y,()->menu.tool(m));y+=40;}
   default->{}
  }
  if(bottom!=y+24){bottom=y+24;menu.dirty=true;}
 }
 void transfer(boolean importing){
  try{
   Files.createDirectories(transfers);Path file=transfers.resolve("slate.properties");
   if(Files.isSymbolicLink(file)||Files.isSymbolicLink(transfers))throw new IOException();
   Properties data=new Properties();String prefix=profile+".";
   if(importing){
    if(Files.size(file)>65536)throw new IOException();
    try(var in=Files.newInputStream(file)){data.load(in);}
    if(!"1".equals(data.getProperty("slate")))throw new IOException();
    for(String k:data.stringPropertyNames()){
     if(k.matches("(accent|panels|opacity|grid|quick[.][0-3]|[A-Z]+[.](on|alpha|style|align|scale|placed|x|y|opt[0-9]+|metrics|opacity))")&&data.getProperty(k).matches("-?[0-9]{1,9}"))prefs.setProperty(prefix+k,data.getProperty(k));
    }
    load(profile);save();menu.notifyUser("Imported visuals and layout");
   }else{
    save();data.setProperty("slate","1");
    for(String k:prefs.stringPropertyNames())if(k.startsWith(prefix)&&!k.contains(".locations.")&&!k.endsWith(".text")&&!k.endsWith(".key"))data.setProperty(k.substring(prefix.length()),prefs.getProperty(k));
    Path tmp=Files.createTempFile(transfers,"export-",".tmp");
    try{
     try(var out=Files.newOutputStream(tmp)){data.store(out,"Slate visual profile");}
     Files.move(tmp,file,StandardCopyOption.ATOMIC_MOVE,StandardCopyOption.REPLACE_EXISTING);
    }finally{Files.deleteIfExists(tmp);}
    menu.notifyUser("Profile exported");
   }
  }catch(Exception e){menu.notifyUser("Cannot read or write profile");}
 }
}