using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

enum TargetPlatform { Java=1, Bedrock=2 }

partial class Project {

 public TargetPlatform Platform;
}

static class ModProject {
 public const string JavaManifest="src/main/resources/fabric.mod.json";
 public const string PackManifest="manifest.json";
 public const string JavaRoot="src/main/java/";
 public static string Title(TargetPlatform mode){
  return mode==TargetPlatform.Java?"Minecraft Java":"Minecraft Bedrock";
 }
 public static TargetPlatform Detect(Dictionary<string,string> files){
  if(files.ContainsKey(JavaManifest))return TargetPlatform.Java;
  string raw;
  if(files.TryGetValue(PackManifest,out raw)&&raw.Contains("\"modules\"")&&raw.Contains("\"header\""))return TargetPlatform.Bedrock;
  return files.Keys.Any(k=>k.EndsWith(".mcfunction")||k.EndsWith(".js"))&&!files.Keys.Any(k=>k.EndsWith(".java"))?TargetPlatform.Bedrock:TargetPlatform.Java;

 }
 public static string MainFile(TargetPlatform mode,Dictionary<string,string> files){
  if(mode==TargetPlatform.Java)return files.Keys.FirstOrDefault(f=>f.EndsWith(".java")&&files[f].Contains("ClientModInitializer"))??files.Keys.FirstOrDefault(f=>f.EndsWith(".java"))??JavaManifest;
  return files.ContainsKey("scripts/main.js")?"scripts/main.js":files.Keys.FirstOrDefault(f=>f.EndsWith(".js"))??PackManifest;
 }
 public static Dictionary<string,string> Template(TargetPlatform mode,string name){



  var json=Runner.Json();
  string display=json.Serialize(name);
  if(mode==TargetPlatform.Bedrock){
   string manifest=@"{
  ""format_version"": 2,
  ""header"": {
    ""name"": NAME,
    ""description"": ""A behavior pack made in Slate"",
    ""uuid"": ""HEADER"",
    ""version"": [1, 0, 0],
    ""min_engine_version"": [1, 20, 30]
  },
  ""modules"": [
    {
      ""type"": ""data"",
      ""uuid"": ""DATA"",
      ""version"": [1, 0, 0]
    },
    {
      ""type"": ""script"",
      ""language"": ""javascript"",
      ""uuid"": ""SCRIPT"",
      ""version"": [1, 0, 0],
      ""entry"": ""scripts/main.js""
    }
  ],
  ""dependencies"": [
    { ""module_name"": ""@minecraft/server"", ""version"": ""1.5.0"" }
  ]
}
".Replace("HEADER",Guid.NewGuid().ToString()).Replace("DATA",Guid.NewGuid().ToString()).Replace("SCRIPT",Guid.NewGuid().ToString()).Replace("NAME",display);
   return new Dictionary<string,string>{
    {"scripts/main.js",@"import { world } from ""@minecraft/server"";

world.afterEvents.playerSpawn.subscribe((event) => {
  if (event.initialSpawn) {
    event.player.sendMessage(""Welcome to your world!"");
  }
});
"},
    {PackManifest,manifest},
    {"functions/welcome.mcfunction","say Your Slate behavior pack is active!\n"}
   };
  }
  string id=Regex.Replace(name.ToLowerInvariant(),"[^a-z0-9_]+","_").Trim('_');
  if(id==""||!char.IsLetter(id[0]))id="mod_"+id;
  id="slate_"+id.Substring(0,Math.Min(50,id.Length));
  string pkg="dev."+id;
  return new Dictionary<string,string>{
   {JavaRoot+pkg.Replace('.','/')+"/Client.java",@"package "+pkg+@";

import net.fabricmc.api.ClientModInitializer;

public class Client implements ClientModInitializer {
    @Override
    public void onInitializeClient() {
        System.out.println(""Slate client mod loaded"");
    }
}
"},
   {JavaManifest,@"{
  ""schemaVersion"": 1,
  ""id"": """+id+@""",
  ""version"": ""1.0.0"",
  ""name"": "+display+@",
  ""environment"": ""client"",
  ""entrypoints"": {
    ""client"": ["""+pkg+@".Client""]
  },
  ""depends"": {
    ""fabricloader"": "">=0.16.14"",
    ""minecraft"": ""1.21.1"",
    ""java"": "">=21""
  }
}
"},
   {"settings.gradle",@"pluginManagement {
    repositories {
        maven { url = 'https://maven.fabricmc.net/' }
        gradlePluginPortal()
        mavenCentral()
    }
}
rootProject.name = '"+id+"'\n"},
   {"build.gradle",@"plugins {
    id 'fabric-loom' version '1.10.5'
}

group = '"+pkg+@"'
version = '1.0.0'

dependencies {
    minecraft 'com.mojang:minecraft:1.21.1'
    mappings 'net.fabricmc:yarn:1.21.1+build.3:v2'
    modImplementation 'net.fabricmc:fabric-loader:0.16.14'
}

java {
    toolchain.languageVersion = JavaLanguageVersion.of(21)
}
"},
   {"README.md","# "+name+"\n\nClient mod for Minecraft Java 1.21.1 using Fabric Loader.\n\nUse JDK 21 and Gradle 8.14. Extract the ZIP and open the directory containing build.gradle. Run `gradle runClient` for a development client or `gradle build` to compile. The resulting mod JAR is in build/libs. The first build needs internet access.\n"}
  };
 }
 static object Get(object value,string key){
  var map=value as Dictionary<string,object>;object v;
  return map!=null&&map.TryGetValue(key,out v)?v:null;
 }
 static string Text(object value,string key){return Get(value,key) as string??"";}
 static bool Triple(object raw){
  var a=raw as object[];return a!=null&&a.Length==3&&a.All(x=>x is int&&(int)x>=0);
 }
 static void CheckPack(Project p,object root,Action<string> issue){
  object header=Get(root,"header");
  if(!Equals(Get(root,"format_version"),2))issue("Expected format_version 2.");
  if(Text(header,"name").Trim()=="")issue("Add a pack name under header.");
  if(!Triple(Get(header,"version"))||!Triple(Get(header,"min_engine_version")))issue("Header versions need three nonnegative numbers.");
  var seen=new HashSet<Guid>();
  Action<object> uuid=block=>{
   Guid id;
   if(!Guid.TryParseExact(Text(block,"uuid"),"D",out id)||id==Guid.Empty||!seen.Add(id))issue("Use a different valid UUID for the header and each module.");
  };
  uuid(header);
  var modules=Get(root,"modules") as object[];
  if(modules==null||modules.Length==0){issue("Add at least one module.");return;}
  foreach(object mod in modules){
   uuid(mod);
   if(!Triple(Get(mod,"version")))issue("Each module needs a three-part version.");
   string type=Text(mod,"type");
   if(type=="")issue("A module is missing its type.");
   if(type!="script")continue;
   var entry=Text(mod,"entry");
   if(Text(mod,"language")!="javascript")issue("Script modules must use javascript.");
   if(!entry.EndsWith(".js")||!p.Files.ContainsKey(entry))issue("Missing JavaScript entry file "+entry+".");
  }
 }
 static void CheckFabric(Project p,object root,Action<string> issue){
  if(!Equals(Get(root,"schemaVersion"),1))issue("Use schemaVersion 1.");
  if(!Regex.IsMatch(Text(root,"id"),"^[a-z][a-z0-9_-]{1,63}$"))issue("Use a lowercase mod ID starting with a letter.");
  if(Text(root,"version")=="")issue("Supply a mod version.");
  if(!p.Files.ContainsKey("build.gradle")&&!p.Files.ContainsKey("build.gradle.kts"))issue("Missing the Gradle build file.");
  var points=Get(root,"entrypoints") as Dictionary<string,object>;
  if(points==null||points.Count==0){issue("Add a client or main entrypoint.");return;}
  foreach(var kv in points.Where(x=>x.Key=="client"||x.Key=="main"||x.Key=="server")){
   var entries=kv.Value as object[];
   if(entries==null||entries.Length==0){issue("Expected an array of "+kv.Key+" entrypoints.");continue;}
   foreach(var v in entries){
    string name=(v as string??Text(v,"value")).Split(':')[0];
    string path="/"+name.Replace('.','/')+".java";
    if(name==""||!p.Files.Keys.Any(k=>("/"+k).EndsWith(path,StringComparison.Ordinal)))issue("Missing Java source for "+name+".");
   }
  }
 }
 public static List<string> Check(Project p){

  var errors=new List<string>();
  string manifest=p.Platform==TargetPlatform.Java?JavaManifest:PackManifest;
  Action<string> issue=message=>errors.Add(manifest+":1: "+message);
  if(!p.Files.ContainsKey(manifest))issue("Required manifest not found.");
  foreach(var f in p.Files.Where(x=>x.Key.EndsWith(".json",StringComparison.OrdinalIgnoreCase))){
   object doc;
   try{
    if(string.IsNullOrWhiteSpace(f.Value))throw new FormatException();
    doc=Runner.Json().DeserializeObject(f.Value);
   }catch(Exception){errors.Add(f.Key+":1: Cannot read JSON. Check quotes, commas and brackets.");continue;}
   if(f.Key!=manifest)continue;
   if(p.Platform==TargetPlatform.Java)CheckFabric(p,doc,issue);
   else CheckPack(p,doc,issue);
  }
  return errors;
 }
}
