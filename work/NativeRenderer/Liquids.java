package lab;
import java.util.*;
import java.lang.reflect.*;
import static lab.Models.*;

// Receive the native LiquidBlockRenderer vertex stream without re-baking its UVs.
final class Liquids implements InvocationHandler {
 final List<Vertex> result=new ArrayList<>();
 final Vertex[] quad=new Vertex[4];
 int count,rgba,light;
 float x,y,z,u,v;
 public Object invoke(Object sink,Method m,Object[] a){
  switch(a.length){
   case 1 -> light=(int)a[0];
   case 2 -> {u=(float)a[0];v=(float)a[1];}
   case 4 -> rgba=rgb(((int)((float)a[0]*255)<<16)|((int)((float)a[1]*255)<<8)|(int)((float)a[2]*255),1);
   case 3 -> {
    if(m.getName().equals("a")){x=(float)a[0];y=(float)a[1];z=(float)a[2];}
    else{
     quad[count++]=new Vertex(x,y,z,u,v,rgba,light,(float)a[0],(float)a[1],(float)a[2]);
     if(count==4){for(int i:new int[]{0,1,2,2,3,0})result.add(quad[i]);count=0;}
    }
   }
   default -> throw new IllegalArgumentException(m.toString());
  }
  return sink;
 }
 List<Vertex> render(Models m,boolean water)throws Exception{
  Object renderer=c("gys").getConstructor().newInstance();
  Field sprites=renderer.getClass().getDeclaredField(water?"c":"b");sprites.setAccessible(true);
  Object[] pair=(Object[])sprites.get(renderer);
  String base="minecraft:block/"+(water?"water":"lava");
  pair[0]=m.tile(base+"_still").sprite();
  pair[1]=m.tile(base+"_flow").sprite();
  m.pass=water?2:0;m.selected=state(water?"J":"K");
  Object sink=Proxy.newProxyInstance(getClass().getClassLoader(),new Class[]{c("fof")},this);
  renderer.getClass().getMethod("a",c("dlv"),c("jb"),c("fof"),c("eeb"),c("fal"))
   .invoke(renderer,m.view,m.pos,sink,m.selected,call(m.selected,"y"));
  if(result.isEmpty())throw new IllegalStateException("Empty native fluid mesh");
  return result;
 }
}