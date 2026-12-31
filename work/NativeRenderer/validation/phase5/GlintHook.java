package slate.hooks;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.*;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;
@Mixin(targets="net.minecraft.class_4668",remap=false)
public abstract class GlintHook {
 @Inject(method="method_23517",at=@At("TAIL"),remap=false)
 private static void slate$glint(float scale,CallbackInfo ci){slate.preview.Bridge.glint(scale);}
}