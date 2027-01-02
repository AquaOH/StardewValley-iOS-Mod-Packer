using Mono.Cecil;
using Mono.Cecil.Cil;

// Build a private, version-specific copy. No reference to any optional mod is
// added to the game. A missing callback leaves the original method unchanged.
internal static class LanPort
{
    public static void Build(string source, string output, IAssemblyResolver resolver)
    {
        using var game = AssemblyDefinition.ReadAssembly(source, new ReaderParameters { AssemblyResolver = resolver });
        if (game.Name.Version != new Version(1,6,15,24356)) return;
        var mod = game.MainModule;
        var action = mod.GetTypeReferences().First(t => t.FullName == "System.Action" + (char)96 + "1");
        if (action.GenericParameters.Count == 0) action.GenericParameters.Add(new GenericParameter("T",action));
        foreach (var name in new[]{"Friendship","Farmer","FarmerTeam","GameLocation","Menus.FarmhandMenu"})
        {
            var type = mod.GetType("StardewValley." + name);
            var method = type.Methods.Single(m => name switch {
                "Friendship" or "FarmerTeam" => m.Name == ".ctor" && !m.HasParameters,
                "Menus.FarmhandMenu" => m.Name == "Dispose" && m.Parameters.Count == 1,
                _ => m.Name == "initNetFields"
            });
            var callback = new GenericInstanceType(action);
            callback.GenericArguments.Add(type);
            var hook = new FieldDefinition("XlgLanCallback", FieldAttributes.Public | FieldAttributes.Static, callback);
            type.Fields.Add(hook);
            var invoke = new MethodReference("Invoke", mod.TypeSystem.Void, callback) { HasThis = true };
            invoke.Parameters.Add(new ParameterDefinition(action.GenericParameters[0]));
            var il = method.Body.GetILProcessor();
            if (name == "Menus.FarmhandMenu") {
                var start = method.Body.Instructions[0];
                il.InsertBefore(start,il.Create(OpCodes.Ldsfld,hook));
                il.InsertBefore(start,il.Create(OpCodes.Brfalse,start));
                il.InsertBefore(start,il.Create(OpCodes.Ldsfld,hook));
                il.InsertBefore(start,il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(start,il.Create(OpCodes.Callvirt,invoke));
                continue;
            }
            foreach (var ret in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToArray()) {
                // Preserve all branches that target the original return instruction.
                var end = il.Create(OpCodes.Ret);
                ret.OpCode = OpCodes.Ldsfld;
                ret.Operand = hook;
                var tail = ret;
                foreach (var i in new[]{il.Create(OpCodes.Brfalse,end),il.Create(OpCodes.Ldsfld,hook),
                    il.Create(OpCodes.Ldarg_0),il.Create(OpCodes.Callvirt,invoke),end}) {
                    il.InsertAfter(tail,i);
                    tail = i;
                }
            }
        }

        // On iOS a missing sound instance can throw every tick, causing SMAPI
        // to close the active menu. Confine the fallback to the audio update.
        var wrapper = mod.GetType("StardewValley.Audio.AudioEngineWrapper");
        var update = wrapper.Methods.Single(m => m.Name == "Update" && !m.HasParameters);
        var body = update.Body;
        if (body.Instructions.Count != 4 || body.ExceptionHandlers.Count != 0 ||
            body.Instructions[2].Operand is not MethodReference call ||
            call.FullName != "System.Void Microsoft.Xna.Framework.Audio.AudioEngine::Update()")
            throw new InvalidDataException("Unexpected audio update");
        var audio = body.GetILProcessor();
        var done = body.Instructions.Last();
        var handler = audio.Create(OpCodes.Pop);
        audio.InsertBefore(done,audio.Create(OpCodes.Leave,done));
        audio.InsertBefore(done,handler);
        audio.InsertBefore(done,audio.Create(OpCodes.Leave,done));
        body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch) {
            CatchType = new TypeReference("System","NullReferenceException",mod,action.Scope),
            TryStart = body.Instructions[0], TryEnd = handler, HandlerStart = handler, HandlerEnd = done
        });
        Weave.Prepare(mod,Path.GetDirectoryName(output)!,resolver);
        game.Write(output);
        PatchQuickSave(mod,Path.GetDirectoryName(output)!,resolver);
    }

    // FarmhandMenu owns the connection until the host approves the player.
    static void PatchQuickSave(ModuleDefinition game, string dir, IAssemblyResolver resolver)
    {
        using var touch = AssemblyDefinition.ReadAssembly(Path.Combine(dir,"TouchInput.dll"),
            new ReaderParameters { AssemblyResolver = resolver });
        var mod = touch.MainModule;
        var update = mod.GetType("SDViOSTouchControls.QuickSaveManager").Methods.Single(m => m.Name == "Update");
        var clear = update.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "set_subMenu"
            && i.Next.Operand is MethodReference exit && exit.Name == "exitActiveMenu");
        var nullArg = clear.Previous;
        var resume = clear.Next.Next;
        if (nullArg.OpCode != OpCodes.Ldnull || nullArg.Previous.Operand != resume)
            throw new InvalidDataException("Unexpected quick-load menu cleanup");
        var getMenu = game.GetType("StardewValley.Menus.TitleMenu").Methods.Single(m => m.Name == "get_subMenu");
        var il = update.Body.GetILProcessor();
        il.InsertBefore(nullArg,il.Create(OpCodes.Call,mod.ImportReference(getMenu)));
        il.InsertBefore(nullArg,il.Create(OpCodes.Isinst,mod.ImportReference(game.GetType("StardewValley.Menus.FarmhandMenu"))));
        il.InsertBefore(nullArg,il.Create(OpCodes.Brtrue,resume));
        touch.Write(Path.Combine(dir,"SDViOSTouchControlsMod.dll"));
    }
}
