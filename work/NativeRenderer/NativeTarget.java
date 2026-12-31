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
 GpuTexture large;
 GpuTexture atlas(int side){
  if(side==1024)return atlas;
  if(large==null)large=makeAtlas(side);return large;
 }
 GpuTexture makeAtlas(int side){
  return RenderSystem.getDevice().createTexture("Slate atlas",GpuTexture.USAGE_COPY_DST|GpuTexture.USAGE_COPY_SRC|GpuTexture.USAGE_TEXTURE_BINDING|GpuTexture.USAGE_RENDER_ATTACHMENT,TextureFormat.RGBA8,side,side,1,5);
 }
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
  atlas=makeAtlas(1024);
 }
 public void close()throws Exception{if(large!=null)large.close();atlas.close();target.getClass().getMethod("a").invoke(target);RenderSystem.getDevice().close();}
}
