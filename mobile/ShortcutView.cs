using CoreGraphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using System.Reflection;
using UIKit;

namespace XLGIOS;

internal sealed partial class ManagerView
{
    ShortcutCatalog? shortcuts;
    bool manageShortcuts;
    List<Keys>? injected;
    List<Keys>? previous;
    Keys[]? activeChord;
    bool delivered;
    static readonly FieldInfo? KeyboardKeys=typeof(Keyboard).GetField("_keys",BindingFlags.Static|BindingFlags.NonPublic);
    static string? CanonicalKey(string name)
    {
        if(!char.IsLetter(name[0])||!Enum.TryParse<Keys>(name,true,out var key)||key==Keys.None||
           !Enum.IsDefined(key)||!Enum.TryParse<SButton>(key.ToString(),out _))return null;
        return key.ToString();
    }
    void OpenKeys()
    {
        if(game==null||panel!=null||editor!=null)return;
        shortcuts??=new ShortcutCatalog(library.Root,CanonicalKey);
        shortcuts.Scan(library.Read());
        manageShortcuts=false;
        trace($"Shortcuts: auto={shortcuts.Auto.Count}, manual={shortcuts.Manual.Count}, invalid files={shortcuts.Skipped}");
        DrawKeys();
    }
    double StartKeys(string heading,out UIView body)
    {
        var win=game!;
        ReleasePad();
        HideToolbar();
        controls?.EndEditing(true);controls?.RemoveFromSuperview();
        foreach(var view in dock)view.Hidden=true;
        controls=new UIView(win.Bounds){BackgroundColor=UIColor.FromWhiteAlpha(0,0.45f)};
        win.AddSubview(controls);
        var inset=win.SafeAreaInsets;
        double width=Math.Min(720,(double)(win.Bounds.Width-inset.Left-inset.Right)-18);
        double height=Math.Min(480,(double)(win.Bounds.Height-inset.Top-inset.Bottom)-14);
        body=new UIView(new CGRect((double)inset.Left+((double)(win.Bounds.Width-inset.Left-inset.Right)-width)/2,
            (double)inset.Top+7,width,height)){BackgroundColor=UIColor.FromRGB(245,246,238)};
        body.Layer.CornerRadius=18;
        controls.AddSubview(body);
        body.AddSubview(Label(heading,new CGRect(17,9,width-305,44),true));
        body.AddSubview(Button(L("关闭","Close"),new CGRect(width-88,9,76,44),CloseKeys,true));
        return width;
    }
    void CloseKeys()
    {
        controls?.EndEditing(true);controls?.RemoveFromSuperview();controls=null;
        layout="";Attach();
    }
    void DrawKeys()
    {
        if(shortcuts==null)return;
        var keyset=shortcuts;
        double width=StartKeys(L("快捷键","Shortcuts"),out var body);
        body.AddSubview(Button(manageShortcuts?L("完成","Done"):L("管理","Manage"),new CGRect(width-175,9,81,44),
            ()=>{manageShortcuts=!manageShortcuts;DrawKeys();}));
        body.AddSubview(Button(L("＋ 添加","＋ Add"),new CGRect(width-268,9,87,44),AddKey));
        var list=new UIScrollView(new CGRect(12,61,width-24,(double)body.Bounds.Height-69)){AlwaysBounceVertical=true};
        body.AddSubview(list);
        double y=0;
        double available=width-24;
        void Group(string title,IEnumerable<Shortcut> entries,bool auto=false,bool builtIn=false){
            var rows=entries.ToArray();
            if(rows.Length==0)return;
            list.AddSubview(Label(title,new CGRect(4,y,available-10,26)));
            y+=29;
            int cols=manageShortcuts?1:available>600?3:2;
            double cell=(available+8)/cols;
            for(int i=0;i<rows.Length;i++){
                var entry=rows[i];
                bool hidden=auto&&keyset.Hidden.Contains(entry.Chord);
                double x=(i%cols)*cell,cy=y+Math.Floor((double)i/cols)*71;
                double itemW=cell-8-(manageShortcuts&&!builtIn?91:0);
                var tile=Button("",new CGRect(x,cy,itemW,64),()=>SendKey(entry));
                tile.BackgroundColor=hidden?light:UIColor.White;
                tile.Layer.CornerRadius=11;
                tile.AccessibilityLabel=entry.Source+" "+entry.Name+" "+entry.Chord;
                var name=Label(entry.Source.Length>0?entry.Source+" · "+entry.Name:entry.Name,
                    new CGRect(11,5,itemW-22,24),false,hidden?muted:ink);
                name.UserInteractionEnabled=false;
                tile.AddSubview(name);
                var chord=Label(entry.Chord,new CGRect(11,28,itemW-22,29),true,hidden?muted:green);
                chord.UserInteractionEnabled=false;
                tile.AddSubview(chord);
                tile.Enabled=!manageShortcuts;
                list.AddSubview(tile);
                if(manageShortcuts&&!builtIn){
                    var action=auto?(hidden?L("恢复","Show"):L("隐藏","Hide")):L("移除","Remove");
                    list.AddSubview(Button(action,new CGRect(x+itemW+6,cy+9,85,46),()=>{
                        if(auto)keyset.Toggle(entry);else keyset.Remove(entry);
                        DrawKeys();
                    },false,!auto));
                }
            }
            y+=Math.Ceiling((double)rows.Length/cols)*71+4;
        }
        Group(L("我的快捷键","My shortcuts"),keyset.Manual);
        Group(L("从已启用 MOD 的配置识别","Detected in enabled mod configs"),
            keyset.Auto.Where(s=>manageShortcuts||(!keyset.Hidden.Contains(s.Chord)&&!keyset.Manual.Any(m=>m.Chord==s.Chord))),true);
        if(!manageShortcuts)Group(L("常用","Common"),new Shortcut[]{
            new(L("地图","Map"),"M"),new(L("日志","Journal"),"F"),new(L("物品栏","Inventory"),"E")},false,true);
        if(keyset.Skipped>0){
            list.AddSubview(Label(L($"跳过 {keyset.Skipped} 个不可读的配置",$"Skipped {keyset.Skipped} unreadable configs"),
                new CGRect(4,y,available,28),false,red));y+=32;
        }
        list.AddSubview(Button(L("重新检测","Scan again"),new CGRect(0,y,145,44),OpenKeys));
        list.AddSubview(Button(L("原快捷栏","Legacy shortcuts"),new CGRect(156,y,166,44),()=>{
            CloseKeys();
            originalType?.GetProperty("IsHotkeyDrawerOpen")?.SetValue(original,true);
        }));
        list.ContentSize=new CGSize(available,y+54);
    }
    void AddKey()
    {
        double width=StartKeys(L("新增快捷键","New shortcut"),out var card);
        UITextField Field(string title,double x,double size){
            var input=new UITextField(new CGRect(x,63,size,44)){Placeholder=title,
                BorderStyle=UITextBorderStyle.RoundedRect,AutocorrectionType=UITextAutocorrectionType.No,
                AutocapitalizationType=UITextAutocapitalizationType.None,ReturnKeyType=UIReturnKeyType.Done};
            input.EditingDidEndOnExit+=(_,_)=>input.ResignFirstResponder();
            card.AddSubview(input);
            return input;
        }
        double split=(width-137)*0.43;
        var label=Field(L("名称（可选）","Name (optional)"),13,split);
        var key=Field(L("按键，如 Ctrl + N","Keys, e.g. Ctrl + N"),21+split,width-132-split);
        var info=Label(L("输入英文键名或组合键，例如 N、F2、End、LeftShift + J。","Use keyboard keys such as N, F2, End or LeftShift + J."),
            new CGRect(15,112,width-30,31));
        card.AddSubview(info);
        card.AddSubview(Button(L("保存","Save"),new CGRect(width-102,63,90,44),()=>{
            try{
                shortcuts!.Add(label.Text??"",key.Text??"");
                trace("Shortcut saved");
                manageShortcuts=false;DrawKeys();
            }catch(Exception ex){
                info.TextColor=red;
                info.Text=ex.Message switch{
                    "key"=>L("不支持这个键名。请用 N、F1 或 Ctrl + N 等格式。","Unknown key. Try N, F1 or Ctrl + N."),
                    "duplicate-key"=>L("已添加相同按键。","Shortcut already exists."),
                    "length"=>L("名称最多 40 字符，最多 64 条。","Maximum 40 characters and 64 entries."),
                    _=>Explain(ex)};
            }
        },true));
        card.AddSubview(Button(L("返回","Back"),new CGRect(width-176,9,80,44),DrawKeys));
        card.AddSubview(Label(L("仅发送一次按键，不会改写 MOD 配置。","This sends a keystroke. The original mod config stays unchanged."),
            new CGRect(15,149,width-30,28)));
    }

