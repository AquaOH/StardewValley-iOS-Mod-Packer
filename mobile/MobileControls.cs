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
    bool padOn=true,menuPad,expanded;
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
            if(int.TryParse(fields.ElementAtOrDefault(1),out var size))padSize=Math.Clamp(size,0,2);
        }
    }
    void SaveControls()=>File.WriteAllLines(SettingsFile,new[]{padOn?"on":"off",padSize.ToString()});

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
        if(panel!=null||controls!=null||editor!=null){
            var layer=editor??controls??panel!;
            if(layer.Superview!=win)win.AddSubview(layer);
            win.BringSubviewToFront(layer);
            return;
        }
        RefreshMenu();
        var menu=Screen!=null;
        var inset=win.SafeAreaInsets;
        double l=(double)inset.Left+8,t=(double)inset.Top+6,
            r=(double)(win.Bounds.Width-inset.Right)-8,b=(double)(win.Bounds.Height-inset.Bottom)-8;
        var signature=$"{l}/{t}/{r}/{b}/{AtTitle}/{menu}/{Context.IsWorldReady}/{InIntro}/{expanded}/{padOn}/{menuPad}/{padSize}/{boxes.Count}/{zh}";
        if(signature!=layout){
            ReleasePad();
            foreach(var item in dock)item.RemoveFromSuperview();
            dock.Clear();
            double x=l;
            void Top(string label,double width,Action action,bool strong=false){
                var button=Button(label,new CGRect(x,t,width,44),action,strong);
                button.Layer.CornerRadius=13;
                button.Alpha=0.94f;
                AddDock(button);
                x+=width+6;
            }
            if(AtTitle)Top(L("模组 MODS","MODS"),zh?106:86,Show,true);
            Top(L("触控","Touch"),68,Settings);
            if(InIntro)Top(L("跳过开场","Skip intro"),106,()=>{
                if(InIntro)Game1.currentMinigame.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Escape);
            });
            if(menu||expanded)Top(L("键盘","Type"),64,()=>Edit(null));
            if(menu)Top(menuPad?L("收起手柄","Hide pad"):L("手柄","Pad"),menuPad?92:64,()=>{
                menuPad=!menuPad;Attach();
            });
            if(!menu&&Context.IsWorldReady)Top(expanded?"−":"+",44,()=>{expanded=!expanded;Attach();});
            if((menu&&menuPad)||(!menu&&Context.IsWorldReady&&padOn))BuildPad(l,t,r,b,menu);
            layout=signature;
            trace($"Touch layout: title={AtTitle}, menu={Screen?.GetType().Name??"none"}, fields={boxes.Count}, pad={(menu?menuPad:Context.IsWorldReady&&padOn)}, intro={InIntro}");
        }
        foreach(var v in dock)win.BringSubviewToFront(v);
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
        card.AddSubview(Button(L("快捷键","Hotkeys"),new CGRect(16,row,(width-40)/2,46),()=>{
            CloseSettings();
            if(original==null)return;
            var p=originalType?.GetProperty("IsHotkeyDrawerOpen");
            p?.SetValue(original,!(bool)(p.GetValue(original)??false));
        }));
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
    void Edit(TextBox? selected)
    {
        if(game==null||panel!=null||controls!=null||editor!=null)return;
        RefreshMenu();
        var current=selected??Game1.keyboardDispatcher?.Subscriber as TextBox??boxes.FirstOrDefault().Box;
        if(current==null){
            Hint(L("请先点选游戏里的输入框","Select a game text field first"));
            return;
        }
        ReleasePad();
        var win=game;
        double left=(double)win.SafeAreaInsets.Left+10,top=(double)win.SafeAreaInsets.Top+7;
        double width=(double)win.Bounds.Width-left-(double)win.SafeAreaInsets.Right-10;
        target=current;
        target.Selected=false;
        editor=new UIView(win.Bounds){BackgroundColor=UIColor.FromWhiteAlpha(0,0.6f)};
        var bar=new UIView(new CGRect(left,top,width,boxes.Count>1?116:66)){BackgroundColor=UIColor.FromRGB(246,248,241)};
        bar.Layer.CornerRadius=14;
        editor.AddSubview(bar);
        input=new UITextField(new CGRect(9,10,width-177,46)){
            Text=current.Text,SecureTextEntry=current.PasswordBox,BorderStyle=UITextBorderStyle.RoundedRect,
            ClearButtonMode=UITextFieldViewMode.WhileEditing,
            AutocorrectionType=UITextAutocorrectionType.No,ReturnKeyType=UIReturnKeyType.Done};
        input.EditingDidEndOnExit+=(_,_)=>Guard(()=>FinishEdit(true));
        bar.AddSubview(input);
        bar.AddSubview(Button(L("取消","Cancel"),new CGRect(width-160,10,73,46),()=>FinishEdit(false)));
        bar.AddSubview(Button(L("完成","Done"),new CGRect(width-80,10,71,46),()=>FinishEdit(true),true));
        if(boxes.Count>1){
            double cw=(width-14)/boxes.Count;
            for(int i=0;i<boxes.Count;i++){
                var field=boxes[i];
                bar.AddSubview(Button(field.Label,new CGRect(9+i*cw,62,cw-5,44),()=>{
                    FinishEdit(false);Edit(field.Box);
                },field.Box==current));
            }
        }
        win.AddSubview(editor);
        bool focus=input.BecomeFirstResponder();
        trace($"Keyboard open: focus={focus}, fields={boxes.Count}");
    }
    void FinishEdit(bool apply)
    {
        if(editor==null||editing)return;
        editing=true;
        try{
            var box=target;
            var text=input?.Text??"";
            input?.ResignFirstResponder();
            editor.RemoveFromSuperview();
            editor=null;target=null;input=null;
            cooldown=Environment.TickCount64+500;
            if(box!=null){
                if(apply&&ReferenceEquals(lastMenu,Screen)){
                    box.Text=text;
                    if(boxes.Count<2){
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
        hint.BackgroundColor=green;
        hint.TextAlignment=UITextAlignment.Center;
        hint.UserInteractionEnabled=false;
        game.AddSubview(hint);
        hintUntil=Environment.TickCount64+1700;
    }
    internal void AfterTick()
    {
        try{
            if(game==null)return;
            if(UIApplication.SharedApplication.ApplicationState!=UIApplicationState.Active){
                ReleasePad();return;
            }
            if(hint!=null&&Environment.TickCount64>hintUntil){hint.RemoveFromSuperview();hint=null;}
            if(panel!=null||controls!=null||editor!=null)return;
            if(!ReferenceEquals(Screen,lastMenu))Attach();
            if(Game1.keyboardDispatcher?.Subscriber is TextBox box && box.Selected && Screen!=null
                && Environment.TickCount64>cooldown)Edit(box);
        }catch(Exception ex){Report(ex);}
    }

    void ReleasePad()
    {
        ClearSelection();
        buttons.Clear();
        stick=Vector2.Zero;
        if(knob!=null)knob.Center=center;
    }
    void ClearSelection()
    {
        selection?.RemoveFromSuperview();
        selection=null;
    }
    void Highlight(Rectangle bounds)
    {
        ClearSelection();
        if(game==null||bounds.Width<=0||bounds.Height<=0)return;
        var display=Game1.graphics.GraphicsDevice.PresentationParameters;
        var scale=(double)Game1.options.uiScale;
        double sx=(double)game.Bounds.Width*scale/Math.Max(1,display.BackBufferWidth);
        double sy=(double)game.Bounds.Height*scale/Math.Max(1,display.BackBufferHeight);
        selection=new UIView(new CGRect(bounds.X*sx-3,bounds.Y*sy-3,bounds.Width*sx+6,bounds.Height*sy+6)){
            UserInteractionEnabled=false,BackgroundColor=UIColor.FromRGBA(255,209,65,45)};
        selection.Layer.CornerRadius=7;
        selection.Layer.BorderWidth=3;
        selection.Layer.BorderColor=UIColor.FromRGB(255,221,80).CGColor;
        game.AddSubview(selection);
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
            key.TouchUpInside+=Stop;key.TouchUpOutside+=Cancel;key.TouchCancel+=Cancel;key.TouchDragExit+=Cancel;
            key.TouchDragEnter+=(_,_)=>{buttons.Down(code);key.BackgroundColor=green;};
        }
        if(menu){
            void Nav(string text,double cx,double cy,int direction)
            {
                var button=Key(text,cx,cy);
                button.TouchUpInside+=(_,_)=>Guard(()=>Navigate(direction));
            }
            Nav("▲",x,y-gap,0);Nav("▶",x+gap,y,1);Nav("▼",x,y+gap,2);Nav("◀",x-gap,y,3);
            Nav("A",r-1.6*gap,y+gap,4);Nav("B",r-0.6*gap,y,5);
            return;
        }
        double radius=gap*1.34;
        var baseView=new UIView(new CGRect(x-radius,y-radius,radius*2,radius*2)){BackgroundColor=UIColor.FromRGBA(30,55,48,116)};
        baseView.Layer.CornerRadius=(NFloat)radius;
        center=new CGPoint(radius,radius);
        knob=new UIView(new CGRect(0,0,edge,edge)){BackgroundColor=UIColor.FromRGBA(247,250,233,218),UserInteractionEnabled=false,Center=center};
        knob.Layer.CornerRadius=(NFloat)(edge/2);
        baseView.AddSubview(knob);
        baseView.AddGestureRecognizer(new UIPanGestureRecognizer(pan=>{
            if(pan.State is UIGestureRecognizerState.Began or UIGestureRecognizerState.Changed){
                var pt=pan.LocationInView(baseView);
                stick=new Vector2((float)(((double)pt.X-radius)/gap),(float)(((double)pt.Y-radius)/gap));
                if(stick.LengthSquared()>1)stick.Normalize();
            }else stick=Vector2.Zero;
            if(knob!=null)knob.Center=new CGPoint(radius+stick.X*gap,radius+stick.Y*gap);
        }){MaximumNumberOfTouches=1});
        AddDock(baseView);
        double rx=r-gap*1.5;
        Bind(Key("A",rx,y+gap),SButton.X);
        Bind(Key("B",rx+gap,y),SButton.Escape);
        Bind(Key("X",rx-gap,y),SButton.C);
        Bind(Key("Y",rx,y-gap),SButton.E);
        void Tool(int step){
            var player=Game1.player;
            if(player!=null&&Screen==null&&!player.UsingTool&&!Game1.eventUp&&!Game1.freezeControls)
                player.CurrentToolIndex=PadInput<SButton>.Slot(player.CurrentToolIndex,step);
        }
        Key("L",x-gap,y-1.6*gap).TouchUpInside+=(_,_)=>Guard(()=>Tool(-1));
        Key("R",rx+gap,y-1.6*gap).TouchUpInside+=(_,_)=>Guard(()=>Tool(1));
    }
    void Navigate(int direction)
    {
        var menu=Screen;
        if(menu==null)return;
        trace($"Menu pad: {direction}");
        if(direction==5){
            ClearSelection();
            var active=Game1.activeClickableMenu;
            if(active is TitleMenu)
                active.receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons.B);
            else active.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Escape);
            return;
        }
        if(menu.getCurrentlySnappedComponent()==null){
            menu.populateClickableComponentList();
            menu.snapToDefaultClickableComponent();
        }
        if(direction<4)menu.applyMovementKey(direction);
        var chosen=menu.getCurrentlySnappedComponent();
        if(chosen==null){Hint(L("请直接轻点此菜单","Tap this menu directly"));return;}
        if(direction==4){
            ClearSelection();
            var pt=chosen.bounds.Center;
            menu.receiveLeftClick(pt.X,pt.Y);
        }else Highlight(chosen.bounds);
    }
    internal void Input(IInputHelper inputHelper)
    {
        if(game==null||panel!=null||editor!=null||controls!=null||Screen!=null||!Context.IsWorldReady||!padOn)return;
        try{
            if(UIApplication.SharedApplication.ApplicationState!=UIApplicationState.Active){
                ReleasePad();return;
            }
            if(stick.Y<-.32f)inputHelper.Press(SButton.W);
            if(stick.X>.32f)inputHelper.Press(SButton.D);
            if(stick.Y>.32f)inputHelper.Press(SButton.S);
            if(stick.X<-.32f)inputHelper.Press(SButton.A);
            if(buttons.Active)buttons.Tick(inputHelper.Press);
        }catch(Exception ex){Report(ex);}
    }
}
