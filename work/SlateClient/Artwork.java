package slate.client;

import java.awt.*;
import java.awt.geom.*;
import static slate.client.Client.*;
import static slate.client.Ui.blend;

/** Module illustrations in a 48-unit square. Keep detail strokes legible in list view. */
final class Artwork {
 private final Graphics2D g;
 private final Color ink=new Color(accent), light=new Color(blend(accent,0xffffff,.78)),
                     deep=new Color(blend(Ui.CARD,accent,.20));
 private final Paint body=new GradientPaint(12,5,new Color(blend(Ui.CARD,accent,.57)),32,43,deep);
 private final Paint bright=new GradientPaint(14,9,light,29,36,ink);
 Artwork(Graphics2D source){g=(Graphics2D)source.create();}
 private void paint(Shape s,Paint fill,Paint edge,double width){
  if(fill!=null){g.setPaint(fill);g.fill(s);}
  if(edge!=null){
   g.setPaint(edge);
   g.setStroke(new BasicStroke((float)width,BasicStroke.CAP_ROUND,BasicStroke.JOIN_ROUND));
   g.draw(s);
  }
 }
 private void shell(Shape s){paint(s,body,ink,1.9);}
 private void glaze(Shape s){paint(s,bright,null,0);}
 private Shape circle(double x,double y,double r){return new Ellipse2D.Double(x-r,y-r,r*2,r*2);}
 private Shape pill(double x,double y,double w,double h,double r){return new RoundRectangle2D.Double(x,y,w,h,r*2,r*2);}
 private void dot(double x,double y,double r){paint(circle(x,y,r),light,null,0);}
 private void arc(int x,int y,int r,int start,int length,Paint color,double weight){
  paint(new Arc2D.Double(x-r,y-r,2*r,2*r,start,length,Arc2D.OPEN),null,color,weight);
 }
 private Path2D line(double... v){
  var p=new Path2D.Double();p.moveTo(v[0],v[1]);
  for(int i=2;i<v.length;i+=2)p.lineTo(v[i],v[i+1]);
  return p;
 }
 private void detail(double... v){paint(line(v),null,light,2.2);}
 private void stroke(double... v){paint(line(v),null,ink,2);}
 // Trim each segment by at most half its length, including at acute corners.
 private Shape soft(double r,double... v){
  var p=new Path2D.Double();int n=v.length;
  for(int i=0;i<n;i+=2){
   int a=(i+n-2)%n,b=(i+2)%n;
   double x=v[i],y=v[i+1],u=v[a]-x,w=v[a+1]-y,h=v[b]-x,k=v[b+1]-y;
   double t=Math.min(.5,r/Math.hypot(u,w)),s=Math.min(.5,r/Math.hypot(h,k));
   if(i==0)p.moveTo(x+t*u,y+t*w);else p.lineTo(x+t*u,y+t*w);
   p.quadTo(x,y,x+s*h,y+s*k);
  }
  p.closePath();return p;
 }
 private void spark(int x,int y,int r){
  var p=line(0,-r);
  for(int i=0;i<4;i++){
   p.quadTo(r*.12,-r*.12,r,0);p.transform(AffineTransform.getRotateInstance(-Math.PI/2));
  }
  glaze(AffineTransform.getTranslateInstance(x,y).createTransformedShape(p));
 }
 private void clock(int x,int y,int r){
  shell(circle(x,y,r));detail(x,y-r*.58,x,y,x+r*.42,y+r*.2);dot(x,y,1.8);
 }
 private void bubble(){
  var p=line(13,34);p.curveTo(-2,27,2,6,23,6);p.curveTo(47,6,48,36,24,36);
  p.curveTo(20,39,16,41,11,41);p.quadTo(14,37,13,34);shell(p);
 }
 private void key(int x,int y,boolean active){
  shell(pill(x,y,12,13,4));paint(pill(x+1,y+1,10,9,3),active?bright:body,null,0);
 }
 void draw(Mod m,double x,double y,double size){
  try{
   g.translate(x-size/2,y-size/2);g.scale(size/48,size/48);
   g.setRenderingHint(RenderingHints.KEY_ANTIALIASING,RenderingHints.VALUE_ANTIALIAS_ON);
   g.setRenderingHint(RenderingHints.KEY_STROKE_CONTROL,RenderingHints.VALUE_STROKE_PURE);
   drawIcon(m);
  }finally{g.dispose();}
 }
 private void drawIcon(Mod m){
  switch(m){
   case FPS->{
    arc(24,27,18,-32,244,deep,5);arc(24,27,18,48,164,bright,5);
    for(int a=0;a<5;a++)arc(24,27,12,a*45-2,4,light,2);
    glaze(soft(1.4,19,26,37,14,27,30,22,32));paint(circle(24,27,2),deep,null,0);
    stroke(18,39,30,39);
   }
   case PING->{
    for(int i=0;i<3;i++)arc(24,39,12+i*9,48,84,i==2?ink:bright,4.6);
    dot(24,38,3.6);
   }
   case XYZ->{
    shell(new Ellipse2D.Double(5,31,38,11));
    var p=line(24,35);p.curveTo(20,32,10,23,10,16);p.curveTo(10,-1,38,-1,38,16);
    p.curveTo(38,23,28,32,24,35);glaze(p);paint(circle(24,16,5.5),deep,null,0);
   }
   case DIR->{
    shell(circle(24,24,19));
    for(int i=0;i<4;i++){stroke(24,8,24,10);g.rotate(Math.PI/2,24,24);}
    glaze(soft(2,34,11,29,28,14,37,19,20));paint(soft(1,19,20,29,28,14,37),ink,null,0);dot(24,24,2);
   }
   case KEYS->{
    key(18,8,true);for(int i=2;i<=34;i+=16)key(i,25,false);
    paint(line(22,14,24,12,26,14),null,deep,1.6);detail(6,30,10,30);detail(22,30,26,30);detail(38,30,42,30);
   }
   case CPS->{
    shell(pill(12,7,25,36,12.5));var p=line(13,21);p.quadTo(13,9,24,8);p.lineTo(24,21);glaze(p);
    stroke(13,22,36,22);paint(pill(22,13,5,7,2.5),deep,light,1.6);detail(5,13,8,14);detail(10,5,12,8);
   }
   case ARMOUR->{
    var p=line(24,5);p.quadTo(31,10,41,10);p.curveTo(41,26,37,36,24,43);
    p.curveTo(11,36,7,26,7,10);p.quadTo(17,10,24,5);shell(p);
    var q=line(24,11,24,36);q.quadTo(34,30,35,15);q.quadTo(30,15,24,11);glaze(q);detail(14,16,15,21);
   }
   case POTIONS->{
    var p=line(18,11,18,17);p.curveTo(-1,27,10,43,24,43);p.curveTo(38,43,49,27,30,17);p.lineTo(30,11);shell(p);
    var q=line(12,28);q.curveTo(19,21,25,34,36,26);q.curveTo(38,44,10,44,12,28);glaze(q);
    glaze(pill(15,5,18,6,3));dot(21,22,2);spark(39,13,6);
   }
   case DURABILITY->{
    shell(soft(3,13,27,33,6,43,5,42,15,21,34));detail(21,27,36,12);
    paint(line(9,24,25,40),null,bright,4);stroke(16,34,9,41);dot(8,41,3);spark(12,12,7);
   }
   case SESSION->{
    stroke(24,6,24,11);detail(19,5,29,5);stroke(36,14,39,11);shell(circle(24,27,16));
    paint(new Arc2D.Double(13,16,22,22,90,-115,Arc2D.PIE),bright,null,0);detail(24,27,24,16);dot(24,27,2);
   }
   case CLOCK->{
    arc(24,29,13,0,180,bright,4);for(int i=0;i<5;i++)arc(24,29,20,9+40*i,2,ink,3);
    detail(5,30,43,30);stroke(12,36,36,36);stroke(20,41,28,41);
   }
   case ZOOM,SEARCH->{
    paint(line(30,30,41,41),null,bright,5);shell(circle(20,20,15));arc(20,20,11,103,53,ink,1.8);
    if(m==Mod.ZOOM){detail(14,20,26,20);detail(20,14,20,26);}
    else{detail(14,18,26,18);detail(14,24,22,24);dot(21,18,2.3);dot(17,24,2.3);}
   }
   case CROSS->{
    for(int i=0;i<4;i++){arc(24,24,14,16,58,ink,3);detail(24,4,24,14);g.rotate(Math.PI/2,24,24);}dot(24,24,2.7);
   }
   case MARK->{var ui=new Ui();ui.g=g;g.scale(1.44,1.44);ui.logo(0,0);}
   case FRAME->{
    shell(pill(4,8,40,32,9));detail(10,25,15,25,20,16,25,33,31,21,34,25,38,25);
   }
   case NET->{
    stroke(24,14,10,34,38,34,24,14);shell(circle(10,34,7));shell(circle(38,34,7));glaze(circle(24,12,8));dot(10,34,2);dot(38,34,2);
   }
   case HEAP->{
    shell(pill(3,11,42,24,6));for(int i=8;i<40;i+=9)glaze(pill(i,17,5,11,2.5));
    for(int i=10;i<=38;i+=4)stroke(i,36,i,38);
   }
   case CPU->{
    shell(pill(10,10,28,28,7));for(int i=0;i<4;i++){for(int j=16;j<36;j+=8)stroke(j,5,j,9);g.rotate(Math.PI/2,24,24);}
    glaze(pill(16,16,16,16,4));paint(circle(21,21,2),deep,null,0);
   }
   case BIOME->{
    glaze(circle(35,12,6));shell(soft(5,4,39,18,8,26,25,31,17,45,39));
    detail(13,24,17,22,20,25,23,22);stroke(25,24,32,38);
   }
   case POINT->{
    var p=line(13,9);p.curveTo(23,0,29,17,41,8);p.lineTo(41,26);p.curveTo(29,35,23,18,13,27);shell(p);
    detail(12,7,12,40);dot(12,7,2.5);arc(12,40,7,20,140,ink,2);spark(27,18,6);
   }
   case LOCAL->{clock(24,26,15);arc(14,15,9,100,65,bright,5);arc(34,15,9,15,65,bright,5);stroke(14,38,12,41);stroke(34,38,36,41);}
   case DAY->{
    shell(pill(6,9,36,33,8));stroke(6,19,42,19);detail(15,5,15,12);detail(33,5,33,12);
    for(int i=0;i<6;i++)if(i==4)glaze(circle(24,34,3.6));else dot(15+i%3*9,26+i/3*8,1.7);
   }
   case SPEED->{
    stroke(9,14,17,14);stroke(4,23,12,23);stroke(6,32,15,32);
    var p=line(13,38);p.curveTo(23,32,18,10,45,7);p.quadTo(41,32,13,38);shell(p);detail(13,38,34,18);
   }
   case CLICKGRAPH->{
    for(int i=0;i<5;i++){int t=new int[]{24,15,29,11,20}[i];glaze(pill(5+i*8,t,5,40-t,2.5));}
    stroke(6,16,15,7,23,20,31,5);dot(31,5,2.6);
   }
   case INPUT->{for(int i=0;i<3;i++){key(3+15*i,10,i==2);dot(9+i*15,15,1.4);}detail(7,34,40,34);detail(34,28,40,34,34,40);}
   case BINDS->{shell(soft(2,19,25,26,18,44,36,38,42,33,37,29,40,25,36,28,33));shell(circle(16,16,12));dot(13,13,4);detail(24,24,33,33);}
   case WARN->{shell(soft(10,24,1,47,41,1,41));glaze(pill(22,16,4,12,2));dot(24,34,2);}
   case INV->{
    stroke(17,11,17,8,20,5,28,5,31,8,31,11);shell(pill(8,10,32,33,12));shell(pill(13,25,22,13,5));detail(17,30,31,30);detail(28,30,28,33);glaze(circle(24,18,3.5));
   }
   case COUNT->{
    for(int i=0;i<3;i++)shell(pill(6,29-i*9,26,11,5.5));
    glaze(circle(34,29,10));paint(line(30,29,38,29),null,deep,2.4);paint(line(34,25,34,33),null,deep,2.4);
   }
   case GEAR->{
    shell(soft(4,3,14,16,6,24,13,32,6,45,14,40,24,35,21,35,41,13,41,13,21,8,24));arc(24,7,8,196,148,light,2);
    glaze(soft(2,18,22,30,22,30,28,24,33,18,28));
   }
   case SMOOTH->{shell(soft(4,29,21,44,13,44,35,29,27));shell(pill(4,12,28,24,7));glaze(circle(17,24,7));paint(circle(17,24,3.5),deep,null,0);dot(20,21,1.6);}
   case BOB->{
    var p=line(4,27);p.curveTo(13,4,20,49,30,26);p.quadTo(36,12,44,25);paint(p,null,bright,3);
    glaze(circle(16,12,5));arc(33,30,10,211,92,ink,2);
   }
   case HAND->{
    var p=line(15,38,5,25);p.quadTo(4,18,15,26);p.lineTo(15,12);p.curveTo(15,6,21,6,21,12);p.lineTo(21,20);
    p.lineTo(21,8);p.curveTo(21,2,28,2,28,8);p.lineTo(28,20);p.lineTo(28,12);p.curveTo(28,6,34,6,34,12);p.lineTo(34,22);
    p.lineTo(34,17);p.curveTo(34,12,40,12,40,17);p.curveTo(40,32,38,43,26,43);p.quadTo(19,43,15,38);shell(p);arc(16,34,8,5,74,light,2);
   }
   case PART->{spark(18,24,18);spark(35,11,9);spark(36,36,8);dot(9,38,2);dot(41,24,1.6);}
   case MOTION->{
    for(int i=0;i<3;i++){var p=line(5+12*i,11);p.quadTo(25+12*i,24,5+12*i,37);paint(p,null,i==0?deep:i==1?ink:light,4.5);}
   }
   case WEATHER->{
    var p=line(12,30);p.curveTo(0,30,1,14,12,14);p.curveTo(16,1,34,3,35,14);p.curveTo(47,14,47,30,36,30);p.closePath();shell(p);
    for(int i=0;i<3;i++)detail(16+10*i,35,13+10*i,41);
   }
   case DAMAGE->{
    var p=line(24,41);p.curveTo(-17,15,16,-5,24,13);p.curveTo(32,-5,65,15,24,41);shell(p);detail(24,13,20,22,28,22,24,32);
   }
   case FIRE->{
    var p=line(23,43);p.quadTo(1,40,12,15);p.quadTo(13,20,17,21);p.quadTo(26,13,22,4);p.curveTo(43,16,46,43,23,43);shell(p);
    var q=line(25,41);q.quadTo(13,38,26,24);q.quadTo(36,37,25,41);glaze(q);
   }
   case LIGHT->{glaze(circle(24,24,11));for(int i=0;i<8;i++){stroke(24,4,24,8);g.rotate(Math.PI/4,24,24);}}
   case STAMP->{bubble();clock(32,31,11);detail(13,18,24,18);}
   case FILTER->{shell(soft(5,2,8,46,8,28,26,28,38,20,42,20,26));detail(15,15,33,15);}
   case CHAT->{bubble();for(int i=0;i<3;i++)dot(15+i*9,21,2.4);}
   case FIND->{bubble();shell(circle(26,23,8));detail(32,29,42,39);arc(26,23,5,97,58,light,1.7);}
   case MENTION->{
    arc(24,24,18,-18,320,ink,3.2);shell(circle(24,24,8));var p=line(32,16,32,27);p.curveTo(32,35,41,34,42,25);paint(p,null,light,3);
   }
   case NOTICE->{
    var p=line(10,35);p.curveTo(2,35,12,29,12,19);p.curveTo(12,2,36,2,36,19);p.curveTo(36,29,46,35,38,35);p.closePath();shell(p);
    arc(24,36,6,215,110,bright,3);dot(36,12,5);arc(23,19,6,120,60,light,2);
   }
   case SHOTS->{shell(pill(4,12,40,28,8));glaze(pill(15,7,18,6,3));shell(circle(24,26,10));glaze(circle(24,26,5));dot(37,19,1.8);}
   case PACKS->{for(int i=2;i>=0;i--){Shape s=soft(5,1,14+i*10,24,3+i*10,47,14+i*10,24,25+i*10);if(i==0)glaze(s);else shell(s);}}
   case STUDIO->{
    var p=line(12,30);p.curveTo(47,-16,59,6,20,36);shell(p);detail(16,25,25,33);
    var q=line(3,42);q.curveTo(9,39,6,26,16,30);q.curveTo(26,35,15,46,3,42);glaze(q);spark(13,12,7);
   }
   case PROFILES->{shell(pill(6,9,36,31,8));glaze(circle(19,20,5));arc(19,36,8,20,140,light,3);detail(29,20,36,20);stroke(29,26,34,26);}
   case TRANSFER->{arc(24,24,16,31,133,ink,3);arc(24,24,16,211,133,ink,3);detail(28,15,38,16,39,6);detail(20,33,10,32,9,42);dot(24,24,4);}
   case QUICK->{glaze(soft(3,31,1,6,28,21,28,17,47,43,18,27,18));stroke(8,13,13,13);stroke(35,35,40,35);}
   case LIMIT->{shell(pill(4,8,40,32,8));stroke(5,17,43,17);dot(12,13,1.5);glaze(pill(18,22,4,13,2));glaze(pill(26,22,4,13,2));}
   case BUDGET->{
    for(int i=0;i<2;i++){
     var p=line(12,6);p.curveTo(12,18,18,19,24,24);p.curveTo(30,19,36,18,36,6);shell(p);
     detail(9,6,39,6);glaze(soft(2,16,13,32,13,24,21));g.rotate(Math.PI,24,24);
    }
   }
   case PRESET->{for(int i=0;i<3;i++){int x=i==1?32:15+i*2,y=11+i*13;stroke(6,y,42,y);shell(circle(x,y,5));dot(x,y,2);}}
  }
 }
}
