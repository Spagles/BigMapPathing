using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace BigMapPathing;

/// <summary>
/// v0.35 lighter timers. Harmony can tell a patch which method it is on (__originalMethod), but on this runtime
/// that costs ~96 bytes of garbage on every call, even on calls that don't time anything; our timer on
/// ThingWithComps.Tick alone paid it for every building, every tick. Profiling sessions ran at ~410 TPS instead of
/// ~720 and made ~3x more garbage.
///
/// Instead, each timed method gets a tiny generated forwarder that passes a fixed number (the method's id) to the
/// shared handler: Handler(int id, ...the usual Harmony arguments...). Same parameter names, so Harmony injects
/// __state / __instance / __exception as before. No allocation, one extra (inlinable) call.
/// </summary>
public static class Stubs
{
    private static ModuleBuilder? module;
    private static int typeCount;
    private static readonly Dictionary<MethodBase, int> ids = new();
    public static readonly List<MethodBase> Methods = new();
    private static readonly Dictionary<(MethodInfo, int), MethodInfo> made = new();

    public static int IdOf(MethodBase m)
    {
        if (ids.TryGetValue(m, out int id)) return id;
        id = Methods.Count;
        Methods.Add(m);
        ids[m] = id;
        return id;
    }

    /// <summary>A static method with handler's parameters minus the leading int id, forwarding (id, args...) to handler.</summary>
    public static MethodInfo Make(MethodInfo handler, int id)
    {
        if (made.TryGetValue((handler, id), out var done)) return done;
        var hp = handler.GetParameters();
        if (hp.Length == 0 || hp[0].ParameterType != typeof(int)) throw new ArgumentException("handler must start with int id: " + handler.Name);
        module ??= AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("BigMapPathing.TimerStubs"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("BigMapPathing.TimerStubs");
        var ps = hp.Skip(1).ToArray();
        var tb = module.DefineType("Stub" + (typeCount++), TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.Class);
        var mb = tb.DefineMethod(handler.Name, MethodAttributes.Public | MethodAttributes.Static, handler.ReturnType, ps.Select(p => p.ParameterType).ToArray());
        for (int i = 0; i < ps.Length; i++)
            mb.DefineParameter(i + 1, ps[i].IsOut ? ParameterAttributes.Out : ParameterAttributes.None, ps[i].Name);
        var il = mb.GetILGenerator();
        il.Emit(OpCodes.Ldc_I4, id);
        for (int i = 0; i < ps.Length; i++)
        {
            if (i == 0) il.Emit(OpCodes.Ldarg_0);
            else if (i == 1) il.Emit(OpCodes.Ldarg_1);
            else if (i == 2) il.Emit(OpCodes.Ldarg_2);
            else if (i == 3) il.Emit(OpCodes.Ldarg_3);
            else il.Emit(OpCodes.Ldarg_S, (byte)i);
        }
        il.Emit(OpCodes.Call, handler);
        il.Emit(OpCodes.Ret);
        var t = tb.CreateType()!;
        var mi = t.GetMethod(handler.Name, BindingFlags.Public | BindingFlags.Static)!;
        made[(handler, id)] = mi;
        return mi;
    }
}
