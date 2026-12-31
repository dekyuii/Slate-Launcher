package slate.preview;
import java.nio.*;
import java.nio.channels.*;
import java.nio.file.*;
import static java.nio.file.StandardOpenOption.*;

public class FrameTest {
    public static void main(String[] a)throws Exception{
        try(var f=FileChannel.open(Path.of("fixture.frames"),CREATE,READ,WRITE)){
            var m=f.map(FileChannel.MapMode.READ_WRITE,0,64+1920*1080*4);
            m.order(ByteOrder.LITTLE_ENDIAN);
            ByteBuffer rgba=ByteBuffer.allocateDirect(16).order(ByteOrder.LITTLE_ENDIAN);
            rgba.putInt(0xff0000ff).putInt(0xff00ff00).putInt(0xffff0000).putInt(0xff224466).flip();
            Bridge.transfer(m,rgba,2,2);
            if(m.getInt(0)!=1||m.getInt(64)!=0xffff0000||m.getInt(76)!=0xff664422)throw new AssertionError();
            m.putInt(0,2);
        }
    }
}
