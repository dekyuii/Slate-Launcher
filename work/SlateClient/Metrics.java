package slate.client;
import net.minecraft.*;
import java.util.*;
import java.time.*;
import java.time.format.DateTimeFormatter;
import static slate.client.Client.*;
import static slate.client.Client.Mod.*;
import static org.lwjgl.glfw.GLFW.*;

final class Metrics {
 static final int[] frames=new int[90],pings=new int[60],rates=new int[60],fps=new int[30];
 static final ArrayDeque<Long> right=new ArrayDeque<>();
 static final ArrayDeque<String> keys=new ArrayDeque<>();
 static final DateTimeFormatter shortTime=DateTimeFormatter.ofPattern("HH:mm"),longTime=DateTimeFormatter.ofPattern("HH:mm:ss");
 static int samples,avg,min,ping=-1,revision;
 static long last,next,second,lastMove,until,warning;
 static double x,y,z,speed;
 static String cpu="Sampling…",message="";
 static final class_1304[] slots={class_1304.field_6169,class_1304.field_6174,class_1304.field_6172,class_1304.field_6166};
 static int hz(){return BUDGET.on?BUDGET.opt(0):PRESET.on?new int[]{3,6,10}[PRESET.opt(0)]:10;}
 static void reset(){
  clicks.clear();right.clear();keys.clear();last=next=second=lastMove=until=warning=0;speed=0;samples=0;
  for(int[] a:new int[][]{frames,pings,rates,fps})Arrays.fill(a,0);
  Tools.reset();
 }
 static void notice(String s){message=s;until=System.nanoTime()+NOTICE.opt(0)*1000000000L;revision++;}
 static void push(int[] a,int v){System.arraycopy(a,1,a,0,a.length-1);a[a.length-1]=v;}
 static void click(int b){var q=b==0?clicks:right;if(q.size()>=150)q.removeFirst();q.addLast(System.nanoTime());}
 static void press(int key){
  if(!INPUT.on||key==GLFW_KEY_T||key==GLFW_KEY_SLASH)return;
  String s=glfwGetKeyName(key,0);
  if(s==null)s=switch(key){case 32->"Space";case 340,344->"Shift";case 341,345->"Ctrl";default->"#"+key;};
  if(keys.size()>=8)keys.removeFirst();keys.addLast(s.toUpperCase(Locale.ROOT));
 }
 static int percent(class_1799 a){
  int full=a.method_7936();return full<=0?-1:(int)Math.ceil(100.*(full-a.method_7919())/full);
 }
 static String durability(class_1799 a,boolean pct){return percent(a)<0?"–":pct?percent(a)+"%":""+(a.method_7936()-a.method_7919());}
 static class_1799 gear(int i){var p=mc().field_1724;return i<4?p.method_6118(slots[i]):i==4?p.method_6047():p.method_6079();}
 static String id(class_1799 a){return class_7923.field_41178.method_10221(a.method_7909()).toString();}
 static String number(double v){return String.format(Locale.ROOT,"%.1f",v);}
 static void tick(){
  long now=System.nanoTime();
  if(last!=0&&FRAME.on)push(frames,(int)Math.min(999,(now-last)/1000000.));last=now;
  if(now<next)return;next=now+1000000000L/hz();revision++;
  while(!clicks.isEmpty()&&now-clicks.peekFirst()>1000000000L)clicks.removeFirst();
  while(!right.isEmpty()&&now-right.peekFirst()>1000000000L)right.removeFirst();
  var p=mc().field_1724;var net=mc().method_1562();
  var info=net==null?null:net.method_2871(p.method_7334().getId());ping=info==null?-1:info.method_2959();
  if(now-lastMove>=300000000L){
   double a=p.method_23317(),b=p.method_23318(),c=p.method_23321();
   if(lastMove!=0)speed=Math.hypot(Math.hypot(a-x,c-z),SPEED.opt(0)==1?b-y:0)*1e9/(now-lastMove);
   x=a;y=b;z=c;lastMove=now;
  }
  push(rates,CLICKGRAPH.opt(0)==0?clicks.size():right.size());
  if(now<second)return;second=now+1000000000L;
  int current=mc().method_47599();
  if(current>0){
   push(fps,current);samples=Math.min(fps.length,samples+1);int sum=0;min=current;
   for(int i=fps.length-samples;i<fps.length;i++){sum+=fps[i];min=Math.min(min,fps[i]);}avg=sum/samples;
  }
  push(pings,Math.max(ping,0));
  if(CPU.on){
   var os=java.lang.management.ManagementFactory.getOperatingSystemMXBean();
   double v=os instanceof com.sun.management.OperatingSystemMXBean bean?bean.getCpuLoad():-1;
   double gpu=mc().method_41734();cpu="CPU "+(v<0?"N/A":Math.round(v*100)+"%")+"   GPU "+(gpu<=0?"N/A":Math.round(gpu)+"%");
  }
  if(WARN.on&&now>=warning)for(int i=0;i<6;i++){
   var stack=gear(i);int pct=percent(stack);
   if(pct>=0&&pct<=WARN.opt(0)){notice(stack.method_7964().getString()+" · "+pct+"% left");warning=now+30000000000L;break;}
  }
 }
 static String dimension(){return mc().field_1687.method_27983().method_29177().method_12832();}
 static String line(Mod m){
  var p=mc().field_1724;var w=mc().field_1687;var opt=mc().field_1690;
  int a=(int)Math.floor(p.method_23317()),b=(int)Math.floor(p.method_23318()),c=(int)Math.floor(p.method_23321());
  return switch(m){
   case FPS->mc().method_47599()+" FPS"+(m.opt(0)==1?"   avg "+avg+"   min "+min:"");
   case PING->ping<0?"Ping unavailable":ping+" ms";
   case FRAME->frames[frames.length-1]+" ms   ·   peak "+Arrays.stream(frames).max().orElse(0)+" ms";
   case NET->{var n=mc().method_1562();if(n==null)yield "Offline";var cn=n.method_48296();yield "Packets/s   in "+Math.round(cn.method_10762())+"   out "+Math.round(cn.method_10745());}
   case HEAP->{var r=Runtime.getRuntime();yield "Heap  "+((r.totalMemory()-r.freeMemory())>>20)+" / "+(r.totalMemory()>>20)+" MiB";}
   case CPU->cpu;
   case XYZ->"XYZ  "+a+"  "+b+"  "+c+(m.opt(0)==1?"   "+dimension():"")+(m.opt(1)==1?"   Chunk "+(a>>4)+", "+(c>>4):"");
   case DIR->p.method_5735().toString().toUpperCase(Locale.ROOT)+(m.opt(0)==1?"  "+Math.floorMod(Math.round(p.method_36454())+180,360)+"°":"");
   case BIOME->w.method_23753(class_2338.method_49637(a,b,c)).method_40230().map(k->k.method_29177().method_12832().replace('_',' ')).orElse("Biome unavailable");
   case POINT->Tools.distance();
   case SPEED->number(speed)+" blocks/s";
   case KEYS->{StringJoiner j=new StringJoiner("  ");for(var key:new class_304[]{opt.field_1894,opt.field_1913,opt.field_1881,opt.field_1849,opt.field_1903})j.add(key.method_1434()?key.method_16007().getString():"·");
    if(m.opt(0)==1)for(int i=0;i<2;i++)j.add(glfwGetMouseButton(mc().method_22683().method_4490(),i)==1?(i==0?"L":"R"):"·");yield j.toString();}
   case CPS->clicks.size()+" L"+(m.opt(0)==1?"   "+right.size()+" R":"")+" CPS";
   case CLICKGRAPH->(m.opt(0)==0?"Left":"Right")+"   "+rates[rates.length-1]+" CPS";
   case INPUT->keys.isEmpty()?"Input history":String.join("  ",keys.stream().skip(Math.max(0,keys.size()-m.opt(0))).toList());
   case ARMOUR->{StringJoiner j=new StringJoiner("   ");for(int i=0;i<4;i++)j.add(durability(gear(i),m.opt(0)==1));yield "Armour   "+j;}
   case POTIONS->{StringJoiner j=new StringJoiner("\n");for(var e:p.method_6026()){
    if(!e.method_5592())continue;if(j.length()>1500)break;
    j.add(e.method_5579().comp_349().method_5560().getString()+" "+(e.method_5578()+1)+"   "+(e.method_48559()?"∞":e.method_5584()/20+"s"));
   }yield j.length()==0?"No effects":j.toString();}
   case DURABILITY->{var item=gear(4);yield item.method_7960()?"Empty hand":item.method_7964().getString()+(percent(item)<0?"":"   "+durability(item,m.opt(0)==1));}
   case COUNT->{if(m.text.isEmpty())yield "Choose an item";int count=0;for(int i=0;i<36;i++){var stack=p.method_31548().method_5438(i);if(!stack.method_7960()&&m.text.equals(id(stack)))count+=stack.method_7947();}yield m.text.substring(m.text.indexOf(':')+1).replace('_',' ')+"   × "+count;}
   case SESSION->{long t=(System.nanoTime()-start)/1000000000L;yield String.format(Locale.ROOT,"Session  %d:%02d:%02d",t/3600,t/60%60,t%60);}
   case DAY->"Day "+Math.floorDiv(w.method_8532(),24000);
   case LOCAL->LocalTime.now().format(m.opt(0)==1?longTime:shortTime);
   case CLOCK->{long ticks=Math.floorMod(w.method_8532()+6000,24000);yield String.format(Locale.ROOT,"%02d:%02d",ticks/1000,ticks%1000*60/1000);}
   case NOTICE->System.nanoTime()<until?message:"Notifications";
   default->"";
  };
 }
}