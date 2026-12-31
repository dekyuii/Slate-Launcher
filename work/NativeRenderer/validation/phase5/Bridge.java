package slate.preview;
import java.nio.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.function.Consumer;
import java.lang.reflect.*;
import static java.nio.file.StandardOpenOption.*;

// Mappings are Fabric intermediary. Only the render thread calls the client.
public final class Bridge {
    static final String session=System.getProperty("slate.session","");
    static final Path dir=Path.of("").toAbsolutePath().normalize();
    static final boolean armed=session.matches("[a-f0-9]{32}");
    static final Map<String,Method> methods=new ConcurrentHashMap<>();
    static Class<?> type(int id)throws Exception{return Class.forName("net.minecraft.class_"+id);}
    static Object call(Object o,int id,Object... args)throws Exception{
        Class<?> c=o instanceof Class<?> cls?cls:o.getClass();
        String key=c.getName()+":"+id+":"+args.length;
        Method m=methods.get(key);
        if(m==null){
            for(Method a:c.getMethods())if(a.getName().equals("method_"+id)&&a.getParameterCount()==args.length){m=a;break;}
            if(m==null)throw new NoSuchMethodException(key);
            methods.put(key,m);
        }
        return m.invoke(o instanceof Class<?>?null:o,args);
    }
    static Object get(Object obj,int id)throws Exception{return obj.getClass().getField("field_"+id).get(obj);}
 static boolean fixed;
 public static float fixedFrame(float original){
  if(!fixed)return original;
  try{
   Object player=get(call(type(310),1551),1724);
   call(player,6075);call(player,6019,type(1268).getField("field_5808").get(null));
   var left=type(1309).getDeclaredField("field_6222");left.setAccessible(true);
   left.setInt(player,(int)call(player,6014)-13);
   return 0f;
  }catch(Exception e){throw new RuntimeException(e);}
 }
 static int seen;
 public static void glint(float scale){
  if(seen++>1)return;
  try{Object matrix=Class.forName("com.mojang.blaze3d.systems.RenderSystem").getMethod("getTextureMatrix").invoke(null);
   mark("glint scale "+scale+" matrix "+matrix);
  }catch(Exception ignored){}
 }
 static Object stack;static float[] matrix;
 public static boolean sample(){
  if(stack==null)return false;
  try{Object p=call(call(stack,23760),23761);matrix=new float[16];p.getClass().getMethod("get",float[].class).invoke(p,(Object)matrix);return true;}
  catch(Exception e){throw new RuntimeException(e);}
 }
 static void trace(Object mc,String name)throws Exception{
  Object player=get(mc,1724),renderer=call(call(mc,1561),43336),item=call(player,6047);
  Method render=Arrays.stream(type(759).getDeclaredMethods()).filter(m->m.getName().equals("method_3228")).findFirst().orElseThrow();render.setAccessible(true);
  Field left=type(1309).getDeclaredField("field_6222");left.setAccessible(true);
  Object hand=type(1268).getField("field_5808").get(null);
  call(player,6019,hand);
  int duration=(int)call(player,6014);mark(name+" ticks "+duration);
  if(duration<=0)throw new Exception("Inactive hand");
  try(var data=new java.io.DataOutputStream(Files.newOutputStream(Path.of(name+".poses")))){
   int frames=Math.min(32,duration)*6;data.writeInt(frames);
   for(int j=0;j<frames;j++){
    left.setInt(player,duration-j/6);stack=type(4587).getConstructor().newInstance();matrix=null;
    render.invoke(renderer,player,(j%6)/6f,0f,hand,0f,item,0f,stack,null,15728880);
    if(matrix==null)throw new Exception("No native transform");
    for(float v:matrix)data.writeFloat(v);
   }
  }finally{stack=null;call(player,6075);}
 }
 static int step;static long next;
 static void mark(String s)throws Exception{Files.writeString(Path.of("stage.txt"),s+"\n",CREATE,APPEND);}
 public static void frame(){
 if(!Boolean.getBoolean("slate.reference")||System.currentTimeMillis()<next||step<0)return;
 next=System.currentTimeMillis()+500;
 try{
 Object mc=call(type(310),1551),s=get(mc,1755);
 if(call(mc,18506)!=null)return;
 if(step==0&&type(442).isInstance(s)){step=1;mark("start");call(type(525),31130,mc,s);return;}
 if(step==1&&type(525).isInstance(s)){
 step=2;Field f=type(525).getDeclaredField("field_42172");f.setAccessible(true);
 Object wc=f.get(s);call(wc,48713,true);call(wc,48716,"424242");
 Method m=type(525).getDeclaredMethod("method_2736");m.setAccessible(true);mark("create");m.invoke(s);return;}
 if(get(mc,1724)==null||s!=null)return;
 Object n=call(mc,1562);
 if(step<3){step=3;next+=3500;mark("in game");return;}
 if(step==3){
 Object opts=get(mc,1690);opts.getClass().getField("field_1842").set(opts,true);
 for(String c:new String[]{"gamemode creative","gamerule doDaylightCycle false","time set noon","gamerule sendCommandFeedback false","weather clear","gamerule doWeatherCycle false","gamerule randomTickSpeed 0","fillbiome -8 192 -8 8 208 8 minecraft:plains","tp @s 0.5 199.88 4.5 180 0"})call(n,45730,c);
 next+=5500;step++;return;}
 if(step==4){call(n,45730,"fill -4 199 -4 4 199 5 minecraft:barrier");call(n,45730,"tp @s 0.5 200 4.5 180 0");step++;return;}
 String[] blocks={"plain","enchanted","apple","potion","shield","bow","crossbow"};
 int i=(step-5)/3;
 if(i>=blocks.length){mark("calibration complete");step=-1;call(mc,1592);return;}
 int phase=(step++-5)%3;
 if(phase==0){
 if(i==0){
  Object atlas=call(type(2960),60656,"textures/atlas/blocks.png");
  Object sprite=((java.util.function.Function)call(mc,1549,atlas)).apply(call(type(2960),60656,"item/diamond_sword"));
  mark("sword "+call(sprite,4594)+" "+call(sprite,4593)+" "+call(sprite,4577)+" "+call(sprite,4575));
 }
 get(mc,1690).getClass().getField("field_1842").set(get(mc,1690),false);
 call(n,45730,"item replace entity @s weapon.mainhand with minecraft:"+(i==0?"diamond_sword":i==1?"diamond_sword[enchantment_glint_override=true]":blocks[i]));
 next+=i==0?8500:1500;return;}
 if(phase==1){
 if(i>=2){
  Object player=get(mc,1724);call(player,6019,type(1268).getField("field_5808").get(null));
  var left=type(1309).getDeclaredField("field_6222");left.setAccessible(true);left.setInt(player,(int)call(player,6014)-13);
 }
 fixed=i>=2;next=0;return;}
 fixed=false;if(i>=2){mark("active "+call(get(mc,1724),6115));call(get(mc,1724),6075);}
 Consumer<Object> save=img->{try{call(img,4314,Path.of("fixed_"+blocks[i]+".png"));mark(blocks[i]);}catch(Exception e){e.printStackTrace();}finally{try{((AutoCloseable)img).close();}catch(Exception e){}}};
 call(type(318),1663,call(mc,1522),save);
 }catch(Throwable t){step=-1;try{mark(t.getClass().getSimpleName());call(call(type(310),1551),1592);if(t.getCause()!=null)mark(t.getCause().getClass().getSimpleName());call(call(type(310),1551),1592);}catch(Exception e){}t.printStackTrace();}
 }
}
