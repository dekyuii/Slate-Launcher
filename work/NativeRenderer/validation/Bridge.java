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
 String[] blocks={"stone","glass","oak_leaves","oak_fence","chest","white_banner","water","diamond_sword","bow","zombie","armor_stand","lava"};
 int i=(step-5)/2;
 if(i>=blocks.length){mark("done");step=-1;call(mc,1592);return;}
 if(step++%2==1){call(n,45730,"fill -7 200 -7 7 203 7 air");call(n,45730,"kill @e[type=!player,distance=..10]");
 if(i==6||i==11)call(n,45730,"fill -1 200 -1 1 201 1 barrier");
 call(n,45730,"item replace entity @s weapon.mainhand with minecraft:air");
 if(i==7||i==8){get(mc,1690).getClass().getField("field_1842").set(get(mc,1690),false);call(n,45730,"item replace entity @s weapon.mainhand with minecraft:"+blocks[i]);}
 else {get(mc,1690).getClass().getField("field_1842").set(get(mc,1690),true);
 if(i==9)call(n,45730,"time set midnight");if(i==9||i==10)call(n,45730,"summon "+blocks[i]+" 0.5 200 0.5 {NoAI:1b,Invulnerable:1b,Silent:1b}");
 else call(n,45730,"setblock 0 201 0 minecraft:"+blocks[i]);}next+=1200;return;}
 Consumer<Object> save=img->{try{call(img,4314,Path.of(blocks[i]+".png"));mark(blocks[i]);}catch(Exception e){e.printStackTrace();}finally{try{((AutoCloseable)img).close();}catch(Exception e){}}};
 call(type(318),1663,call(mc,1522),save);
 }catch(Throwable t){step=-1;try{mark(t.toString());}catch(Exception e){}t.printStackTrace();}
 }
}
