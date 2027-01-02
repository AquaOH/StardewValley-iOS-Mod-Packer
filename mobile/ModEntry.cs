using CoreGraphics;
using Foundation;
using StardewModdingAPI;
using UIKit;

namespace XLGIOS;

public sealed class ModEntry : Mod
{
    ManagerView? view;
    bool drawing;
    public override void Entry(IModHelper helper)
    {
        try {
            if (LanCompression.Install()) Monitor.Log("LAN managed LZ4 enabled", LogLevel.Info);
            else Monitor.Log("LAN compression provider unchanged", LogLevel.Warn);
        } catch (Exception ex) {
            Monitor.Log("LAN compression setup failed: " + ex.Message, LogLevel.Error);
        }
        helper.Events.GameLoop.GameLaunched+=(_,_)=>{
            try { LanFields.Install(s=>Monitor.Log(s,LogLevel.Info)); }
            catch(Exception ex) { Monitor.Log("LAN SpaceCore setup failed: "+ex,LogLevel.Error); }
        };
        helper.Events.GameLoop.UpdateTicking+=InputTick;
        helper.Events.Input.ButtonPressed+=(_,e)=>view?.KeyObserved(e.Button);
        helper.Events.GameLoop.UpdateTicked+=(_,_)=>view?.AfterTick();
        helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{
            try { HookStatus.Trace(s=>Monitor.Log(s,LogLevel.Info)); }
            catch(Exception e){Monitor.LogOnce("Harmony report: "+e.Message,LogLevel.Warn);}
            if(drawing)return;
            drawing=true;
            UIApplication.SharedApplication.BeginInvokeOnMainThread(()=>{
                try{
                    view??=new ManagerView(new Library(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
                        s=>Monitor.Log(s,LogLevel.Info));
                    view.Attach();
                    if(view.AtTitle)view.ReceiveLinks();
                }catch(Exception ex){Monitor.LogOnce("XLGIOS UI: "+ex.GetType().Name+" "+ex.TargetSite?.Name,LogLevel.Error);}
                finally{drawing=false;}
            });
        };
    }
    [StardewModdingAPI.Events.EventPriority(StardewModdingAPI.Events.EventPriority.Low)]
    void InputTick(object? sender,StardewModdingAPI.Events.UpdateTickingEventArgs e)=>view?.Input(Helper.Input);
}

internal sealed partial class ManagerView
{
    readonly Library library;
    readonly Nexus nexus=new();
    readonly Action<string> trace;
    readonly UIColor green=UIColor.FromRGB(31,101,78), ink=UIColor.FromRGB(29,55,46),
        light=UIColor.FromRGB(231,241,231), muted=UIColor.FromRGB(82,108,94), red=UIColor.FromRGB(157,65,43);
    UIView? panel;
    UIViewController Presenter => game?.RootViewController ?? throw new InvalidOperationException("window");
    UIScrollView? scroll;
    UILabel? status;
    UIWindow? game;
    UIDocumentPickerViewController? picker;
    bool zh,busy,changed;
    double w,h,y;
    int page;
    string message="",linkText="";
    List<RemoteFile> files=new();
    Link? current;
    string LangFile=>Path.Combine(library.Root,"language.txt");
    string L(string cn,string en)=>zh?cn:en;

    internal ManagerView(Library lib,Action<string> log)
    {
        trace=log;
        library=lib;
        zh=File.Exists(LangFile)?File.ReadAllText(LangFile)=="zh":
            NSLocale.PreferredLanguages.FirstOrDefault()?.StartsWith("zh")==true;
        LoadControls();
    }

