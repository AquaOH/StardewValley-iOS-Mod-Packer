using CoreGraphics;
using Foundation;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using System.Reflection;
using UIKit;
using Rectangle=Microsoft.Xna.Framework.Rectangle;
using NFloat=System.Runtime.InteropServices.NFloat;

namespace XLGIOS;

internal sealed partial class ManagerView
{
    // Keep UIKit event targets alive independently of the MonoGame render surface.
    readonly List<UIView> dock=new();
    readonly HashSet<string> errors=new();
    readonly PadInput<SButton> buttons=new();
    readonly List<(TextBox Box,string Label)> boxes=new();
    UIView? controls,editor;
    UIView? selection;
    UITextField? input;
    IClickableMenu? lastMenu;
    string layout="";
    bool padOn=true,menuPad=true;
    int padSize=1;
    object? original;
    Type? originalType;
    bool firstAttach=true;
    internal bool AtTitle=>!Context.IsWorldReady && Game1.activeClickableMenu is TitleMenu;
    static bool InIntro=>Game1.currentMinigame is StardewValley.Minigames.GrandpaStory or StardewValley.Minigames.Intro;
    static IClickableMenu? Screen=>Game1.activeClickableMenu is TitleMenu title ? TitleMenu.subMenu??title : Game1.activeClickableMenu;
    string SettingsFile=>Path.Combine(library.Root,"touch.txt");

    void Report(Exception ex)
    {
        string msg=ex.GetType().Name+" at "+ex.TargetSite?.Name;
        if(errors.Add(msg))trace("UI error: "+msg);
    }
    void LoadControls()
    {
        if(File.Exists(SettingsFile)){
            var fields=File.ReadAllLines(SettingsFile);
            padOn=fields.ElementAtOrDefault(0)!="off";
            menuPad=fields.ElementAtOrDefault(2)!="off";
            if(int.TryParse(fields.ElementAtOrDefault(1),out var size))padSize=Math.Clamp(size,0,2);
        }
    }
    void SaveControls()=>File.WriteAllLines(SettingsFile,new[]{padOn?"on":"off",padSize.ToString(),menuPad?"on":"off"});

    // The legacy bar uses raw pixels (34px high) and its MODS item is a hotkey
    // drawer. Keep the original tap-to-click pipeline, replacing only the pad UI.
    void SyncLegacy()
    {
        originalType??=AppDomain.CurrentDomain.GetAssemblies()
            .Select(a=>a.GetType("SDViOSTouchControls.TouchVirtualPad")).FirstOrDefault(t=>t!=null);
        if(originalType==null)return;
        original??=originalType.GetProperty("Instance")?.GetValue(null);
        if(original==null)return;
        originalType.GetProperty("IsVisible")?.SetValue(original,false);
        foreach(string key in new[]{"Toggle","Settings","Keyboard","Menu","HotkeyDrawerToggle"}){
            var f=originalType.GetField("_btn"+key+"Rect",BindingFlags.NonPublic|BindingFlags.Instance);
            if(f?.FieldType==typeof(Rectangle))f.SetValue(original,new Rectangle(-900,-900,1,1));
        }
    }

