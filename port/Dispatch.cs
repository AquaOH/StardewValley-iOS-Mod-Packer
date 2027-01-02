using System.Reflection;
using System.Collections.Concurrent;
using HarmonyLib;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace XlgBridge;

public sealed class PreparedAttribute : Attribute {}

public static class Dispatch
{
    // SMAPI calls this after its own compatibility pass, before loading the mod.
    // Change call sites in memory only. The installed mod files remain untouched.
    public static bool Rewrite(AssemblyDefinition assembly)
    {
        var module = assembly.MainModule;
        if (!module.AssemblyReferences.Any(a=>a.Name=="0Harmony") ||
            assembly.Name.Name is "XLGIOS.Manager" or "SDViOSTouchControlsMod" or "0Harmony") return false;
        bool changed=false;
        foreach(var type in module.GetTypes())
        foreach(var m in type.Methods.Where(m=>m.HasBody))
        foreach(var op in m.Body.Instructions) {
            if ((op.OpCode!=OpCodes.Callvirt && op.OpCode!=OpCodes.Call) ||
                op.Operand is not MethodReference mr || mr.DeclaringType.FullName!="HarmonyLib.Harmony") continue;
            var method=(mr.Name,mr.Parameters.Count) switch {
                ("Patch",5)=>nameof(Register),
                ("PatchAll",0)=>nameof(AllCaller),
                ("PatchAll",1) when mr.Parameters[0].ParameterType.FullName=="System.Reflection.Assembly"=>nameof(All),
                ("Unpatch",2)=>nameof(Remove),
                ("Unpatch",3)=>nameof(RemoveKind),
                ("UnpatchAll",1)=>nameof(RemoveAll),
                _=>null
            };
            if (method==null) continue;
            var redirect=typeof(Dispatch).GetMethod(method)!;
            op.Operand=module.ImportReference(redirect);
            op.OpCode=OpCodes.Call;
            changed=true;
        }
        return changed;
    }

    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    sealed record Hook(string Owner, MethodInfo Patch, bool Prefix, int Priority, string[] Before, string[] After,
        string Key, int[] Slots, FieldInfo?[] Fields);
    static readonly ConcurrentDictionary<RuntimeMethodHandle, Hook[]> hooks=new();
    static readonly ConcurrentDictionary<string,string> report=new();
    public static string[] Report()=>report.OrderBy(p=>p.Key).Select(p=>p.Key+"\t"+p.Value).ToArray();
    static string Key(MethodInfo patch,MethodBase? target)=>
        patch.Module.Assembly.GetName().Name+"\t"+patch.DeclaringType?.Name+"."+patch.Name+" → "+
        (target==null?"?":target.DeclaringType?.Name+"."+target.Name+" #"+target.MetadataToken);
    static void Skip(MethodInfo patch,MethodBase? target,string reason)=>report[Key(patch,target)]="skip "+reason;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void AllCaller(Harmony owner)=>All(owner,Assembly.GetCallingAssembly());
    public static void All(Harmony owner,Assembly assembly)
    {
        Type[] types;
        try { types=assembly.GetTypes(); }
        catch(ReflectionTypeLoadException e){types=e.Types.OfType<Type>().ToArray();}
        foreach(var t in types) {
            if(!t.CustomAttributes.Any(a=>a.AttributeType.Name=="HarmonyPatch"))continue;
            var methods=t.GetMethods(Flags|BindingFlags.DeclaredOnly);
            foreach(var p in methods) {
                string? kind=new[]{"Prefix","Postfix","Transpiler","Finalizer","ReversePatch"}
                    .FirstOrDefault(k=>p.Name==k||p.CustomAttributes.Any(a=>a.AttributeType.Name=="Harmony"+k));
                if(kind==null)continue;
                try {
                    if(methods.Any(m=>m.Name is "TargetMethod" or "TargetMethods" or "Prepare" or "Cleanup" ||
                       m.CustomAttributes.Any(a=>a.AttributeType.Name is "HarmonyPrepare" or "HarmonyTargetMethod" or "HarmonyTargetMethods" or "HarmonyCleanup"))) {
                        Skip(p,null,"dynamic selection");continue;
                    }
                    var info=HarmonyMethodExtensions.Merge(HarmonyMethodExtensions.GetMergedFromType(t),
                        HarmonyMethodExtensions.GetMergedFromMethod(p));
                    var type=info.declaringType;
                    var name=info.methodType switch {
                        MethodType.Getter=>"get_"+info.methodName, MethodType.Setter=>"set_"+info.methodName,
                        MethodType.Constructor=>".ctor",MethodType.Normal or null=>info.methodName,_=>null
                    };
                    if(type==null||name==null){Skip(p,null,"target");continue;}
                    var candidates=type.GetMethods(Flags|BindingFlags.DeclaredOnly).Cast<MethodBase>()
                        .Concat(type.GetConstructors(Flags)).Where(m=>m.Name==name).ToArray();
                    if(info.argumentTypes!=null)candidates=candidates.Where(m=>m.GetParameters().Select(a=>a.ParameterType).SequenceEqual(info.argumentTypes)).ToArray();
                    else if(name==".ctor")candidates=candidates.Where(m=>m.GetParameters().Length==0).ToArray();
                    if(candidates.Length!=1){Skip(p,null,"ambiguous target");continue;}
                    info.method=p;
                    Add(owner.Id,candidates[0],info,kind);
                } catch(Exception e){Skip(p,null,e.GetType().Name);}
            }
        }
    }