    // IInputHelper.Press alone is applied after SMAPI dispatches ButtonPressed.
    // Merge a one-tick chord into MonoGame's iOS keyboard source before its
    // next poll so mods listening for events also see a press and release.
    void SendKey(Shortcut shortcut)
    {
        if(Game1.IsChatting||Game1.keyboardDispatcher?.Subscriber is TextBox { Selected:true })return;
        var chord=shortcut.Chord.Split(" + ").Select(k=>Enum.Parse<Keys>(k)).ToArray();
        CloseKeys();
        ReleaseShortcut();
        activeChord=chord;
        delivered=false;
        if(KeyboardKeys?.GetValue(null) is List<Keys> last){
            previous=last;
            injected=last.Concat(chord).Distinct().ToList();
            KeyboardKeys.SetValue(null,injected);
        }
        trace($"Shortcut pressed: {shortcut.Chord}");
    }
    internal void KeyObserved(SButton key)
    {
        if(activeChord==null)return;
        if(activeChord.Any(k=>k.ToString()==key.ToString()))trace($"Shortcut received by SMAPI: {key}");
    }
    internal void DispatchShortcut(IInputHelper helper)
    {
        if(activeChord==null||delivered)return;
        delivered=true;
        foreach(var key in activeChord)
            if(Enum.TryParse<SButton>(key.ToString(),out var button)&&!helper.IsDown(button))
                helper.Press(button);
    }
    void ReleaseShortcut()
    {
        if(injected!=null&&ReferenceEquals(KeyboardKeys?.GetValue(null),injected))
            KeyboardKeys!.SetValue(null,previous);
        injected=null;previous=null;activeChord=null;delivered=false;
    }

    bool legacy;
    PropertyInfo? oldDrawer,oldSettings,oldLayout,oldPicker;
    bool LegacyVisible()
    {
        if(originalType==null||original==null)return false;
        oldDrawer??=originalType.GetProperty("IsHotkeyDrawerOpen");
        oldSettings??=originalType.GetProperty("IsSettingsOpen");
        oldLayout??=originalType.GetProperty("IsEditLayoutMode");
        oldPicker??=originalType.GetProperty("IsKeyPickerOpen");
        return oldDrawer?.GetValue(original) is true||oldSettings?.GetValue(original) is true||
            oldLayout?.GetValue(original) is true||oldPicker?.GetValue(original) is true;
    }
    void UpdateLegacy()
    {
        bool open=LegacyVisible();
        if(open==legacy)return;
        legacy=open;
        if(open){
            ReleasePad();HideToolbar();
            foreach(var item in dock)item.Hidden=true;
        }else{layout="";Attach();}
    }
}
