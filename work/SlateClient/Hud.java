package slate.mixin;
import net.minecraft.*;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.*;
import org.spongepowered.asm.mixin.injection.callback.*;
import slate.client.Client;

@Mixin(value=class_329.class,remap=false)
abstract class Hud {
 @Inject(method="method_1753",at=@At("TAIL"),remap=false)
 private void slateHud(class_332 g,class_9779 t,CallbackInfo ci){Client.draw(g);}
}
@Mixin(value=class_309.class,remap=false)
abstract class Keys {
 @Inject(method="method_1466",at=@At("HEAD"),remap=false,cancellable=true)
 private void slateKey(long window,int key,int scan,int action,int mods,CallbackInfo ci){
  if(key==344&&action==2&&Client.menuOpen()){ci.cancel();return;}
  if(action==1&&Client.key(key))ci.cancel();
 }
}
@Mixin(value=class_312.class,remap=false)
abstract class Mouse {
 @Inject(method="method_1601",at=@At("HEAD"),remap=false)
 private void slateMouse(long window,int button,int action,int mods,CallbackInfo ci){
  if(action==1)Client.click(button);
 }
}
@Mixin(value=class_757.class,remap=false)
abstract class Lens {
 @Inject(method="method_3196",at=@At("RETURN"),remap=false,cancellable=true)
 private void slateLens(class_4184 camera,float tick,boolean changing,CallbackInfoReturnable<Float> ci){
  if(changing)ci.setReturnValue(slate.client.Visual.fov(ci.getReturnValueF()));
 }
}