    public static MethodInfo? Register(Harmony owner,MethodBase original,HarmonyMethod? prefix,HarmonyMethod? postfix,
        HarmonyMethod? transpiler,HarmonyMethod? finalizer)
    {
        Add(owner.Id,original,prefix,"Prefix");
        Add(owner.Id,original,postfix,"Postfix");
        Add(owner.Id,original,transpiler,"Transpiler");
        Add(owner.Id,original,finalizer,"Finalizer");
        return original as MethodInfo;
    }

    static Type Plain(Type t)=>t.IsByRef?t.GetElementType()!:t;
    static void Add(string owner,MethodBase target,HarmonyMethod? info,string kind)
    {
        if(info?.method is not MethodInfo p)return;
        try {
            if(target?.IsConstructor==true && kind=="Prefix"){Skip(p,target,"constructor prefix");return;}
            if(kind is not ("Prefix" or "Postfix")){Skip(p,target,kind);return;}
            if(p.Module.Assembly.GetName().Name=="SpaceCore" && p.DeclaringType?.Name is
               "FriendshipConstructorNetFieldInjection" or "FarmerAddNetFieldsPatch" or "FarmerTeamAddVirtualCurrenciesPatch"
               or "FarmerAddVirtualCurrenciesPatch" or "GameLocationDungeonNetFieldAdditionsPatch" or
               "FarmerTeamDeepestDungeonLevelsNetFieldInjectionPatch" or "GameLocationSpawnableNetFieldAdditionsPatch") {
                report[Key(p,target)]="LAN";return;
            }
            if(target==null||!target.IsDefined(typeof(PreparedAttribute),false)){Skip(p,target,"no hook");return;}
            bool prefix=kind=="Prefix";
            if(!p.IsStatic||p.ContainsGenericParameters||(p.ReturnType!=typeof(void)&&!(prefix&&p.ReturnType==typeof(bool)))){
                Skip(p,target,"signature");return;
            }
            var args=target.GetParameters();
            var parms=p.GetParameters();
            var slots=new int[parms.Length];
            var fields=new FieldInfo?[slots.Length];
            for(int i=0;i<slots.Length;i++){
                var arg=parms[i];
                var n=arg.Name!;
                Type? actual=null;
                int index=-1;
                if(n=="__instance"&&!target.IsStatic){index=-2;actual=target.DeclaringType;}
                else if(n=="__result" && target is MethodInfo mi && mi.ReturnType!=typeof(void)){index=-3;actual=mi.ReturnType;}
                else if(n=="__state"){index=-4;actual=Plain(arg.ParameterType);}
                else if(n=="__args"){index=-5;actual=typeof(object[]);}
                else if(n=="__originalMethod"){index=-6;actual=target.GetType();}
                else if(n=="__runOriginal"){index=-7;actual=typeof(bool);}
                else if(n.StartsWith("___")){
                    var f=target.DeclaringType!.GetField(n[3..],Flags);
                    if(f!=null&&(f.IsStatic||!target.IsStatic)&&(!arg.ParameterType.IsByRef||!f.IsInitOnly)){
                        index=-8;fields[i]=f;actual=f.FieldType;
                    }
                } else {
                    if(n.StartsWith("__")&&int.TryParse(n[2..],out var j))index=j;
                    else index=Array.FindIndex(args,a=>a.Name==n);
                    if(index>=0&&index<args.Length)actual=Plain(args[index].ParameterType);
                }
                if(actual==null||!Plain(arg.ParameterType).IsAssignableFrom(actual)||
                   (arg.ParameterType.IsByRef && (Plain(arg.ParameterType)!=actual || index is -2 or -5 or -6 or -7))){
                    Skip(p,target,"parameter "+n);return;
                }
                slots[i]=index;
            }
            var key=Key(p,target);
            var h=new Hook(owner,p,prefix,info.priority<0?400:info.priority,info.before??[],info.after??[],key,slots,fields);
            hooks.AddOrUpdate(target.MethodHandle,[h],(_,old)=>Sort(old.Where(x=>x.Key!=key).Append(h)));
            report[key]="ready";
        } catch(Exception e){Skip(p,target,e.GetType().Name);}
    }
    static Hook[] Sort(IEnumerable<Hook> source)
    {
        var pending=source.OrderByDescending(h=>h.Prefix).ThenByDescending(h=>h.Priority).ToList();
        var result=new List<Hook>();
        while(pending.Count>0){
            var next=pending.FirstOrDefault(h=>!pending.Any(o=>o.Prefix==h.Prefix && o.Owner!=h.Owner &&
                (h.After.Contains(o.Owner)||o.Before.Contains(h.Owner))))??pending[0];
            result.Add(next);pending.Remove(next);
        }
        return result.ToArray();
    }
    static void Drop(RuntimeMethodHandle id, Func<Hook,bool> predicate)
    {
        if(!hooks.TryGetValue(id,out var old))return;
        foreach(var h in old.Where(predicate))report[h.Key]="removed";
        hooks.TryUpdate(id,old.Where(h=>!predicate(h)).ToArray(),old);
    }
    public static void Remove(Harmony _,MethodBase m,MethodInfo patch)=>Drop(m.MethodHandle,h=>h.Patch==patch);
    public static void RemoveKind(Harmony caller,MethodBase m,HarmonyPatchType kind,string? owner)=>
        Drop(m.MethodHandle,h=>(owner=="*"||h.Owner==(owner??caller.Id))&&
            (kind==HarmonyPatchType.All||kind==(h.Prefix?HarmonyPatchType.Prefix:HarmonyPatchType.Postfix)));
    public static void RemoveAll(Harmony caller,string? owner){
        foreach(var id in hooks.Keys)Drop(id,h=>h.Owner==(owner??caller.Id));
    }

