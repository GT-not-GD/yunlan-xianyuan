// Build-time patcher for the six-source merge. Requires Mono.Cecil 0.11.x.
// Inputs: original 萧炎 DLL, original 动态立绘 DLL, output directory.
// The original files are never modified.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class MergeRtfEntry
{
    private static MethodDefinition Method(TypeDefinition type, string name)
    {
        var list = type.Methods.Where(x => x.Name == name).ToArray();
        if (list.Length != 1) throw new Exception("Expected one " + type.FullName + "." + name);
        return list[0];
    }

    private static void AppendBeforeReturn(MethodDefinition method, Instruction[] body)
    {
        var returns = method.Body.Instructions.Where(x => x.OpCode == OpCodes.Ret).ToArray();
        if (returns.Length != 1) throw new Exception("Unexpected return count in " + method.FullName);
        var il = method.Body.GetILProcessor();
        // Preserve the existing ret as the branch target and the exception handler boundary.
        foreach (var ins in body) il.InsertBefore(returns[0], ins);
    }

    public static void Main(string[] args)
    {
        if (args.Length != 3) throw new ArgumentException("Usage: patcher xiaoyan.dll rtf.dll output-directory");
        Directory.CreateDirectory(args[2]);
        var xy = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true });
        var rtf = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { InMemory = true });
        if (xy.Name.Name != "MOD_wD3QSa" || rtf.Name.Name != "RTF") throw new Exception("Unexpected inputs");
        var rtfMain = rtf.MainModule.GetType("RTF.ModMain");
        var rtfUi = rtf.MainModule.GetType("RTF.UILoginPatch");
        var root = Method(rtfUi, ".cctor");
        var literals = root.Body.Instructions.Where(x => x.OpCode == OpCodes.Ldstr && (string)x.Operand == "YR1SpW").ToArray();
        if (literals.Length != 1) throw new Exception("Unexpected original dynamic mod root");
        // The combined cache keeps the original three-mod soleID.
        literals[0].Operand = "Yc6DCu";

        var mod = xy.MainModule;
        var main = mod.GetType("MOD_wD3QSa.ModMain");
        if (main.Fields.Any(x => x.Name == "combinedRtf")) throw new Exception("Already patched");
        var rtfType = mod.ImportReference(rtfMain);
        var rtfCtor = mod.ImportReference(Method(rtfMain, ".ctor"));
        var rtfInit = mod.ImportReference(Method(rtfMain, "Init"));
        var rtfDestroy = mod.ImportReference(Method(rtfMain, "Destroy"));
        var field = new FieldDefinition("combinedRtf", FieldAttributes.Private, rtfType);
        main.Fields.Add(field);
        var init = Method(main, "Init");
        var initRet = init.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        AppendBeforeReturn(init, new[] {
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Brtrue, initRet),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Newobj, rtfCtor),
            Instruction.Create(OpCodes.Stfld, field),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Callvirt, rtfInit)
        });
        var destroy = Method(main, "Destroy");
        var destroyRet = destroy.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        AppendBeforeReturn(destroy, new[] {
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Brfalse, destroyRet),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Callvirt, rtfDestroy),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Stfld, field)
        });
        xy.Write(Path.Combine(args[2], "MOD_wD3QSa.dll"));
        rtf.Write(Path.Combine(args[2], "RTF.dll"));
        Console.WriteLine("Patched both entry points and the dynamic-mod root.");
    }
}
