package slate.hooks;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.*;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;
@Mixin(targets="net.minecraft.class_759",remap=false)
public abstract class HandHook {
 @ModifyVariable(method="method_3228",at=@At("HEAD"),ordinal=0,argsOnly=true,remap=false)
 private float slate$fixed(float original){return slate.preview.Bridge.fixedFrame(original);}
 @Inject(method="method_3233",at=@At("HEAD"),cancellable=true,remap=false)
 private void slate$pose(CallbackInfo ci){
  if(slate.preview.Bridge.sample())ci.cancel();
 }
}
