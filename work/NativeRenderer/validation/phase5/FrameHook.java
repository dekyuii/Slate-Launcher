package slate.hooks;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.*;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(targets="net.minecraft.class_1041", remap=false)
public abstract class FrameHook {
    @Inject(method="method_15998", at=@At("HEAD"), remap=false)
    private void slate$present(CallbackInfo ci) {
        slate.preview.Bridge.frame();
    }
}
