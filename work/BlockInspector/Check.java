package lab;
import org.lwjgl.opengl.GL;
import static org.lwjgl.glfw.GLFW.*;
class Check{
 public static void main(String[] args)throws Exception{
  glfwInit();glfwWindowHint(GLFW_VISIBLE,GLFW_FALSE);
  long w=glfwCreateWindow(64,64,"Check",0,0);glfwMakeContextCurrent(w);GL.createCapabilities();
  Models.boot();
  try(var target=new NativeTarget(w)){
   var m=new Models(target);
   for(var block:Models.blocks){
    var t=m.sprite(0,block.texture(),16,null);
    var v=m.mesh(block,t,0,0,false);
    System.err.println(block.model()+" "+v.size()+" "+v.get(0));
   }
  }
  glfwTerminate();
 }
}
