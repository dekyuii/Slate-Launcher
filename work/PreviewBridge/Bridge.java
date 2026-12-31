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
    static volatile boolean pending,reloading,active;
    static volatile String status="Opening game",error="";
    static volatile Properties props;
    static volatile MappedByteBuffer buffer;
    static long next;
    static int serial;
    static String pack="",scene="",camera="",lighting="",settings="",shot="";
    static volatile Object world;
    static volatile String awaiting="";
    static final ExecutorService writer=Executors.newSingleThreadExecutor(Thread.ofPlatform().daemon().name("Slate pixels").factory());
    static void failed(Throwable t){
        error="Bridge error: "+t.getClass().getSimpleName();
        t.printStackTrace();
    }
    static void transport(){
        try(var f=FileChannel.open(dir.resolve(session+".frames"),CREATE,READ,WRITE)){
            var map=f.map(FileChannel.MapMode.READ_WRITE,0,64+1920*1080*4);
            map.order(ByteOrder.LITTLE_ENDIAN);buffer=map;
            Path path=dir.resolve(session+".properties");
            long last=0;String message="";
            while(true){
                long stamp=Files.exists(path)?Files.getLastModifiedTime(path).toMillis():0;
                active=stamp>0&&Math.abs(System.currentTimeMillis()-stamp)<2400;
                if(active&&last!=stamp){
                    Properties p=new Properties();
                    try(var in=Files.newInputStream(path)){p.load(in);}catch(java.io.IOException ex){Thread.sleep(50);continue;}
                    props=p;last=stamp;
                }
                String now=error.isEmpty()?status:error;
                if(!message.equals(now)){
                    try{Files.writeString(dir.resolve(session+".status"),now);message=now;}
                    catch(java.io.IOException busy){/* Reader holds a transient Windows share lock. Retry next tick. */}
                }
                Thread.sleep(active?35:250);
            }
        }catch(Exception e){failed(e);}
    }
    static void publish(Object image,String capture){
        try(AutoCloseable lease=(AutoCloseable)image){
            int w=(int)call(image,4307),h=(int)call(image,4323);
            if(w<1||h<1||w>1920||h>1080){error="Resize Minecraft to 1920 × 1080 or smaller";return;}
            if(error.startsWith("Resize Minecraft"))error="";
            var b=buffer;
            // NativeImage stores RGBA bytes. Convert channels only, without gamma or tone mapping.
            Field ptr=type(1011).getDeclaredField("field_4988");ptr.setAccessible(true);
            ByteBuffer pixels=(ByteBuffer)Class.forName("org.lwjgl.system.MemoryUtil").getMethod("memByteBuffer",long.class,int.class)
                .invoke(null,ptr.getLong(image),w*h*4);
            transfer(b,pixels,w,h);
            if(!capture.isEmpty()){
                call(image,4314,dir.resolve("minecraft-"+capture+".png"));
                b.putInt(12,Integer.parseInt(capture));
            }else b.putInt(12,0);
            java.lang.invoke.VarHandle.releaseFence();b.putInt(0,++serial);
        }catch(Exception e){awaiting="";failed(e);if((serial&1)!=0)serial++;}
        finally{pending=false;}
    }
    static boolean started,initialized;
    static long retry;
    public static void frame(){
        if(!armed)return;
        if(!started){started=true;Thread.ofPlatform().daemon().name("Slate control").start(Bridge::transport);}
        long now=System.nanoTime();
        var p=props;
        if(!active){
            if(world!=null&&now>=next){
                next=now+1000000000L;
                try{if(call(call(type(310),1551),1576)!=world)world=null;}catch(Exception ignored){world=null;}
            }
            return;
        }
        if(p==null||now<next||now<retry)return;
        next=now+50000000L;
        try{
            Object mc=call(type(310),1551);
            if(!initialized){pack=p.getProperty("pack","");initialized=true;}
            update(mc,p);
            if(pending||reloading)return;
            if(!awaiting.isEmpty()&&awaiting.equals(p.getProperty("shot")))return;
            awaiting="";
            String id=p.getProperty("shot","");
            String capture=!id.equals(shot)&&id.matches("[1-9][0-9]{0,7}")?id:"";
            if(!capture.isEmpty()){shot=id;awaiting=id;}
            pending=true;
            Consumer<Object> receive=image->writer.execute(()->publish(image,capture));
            Object fb=call(mc,1522);
            try{call(type(318),1663,fb,receive);}
            catch(NoSuchMethodException legacy){receive.accept(call(type(318),1663,fb));}
        }catch(Throwable e){pending=false;awaiting="";failed(e);retry=now+5000000000L;}
    }
    static int number(Properties p,String name,int min,int max){
        return Math.clamp(Integer.parseInt(p.getProperty(name,"0")),min,max);
    }
    static void update(Object mc,Properties p)throws Exception{
        var options=get(mc,1690);
        options.getClass().getField("field_1837").setBoolean(options,false);
        var server=call(mc,1576);var player=get(mc,1724);
        if(server==null||player==null||!(boolean)call(mc,1542)){
            world=null;status="Create or open the single-player world Slate";return;
        }
        Object root=type(5218).getField("field_24188").get(null);
        Path save=((Path)call(server,27050,root)).toAbsolutePath().normalize();
        if(!save.equals(dir.resolve("saves/Slate"))||(boolean)call(server,3860)){
            status="Read only · use saves/Slate in single player";return;
        }
        if(world!=server){world=server;scene=camera=lighting=settings="";error="";}
        if(!((Collection<?>)call(call(mc,1520),29210)).contains("file/Slate")){
            status="Select Slate in Resource Packs";return;
        }
        String revision=p.getProperty("pack","");
        if(reloading)return;
        if(!revision.equals(pack)){
            pack=revision;reloading=true;status="Reloading resources";
            try{
                ((CompletableFuture<?>)call(mc,1521)).whenComplete((ok,fail)->{
                    error=fail==null?"":"Resource reload failed · check the pack";
                    reloading=false;
                });
            }catch(Exception e){reloading=false;throw e;}
            return;
        }
        String mode=p.getProperty("mode","Free");
        String name=p.getProperty("asset","stone");
        if(!name.matches("[a-z0-9_]{1,90}"))name="stone";
        String cfg=mode+p.getProperty("fov")+p.getProperty("ao");
        if(!settings.equals(cfg)){
            call(call(options,41808),41748,number(p,"fov",30,110));
            call(call(options,41792),41748,Boolean.valueOf(p.getProperty("ao")));
            options.getClass().getField("field_1842").setBoolean(options,orbit(mode));
            settings=cfg;
        }
        Object screen=get(mc,1755);
        if(!mode.equals("Inventory")&&(type(490).isInstance(screen)||type(481).isInstance(screen)))call(mc,1507,(Object)null);
        if(mode.equals("Inventory")&&screen==null)call(mc,1507,type(490).getConstructor(type(1657)).newInstance(player));
        status="Minecraft · "+mode;
        String s=mode+":"+(mode.equals("Free")?"":name)+":"+p.getProperty("biome");
        String c=s+":"+p.getProperty("camera");
        String l=s+":"+p.getProperty("day")+":"+p.getProperty("lamp")+":"+p.getProperty("roof");
        boolean setup=!scene.equals(s),move=!camera.equals(c),light=!lighting.equals(l);
        if(setup||move||light){
            String asset=name;
            ((Executor)server).execute(()->{
                try{if(server==world&&active&&!(boolean)call(server,3860))build(server,p,mode,asset,setup,move,light);}
                catch(Exception e){failed(e);}
            });
            scene=s;camera=c;lighting=l;
        }
    }
    static boolean orbit(String mode){return Set.of("Block","Materials","Item","Armour","Cave").contains(mode);}
    static void build(Object server,Properties p,String mode,String asset,boolean setup,boolean move,boolean light)throws Exception{
        Object source=call(call(server,3739),9217),manager=call(server,3734);
        List<String> cmds=new ArrayList<>();
        boolean cave=mode.equals("Cave"),terrain=mode.equals("Terrain");
        if(setup){
            cmds.add("gamemode "+(orbit(mode)?"spectator":"creative")+" @p");
            if(mode.equals("Free"))return;
            cmds.add("gamerule doDaylightCycle false");cmds.add("weather clear");
            cmds.add("kill @e[tag=slate_stage]");
            cmds.add("tp @p 0.5 241 6.5 180 12");
            cmds.add("fill -10 239 -10 10 251 10 air");
            if(terrain)cmds.add("execute positioned 0 0 0 positioned over world_surface run tp @p ~ ~6 ~ 180 20");
            else{
                cmds.add("fill -10 239 -10 10 239 10 "+(cave?"stone":"grass_block"));
                if(cave){
                    cmds.add("fill -10 240 -10 10 250 10 stone hollow");
                    cmds.add("fill -2 240 -8 2 242 -8 diamond_ore");
                }
                if(mode.equals("Block")||cave)cmds.add("setblock 0 240 0 minecraft:"+asset);
                if(mode.equals("Materials")||mode.equals("Hand")||cave){
                    String[] wall=("stone cobblestone sandstone dirt grass_block oak_log oak_planks oak_leaves glass "+
                        "deepslate iron_ore diamond_ore gold_block copper_block bricks bookshelf furnace obsidian "+
                        "amethyst_block glowstone sea_lantern redstone_lamp packed_ice slime_block tinted_glass oak_stairs "+asset).split(" ");
                    for(int i=0;i<wall.length;i++)cmds.add("setblock "+(i%9-4)+" "+(240+i/9)+" 0 "+wall[i]);
                }
                if(mode.equals("Item"))cmds.add("summon item_display 0.5 240.8 0.5 {Tags:[\"slate_stage\"],item:{id:\"minecraft:"+asset+"\",count:1},item_display:\"fixed\"}");
                if(mode.equals("Armour")){
                    cmds.add("summon armor_stand 0.5 240 0.5 {Tags:[\"slate_stage\"],ShowArms:1b}");
                    cmds.add("summon cow 2 240 0 {Tags:[\"slate_stage\"],NoAI:1b}");
                    String[] slots={"head","chest","legs","feet"},pieces={"helmet","chestplate","leggings","boots"};
                    for(int i=0;i<4;i++)cmds.add("item replace entity @e[type=armor_stand,tag=slate_stage] armor."+slots[i]+" with diamond_"+pieces[i]);
                }
                if(mode.equals("Hand")||mode.equals("Inventory")){
                    cmds.add("item replace entity @p weapon.mainhand with "+asset);
                    cmds.add("item replace entity @p weapon.offhand with shield");
                    cmds.add("item replace entity @p hotbar.8 with diamond_sword[enchantment_glint_override=true]");
                }
            }
            String biome=p.getProperty("biome","");
            if(Set.of("plains","forest","desert","swamp","snowy_plains").contains(biome)){
                int y=terrain?80:240;
                for(int offset=terrain?-32:0;offset<=(terrain?32:0);offset+=16)
                    cmds.add("fillbiome -16 "+(y+offset-4)+" -16 15 "+(y+offset+11)+" 15 "+biome);
            }
        }
        if(mode.equals("Free"))return;
        if(light){
            cmds.add("time set "+number(p,"day",0,23999));
            if(!terrain){
                cmds.add("fill -9 247 -9 9 247 9 "+(cave||Boolean.parseBoolean(p.getProperty("roof"))?"stone":"air"));
                cmds.add("setblock 0 241 1 light[level="+number(p,"lamp",0,15)+"]");
            }
        }
        if(move&&orbit(mode)){
            String[] params=p.getProperty("camera").split(",");
            double yaw=Double.parseDouble(params[0]),pitch=Double.parseDouble(params[1]),r=Double.parseDouble(params[2]);
            double a=Math.toRadians(yaw),b=Math.toRadians(pitch);
            double x=.5+Double.parseDouble(params[3])+Math.sin(a)*Math.cos(b)*r;
            double z=.5-Math.cos(a)*Math.cos(b)*r;
            double y=239.25+Double.parseDouble(params[4])+Math.sin(b)*r;
            cmds.add(String.format(Locale.ROOT,"tp @p %.4f %.4f %.4f %.3f %.3f",x,y,z,yaw,pitch));
        }
        for(String command:cmds)call(manager,44252,source,command);
    }
    static void transfer(ByteBuffer b,ByteBuffer pixels,int w,int h){
            IntBuffer src=pixels.order(ByteOrder.LITTLE_ENDIAN).asIntBuffer();
            b.putInt(0,++serial);java.lang.invoke.VarHandle.fullFence();
            b.putInt(4,w);b.putInt(8,h);
            for(int i=0;i<w*h;i++){
                int v=src.get(i);
                b.putInt(64+4*i,0xff000000|(v&0xff00)|((v>>>16)&255)|((v&255)<<16));
            }
    }
}