    public static bool Active(RuntimeMethodHandle id)=>hooks.TryGetValue(id,out var list)&&list.Length!=0;
    // frame = [instance, result, state, runOriginal, args]
    public static bool Run(RuntimeMethodHandle id,object?[] frame,bool prefix)
    {
        if(!hooks.TryGetValue(id,out var list))return true;
        var args=(object?[])frame[4]!;
        foreach(var h in list){
            if(h.Prefix!=prefix)continue;
            if(prefix && frame[3] is false && (h.Patch.ReturnType!=typeof(void) ||
                h.Patch.GetParameters().Any(p=>p.ParameterType.IsByRef)))continue;
            try {
                var values=new object?[h.Slots.Length];
                var parms=h.Patch.GetParameters();
                var states=(Dictionary<Type,object?>?)frame[2];
                for(int i=0;i<values.Length;i++)values[i]=h.Slots[i] switch {
                    -2=>frame[0],-3=>frame[1],-4=>states?.GetValueOrDefault(h.Patch.DeclaringType!),
                    -5=>args,-6=>MethodBase.GetMethodFromHandle(id),-7=>frame[3],
                    -8=>h.Fields[i]!.GetValue(frame[0]),var n=>args[n]
                };
                var ok=h.Patch.Invoke(null,values);
                for(int i=0;i<values.Length;i++)if(parms[i].ParameterType.IsByRef){
                    int n=h.Slots[i];
                    if(n>=0)args[n]=values[i];
                    if(n==-3)frame[1]=values[i];
                    if(n==-4){
                        states??=new();frame[2]=states;states[h.Patch.DeclaringType!]=values[i];
                    }
                    if(n==-8)h.Fields[i]!.SetValue(frame[0],values[i]);
                }
                if(ok is false)frame[3]=false;
                report.TryUpdate(h.Key,"ran","ready");
            } catch(Exception e){
                Drop(id,x=>x==h);
                report[h.Key]="error "+(e.InnerException??e).GetType().Name;
            }
        }
        return (bool)frame[3]!;
    }
}
