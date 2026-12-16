// Build-time patcher. Inputs: six-source MOD_wD3QSa.dll, original MOD_Y83Nsc.dll, output directory.
// Requires Mono.Cecil. Never modifies inputs or changes Yao's persistent identity/settings.
using System;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class MergeYaoEntry
{
    private static MethodDefinition Method(TypeDefinition type, string name)
    {
        var methods = type.Methods.Where(x => x.Name == name).ToArray();
        if (methods.Length != 1) throw new Exception("Expected one " + type.FullName + "." + name);
        return methods[0];
    }
    private static void Insert(MethodDefinition method, Instruction[] body)
    {
        var ret = method.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        var il = method.Body.GetILProcessor();
        foreach (var ins in body) il.InsertBefore(ret, ins);
    }
    public static void Main(string[] args)
    {
        if (args.Length != 3) throw new ArgumentException("Usage: patcher combined-xiaoyan.dll yao.dll output-directory");
        Directory.CreateDirectory(args[2]);
        var xy = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true });
        var yao = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { InMemory = true });
        if (xy.Name.Name != "MOD_wD3QSa" || yao.Name.Name != "MOD_Y83Nsc") throw new Exception("Unexpected assembly");
        var main = xy.MainModule.GetType("MOD_wD3QSa.ModMain");
        var yaoMain = yao.MainModule.GetType("MOD_Y83Nsc.ModMain");
        var yaoInit = Method(yaoMain, "Init");
        var roots = yaoInit.Body.Instructions.Where(x => x.OpCode == OpCodes.Ldstr && (string)x.Operand == "Y83Nsc").ToArray();
        if (roots.Length != 1) throw new Exception("Unexpected Yao root lookup");
        // Do not rewrite the full Yao assembly: it contains Unity enum default
        // values whose metadata resolution requires the game's assemblies. Patch
        // only the exact standalone #US heap entry, preserving equal byte length.
        byte[] yaoBytes = File.ReadAllBytes(args[1]);
        byte[] original = new byte[] { 0x0d }.Concat(Encoding.Unicode.GetBytes("Y83Nsc")).Concat(new byte[] { 0 }).ToArray();
        byte[] replacement = Encoding.Unicode.GetBytes("Yc6DCu");
        var matches = Enumerable.Range(0, yaoBytes.Length - original.Length + 1)
            .Where(i => original.Select((b, n) => yaoBytes[i + n] == b).All(x => x)).ToArray();
        if (matches.Length != 1) throw new Exception("Unexpected #US heap encoding or duplicate literal");
        Array.Copy(replacement, 0, yaoBytes, matches[0] + 1, replacement.Length);
        var mod = xy.MainModule;
        if (!main.Fields.Any(x => x.Name == "combinedRtf") || main.Fields.Any(x => x.Name == "combinedYao")) throw new Exception("Unexpected base entrypoint");
        var field = new FieldDefinition("combinedYao", FieldAttributes.Private, mod.ImportReference(yaoMain));
        main.Fields.Add(field);
        var init = Method(main, "Init");
        var initRet = init.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        // Redirect pre-existing branches to the old return to the new section,
        // so a repeated Init still reaches the Yao initialization guard.
        var first = Instruction.Create(OpCodes.Ldarg_0);
        foreach (var branch in init.Body.Instructions.Where(x => x.Operand == initRet).ToArray()) branch.Operand = first;
        Insert(init, new[] {
            first,
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Brtrue, initRet),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Newobj, mod.ImportReference(Method(yaoMain, ".ctor"))),
            Instruction.Create(OpCodes.Stfld, field),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Callvirt, mod.ImportReference(yaoInit))
        });
        var destroy = Method(main, "Destroy");
        var destroyRet = destroy.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
        var firstDestroy = Instruction.Create(OpCodes.Ldarg_0);
        foreach (var branch in destroy.Body.Instructions.Where(x => x.Operand == destroyRet).ToArray()) branch.Operand = firstDestroy;
        Insert(destroy, new[] {
            firstDestroy,
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Brfalse, destroyRet),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, field),
            Instruction.Create(OpCodes.Callvirt, mod.ImportReference(Method(yaoMain, "Destroy"))),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Stfld, field)
        });
        xy.Write(Path.Combine(args[2], "MOD_wD3QSa.dll"));
        File.WriteAllBytes(Path.Combine(args[2], "MOD_Y83Nsc.dll"), yaoBytes);
        Console.WriteLine("Connected Yao entrypoint and redirected its mod root.");
    }
}
