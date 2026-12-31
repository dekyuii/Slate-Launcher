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
 static DataOutputStream out;
 static DataInputStream in;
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
 static String string(DataInputStream in)throws IOException{
  int n=in.readInt();if(n<0||n>2097152)throw new IOException("Invalid message length");
  return new String(in.readNBytes(n),java.nio.charset.StandardCharsets.UTF_8);
 }
 public static void main(String[] args)throws Exception{
  out=new DataOutputStream(new BufferedOutputStream(new FileOutputStream(FileDescriptor.out)));
  System.setOut(System.err);
  if(!glfwInit())throw new Error("glfw");
  glfwWindowHint(GLFW_VISIBLE,GLFW_FALSE);
  long w=glfwCreateWindow(64,64,"Slate block renderer",0,0);if(w==0)throw new Error("OpenGL");
  glfwMakeContextCurrent(w);GL.createCapabilities();
  Models.boot();
  try(var engine=new NativeTarget(w)){
   var draw=new Draw(engine);
   System.load(new File(args[1]).getCanonicalPath());
   int rb=glGenRenderbuffers(),result=open(Long.parseLong(args[0]),rb);
   if(result!=0)throw new Error("WGL registration "+result);
   if(!lock(true))throw new Error("first lock");
   dst=fb(GL_RENDERBUFFER,rb);if(!lock(false))throw new Error("unlock");
   in=new DataInputStream(new BufferedInputStream(System.in));
   out.writeByte(1);out.flush();
   for(int i=0;;i++){
    int flags=in.read();if(flags<0)break;
    int index=in.readUnsignedShort(),width=in.readUnsignedShort(),height=in.readUnsignedShort();
    int mode=in.readUnsignedByte(),action=in.readUnsignedByte(),sky=in.readUnsignedByte(),lamp=in.readUnsignedByte(),biome=in.readUnsignedByte(),brightness=in.readUnsignedByte();
    int graphics=in.readUnsignedByte(),rx=in.readUnsignedShort(),ry=in.readUnsignedShort(),rw=in.readUnsignedShort(),rh=in.readUnsignedShort();
    float yaw=in.readFloat(),pitch=in.readFloat(),dist=in.readFloat(),dx=in.readFloat(),dy=in.readFloat(),time=in.readFloat();
    String key=string(in),meta=null;
    if(width*1L*height>1048576)throw new IOException("Unexpected asset");
    int[] data=null;
    if((flags&1)!=0){meta=string(in);data=new int[width*height];for(int k=0;k<data.length;k++)data[k]=in.readInt();}
    long t=System.nanoTime();String reply;
    try{
     reply=draw.frame(key,meta,index,width,height,data,yaw,pitch,dist,dx,dy,time,flags,mode,action,sky,lamp,biome,brightness,graphics,rx,ry,rw,rh);
    }catch(Exception ex){
     ex.printStackTrace();draw.key="";
     reply="Error\t"+(ex instanceof IOException?ex.getMessage():"Could not bake this asset");
    }
    if(args.length>3&&(flags&64)!=0){
     var rgb=new int[960*540];
     glReadPixels(0,0,960,540,GL_BGRA,GL_UNSIGNED_BYTE,rgb);
     var bytes=ByteBuffer.allocate(4*rgb.length).order(ByteOrder.LITTLE_ENDIAN);
     for(int row=539;row>=0;row--)bytes.asIntBuffer().position((539-row)*960).put(rgb,row*960,960);
     java.nio.file.Files.write(java.nio.file.Path.of(args[3],"direct-"+i+".raw"),bytes.array());
    }
    if(args.length>2)glFinish();long drawn=System.nanoTime();if(!reply.startsWith("Error"))transfer();
    out.writeLong(drawn-t);out.writeLong(System.nanoTime()-drawn);
    var bytes=reply.getBytes(java.nio.charset.StandardCharsets.UTF_8);
    out.writeInt(bytes.length);out.write(bytes);out.flush();
   }
   draw.models.clear();draw.models.cat.close();glDeleteFramebuffers(dst);close();glDeleteRenderbuffers(rb);
  }finally{glfwDestroyWindow(w);glfwTerminate();}
 }
}




