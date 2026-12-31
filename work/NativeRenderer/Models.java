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
 static Object state(String s)throws Exception{return call(field("dqb",s),"m");}
 final Object air=state("a"),stone=state("b"),pos=c("jb").getConstructor(int.class,int.class,int.class).newInstance(0,0,0);
 Object selected;
 LightRoom room;
 int sky=15,block=0;
 boolean adjacent,base,smooth=true;
 final Object view=Proxy.newProxyInstance(Models.class.getClassLoader(),new Class[]{c("dlv")},(o,m,args)->{
  if(m.getReturnType()==c("fal"))return call(c("dlv").getMethod("a_",c("jb")).invoke(o,args[0]),"y");
  if(m.getReturnType()==int.class&&args!=null&&args.length==2&&args[1]!=null&&c("dme").isInstance(args[1]))return 0x3f76e4;
  if(m.getName().equals("a_")){
   int y=(int)call(args[0],"v"),x=(int)call(args[0],"u"),z=(int)call(args[0],"w");
   if(y==0&&(x==0||adjacent&&Math.abs(x)==1)&&z==0)return selected;
   return base&&y==-1&&Math.abs(x)<=1&&Math.abs(z)<=1?stone:air;
  }
  if(m.getReturnType()==float.class){
   // BlockAndTintGetter.getShade contract for a normal overworld, by Direction ordinal.
   return !(boolean)args[1]?1f:switch(((Enum<?>)args[0]).ordinal()){case 0->.5f;case 1->1f;case 2,3->.8f;default->.6f;};
  }
  if(m.getReturnType()==int.class&&args!=null&&args[0] instanceof Enum<?> e)return room!=null?room.read(e.ordinal()==0,args[1]):e.ordinal()==0?sky:block;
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
 final NativeTarget engine;
 GpuTexture atlas;
 int atlasId,side;
 final Map<String,List<?>> cache=new HashMap<>();
 Models(NativeTarget engine)throws Exception{
  this.engine=engine;
  for(var a:List.of(shape,calc,shade,light,aoMaker,sc))a.setAccessible(true);
  resize(1024);
 }
 void resize(int target)throws Exception{
  if(side==target)return;
  atlas=engine.atlas(target);atlasId=NativeTarget.id(atlas);side=target;
  glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,atlasId);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST_MIPMAP_LINEAR);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAX_LEVEL,4);
 }
 
 record Vertex(float x,float y,float z,float u,float v,int color,int uv2,float nx,float ny,float nz){}
 final Catalog cat= new Catalog(System.getProperty("slate.folder","."),System.getProperty("slate.prefix",""));
 record Tile(Object sprite,Object data,Object ticker,int x,int y,int w,int h) implements AutoCloseable{
  public void close()throws Exception{if(ticker!=null)((AutoCloseable)ticker).close();((AutoCloseable)data).close();}
 }
 final Map<String,Tile> tiles=new LinkedHashMap<>();
 int ox,oy,row,pass,biome;
 String active;
 float tick;
 final Map<String,int[]> maps=new HashMap<>();
 void clear()throws Exception{
  for(var t:tiles.values())t.close();
  tiles.clear();ox=oy=row=0;tick=-1;
 }
 void animate(float now)throws Exception{
  if(tick<0||now<tick){tick=now;return;}
  if(now-tick<.05f)return;
  glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,atlasId);
  for(int n=0;n<4&&now-tick>=.05f;n++,tick+=.05f)for(var t:tiles.values())if(t.ticker!=null)c("hrq$a").getMethod("a",GpuTexture.class).invoke(t.ticker,atlas);
  if(now-tick>.2f)tick=now;
 }
 boolean moving(){for(var t:tiles.values())if(t.ticker!=null)return true;return false;}
 Tile tile(String id)throws Exception{
  if(tiles.containsKey(id))return tiles.get(id);
  String path=Catalog.path("textures",id,".png");

  boolean safe=id.matches("[a-z0-9_.-]+:[a-z0-9_./-]+")&&!id.contains("..");
  if(!safe)throw new IOException("Invalid texture path");
  if(Probe.out!=null){
   var bytes=id.getBytes(java.nio.charset.StandardCharsets.UTF_8);
   Probe.out.writeLong(-1);Probe.out.writeLong(0);Probe.out.writeInt(bytes.length);Probe.out.write(bytes);Probe.out.flush();
   int w=Probe.in.readInt();
   if(w!=0){
    int h=Probe.in.readInt();String metadata=Probe.string(Probe.in);
    if(w<1||h<1||(long)w*h>1048576)throw new IOException("Invalid companion sprite");
    var data=new int[w*h];for(int i=0;i<data.length;i++)data[i]=Probe.in.readInt();
    return put(id,w,h,data,metadata);
   }
  }
  java.awt.image.BufferedImage img;
  // Slate imports the source PNGs into draft layers. A removed layer must reveal vanilla.
  try(var in=Probe.out==null?cat.input(path):cat.vanillaInput(path)){
   try(var stream=new javax.imageio.stream.MemoryCacheImageInputStream(in)){
    var reader=javax.imageio.ImageIO.getImageReadersByFormatName("png").next();
    try{reader.setInput(stream);if(reader.getWidth(0)>1024||reader.getHeight(0)>4096||reader.getWidth(0)*reader.getHeight(0)>1048576)throw new IOException("Texture too large");img=reader.read(0);}finally{reader.dispose();}
   }
  }
  String meta="";
  if(Probe.out==null?cat.paths.contains(path+".mcmeta"):cat.vanilla.getEntry(path+".mcmeta")!=null)try(var in=Probe.out==null?cat.input(path+".mcmeta"):cat.vanillaInput(path+".mcmeta")){meta=new String(in.readAllBytes(),StandardCharsets.UTF_8);}
  return put(id,img.getWidth(),img.getHeight(),img.getRGB(0,0,img.getWidth(),img.getHeight(),null,0,img.getWidth()),meta);
 }
 Tile put(String id,int w,int h,int[] pixels,String meta)throws Exception{
  int fw=w,fh=h;Object metadata=empty;
  if(!meta.isBlank()){
   var root=com.google.gson.JsonParser.parseString(meta).getAsJsonObject();
   if(root.has("animation")){
    var a=root.getAsJsonObject("animation");
    fw=a.has("width")?a.get("width").getAsInt():a.has("height")?w:Math.min(w,h);
    fh=a.has("height")?a.get("height").getAsInt():a.has("width")?h:Math.min(w,h);
    metadata=c("axq").getMethod("a",InputStream.class).invoke(null,new ByteArrayInputStream(meta.getBytes(StandardCharsets.UTF_8)));
   }
  }
  if(fw<16||fh<16||w%fw!=0||h%fh!=0||fw>1024||fh>1024)throw new IOException("Unsupported frame dimensions");
  Tile old=tiles.get(id);int left,top;
  if(old!=null){left=old.x;top=old.y;if(old.w!=fw||old.h!=fh)throw new IOException("Frame dimensions changed");}
  else{
   if(ox+fw>side){ox=0;oy+=row;row=0;}
   if(oy+fh>side)throw new IOException("Atlas full");
   left=ox;top=oy;ox+=(fw+15)&~15;row=Math.max(row,(fh+15)&~15);
  }
  Object nativeImage=image.getConstructor(int.class,int.class,boolean.class).newInstance(w,h,false);
  AutoCloseable owner=(AutoCloseable)nativeImage;
  try{
   var address=image.getDeclaredField("h");address.setAccessible(true);
   var dst=org.lwjgl.system.MemoryUtil.memIntBuffer(address.getLong(nativeImage),pixels.length);
   for(int v:pixels)dst.put((v&0xff00ff00)|((v>>>16)&255)|((v&255)<<16));
   var dims=c("htf").getConstructor(int.class,int.class).newInstance(fw,fh);
   var name=loc.getMethod("a",String.class).invoke(null,id);
   var data=sprite.getConstructor(loc,c("htf"),image,c("axq")).newInstance(name,dims,nativeImage,metadata);
   owner=(AutoCloseable)data;increase.invoke(data,4);
   glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,atlasId);upload.invoke(data,left,top,atlas);
   var tex=sc.newInstance(name,data,side,side,left,top);
   var t=new Tile(tex,data,call(tex,"g"),left,top,fw,fh);
   tiles.put(id,t);owner=null;if(old!=null)old.close();return t;
  }finally{if(owner!=null)owner.close();}
 }
 int tint(String key)throws Exception{
  boolean leaf=key.contains("leaves")||key.contains("vine");
  String name=leaf?"foliage":"grass";
  Class<?> type=c(leaf?"dmp":"dms");
  if(!maps.containsKey(name)){
   try(var in=cat.input("assets/minecraft/textures/colormap/"+name+".png")){
    var img=javax.imageio.ImageIO.read(in);var data=img.getRGB(0,0,256,256,null,0,256);
    type.getMethod("a",int[].class).invoke(null,(Object)data);maps.put(name,data);
   }
  }
  double[] temp={.8,.7,.25,.95,1},rain={.4,.8,.8,.9,0};
  return (int)type.getMethod("a",double.class,double.class).invoke(null,temp[biome],rain[biome]);
 }
 static int rgb(int tint,float f){return 0xff000000|((int)((tint>>16&255)*f))|((int)((tint>>8&255)*f)<<8)|((int)((tint&255)*f)<<16);}
 // Sample the same fixed position as the isolated reference world.
 void chooseVariant(List<Catalog.Plan> plans)throws Exception{
  if(plans.size()<2||!cat.weights.containsKey(plans.getFirst()))return;
  var first=plans.getFirst();
  String group=first.name().split(" #")[0];
  Object builder=c("bvt").getMethod("b").invoke(null);
  var add=c("bvt$a").getMethod("a",Object.class,int.class);
  for(var plan:plans)if(plan.state().equals(first.state())&&plan.name().split(" #")[0].equals(group)&&cat.weights.containsKey(plan))
   add.invoke(builder,plan,cat.weights.get(plan));
  Object origin=c("jb").getConstructor(int.class,int.class,int.class).newInstance(0,201,0);
  Object seed=c("eeb").getMethod("b",c("jb")).invoke(registryState(first),origin);
  Object rng=c("bck").getMethod("a",long.class).invoke(null,seed);
  Object chosen=c("bvt").getMethod("b",c("bck")).invoke(call(builder,"a"),rng);
  Collections.swap(plans,0,plans.indexOf(chosen));
 }
 Object registryState(Catalog.Plan spec)throws Exception{
  String id=spec.state();
  var registry=field("mm","e");var name=loc.getMethod("a",String.class).invoke(null,id);
  var b=registry.getClass().getMethod("a",loc).invoke(registry,name);
  var state=c("dpz").getMethod("m").invoke(b);
  if(state==air)return stone;
  int split=spec.name().indexOf(" · ");
  if(split>=0){
   String variant=spec.name().substring(split+3).split(" #")[0];
   var flags=new HashMap<String,String>();
   if(variant.contains("=")){
    for(var token:variant.split(",")){int eq=token.indexOf('=');if(eq>0)flags.put(token.substring(0,eq),token.substring(eq+1));}
   }else if(variant.equals("alone")||variant.matches("[NESW]+")){
    for(String d:List.of("north","south","east","west"))flags.put(d,Boolean.toString(variant.contains(d.substring(0,1).toUpperCase(Locale.ROOT))));
   }
   for(var property:(Collection<?>)call(state,"F")){
    String value=flags.get(call(property,"f"));if(value==null)continue;
    var parsed=(Optional<?>)c("efe").getMethod("b",String.class).invoke(property,value);
    if(parsed.isPresent())state=c("eed").getMethod("b",c("efe"),Comparable.class).invoke(state,property,parsed.get());
   }
  }
  return state;
 }
 List<Vertex> mesh(Catalog.Plan spec,int offsetX,int offsetZ,boolean floor)throws Exception{
  if(!floor&&spec.parts().isEmpty())return new Liquids().render(this,spec.state().equals("minecraft:water"));
  if(!floor){
   selected=spec.item()?stone:registryState(spec);
   int layer=((Enum<?>)c("gxd").getMethod("a",c("eeb")).invoke(null,selected)).ordinal();
   pass=spec.item()?1:layer==3?2:layer==0?0:1;
  }
  var at=floor||offsetX!=0?c("jb").getConstructor(int.class,int.class,int.class).newInstance(offsetX,floor?-1:0,offsetZ):pos;
  var blockState=floor?stone:selected;
  var list=new ArrayList<Vertex>();
  for(var part:spec.parts()){
   var model=cat.models.get(part.id());if(model==null)continue;
   var elements=new ArrayList<Object>();
   if(model.generated()){
    var generate=c("gzd").getDeclaredMethod("a",int.class,String.class,sprite);generate.setAccessible(true);
    for(int i=0;i<5;i++){
     String layer="layer"+i,tex=Catalog.resolve(model,"#"+layer);if(tex.isEmpty())break;
     elements.addAll((List<?>)generate.invoke(null,i,layer,tile(tex).data));
    }
   }else if(!model.geometry().isEmpty()){
    String key=model.geometry();
    if(!cache.containsKey(key)){
     Object parsed=c("gyy").getMethod("a",Reader.class).invoke(null,new StringReader(cat.models.get(key).json().toString()));
     cache.put(key,(List<?>)call(call(parsed,"a"),"a"));
    }
    elements.addAll(cache.get(key));
   }
   var angles=c("i").getEnumConstants();
   Object rot=c("hts").getMethod("a",c("i"),c("i")).invoke(null,angles[Math.floorMod(part.x()/90,4)],angles[Math.floorMod(part.y()/90,4)]);
   if(part.lock())rot=call(rot,"c");
   for(var elem:elements)for(var entry:((Map<?,?>)call(elem,"c")).entrySet()){
    String ref=(String)call(entry.getValue(),"c");if(!ref.startsWith("#")&&model.textures().containsKey(ref))ref="#"+ref;
    String key=Catalog.resolve(model,ref);
    if(key.isEmpty())continue;
    var tex=tile(key).sprite;
    var q=bake.invoke(null,call(elem,"a"),call(elem,"b"),entry.getValue(),tex,entry.getKey(),rot,call(elem,"d"),call(elem,"e"),call(elem,"f"));
    var raw=(int[])call(q,"b");var dir=call(q,"d");var normal=(org.joml.Vector3f)call(dir,"m");
    if((base||adjacent)&&call(entry.getValue(),"a")!=null){
     int x=offsetX+(int)call(dir,"j"),y=(floor?-1:0)+(int)call(dir,"k"),z=offsetZ+(int)call(dir,"l");
     Object other=y==0&&z==0&&(x==0||adjacent&&Math.abs(x)==1)?selected:base&&y==-1&&Math.abs(x)<=1&&Math.abs(z)<=1?stone:air;
     if(other!=air&&!(boolean)c("dpz").getMethod("a",c("eeb"),c("eeb"),c("jh")).invoke(null,blockState,other,dir))continue;
    }
    var storage=aoMaker.newInstance();
    shape.invoke(null,view,blockState,at,raw,dir,storage);
    calc.invoke(storage,view,blockState,at,dir,call(q,"f"));
    float[] colors=(float[])shade.get(storage);int[] lights=(int[])light.get(storage);
    int tint=(!model.generated()&&(int)call(q,"c")>=0)?tint(key):0xffffff;
    if(model.generated()&&cat.defaults.containsKey(spec.state())){
     int layer=(int)call(q,"c");var defaults=cat.defaults.get(spec.state());
     if(layer>=0&&layer<defaults.size())tint=defaults.get(layer);
    }
    if(!smooth||Boolean.FALSE.equals(cat.models.get(part.id()).json().has("ambientocclusion")?cat.models.get(part.id()).json().get("ambientocclusion").getAsBoolean():true)){
     float shadeValue=(float)c("dlv").getMethod("a",c("jh"),boolean.class).invoke(view,dir,call(q,"f"));
     Arrays.fill(colors,shadeValue);if(room==null)Arrays.fill(lights,(sky<<20)|(block<<4));
    }
    for(int i:new int[]{0,1,2,2,3,0}){
     int off=i*8;
     list.add(new Vertex(Float.intBitsToFloat(raw[off]),Float.intBitsToFloat(raw[off+1]),Float.intBitsToFloat(raw[off+2]),
       Float.intBitsToFloat(raw[off+4]),Float.intBitsToFloat(raw[off+5]),rgb(tint,spec.item()?1:colors[i]),spec.item()?(sky<<20|block<<4):lights[i],normal.x,normal.y,normal.z));
    }
    if(list.size()>100000)throw new IOException("Geometry limit");
   }
  }
  if(list.isEmpty()&&!floor&&offsetX==0)throw new IOException("No baked faces");
  return list;
 }
 static void boot()throws Exception{
  c("ac").getMethod("a").invoke(null);c("amg").getMethod("a").invoke(null);
  c("gxd").getMethod("a",boolean.class).invoke(null,true);
  // Bootstrap has no server datapack reload. Bind the vanilla source + flowing holders.
  var bind=c("jl$c").getDeclaredMethod("a",Collection.class);bind.setAccessible(true);
  for(String f:List.of("b","c","d","e")){
   Object holder=call(field("fam",f),"k");
   bind.invoke(holder,List.of(field("azu",f.equals("b")||f.equals("c")?"a":"b")));
  }
 }
}

