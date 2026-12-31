using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

static class PlatformEditor {
 public static string Language(string path){
  switch(Path.GetExtension(path??"").ToLowerInvariant()){
   case ".java":return "Java";
   case ".js":return "JavaScript";
   case ".ts":return "TypeScript";
   case ".mcfunction":return "Function";
   case ".gradle":case ".kts":return "Gradle";
   case ".json":case ".mcmeta":return "JSON";
   default:return null;
  }
 }
 public static bool IsScript(string path){
  var language=Language(path);return language!=null&&language!="Gradle"&&language!="JSON";
 }
 static readonly string[] Java="package import final abstract interface public private protected static class implements extends void int double float long short byte char boolean new return if else for while do break continue this super try catch throw throws finally enum record var switch case default instanceof".Split(' ');
 static readonly string[] JS="import export from const let var class extends function async await return if else for of in while do break continue this new try catch throw finally switch case default typeof instanceof".Split(' ');
 static readonly string[] Commands="say tellraw title particle playsound function give effect summon execute time weather scoreboard teleport setblock".Split(' ');
 public static readonly Regex Tokens=new Regex(@"//.*|/\*.*?(?:\*/|$)|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|"+(char)96+"[^"+(char)96+"]*"+(char)96+@"|@\w+|\b\w+|[^\s]",RegexOptions.Compiled|RegexOptions.CultureInvariant);
 static string[] Keywords(string language){return language=="Function"?Commands:language=="Java"?Java:JS;}
 public static string Role(string language,string word,bool call){
  if(word.StartsWith("//")||word.StartsWith("/*"))return "Comment";
  if(word[0]=='@')return "Builtin";
  if(word[0]=='"'||word[0]=='\''||word[0]==96)return "SyntaxString";
  if(char.IsDigit(word[0]))return "Number";
  if(word=="true"||word=="false"||word=="null"||word=="undefined")return "Literal";
  if(language!="JSON"&&Keywords(language).Contains(word))return "Keyword";
  if(call)return "Function";
  if("()".Contains(word))return "Bracket";
  if("{}".Contains(word))return "Brace";
  if("[]".Contains(word))return "Square";
  if(".,;:".Contains(word))return "Punctuation";
  if(!char.IsLetterOrDigit(word[0])&&word[0]!='_')return "Operator";
  return char.IsUpper(word[0])?"SyntaxType":null;
 }
 public static readonly Regex Symbol=new Regex(@"\b(?:class|interface|record|enum|function|var|const|let|void|int|String|double|boolean|long)\s+([a-zA-Z_]\w*)",RegexOptions.Compiled);
 public static IEnumerable<KeyValuePair<string,string>> Hints(string path){
  string language=Language(path);
  string[] api=language=="Java"?new[]{"ClientModInitializer","onInitializeClient()","System.out.println()","String","Override"}:
   language=="Function"?new string[0]:new[]{"world","world.sendMessage()","world.afterEvents.playerSpawn.subscribe()","system.run()","system.runTimeout()","system.runInterval()","console.warn()","event.player.sendMessage()"};
  foreach(string s in api)yield return new KeyValuePair<string,string>(s,language=="Java"?"Java / Fabric":"Bedrock");
  foreach(string keyword in Keywords(language))yield return new KeyValuePair<string,string>(keyword,"Keyword");
 }
}

partial class Slate {
 bool CanSuggest {get{return PlatformEditor.IsScript(P.File);}}
 string CommandLabel(string label){

  switch(label){
   case "Run file":return "Check project";
   case "Run entry":return IsJava?"Open Java source":"Open main script";
   case "Build":case "Build project":case "Check and build":return ModOutput;
   case "Script library":return IsJava?"Build guide":"Pack guide";
   case "New module":return IsJava?"New Java class":"New JavaScript file";
   case "API guide":return "Project guide";


   default:return label;
  }
 }
}