    UIButton Button(string title,CGRect rect,Action action,bool primary=false,bool danger=false)
    {
        var b=new UIButton(UIButtonType.System){Frame=rect, BackgroundColor=primary?green:light};
        b.SetTitle(title,UIControlState.Normal);
        b.SetTitleColor(primary?UIColor.White:danger?red:green,UIControlState.Normal);
        b.Layer.CornerRadius=9;
        b.TitleLabel!.Font=UIFont.BoldSystemFontOfSize(14);
        b.TitleLabel.AdjustsFontSizeToFitWidth=true;
        b.TitleLabel.MinimumScaleFactor=0.65f;
        b.TouchUpInside+=(_,_)=>{if(!busy)Guard(action);};
        return b;
    }
    UILabel Label(string text,CGRect rect,bool title=false,UIColor? color=null)
    {
        return new UILabel(rect){Text=text,TextColor=color??(title?ink:muted),Lines=1,
            Font=title?UIFont.BoldSystemFontOfSize(16):UIFont.SystemFontOfSize(13),
            AdjustsFontSizeToFitWidth=true,MinimumScaleFactor=0.75f};
    }
    void Show()
    {
        if(panel!=null||game==null||!AtTitle||editor!=null)return;
        trace("MODS tap");
        ReleasePad();
        panel=new UIView(game.Bounds){BackgroundColor=UIColor.FromRGB(246,248,241),
            AutoresizingMask=UIViewAutoresizing.FlexibleWidth|UIViewAutoresizing.FlexibleHeight};
        try{
            game.AddSubview(panel);
            Draw();
            ready=true;
            trace($"Manager open: {Math.Round(w)} x {Math.Round(h)} pt");
        }catch{Close();throw;}
    }
    void Close()
    {
        panel?.EndEditing(true);
        ready=false;
        panel?.RemoveFromSuperview();
        panel=null;scroll=null;status=null;
        page=0;message="";
        trace("Manager closed");
        Attach();
    }
    void Guard(Action action)
    {
        try{action();}
        catch(Exception ex){Report(ex);Notify(Explain(ex));}
    }
    void Notify(string text)
    {
        message=text;
        if(status!=null)status.Text=text;
    }
    async void Run<T>(Func<Task<T>> job,Action<T> done)
    {
        if(busy)return;
        busy=true;
        Notify(L("处理中，请稍候…","Working…"));
        try{
            var result=await Task.Run(job);
            UIApplication.SharedApplication.BeginInvokeOnMainThread(()=>{busy=false;Guard(()=>done(result));});
        }catch(Exception ex){
            UIApplication.SharedApplication.BeginInvokeOnMainThread(()=>{busy=false;Notify(Explain(ex));});
        }
    }
    void Tab(int index){page=index;message="";Draw();trace($"Manager page {index}");}
    void Draw()
    {
        if(panel==null)return;
        var v=panel;
        v.EndEditing(true);
        foreach(var item in v.Subviews)item.RemoveFromSuperview();
        var inset=game!.SafeAreaInsets;
        double x=(double)inset.Left+14, top=(double)inset.Top+7;
        w=(double)v.Bounds.Width-x-(double)inset.Right-14;
        h=(double)v.Bounds.Height-top-(double)inset.Bottom-7;
        if(config!=null){DrawConfig(v,x,top);return;}
        var labels=new[]{L("我的模组","My mods"),L("添加模组","Add mods"),L("N 网账号","Account")};
        double tw=Math.Min(150,(w-143)/3);
        for(int i=0;i<labels.Length;i++){
            int index=i;
            v.AddSubview(Button(labels[i],new CGRect(x+i*tw,top,tw-5,46),()=>Tab(index),page==i));
        }
        v.AddSubview(Button(zh?"EN":"中文",new CGRect(x+w-135,top,55,46),()=>{
            zh=!zh; File.WriteAllText(LangFile,zh?"zh":"en");layout="";Tab(page);
        }));
        v.AddSubview(Button(L("返回","Back"),new CGRect(x+w-75,top,75,46),Close,true));
        status=Label(message.Length>0?message:changed?L("已修改。完全关闭并重新打开游戏后生效。","Changes saved. Quit and reopen the game to apply."):
            L("XLGIOS  ·  只安装可信来源的 Mod，改动重启后生效。","XLGIOS  ·  Use trusted mods only. Changes take effect after restart."),
            new CGRect(x,top+47,w,28),false,changed?red:muted);
        v.AddSubview(status);
        scroll=new UIScrollView(new CGRect(x,top+76,w,h-76)){AlwaysBounceVertical=true,
            KeyboardDismissMode=UIScrollViewKeyboardDismissMode.OnDrag};
        v.AddSubview(scroll);
        y=0;
        if(page==0)Installed();
        else if(page==1)Add();
        else if(page==2)AccountPage();
        else if(page==4)Compatibility();
        else History();
        scroll.ContentSize=new CGSize(w,Math.Max(y+20,h-75));
    }
    void Confirm(string title,string detail,string go,Action yes,bool destructive=false)
    {
        var alert=UIAlertController.Create(title,detail,UIAlertControllerStyle.Alert);
        alert.AddAction(UIAlertAction.Create(L("取消","Cancel"),UIAlertActionStyle.Cancel,null));
        alert.AddAction(UIAlertAction.Create(go,destructive?UIAlertActionStyle.Destructive:UIAlertActionStyle.Default,_=>Guard(yes)));
        Presenter.PresentViewController(alert,true,null);
    }
    void Installed()
    {
        var mods=library.Read();
        var count=mods.Count(m=>m.Enabled);
        var caption=L($"已启用 {count} / {mods.Count}  ·  标有「内置」的组件受保护",$"{count} / {mods.Count} enabled  ·  Built-in components are protected");
        if(library.Invalid>0)caption+=L($"  ·  {library.Invalid} 个无效清单",$"  ·  {library.Invalid} invalid manifests");
        scroll!.AddSubview(Label(caption,new CGRect(4,0,w-236,40)));
        scroll.AddSubview(Button(L("兼容性","Harmony"),new CGRect(w-226,0,110,44),()=>Tab(4)));
        scroll.AddSubview(Button(L("移除记录","Backups"),new CGRect(w-109,0,109,44),()=>Tab(3)));
        y=52;
        foreach(var item in mods)
        {
            var row=new UIView(new CGRect(0,y,w,62)){BackgroundColor=UIColor.White};
            row.Layer.CornerRadius=12;
            string[] missing=Library.Missing(item,mods);
            double textWidth=w-(item.IsCore?172:278);
            row.AddSubview(Label(item.Name+"  ·  "+item.Version,new CGRect(13,6,textWidth,25),true,item.Enabled?ink:muted));
            string desc=missing.Length>0?L("缺少前置 ","Missing ")+string.Join(", ",missing):item.Id;
            row.AddSubview(Label(desc,new CGRect(13,30,textWidth,24),false,missing.Length>0?red:muted));
            if(item.IsCore)
                row.AddSubview(Label(L("内置 · 已启用","Built in · Enabled"),new CGRect(w-145,13,135,36),false,green));
            else{
                row.AddSubview(Button(L("配置","Config"),new CGRect(w-262,8,79,46),()=>OpenConfig(item)));
                var toggle=item.Enabled?L("停用","Disable"):L("启用","Enable");
                row.AddSubview(Button(toggle,new CGRect(w-176,8,80,46),()=>{
                    library.Change(item);changed=true;Tab(0);
                },!item.Enabled));
                var remove=L("移除","Remove");
                row.AddSubview(Button(remove,new CGRect(w-89,8,78,46),()=>{
                    Confirm(item.Name,L("移至 XLGIOS/Backup，下次启动后生效。","Move to XLGIOS/Backup on this device. Restart to apply."),remove,
                        ()=>{library.Change(item,true);changed=true;Tab(0);},true);
                },false,true));
            }
            scroll.AddSubview(row);y+=69;
        }
    }
    void History()
    {
        Line(L("移除记录 · 恢复后请在「我的模组」中启用","Backups · Enable a restored mod in My mods"),true);
        var items=library.Backups();
        if(items.Count==0)Line(L("没有已移除的模组。","No removed mods."));
        foreach(var item in items){
            scroll!.AddSubview(Label(item.Name+"  ·  "+item.Version,new CGRect(4,y,w-119,44),true));
            scroll.AddSubview(Button(L("恢复","Restore"),new CGRect(w-109,y,104,44),()=>{
                library.Restore(item);Tab(0);Notify(L("已恢复，请手动启用。","Restored. Enable it when ready."));
            }));
            y+=48;
        }
    }
}