    internal void Attach()
    {
        var windows=UIApplication.SharedApplication.Windows;
        var win=windows.FirstOrDefault(a=>a.IsKeyWindow && a.RootViewController!=null && !a.Hidden)
            ??windows.FirstOrDefault(a=>a.RootViewController!=null&&!a.Hidden);
        if(win==null||win.Bounds.Width<1||win.Bounds.Height<1)return;
        if(game!=win){game=win;layout="";}
        if(Presenter.PresentedViewController!=null)return;
        try{ProtectBottomEdge(Presenter);}catch(Exception ex){Report(ex);}
        if(legacy)return;
        if(panel!=null||controls!=null||editor!=null){
            var layer=editor??controls??panel!;
            if(layer.Superview!=win)win.AddSubview(layer);
            win.BringSubviewToFront(layer);
            return;
        }
        RefreshMenu();
        if(activeMap!=CurrentMap){
            activeMap=CurrentMap;
            RemoveMapTip();layout="";
        }
        bool fishing=Screen is BobberBar;
        var menu=Screen!=null&&!fishing;
        var inset=win.SafeAreaInsets;
        double l=(double)inset.Left+8,t=(double)inset.Top+6,
            r=(double)(win.Bounds.Width-inset.Right)-8,b=(double)(win.Bounds.Height-inset.Bottom)-8;
        var signature=$"{l}/{t}/{r}/{b}/{AtTitle}/{menu}/{fishing}/{Context.IsWorldReady}/{InIntro}/{padOn}/{menuPad}/{padSize}/{boxes.Count}/{zh}";
        if(signature!=layout){
            ReleasePad();
            foreach(var item in dock)item.RemoveFromSuperview();
            dock.Clear();
            if(activeMap!=null)MountMap(activeMap);
            if(Screen is CharacterCustomization create){
                try{AddColorTracks(create);}catch(Exception ex){Report(ex);}
            }
            double x=l;
            void Top(string label,double width,Action action,string description){
                var button=Button(label,new CGRect(x,t,width,44),action,true);
                button.AccessibilityLabel=description;
                button.Layer.CornerRadius=16;
                button.Layer.BorderColor=UIColor.FromRGBA(255,243,204,120).CGColor;
                button.Layer.BorderWidth=1;
                button.BackgroundColor=UIColor.FromRGBA(32,29,28,178);
                button.SetTitleColor(UIColor.FromRGB(255,243,210),UIControlState.Normal);
                button.TitleLabel!.Font=UIFont.BoldSystemFontOfSize(label=="⚙"?22:14);
                AddDock(button);
                x+=width+6;
            }
            if(AtTitle)Top("MODS",72,Show,L("模组管理","Manage mods"));
            Top("⚙",44,Settings,L("触控设置","Touch settings"));
            if(Context.IsWorldReady||AtTitle)Top(L("快捷键","Keys"),72,OpenKeys,L("游戏快捷键","Shortcuts"));
            if(activeMap!=null)Top(L("返回","Back"),62,()=>Navigate(5),L("退出地图","Close map"));
            if(boxes.Count>0)Top(L("键盘","Type"),60,()=>Edit(null),L("输入文字","Type text"));
            if(menu)Top(menuPad?L("收起","Hide"):L("手柄","Pad"),60,()=>{
                menuPad=!menuPad;Attach();SaveControls();
            },menuPad?L("收起手柄","Hide pad"):L("显示手柄","Show pad"));
            if((menu&&menuPad)||(!menu&&Context.IsWorldReady&&padOn))BuildPad(l,t,r,b,menu);
            layout=signature;
            trace($"Touch layout: title={AtTitle}, menu={Screen?.GetType().Name??"none"}, fields={boxes.Count}, pad={(menu?menuPad:Context.IsWorldReady&&padOn)}, fishing={fishing}, intro={InIntro}");
        }
        foreach(var v in dock)win.BringSubviewToFront(v);
        if(skipButton!=null)win.BringSubviewToFront(skipButton);
        try{SyncLegacy();}catch(Exception ex){Report(ex);}
        if(firstAttach && dock.Count>0){
            firstAttach=false;
            var rect=dock[0].Frame;
            var target=win.HitTest(new CGPoint(rect.GetMidX(),rect.GetMidY()),null);
            trace($"UIKit target={target?.GetType().Name}, nativePad={original!=null}");
        }
    }
    void AddDock(UIView v)
    {
        dock.Add(v);
        game!.AddSubview(v);
    }
    void RefreshMenu()
    {
        var menu=Screen;
        if(ReferenceEquals(lastMenu,menu))return;
        lastMenu=menu;
        ReleasePad();
        boxes.Clear();
        if(menu==null)return;
        foreach(var f in menu.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)){
            if(!typeof(TextBox).IsAssignableFrom(f.FieldType)||f.GetValue(menu) is not TextBox box)continue;
            string name=f.Name switch{
                "nameBox"=>L("姓名","Name"),
                "farmnameBox"=>L("农场名","Farm"),
                "favThingBox"=>L("喜爱物品","Favorite"),
                _=>L("输入框 ","Field ")+(boxes.Count+1)
            };
            boxes.Add((box,name));
        }
        layout="";
    }

    void Settings()
    {
        if(game==null||controls!=null)return;
        ReleasePad();
        controls=new UIView(game.Bounds){BackgroundColor=UIColor.FromWhiteAlpha(0,0.54f)};
        var width=Math.Min(500,(double)game.Bounds.Width-110);
        bool scaleReady=Context.IsWorldReady&&Game1.gameMode==3;
        double height=Math.Min(scaleReady?292:244,(double)game.Bounds.Height-16);
        var card=new UIView(new CGRect(((double)game.Bounds.Width-width)/2,((double)game.Bounds.Height-height)/2,width,height)){
            BackgroundColor=UIColor.FromRGB(246,248,241)};
        card.Layer.CornerRadius=20;
        card.AddSubview(Label(L("触控设置","Touch controls"),new CGRect(18,10,width-124,44),true));
        card.AddSubview(Button(L("完成","Done"),new CGRect(width-98,10,82,44),CloseSettings,true));
        card.AddSubview(Label(L("农场虚拟手柄","In-game pad"),new CGRect(18,64,width-150,44),true));
        card.AddSubview(Button(padOn?L("已开启","On"):L("已关闭","Off"),new CGRect(width-118,64,102,44),
            ()=>{padOn=!padOn;RedrawSettings();},padOn));
        card.AddSubview(Label(L("按键大小","Button size"),new CGRect(18,118,100,44),true));
        string[] labels=zh?new[]{"小","中","大"}:new[]{"S","M","L"};
        double tw=(width-138)/3;
        for(int i=0;i<3;i++){
            int index=i;
            card.AddSubview(Button(labels[i],new CGRect(120+tw*i,118,tw-5,44),()=>{padSize=index;RedrawSettings();},i==padSize));
        }
        if(scaleReady){
            card.AddSubview(Label(L("界面大小","Game UI"),new CGRect(18,172,100,44),true));
            foreach(var (scale,i) in new[]{(100,0),(115,1),(125,2)}){
                card.AddSubview(Button($"{scale}%",new CGRect(120+tw*i,172,tw-5,44),()=>{
                    Game1.options.desiredUIScale=scale/100f;
                    RedrawSettings();
                },Math.Abs(Game1.options.desiredUIScale-scale/100f)<0.001f));
            }
        }
        double row=scaleReady?228:176;
        card.AddSubview(Button(L("快捷键","Hotkeys"),new CGRect(16,row,(width-40)/2,46),OpenKeys));
        card.AddSubview(Button(L("原版控件","Legacy settings"),new CGRect(width/2+4,row,(width-40)/2,46),()=>{
            CloseSettings();
            originalType?.GetProperty("IsSettingsOpen")?.SetValue(original,true);
        }));
        controls.AddSubview(card);
        game.AddSubview(controls);
        trace("Touch settings opened");
    }
    void RedrawSettings(){CloseSettings();Settings();}
    void CloseSettings(){
        controls?.RemoveFromSuperview();controls=null;
        layout="";Attach();SaveControls();
    }

    TextBox? target;
    bool editing;
    long cooldown;
    CGRect? editFrame;
    void Edit(TextBox? selected)
    {
        if(game==null||panel!=null||controls!=null||editor!=null)return;
        RefreshMenu();
        var current=selected??Game1.keyboardDispatcher?.Subscriber as TextBox??boxes.FirstOrDefault().Box;
        if(current==null)return;
        ReleasePad();
        target=current;
        target.Selected=false;
        // Keep the game visible. One native field occupies the selected game
        // field, with no title strip, duplicated form or second row of controls.
        var shield=new UIControl(game.Bounds){BackgroundColor=UIColor.Clear};
        shield.TouchDown+=(_,_)=>Guard(()=>FinishEdit(true,false));
        editor=shield;
        input=new UITextField{
            SecureTextEntry=current.PasswordBox,Text=current.Text,BorderStyle=UITextBorderStyle.None,
            BackgroundColor=UIColor.FromRGB(255,240,194),TextColor=UIColor.FromRGB(63,36,22),
            TintColor=UIColor.FromRGB(132,66,19),Font=UIFont.BoldSystemFontOfSize(16),
            TextAlignment=UITextAlignment.Center,AccessibilityLabel=boxes.FirstOrDefault(p=>p.Box==current).Label,
            AutocapitalizationType=UITextAutocapitalizationType.None,
            AutocorrectionType=UITextAutocorrectionType.No,ReturnKeyType=UIReturnKeyType.Done};
        input.Layer.CornerRadius=5;
        input.Layer.BorderColor=UIColor.FromRGB(104,56,24).CGColor;
        input.Layer.BorderWidth=2;
        input.EditingDidEndOnExit+=(_,_)=>Guard(()=>FinishEdit(true));
        input.EditingDidEnd+=(_,_)=>{if(!editing)Guard(()=>FinishEdit(true,false));};
        shield.AddSubview(input);
        game.AddSubview(shield);
        try{
            PositionEditor();
            bool focus=input.BecomeFirstResponder();
            trace($"Inline keyboard focus={focus}, fields={boxes.Count}");
            if(!focus)FinishEdit(false);
        }catch{FinishEdit(false);throw;}
    }
    void PositionEditor()
    {
        if(editor==null||input==null||game==null||target==null)return;
        var native=ToPoints(new Rectangle(target.X,target.Y,target.Width,target.Height));
        var safe=game.SafeAreaInsets;
        double bottom=(double)(game.Bounds.Height-safe.Bottom);
        if(UIDevice.CurrentDevice.CheckSystemVersion(15,0)){
            var keyboard=editor.KeyboardLayoutGuide.LayoutFrame;
            if(keyboard.Height>0 && keyboard.Y>0)bottom=Math.Min(bottom,(double)keyboard.Y);
        }
        var rect=FieldLayout.Fit((double)native.GetMidX(),(double)native.GetMidY(),
            (double)native.Width,(double)native.Height,(double)safe.Left+6,
            (double)safe.Top+3,(double)(game.Bounds.Width-safe.Right)-6,bottom-5);
        var field=new CGRect(rect.X,rect.Y,rect.W,rect.H);
        if(editFrame!=field){
            input.Frame=field;
            editFrame=field;
        }
    }
    void FinishEdit(bool apply,bool submit=true)
    {
        if(editor==null||editing)return;
        editing=true;
        try{
            var box=target;
            // Resign first to let the IME commit the candidate before reading.
            input?.ResignFirstResponder();
            var text=input?.Text??"";
            editor.RemoveFromSuperview();
            editor=null;target=null;input=null;editFrame=null;
            cooldown=Environment.TickCount64+250;
            if(box!=null){
                if(apply&&ReferenceEquals(lastMenu,Screen)){
                    box.Text=text;
                    if(submit&&boxes.Count<2){
                        box.Selected=true;
                        try{box.RecieveCommandInput('\r');}finally{box.Selected=false;}
                    }
                }
                box.Selected=false;
            }
            trace(apply?"Keyboard done":"Keyboard cancelled");
        }finally{editing=false;}
    }
    UILabel? hint;
    long hintUntil;
    void Hint(string text)
    {
        if(game==null)return;
        hint?.RemoveFromSuperview();
        double width=Math.Min(350,(double)game.Bounds.Width-60);
        hint=Label(text,new CGRect(((double)game.Bounds.Width-width)/2,66,width,42),true,UIColor.White);
        hint.BackgroundColor=UIColor.FromRGBA(32,29,28,207);
        hint.TextAlignment=UITextAlignment.Center;
        hint.UserInteractionEnabled=false;
        game.AddSubview(hint);
        hintUntil=Environment.TickCount64+1700;
    }
    internal void AfterTick()
    {
        try{
            EndFishingTick();
            if(game==null)return;
            if(delivered)ReleaseShortcut();
            if(UIApplication.SharedApplication.ApplicationState!=UIApplicationState.Active){
                ReleaseShortcut();HideToolbar();ReleasePad();HideSkip();return;
            }
            UpdateLegacy();
            try{UpdateSkip();}catch(Exception ex){HideSkip();Report(ex);}
            if(legacy)return;
            UpdateToolbar();
            if(hint!=null&&Environment.TickCount64>hintUntil){hint.RemoveFromSuperview();hint=null;}
            if(editor!=null){
                if(!ReferenceEquals(Screen,lastMenu))FinishEdit(false);
                else PositionEditor();
                return;
            }
            if(panel!=null||controls!=null)return;
            if(!ReferenceEquals(Screen,lastMenu)||activeMap!=CurrentMap)Attach();
            RepeatColor();
            TrackFocus();
            if(Game1.keyboardDispatcher?.Subscriber is TextBox box && box.Selected && Screen!=null
                && Environment.TickCount64>cooldown)Edit(box);
        }catch(Exception ex){Report(ex);}
    }

    void ReleasePad()
    {
        StopColor();
        ClearSelection();
        buttons.Clear();
        stick=Vector2.Zero;
        if(knob!=null)knob.Center=center;
    }
    IClickableMenu? focusPage;
    ClickableComponent? focused;
    UIView? outline;
    CGRect? frame;
    long nextFocus;
    static IClickableMenu? Page(IClickableMenu? root)
    {
        if(root==null)return null;
        var page=root.GetChildMenu()??(root as GameMenu)?.GetCurrentPage()??root;
        for(int i=0;i<6&&page.GetChildMenu() is { } child&&child!=page;i++)page=child;
        return page;
    }
    CGRect ToPoints(Rectangle bounds)
    {
        var display=Game1.graphics.GraphicsDevice.PresentationParameters;
        double scale=Game1.options.uiScale;
        double sx=(double)game!.Bounds.Width*scale/Math.Max(1,display.BackBufferWidth);
        double sy=(double)game.Bounds.Height*scale/Math.Max(1,display.BackBufferHeight);
        return new CGRect(bounds.X*sx,bounds.Y*sy,bounds.Width*sx,bounds.Height*sy);
    }
    void ClearSelection()
    {
        RemoveMapTip();
        selection?.RemoveFromSuperview();
        selection=null;outline=null;frame=null;
        focusPage=null;focused=null;nextFocus=0;
    }
    static bool Selectable(ClickableComponent? item)=>item!=null&&item.visible&&
        item.bounds.Width>0&&item.bounds.Height>0&&item.bounds.Right>0&&item.bounds.Bottom>0;
    ClickableComponent? Resolve(IClickableMenu page)
    {
        var chosen=page.getCurrentlySnappedComponent();
        if(Selectable(chosen))return chosen;
        if(page.allClickableComponents==null||page.allClickableComponents.Count==0)page.populateClickableComponentList();
        page.snapToDefaultClickableComponent();
        chosen=page.getCurrentlySnappedComponent();
        if(Selectable(chosen))return chosen;
        chosen=page.allClickableComponents?.FirstOrDefault(c=>Selectable(c)&&c.myID>=0);
        if(chosen!=null)page.currentlySnappedComponent=chosen;
        return chosen;
    }
    void TrackFocus()
    {
        if(game==null||(!menuPad&&CurrentMap==null)||panel!=null||controls!=null||editor!=null)return;
        var page=Page(Screen);
        if(page==null||page is SaveGameMenu or BobberBar||page is DialogueBox { isQuestion:false }){
            if(selection!=null)ClearSelection();
            return;
        }
        if(page!=focusPage){
            ClearSelection();
            focusPage=page;
        }
        var chosen=page.getCurrentlySnappedComponent();
        if(!Selectable(chosen)){
            if(selection!=null)selection.Hidden=true;
            if(Environment.TickCount64<nextFocus)return;
            nextFocus=Environment.TickCount64+300;
            chosen=Resolve(page);
        }
        if(chosen==null)return;
        if(!ReferenceEquals(focused,chosen)){
            focused=chosen;
            trace($"Focus {page.GetType().Name} #{chosen.myID}");
        }
        var rect=ToPoints(chosen.bounds);
        if(rect.GetMaxX()<=0||rect.GetMaxY()<=0||rect.X>=game.Bounds.Width||rect.Y>=game.Bounds.Height){
            if(selection!=null)selection.Hidden=true;
            return;
        }
        if(page is MapPage map)ShowMapTip(map,chosen,rect);
        if(selection==null){
            // Dark outer stroke remains legible on the parchment menus. The
            // inner gold border and translucent fill track the real hit area.
            selection=new UIView{UserInteractionEnabled=false,BackgroundColor=UIColor.Clear};
            selection.Layer.CornerRadius=9;
            selection.Layer.BorderWidth=2;
            selection.Layer.BorderColor=UIColor.FromRGB(56,28,11).CGColor;
            outline=new UIView{UserInteractionEnabled=false,BackgroundColor=UIColor.FromRGBA(255,225,87,42)};
            outline.Layer.CornerRadius=7;
            outline.Layer.BorderWidth=3;
            outline.Layer.BorderColor=UIColor.FromRGB(255,223,76).CGColor;
            selection.AddSubview(outline);
            game.AddSubview(selection);
        }
        selection.Hidden=false;
        if(frame==rect)return;
        frame=rect;
        selection.Frame=new CGRect(rect.X-5,rect.Y-5,rect.Width+10,rect.Height+10);
        outline!.Frame=new CGRect(2,2,rect.Width+6,rect.Height+6);
    }
    Vector2 stick;
    UIView? knob;
    CGPoint center;
    void BuildPad(double l,double t,double r,double b,bool menu)
    {
        var edge=new[]{44d,50d,56d}[padSize];
        double gap=edge+3;
        double y=b-1.5*gap;
        double x=l+gap*1.5;
        var dark=UIColor.FromRGBA(26,53,52,206);
        UIButton Key(string label,double cx,double cy)
        {
            var key=new UIButton(UIButtonType.System){Frame=new CGRect(cx-edge/2,cy-edge/2,edge,edge),
                BackgroundColor=dark,MultipleTouchEnabled=true,ExclusiveTouch=false};
            key.SetTitle(label,UIControlState.Normal);
            key.SetTitleColor(UIColor.White,UIControlState.Normal);
            key.TitleLabel!.Font=UIFont.BoldSystemFontOfSize(18);
            key.Layer.CornerRadius=(NFloat)(edge/2);
            AddDock(key);
            return key;
        }
        void Bind(UIButton key,SButton code)
        {
            key.TouchDown+=(_,_)=>{
                buttons.Down(code);key.BackgroundColor=green;
            };
            void Stop(object? sender,EventArgs e){buttons.Up(code);key.BackgroundColor=dark;}
            void Cancel(object? sender,EventArgs e){buttons.Cancel(code);key.BackgroundColor=dark;}
            key.TouchUpInside+=Stop;key.TouchUpOutside+=Stop;key.TouchCancel+=Cancel;
            if(Screen is not BobberBar){
                key.TouchDragExit+=Cancel;
                key.TouchDragEnter+=(_,_)=>{buttons.Down(code);key.BackgroundColor=green;};
            }
        }
        if(menu){
            void Nav(string text,double cx,double cy,int direction)
            {
                var button=Key(text,cx,cy);
                bool adjusting=false;
                if(direction is 1 or 3){
                    button.TouchDown+=(_,_)=>Guard(()=>adjusting=BeginColor(direction));
                    void Cancel(object? o,EventArgs e){if(adjusting)StopColor();}
                    button.TouchCancel+=Cancel;
                    button.TouchDragExit+=Cancel;
                    button.TouchUpOutside+=Cancel;
                }
                button.TouchUpInside+=(_,_)=>Guard(()=>{
                    if(adjusting){StopColor();adjusting=false;return;}
                    Navigate(direction);
                });
            }
            Nav("▲",x,y-gap,0);Nav("▶",x+gap,y,1);Nav("▼",x,y+gap,2);Nav("◀",x-gap,y,3);
            Nav("A",r-1.6*gap,y+gap,4);Nav("B",r-0.6*gap,y,5);
            if(Screen is GameMenu){
                Nav("L",x-gap,y-1.6*gap,6);Nav("R",r-0.6*gap,y-1.6*gap,7);
            }
            return;
        }
        double radius=gap*1.34;
        // Route every touch beginning in the bottom-left guard area to the
        // stick, including short taps and drags that cross the visible rim.
        double zoneTop=Math.Max(t+46,y-radius-30);
        double zoneRight=Math.Max(x+radius,Math.Min(x+radius+30,(double)game!.Bounds.Width/3));
        var zone=new UIView(new CGRect(0,zoneTop,zoneRight,(double)game.Bounds.Height-zoneTop)){
            BackgroundColor=UIColor.Clear,MultipleTouchEnabled=false,ExclusiveTouch=false};
        var baseView=new UIView(new CGRect(x-radius,y-radius-zoneTop,radius*2,radius*2)){
            BackgroundColor=UIColor.FromRGBA(30,55,48,116),UserInteractionEnabled=false};
        zone.AddSubview(baseView);
        baseView.Layer.CornerRadius=(NFloat)radius;
        center=new CGPoint(radius,radius);
        knob=new UIView(new CGRect(0,0,edge,edge)){BackgroundColor=UIColor.FromRGBA(247,250,233,218),UserInteractionEnabled=false,Center=center};
        knob.Layer.CornerRadius=(NFloat)(edge/2);
        baseView.AddSubview(knob);
        zone.AddGestureRecognizer(new UILongPressGestureRecognizer(pan=>{
            if(pan.State is UIGestureRecognizerState.Began or UIGestureRecognizerState.Changed){
                var pt=pan.LocationInView(baseView);
                stick=new Vector2((float)(((double)pt.X-radius)/gap),(float)(((double)pt.Y-radius)/gap));
                if(stick.LengthSquared()>1)stick.Normalize();
            }else stick=Vector2.Zero;
            if(knob!=null)knob.Center=new CGPoint(radius+stick.X*gap,radius+stick.Y*gap);
        }){MinimumPressDuration=0,AllowableMovement=10000,NumberOfTouchesRequired=1});
        AddDock(zone);
        double rx=r-gap*1.5;
        Bind(Key("A",rx,y+gap),SButton.X);
        Bind(Key("B",rx+gap,y),SButton.Escape);
        Bind(Key("X",rx-gap,y),SButton.C);
        Bind(Key("Y",rx,y-gap),SButton.E);
        if(Screen is BobberBar)return;
        Key("L",x-gap,y-1.6*gap).TouchDown+=(_,_)=>Guard(()=>RequestTool(null,-1));
        Key("R",rx+gap,y-1.6*gap).TouchDown+=(_,_)=>Guard(()=>RequestTool(null,1));
    }
    ClickableComponent? colorRow;
    int colorStep;
    long colorStart,nextColor;
    static SliderBar? Bar(CharacterCustomization menu,ClickableComponent row)
    {
        int index=row.myID-CharacterCustomization.region_colorPicker1;
        if(index<0||index>=9)return null;
        var picker=(index/3) switch{
            0=>menu.eyeColorPicker,1=>menu.hairColorPicker,_=>menu.pantsColorPicker};
        return (index%3) switch{0=>picker?.hueBar,1=>picker?.saturationBar,_=>picker?.valueBar};
    }
    static void ChangeColor(CharacterCustomization menu,ClickableComponent row,SliderBar bar,int value)
    {
        menu.currentlySnappedComponent=row;
        int delta=value-bar.value;
        if(delta==0)return;
        // The game's handler queues the corresponding eye, hair or pants
        // recolor. Finish the remaining drag distance before its next update.
        menu.gamePadButtonHeld(delta>0?Microsoft.Xna.Framework.Input.Buttons.DPadRight:
            Microsoft.Xna.Framework.Input.Buttons.DPadLeft);
        if(value!=bar.value)bar.changeValueBy(value-bar.value);
    }
    bool BeginColor(int direction)
    {
        if(Screen is not CharacterCustomization menu||menu.getCurrentlySnappedComponent() is not { } row||
           Bar(menu,row) is not { } bar)return false;
        colorStep=direction==1?1:-1;
        colorRow=row;
        colorStart=Environment.TickCount64;
        nextColor=colorStart+320;
        ChangeColor(menu,row,bar,ColorInput.Step(bar.value,colorStep,0));
        return true;
    }
    void RepeatColor()
    {
        if(colorRow==null)return;
        if(Screen is not CharacterCustomization menu||menu.getCurrentlySnappedComponent()!=colorRow||
           Bar(menu,colorRow) is not { } bar){StopColor();return;}
        long now=Environment.TickCount64;
        if(now<nextColor)return;
        nextColor=now+55;
        ChangeColor(menu,colorRow,bar,ColorInput.Step(bar.value,colorStep,now-colorStart));
    }
    void StopColor()
    {
        if(colorRow!=null&&Screen is CharacterCustomization menu&&Bar(menu,colorRow) is { } bar)
            trace($"Color pad #{colorRow.myID} = {bar.value}");
        colorRow=null;
    }
    void AddColorTracks(CharacterCustomization menu)
    {
        int count=0;
        foreach(var row in menu.colorPickerCCs){
            if(!Selectable(row)||Bar(menu,row)==null)continue;
            var track=new UIView(ToPoints(row.bounds)){BackgroundColor=UIColor.Clear};
            var gesture=new UILongPressGestureRecognizer(g=>Guard(()=>{
                if(!ReferenceEquals(Screen,menu)||Bar(menu,row) is not { } bar)return;
                if(g.State is not (UIGestureRecognizerState.Began or UIGestureRecognizerState.Changed or UIGestureRecognizerState.Ended))return;
                StopColor();
                var location=g.LocationInView(track);
                ChangeColor(menu,row,bar,ColorInput.DragValue((double)location.X,(double)track.Bounds.Width));
                if(g.State==UIGestureRecognizerState.Ended)trace($"Color drag #{row.myID} = {bar.value}");
            })){MinimumPressDuration=0,AllowableMovement=10000};
            track.AddGestureRecognizer(gesture);
            AddDock(track);
            count++;
        }
        trace($"Color tracks ready: {count}");
    }
    void Navigate(int direction)
    {
        var menu=Screen;
        if(menu==null||panel!=null||editor!=null||controls!=null)return;
        if(direction==5){
            ClearSelection();
            var active=Game1.activeClickableMenu;
            if(active is TitleMenu)
                active.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.B);
            else active.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Escape);
            return;
        }
        if(direction is 6 or 7 && menu is GameMenu tabs){
            tabs.receiveGamePadButton(direction==6?Microsoft.Xna.Framework.Input.Buttons.LeftTrigger:
                Microsoft.Xna.Framework.Input.Buttons.RightTrigger);
            ClearSelection();TrackFocus();return;
        }
        if(menu is DialogueBox { isQuestion:false } dialogue){
            if(direction==4)dialogue.receiveLeftClick(dialogue.xPositionOnScreen+dialogue.width/2,
                dialogue.yPositionOnScreen+dialogue.height/2);
            return;
        }
        var page=Page(menu);
        if(page==null||page is SaveGameMenu)return;
        var chosen=Resolve(page);
        if(page is DialogueBox {isQuestion:true} question){
            HandleQuestion(question,chosen,direction);
            return;
        }
        if(page is MapPage map){
            NavigateMap(map,chosen,direction);
            return;
        }
        if(page is CharacterCustomization character&&chosen!=null&&Bar(character,chosen)!=null&&direction==4)
            return; // Selecting a color row must not jump its value to the center.
        if(page is OptionsPage options && chosen!=null && UseOption(options,chosen,direction)){
            TrackFocus();
            return;
        }
        if(direction<4){
            page.applyMovementKey(direction);
            TrackFocus();
            return;
        }
        if(chosen==null){Hint(L("请直接轻点此菜单","Tap this menu directly"));return;}
        var pt=chosen.bounds.Center;
        if(page==menu||menu is GameMenu gm && page==gm.GetCurrentPage())
            menu.receiveLeftClick(pt.X,pt.Y);
        else page.receiveLeftClick(pt.X,pt.Y);
        TrackFocus();
    }
    static bool UseOption(OptionsPage page,ClickableComponent slot,int direction)
    {
        int row=page.optionSlots.IndexOf(slot),index=page.currentItemIndex+row;
        if(row<0||index<0||index>=page.options.Count)return false;
        var item=page.options[index];
        if(item.greyedOut)return direction==4;
        if(direction is 1 or 3 && item is OptionsSlider or OptionsPlusMinus or OptionsDropDown){
            // SDViOS forces controller mode off every tick. Use the game's own
            // option control just for this keystroke, then restore both flags.
            var opts=Game1.options;
            bool gamepad=opts.gamepadControls,snap=opts.snappyMenus;
            try{
                opts.gamepadControls=true;
                opts.snappyMenus=true;
                item.receiveKeyPress(direction==1?Microsoft.Xna.Framework.Input.Keys.D:Microsoft.Xna.Framework.Input.Keys.A);
            }finally{
                opts.gamepadControls=gamepad;
                opts.snappyMenus=snap;
            }
            return true;
        }
        if(direction!=4)return false;
        // The row's center is often on the label, outside the checkbox.
        if(item is OptionsSlider or OptionsPlusMinus)return true;
        var point=item.bounds.Center+slot.bounds.Location;
        if(!slot.bounds.Contains(point))return false;
        page.receiveLeftClick(point.X,point.Y);
        if(!page.IsDropdownActive())page.releaseLeftClick(point.X,point.Y);
        return true;
    }
    void HandleQuestion(DialogueBox question,ClickableComponent? chosen,int direction)
    {
        if(question.transitioning||question.questionFinishPauseTimer>0||
           question.responses==null||question.responseCC==null)return;
        int count=Math.Min(question.responses.Length,question.responseCC.Count);
        if(count==0)return;
        int index=chosen==null?-1:question.responseCC.IndexOf(chosen);
        if(direction<4){
            index=DialogueChoice.Move(index,count,direction);
            question.currentlySnappedComponent=question.responseCC[index];
            question.selectedResponse=index;
            TrackFocus();
            return;
        }
        if(!DialogueChoice.CanConfirm(index,count,chosen?.myID??-1))return;
        // A touch doesn't hover over the answer before confirming it. Synchronize
        // the actual response and the snapped item immediately before the click.
        question.selectedResponse=index;
        var center=question.responseCC[index].bounds.Center;
        question.receiveLeftClick(center.X,center.Y);
        trace($"Question A: choice={index}, accepted={question.transitioning||Screen!=question}");
    }

    // BobberBar.update reads the previous mouse button directly; its menu
    // receiveLeftClick is empty. Limit this pulse to the active fishing tick.
    Microsoft.Xna.Framework.Input.MouseState? beforeReel;
    Microsoft.Xna.Framework.Input.MouseState reelPress;
    bool wasReeling;
    int reelReports;
    void FishingTick(IInputHelper inputHelper)
    {
        if(!buttons.Active)return;
        bool reel=false;
        buttons.Tick(key=>{
            if(key is SButton.X or SButton.C)reel=true;
            else inputHelper.Press(key);
        });
        if(!reel)return;
        var mouse=Game1.oldMouseState;
        if(mouse.LeftButton==Microsoft.Xna.Framework.Input.ButtonState.Pressed)return;
        beforeReel=mouse;
        reelPress=new Microsoft.Xna.Framework.Input.MouseState(mouse.X,mouse.Y,mouse.ScrollWheelValue,
            Microsoft.Xna.Framework.Input.ButtonState.Pressed,mouse.MiddleButton,mouse.RightButton,
            mouse.XButton1,mouse.XButton2);
        Game1.oldMouseState=reelPress;
    }
    void EndFishingTick()
    {
        if(beforeReel is { } old){
            if(Game1.oldMouseState.Equals(reelPress))Game1.oldMouseState=old;
            beforeReel=null;
        }
        if(Screen is BobberBar fishing){
            if(fishing.buttonPressed!=wasReeling&&reelReports++<12)
                trace($"Fishing: pressed={fishing.buttonPressed}");
            wasReeling=fishing.buttonPressed;
        }else{wasReeling=false;reelReports=0;}
    }
    internal void Input(IInputHelper inputHelper)
    {
        if(activeChord!=null)Guard(()=>DispatchShortcut(inputHelper));
        if(legacy)return;
        if(game==null||panel!=null||editor!=null||controls!=null||!Context.IsWorldReady||!padOn)return;
        try{
            if(UIApplication.SharedApplication.ApplicationState!=UIApplicationState.Active){
                ReleasePad();return;
            }
            if(!ReferenceEquals(Screen,lastMenu)){ReleasePad();return;}
            if(Screen is BobberBar){FishingTick(inputHelper);return;}
            if(Screen!=null)return;
            if(stick.Y<-.32f)inputHelper.Press(SButton.W);
            if(stick.X>.32f)inputHelper.Press(SButton.D);
            if(stick.Y>.32f)inputHelper.Press(SButton.S);
            if(stick.X<-.32f)inputHelper.Press(SButton.A);
            if(buttons.Active)buttons.Tick(inputHelper.Press);
        }catch(Exception ex){Report(ex);}
    }
}
