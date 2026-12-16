// Patches the four function-mod entrypoints using Mono.Cecil.
// Inputs: original Addk05, a2OmCa, hdUSic and t9Gylm DLLs, output directory.
// Does not alter the two 含羞草 DLLs. No game assemblies are required at build time.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class MergeFunctionEntry
{
    static MethodDefinition Method(TypeDefinition type, string name)
    {
        var found = type.Methods.Where(x => x.Name == name).ToArray();
        if (found.Length != 1) throw new Exception("Expected exactly one " + type.FullName + "." + name);
        return found[0];
    }
    static MethodReference Call(MethodDefinition method, string name)
    {
        var found = method.Body.Instructions.Select(x => x.Operand as MethodReference)
            .Where(x => x != null && x.Name == name).ToArray();
        if (found.Length == 0 || found.Any(x => x.FullName != found[0].FullName))
            throw new Exception("Expected a unique call signature " + name + " in " + method.FullName);
        return found[0];
    }
    static void BeforeReturn(MethodDefinition method, Instruction[] body)
    {
        var ret = method.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        var il = method.Body.GetILProcessor();
        foreach (var x in body) il.InsertBefore(ret, x);
    }
    static void Main(string[] args)
    {
        if (args.Length != 5) throw new ArgumentException("Usage: patcher Addk05.dll a2OmCa.dll hdUSic.dll t9Gylm.dll output-directory");
        var assemblies = args.Take(4).Select(x => AssemblyDefinition.ReadAssembly(x, new ReaderParameters { InMemory = true })).ToArray();
        string[] names = { "MOD_Addk05", "MOD_a2OmCa", "MOD_hdUSic", "MOD_t9Gylm" };
        for (int i = 0; i < 4; i++) if (assemblies[i].Name.Name != names[i]) throw new Exception("Unexpected input " + args[i]);
        var types = assemblies.Select((a, i) => a.MainModule.GetType(names[i] + ".ModMain")).ToArray();
        if (types.Any(x => x == null || !x.IsPublic)) throw new Exception("A public ModMain is missing");
        var baseInit = Method(types[0], "Init");
        var baseDestroy = Method(types[0], "Destroy");
        var boss = types[3];
        if (boss.Methods.Any(x => x.Name == "Destroy")) throw new Exception("Boss mod already has a Destroy method");
        // The boss source subscribes to OpenUIEnd but has no Destroy. Add an
        // explicit inverse so disabling the combined mod removes the listener
        // and its own Harmony patches. Uses the same event APIs as the base mod.
        var cleanup = new MethodDefinition("Destroy", MethodAttributes.Public | MethodAttributes.HideBySig, boss.Module.TypeSystem.Void);
        boss.Methods.Add(cleanup);
        var evField = boss.Fields.Single(x => x.Name == "onOpenUICall");
        var harmony = boss.Fields.Single(x => x.Name == "harmony");
        var unpatch = boss.Module.ImportReference(Call(Method(boss, "Init"), "UnpatchSelf"));
        var getEvents = boss.Module.ImportReference(Call(baseDestroy, "get_events"));
        var getOpen = boss.Module.ImportReference(Call(baseDestroy, "get_OpenUIEnd"));
        // EventsMgr.Off appears three times in the base Destroy; import the first.
        var off = boss.Module.ImportReference(baseDestroy.Body.Instructions.Select(x => x.Operand as MethodReference)
            .First(x => x != null && x.Name == "Off"));
        var il = cleanup.Body.GetILProcessor();
        var noEvent = Instruction.Create(OpCodes.Nop);
        var noHarmony = Instruction.Create(OpCodes.Ret);
        il.Append(Instruction.Create(OpCodes.Ldarg_0));
        il.Append(Instruction.Create(OpCodes.Ldfld, evField));
        il.Append(Instruction.Create(OpCodes.Brfalse, noEvent));
        il.Append(Instruction.Create(OpCodes.Call, getEvents));
        il.Append(Instruction.Create(OpCodes.Call, getOpen));
        il.Append(Instruction.Create(OpCodes.Ldarg_0));
        il.Append(Instruction.Create(OpCodes.Ldfld, evField));
        il.Append(Instruction.Create(OpCodes.Callvirt, off));
        il.Append(Instruction.Create(OpCodes.Pop));
        il.Append(Instruction.Create(OpCodes.Ldarg_0));
        il.Append(Instruction.Create(OpCodes.Ldnull));
        il.Append(Instruction.Create(OpCodes.Stfld, evField));
        il.Append(noEvent);
        il.Append(Instruction.Create(OpCodes.Ldsfld, harmony));
        il.Append(Instruction.Create(OpCodes.Brfalse, noHarmony));
        il.Append(Instruction.Create(OpCodes.Ldsfld, harmony));
        il.Append(Instruction.Create(OpCodes.Callvirt, unpatch));
        il.Append(Instruction.Create(OpCodes.Ldnull));
        il.Append(Instruction.Create(OpCodes.Stsfld, harmony));
        il.Append(noHarmony);

        var mod = assemblies[0].MainModule;
        var fields = new FieldDefinition[3];
        for (int i = 1; i < 4; i++)
        {
            var type = types[i];
            var field = new FieldDefinition("combined_" + names[i], FieldAttributes.Private, mod.ImportReference(type));
            types[0].Fields.Add(field); fields[i - 1] = field;
            var skip = Instruction.Create(OpCodes.Nop);
            BeforeReturn(baseInit, new[] {
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field), Instruction.Create(OpCodes.Brtrue, skip),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Newobj, mod.ImportReference(Method(type, ".ctor"))),
                Instruction.Create(OpCodes.Stfld, field), Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field),
                Instruction.Create(OpCodes.Callvirt, mod.ImportReference(Method(type, "Init"))), skip
            });
        }
        // Destroy in reverse order, skipping children not initialized.
        for (int i = 3; i >= 1; i--)
        {
            var type = types[i]; var field = fields[i - 1]; var skip = Instruction.Create(OpCodes.Nop);
            BeforeReturn(baseDestroy, new[] {
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field), Instruction.Create(OpCodes.Brfalse, skip),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field),
                Instruction.Create(OpCodes.Callvirt, mod.ImportReference(Method(type, "Destroy"))),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldnull), Instruction.Create(OpCodes.Stfld, field), skip
            });
        }
        Directory.CreateDirectory(args[4]);
        assemblies[0].Write(Path.Combine(args[4], names[0] + ".dll"));
        assemblies[3].Write(Path.Combine(args[4], names[3] + ".dll"));
        Console.WriteLine("Patched function entrypoints and boss event cleanup.");
    }
}
