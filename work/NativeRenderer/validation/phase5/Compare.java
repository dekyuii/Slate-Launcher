import java.awt.*;
import java.awt.image.BufferedImage;
import javax.imageio.ImageIO;
import java.io.*;
import java.nio.file.*;
public class Compare {
 static File dir,ref,out;
 static void pair(String scene,int frame,Rectangle crop)throws Exception{
  var a=ImageIO.read(new File(ref,scene+".png"));
  var b=ImageIO.read(new File(dir,"asset"+frame+".png"));
  int w=crop.width,h=crop.height;
  var result=new BufferedImage(w*3,h+32,BufferedImage.TYPE_INT_RGB);
  var g=result.createGraphics();g.setColor(new Color(25,25,28));g.fillRect(0,0,result.getWidth(),result.getHeight());
  g.setColor(Color.WHITE);g.setFont(new Font("Segoe UI",1,14));g.drawString("Minecraft  -  "+scene,9,21);g.drawString("Slate",w+9,21);g.drawString("Absolute RGB difference",2*w+9,21);
  int obscured=0;int n=0,exact=0,peak=0,err=0,over=0;
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   int c=a.getRGB(x+crop.x,y+crop.y),d=b.getRGB(x+crop.x,y+crop.y);
   result.setRGB(x,y+32,c);result.setRGB(x+w,y+32,d);
   if((d&0xffffff)==0x131313)continue;
   int px=x+crop.x,py=y+crop.y;if(frame>=50&&((px>=294&&px<666&&py>=470)||(Math.abs(px-480)<=24&&Math.abs(py-270)<=24))){obscured++;continue;}
   int diff=0;n++;if(c==d)exact++;
   boolean large=false;
   for(int k=0;k<24;k+=8){int e=Math.abs(((c>>k)&255)-((d>>k)&255));err+=e;peak=Math.max(e,peak);diff|=e<<k;large|=e>8;}
   if(large)over++;
   result.setRGB(x+w*2,y+32,diff);
  }
  g.dispose();ImageIO.write(result,"png",new File(out,scene+".png"));
  System.out.printf(java.util.Locale.ROOT,"%s,%d,%d,%d,%.4f,%d,%d,%d%n",scene,frame,n,exact,err/(3d*n),peak,over,obscured);
 }
 public static void main(String[] args)throws Exception{
  ref=new File(args[0]);dir=new File(args[1]);out=new File(args[2]);out.mkdirs();
  System.out.println("scene,frame,foreground,exact,mae,peak,above8,hudExcluded");
  Rectangle block=new Rectangle(350,160,260,270),hand=new Rectangle(700,130,260,410);
  pair("stone",32,block);pair("glass",33,block);pair("oak_leaves",34,block);
  pair("torch_room",45,block);pair("glow_room",46,block);pair("dark_room",47,block);
  pair("glowstone",48,block);pair("torch",49,block);pair("fixed_plain",50,hand);pair("fixed_enchanted",51,hand);
  String[] actions={"apple","potion","bow","crossbow","shield"};
  for(int i=0;i<5;i++)pair("fixed_"+actions[i],52+i,new Rectangle(0,0,960,540));
 }
}
