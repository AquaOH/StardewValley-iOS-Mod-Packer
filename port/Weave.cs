using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Text.Json;

internal static class Weave
{
    static ModuleDefinition bridge=null!;
    static MethodReference Import(ModuleDefinition mod,string name)=>mod.ImportReference(
        bridge.GetType("XlgBridge.Dispatch").Methods.Single(m=>m.Name==name));

    public static void Loader(ModuleDefinition smapi,string dir)
    {
        bridge=ModuleDefinition.ReadModule(Path.Combine(dir,"XlgBridge.dll"));
        var loader=smapi.GetType("StardewModdingAPI.Framework.ModLoading.AssemblyLoader");
        var load=loader.Methods.Single(m=>m.Name=="Load"&&m.Parameters.Count==3);
        var call=load.Body.Instructions.Single(i=>i.Operand is MethodReference m&&m.Name=="RewriteAssembly");
        var il=load.Body.GetILProcessor();
        var store=call.Next;
        // OR our dirty flag with SMAPI's. Keep its symbol handling and rewrite pipeline.
        if(store.Next.Next.Operand is not FieldReference def || def.Name!="Definition")
            throw new InvalidDataException("Unexpected SMAPI loader");
        var local=store.Next;
        il.InsertBefore(store,il.Create(local.OpCode,(VariableDefinition)local.Operand));
        il.InsertBefore(store,il.Create(OpCodes.Ldfld,def));
        il.InsertBefore(store,il.Create(OpCodes.Call,Import(smapi,"Rewrite")));
        il.InsertBefore(store,il.Create(OpCodes.Or));
    }

    record Input(string key,string[] files);
    static IEnumerable<object> Values(CustomAttributeArgument a)
    {
        if(a.Value is CustomAttributeArgument[] args)return args.SelectMany(Values);
        return new[]{a.Value};
    }
    public static void Prepare(ModuleDefinition game,string dir,IAssemblyResolver resolver,bool scan=false)
    {
        var inputs=JsonSerializer.Deserialize<Input[]>(File.ReadAllText(Path.Combine(dir,"inputs.json")))!;
        var reports=new Dictionary<string,object>();
        var selected=new HashSet<MethodDefinition>();
        var types=game.GetTypes().ToDictionary(t=>t.FullName);
        foreach(var input in inputs){
            int manual=0,classes=0,transpilers=0,reverse=0,dynamic=0,errors=0,refs=0;
            var targets=new HashSet<MethodDefinition>();
            void Find(HashSet<string> names,HashSet<string> owners){
                foreach(var owner in owners)if(types.TryGetValue(owner,out var type))
                    foreach(var m in type.Methods)if(names.Contains(m.Name)|| (m.IsGetter||m.IsSetter)&&names.Contains(m.Name[4..]))
                        targets.Add(m);
            }
            foreach(var path in input.files)try {
                using var dll=ModuleDefinition.ReadModule(path,new ReaderParameters{AssemblyResolver=resolver});
                if(!dll.AssemblyReferences.Any(a=>a.Name=="0Harmony"))continue;
                refs++;
                foreach(var type in dll.GetTypes()){
                    var attrs=type.CustomAttributes.Where(a=>a.AttributeType.FullName=="HarmonyLib.HarmonyPatch").ToList();
                    if(attrs.Count>0){
                        classes++;
                        var data=attrs.Concat(type.Methods.SelectMany(m=>m.CustomAttributes)
                            .Where(a=>a.AttributeType.FullName=="HarmonyLib.HarmonyPatch"))
                            .SelectMany(a=>a.ConstructorArguments).SelectMany(Values).ToArray();
                        var names=data.OfType<string>().ToHashSet();
                        if(names.Count==0)names.Add(".ctor");
                        Find(names,data.OfType<TypeReference>().Select(t=>t.FullName).ToHashSet());
                        if(type.Methods.Any(m=>m.Name is "TargetMethod" or "TargetMethods" or "Prepare" or "Cleanup"))dynamic++;
                    }
                    foreach(var m in type.Methods.Where(m=>m.HasBody)){
                        if(m.Name.StartsWith("Transpil",StringComparison.OrdinalIgnoreCase) && m.ReturnType.FullName.Contains("HarmonyLib.CodeInstruction") ||
                           m.CustomAttributes.Any(a=>a.AttributeType.Name=="HarmonyTranspiler"))transpilers++;
                        if(m.CustomAttributes.Any(a=>a.AttributeType.Name=="HarmonyReversePatch"))reverse++;
                        var ops=m.Body.Instructions;
                        var calls=ops.Select(i=>i.Operand).OfType<MethodReference>().ToList();
                        int count=calls.Count(r=>r.DeclaringType.FullName=="HarmonyLib.Harmony"&&r.Name=="Patch");
                        manual+=count;
                        if(count==0&&!calls.Any(r=>r.DeclaringType.FullName=="HarmonyLib.AccessTools"))continue;
                        foreach(var op in ops.Where(o=>o.OpCode==OpCodes.Ldftn||o.OpCode==OpCodes.Ldvirtftn||o.OpCode==OpCodes.Ldtoken))
                            if(op.Operand is MethodReference token && types.TryGetValue(token.DeclaringType.FullName,out var owner))
                                foreach(var candidate in owner.Methods.Where(x=>x.FullName==token.FullName))targets.Add(candidate);
                        var names=ops.Select(i=>i.Operand).OfType<string>().Where(s=>s.Length<180).ToHashSet();
                        var owners=ops.Select(i=>i.Operand).OfType<TypeReference>().Select(t=>t.FullName)
                            .Concat(calls.OfType<GenericInstanceMethod>().SelectMany(g=>g.GenericArguments).Select(t=>t.FullName)).ToHashSet();
                        foreach(var n in names.ToArray())if(n.Contains(':')){
                            var parts=n.Split(':');owners.Add(parts[0]);names.Add(parts[^1]);
                        }
                        if(calls.Any(r=>r.Name is "Constructor" or "GetConstructor"))names.Add(".ctor");
                        Find(names,owners);
                    }
                }
            } catch(Exception){errors++;}
            var eligible=targets.Where(Eligible).ToList();
            selected.UnionWith(eligible);
            reports[input.key]=new {manual,classes,transpilers,reverse,dynamic,errors,refs,
                candidates=eligible.Count,excluded=targets.Count-eligible.Count,
                targets=eligible.Select(m=>m.DeclaringType.Name+"."+m.Name).Distinct().Order().Take(150).ToArray()};
        }
        File.WriteAllText(Path.Combine(dir,"report.json"),JsonSerializer.Serialize(reports));
        if(!scan)foreach(var method in selected)Inject(game,method);
    }

