package slate.mixin;
import net.minecraft.*;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.*;
import org.spongepowered.asm.mixin.injection.callback.*;
import slate.client.Visual;
import slate.client.Tools;

@Mixin(value=class_9919.class,remap=false)
abstract class FrameBudget {
 @Inject(method="method_61937",at=@At("RETURN"),cancellable=true,remap=false)
 private void slateLimit(CallbackInfoReturnable<Integer> ci){ci.setReturnValue(Visual.limit(ci.getReturnValueI()));}
}
@Mixin(value=class_7172.class,remap=false)
abstract class Options {
 @Inject(method="method_41753",at=@At("HEAD"),cancellable=true,remap=false)
 private void slateLocal(CallbackInfoReturnable<Object> ci){
  Object value=Visual.option(this);if(value!=null)ci.setReturnValue(value);
 }
}
@Mixin(value=class_312.class,remap=false)
abstract class CameraInput {
 @Redirect(method="method_1606",at=@At(value="FIELD",target="Lnet/minecraft/class_315;field_1914:Z"),remap=false)
 private boolean slateSmooth(class_315 o){return o.field_1914||Visual.smoothing();}
 @Inject(method="method_1598",at=@At("HEAD"),cancellable=true,remap=false)
 private void slateWheel(long win,double x,double y,CallbackInfo ci){if(Visual.scroll(y))ci.cancel();}
}
@Mixin(value=class_757.class,remap=false)
abstract class Bobbing {
 @ModifyVariable(method="method_3186",at=@At("STORE"),index=6,remap=false)
 private float slateBob(float amount){return amount*Visual.bob();}
}
@Mixin(value=class_759.class,remap=false)
abstract class Held {
 @Inject(method="method_3228",at=@At("HEAD"),remap=false)
 private void slateHand(class_742 p,float f,float pitch,class_1268 hand,float swing,class_1799 item,float equip,class_4587 stack,class_4597 consumers,int light,CallbackInfo ci){Visual.hand(stack);}
 @Inject(method="method_3228",at=@At("RETURN"),remap=false)
 private void slateEnd(class_742 p,float f,float pitch,class_1268 hand,float swing,class_1799 item,float equip,class_4587 stack,class_4597 consumers,int light,CallbackInfo ci){stack.method_22909();}
}
@Mixin(value=class_4603.class,remap=false)
abstract class Flames {
 @Inject(method="method_23070",at=@At("HEAD"),remap=false)
 private static void slateFire(class_4587 stack,class_4597 consumers,CallbackInfo ci){Visual.fire(stack);}
 @Inject(method="method_23070",at=@At("RETURN"),remap=false)
 private static void slateFireEnd(class_4587 stack,class_4597 consumers,CallbackInfo ci){stack.method_22909();}
}
@Mixin(value=class_9976.class,remap=false)
abstract class Sky {
 @Inject(method="method_62316",at=@At("HEAD"),cancellable=true,remap=false)
 private void slateRain(CallbackInfo ci){if(Visual.weather())ci.cancel();}
}
@Mixin(value=class_329.class,remap=false)
abstract class Reticle {
 @Inject(method="method_1765",at=@At("HEAD"),cancellable=true,remap=false)
 private void slateEffects(CallbackInfo ci){if(Visual.replacesEffects())ci.cancel();}
 @Inject(method="method_1736",at=@At("HEAD"),cancellable=true,remap=false)
 private void slateAim(CallbackInfo ci){if(Visual.reticle())ci.cancel();}
}
@Mixin(value=class_338.class,remap=false)
abstract class Messages implements Tools.ChatAccess {
 @org.spongepowered.asm.mixin.Shadow @org.spongepowered.asm.mixin.Final private java.util.List<class_303> field_2061;
 public java.util.List<class_303> slateLines(){return field_2061;}
 @org.spongepowered.asm.mixin.Unique private boolean slateDecorating;
 @Inject(method="method_44811",at=@At("HEAD"),cancellable=true,remap=false)
 private void slateChat(class_2561 text,class_7469 signature,class_7591 indicator,CallbackInfo ci){
  if(slateDecorating)return;
  var line=Tools.decorate(text);
  if(line==text)return;
  ci.cancel();
  if(line!=null)try{
   slateDecorating=true;
   ((class_338)(Object)this).method_44811(line,signature,indicator);
  }finally{slateDecorating=false;}
 }
}