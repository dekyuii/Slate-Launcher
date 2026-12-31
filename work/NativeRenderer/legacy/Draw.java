package lab;
import java.io.*;
import java.nio.*;
import java.util.*;
import java.nio.charset.StandardCharsets;
import org.joml.Matrix4f;
import org.joml.Vector3f;
import static lab.Models.*;
import static org.lwjgl.opengl.GL33.*;

final class NativeTarget implements AutoCloseable{
 NativeTarget(long w){
  int color=glGenTextures();glBindTexture(GL_TEXTURE_2D,color);
  glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,960,540,0,GL_BGRA,GL_UNSIGNED_BYTE,0L);
  Probe.src=Probe.fb(GL_TEXTURE_2D,color);
  glBindRenderbuffer(GL_RENDERBUFFER,glGenRenderbuffers());
  glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,960,540);
  glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,glGetInteger(GL_RENDERBUFFER_BINDING));
 }
 public void close(){}
}
final class Draw{
 final Models models=new Models();
 final int vao=glGenVertexArrays(),buf=glGenBuffers(),shader=glCreateProgram();
 final Object bakery=c("ggd").getConstructor().newInstance();
 final java.lang.reflect.Method bake=c("ggd").getMethod("a",Vector3f.class,Vector3f.class,c("gfy"),c("gql"),c("ji"),c("gsv"),c("gfz"),boolean.class);
 final Map<String,Object> parsed=new HashMap<>();
 final ByteBuffer vertices=ByteBuffer.allocateDirect(32*100000).order(ByteOrder.nativeOrder());
 String key="",meta="";
 int count,chosen=-1;
 List<Catalog.Plan> plans;
 Matrix4f gui=new Matrix4f();
 boolean flat;
 int u(String k){return glGetUniformLocation(shader,k);}
 String read(String path)throws Exception{
  try(var in=models.cat.vanillaInput("assets/minecraft/shaders/"+path)){return new String(in.readAllBytes(),StandardCharsets.UTF_8);}
 }
 Draw(NativeTarget target)throws Exception{
  for(int type:new int[]{GL_VERTEX_SHADER,GL_FRAGMENT_SHADER}){
   int sh=glCreateShader(type);
   String text=read("core/rendertype_entity_cutout_no_cull."+(type==GL_VERTEX_SHADER?"vsh":"fsh"));
   for(String inc:List.of("fog.glsl","light.glsl"))text=text.replace("#moj_import <"+inc+">",read("include/"+inc).replace("#version 150",""));
   glShaderSource(sh,text);glCompileShader(sh);
   if(glGetShaderi(sh,GL_COMPILE_STATUS)==0)throw new IOException(glGetShaderInfoLog(sh));
   glAttachShader(shader,sh);glDeleteShader(sh);
  }
  String[] attr={"Position","UV0","Normal","Color","UV1","UV2"};
  for(int i=0;i<attr.length;i++)glBindAttribLocation(shader,i,attr[i]);
  glLinkProgram(shader);if(glGetProgrami(shader,GL_LINK_STATUS)==0)throw new IOException(glGetProgramInfoLog(shader));
  glUseProgram(shader);glUniform1f(u("FogStart"),48);glUniform1f(u("FogEnd"),64);
  glUniform4f(u("ColorModulator"),1,1,1,1);
  glBindVertexArray(vao);glBindBuffer(GL_ARRAY_BUFFER,buf);
  glVertexAttribPointer(0,3,GL_FLOAT,false,32,0L);glVertexAttribPointer(1,2,GL_FLOAT,false,32,12L);
  glVertexAttribPointer(2,3,GL_FLOAT,false,32,20L);
  for(int i=0;i<3;i++)glEnableVertexAttribArray(i);
  glVertexAttrib4f(3,1,1,1,1);glVertexAttribI2i(4,0,0);glVertexAttribI2i(5,0,0);
  // Inventory has no damage overlay and uses full brightness.
  for(int i=1;i<=2;i++){
   glUniform1i(u("Sampler"+i),i);glActiveTexture(GL_TEXTURE0+i);glBindTexture(GL_TEXTURE_2D,glGenTextures());
   glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,1,1,0,GL_RGBA,GL_UNSIGNED_BYTE,new int[]{-1});
   glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);
  }
  glActiveTexture(GL_TEXTURE0);
 }
 Object parse(String k)throws Exception{
  if(!parsed.containsKey(k))parsed.put(k,c("ggb").getMethod("a",Reader.class).invoke(null,new StringReader(models.cat.models.get(k).json().toString())));
  return parsed.get(k);
 }
 void mesh(Catalog.Plan p)throws Exception{
  vertices.clear();gui.identity();flat=false;
  for(var part:p.parts()){
   var model=models.cat.models.get(part.id());if(model==null)continue;
   var elements=new ArrayList<Object>();flat=model.generated();
   String parent=part.id();
   for(int i=0;i<24;i++){
    var m=models.cat.models.get(parent);if(m==null)break;
    if(m.json().has("display")&&m.json().getAsJsonObject("display").has("gui")){
     Object pose=c("fbi").getConstructor().newInstance();
     Object t=c("ggi").getMethod("a",c("cun")).invoke(call(parse(parent),"h"),field("cun","g"));
     c("ggh").getMethod("a",boolean.class,c("fbi")).invoke(t,false,pose);
     gui.set((Matrix4f)call(call(pose,"c"),"a"));break;
    }
    parent=Catalog.id(Catalog.str(m.json(),"parent"));
   }
   if(flat){
    var gen=c("gge").getDeclaredMethod("a",int.class,String.class,c("gqf"));gen.setAccessible(true);
    for(int i=0;i<5;i++){
     String layer="layer"+i,texture=Catalog.resolve(model,"#"+layer);if(texture.isEmpty())break;
     elements.addAll((List<?>)gen.invoke(c("gge").getConstructor().newInstance(),i,layer,models.tile(texture).data()));
    }
   }else if(!model.geometry().isEmpty())elements.addAll((List<?>)call(parse(model.geometry()),"a"));
   var rotation=c("gsn").getMethod("a",int.class,int.class).invoke(null,part.x(),part.y());
   for(Object elem:elements){
    Class<?> el=c("gfx");
    for(var e:((Map<?,?>)el.getField("c").get(elem)).entrySet()){
     String ref=(String)call(e.getValue(),"c");String tex=Catalog.resolve(model,model.textures().containsKey(ref)?"#"+ref:ref);if(tex.isEmpty())continue;
     var q=bake.invoke(bakery,el.getField("a").get(elem),el.getField("b").get(elem),e.getValue(),models.tile(tex).sprite(),e.getKey(),rotation,el.getField("d").get(elem),el.getField("e").get(elem));
     int[] data=(int[])call(q,"b");var normal=(Vector3f)call(call(q,"e"),"m");
     for(int i:new int[]{0,1,2,2,3,0}){
      int j=i*8;vertices.putInt(data[j]).putInt(data[j+1]).putInt(data[j+2]).putInt(data[j+4]).putInt(data[j+5]).putFloat(normal.x).putFloat(normal.y).putFloat(normal.z);
     }
    }
   }
  }
  if(vertices.position()==0)throw new IOException("No 1.21.1 inventory geometry");
  count=vertices.position()/32;glBindBuffer(GL_ARRAY_BUFFER,buf);glBufferData(GL_ARRAY_BUFFER,vertices.flip(),GL_STREAM_DRAW);
 }
 String frame(String id,String metadata,int index,int w,int h,int[] pixels,float yaw,float pitch,float distance,float dx,float dy,float time,int flags,int mode,int action,int sky,int lamp,int biome,int brightness,int graphics,int rx,int ry,int rw,int rh)throws Exception{
  boolean reset=(flags&128)!=0||!id.equals(key)||metadata!=null&&!metadata.equals(meta);
  if(reset){models.clear();key=id;meta=metadata==null?"":metadata;plans=models.cat.choices(id);chosen=-1;}
  if(plans.isEmpty()||plans.getFirst().parts().isEmpty())throw new IOException("1.21.1 supports inventory models only");
  if(index>=plans.size())index=0;
  if(pixels!=null)models.put(id,w,h,pixels,meta);
  boolean change=chosen!=index;
  if(change||pixels!=null&&flat)mesh(plans.get(index));chosen=index;
  if((flags&16)==0)models.animate(time);
  glBindFramebuffer(GL_FRAMEBUFFER,Probe.src);glViewport(0,0,960,540);glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);
  glClearColor(.073f,.073f,.073f,1);glClear(GL_COLOR_BUFFER_BIT|GL_DEPTH_BUFFER_BIT);
  glEnable(GL_BLEND);glBlendFunc(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA);
  glBindVertexArray(vao);glUseProgram(shader);glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,models.atlasId);
  var mv=new Matrix4f().translation(dx,dy,-5).rotateX(pitch).rotateY(yaw).mul(gui).translate(-.5f,-.5f,-.5f);
  float z=distance*.30f;
  glUniformMatrix4fv(u("ProjMat"),false,new Matrix4f().ortho(-z*16/9,z*16/9,-z,z,.01f,48).get(new float[16]));
  glUniformMatrix4fv(u("ModelViewMat"),false,mv.get(new float[16]));
  for(int i=0;i<2;i++){
   var f=c("faf").getDeclaredField((flat?"ab":"ef").substring(i,i+1));f.setAccessible(true);
   var light=new Vector3f((Vector3f)f.get(null));new Matrix4f(mv).invert().transformDirection(light).normalize();
   glUniform3f(u("Light"+i+"_Direction"),light.x,light.y,light.z);
  }
  glDrawArrays(GL_TRIANGLES,0,count);
  return "Inventory 1.21.1\t"+(models.moving()&&(flags&16)==0?1:0)+"\t4"+(change?"\t"+String.join("\t",plans.stream().map(Catalog.Plan::name).toList()):"");
 }
}