package lab;
import java.io.*;
import java.util.*;
import java.lang.reflect.*;
import static lab.Models.*;

// Rebuild only the logical UV layout. Uploads stay on the small working atlas.
final class AtlasUV {
 final Map<String,int[]> uv=new HashMap<>();
 int width,height;
 AtlasUV(Catalog cat)throws Exception{
  var entries=new TreeMap<String,int[]>();
  for(var path:cat.paths){
   if(!path.matches("assets/[^/]+/textures/(block/.*|item/.*|entity/(conduit/.*|bell/bell_body|decorated_pot/decorated_pot_side|enchanting_table_book))\\.png"))continue;
   String name=path.substring(7,path.indexOf('/',7))+":"+path.substring(path.indexOf("/textures/")+10,path.length()-4);
   try(var stream=new DataInputStream(cat.input(path))){
    stream.skipNBytes(16);int w=stream.readInt(),h=stream.readInt();
    if(w<=0||h<=0||w>16384||h>16384)continue;
    if(cat.paths.contains(path+".mcmeta"))try(var meta=cat.input(path+".mcmeta")){
     var m=com.google.gson.JsonParser.parseReader(new InputStreamReader(meta)).getAsJsonObject();
     if(m.has("animation")){
      var a=m.getAsJsonObject("animation");
      int size=Math.min(w,h);
      w=a.has("width")?a.get("width").getAsInt():a.has("height")?w:size;
      h=a.has("height")?a.get("height").getAsInt():a.has("width")?h:size;
     }
    }
    entries.put(name,new int[]{w,h});
   }catch(IOException|RuntimeException ignored){}
  }
  var sources=cat.json("assets/minecraft/atlases/blocks.json").getAsJsonArray("sources");
  for(var node:sources){
   var s=node.getAsJsonObject();
   if(!s.has("permutations"))continue;
   for(var texture:s.getAsJsonArray("textures"))for(String k:s.getAsJsonObject("permutations").keySet())
    entries.put(texture.getAsString()+"_"+k,new int[]{16,16});
  }
  entries.put("minecraft:missingno",new int[]{16,16});
  var type=c("hrn");var stitch=type.getConstructor(int.class,int.class,int.class).newInstance(16384,16384,4);
  var entry=c("hrn$a");var add=type.getMethod("a",entry);
  var ids=new IdentityHashMap<Object,String>();
  for(var pair:entries.entrySet()){
   Object id=c("ame").getMethod("a",String.class).invoke(null,pair.getKey());
   int[] size=pair.getValue();
   Object e=Proxy.newProxyInstance(getClass().getClassLoader(),new Class[]{entry},(o,m,a)->switch(m.getName()){
    case "a"->size[0];case "b"->size[1];case "c"->id; default->throw new IllegalStateException(m.toString());});
   ids.put(e,pair.getKey());add.invoke(stitch,e);
  }
  call(stitch,"c");width=(int)call(stitch,"a");height=(int)call(stitch,"b");
  Class<?> cb=c("hrn$d");
  type.getMethod("a",cb).invoke(stitch,Proxy.newProxyInstance(getClass().getClassLoader(),new Class[]{cb},(o,m,a)->{
   String name=ids.get(a[0]);int[] size=entries.get(name);uv.put(name,new int[]{(int)a[1],(int)a[2],size[0],size[1]});return null;
  }));
 }
}