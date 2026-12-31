package lab;
import java.lang.reflect.*;
import java.util.*;
import java.util.function.BiConsumer;
import static lab.Models.*;

// One bounded inspection chunk. The native engines own occlusion, propagation and sky columns.
final class LightRoom implements InvocationHandler {
 final Object[] blocks=new Object[4096];
 final Object air=state("a");
 final Object chunk,source,skyMap,engine,sky,emission;
 final Method x=c("jb").getMethod("u"),y=c("jb").getMethod("v"),z=c("jb").getMethod("w");
 final Method sample=c("ezy").getMethod("b",c("jb"));
 final Constructor<?> point=c("jb").getConstructor(int.class,int.class,int.class);
 final List<Integer> occupied=new ArrayList<>();
 Object proxy(String k)throws Exception{return Proxy.newProxyInstance(getClass().getClassLoader(),new Class[]{c(k)},this);}
 LightRoom(Object selected,int scene,boolean row,boolean floor)throws Exception{
  Arrays.fill(blocks,air);
  chunk=proxy("egk");source=proxy("egl");
  skyMap=c("ezv").getConstructor(c("dmw")).newInstance(chunk);
  engine=c("faa").getConstructor(c("egl"),boolean.class,boolean.class).newInstance(source,true,true);
  if(floor)for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)set(i,-1,j,state("b"));
  for(int i=row?-1:0;i<=(row?1:0);i++)set(i,0,0,selected);
  if(scene==2||scene==3||scene==4){
   Object stone=state("b");
   for(int i=-5;i<=5;i++)for(int j=-5;j<=5;j++)for(int k=-2;k<=4;k++)
    if(Math.abs(i)==5||Math.abs(j)==5||k==-2||k==4)set(i,k,j,stone);
  }
  if(scene==2||scene==3)set(-1,0,2,state(scene==2?"cz":"et"));
  var update=c("ezv").getMethod("a",c("dly"),int.class,int.class,int.class);
  for(int i:occupied)update.invoke(skyMap,chunk,i&15,i>>8,i>>4&15);
  var section=c("ke").getMethod("a",int.class,int.class,int.class).invoke(null,0,0,0);
  var cp=c("dlz").getConstructor(int.class,int.class).newInstance(0,0);
  c("faa").getMethod("a",c("ke"),boolean.class).invoke(engine,section,false);
  c("faa").getMethod("a",c("dlz"),boolean.class).invoke(engine,cp,true);
  c("faa").getMethod("b",c("dlz")).invoke(engine,cp);
  for(int i=0;i<16&&(boolean)call(engine,"N_");i++)call(engine,"a");
  var listener=c("faa").getMethod("a",c("dnd"));
  sky=listener.invoke(engine,field("dnd","a"));emission=listener.invoke(engine,field("dnd","b"));
 }
 void set(int a,int b,int d,Object value){
  int i=(a+8)+((d+8)<<4)+((b+8)<<8);occupied.add(i);blocks[i]=value;
 }
 int read(boolean day,int a,int b,int d)throws Exception{
  return (int)sample.invoke(day?sky:emission,point.newInstance(a+8,b+8,d+8));
 }
 int read(boolean day,Object p)throws Exception{return read(day,(int)x.invoke(p),(int)y.invoke(p),(int)z.invoke(p));}
 @SuppressWarnings("unchecked")
 public Object invoke(Object p,Method m,Object[] args)throws Throwable{
  switch(m.getName()){
   case "M_":return 16;
   case "L_":return 0;
   case "r":return chunk;
   case "c":return (int)args[0]==0&&(int)args[1]==0?chunk:null;
   case "D":return skyMap;
   case "a_":{
    int a=(int)x.invoke(args[0]),b=(int)y.invoke(args[0]),d=(int)z.invoke(args[0]);
    return (a|b|d)>>>4==0?blocks[a+(d<<4)+(b<<8)]:air;
   }
   case "a":if(args[0] instanceof BiConsumer<?,?> sink){
    for(int i:occupied)if((int)call(blocks[i],"k")>0)
     ((BiConsumer<Object,Object>)sink).accept(point.newInstance(i&15,i>>8,i>>4&15),blocks[i]);
    return null;
   }
  }
  if(m.isDefault())return InvocationHandler.invokeDefault(p,m,args);
  throw new UnsupportedOperationException(m.toString());
 }
}