package slate.client;
import net.minecraft.*;
import java.nio.file.*;
import java.util.*;
import java.io.*;
import static org.lwjgl.glfw.GLFW.*;

public final class Client {
 static class_310 mc(){return class_310.method_1551();}
 static final String[] profiles={"Classic","Minimal","Studio"};
 static final Properties prefs=new Properties();
 static final Path config=Path.of("config","slate-client.properties");
 static int profile;
 static String error="";
 static final ArrayDeque<Long> clicks=new ArrayDeque<>();
 static long start;
 static java.lang.ref.WeakReference<Object> player=new java.lang.ref.WeakReference<>(null);
 static final class Option{
  final String name; final int initial,min,max;final String[] choices; int value;
  Option(String spec){
   var p=spec.split(":");name=p[0];value=initial=Integer.parseInt(p[1]);min=Integer.parseInt(p[2]);max=Integer.parseInt(p[3]);choices=p.length>4?p[4].split("/"):null;
  }
  public String toString(){return name+(choices==null?"":" "+String.join(" ",choices));}
 }
 enum Mod {
  FPS("FPS","System","Live, average and minimum FPS","FPS","hud","History:1:0:1"),
  PING("Ping","System","Latency and recent history","PING","hud","History:0:0:1"),
  XYZ("Coordinates","World","Position, chunk and dimension","XYZ","hud","Dimension:0:0:1,Chunk:0:0:1"),
  DIR("Direction","World","Compass heading and angle","DIR","hud","Degrees:1:0:1"),
  KEYS("Keystrokes","Input","Movement keys and mouse","keyboard","hud","Mouse buttons:1:0:1"),
  CPS("Clicks per second","Input","Left and right mouse clicks","CPS","hud","Right button:1:0:1"),
  ARMOUR("Armour","Gear","Durability by armour slot","ARMOUR","hud","Percentage:1:0:1"),
  POTIONS("Effects","Gear","Active effects and timers","POTIONS","hud","Max effects:5:1:12"),
  DURABILITY("Held item","Gear","Name and remaining durability","DURABILITY","hud","Percentage:0:0:1"),
  SESSION("Session time","System","Time in this connection","history","hud",""),
  CLOCK("World clock","World","Local time in your world","CLOCK","hud",""),
  ZOOM("Smooth zoom","View","Hold and scroll to zoom","ZOOM","solo","Magnification:3:2:10,Transition ms:140:50:500"),
  CROSS("Crosshair","View","Custom first-person reticle","XYZ","view","Shape:0:0:2:Plus/Dot/Ring,Radius:9:3:24,Colour:0:0:3:Accent/White/Lime/Red,Opacity:100:10:100,Outline:1:0:1"),
  MARK("Watermark","System","Slate, FPS, ping and local time","MARK","hud",""),
  FRAME("Frame time","System","Frame pacing and spikes","paint-line","hud","Graph ceiling ms:50:16:150"),
  NET("Network","System","Received and sent packets/s","git-branch","hud",""),
  HEAP("Memory","System","Used and allocated Java heap","panel-right","hud",""),
  CPU("System monitor","System","System CPU and game GPU load","settings","hud",""),
  BIOME("Biome","World","Current biome at your feet","landscape","hud",""),
  POINT("Waypoints","World","Named locations in this world","pin","soloHud","Distance:1:0:1,Colour:0:0:3:Accent/Blue/Gold/Rose"),
  LOCAL("Local clock","World","Time on your computer","CLOCK","hud","Seconds:0:0:1"),
  DAY("Day counter","World","World day from the server","sunlight","hud",""),
  SPEED("Speed","World","Movement in blocks per second","walk","hud","Include vertical:0:0:1"),
  CLICKGRAPH("CPS graph","Input","Recent click rate history","CPS","hud","Right button:0:0:1"),
  INPUT("Input history","Input","Recent gameplay shortcuts","keyboard","hud","Keys shown:5:2:8"),
  BINDS("Keybinds","Input","Review shortcuts and conflicts","keyboard","tool",""),
  WARN("Durability alerts","Gear","Warn before gear breaks","triangle-alert","alert","Threshold %:10:1:50"),
  INV("Inventory","Gear","Your inventory contents","paint-grid","hud","Include hotbar:1:0:1"),
  COUNT("Item counter","Gear","Track a chosen item type","box","hud",""),
  GEAR("Equipment","Gear","Armour and both hands","layers","hud",""),
  SMOOTH("Cinematic camera","View","Minecraft mouse smoothing","orbit","solo",""),
  BOB("View bobbing","View","Adjust walking camera motion","walk","solo","Amount %:50:0:100"),
  HAND("Held position","View","Adjust first-person items","paint-pan","solo","Horizontal:0:-30:30,Vertical:-6:-30:30,Rotation:0:-45:45,Size %:90:60:125"),
  PART("Particles","View","Vanilla particle density","studio-lamp","solo","Density:1:0:2:All/Decreased/Minimal"),
  MOTION("Motion effects","View","FOV changes and distortion","orbit","solo","FOV effects %:50:0:100,Distortion %:50:0:100"),
  WEATHER("Weather visuals","View","Local rain and snow rendering","sunset","solo","Show precipitation:0:0:1"),
  DAMAGE("Damage tint","View","Colour flash when hurt","paint-fill","view","Strength %:18:1:50,Colour:0:0:2:Red/Amber/Accent"),
  FIRE("Fire overlay","View","Lower first-person flames","sunlight","solo","Lower by %:15:0:30"),
  LIGHT("Brightness","View","Vanilla brightness range","sunlight","solo","Brightness %:80:0:100"),
  STAMP("Chat timestamps","Social","Local time beside messages","CLOCK","chat","Seconds:0:0:1"),
  FILTER("Chat filters","Social","Hide terms and repeated lines","filter","chat","Repeated messages:1:0:1"),
  CHAT("Chat appearance","Social","Text scale, spacing and size","comment","chat","Text scale %:90:40:100,Line spacing %:15:0:100,Width %:90:20:100,Height %:90:20:100,Background %:40:0:100"),
  FIND("Chat search","Social","Find recent visible messages","search","tool",""),
  MENTION("Mentions","Social","Flag your name in chat","person","chat",""),
  NOTICE("Notifications","Social","Slate alerts and shortcut status","info","hud","Duration s:4:1:15"),
  SHOTS("Screenshots","Utilities","Browse and star local images","file-image","tool",""),
  PACKS("Resource packs","Utilities","Order packs and apply changes","layers","tool",""),
  STUDIO("Pack Studio","Utilities","Refresh installed pack exports","paint-brush","tool",""),
  PROFILES("Profiles","Utilities","Name and switch presets","person","tool",""),
  TRANSFER("Profile transfer","Utilities","Import or export settings","download","tool",""),
  QUICK("Quick actions","Utilities","Open a custom shortcut menu","square-terminal","tool",""),
  SEARCH("Settings search","Utilities","Search options across modules","search","tool",""),
  LIMIT("Background FPS","Performance","Cap FPS while unfocused","moon","perf","FPS limit:30:5:60"),
  BUDGET("HUD budget","Performance","Limit graph and data updates","history","perf","Updates per second:5:2:10"),
  PRESET("Performance preset","Performance","Frame cap and HUD refresh rate","settings","perf","Preset:1:0:2:Battery/Balanced/Responsive");
  final String label,category,info,icon,kind;
  final Option[] options;
  boolean on,placed,automatic;int key,x,y,w,h,alpha,align,style;float u,v,scale;
  String text="";
  Mod(String label,String category,String info,String icon,String kind,String spec){
   this.label=label;this.category=category;this.info=info;this.icon=icon;this.kind=kind;
   options=spec.isEmpty()?new Option[0]:Arrays.stream(spec.split(",")).map(Option::new).toArray(Option[]::new);
  }
  int opt(int i){return options[i].value;}
  boolean widget(){return kind.equals("hud")||kind.equals("soloHud");}
  boolean tool(){return kind.equals("tool");}
  boolean solo(){return kind.startsWith("solo");}
  String compatibility(){return solo()?"Singleplayer only":location()?"Respects reduced debug info":kind.equals("chat")?"Local chat only":widget()?"Local HUD · check server rules":"Client only · check server rules";}
  boolean location(){return this==XYZ||this==BIOME||this==DAY||this==SPEED||this==DIR||this==POINT;}
  boolean active(){return on&&(!solo()||mc().method_1542())&&(!location()||!mc().method_1555());}
  String searchable(){return label+" "+info+" "+category+(this==MARK?" opacity metrics fps ping time":this==FILTER?" words terms":this==POINT?" distance location colour":this==CROSS?" outline color":this==COUNT?" track held item":"")+" "+Arrays.toString(options)+(widget()?" opacity alignment background scale":"")+" keybind";}
  void reset(){
   String k=profile+"."+name()+".";
   prefs.stringPropertyNames().stream().filter(p->p.startsWith(k)).toList().forEach(prefs::remove);
   load();
  }
  void load(){
   if(this==MARK){metrics=read("MARK.metrics",7,0,7);plate=read("MARK.opacity",84,0,100);}

   String k=name()+".";
   placed=read(k+"placed",prefs.containsKey(profile+"."+k+"x")||this==MARK||ordinal()<4?1:0,0,1)==1;
   automatic=read(k+"automatic",placed?0:1,0,1)==1;
   if(this==MARK&&!prefs.containsKey(profile+"."+k+"placed"))automatic=false;
   for(int i=0;i<options.length;i++){var o=options[i];o.value=read(k+"opt"+i,o.initial,o.min,o.max);}
   alpha=read(k+"alpha",100,10,100);style=read(k+"style",0,0,2);align=read(k+"align",0,0,2);
   text=prefs.getProperty(profile+"."+k+"text","");
   boolean visible=switch(profile){
    case 1->this==FPS;
    case 2->this==XYZ||this==DIR||this==CLOCK||this==DURABILITY;
    default->ordinal()<4;
   };
   on=!tool()&&read(k+"on",this==NOTICE||this==MARK||visible?1:0,0,1)==1;
   key=read(k+"key",this==ZOOM?67:0,0,348);
   u=read(k+"x",this==MARK?985:ordinal()<6?15:985,0,1000)/1000f;
   v=read(k+"y",this==MARK?18:24+ordinal()%6*118+(this==ARMOUR?70:0),0,1000)/1000f;
   scale=read(k+"scale",100,60,180)*.01f;
  }
  void store(){
   String k=profile+"."+name()+".";
   for(int i=0;i<options.length;i++)prefs.setProperty(k+"opt"+i,""+opt(i));
   prefs.setProperty(k+"automatic",automatic?"1":"0");prefs.setProperty(k+"placed",placed?"1":"0");prefs.setProperty(k+"alpha",""+alpha);
   prefs.setProperty(k+"align",""+align);prefs.setProperty(k+"style",""+style);prefs.setProperty(k+"text",text);
   prefs.setProperty(k+"on",on?"1":"0");prefs.setProperty(k+"key",""+key);
   prefs.setProperty(k+"x",""+Math.round(u*1000));prefs.setProperty(k+"y",""+Math.round(v*1000));
   prefs.setProperty(k+"scale",""+Math.round(scale*100));
  }
 }
 static final Mod[] mods=Mod.values();
 static int accent,opacity,metrics,plate;
 static boolean panels,grid;
 static {
  if(Files.exists(config))try(var in=Files.newInputStream(config)){prefs.load(in);}catch(Exception ex){error="Cannot read HUD settings";}
  load(readGlobal("profile",0,0,2));
 }
 static int readGlobal(String key,int fallback,int min,int max){
  try{return Math.clamp(Integer.parseInt(prefs.getProperty(key)),min,max);}catch(Exception e){return fallback;}
 }
 static int read(String k,int f,int a,int b){return readGlobal(profile+"."+k,f,a,b);}
 static void load(int i){
  profile=i;
  for(int j=0;j<3;j++)profiles[j]=prefs.getProperty("name"+j,new String[]{"Classic","Minimal","Studio"}[j]);
  grid=read("grid",1,0,1)==1;accent=read("accent",Design.color("Accent"),0,0xffffff);opacity=read("opacity",78,15,100);panels=read("panels",1,0,1)==1;
  for(Mod m:mods)m.load();Layout.loadTiles();
 }
 static void save(){
  prefs.setProperty(profile+".MARK.metrics",""+metrics);
  prefs.setProperty(profile+".MARK.opacity",""+plate);
  prefs.setProperty(profile+".grid",grid?"1":"0");
  prefs.setProperty(profile+".accent",""+accent);prefs.setProperty(profile+".opacity",""+opacity);
  prefs.setProperty("profile",""+profile);prefs.setProperty(profile+".panels",panels?"1":"0");
  for(Mod m:mods)m.store();Layout.store();if(mc()!=null&&mc().field_1755 instanceof Menu menu)menu.hud.record();
  try{
   Files.createDirectories(config.getParent());
   var tmp=Files.createTempFile(config.getParent(),"slate",".tmp");
   try{
    try(var out=Files.newOutputStream(tmp)){prefs.store(out,"Slate Client");}
    Files.move(tmp,config,StandardCopyOption.ATOMIC_MOVE,StandardCopyOption.REPLACE_EXISTING);
   }finally{Files.deleteIfExists(tmp);}
   error="";
  }catch(IOException e){error="HUD settings could not be saved";}
 }
 static boolean held(int k){return k>=32&&glfwGetKey(mc().method_22683().method_4490(),k)==1;}
 static boolean playing(){return mc().field_1724!=null&&mc().field_1755==null;}
 public static boolean menuOpen(){return mc().field_1755 instanceof Menu;}
 public static boolean key(int code){
  if(code==GLFW_KEY_RIGHT_SHIFT&&menuOpen()){((Menu)mc().field_1755).toggleWindow();return true;}
  if(!playing()||code<=0)return false;
  if(code==GLFW_KEY_RIGHT_SHIFT){mc().method_1507(new Menu());return true;}
  Metrics.press(code);
  for(Mod m:mods)if(m.key==code&&m!=Mod.ZOOM){
   if(m.location()&&mc().method_1555()){Metrics.notice("Reduced debug information is enabled");return false;}
   if(m.solo()&&!mc().method_1542()){Metrics.notice("Singleplayer only");return false;}
   if(m.tool()){Menu menu=new Menu();mc().method_1507(menu);menu.tool(m);return true;}
   m.on=!m.on;Metrics.notice(m.label+(m.on?" enabled":" disabled"));save();break;
  }
  return false;
 }
 public static void click(int button){if(playing()&&button>=0&&button<=1)Metrics.click(button);}
 public static boolean zoom(){return playing()&&mc().method_1542()&&Mod.ZOOM.on&&held(Mod.ZOOM.key);}
 static String stats(Mod m){
  return Metrics.line(m);
 }
 public static void draw(class_332 g){
  var mc=mc();
  if(mc.field_1724==null||mc.field_1687==null)return;
  if(player.get()!=mc.method_1562()){player=new java.lang.ref.WeakReference<>(mc.method_1562());start=System.nanoTime();Metrics.reset();}
  Visual.update();Metrics.tick();
  if(mc.field_1690.field_1842||mc.field_1755 instanceof Menu)return;
  Overlay.draw(g,false,null);
 }
}