    static bool Eligible(MethodDefinition m)
    {
        if(m.Parameters.Any(p=>p.IsOut)||!m.HasBody||m.HasGenericParameters||m.DeclaringType.HasGenericParameters||
            m.DeclaringType.IsValueType||m.ReturnType.IsByReference||m.IsConstructor&&m.IsStatic||
            m.Body.Instructions.All(i=>i.OpCode!=OpCodes.Ret)||
            m.Body.Instructions.Any(i=>i.OpCode==OpCodes.Tail||i.OpCode==OpCodes.Jmp)||
            m.DeclaringType.Name is "SaveGame" or "SaveSerializer")return false;
        foreach(var arg in m.Parameters.Select(p=>p.ParameterType).Append(m.ReturnType)){
            var t=arg is ByReferenceType r?r.ElementType:arg;
            if(t.IsPointer||t.IsFunctionPointer||t.IsByReference||t.IsRequiredModifier||t.IsOptionalModifier||
               t.ContainsGenericParameter||t.FullName.Contains("Span"+(char)96)||t.FullName.StartsWith("System.TypedReference"))return false;
        }
        return true;
    }
    static void Inject(ModuleDefinition mod,MethodDefinition m)
    {
        var body=m.Body;
        var il=body.GetILProcessor();
        var obj=mod.TypeSystem.Object;
        var array=new ArrayType(obj);
        var old=body.Instructions.ToArray();
        var marker=bridge.GetType("XlgBridge.PreparedAttribute").Methods.Single(x=>x.IsConstructor);
        m.CustomAttributes.Add(new CustomAttribute(mod.ImportReference(marker)));
        var frame=new VariableDefinition(array);
        var args=new VariableDefinition(array);
        body.Variables.Add(frame);body.Variables.Add(args);
        var result=new VariableDefinition(m.ReturnType);
        bool returns=m.ReturnType.MetadataType!=MetadataType.Void;
        if(returns)body.Variables.Add(result);
        var done=il.Create(OpCodes.Nop);
        var finish=il.Create(OpCodes.Nop);
        var start=old[0];
        if(m.IsConstructor){
            var init=old.FirstOrDefault(i=>i.OpCode==OpCodes.Call&&i.Operand is MethodReference r&&r.Name==".ctor"&&
                (r.DeclaringType.FullName==m.DeclaringType.FullName||r.DeclaringType.FullName==m.DeclaringType.BaseType?.FullName));
            if(init==null){m.CustomAttributes.RemoveAt(m.CustomAttributes.Count-1);return;}
            start=init.Next;
        }
        // Branches may not enter protected regions directly.
        var entry=il.Create(OpCodes.Nop);
        il.InsertBefore(start,entry);
        start=entry;
        foreach(var op in old){
            if(op.OpCode.OperandType==OperandType.ShortInlineBrTarget)
                op.OpCode=OpCodeLong(op.OpCode);
            if(op.OpCode!=OpCodes.Ret)continue;
            if(returns){op.OpCode=OpCodes.Stloc;op.Operand=result;il.InsertAfter(op,il.Create(OpCodes.Br,done));}
            else {op.OpCode=OpCodes.Br;op.Operand=done;}
        }
        bool before=true;
        void E(Instruction i){if(before)il.InsertBefore(start,i);else il.Append(i);}
        void Op(OpCode code)=>E(il.Create(code));
        void Num(int n)=>E(il.Create(OpCodes.Ldc_I4,n));
        void Load(VariableDefinition v)=>E(il.Create(OpCodes.Ldloc,v));
        void Store(VariableDefinition v)=>E(il.Create(OpCodes.Stloc,v));
        void Token()=>E(il.Create(OpCodes.Ldtoken,m));
        void Call(string name)=>E(il.Create(OpCodes.Call,Import(mod,name)));
        void Box(TypeReference t){if(t.IsValueType)E(il.Create(OpCodes.Box,t));}
        void Cast(TypeReference t)=>E(il.Create(t.IsValueType?OpCodes.Unbox_Any:OpCodes.Castclass,t));
        void Put(int slot,Action value){Load(frame);Num(slot);value();Op(OpCodes.Stelem_Ref);}
        void SaveArgs(){
            foreach(var p in m.Parameters){
                var t=p.ParameterType;
                Load(args);Num(p.Index);E(il.Create(OpCodes.Ldarg,p));
                if(t is ByReferenceType r){
                    t=r.ElementType;
                    if(before&&p.IsOut){Op(OpCodes.Pop);Op(OpCodes.Ldnull);Op(OpCodes.Stelem_Ref);continue;}
                    E(il.Create(OpCodes.Ldobj,t));
                }
                Box(t);Op(OpCodes.Stelem_Ref);
            }
        }
        void RestoreArgs(){
            foreach(var p in m.Parameters){
                var t=p.ParameterType;
                bool byref=t is ByReferenceType;
                if(before&&p.IsOut||!before&&!byref)continue;
                if(byref){t=((ByReferenceType)t).ElementType;E(il.Create(OpCodes.Ldarg,p));}
                Load(args);Num(p.Index);Op(OpCodes.Ldelem_Ref);Cast(t);
                E(byref?il.Create(OpCodes.Stobj,t):il.Create(OpCodes.Starg,p));
            }
        }
        Op(OpCodes.Ldnull);Store(frame);
        Token();Call("Active");E(il.Create(OpCodes.Brfalse,start));
        Num(5);E(il.Create(OpCodes.Newarr,obj));Store(frame);
        Num(m.Parameters.Count);E(il.Create(OpCodes.Newarr,obj));Store(args);
        Put(0,()=>Op(m.IsStatic?OpCodes.Ldnull:OpCodes.Ldarg_0));
        if(returns){
            E(il.Create(OpCodes.Ldloca,result));E(il.Create(OpCodes.Initobj,m.ReturnType));
            Put(1,()=>{Load(result);Box(m.ReturnType);});
        }
        Put(3,()=>{Num(1);Box(mod.TypeSystem.Boolean);});Put(4,()=>Load(args));
        SaveArgs();Token();Load(frame);Num(1);Call("Run");
        RestoreArgs();
        E(il.Create(OpCodes.Brtrue,start));E(il.Create(OpCodes.Br,finish));
        before=false;
        foreach(var handler in body.ExceptionHandlers){handler.HandlerEnd??=done;handler.TryEnd??=done;}
        E(done);var ret=il.Create(OpCodes.Nop);
        Load(frame);E(il.Create(OpCodes.Brfalse,ret));
        if(returns)Put(1,()=>{Load(result);Box(m.ReturnType);});
        SaveArgs();
        E(finish);Token();Load(frame);Num(0);Call("Run");Op(OpCodes.Pop);RestoreArgs();
        if(returns){Load(frame);Num(1);Op(OpCodes.Ldelem_Ref);Cast(m.ReturnType);Store(result);}
        E(ret);if(returns)Load(result);Op(OpCodes.Ret);
    }
    static OpCode OpCodeLong(OpCode code)=>(OpCode)typeof(OpCodes).GetField(code.Code.ToString()[..^2])!.GetValue(null)!;
}
