package lab;
import static lab.Models.*;
public class RoomTest{
 public static void main(String[] args)throws Exception{
  try{
   boot();
   for(String f:new String[]{"b","aX","et","kg","nR","cz"})for(int i=1;i<=4;i++){
    var room=new LightRoom(state(f),i,false,false);
    System.out.println(f+" scene "+i+" front "+room.read(true,0,0,1)+" / "+room.read(false,0,0,1)+" back "+room.read(false,0,0,-1));
   }
   System.exit(0);
  }catch(Throwable t){t.printStackTrace();System.exit(1);}
 }
}