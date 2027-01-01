using CoreGraphics;
using Foundation;
using StardewModdingAPI;
using UIKit;
using System.Text.Json;

namespace XLGIOS;

public sealed class ModEntry : Mod
{
    ManagerView? view;
    bool drawing;
    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{
            if(drawing)return;
            drawing=true;
            UIApplication.SharedApplication.BeginInvokeOnMainThread(()=>{
                try{
                    view??=new ManagerView(new Library(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
                    view.Attach(!Context.IsWorldReady);
                    if(!Context.IsWorldReady)view.ReceiveLinks();
                }catch(Exception ex){Monitor.LogOnce("XLGIOS UI: "+ex.GetType().Name,LogLevel.Error);}
                finally{drawing=false;}
            });
        };
    }
}

internal sealed partial class ManagerView
{
    readonly Library library;
    readonly Nexus nexus=new();
    readonly UIButton opener;
    readonly UIColor green=UIColor.FromRGB(31,101,78), ink=UIColor.FromRGB(29,55,46),
        light=UIColor.FromRGB(231,241,231), muted=UIColor.FromRGB(82,108,94), red=UIColor.FromRGB(157,65,43);
    UIViewController? panel;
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

    internal ManagerView(Library lib)
    {
        library=lib;
        zh=File.Exists(LangFile)?File.ReadAllText(LangFile)=="zh":
            NSLocale.PreferredLanguages.FirstOrDefault()?.StartsWith("zh")==true;
        opener=Button("MODS",new CGRect(0,0,84,38),Show,true);
        opener.AccessibilityLabel=L("打开模组管理器","Open mod manager");
    }
    internal void Attach(bool visible)
    {
        if(panel!=null)return;
        var windows=UIApplication.SharedApplication.Windows;
        var win=windows.FirstOrDefault(a=>a.IsKeyWindow && a.RootViewController!=null && !a.Hidden)
            ??windows.FirstOrDefault(a=>a.RootViewController!=null&&!a.Hidden);
        opener.Hidden=!visible;
        if(!visible||win==null)return;
        game=win;
        opener.Frame=new CGRect(win.SafeAreaInsets.Left+14,win.SafeAreaInsets.Top+10,84,38);
        if(opener.Superview!=win){opener.RemoveFromSuperview();win.AddSubview(opener);}
        win.BringSubviewToFront(opener);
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
        if(panel!=null||game?.RootViewController==null)return;
        var host=game.RootViewController;
        while(host.PresentedViewController!=null)host=host.PresentedViewController;
        opener.Hidden=true;
        panel=new UIViewController{ModalPresentationStyle=UIModalPresentationStyle.FullScreen};
        panel.View!.BackgroundColor=UIColor.FromRGB(246,248,241);
        host.PresentViewController(panel,true,()=>Guard(()=>{Draw();ready=true;}));
    }
    void Close()
    {
        panel?.View?.EndEditing(true);
        ready=false;
        panel?.DismissViewController(true,()=>{panel=null;scroll=null;status=null;opener.Hidden=false;});
    }
    void Guard(Action action)
    {
        try{action();}
        catch(Exception ex){Notify(Explain(ex));}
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
    void Tab(int index){page=index;message="";Draw();}
    void Draw()
    {
        if(panel?.View==null)return;
        var v=panel.View;
        v.EndEditing(true);
        foreach(var item in v.Subviews)item.RemoveFromSuperview();
        var inset=v.SafeAreaInsets;
        double x=(double)inset.Left+14, top=(double)inset.Top+7;
        w=(double)v.Bounds.Width-x-(double)inset.Right-14;
        h=(double)v.Bounds.Height-top-(double)inset.Bottom-7;
        var labels=new[]{L("我的模组","My mods"),L("添加模组","Add mods"),L("N 网账号","Account")};
        double tw=Math.Min(126,(w-143)/3);
        for(int i=0;i<labels.Length;i++){
            int index=i;
            v.AddSubview(Button(labels[i],new CGRect(x+i*tw,top,tw-5,36),()=>Tab(index),page==i));
        }
        v.AddSubview(Button(zh?"EN":"中文",new CGRect(x+w-135,top,55,36),()=>{
            zh=!zh; File.WriteAllText(LangFile,zh?"zh":"en");Tab(page);
        }));
        v.AddSubview(Button(L("返回","Back"),new CGRect(x+w-75,top,75,36),Close,true));
        status=Label(message.Length>0?message:changed?L("已修改。完全关闭并重新打开游戏后生效。","Changes saved. Quit and reopen the game to apply."):
            L("XLGIOS  ·  只安装可信来源的 Mod，改动重启后生效。","XLGIOS  ·  Use trusted mods only. Changes take effect after restart."),
            new CGRect(x,top+38,w,30),false,changed?red:muted);
        v.AddSubview(status);
        scroll=new UIScrollView(new CGRect(x,top+70,w,h-70)){AlwaysBounceVertical=true,
            KeyboardDismissMode=UIScrollViewKeyboardDismissMode.OnDrag};
        v.AddSubview(scroll);
        y=0;
        if(page==0)Installed();
        else if(page==1)Add();
        else if(page==2)AccountPage();
        else History();
        scroll.ContentSize=new CGSize(w,Math.Max(y+20,h-69));
    }
    void Confirm(string title,string detail,string go,Action yes,bool destructive=false)
    {
        var alert=UIAlertController.Create(title,detail,UIAlertControllerStyle.Alert);
        alert.AddAction(UIAlertAction.Create(L("取消","Cancel"),UIAlertActionStyle.Cancel,null));
        alert.AddAction(UIAlertAction.Create(go,destructive?UIAlertActionStyle.Destructive:UIAlertActionStyle.Default,_=>Guard(yes)));
        panel!.PresentViewController(alert,true,null);
    }
    void Installed()
    {
        var mods=library.Read();
        var count=mods.Count(m=>m.Enabled);
        var caption=L($"已启用 {count} / {mods.Count}  ·  标有「内置」的组件受保护",$"{count} / {mods.Count} enabled  ·  Built-in components are protected");
        if(library.Invalid>0)caption+=L($"  ·  {library.Invalid} 个无效清单",$"  ·  {library.Invalid} invalid manifests");
        scroll!.AddSubview(Label(caption,new CGRect(4,0,w-119,34)));
        scroll.AddSubview(Button(L("移除记录","Backups"),new CGRect(w-109,0,109,34),()=>Tab(3)));
        y=41;
        foreach(var item in mods)
        {
            var row=new UIView(new CGRect(0,y,w,62)){BackgroundColor=UIColor.White};
            row.Layer.CornerRadius=12;
            string[] missing=Library.Missing(item,mods);
            row.AddSubview(Label(item.Name+"  ·  "+item.Version,new CGRect(13,6,w-199,25),true,item.Enabled?ink:muted));
            string desc=missing.Length>0?L("缺少前置 ","Missing ")+string.Join(", ",missing):item.Id;
            row.AddSubview(Label(desc,new CGRect(13,30,w-199,24),false,missing.Length>0?red:muted));
            if(item.IsCore)
                row.AddSubview(Label(L("内置 · 已启用","Built in · Enabled"),new CGRect(w-145,13,135,36),false,green));
            else{
                var toggle=item.Enabled?L("停用","Disable"):L("启用","Enable");
                row.AddSubview(Button(toggle,new CGRect(w-176,12,80,38),()=>{
                    library.Change(item);changed=true;Tab(0);
                },!item.Enabled));
                var remove=L("移除","Remove");
                row.AddSubview(Button(remove,new CGRect(w-89,12,78,38),()=>{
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
            scroll.AddSubview(Button(L("恢复","Restore"),new CGRect(w-109,y+3,104,38),()=>{
                library.Restore(item);Tab(0);Notify(L("已恢复，请手动启用。","Restored. Enable it when ready."));
            }));
            y+=48;
        }
    }
}
