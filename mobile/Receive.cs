using Foundation;
using UIKit;

namespace XLGIOS;

internal sealed record Intent(int Mod,int File,DateTimeOffset Until)
{
    internal bool Matches(Link link)=>link.Mod==Mod&&link.File==File&&link.Auth.Length>0&&
        Until>DateTimeOffset.UtcNow&&link.Expires>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

internal sealed partial class ManagerView
{
    Intent? requested;
    Link? incoming;
    bool ready, receiverError;
    int slot;
    void InstallFile(Link link,int file)
    {
        Run(async()=>{
            string temp=await nexus.Download(link,file,Path.GetTempPath());
            try{return library.Install(temp);}finally{File.Delete(temp);}
        },Added);
    }
    internal void ReceiveLinks()
    {
        if(receiverError || busy || config!=null || editor!=null || controls!=null || game==null || Presenter.PresentedViewController!=null || (panel!=null && !ready) ||
           UIApplication.SharedApplication.ApplicationState!=UIApplicationState.Active)return;
        if(incoming==null){
            string? raw=null;
            try{
                using var property=new NSString("threadDictionary");
                var box=NSThread.MainThread.ValueForKey(property);
                if(box==null)return;
                for(int i=0;i<8;i++){
                    using var name=new NSString("XLGIOS.nxm."+((slot+i)%8));
                    if(box.ValueForKey(name) is not NSString value || value.Length==0)continue;
                    raw=value.ToString();
                    using var empty=new NSString("");
                    box.SetValueForKey(empty,name);
                    slot=(slot+i+1)%8;
                    break;
                }
            }catch{receiverError=true;return;}
            if(raw==null)return;
            try{
                if(!raw.StartsWith("nxm://stardewvalley/",StringComparison.OrdinalIgnoreCase))return;
                incoming=Link.Parse(raw);
            }catch(Exception e){
                Notify(Explain(e));if(panel==null)Show();return;
            }
            page=nexus.User==null?2:1;
            if(nexus.User==null)Notify(L("已收到 N 网链接，登录同一账号后继续。","Link received. Sign in with the same Nexus account to continue."));
            if(panel==null){Show();return;}
            Draw();
        }
        if(incoming==null)return;
        if(incoming.Expires>0&&incoming.Expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()){
            incoming=null;Notify(Explain(new InvalidDataException("expired")));return;
        }
        if(nexus.User==null || panel==null)return;
        var link=incoming;
        incoming=null;
        try{link.Check(nexus.User.Id);}catch(Exception ex){Notify(Explain(ex));return;}
        if(requested?.Matches(link)==true){
            requested=null;InstallFile(link,link.File);return;
        }
        if(!nexus.User.Premium&&link.Auth.Length==0){
            linkText=link.Page;Tab(1);
            Notify(L("此链接没有授权，请重新解析并从官网授权。","Missing download authorization. Resolve and authorize on Nexus."));
            return;
        }
        Confirm($"Nexus #{link.Mod} · {link.File}",L("收到外部下载链接。仅安装你信任的 Mod，是否继续？",
            "An external download was received. Install only trusted mods. Continue?"),
            L("下载并安装","Install"),()=>InstallFile(link,link.File));
    }
}
