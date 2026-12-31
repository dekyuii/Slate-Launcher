package lab;
import java.io.*;
import java.lang.reflect.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import static org.lwjgl.opengl.GL30.*;
import com.mojang.blaze3d.textures.GpuTexture;

final class Models {
 static Class<?> c(String name)throws Exception{return Class.forName(name);}
 static Object field(String name,String f)throws Exception{return c(name).getField(f).get(null);}
 static Object call(Object v,String f)throws Exception{return v.getClass().getMethod(f).invoke(v);}
 static InputStream resource(String path)throws IOException{
  var data=Models.class.getResourceAsStream("/assets/minecraft/"+path);
  if(data==null)throw new FileNotFoundException(path);return data;
 }
 record Block(String model,String texture,String state,int pass){}
 static final Block[] blocks={
 new Block("diamond_ore","diamond_ore","cI",0),new Block("stone","stone","b",0),
 new Block("oak_planks","oak_planks","n",0),new Block("oak_stairs","oak_planks","cF",0),
 new Block("bricks","bricks","ct",0),new Block("oak_trapdoor_bottom","oak_trapdoor","eP",1),
 new Block("glass","glass","aX",1),new Block("red_stained_glass","red_stained_glass","eN",2)};
 static Object state(String s)throws Exception{return call(field("dqb",s),"m");}
 final Object air=state("a"),stone=state("b"),pos=c("jb").getConstructor(int.class,int.class,int.class).newInstance(0,0,0);
 Object selected;
 int sky=15,block=0;
 boolean base;
 final Object view=Proxy.newProxyInstance(Models.class.getClassLoader(),new Class[]{c("dlv")},(o,m,args)->{
  if(m.getName().equals("a_")){
   int y=(int)call(args[0],"v"),x=(int)call(args[0],"u"),z=(int)call(args[0],"w");
   if(y==0&&x==0&&z==0)return selected;
   return base&&y==-1&&Math.abs(x)<=1&&Math.abs(z)<=1?stone:air;
  }
  if(m.getReturnType()==float.class){
   // BlockAndTintGetter.getShade contract for a normal overworld, by Direction ordinal.
   return !(boolean)args[1]?1f:switch(((Enum<?>)args[0]).ordinal()){case 0->.5f;case 1->1f;case 2,3->.8f;default->.6f;};
  }
  if(m.getReturnType()==int.class&&args!=null&&args[0] instanceof Enum<?> e)return e.ordinal()==0?sky:block;
  if(m.isDefault())return InvocationHandler.invokeDefault(o,m,args);
  throw new IllegalArgumentException(m.toString());
 });
 final Method shape=c("gyt").getDeclaredMethod("a",c("dlv"),c("eeb"),c("jb"),int[].class,c("jh"),c("gyt$e"));
 final Method calc=c("gyt$b").getMethod("a",c("dlv"),c("eeb"),c("jb"),c("jh"),boolean.class);
 final Field shade=c("gyt$e").getField("d"),light=c("gyt$e").getField("e");
 final Constructor<?> aoMaker=c("gyt$b").getDeclaredConstructor();
 final Method bake=Arrays.stream(c("gzc").getMethods()).filter(m->m.getParameterCount()==9).findFirst().orElseThrow();
 final Class<?> image=c("fne"),sprite=c("hrk"),loc=c("ame");
 final Constructor<?> sc=c("hrq").getDeclaredConstructor(loc,sprite,int.class,int.class,int.class,int.class);
 final Method upload=sprite.getMethod("a",int.class,int.class,GpuTexture.class),increase=sprite.getMethod("a",int.class);
 final Object empty=field("axq","a"),rotation=field("hts","a");
 final Method makeName=loc.getMethod("a",String.class,String.class);
 final GpuTexture atlas;
 final int atlasId;
 final Map<String,List<?>> cache=new HashMap<>();
 Models(NativeTarget engine)throws Exception{
  atlas=engine.atlas;atlasId=NativeTarget.id(atlas);
  for(var a:List.of(shape,calc,shade,light,aoMaker,sc))a.setAccessible(true);
  glBindTexture(GL_TEXTURE_2D,atlasId);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST_MIPMAP_LINEAR);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAX_LEVEL,4);
 }
 List<?> elements(String model)throws Exception{
  if(cache.containsKey(model))return cache.get(model);
  String path="block/"+model;
  for(int i=0;i<12;i++){
   try(var in=new InputStreamReader(resource("models/"+path+".json"),StandardCharsets.UTF_8)){
    var m=c("gyy").getMethod("a",Reader.class).invoke(null,in);
    var geometry=call(m,"a");
    if(geometry!=null){
     var list=(List<?>)call(geometry,"a");
     if(!list.isEmpty()){cache.put(model,list);return list;}
    }
    path=call(m,"f").toString().replace("minecraft:","");
   }
  }
  throw new IOException(model);
 }
 Object sprite(int slot,String name,int size,int[] data)throws Exception{
  Object bitmap;
  if(data==null){
   try(var in=resource("textures/block/"+name+".png")){bitmap=image.getMethod("a",InputStream.class).invoke(null,in);}
  }else{
   bitmap=image.getConstructor(int.class,int.class,boolean.class).newInstance(size,size,false);
   var address=image.getDeclaredField("h");address.setAccessible(true);
   var dst=org.lwjgl.system.MemoryUtil.memIntBuffer(address.getLong(bitmap),data.length);
   for(int v:data)dst.put((v&0xff00ff00)|((v>>>16)&255)|((v&255)<<16));
  }
  var id=makeName.invoke(null,"minecraft","block/"+name);
  var dims=c("htf").getConstructor(int.class,int.class).newInstance(size,size);
  var content=sprite.getConstructor(loc,c("htf"),image,c("axq")).newInstance(id,dims,bitmap,empty);
  try{
   increase.invoke(content,4);upload.invoke(content,slot*512,0,atlas);
   return sc.newInstance(id,content,1024,1024,slot*512,0);
  }finally{((AutoCloseable)content).close();}
 }
 record Vertex(float x,float y,float z,float u,float v,float color,int uv2){}
 List<Vertex> mesh(Block spec,Object tex,int offsetX,int offsetZ,boolean floor)throws Exception{
  if(!floor)selected=state(spec.state());
  var at=floor?c("jb").getConstructor(int.class,int.class,int.class).newInstance(offsetX,-1,offsetZ):pos;
  var blockState=floor?stone:selected;
  var list=new ArrayList<Vertex>();
  for(var elem:elements(spec.model())){
   for(var entry:((Map<?,?>)call(elem,"c")).entrySet()){
    var q=bake.invoke(null,call(elem,"a"),call(elem,"b"),entry.getValue(),tex,entry.getKey(),rotation,call(elem,"d"),call(elem,"e"),call(elem,"f"));
    var raw=(int[])call(q,"b");var dir=call(q,"d");
    var storage=aoMaker.newInstance();
    shape.invoke(null,view,blockState,at,raw,dir,storage);
    calc.invoke(storage,view,blockState,at,dir,call(q,"f"));
    float[] colors=(float[])shade.get(storage);int[] lights=(int[])light.get(storage);
    for(int i:new int[]{0,1,2,2,3,0}){
     int off=i*8;
     list.add(new Vertex(Float.intBitsToFloat(raw[off]),Float.intBitsToFloat(raw[off+1]),Float.intBitsToFloat(raw[off+2]),
       Float.intBitsToFloat(raw[off+4]),Float.intBitsToFloat(raw[off+5]),colors[i],lights[i]));
    }
   }
  }
  return list;
 }
 static void boot()throws Exception{
  c("ac").getMethod("a").invoke(null);c("amg").getMethod("a").invoke(null);
 }
}
