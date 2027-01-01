using CoreGraphics;
using HarmonyLib;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using UIKit;

namespace XLGIOS;

// Keep Stardew's art, hit rectangles, inventory order, tooltips and animation.
// Only the toolbar draw call sees a shorter vertical layout. Other HUD elements
// use the unmodified viewport, including after a draw exception.
internal sealed class InsetToolbar : Toolbar
{
    internal int Lift;
    internal long LastDraw;
    internal InsetToolbar(Toolbar old)
    {
        buttons=old.buttons;
        transparency=old.transparency;
        yPositionOnScreen=old.yPositionOnScreen;
    }
    public override void draw(SpriteBatch batch)
    {
        var saved=Game1.uiViewport;
        try{
            if(saved.Height>Lift+112)Game1.uiViewport.Height=saved.Height-Lift;
            base.draw(batch);
            if(Game1.activeClickableMenu==null)LastDraw=Environment.TickCount64;
        }finally{Game1.uiViewport=saved;}
    }
}

internal sealed partial class ManagerView
{
    UIViewController? edgeController;
    static bool installedEdgePreference;
    static void PreferBottom(ref UIRectEdge __result)=>__result|=UIRectEdge.Bottom;

    // The SDViOS port runs its graphics device in windowed mode. MonoGame
    // otherwise requests edge protection only while Graphics.IsFullScreen.
    // Scope this to the game controller. Leave system dialogs untouched.
    void ProtectBottomEdge(UIViewController controller)
    {
        if(controller==edgeController)return;
        edgeController=controller;
        var type=controller.GetType();
        if(type.FullName!="Microsoft.Xna.Framework.iOSGameViewController")return;
        if(!installedEdgePreference){
            var getter=type.GetProperty(nameof(UIViewController.PreferredScreenEdgesDeferringSystemGestures),
                BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly)?.GetMethod;
            if(getter==null||getter.ReturnType!=typeof(UIRectEdge))return;
            var postfix=typeof(ManagerView).GetMethod(nameof(PreferBottom),BindingFlags.Static|BindingFlags.NonPublic);
            new Harmony("XLGIOS.Manager.gestures").Patch(getter,postfix:new HarmonyMethod(postfix));
            installedEdgePreference=true;
        }
        controller.SetNeedsUpdateOfScreenEdgesDeferringSystemGestures();
        trace($"Game gesture preference: {controller.PreferredScreenEdgesDeferringSystemGestures}");
    }

    readonly ToolSelection requestedTool=new();
    readonly List<UIControl> slotTargets=new();
    InsetToolbar? toolbar;
    CGRect? slotFrame;
    bool toolbarReady,queued;
    string toolSource="";
    int switchLogs;

    bool CanSelect()=>game!=null&&panel==null&&controls==null&&editor==null&&
        Context.IsWorldReady&&Screen==null&&Game1.currentMinigame==null&&Game1.displayHUD&&
        Game1.player!=null&&!Game1.eventUp&&!Game1.IsChatting&&Game1.farmEvent==null&&
        !Game1.showingEndOfNightStuff&&UIApplication.SharedApplication.ApplicationState==UIApplicationState.Active;

    void HideToolbar()
    {
        requestedTool.Clear();
        queued=false;
        if(!toolbarReady)return;
        toolbarReady=false;
        foreach(var target in slotTargets)target.Hidden=true;
    }

    void UpdateToolbar()
    {
        if(!CanSelect()||Game1.onScreenMenus==null){HideToolbar();return;}
        var menus=Game1.onScreenMenus;
        if(toolbar==null||!menus.Contains(toolbar)){
            HideToolbar();
            toolbar=null;
            for(int i=0;i<menus.Count;i++){
                if(menus[i] is InsetToolbar own){toolbar=own;break;}
                // Respect modded toolbars which may have different slot semantics.
                if(menus[i]?.GetType()!=typeof(Toolbar))continue;
                var replacement=new InsetToolbar((Toolbar)menus[i]);
                menus[i]=replacement;
                toolbar=replacement;
                break;
            }
            slotFrame=null;
        }
        if(toolbar==null||toolbar.buttons.Count!=12){HideToolbar();return;}
        var win=game!;
        var display=Game1.graphics.GraphicsDevice.PresentationParameters;
        double height=(double)win.Bounds.Height;
        double safe=(double)win.SafeAreaInsets.Bottom;
        int lift=ToolSelection.Lift(safe,display.BackBufferHeight,height,Game1.options.uiScale);
        if(toolbar.Lift!=lift){toolbar.Lift=lift;slotFrame=null;}
        if(toolbar.LastDraw==0||Environment.TickCount64-toolbar.LastDraw>300){
            HideToolbar();return;
        }
        var first=ToPoints(toolbar.buttons[0].bounds);
        if(slotFrame!=first||!toolbarReady){
            while(slotTargets.Count<12){
                int index=slotTargets.Count;
                var target=new UIControl{BackgroundColor=UIColor.Clear,MultipleTouchEnabled=false};
                target.TouchDown+=(_,_)=>Guard(()=>RequestTool(index,0));
                slotTargets.Add(target);
            }
            double bottom=height-Math.Max(20,safe)-3;
            for(int i=0;i<12;i++){
                var rect=ToPoints(toolbar.buttons[i].bounds);
                double top=Math.Max(0,(double)rect.GetMidY()-Math.Max(20,(double)rect.Height/2));
                double end=Math.Min(bottom,(double)rect.GetMidY()+Math.Max(20,(double)rect.Height/2));
                var target=slotTargets[i];
                target.Frame=new CGRect((double)rect.X,top,(double)rect.Width,Math.Max(1,end-top));
                if(target.Superview!=win){target.RemoveFromSuperview();win.AddSubview(target);}
                target.Hidden=false;
            }
            if(slotFrame!=first){
                trace($"Toolbar: 12 slots, bottom gap={height-(double)slotTargets[0].Frame.GetMaxY():F0} pt, safe={safe:F0} pt");
            }
            slotFrame=first;
            toolbarReady=true;
        }
        if(queued)ApplyTool();
    }

    void RequestTool(int? slot,int step)
    {
        if(!CanSelect()||Game1.freezeControls)return;
        requestedTool.Request(Game1.player.CurrentToolIndex,slot,step,Environment.TickCount64);
        toolSource=slot.HasValue?"tap":step>0?"R":"L";
        queued=true;
        ApplyTool();
    }

    void ApplyTool()
    {
        int next=requestedTool.Target(Environment.TickCount64);
        if(next<0||!CanSelect()||Game1.freezeControls){requestedTool.Clear();queued=false;return;}
        if(Game1.player.UsingTool)return;
        requestedTool.Clear();queued=false;
        int before=Game1.player.CurrentToolIndex;
        if(toolbar!=null&&toolbarReady&&toolbar.buttons.Count==12){
            toolbar.hoverItem=null;
            var pt=toolbar.buttons[next].bounds.Center;
            toolbar.receiveLeftClick(pt.X,pt.Y);
        }else{
            Game1.player.CurrentToolIndex=next;
            if(Game1.player.ActiveObject!=null)Game1.player.showCarrying();
            else Game1.player.showNotCarrying();
        }
        if(switchLogs++<24)trace($"Tool {toolSource}: {before} -> {Game1.player.CurrentToolIndex}, requested={next}");
    }
}
