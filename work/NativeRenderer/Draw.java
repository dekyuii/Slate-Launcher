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
 final int[] terrain=new int[6];
 int light,blockCount,total,damageStart,damageCount,damageFrame=-1;
 final int[] buffers=new int[6];
 final Subjects sub=new Subjects();
 int lm,lp,gloss,lightVao=glGenVertexArrays(),lightBuffer=glGenBuffers(),gamma=-1;
 String key="",meta="",kind="",lighting="";
 List<Catalog.Plan> plans=List.of();
 List<String> names=List.of();
 int prevGraphics,prevFlags,shape,prevAction,height;
 ByteBuffer mesh=ByteBuffer.allocateDirect(65536).order(ByteOrder.nativeOrder());
 Catalog.Plan plan;
 float center;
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
   String source=shader("core/"+(stage==GL_VERTEX_SHADER?(vert.equals("flat")?"entity":vert)+".vsh":frag+".fsh"));
   if(cutout)source=source.replace("#version 150","#version 150\n#define ALPHA_CUTOUT 0.1\n#define NO_OVERLAY");
   if(vert.equals("flat"))source=source.replace("#version 150","#version 150\n#define NO_CARDINAL_LIGHTING");
   glShaderSource(s,source);glCompileShader(s);
   if(glGetShaderi(s,GL_COMPILE_STATUS)==0)throw new Exception(glGetShaderInfoLog(s));
   glAttachShader(p,s);glDeleteShader(s);
  }
  glBindAttribLocation(p,0,"Position");glBindAttribLocation(p,1,"Color");
  glBindAttribLocation(p,2,"UV0");glBindAttribLocation(p,3,"UV2");
  glBindAttribLocation(p,4,"Normal");glLinkProgram(p);
  if(glGetProgrami(p,GL_LINK_STATUS)==0)throw new Exception(glGetProgramInfoLog(p));
  return p;
 }
 void ubo(int index,float[] data){
  glBindBuffer(GL_UNIFORM_BUFFER,buffers[index]);glBufferData(GL_UNIFORM_BUFFER,data,GL_DYNAMIC_DRAW);
  glBindBufferBase(GL_UNIFORM_BUFFER,index,buffers[index]);
 }
 Draw(NativeTarget target)throws Exception{
  models=new Models(target);
  for(int i=0;i<buffers.length;i++)buffers[i]=glGenBuffers();
  glBindVertexArray(lightVao);glBindBuffer(GL_ARRAY_BUFFER,lightBuffer);
  light=glGenTextures();glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,light);
  glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,16,16,0,GL_RGBA,GL_UNSIGNED_BYTE,0L);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
  lm=Probe.fb(GL_TEXTURE_2D,light);
  lp=program("blit_screen","lightmap",false);
  glUseProgram(lp);glUniformBlockBinding(lp,glGetUniformBlockIndex(lp,"LightmapInfo"),3);
  ubo(3,new float[]{0,1,1.5f,0,0,0,0,0,1,1,1,0});
  glBufferData(GL_ARRAY_BUFFER,new float[]{0,0,2,0,0,2},GL_STATIC_DRAW);
  glVertexAttribPointer(0,2,GL_FLOAT,false,8,0L);glEnableVertexAttribArray(0);
  glViewport(0,0,16,16);glDisable(GL_DEPTH_TEST);glDisable(GL_CULL_FACE);glDisable(GL_BLEND);glDisable(GL_SCISSOR_TEST);
  glDrawArrays(GL_TRIANGLES,0,3);
  glBindVertexArray(vao);glBindBuffer(GL_ARRAY_BUFFER,vbo);
  Probe.src=Probe.fb(GL_TEXTURE_2D,target.color);
  glBindRenderbuffer(GL_RENDERBUFFER,depth);
  glRenderbufferStorage(GL_RENDERBUFFER,GL_DEPTH_COMPONENT24,W,H);
  glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_DEPTH_ATTACHMENT,GL_RENDERBUFFER,depth);
  if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)throw new Error("depth");
  for(int i=0;i<terrain.length;i++){
   int p=terrain[i]=i==5?program("rendertype_crumbling","rendertype_crumbling",false):i==4?program("flat","entity",true):i==3?program("glint","glint",false):i==2?program("entity","entity",true):program("terrain","terrain",i==1);
   glUseProgram(p);
   if(i==2)glUniformBlockBinding(p,glGetUniformBlockIndex(p,"Lighting"),4);
   if(i==3)glUniformBlockBinding(p,glGetUniformBlockIndex(p,"Globals"),5);
   glUniform1i(glGetUniformLocation(p,"Sampler0"),0);glUniform1i(glGetUniformLocation(p,"Sampler2"),2);
   glUniformBlockBinding(p,glGetUniformBlockIndex(p,"DynamicTransforms"),0);
   glUniformBlockBinding(p,glGetUniformBlockIndex(p,"Projection"),1);
   glUniformBlockBinding(p,glGetUniformBlockIndex(p,"Fog"),2);
  }
  ubo(1,new Matrix4f().perspective((float)Math.toRadians(40),W/(float)H,.03f,100).get(new float[16]));
  ubo(2,new float[]{0,0,0,0,48,64,48,64,72,80,0,0});
  glVertexAttribPointer(0,3,GL_FLOAT,false,44,0L);
  glVertexAttribPointer(1,4,GL_UNSIGNED_BYTE,true,44,12L);
  glVertexAttribPointer(2,2,GL_FLOAT,false,44,16L);
  glVertexAttribIPointer(3,2,GL_INT,44,24L);
  glVertexAttribPointer(4,3,GL_FLOAT,false,44,32L);
  ubo(5,new float[]{W,H,Boolean.getBoolean("slate.validate")?1f:.75f,0,0,0,0,0});
  for(int i=0;i<5;i++)glEnableVertexAttribArray(i);
  check("init");
 }
 static void check(String tag){int error=glGetError();if(error!=0)throw new Error(tag+" GL "+error);}
 void append(List<Models.Vertex> v,float x,float y,float z){
  if(mesh.remaining()<44*v.size()){
   var next=ByteBuffer.allocateDirect(mesh.capacity()*2+44*v.size()).order(ByteOrder.nativeOrder());
   next.put(mesh.flip());mesh=next;
  }
  for(var a:v)mesh.putFloat(x+a.x()).putFloat(y+a.y()).putFloat(z+a.z()).putInt(a.color())
    .putFloat(a.u()).putFloat(a.v()).putInt(a.uv2()&65535).putInt(a.uv2()>>>16).putFloat(a.nx()).putFloat(a.ny()).putFloat(a.nz());
 }
 void lights(boolean gui,int value,Matrix4f itemPose)throws Exception{
  if(value!=gamma){
   glBindFramebuffer(GL_FRAMEBUFFER,lm);glBindVertexArray(lightVao);glUseProgram(lp);
   glDisable(GL_CULL_FACE);glDisable(GL_DEPTH_TEST);glDisable(GL_BLEND);glViewport(0,0,16,16);
   ubo(3,new float[]{0,1,1.5f,0,0,0,0,value*.01f,1,1,1,0});
   glDrawArrays(GL_TRIANGLES,0,3);gamma=value;
  }
  String pair=gui?"fg":"bc";
  if(itemPose!=null||!lighting.equals(pair)){
   float[] v=new float[8];
   for(int i=0;i<2;i++){
    var f=Models.c("fna").getDeclaredField(pair.substring(i,i+1));f.setAccessible(true);
    var d=new org.joml.Vector3f((org.joml.Vector3f)f.get(null));
    if(itemPose!=null)itemPose.transformDirection(d).normalize();
    v[i*4]=d.x;v[i*4+1]=d.y;v[i*4+2]=d.z;
   }
   ubo(4,v);lighting=itemPose==null?pair:"";
  }
 }
 AtlasUV layout;
 int armorGloss;
 void glint(float[] a,float time)throws Exception{
  boolean armor=plan==null;
  int texture=armor?armorGloss:gloss;
  if(texture==0){
   try(var input=models.cat.input("assets/minecraft/textures/misc/enchanted_glint_"+(armor?"armor":"item")+".png")){
    var img=javax.imageio.ImageIO.read(input);int w=img.getWidth(),h=img.getHeight();
    texture=glGenTextures();if(armor)armorGloss=texture;else gloss=texture;glBindTexture(GL_TEXTURE_2D,texture);
    glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA8,w,h,0,GL_BGRA,GL_UNSIGNED_BYTE,img.getRGB(0,0,w,h,null,0,w));
    glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
   }
  }
  glBindTexture(GL_TEXTURE_2D,texture);glUseProgram(terrain[3]);
  long phase=(long)(time*1000d)*4L;
  Matrix4f uv=new Matrix4f().translation(-(phase%110000)/110000f,(phase%30000)/30000f,0).rotateZ(.17453292f).scale(armor?.16f:8f);
  var tile=models.tiles.get(key);
  if(tile!=null){
   if(armor)uv.scale((float)models.side/tile.w(),(float)models.side/tile.h(),1).translate(-tile.x()/(float)models.side,-tile.y()/(float)models.side,0);
   else{
    if(layout==null)layout=new AtlasUV(models.cat);
    int[] rect=layout.uv.get(key);
    if(rect!=null)uv.translate(rect[0]/(float)layout.width,rect[1]/(float)layout.height,0)
      .scale(models.side*rect[2]/(float)(layout.width*tile.w()),models.side*rect[3]/(float)(layout.height*tile.h()),1)
      .translate(-tile.x()/(float)models.side,-tile.y()/(float)models.side,0);
   }
  }
  if(Boolean.getBoolean("slate.validate")&&time==0)java.nio.file.Files.writeString(java.nio.file.Path.of(System.getProperty("slate.result"),"uv.txt"),key+" "+tile+" "+uv);
  uv.get(a,24);ubo(0,a);
  glDepthFunc(GL_EQUAL);glDepthMask(false);glEnable(GL_BLEND);
  glBlendFuncSeparate(GL_SRC_COLOR,GL_ONE,GL_ZERO,GL_ONE);
  if(armor)glDrawArrays(GL_TRIANGLES,sub.glossStart,sub.glossCount);
  else glDrawArrays(GL_TRIANGLES,0,blockCount);
  glDisable(GL_BLEND);glDepthMask(true);glDepthFunc(GL_LEQUAL);
 }
 String frame(String id,String metadata,int index,int w,int h,int[] pixels,float yaw,float pitch,float distance,float dx,float dy,float time,int flags,int mode,int action,int sky,int lamp,int biome,int brightness,int graphics,int rx,int ry,int rw,int rh)throws Exception{
  boolean changed=(flags&128)!=0||!id.equals(key)||size!=w||height!=h||metadata!=null&&!meta.equals(metadata);
  if(changed){
   models.clear();models.resize(w>256||h>1024?2048:1024);key=id;size=w;height=h;meta=metadata==null?"":metadata;chosen=-1;
   plans=models.cat.choices(id);models.chooseVariant(plans);
   names=plans.isEmpty()?sub.find(id):plans.stream().map(Catalog.Plan::name).toList();
  }
  if(names.isEmpty())throw new java.io.IOException("No native inspection model for this texture");
  if(index>=names.size())index=0;
  boolean switching=changed||chosen!=index;
  Catalog.Plan previous=plan;
  chosen=index;plan=plans.isEmpty()?null:plans.get(index);
  boolean bow=plan!=null&&plan.item()&&plan.state().equals("minecraft:bow")&&!models.cat.drawStages.isEmpty();
  boolean cross=plan!=null&&plan.item()&&plan.state().equals("minecraft:crossbow")&&!models.cat.crossbow.isEmpty();
  if(bow&&action==3)plan=models.cat.bow(time);
  if(cross&&action==3)plan=models.cat.crossbow.floorEntry(time*20%32).getValue();
  boolean entity=plan==null,item=!entity&&plan.item(),block=!entity&&!item;
  boolean outfitChanged=entity&&sub.outfit!=mode;
  sub.outfit=entity?mode:0;
  boolean fluid=block&&plan.parts().isEmpty();
  kind=fluid?"Liquid":entity?"Entity":item?"Item":"Block";
  stand=block&&(flags&2)!=0;
  boolean gear=(flags&4)!=0,shiny=(flags&8)!=0&&!block,paused=(flags&16)!=0;
  int damage=block&&!fluid&&action==7?(int)(time*20)%10:-1;
  boolean sceneChanged=outfitChanged||previous!=plan||prevGraphics!=graphics||switching||prevFlags!=(flags&6)||sky!=models.sky||lamp!=models.block||biome!=models.biome||action!=prevAction;
  boolean rebuild=sceneChanged||damage!=damageFrame;
  prevGraphics=graphics;models.adjacent=block&&!fluid&&(graphics&16)!=0;models.smooth=(graphics&1)==0;
  int mip=(graphics>>1)&7;
  glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,models.atlasId);
  glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAX_LEVEL,Math.min(4,mip));
  prevFlags=flags&6;prevAction=action;
  models.sky=sky;models.block=lamp;models.base=stand;models.biome=biome;
  if(pixels!=null){
   models.put(key,w,h,pixels,meta);edits++;
   if(item){
    int alpha=1;for(int pixel:pixels)alpha=alpha*31+(pixel>>>24==0?1:0);
    if(shape!=alpha)rebuild=true;shape=alpha;
   }
  }
  boolean special=entity&&sub.animated(names.get(index));
  boolean poses=entity&&(sub.mapping(names.get(index))!=null||special);
  if(!paused&&models.moving())models.animate(time);
  if(rebuild||poses&&!paused||entity&&sub.regionChanged(rx,ry,rw,rh)){
   if(block&&graphics>=32){
    if(sceneChanged||models.room==null){
    Object state=fluid?Models.state(plan.state().endsWith("water")?"J":"K"):models.registryState(plan);
    models.room=new LightRoom(state,graphics>>5,models.adjacent,stand);
    }
   }else models.room=null;
   sub.rx=rx;sub.ry=ry;sub.rw=rw;sub.rh=rh;mesh.clear();
   var v=entity?sub.entity(models,names.get(index),key,time*20,action,gear):models.mesh(plan,0,0,false);
   if(v.isEmpty()&&rw==0)throw new java.io.IOException("No native faces for this asset");
   float lo=Float.MAX_VALUE,hi=-lo;
   for(var p:v){lo=Math.min(lo,p.y());hi=Math.max(hi,p.y());}
   center=block?.5f:entity&&sub.mapping(names.get(index))!=null?0.54f:(lo+hi)*.5f;
   blockCount=v.size();append(v,0,0,0);
   if(models.adjacent){
    for(int offset:new int[]{-1,1})append(models.mesh(plan,offset,0,false),offset,0,0);
    blockCount=mesh.position()/44;
   }
   if(stand){
    var base=models.cat.choices("minecraft:block/stone").getFirst();
    for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)append(models.mesh(base,x,z,true),x,-1,z);
   }
   total=mesh.position()/44;
   damageFrame=damage;damageStart=total;damageCount=0;
   if(damage>=0){append(Cracks.mesh(v,models,damage),0,0,0);damageCount=v.size();}
   glBindBuffer(GL_ARRAY_BUFFER,vbo);glBufferData(GL_ARRAY_BUFFER,mesh.flip(),GL_STREAM_DRAW);
  }
  boolean hand=item&&(mode==2||mode==3),gui=item&&mode==1;
  boolean guard=entity&&names.get(index).equals("shield#main")&&action==6;
  if(guard)hand=true;
  Matrix4f use=null;
  if(mode==2&&item&&action==3&&java.nio.file.Files.isRegularFile(java.nio.file.Path.of("bow.poses"))){
   String capture=bow?"bow":cross?"crossbow":plan.state().equals("minecraft:potion")?"potion":"apple";
   use=sub.trace(capture,time);
  }
  float equip=action==5?Math.max(0,1-.4f*(time*20%20)):0;
  Matrix4f held=item?sub.item(models.cat,plan,mode,action==1?time*20/6%1:0,use,equip):null;
  if(guard){
   var blocking=new Catalog.Plan("Blocking","minecraft:shield",List.of(new Catalog.Part("minecraft:item/shield_blocking",0,0,false)),true);
   held=sub.item(models.cat,blocking,2,0,sub.trace("shield",time),0).translate(-.5f,-1.5f,-.5f);
  }
  lights(gui,brightness,item?new Matrix4f(held).invert():null);
  glBindFramebuffer(GL_FRAMEBUFFER,Probe.src);glViewport(0,0,W,H);
  glEnable(GL_DEPTH_TEST);glDepthFunc(GL_LEQUAL);glDepthMask(true);glEnable(GL_CULL_FACE);glCullFace(GL_BACK);
  glDisable(GL_BLEND);glDisable(GL_SCISSOR_TEST);
  if((flags&32)!=0)glClearColor(.68f,.68f,.68f,1);else glClearColor(.073f,.073f,.073f,1);
  glClear(GL_DEPTH_BUFFER_BIT|GL_COLOR_BUFFER_BIT);
  var projection=new Matrix4f();
  if(gui){float extent=distance*.30f;projection.ortho(-extent*W/H,extent*W/H,-extent,extent,.03f,100);}
  else projection.perspective((float)Math.toRadians(hand?70:40),W/(float)H,hand?.05f:.03f,100);
  ubo(1,projection.get(new float[16]));
  var transform=new float[44];var mv=new Matrix4f();
  if(!hand)mv.translate(dx,dy,-distance).rotateX(pitch).rotateY(yaw);
  if(item||guard)mv.mul(held);
  else mv.translate(-.5f,stand?-.15f:-center,-.5f);
  mv.get(transform);Arrays.fill(transform,16,20,1);ubo(0,transform);
  glActiveTexture(GL_TEXTURE2);glBindTexture(GL_TEXTURE_2D,light);glBindSampler(2,0);
  glActiveTexture(GL_TEXTURE0);glBindTexture(GL_TEXTURE_2D,models.atlasId);glBindSampler(0,0);
  glBindVertexArray(vao);
  if(stand){glUseProgram(terrain[0]);glDrawArrays(GL_TRIANGLES,blockCount,total-blockCount);}
  boolean flatGui=gui&&models.cat.models.get(plan.parts().getFirst().id()).generated();
  glUseProgram(terrain[flatGui?4:!block?2:models.pass==1?1:0]);
  if(!block)glDisable(GL_CULL_FACE);
  if(entity||block&&models.pass==2){glEnable(GL_BLEND);glBlendFuncSeparate(GL_SRC_ALPHA,GL_ONE_MINUS_SRC_ALPHA,GL_ONE,GL_ONE_MINUS_SRC_ALPHA);}
  glDrawArrays(GL_TRIANGLES,0,blockCount);glDisable(GL_BLEND);
  if(damageCount>0){
   glUseProgram(terrain[5]);glEnable(GL_POLYGON_OFFSET_FILL);glPolygonOffset(-1,-10);
   glDepthMask(false);glEnable(GL_BLEND);glBlendFuncSeparate(GL_DST_COLOR,GL_SRC_COLOR,GL_ONE,GL_ZERO);
   glDrawArrays(GL_TRIANGLES,damageStart,damageCount);
   glDisable(GL_BLEND);glDisable(GL_POLYGON_OFFSET_FILL);glDepthMask(true);
  }
  if(shiny)glint(transform,time);check("draw");
  boolean moving=!paused&&(damage>=0||models.moving()||poses||(cross||bow)&&action==3||hand&&(action==1||action==3||action==5)||shiny);
  return kind+"\t"+(moving?1:0)+"\t"+(block?models.pass:bow||cross?6:special?5:poses?3:4)+(switching?"\t"+String.join("\t",names):"");
 }
}

