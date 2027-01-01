using CoreGraphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Minigames;
using System.Reflection;
using UIKit;

namespace XLGIOS;

internal sealed partial class ManagerView
{
    UIButton? skipButton;
    object? shownScene,lastSkipped,requestedSkip;
    long nextSkip;
    static readonly FieldInfo? IntroState=typeof(Intro).GetField("currentState",BindingFlags.Instance|BindingFlags.NonPublic);
    static readonly MethodInfo? SkipBounds=typeof(StardewValley.Event).GetMethod("skipBounds",BindingFlags.Instance|BindingFlags.NonPublic);

    object? SkippableScene()
    {
        if(legacy||busy||controls!=null||editor!=null||panel!=null||Game1.isQuestion)return null;
        var menu=Game1.activeClickableMenu;
        if(menu is TitleMenu title){
            if(TitleMenu.subMenu!=null||title.isTransitioningButtons||title.transitioningCharacterCreationMenu)return null;
            return title.logoFadeTimer>0||title.fadeFromWhiteTimer>0||(!title.titleInPosition&&title.buttonsToShow==0)
                ? title:null;
        }
        bool choosing=menu is DialogueBox {isQuestion:true};
        bool blocked=menu!=null&&menu is not DialogueBox;
        if(choosing||blocked)return null;
        if(Game1.currentMinigame is GrandpaStory story)return story;
        if(Game1.currentMinigame is Intro intro)
            return IntroState?.GetValue(intro) is 1?null:intro;
        if(Game1.currentMinigame!=null||!Game1.eventUp)return null;
        var scene=Game1.CurrentEvent;
        return scene!=null&&SkipPolicy.CanSkipEvent(Game1.eventUp,scene.skippable,scene.skipped,choosing,blocked)
            ? scene:null;
    }
    void HideSkip()
    {
        skipButton?.RemoveFromSuperview();
        skipButton=null;shownScene=null;requestedSkip=null;
    }
    void UpdateSkip()
    {
        var current=SkippableScene();
        if(lastSkipped!=null&&!ReferenceEquals(current,lastSkipped))lastSkipped=null;
        if(requestedSkip!=null){
            var tapped=requestedSkip;
            HideSkip();
            if(SkipPolicy.SameScene(tapped,current,lastSkipped))Skip(tapped);
            return;
        }
        if(current==null||ReferenceEquals(current,lastSkipped)||Environment.TickCount64<nextSkip){
            if(skipButton!=null)HideSkip();
            return;
        }
        if(ReferenceEquals(shownScene,current)&&skipButton?.Superview==game)return;
        HideSkip();
        var win=game!;
        var inset=win.SafeAreaInsets;
        var label=L("跳过动画","Skip scene");
        var button=Button("▶▶  "+label,new CGRect((double)(win.Bounds.Width-inset.Right)-134,
            (double)inset.Top+6,124,46),()=>{
                if(ReferenceEquals(shownScene,current)&&skipButton!=null){
                    skipButton.Enabled=false;
                    requestedSkip=current;
                }
            },true);
        button.AccessibilityLabel=label;
        button.Layer.CornerRadius=16;
        button.BackgroundColor=UIColor.FromRGBA(43,32,23,225);
        button.Layer.BorderColor=UIColor.FromRGB(251,199,86).CGColor;
        button.Layer.BorderWidth=1;
        button.SetTitleColor(UIColor.FromRGB(255,230,148),UIControlState.Normal);
        win.AddSubview(button);
        skipButton=button;shownScene=current;
        trace($"Skip available: {current.GetType().Name}");
    }
    void Skip(object scene)
    {
        // Execute on the game update, only if the same scene is still active.
        // Let Stardew run its normal skip handlers, including mod callbacks.
        nextSkip=Environment.TickCount64+650;
        ReleasePad();
        switch(scene){
            case TitleMenu title:
                title.skipToTitleButtons();
                break;
            case GrandpaStory story:
                story.receiveKeyPress(Keys.Escape);
                break;
            case Intro intro:
                intro.receiveKeyPress(Keys.Escape);
                break;
            case StardewValley.Event evt:
                if(SkipBounds?.Invoke(evt,null) is not Rectangle bounds||bounds.IsEmpty)return;
                evt.receiveMouseClick(bounds.Center.X,bounds.Center.Y);
                if(!evt.skipped&&ReferenceEquals(Game1.CurrentEvent,evt)){
                    Hint(L("当前剧情无法跳过","This scene cannot be skipped right now."));
                    return;
                }
                break;
            default:return;
        }
        lastSkipped=scene;
        trace($"Skip requested: {scene.GetType().Name}");
    }
}
