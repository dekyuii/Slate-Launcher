package lab;
import java.nio.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import org.joml.Matrix4f;
import static org.lwjgl.opengl.GL33.*;

final class Draw {
 static final int W=960,H=540;
 final Models models;
 final int vao=glGenVertexArrays(),vbo=glGenBuffers(),depth=glGenRenderbuffers();
 final int[] terrain=new int[2];
 int light,blockCount,total;
 final int[] buffers=new int[4];
 Object stone,sprite;
 int chosen=-1,size;
 boolean stand;
 long edits;
 static String shader(String path)throws Exception{
  try(var file=Models.resource("shaders/"+path)){
   String text=new String(file.readAllBytes(),StandardCharsets.UTF_8);
   for(String line:text.split("\\R"))if(line.startsWith("#moj_import <minecraft:"))
    text=text.replace(line,shader("include/"+line.substring(23,line.length()-1)));
   return path.startsWith("include/")?text.replace("#version 150",""):text;
  }
 }
 static int program(String vert,String frag,boolean cutout)throws Exception{
  int p=glCreateProgram();
  for(int stage:new int[]{GL_VERTEX_SHADER,GL_FRAGMENT_SHADER}){
   int s=glCreateShader(stage);
   String source=shader("core/"+(stage==GL_VERTEX_SHADER?vert+".vsh":frag+".fsh"));
   if(cutout)source=source.replace("#version 150","#version 150\n#define ALPHA_CUTOUT 0.1");
   glShaderSource(s,source);glCompileShader(s);
   if(glGetShaderi(s,GL_COMPILE_STATUS)==0)throw new Exception(glGetShaderInfoLog(s));
   glAttachShader(p,s);glDeleteShader(s);
  }
  glBindAttribLocation(p,0,"Position");glBindAttribLocation(p,1,"Color");
  glBindAttribLocation(p,2,"UV0");glBindAttribLocation(p,3,"UV2");
  glLinkProgram(p);
  if(glGetProgrami(p,GL_LINK_STATUS)==0)throw new Exception(glGetProgramInfoLog(p));
  return p;
 }
 void ubo(int index,float[] data){
  glBindBuffer(GL_UNIFORM_BUFFER,buffers[index]);glBufferData(GL_UNIFORM_BUFFER,data,GL_DYNAMIC_DRAW);
  glBindBufferBase(GL_UNIFORM_BUFFER,index,buffers[index]);
 }
 Draw(NativeTarget target)throws Exception{
  models=new Models(target);
  stone=models.sprite(1,"stone",16,null);
  for(int i=0;i<4;i++)buffers[i]=glGenBuffers();
  glBindVertexArray(vao);glBindBuffer(GL_ARRAY_BUFFER,vbo);
  light=glGenTextures();glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,light);
  glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,16,16,0,GL_RGBA,GL_UNSIGNED_BYTE,0L);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
  int lm=Probe.fb(GL_TEXTURE_2D,light);
  int lp=program("blit_screen","lightmap",false);
  glUseProgram(lp);glUniformBlockBinding(lp,glGetUniformBlockIndex(lp,"LightmapInfo"),3);
  ubo(3,new float[]{0,1,1.5f,0,0,0,0,0,1,1,1,0});
  glBufferData(GL_ARRAY_BUFFER,new float[]{0,0,2,0,0,2},GL_STATIC_DRAW);
  glVertexAttribPointer(0,2,GL_FLOAT,false,8,0L);glEnableVertexAttribArray(0);
  glViewport(0,0,16,16);glDisable(GL_DEPTH_TEST);glDisable(GL_CULL_FACE);glDisable(GL_BLEND);glDisable(GL_SCISSOR_TEST);
  glDrawArrays(GL_TRIANGLES,0,3);
  glDeleteFramebuffers(lm);glDeleteProgram(lp);
  Probe.src=Probe.fb(GL_TEXTURE_2D,target.color);
  glBindRenderbuffer(GL_RENDERBUFFER,depth);
  glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,W,H);
  glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,depth);
  if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)throw new Error("depth");
  for(int i=0;i<2;i++){
   int p=terrain[i]=program("terrain","terrain",i==1);
   glUseProgram(p);
   glUniform1i(glGetUniformLocation(p,"Sampler0"),0);glUniform1i(glGetUniformLocation(p,"Sampler2"),2);
   glUniformBlockBinding(p,glGetUniformBlockIndex(p,"DynamicTransforms"),0);
   glUniformBlockBinding(p,glGetUniformBlockIndex(p,"Projection"),1);
   glUniformBlockBinding(p,glGetUniformBlockIndex(p,"Fog"),2);
  }
  ubo(1,new Matrix4f().perspective((float)Math.toRadians(40),W/(float)H,.03f,100).get(new float[16]));
  ubo(2,new float[]{0,0,0,0,48,64,48,64,72,80,0,0});
  glVertexAttribPointer(0,3,GL_FLOAT,false,32,0L);
  glVertexAttribPointer(1,4,GL_UNSIGNED_BYTE,true,32,12L);
  glVertexAttribPointer(2,2,GL_FLOAT,false,32,16L);
  glVertexAttribIPointer(3,2,GL_INT,32,24L);
  for(int i=0;i<4;i++)glEnableVertexAttribArray(i);
  check("init");
 }
 static void check(String tag){int error=glGetError();if(error!=0)throw new Error(tag+" GL "+error);}
 void append(ByteBuffer data,List<Models.Vertex> v,float x,float y,float z){
  for(var a:v){
   int brightness=(int)(255*a.color());
   data.putFloat(x+a.x()).putFloat(y+a.y()).putFloat(z+a.z()).putInt(0xff000000|brightness*65793);
   data.putFloat(a.u()).putFloat(a.v()).putInt(a.uv2()&65535).putInt(a.uv2()>>>16);
  }
 }
 void frame(int index,int dim,int[] pixels,float yaw,float pitch,float distance,float dx,float dy,boolean floor,int sky,int lamp)throws Exception{
  var spec=Models.blocks[index];
  boolean rebuild=index!=chosen||size!=dim||stand!=floor||sky!=models.sky||lamp!=models.block;
  if(index!=chosen||dim!=size||pixels!=null){
   glActiveTexture(GL_TEXTURE0);
   glBindTexture(GL_TEXTURE_2D,models.atlasId);sprite=models.sprite(0,spec.texture(),dim,pixels);edits++;check("update");
  }
  if(rebuild){
   chosen=index;size=dim;stand=floor;models.sky=sky;models.block=lamp;models.base=floor;
   var data=ByteBuffer.allocateDirect(32*512).order(ByteOrder.nativeOrder());
   var v=models.mesh(spec,sprite,0,0,false);blockCount=v.size();
   append(data,v,0,0,0);
   if(stand){
    
    for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)append(data,models.mesh(Models.blocks[1],stone,x,z,true),x,-1,z);
   }
   check("build");total=data.position()/32;
   glBindBuffer(GL_ARRAY_BUFFER,vbo);glBufferData(GL_ARRAY_BUFFER,data.flip(),GL_STATIC_DRAW);
  }
  check("buffer");glBindFramebuffer(GL_FRAMEBUFFER,Probe.src);glViewport(0,0,W,H);
  glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);glDepthMask(true);glEnable(GL_CULL_FACE);glCullFace(GL_BACK);
  glDisable(GL_BLEND);glDisable(GL_SCISSOR_TEST);
  glClearColor(.073f,.073f,.073f,1);glClear(GL_DEPTH_BUFFER_BIT|GL_COLOR_BUFFER_BIT);
  check("clear");var transform=new float[44];
  new Matrix4f().translate(dx,dy,-distance).rotateX(pitch).rotateY(yaw).translate(-.5f,stand?-.15f:spec.model().equals("oak_trapdoor_bottom")?-.094f:-.5f,-.5f).get(transform);
  Arrays.fill(transform,16,20,1);ubo(0,transform);
  check("transform");glActiveTexture(GL_TEXTURE2);glBindTexture(GL_TEXTURE_2D,light);glBindSampler(2,0);
  glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,models.atlasId);glBindSampler(0,0);
  glBindVertexArray(vao);
  check("binding");if(stand){glUseProgram(terrain[0]);glDrawArrays(GL_TRIANGLES,blockCount,total-blockCount);}
  glUseProgram(terrain[spec.pass()==1?1:0]);
  if(spec.pass()==2){glEnable(GL_BLEND);glBlendFuncSeparate(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA,GL_ONE,GL_ONE_MINUS_SRC_ALPHA);}
  glDrawArrays(GL_TRIANGLES,0,blockCount);glDisable(GL_BLEND);
  check("draw");
 }
}



