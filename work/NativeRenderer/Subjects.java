package lab;
import java.lang.reflect.*;
import java.util.*;
import org.joml.Matrix4f;
import static lab.Models.*;

final class Subjects {
 final Map<String,Object> layers=new TreeMap<>();
 final Map<String,Object> roots=new HashMap<>();
 final Map<String,Object> actors=new HashMap<>();
 final Object hand;
 final Method swing;
 Subjects()throws Exception{
  var registry=(Map<?,?>)c("gqj").getMethod("a").invoke(null);
  registry.forEach((k,v)->layers.put(k.toString().replace("minecraft:",""),v));
  hand=c("gxe").getConstructors()[0].newInstance(null,null,null,null);
  swing=c("gxe").getDeclaredMethod("a",float.class,float.class,c("foc"),int.class,c("cad"));swing.setAccessible(true);
 }
 static Object stack()throws Exception{return c("foc").getConstructor().newInstance();}
 final Map<String,Matrix4f[]> traces=new HashMap<>();
 Matrix4f trace(String name,float seconds)throws Exception{
  if(!traces.containsKey(name)){
   try(var input=new java.io.DataInputStream(java.nio.file.Files.newInputStream(java.nio.file.Path.of(name+".poses")))){
    if(input.readInt()!=192)throw new java.io.IOException("Invalid motion capture");
    Matrix4f[] frames=new Matrix4f[192];
    for(int i=0;i<frames.length;i++){
     float[] values=new float[16];for(int j=0;j<16;j++)values[j]=input.readFloat();
     frames[i]=new Matrix4f().set(values);
    }
    traces.put(name,frames);
   }
  }
  return traces.get(name)[(int)(seconds*120)%192];
 }
 Matrix4f item(Catalog cat,Catalog.Plan p,int mode,float cycle)throws Exception{return item(cat,p,mode,cycle,null,0);}
 Matrix4f item(Catalog cat,Catalog.Plan p,int mode,float cycle,Matrix4f use,float equip)throws Exception{
  boolean applied=false;Object pose=stack();boolean left=mode==3||mode==5;
  if(use!=null)((Matrix4f)call(call(pose,"c"),"a")).set(use);
  else if(mode==2||mode==3)swing.invoke(hand,cycle,equip,pose,left?-1:1,field("cad",left?"a":"b"));
  if(mode!=0){
   var context=field("dct",new String[]{"a","g","e","d","c","b"}[mode]);
   String name=p.parts().getFirst().id();
   for(int i=0;i<20;i++){
    var model=cat.models.get(name);if(model==null)break;
    if(model.json().has("display")){
     var parsed=c("gyy").getMethod("a",java.io.Reader.class).invoke(null,new java.io.StringReader(model.json().toString()));
     var transforms=call(parsed,"d");
     if(transforms!=null){
      var t=c("gzf").getMethod("a",c("dct")).invoke(transforms,context);
      if(t!=field("gze","a")){
       c("gze").getMethod("a",boolean.class,c("foc$a")).invoke(t,left,call(pose,"c"));applied=true;break;
      }
     }
    }
    name=Catalog.id(Catalog.str(model.json(),"parent"));
   }
  }
  var transform=new Matrix4f((Matrix4f)call(call(pose,"c"),"a"));return applied?transform:transform.translate(-.5f,-.5f,-.5f);
 }
 List<String> find(String tex){
  var names=new LinkedHashSet<String>();String path=tex.substring(tex.indexOf(':')+1);
  if(path.startsWith("entity/chest/"))names.add(path.endsWith("_left")?"double_chest_left#main":path.endsWith("_right")?"double_chest_right#main":"chest#main");
  else if(path.startsWith("entity/bed/"))names.add("bed_head#main");
  else if(path.startsWith("entity/shield_base"))names.add("shield#main");
  else if(path.equals("entity/banner_base")){names.add("standing_banner#main");names.add("wall_banner#main");}
  else if(path.startsWith("entity/shulker/shulker")){names.add("shulker_box#main");names.add("shulker#main");}
  else if(path.equals("entity/enchanting_table_book"))names.add("book#main");
  else if(path.startsWith("entity/player/")||path.contains("skin/")){
   if(path.contains("/slim/"))names.add("player_slim#main");names.add("player#main");names.add("player_slim#main");
  }else if(path.contains("equipment/humanoid"))names.add(path.contains("leggings")?"player#inner_armor":"player#outer_armor");
  else if(path.contains("elytra")||path.contains("equipment/wings/"))names.add("elytra#main");
  else if(path.contains("cape"))names.add("player#cape");
  else if(path.startsWith("entity/")){
   var split=path.split("/");
   for(int j=split.length-1;j>0;j--){
    var key=split[j].replace("_texture","").replace("_overlay","");
    names.add(key+"#main");names.add(key+"_baby#main");
   }
  }
  names.removeIf(n->!layers.containsKey(n));
  return List.copyOf(names);
 }
 String[] mapping(String key){
  return switch(key.replace("_baby","")){
   case "player#main","player_slim#main"->new String[]{"goo","hmb"};
   case "zombie#main"->new String[]{"gqc","hng"};
   case "cow#main"->new String[]{"gmw","hkd"};
   case "pig#main"->new String[]{"goj","hlz"};
   case "creeper#main"->new String[]{"gmy","hkf"};
   case "elytra#main"->new String[]{"gnc","hlg"};
   case "player#cape"->new String[]{"gom","hmb"};
   default->key.contains("armor")?new String[]{"gnw","hlg"}:null;
  };
 }
 boolean animated(String key){return key.endsWith("banner#main")||key.matches("(double_chest_(left|right)|chest)#main");}
 Object pose(String key,float time,int action)throws Exception{
  if(!roots.containsKey(key))roots.put(key,call(layers.get(key),"a"));
  Object root=roots.get(key);if(animated(key)&&!key.contains("banner")||key.endsWith("banner#flag")){
   boolean flag=key.endsWith("#flag");
   Class<?> type=c(flag?"gmc":"gmq");
   if(!actors.containsKey(key))actors.put(key,type.getConstructor(c("gqm")).newInstance(root));
   float phase=flag?(time%100)/100f:action==0?0:action==2?1:(float)(.5-.5*Math.cos(time*Math.PI/20));
   type.getMethod("a",float.class).invoke(actors.get(key),phase);
   return root;
  }
  var info=mapping(key);if(info==null)return root;
  if(!actors.containsKey(key)){
   var model=c(info[0]);actors.put(key,info[0].equals("goo")?model.getConstructor(c("gqm"),boolean.class).newInstance(root,key.contains("slim")):model.getConstructor(c("gqm")).newInstance(root));
  }
  Object actor=actors.get(key);Object state=c(info[1]).getConstructor().newInstance();
  var cls=state.getClass();
  cls.getField("v").setFloat(state,time);
  if(action==1||action==3){
   var walk=c("cbl").getConstructor().newInstance();
   var update=c("cbl").getMethod("a",float.class,float.class,float.class);
   float pace=action==3?1f:.8f;
   c("cbl").getMethod("a",float.class).invoke(walk,pace);
   update.invoke(walk,pace,.4f,1f);
   float stride=(float)call(walk,"c");
   cls.getField("ag").setFloat(state,stride*time);
   cls.getField("ah").setFloat(state,(float)call(walk,"b"));
  }
  if(c("hlg").isInstance(state)&&action==4){
   cls.getField("K").setFloat(state,time%6/6);
   cls.getField("O").set(state,field("cad","b"));
  }
  if(c("hlg").isInstance(state)&&key.startsWith("player")){
   if((outfit&2)!=0)c("hjq").getField("f").set(state,field("gnw$a","b"));
   if((outfit&4)!=0)c("hjq").getField("h").set(state,field("gnw$a","b"));
  }
  cls.getField("am").setBoolean(state,key.contains("_baby"));
  if(c("hlg").isInstance(state))cls.getField("Q").setBoolean(state,action==2);
  if(info[1].equals("hmb"))for(String f:new String[]{"n","o","p","q","az","aA","aB"})cls.getField(f).setBoolean(state,true);
  actor.getClass().getMethod("a",c("hkm")).invoke(actor,state);
  if(key.contains("armor")){
   boolean lower=key.contains("inner");
   for(String part:List.of("o","p","q","r","s","t","u")){
    Object mesh=c("gnw").getField(part).get(actor);
    boolean show=lower?"qtu".contains(part):!"qrs".contains(part)||(outfit&1)==0;
    c("gqm").getField("k").setBoolean(mesh,show);
   }
  }
  return root;
 }
 int rx,ry,rw,rh;
 boolean regionChanged(int x,int y,int w,int h){return rx!=x||ry!=y||rw!=w||rh!=h;}
 boolean matches(List<Vertex> quad,Models.Tile tile,int side){
  if(rw==0||rh==0)return true;
  float left=Float.MAX_VALUE,right=-left,top=left,bottom=-left;
  for(var p:quad){float x=p.u()*side-tile.x(),y=p.v()*side-tile.y();
   left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=Math.max(bottom,y);}
  return left<rx+rw&&right>rx&&top<ry+rh&&bottom>ry;
 }
 void collect(List<Vertex> list,Models models,String key,String tex,float t,int action)throws Exception{
  if(!layers.containsKey(key))return;
  Object root=pose(key,t,action);var tile=models.tile(tex);
  var quad=new ArrayList<Vertex>(4);
  Object sink=Proxy.newProxyInstance(getClass().getClassLoader(),new Class[]{c("fof")},(o,m,args)->{
   if(args.length!=11)throw new IllegalStateException(m.toString());
   float u=(float)args[4],v=(float)args[5];
   quad.add(new Vertex(.5f+(float)args[0],1.5f-(float)args[1],.5f-(float)args[2],(tile.x()+u*tile.w())/(float)models.side,(tile.y()+v*tile.h())/(float)models.side,-1,(models.sky<<20)|(models.block<<4),(float)args[8],-(float)args[9],-(float)args[10]));
   if(quad.size()==4){if(matches(quad,tile,models.side))for(int i:new int[]{0,1,2,2,3,0})list.add(quad.get(i));quad.clear();}
   return null;
  });
  Object pose=stack();
  var transform=(Matrix4f)call(call(pose,"c"),"a");
  if(key.equals("elytra#main")&&(outfit&1)!=0)transform.translate(0,0,.125f);
  if(key.contains("chest"))transform.translate(-.5f,1.5f,.5f).rotateX((float)Math.PI);
  if(key.startsWith("bed_"))transform.translate(-.5f,.9375f,key.startsWith("bed_head")?0f:-1f).rotateX(-(float)Math.PI/2);
  if(key.contains("banner#"))transform.translate(0,1.5f,0).scale(.6666667f);
  c("gqm").getMethod("a",c("foc"),c("fof"),int.class,int.class).invoke(root,pose,sink,0,0);
 }
 int outfit;
 void held(List<Vertex> out,Models m,String key,boolean left)throws Exception{
  var pose=stack();
  c("glw").getMethod("a",c("cad"),c("foc")).invoke(actors.get(key),field("cad",left?"a":"b"),pose);
  String id=left?"minecraft:block/torch":"minecraft:item/diamond_sword";
  var p=m.cat.choices(id).stream().filter(Catalog.Plan::item).findFirst().orElseThrow();
  var mat=new Matrix4f().translation(.5f,1.5f,.5f).scale(1,-1,-1).mul((Matrix4f)call(call(pose,"c"),"a"))
    .rotateX(-(float)Math.PI/2).rotateY((float)Math.PI).translate((left?-1:1)/16f,.125f,-.625f)
    .mul(item(m.cat,p,left?5:4,0));
  var normals=mat.normal(new org.joml.Matrix3f());
  for(var v:m.mesh(p,0,0,false)){
   var a=mat.transformPosition(new org.joml.Vector3f(v.x(),v.y(),v.z()));
   var n=normals.transform(new org.joml.Vector3f(v.nx(),v.ny(),v.nz())).normalize();
   out.add(new Vertex(a.x,a.y,a.z,v.u(),v.v(),v.color(),v.uv2(),n.x,n.y,n.z));
  }
 }
 int glossStart,glossCount;
 List<Vertex> entity(Models models,String key,String tex,float time,int action,boolean equip)throws Exception{
  var out=new ArrayList<Vertex>();boolean gear=key.contains("armor")||key.contains("elytra")||key.contains("cape");
  if(gear&&equip&&rw==0)collect(out,models,"player#main","minecraft:entity/player/wide/steve",time,action);
  glossStart=out.size();
  collect(out,models,key,tex,time,action);
  glossCount=gear?out.size()-glossStart:0;
  if((outfit&8)!=0&&(outfit&1)==0&&rw==0&&key.startsWith("player")&&key.endsWith("#main"))
   collect(out,models,"player#cape","minecraft:entity/cape",time,action);
  if(key.equals("bed_head#main"))collect(out,models,"bed_foot#main",tex,time,action);
  if(key.endsWith("banner#main"))collect(out,models,key.replace("#main","#flag"),tex,time,action);
  if(!gear&&equip&&rw==0&&key.startsWith("player")){
   glossStart=out.size();
   collect(out,models,"player#outer_armor","minecraft:entity/equipment/humanoid/diamond",time,action);
   collect(out,models,"player#inner_armor","minecraft:entity/equipment/humanoid_leggings/diamond",time,action);
   glossCount=out.size()-glossStart;
  }
  if(rw==0&&(key.equals("player#main")||key.equals("player_slim#main"))){
   if((outfit&1)!=0)collect(out,models,"elytra#main","minecraft:entity/equipment/wings/elytra",time,action);
   if((outfit&2)!=0)held(out,models,key,false);
   if((outfit&4)!=0)held(out,models,key,true);
  }
  return out;
 }
}
