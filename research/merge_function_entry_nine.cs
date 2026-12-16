// Attach the three requested source ModMain implementations to the existing
// six-mod function-pack entrypoint. The original child DLLs remain unchanged.
// Inputs: six-mod MOD_Addk05.dll, growth, daofa, NPC-call DLLs, output DLL.
using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class MergeFunctionEntryNine
{
    static MethodDefinition Method(TypeDefinition type, string name)
    {
        var found = type.Methods.Where(x => x.Name == name).ToArray();
        if (found.Length != 1) throw new Exception("Expected exactly one " + type.FullName + "." + name);
        return found[0];
    }

    static void InsertBefore(ILProcessor il, Instruction target, Instruction[] body)
    {
        foreach (var instruction in body) il.InsertBefore(target, instruction);
    }

    static void Main(string[] args)
    {
        if (args.Length != 5)
            throw new ArgumentException("Usage: patcher six-mod-MOD_Addk05.dll MOD_nOeGHb.dll MOD_V8F5sl.dll MOD_7NHPzN.dll output-MOD_Addk05.dll");

        string[] names = { "MOD_nOeGHb", "MOD_V8F5sl", "MOD_7NHPzN" };
        using var hostAssembly = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { InMemory = true });
        var childAssemblies = args.Skip(1).Take(3)
            .Select(x => AssemblyDefinition.ReadAssembly(x, new ReaderParameters { InMemory = true })).ToArray();
        try
        {
            if (hostAssembly.Name.Name != "MOD_Addk05") throw new Exception("Unexpected host assembly name");
            var host = hostAssembly.MainModule.GetType("MOD_Addk05.ModMain");
            if (host == null || !host.IsPublic) throw new Exception("Public MOD_Addk05.ModMain is missing");

            var hostInit = Method(host, "Init");
            var hostDestroy = Method(host, "Destroy");
            if (hostInit.IsStatic || hostDestroy.IsStatic || hostInit.Body.Instructions.Count == 0 || hostDestroy.Body.Instructions.Count == 0)
                throw new Exception("Host lifecycle methods are not usable instance methods");

            var childTypes = new TypeDefinition[3];
            var childCtors = new MethodDefinition[3];
            var childInits = new MethodDefinition[3];
            var childDestroys = new MethodDefinition[3];
            var fields = new FieldDefinition[3];
            for (int i = 0; i < childAssemblies.Length; i++)
            {
                var childAssembly = childAssemblies[i];
                if (childAssembly.Name.Name != names[i]) throw new Exception("Unexpected input assembly: " + args[i + 1]);
                var child = childAssembly.MainModule.GetType(names[i] + ".ModMain");
                if (child == null || !child.IsPublic) throw new Exception("Public ModMain is missing: " + names[i]);
                if (host.Fields.Any(x => x.Name == "combined_" + names[i]))
                    throw new Exception(names[i] + " is already attached");

                childTypes[i] = child;
                childCtors[i] = Method(child, ".ctor");
                childInits[i] = Method(child, "Init");
                childDestroys[i] = Method(child, "Destroy");
                if (childCtors[i].IsStatic || childInits[i].IsStatic || childDestroys[i].IsStatic ||
                    !childInits[i].IsPublic || !childDestroys[i].IsPublic ||
                    childInits[i].Body.Instructions.Count == 0 || childDestroys[i].Body.Instructions.Count == 0)
                    throw new Exception("Expected public instance Init/Destroy methods: " + names[i]);

                fields[i] = new FieldDefinition("combined_" + names[i], FieldAttributes.Private,
                    hostAssembly.MainModule.ImportReference(child));
                host.Fields.Add(fields[i]);
            }

            // Initialization follows the requested order: growth system, DaoFa,
            // then the NPC appellation compatibility mod.
            var initRet = hostInit.Body.Instructions.Single(x => x.OpCode == OpCodes.Ret);
            var ilInit = hostInit.Body.GetILProcessor();
            for (int i = 0; i < childTypes.Length; i++)
            {
                var skip = Instruction.Create(OpCodes.Nop);
                InsertBefore(ilInit, initRet, new[] {
                    Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, fields[i]),
                    Instruction.Create(OpCodes.Brtrue, skip),
                    Instruction.Create(OpCodes.Ldarg_0),
                    Instruction.Create(OpCodes.Newobj, hostAssembly.MainModule.ImportReference(childCtors[i])),
                    Instruction.Create(OpCodes.Stfld, fields[i]),
                    Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, fields[i]),
                    Instruction.Create(OpCodes.Callvirt, hostAssembly.MainModule.ImportReference(childInits[i])),
                    skip
                });
            }

            // The six-mod host already destroys the Solar child before its
            // original four-mod children. Tear down the new children first, in
            // reverse initialization order, immediately before Solar cleanup.
            var solarLoad = hostDestroy.Body.Instructions.FirstOrDefault(x =>
                x.OpCode == OpCodes.Ldfld && x.Operand is FieldReference f && f.Name == "combined_MOD_TaiYangQiu");
            if (solarLoad == null || solarLoad.Previous == null || solarLoad.Previous.OpCode != OpCodes.Ldarg_0)
                throw new Exception("Cannot locate the existing Solar cleanup block");
            var ilDestroy = hostDestroy.Body.GetILProcessor();
            for (int i = childTypes.Length - 1; i >= 0; i--)
            {
                var skip = Instruction.Create(OpCodes.Nop);
                InsertBefore(ilDestroy, solarLoad.Previous, new[] {
                    Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, fields[i]),
                    Instruction.Create(OpCodes.Brfalse, skip),
                    Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, fields[i]),
                    Instruction.Create(OpCodes.Callvirt, hostAssembly.MainModule.ImportReference(childDestroys[i])),
                    Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldnull),
                    Instruction.Create(OpCodes.Stfld, fields[i]),
                    skip
                });
            }

            var output = Path.GetFullPath(args[4]);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            hostAssembly.Write(output);
            Console.WriteLine("Attached MOD_nOeGHb, MOD_V8F5sl, and MOD_7NHPzN to MOD_Addk05 Init/Destroy.");
        }
        finally
        {
            foreach (var childAssembly in childAssemblies) childAssembly.Dispose();
        }
    }
}
