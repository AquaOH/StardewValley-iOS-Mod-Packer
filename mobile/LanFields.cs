using System.Reflection;
using StardewValley;
using StardewValley.Menus;

namespace XLGIOS;

internal static class LanFields
{
    // The iOS Harmony shim doesn't run PatchAll. Bind the original 1.28.4
    // postfixes in registration order. No network data or save keys are invented.
    internal static void Install(Action<string> log)
    {
        var game = typeof(Friendship).Assembly;
        var menu = typeof(FarmhandMenu).GetField("XlgLanCallback");
        if (menu == null) { log("LAN callbacks unavailable in this IPA"); return; }
        menu.SetValue(null, (Action<FarmhandMenu>)(_ => {
            if (Game1.gameMode == 6)
                log("LAN farmhand menu disposed during loading: " + Environment.StackTrace);
        }));
        var sc = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
            a.GetName().Name == "SpaceCore" && a.GetName().Version == new Version(1,28,4,0));
        if (sc == null) { log("LAN SpaceCore 1.28.4 not loaded"); return; }
        var bindings = new List<(FieldInfo Field, Delegate Callback)>();
        void Bind(string name, params string[] patches)
        {
            var target = game.GetType("StardewValley." + name, true)!;
            var field = target.GetField("XlgLanCallback",BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)!;
            var callbacks = patches.Select(p => sc.GetType("SpaceCore." + p,true)!
                .GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                    null, new[]{target}, null)!.CreateDelegate(field.FieldType)).ToArray();
            bindings.Add((field, Delegate.Combine(callbacks)!));
        }
        Bind("Friendship","FriendshipConstructorNetFieldInjection");
        Bind("Farmer","FarmerAddNetFieldsPatch","VanillaAssetExpansion.FarmerAddVirtualCurrenciesPatch");
        Bind("FarmerTeam","VanillaAssetExpansion.FarmerTeamAddVirtualCurrenciesPatch",
            "Dungeons.FarmerTeamDeepestDungeonLevelsNetFieldInjectionPatch");
        Bind("GameLocation","Dungeons.GameLocationDungeonNetFieldAdditionsPatch",
            "Dungeons.GameLocationSpawnableNetFieldAdditionsPatch");
        if (new Friendship().NetFields.GetFields().Count() != 11) {
            log("LAN friendship fields already modified, leaving existing hooks intact");
            return;
        }
        try {
            foreach (var b in bindings) b.Field.SetValue(null,b.Callback);
            var fields = new Friendship().NetFields.GetFields().ToArray();
            if (fields.Length != 13 || !fields[11].Name.EndsWith("get_questionsAsked()") ||
                !fields[12].Name.EndsWith("get_askedQuestionToday()"))
                throw new InvalidOperationException("Unexpected SpaceCore friendship fields");
            log("LAN SpaceCore 1.28.4 active: 7 callbacks, 13 friendship fields");
        } catch {
            foreach (var b in bindings) b.Field.SetValue(null,null);
            throw;
        }
    }
}
