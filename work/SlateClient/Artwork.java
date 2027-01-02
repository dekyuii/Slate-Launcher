package slate.client;
import java.awt.*;
import java.awt.geom.*;
import static slate.client.Client.*;

final class Artwork {
 final Graphics2D g;
 Artwork(Graphics2D g){this.g=g;}
 void line(int... p){Path2D s=new Path2D.Double();s.moveTo(p[0],p[1]);for(int i=2;i<p.length;i+=2)s.lineTo(p[i],p[i+1]);g.draw(s);}
 void ring(int x,int y,int r){g.drawOval(x-r,y-r,r*2,r*2);}
 void box(int x,int y,int w,int h){g.drawRoundRect(x,y,w,h,5,5);}
 void arc(int x,int y,int d,int a,int b){g.drawArc(x,y,d,d,a,b);}
 void white(){g.setColor(new Color(Ui.FG));}
 void lens(){ring(20,20,13);line(30,30,41,41);}
 void chat(){line(6,8,42,8,42,33,22,33,12,41,12,33,6,33,6,8);}
 void dial(){ring(24,25,16);white();line(24,15,24,25,31,29);}
 void draw(Mod m,double x,double y,double size){
  var t=g.getTransform();var pen=g.getStroke();
  g.translate(x-size/2,y-size/2);g.scale(size/48,size/48);
  g.setStroke(new BasicStroke(2.45f,1,1));g.setColor(new Color(accent));
  switch(m){
   case FPS->{arc(5,7,38,-30,240);line(11,26,14,26);line(24,12,24,15);white();line(24,26,35,15);ring(24,26,3);line(16,38,32,38);}
   case PING->{for(int i=0;i<5;i++){if(i==4)white();line(8+i*8,38,8+i*8,34-i*7);}}
   case XYZ->{arc(11,4,26,-37,254);line(14,25,24,38,34,25);ring(24,17,5);white();line(7,34,4,42,44,42,41,34);}
   case DIR->{ring(24,24,19);white();line(34,12,27,27,14,36,21,21,34,12);line(21,21,27,27);}
   case KEYS->{box(18,8,12,13);for(int i=2;i<=34;i+=16)box(i,25,12,13);white();line(21,15,24,12,27,15);}
   case CPS,CLICKGRAPH->{box(12,5,24,38);line(24,5,24,17);white();if(m==Mod.CPS){line(13,20,35,20);line(5,9,7,11);line(4,18,7,18);}else line(4,29,13,29,18,22,24,35,30,26,34,29,44,29);}
   case ARMOUR->{line(7,8,24,4,41,8,39,29,33,37,24,43,15,37,9,29,7,8);white();line(16,15,24,12,32,15,32,24,27,26,27,32,21,32,21,26,16,24,16,15);}
   case POTIONS->{line(17,5,31,5,31,10,28,10,28,17,40,32,38,40,10,40,8,32,20,17,20,10,17,10,17,5);white();line(14,27,22,25,34,28);ring(23,33,2);}
   case DURABILITY->{line(16,29,33,7,42,6,41,15,21,34);white();line(10,23,26,39);line(7,41,17,31);line(31,41,42,41);}
   case SESSION->{line(18,4,30,4);line(24,4,24,9);line(36,13,40,9);dial();}
   case CLOCK->{arc(9,9,30,0,180);line(4,25,44,25);white();line(10,32,38,32);line(17,39,31,39);line(24,15,24,25,30,19);}
   case ZOOM->{lens();white();line(13,20,27,20);line(20,13,20,27);}
   case CROSS->{ring(24,24,13);white();for(int i=0;i<4;i++){line(24,4,24,16);g.rotate(Math.PI/2,24,24);}}
   case MARK->{line(7,14,24,4,41,14,34,18,24,12,14,18,7,14,34,30,41,34,24,44,7,34,14,30,24,36,34,30);white();line(14,18,41,34);}
   case FRAME->{box(4,8,40,32);white();line(8,25,15,25,19,15,24,34,30,20,34,25,40,25);}
   case NET->{box(16,4,16,11);box(4,32,13,10);box(31,32,13,10);white();line(10,32,10,24,38,24,38,32);line(24,15,24,24);}
   case HEAP->{box(3,12,42,23);for(int i=8;i<40;i+=9)box(i,17,5,10);white();for(int i=8;i<=40;i+=4)line(i,32,i,35);}
   case CPU->{box(10,10,28,28);for(int i=0;i<4;i++){for(int j=16;j<36;j+=8)line(j,5,j,10);g.rotate(Math.PI/2,24,24);}white();box(18,18,12,12);}
   case BIOME->{line(3,38,17,11,32,38,3,38);line(23,22,29,15,44,38,32,38);white();ring(37,8,4);line(12,21,17,24,21,20);}
   case POINT->{line(12,42,12,6,36,6,29,15,36,24,12,24);white();line(6,42,19,42);}
   case LOCAL->{dial();white();line(7,10,14,4);line(34,4,41,10);line(14,38,11,42);line(34,38,37,42);}
   case DAY->{box(6,9,36,32);line(6,18,42,18);line(15,5,15,12);line(33,5,33,12);white();ring(24,29,6);}
   case SPEED->{line(5,14,17,14);line(2,24,13,24);line(5,34,17,34);white();line(21,6,42,24,21,42,29,24,21,6);}
   case INPUT->{for(int i=0;i<3;i++){box(3+15*i,10,12,14);line(7+i*15,17,11+i*15,17);}white();line(5,34,41,34);line(36,29,41,34,36,39);}
   case BINDS->{ring(14,16,10);white();line(21,23,39,41,44,36,40,32,36,35,32,31,35,28,24,17);ring(12,14,2);}
   case WARN->{line(24,5,45,41,3,41,24,5);white();line(24,18,24,28);line(24,34,24,35);}
   case INV->{for(int i=0;i<9;i++){if(i==8)white();box(5+i%3*13,5+i/3*13,11,11);}}
   case COUNT->{line(19,7,12,41);line(35,7,28,41);white();line(7,17,42,17);line(5,31,40,31);}
   case GEAR->{line(5,12,16,6,24,14,32,6,43,12,39,23,34,20,34,41,14,41,14,20,9,23,5,12);white();line(19,24,29,24);line(19,30,29,30);}
   case SMOOTH->{box(4,12,26,24);white();line(30,20,43,13,43,35,30,28);}
   case BOB->{ring(29,8,4);line(11,24,18,16,25,16,31,24,39,24);white();line(25,16,20,29,30,34,28,43);line(20,29,13,38,5,38);}
   case HAND->{line(7,25,17,31,17,10,22,10,22,22,23,5,28,5,28,22,30,9,35,9,35,23,37,15,41,15,40,31,34,42,19,42,7,25);}
   case PART->{for(int i=0;i<3;i++){int a=i==0?17:36,b=i==0?25:i==1?10:36,r=i==0?15:6;if(i==1)white();line(a,b-r,a+r/3,b-r/3,a+r,b,a+r/3,b+r/3,a,b+r,a-r/3,b+r/3,a-r,b,a-r/3,b-r/3,a,b-r);}}
   case MOTION->{for(int i=0;i<3;i++){if(i==2)white();line(5+i*12,11,17+i*12,24,5+i*12,37);}}
   case WEATHER->{arc(5,14,15,90,180);arc(12,5,23,0,180);arc(28,14,15,-90,180);line(12,29,36,29);white();for(int i=14;i<=36;i+=10)line(i,34,i-4,42);}
   case DAMAGE->{line(24,41,5,22,5,13,11,7,18,7,24,13,30,7,37,7,43,13,43,22,24,41);white();line(24,13,19,22,28,22,23,31);}
   case FIRE->{line(24,43,12,39,7,26,14,14,17,22,26,4,39,23,39,33,32,41,24,43);white();line(18,40,24,27,30,40);}
   case LIGHT->{ring(24,24,10);white();for(int i=0;i<8;i++){line(24,3,24,8);g.rotate(Math.PI/4,24,24);}}
   case STAMP->{chat();white();ring(24,20,9);line(24,15,24,20,28,22);}
   case FILTER->{line(4,8,44,8,28,25,28,38,20,42,20,25,4,8);white();line(16,14,32,14);}
   case CHAT->{chat();white();line(14,17,34,17);line(14,24,28,24);}
   case FIND->{chat();white();ring(22,18,6);line(27,23,32,28);}
   case MENTION->{arc(5,5,38,-25,313);white();ring(24,24,8);line(32,16,32,30,36,33,41,31);}
   case NOTICE->{line(6,35,11,29,12,15,18,8,24,6,30,8,36,15,37,29,42,35,6,35);white();arc(19,33,10,203,134);}
   case SHOTS->{box(4,12,40,28);line(14,12,18,6,30,6,34,12);white();ring(24,26,9);}
   case PACKS->{line(4,15,24,5,44,15,24,25,4,15);line(4,24,24,34,44,24);white();line(4,33,24,43,44,33);}
   case STUDIO->{line(13,30,36,5,43,12,20,36);white();line(13,30,8,32,4,43,16,41,20,36,13,30);}
   case PROFILES->{ring(18,15,9);arc(4,27,28,14,152);white();arc(25,8,14,-72,145);arc(22,26,22,0,90);}
   case TRANSFER->{line(5,15,42,15,33,6);white();line(43,33,6,33,15,42);}
   case QUICK->{line(28,4,7,28,21,28,18,44,41,18,26,18,28,4);}
   case SEARCH->{lens();white();line(13,17,27,17);line(13,23,21,23);}
   case LIMIT->{box(4,7,40,34);line(4,15,44,15);white();line(19,22,19,34);line(29,22,29,34);}
   case BUDGET->{line(10,5,38,5,32,17,16,31,10,43,38,43,32,31,16,17,10,5);white();line(17,12,31,12);line(19,38,24,33,29,38);}
   case PRESET->{for(int i=0;i<3;i++){int a=i==1?32:15+i*2,b=11+i*13;g.setColor(new Color(accent));line(5,b,a-5,b);line(a+5,b,43,b);white();ring(a,b,5);}}
  }
  g.setTransform(t);g.setStroke(pen);
 }
}