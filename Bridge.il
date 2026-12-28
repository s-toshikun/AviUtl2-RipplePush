.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly RipplePush { .ver 1:7:0:0 }
.module RipplePush.aux2
.mresource private RipplePushCore.dll {}
.class public abstract sealed Bridge extends [mscorlib]System.Object {
.method public static void modopt([mscorlib]System.Runtime.CompilerServices.CallConvCdecl) RegisterPlugin(native int host) cil managed {
 .export [1] as RegisterPlugin
 .maxstack 8
 .locals init (class [mscorlib]System.IO.Stream s, uint8[] data)
 .try {
 call class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::GetExecutingAssembly()
 ldstr "RipplePushCore.dll"
 callvirt instance class [mscorlib]System.IO.Stream [mscorlib]System.Reflection.Assembly::GetManifestResourceStream(string)
 stloc.0
 ldloc.0
 callvirt instance int64 [mscorlib]System.IO.Stream::get_Length()
 conv.i4
 newarr [mscorlib]System.Byte
 stloc.1
 ldloc.0
 ldloc.1
 ldc.i4.0
 ldloc.1
 ldlen
 conv.i4
 callvirt instance int32 [mscorlib]System.IO.Stream::Read(uint8[],int32,int32)
 pop
 ldloc.0
 callvirt instance void [mscorlib]System.IO.Stream::Close()
 ldloc.1
 call class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::Load(uint8[])
 ldstr "RipplePush"
 callvirt instance class [mscorlib]System.Type [mscorlib]System.Reflection.Assembly::GetType(string)
 ldstr "Register"
 callvirt instance class [mscorlib]System.Reflection.MethodInfo [mscorlib]System.Type::GetMethod(string)
 ldnull
 ldc.i4.1
 newarr [mscorlib]System.Object
 dup
 ldc.i4.0
 ldarg.0
 box [mscorlib]System.IntPtr
 stelem.ref
 callvirt instance object [mscorlib]System.Reflection.MethodBase::Invoke(object, object[])
 pop
 leave done
 } catch [mscorlib]System.Exception {
 callvirt instance string [mscorlib]System.Object::ToString()
 call void [mscorlib]System.Console::WriteLine(string)
 leave done
 }
 done: ret
}
}



