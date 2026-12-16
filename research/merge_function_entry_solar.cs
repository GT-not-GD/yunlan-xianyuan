// Adds the solarball ModMain as a child of the existing four-mod entrypoint.
// Inputs: the already-patched four-mod MOD_Addk05.dll, the original
// MOD_TaiYangQiu.dll, and the output MOD_Addk05.dll path. MOD_t9Gylm cleanup
// remains in the separately checked-in first-stage compatibility DLL.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class MergeFunctionEntrySolar
{
    static MethodDefinition Method(TypeDefinition type, string name)
    {
        var found = type.Methods.Where(x => x.Name == name).ToArray();
        if (found.Length != 1) throw new Exception("Expected exactly one " + type.FullName + "." + name);
        return found[0];
    }

    static bool IsLoadThis(Instruction instruction)
    {
        return instruction.OpCode == OpCodes.Ldarg_0;
    }

    static void RequireExistingChildCalls(MethodDefinition method, string methodName)
    {
        string[] expected = { "MOD_a2OmCa.ModMain", "MOD_hdUSic.ModMain", "MOD_t9Gylm.ModMain" };
        var seen = new HashSet<string>(method.Body.Instructions
            .Select(x => x.Operand as MethodReference)
            .Where(x => x != null && x.Name == methodName)
            .Select(x => x.DeclaringType.FullName));
        foreach (var type in expected)
            if (!seen.Contains(type))
                throw new Exception("Four-mod entrypoint does not call " + type + "." + methodName);
    }

    static void InsertBefore(ILProcessor il, Instruction target, Instruction[] body)
    {
        foreach (var instruction in body) il.InsertBefore(target, instruction);
    }

    static void Main(string[] args)
    {
        if (args.Length != 3)
            throw new ArgumentException("Usage: patcher patched-MOD_Addk05.dll MOD_TaiYangQiu.dll output-MOD_Addk05.dll");

        using var hostAssembly = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true });
        using var solarAssembly = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { InMemory = true });
        if (hostAssembly.Name.Name != "MOD_Addk05" || solarAssembly.Name.Name != "MOD_TaiYangQiu")
            throw new Exception("Unexpected input assembly names");

        var host = hostAssembly.MainModule.GetType("MOD_Addk05.ModMain");
        var solar = solarAssembly.MainModule.GetType("MOD_TaiYangQiu.ModMain");
        if (host == null || !host.IsPublic || solar == null || !solar.IsPublic)
            throw new Exception("A public ModMain is missing");
        if (host.Fields.Any(x => x.Name == "combined_MOD_TaiYangQiu"))
            throw new Exception("MOD_TaiYangQiu is already attached");

        var hostInit = Method(host, "Init");
        var hostDestroy = Method(host, "Destroy");
        var solarCtor = Method(solar, ".ctor");
        var solarInit = Method(solar, "Init");
        var solarDestroy = Method(solar, "Destroy");
        if (hostInit.IsStatic || hostDestroy.IsStatic || solarCtor.IsStatic || solarInit.IsStatic || solarDestroy.IsStatic)
            throw new Exception("Expected instance constructors/lifecycle methods");
        if (!solarInit.IsPublic || !solarDestroy.IsPublic)
            throw new Exception("MOD_TaiYangQiu lifecycle methods must be public");
        if (hostInit.Body.Instructions.Count == 0 || hostDestroy.Body.Instructions.Count == 0)
            throw new Exception("Host lifecycle method has no IL body");

        RequireExistingChildCalls(hostInit, "Init");
        RequireExistingChildCalls(hostDestroy, "Destroy");

        var module = hostAssembly.MainModule;
        var field = new FieldDefinition("combined_MOD_TaiYangQiu", FieldAttributes.Private,
            module.ImportReference(solar));
        host.Fields.Add(field);

        var initSkip = Instruction.Create(OpCodes.Nop);
        var initRet = hostInit.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        InsertBefore(hostInit.Body.GetILProcessor(), initRet, new[] {
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Brtrue, initSkip),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Newobj, module.ImportReference(solarCtor)),
            Instruction.Create(OpCodes.Stfld, field),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Callvirt, module.ImportReference(solarInit)),
            initSkip
        });

        // Keep teardown in reverse initialization order: insert solar cleanup
        // before the first existing child cleanup block (not just before ret).
        var oldChildFields = new HashSet<string> {
            "combined_MOD_a2OmCa", "combined_MOD_hdUSic", "combined_MOD_t9Gylm"
        };
        var firstChildFieldLoad = hostDestroy.Body.Instructions.FirstOrDefault(x =>
            x.OpCode == OpCodes.Ldfld && x.Operand is FieldReference f && oldChildFields.Contains(f.Name));
        if (firstChildFieldLoad == null || firstChildFieldLoad.Previous == null || !IsLoadThis(firstChildFieldLoad.Previous))
            throw new Exception("Cannot locate the existing child cleanup block");

        var destroySkip = Instruction.Create(OpCodes.Nop);
        InsertBefore(hostDestroy.Body.GetILProcessor(), firstChildFieldLoad.Previous, new[] {
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Brfalse, destroySkip),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Callvirt, module.ImportReference(solarDestroy)),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Stfld, field),
            destroySkip
        });

        var output = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        hostAssembly.Write(output);
        Console.WriteLine("Attached MOD_TaiYangQiu.ModMain to MOD_Addk05 Init/Destroy.");
    }
}
