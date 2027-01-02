"""Run against a local 1.6.15 game, SMAPI and SpaceCore 1.28.4 without executing any mod code."""
import sys
import subprocess
import tempfile
from pathlib import Path
from xml.sax.saxutils import quoteattr

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root/'src'))
import local_setup
import mods

program = r"""
using System.Reflection;
using System.Runtime.CompilerServices;
using StardewValley;
using HarmonyLib;
using XlgBridge;
AppDomain.CurrentDomain.AssemblyResolve += (_, e) => {
    var file = new AssemblyName(e.Name).Name + ".dll";
    foreach (var dir in args) {
        var candidate = Path.Combine(dir, file);
        if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);
    }
    return null;
};
Test();
[MethodImpl(MethodImplOptions.NoInlining)]
static void Test() {
    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    int count = 0;
    foreach (var type in typeof(Friendship).Assembly.GetTypes()) {
        foreach (var m in type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags))) {
            if (!m.IsDefined(typeof(PreparedAttribute), false)) continue;
            RuntimeHelpers.PrepareMethod(m.MethodHandle);
            count++;
        }
    }
    var owner = new Harmony("test.bridge");
    var target = typeof(StardewValley.Menus.ShopMenu).GetMethod("getPlayerCurrencyAmount",
        flags, null, new[]{typeof(Farmer), typeof(int)}, null)!;
    Dispatch.All(owner, typeof(Probe).Assembly);
    if ((int)target.Invoke(null,new object?[]{null,18})! != 39)
        throw new Exception("prefix, state or result failed");
    Dispatch.RemoveAll(owner,null);
    if (Dispatch.Active(target.MethodHandle)) throw new Exception("unpatch failed");
    Console.WriteLine($"Prepared {count} methods. PatchAll, state, skip, ref result and unpatch passed.");
}
[HarmonyPatch(typeof(StardewValley.Menus.ShopMenu),"getPlayerCurrencyAmount",new[]{typeof(Farmer),typeof(int)})]
public static class Probe {
    public static bool Prefix(int __1, out int __state, ref int __result) {
        __state=__1;
        __result=__1+3;
        return false;
    }
    public static void Postfix(ref int __result, int __state) => __result+=__state;
}
"""

def run(game,folders):
    with tempfile.TemporaryDirectory() as temp:
        workspace=Path(temp)
        entries=[mods.parse_manifest(path.resolve(),'local') for path in folders]
        port=local_setup.port_smapi(game,root/'runtime/StardewValley-iOS.ipa',workspace,entries).parent
        test=workspace/'test'
        test.mkdir()
        (test/'Program.cs').write_text(program,encoding='utf8')
        references=''.join(f'<Reference Include="{name}" HintPath={quoteattr(str(folder/(name+".dll")))}/>'
            for name,folder in [('Stardew Valley',port),('MonoGame.Framework',game),
                                ('Mono.Cecil',port),('0Harmony',port),('XlgBridge',port)])
        (test/'test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
            '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>'
            '<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>'
            '</PropertyGroup><ItemGroup>'+references+'</ItemGroup></Project>',encoding='utf8')
        subprocess.run(['dotnet','run','-c','Release','-p:NuGetAudit=false','--',game,game/'smapi-internal'],
                       cwd=test,check=True,timeout=180)

if __name__=='__main__':
    run(Path(sys.argv[1]).resolve(),[Path(a) for a in sys.argv[2:]])
