package lab;
import java.io.*;
import java.nio.*;
import java.lang.reflect.*;
import java.util.*;
import org.lwjgl.opengl.GL;
import static org.lwjgl.opengl.GL30.*;
import static org.lwjgl.glfw.GLFW.*;
public final class Probe{
 static native int open(long handle,int rb);
 static native boolean lock(boolean start);
 static native void close();
 static final int W=960,H=540;
 static int tex,src,dst,atlasRead;
 static int fb(int target,int obj){
  int name=glGenFramebuffers();glBindFramebuffer(GL_FRAMEBUFFER,name);
  if(target==GL_RENDERBUFFER)glFramebufferRenderbuffer(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,target,obj);
  else glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,target,obj,0);
  int status=glCheckFramebufferStatus(GL_FRAMEBUFFER);
  if(status!=GL_FRAMEBUFFER_COMPLETE)throw new Error("Framebuffer "+status);
  return name;
 }
 static void transfer(){
  if(!lock(true))throw new Error("acquire");
  try{
   glBindFramebuffer(GL_READ_FRAMEBUFFER,src);
   glBindFramebuffer(GL_DRAW_FRAMEBUFFER,dst);
   glBlitFramebuffer(0,0,W,H,0,H,W,0,GL_COLOR_BUFFER_BIT,GL_NEAREST);
   if(glGetError()!=0)throw new Error("blit");
  }finally{if(!lock(false))throw new Error("unlock");}
 }
 static void tile(int index,NativeTarget engine)throws Exception{
  glBindFramebuffer(GL_FRAMEBUFFER,src);
  glEnable(GL_SCISSOR_TEST);
  for(int i=0;i<4;i++){
    glScissor((i%2)*480,(1-i/2)*270,480,270);
    glClearColor(i==0?1:0,i==1?1:0,i==2?1:0,1);glClear(GL_COLOR_BUFFER_BIT);
  }
  glDisable(GL_SCISSOR_TEST);
  engine.edit(index);
  glBindFramebuffer(GL_READ_FRAMEBUFFER,atlasRead);
  glBindFramebuffer(GL_DRAW_FRAMEBUFFER,src);
  glBlitFramebuffer(69,38,70,39,10,H-11,11,H-10,GL_COLOR_BUFFER_BIT,GL_NEAREST);
 }
 static void mip()throws Exception{
  Class<?> image=Class.forName("fne");
  Object base=image.getConstructor(int.class,int.class,boolean.class).newInstance(16,16,true);
  Object[] input=(Object[])Array.newInstance(image,1);input[0]=base;
  var generate=Class.forName("hre").getMethod("a",input.getClass(),int.class);
  var paint=image.getMethod("b",int.class,int.class,int.class);
  var values=image.getMethod("e");
  long[] times=new long[400];
  int atlas=glGenTextures();glBindTexture(GL_TEXTURE_2D,atlas);
  for(int i=0;i<=4;i++)glTexImage2D(GL_TEXTURE_2D,i,GL_RGBA8,1024>>i,1024>>i,0,GL_RGBA,GL_UNSIGNED_BYTE,0L);
  for(int f=-100;f<400;f++){
    long t=System.nanoTime();
    paint.invoke(base,5,6,0xff000000|((f&255)<<16)|0x002a71);
    Object[] levels=(Object[])generate.invoke(null,input,4);
    for(int i=0;i<=4;i++){
     int[] data=(int[])values.invoke(levels[i]);
     glTexSubImage2D(GL_TEXTURE_2D,i,64>>i,32>>i,16>>i,16>>i,GL_BGRA,GL_UNSIGNED_BYTE,data);
     if(i>0)((AutoCloseable)levels[i]).close();
    }
    glFinish();if(f>=0)times[f]=System.nanoTime()-t;
  }
  int[] verify=new int[1024*1024];glGetTexImage(GL_TEXTURE_2D,0,GL_BGRA,GL_UNSIGNED_BYTE,verify);
  if(verify[38*1024+69]!=(0xff000000|((399&255)<<16)|0x002a71)||glGetError()!=0)throw new Error("update mismatch");
  Arrays.sort(times);
  System.err.println("Minecraft 1.21.6 native mipmaps + GL subregion upload p50/p95 us "+times[199]/1000.0+" "+times[379]/1000.0);
  ((AutoCloseable)base).close();glDeleteTextures(atlas);
 }
 public static void main(String[] args)throws Exception{
  if(!glfwInit())throw new Error("glfw");
  glfwWindowHint(GLFW_VISIBLE,GLFW_FALSE);
  long window=glfwCreateWindow(64,64,"GPU probe",0,0);if(window==0)throw new Error("window");
  glfwMakeContextCurrent(window);GL.createCapabilities();
  System.err.println(glGetString(GL_RENDERER));
  if(args[0].equals("mip")){mip();glfwTerminate();return;}
  var engine=new NativeTarget(window);
  if(args[0].equals("sprite")){engine.test();engine.close();glfwTerminate();return;}
  System.load(new File("interop.dll").getCanonicalPath());
  int rb=glGenRenderbuffers();
  int result=open(Long.parseLong(args[0]),rb);if(result!=0)throw new Error("WGL registration "+result);
  if(!lock(true))throw new Error("first lock");
  dst=fb(GL_RENDERBUFFER,rb);
  if(!lock(false))throw new Error("first unlock");
  tex=engine.color;
  src=fb(GL_TEXTURE_2D,tex);
  atlasRead=fb(GL_TEXTURE_2D,NativeTarget.id(engine.atlas));
  var reader=new BufferedReader(new InputStreamReader(System.in));
  String line;while((line=reader.readLine())!=null){
    int frame=Integer.parseInt(line);tile(frame,engine);transfer();System.out.println(frame);
  }
  glDeleteFramebuffers(dst);glDeleteFramebuffers(src);glDeleteFramebuffers(atlasRead);engine.close();
  close();glDeleteRenderbuffers(rb);glfwDestroyWindow(window);glfwTerminate();
 }
}
