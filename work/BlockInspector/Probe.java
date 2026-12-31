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
 public static void main(String[] args)throws Exception{
  var out=new DataOutputStream(new BufferedOutputStream(new FileOutputStream(FileDescriptor.out)));
  System.setOut(System.err);
  if(!glfwInit())throw new Error("glfw");
  glfwWindowHint(GLFW_VISIBLE,GLFW_FALSE);
  long w=glfwCreateWindow(64,64,"Slate block renderer",0,0);if(w==0)throw new Error("OpenGL");
  glfwMakeContextCurrent(w);GL.createCapabilities();
  Models.boot();
  try(var engine=new NativeTarget(w)){
   var draw=new Draw(engine);
   if(args[0].equals("verify")){Verify.run(draw);return;}
   System.load(new File(args[1]).getCanonicalPath());
   int rb=glGenRenderbuffers(),result=open(Long.parseLong(args[0]),rb);
   if(result!=0)throw new Error("WGL registration "+result);
   if(!lock(true))throw new Error("first lock");
   dst=fb(GL_RENDERBUFFER,rb);if(!lock(false))throw new Error("unlock");
   var in=new DataInputStream(new BufferedInputStream(System.in));
   out.writeByte(1);out.flush();
   for(int i=0;;i++){
    int index=in.read();if(index<0||index==255)break;
    int dim=in.readUnsignedShort(),flags=in.readUnsignedByte(),sky=in.readUnsignedByte(),lamp=in.readUnsignedByte();
    float yaw=in.readFloat(),pitch=in.readFloat(),dist=in.readFloat(),dx=in.readFloat(),dy=in.readFloat();
    if(index>=Models.blocks.length||dim<16||dim>512||Integer.bitCount(dim)!=1)throw new IOException("Unexpected asset");
    int[] data=null;
    if((flags&1)!=0){data=new int[dim*dim];for(int k=0;k<data.length;k++)data[k]=in.readInt();}
    long t=System.nanoTime();
    draw.frame(index,dim,data,yaw,pitch,dist,dx,dy,(flags&2)!=0,sky,lamp);
    if(args.length>3&&i<15){
     var rgb=new int[960*540];
     glReadPixels(0,0,960,540,GL_BGRA,GL_UNSIGNED_BYTE,rgb);
     var bytes=ByteBuffer.allocate(4*rgb.length).order(ByteOrder.LITTLE_ENDIAN);
     for(int row=539;row>=0;row--)bytes.asIntBuffer().position((539-row)*960).put(rgb,row*960,960);
     java.nio.file.Files.write(java.nio.file.Path.of(args[3],"direct-"+i+".raw"),bytes.array());
    }
    if(args.length>2)glFinish();long drawn=System.nanoTime();transfer();
    out.writeLong(drawn-t);out.writeLong(System.nanoTime()-drawn);out.flush();
   }
   glDeleteFramebuffers(dst);close();glDeleteRenderbuffers(rb);
  }finally{glfwDestroyWindow(w);glfwTerminate();}
 }
}


