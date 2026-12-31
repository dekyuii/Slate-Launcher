package lab;
import java.awt.image.BufferedImage;
import javax.imageio.ImageIO;
import java.io.*;
import static org.lwjgl.opengl.GL33.*;
class Verify{
 static void run(Draw draw)throws Exception{
  for(int i=0;i<9;i++){
   draw.frame(i%8,16,null,.65f,.48f,i==8?5:2.75f,0,0,i==8,15,0);
   int[] p=new int[960*540];
   glReadPixels(0,0,960,540,GL_BGRA,GL_UNSIGNED_BYTE,p);
   var img=new BufferedImage(960,540,BufferedImage.TYPE_INT_RGB);
   for(int y=0;y<540;y++)img.setRGB(0,y,960,1,p,(539-y)*960,960);
   ImageIO.write(img,"png",new File("view"+i+".png"));
  }
 }
}
