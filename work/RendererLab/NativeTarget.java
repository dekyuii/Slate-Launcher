package lab;
import java.lang.reflect.*;
import java.util.*;
import com.mojang.blaze3d.systems.RenderSystem;
import com.mojang.blaze3d.textures.*;
import static org.lwjgl.opengl.GL30.*;
final class NativeTarget implements AutoCloseable {
 final Object target;
 final int color;
 final GpuTexture atlas;
 final Class<?> image=Class.forName("fne"),sprite=Class.forName("hrk"),location=Class.forName("ame"),size=Class.forName("htf"),meta=Class.forName("axq");
 final Object resource=location.getMethod("a",String.class,String.class).invoke(null,"slate","probe");
 final Object dims=size.getConstructor(int.class,int.class).newInstance(16,16),empty=meta.getField("a").get(null);
 final Constructor<?> make=image.getConstructor(int.class,int.class,boolean.class),contents=sprite.getConstructor(location,size,image,meta);
 final Method set=image.getMethod("b",int.class,int.class,int.class),increase=sprite.getMethod("a",int.class),upload=sprite.getMethod("a",int.class,int.class,GpuTexture.class);
 static int id(Object texture)throws Exception{return (int)texture.getClass().getMethod("a").invoke(texture);}
 NativeTarget(long window)throws Exception{
  RenderSystem.initRenderThread();
  RenderSystem.initRenderer(window,0,false,(a,b)->null,false);
  target=Class.forName("fmr").getConstructor(String.class,int.class,int.class,boolean.class).newInstance("Slate",960,540,true);
  color=id(target.getClass().getMethod("c").invoke(target));
  atlas=RenderSystem.getDevice().createTexture("probe",GpuTexture.USAGE_COPY_DST|GpuTexture.USAGE_COPY_SRC|GpuTexture.USAGE_TEXTURE_BINDING|GpuTexture.USAGE_RENDER_ATTACHMENT,TextureFormat.RGBA8,1024,1024,1,5);
 }
 void edit(int i)throws Exception{
  var base=make.newInstance(16,16,true);
  try(var data=(AutoCloseable)contents.newInstance(resource,dims,base,empty)){
   set.invoke(base,5,6,0xff000000|((i&255)<<16)|0x2a71);
   increase.invoke(data,4);upload.invoke(data,64,32,atlas);
  }
 }
 void bake()throws Exception{
  var sc=Class.forName("hrq").getDeclaredConstructor(location,sprite,int.class,int.class,int.class,int.class);
  sc.setAccessible(true);
  var face=Class.forName("gyw").getConstructors()[0].newInstance(null,-1,"#probe",null,Class.forName("i").getField("a").get(null));
  var rotation=Class.forName("hts").getField("a").get(null);
  var makeQuad=Arrays.stream(Class.forName("gzc").getMethods()).filter(m->m.getParameterCount()==9).findFirst().orElseThrow();
  try(var data=(AutoCloseable)contents.newInstance(resource,dims,make.newInstance(16,16,true),empty)){
   var tile=sc.newInstance(resource,data,1024,1024,64,32);
   int faces=0;
   for(var dir:Class.forName("jh").getEnumConstants()){
    var quad=makeQuad.invoke(null,new org.joml.Vector3f(0),new org.joml.Vector3f(16),face,tile,dir,rotation,null,true,0);
    int[] raw=(int[])quad.getClass().getMethod("b").invoke(quad);
    if(raw.length!=32)throw new Error("quad");
    for(int i=0;i<32;i+=8){
     float u=Float.intBitsToFloat(raw[i+4])*1024,v=Float.intBitsToFloat(raw[i+5])*1024;
     if(!(u>=64&&u<=80&&v>=32&&v<=48))throw new Error("UV outside sprite: "+u+" "+v);
    }
    faces++;
   }
   if(faces!=6)throw new Error("face count");
   System.err.println("Vanilla FaceBakery: 6 quads, 24 UV bounds checks passed");
  }
 }
 void test()throws Exception{
  bake();
  long[] timings=new long[400];
  for(int i=-100;i<400;i++){
   long t=System.nanoTime();edit(i);glFinish();if(i>=0)timings[i]=System.nanoTime()-t;
  }
  Arrays.sort(timings);
  glBindTexture(GL_TEXTURE_2D,id(atlas));
  int[] out=new int[1024*1024];glGetTexImage(GL_TEXTURE_2D,0,GL_BGRA,GL_UNSIGNED_BYTE,out);
  if(out[38*1024+69]!=0xff8f2a71||glGetError()!=0)throw new Error("atlas mismatch "+Integer.toHexString(out[38*1024+69]));
  System.err.println("SpriteContents + native atlas upload p50/p95 us "+timings[199]/1000.0+" "+timings[379]/1000.0);
 }
 public void close()throws Exception{atlas.close();target.getClass().getMethod("a").invoke(target);RenderSystem.getDevice().close();}
}
