package lab;
import com.google.gson.*;
import java.io.*;
import java.util.*;
import java.util.zip.*;
import java.nio.file.*;
import java.nio.charset.StandardCharsets;

final class Catalog implements AutoCloseable {
 record Part(String id,int x,int y,boolean lock){}
 record Plan(String name,String state,List<Part> parts,boolean item){}
 record Model(JsonObject json,Map<String,String> textures,String geometry,boolean generated){}
 final ZipFile vanilla,pack;
 final String prefix;
 final Map<String,Model> models=new HashMap<>();
 final Map<String,LinkedHashSet<Plan>> index=new HashMap<>();
 final Set<String> paths=new TreeSet<>();
 static String id(String s){return s.contains(":")?s:"minecraft:"+s;}
 static String path(String type,String id,String ext){return "assets/"+id.replace(":", "/"+type+"/")+ext;}
 static String name(String path){int i=path.indexOf('/',7);return path.substring(7,i)+":"+path.substring(path.indexOf('/',i+1)+1,path.length()-5);}
 static String str(JsonObject j,String key){return j.has(key)?j.get(key).getAsString():"";}
 static int number(JsonObject j,String key){return j.has(key)?j.get(key).getAsInt():0;}
 static List<JsonObject> options(JsonElement e){
  if(e.isJsonObject())return List.of(e.getAsJsonObject());
  var out=new ArrayList<JsonObject>();for(var a:e.getAsJsonArray())out.add(a.getAsJsonObject());return out;
 }
 Catalog(String folder,String pre)throws Exception{
  vanilla=new ZipFile(System.getProperty("slate.jar"));prefix=pre;
  Path source=Path.of(folder,"source.zip");pack=Files.exists(source)?new ZipFile(source.toFile()):null;
  add(vanilla,"");if(pack!=null)add(pack,prefix);
  for(String k:paths)if(k.contains("/models/")&&k.endsWith(".json"))try{model(name(k),0);}catch(Exception ignored){}
  for(String k:paths)if(k.contains("/blockstates/")&&k.endsWith(".json"))try{states(name(k),json(k));}catch(Exception ignored){}
  for(String k:paths)if(k.matches("assets/[^/]+/items/.*\\.json"))try{
   String key=name(k);
   var root=json(k).getAsJsonObject("model");
   if(root.has("tints")){
    var tints=root.getAsJsonArray("tints");var colors=new ArrayList<Integer>();
    for(var e:tints){
     var t=e.getAsJsonObject();
     colors.add(t.has("default")&&t.get("default").isJsonPrimitive()&&t.get("default").getAsJsonPrimitive().isNumber()?t.get("default").getAsInt():-1);
    }
    defaults.put(key,colors);
   }
   var variants=new ArrayList<Plan>();item(root,key,"",variants,0);
   if(variants.size()>256)continue;
   for(var p:variants)register(p);
   if(key.equals("minecraft:bow")&&str(root,"property").endsWith("using_item")){
    var range=root.getAsJsonObject("on_true");
    if(str(range,"property").endsWith("use_duration")&&range.has("entries")&&variants.size()==2+range.getAsJsonArray("entries").size()){
     float scale=range.has("scale")?range.get("scale").getAsFloat():1;
     var timeline=new TreeMap<Float,Plan>();timeline.put(0f,variants.get(1));
     int i=2;
     for(var e:range.getAsJsonArray("entries"))timeline.put(e.getAsJsonObject().get("threshold").getAsFloat()/scale,variants.get(i++));
     drawStages=timeline;rest=variants.getFirst();
    }
   }
   if(key.equals("minecraft:crossbow")&&root.has("fallback")){
    var branch=root.getAsJsonObject("fallback");
    var range=branch.getAsJsonObject("on_true");
    if(str(range,"property").endsWith("crossbow/pull")&&variants.size()==6){
     crossbow.put(0f,variants.get(1));int i=2;
     for(var e:range.getAsJsonArray("entries"))crossbow.put(e.getAsJsonObject().get("threshold").getAsFloat()*25,variants.get(i++));
     crossbow.put(25f,variants.get(4));
    }
   }
   // A conditional item's stages should be selectable even when their sprites differ.
   if(variants.size()>1&&variants.size()<=32)for(var p:variants){
    Model m=models.get(p.parts.getFirst().id);if(m==null)continue;
    String sprite=resolve(m,"#layer0");
    if(!sprite.isEmpty())index.computeIfAbsent(sprite,t->new LinkedHashSet<>()).addAll(variants);
   }
  }catch(Exception ignored){}
  for(var e:new TreeMap<>(models).entrySet()){
   String key=e.getKey();if((key.contains(":item/")||key.contains(":block/"))&&!referenced.contains(key))
     register(new Plan(key.replace("minecraft:","").replaceFirst("^(item|block)/",""),key,List.of(new Part(key,0,0,false)),key.contains(":item/")));
  }
 }
 NavigableMap<Float,Plan> drawStages=new TreeMap<>();
 final NavigableMap<Float,Plan> crossbow=new TreeMap<>();
 Plan rest;
 Plan bow(float seconds){
  int ticks=(int)(seconds*20)%32;
  return ticks>=24?rest:drawStages.floorEntry((float)ticks).getValue();
 }
 void item(JsonObject node,String key,String label,List<Plan> out,int depth){
  if(node==null||depth>16||out.size()>256)return;
  String type=str(node,"type").replace("minecraft:","");
  String property=str(node,"property").replace("minecraft:","");
  if(type.equals("model")){
   String model=id(str(node,"model"));
   if(!models.containsKey(model))return;
   String name=key.replace("minecraft:","");
   if(model.contains(":block/"))name+=" · item";
   out.add(new Plan(name+label,key,List.of(new Part(model,0,0,false)),true));
  }else if(type.equals("condition")){
   item(node.getAsJsonObject("on_false"),key,label,out,depth+1);
   item(node.getAsJsonObject("on_true"),key,label+" · "+property,out,depth+1);
  }else if(type.equals("range_dispatch")||type.equals("select")){
   item(node.getAsJsonObject("fallback"),key,label,out,depth+1);
   boolean range=type.equals("range_dispatch");
   for(var e:node.getAsJsonArray(range?"entries":"cases")){
    var entry=e.getAsJsonObject();
    item(entry.getAsJsonObject("model"),key,label+" · "+property+" "+entry.get(range?"threshold":"when"),out,depth+1);
   }
  }
 }
 void add(ZipFile z,String pre){z.stream().map(ZipEntry::getName).filter(n->n.startsWith(pre+"assets/")).forEach(n->paths.add(n.substring(pre.length())));}
 InputStream vanillaInput(String n)throws IOException{
  var e=vanilla.getEntry(n);if(e==null)throw new IOException("Missing texture "+n);
  return vanilla.getInputStream(e);
 }
 InputStream input(String n)throws IOException{
  ZipFile z=pack!=null&&pack.getEntry(prefix+n)!=null?pack:vanilla;
  var e=z.getEntry(z==pack?prefix+n:n);
  if(e==null||e.getSize()>16777216)throw new IOException("Missing or oversized "+n);
  return z.getInputStream(e);
 }
 JsonObject json(String key)throws IOException{try(var s=input(key)){return JsonParser.parseReader(new InputStreamReader(s,StandardCharsets.UTF_8)).getAsJsonObject();}}
 Model model(String key,int depth)throws IOException{
  if(depth>32)throw new IOException("Cyclic parent");
  if(models.containsKey(key))return models.get(key);
  var j=json(path("models",key,".json"));String parent=str(j,"parent");
  boolean gen=parent.endsWith("builtin/generated");String geo="";
  var tex=new LinkedHashMap<String,String>();
  if(!gen&&!parent.isEmpty()&&!parent.contains("builtin/")){
   var m=model(id(parent),depth+1);tex.putAll(m.textures);geo=m.geometry;gen=m.generated;
  }
  if(j.has("elements"))geo=key;
  if(j.has("textures"))for(var e:j.getAsJsonObject("textures").entrySet())tex.put(e.getKey(),e.getValue().getAsString());
  Model out=new Model(j,tex,geo,gen);models.put(key,out);return out;
 }
 static String resolve(Model m,String ref){
  for(int n=0;n<24&&ref.startsWith("#");n++)ref=m.textures.getOrDefault(ref.substring(1),"");
  return ref.isBlank()||ref.startsWith("#")?"":id(ref);
 }
 final Set<String> referenced=new HashSet<>();
 void register(Plan p){
  for(Part part:p.parts){
   var m=models.get(part.id);if(m==null||(!m.generated&&m.geometry.isEmpty()))continue;
   if(!p.item||part.id.contains(":item/"))referenced.add(part.id);
   for(String key:m.textures.keySet()){
    String tex=resolve(m,"#"+key);
    if(!tex.isEmpty())index.computeIfAbsent(tex,t->new LinkedHashSet<>()).add(p);
   }
  }
 }
 Part part(JsonObject obj){return new Part(id(str(obj,"model")),number(obj,"x"),number(obj,"y"),obj.has("uvlock")&&obj.get("uvlock").getAsBoolean());}
 boolean fits(JsonObject condition,Map<String,String> flags){
  for(var e:condition.entrySet()){
   if(e.getValue().isJsonArray()){
    boolean and=e.getKey().equals("AND"),result=and;
    for(var term:e.getValue().getAsJsonArray()){boolean match=fits(term.getAsJsonObject(),flags);if(and)result&=match;else result|=match;}
    if(!result)return false;
   }else{
    String v=e.getValue().getAsString();boolean negate=v.startsWith("!");
    if(Arrays.asList(v.replace("!","").split("\\|")).contains(flags.getOrDefault(e.getKey(),"false"))==negate)return false;
   }
  }return true;
 }
 final Map<String,List<Integer>> defaults=new HashMap<>();
 final Map<Plan,Integer> weights=new HashMap<>();
 void states(String key,JsonObject j){
  String title=key.replace("minecraft:","");
  if(j.has("variants"))for(var e:j.getAsJsonObject("variants").entrySet()){
   var list=options(e.getValue());int n=0;
   for(var v:list){var variant=new Plan(title+(e.getKey().isEmpty()?"":" · "+e.getKey())+(list.size()>1?" #"+(++n):""),key,List.of(part(v)),false);
    if(list.size()>1)weights.put(variant,v.has("weight")?v.get("weight").getAsInt():1);
    register(variant);
   }
  }
  if(j.has("multipart")){
   for(int mask=0;mask<16;mask++){
    var flags=new HashMap<String,String>();flags.put("up","true");var parts=new ArrayList<Part>();
    String label="";
    for(int i=0;i<4;i++){String d=new String[]{"north","east","south","west"}[i];if((mask&(1<<i))!=0){flags.put(d,"true");label+=Character.toUpperCase(d.charAt(0));}}
    for(var entry:j.getAsJsonArray("multipart")){
     var obj=entry.getAsJsonObject();
     if(!obj.has("when")||fits(obj.getAsJsonObject("when"),flags))parts.add(part(options(obj.get("apply")).get(0)));
    }
    if(!parts.isEmpty())register(new Plan(title+" · "+(label.isEmpty()?"alone":label),key,List.copyOf(parts),false));
   }
  }
 }
 List<Plan> choices(String tex){
  if(tex.matches("minecraft:block/(water|lava)_(flow|still)")){
   boolean water=tex.contains("water");
   return List.of(new Plan(water?"Water source":"Lava source",water?"minecraft:water":"minecraft:lava",List.of(),false));
  }
  String shortName=tex.substring(tex.lastIndexOf('/')+1);
  var out=new ArrayList<>(index.getOrDefault(tex,new LinkedHashSet<>()));
  out.sort(Comparator.comparingInt(p->{
   boolean same=p.state.endsWith(":"+shortName)||p.state.endsWith("/"+shortName);
   boolean sprite=p.parts.stream().anyMatch(part->{var m=models.get(part.id);return m!=null&&resolve(m,"#layer0").equals(tex);});
   return (p.item==tex.contains(":item/")?0:8)+(sprite?0:4)+(same?0:2);
  }));return out;
 }
 public void close()throws IOException{vanilla.close();if(pack!=null)pack.close();}
}
