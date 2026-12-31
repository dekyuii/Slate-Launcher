package lab;
import java.lang.reflect.*;
import java.util.*;
import static lab.Models.*;
final class Cracks {
 // Ask Minecraft to project its damage decal onto each native face.
 static List<Vertex> mesh(List<Vertex> vertices, Models m,int stage)throws Exception{
  var tile=m.tile("minecraft:block/destroy_stage_"+stage);
  var out=new ArrayList<Vertex>(vertices.size());
  float[] uv=new float[2];
  Class<?> consumer=c("fof");
  Object sink=Proxy.newProxyInstance(Cracks.class.getClassLoader(),new Class[]{consumer},(o,method,args)->{
   if(args.length==2&&args[0] instanceof Float){uv[0]=(float)args[0];uv[1]=(float)args[1];}
   return o;
  });
  Object decal=c("fod").getConstructor(consumer,c("foc$a"),float.class).newInstance(sink,call(Subjects.stack(),"c"),1f);
  var pos=consumer.getMethod("a",float.class,float.class,float.class);
  var normal=consumer.getMethod("b",float.class,float.class,float.class);
  float[] us=new float[3],vs=new float[3];
  for(int i=0;i<vertices.size();i+=3){
   for(int j=0;j<3;j++){
    var v=vertices.get(i+j);
   pos.invoke(decal,v.x(),v.y(),v.z());normal.invoke(decal,v.nx(),v.ny(),v.nz());
    us[j]=uv[0];vs[j]=uv[1];
   }
   // A projected face can occupy a negative repeat. Wrap the whole triangle together.
   float u0=(float)Math.floor((us[0]+us[1]+us[2])/3),v0=(float)Math.floor((vs[0]+vs[1]+vs[2])/3);
   for(int j=0;j<3;j++){
    var v=vertices.get(i+j);uv[0]=us[j]-u0;uv[1]=vs[j]-v0;
    out.add(new Vertex(v.x(),v.y(),v.z(),(tile.x()+uv[0]*tile.w())/m.side,(tile.y()+uv[1]*tile.h())/m.side,-1,v.uv2(),v.nx(),v.ny(),v.nz()));
  }
  }
  return out;
 }
}