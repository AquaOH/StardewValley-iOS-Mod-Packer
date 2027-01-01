using CoreGraphics;
using Foundation;
using UIKit;

namespace XLGIOS;

internal sealed partial class ManagerView
{
    string Explain(Exception e)=>e.Message switch{
        "size"=>L("ZIP 限 512 MiB，展开后 1.5 GiB，最多 3 万项。","Limit: 512 MiB ZIP, 1.5 GiB unpacked, 30,000 entries."),
        "unsafe"=>L("拒绝不安全的文件路径或链接。","Unsafe archive path or link rejected."),
        "duplicate"=>L("模组 ID 或目录重复，请先移除旧版。","Duplicate mod or folder. Remove the old copy first."),
        "protected"=>L("不能更改管理器或触控组件。","Manager and touch controls are protected."),
        "required"=>L("其他已启用的模组需要它，请先停用依赖它的模组。","Disable the mods that depend on this one first."),
        "missing"=>L("缺少前置，请先安装并启用所需模组。","Install and enable the missing dependencies first."),
        "entry" or "manifest"=>L("没有有效的 SMAPI 清单，或入口文件缺失。","Missing SMAPI manifest or entry file."),
        "link"=>L("请粘贴星露谷 N 网 Mod 页面或 nxm 链接。","Use a Stardew Valley Nexus Mods URL or nxm link."),
        "login"=>L("登录失败，请检查个人 API Key。","Sign-in failed. Check your personal API key."),
        "account"=>L("请在 N 网和游戏中使用同一个账号。","Use the same Nexus account on the website and in the game."),
        "expired"=>L("授权已过期，请重新从 N 网获取。","Expired authorization. Get a fresh link on Nexus Mods."),
        "permission"=>L("未获直下授权，请使用有效 nxm 链接或手动下载 ZIP。","Use an authorized nxm link or download the ZIP manually."),
        "limit"=>L("请求次数超限，请稍后重试。","Rate limited. Try again later."),
        "network"=>L("下载失败，请检查网络和文件状态。","Download failed. Check the network and file status."),
        _ when e is InvalidDataException or System.Text.Json.JsonException or NotSupportedException
            =>L("无法读取该文件，请选择完整的 Mod ZIP。","Invalid archive or manifest. Choose a complete mod ZIP."),
        _ when e is HttpRequestException or TaskCanceledException=>L("网络连接失败，请重试。","Network unavailable. Please retry."),
        _=>L("操作失败，请检查文件与可用空间。","Check the file and free space. ")+e.GetType().Name
    };
    void Line(string text,bool title=false){
        scroll!.AddSubview(Label(text,new CGRect(4,y,w-8,30),title));y+=33;
    }
    void Launch(string url){
        UIApplication.SharedApplication.OpenUrl(new NSUrl(url),new UIApplicationOpenUrlOptions(),null);
    }
    void AccountPage()
    {
        if(nexus.User is Account user){
            Line(user.Name+"  ·  "+(user.Premium?"Premium":L("普通账号","Standard")),true);
            Line(L("仅在本次游戏进程内登录，退出账号后清除凭据。","Session only. Signing out clears the key."));
            scroll!.AddSubview(Button(L("退出登录","Sign out"),new CGRect(0,y,165,44),()=>{
                nexus.Logout();linkText="";files.Clear();current=null;incoming=null;requested=null;Tab(2);
            }));y+=49;
        }
        else{
            Line(L("登录 Nexus Mods","Sign in to Nexus Mods"),true);
            Line(L("在官网登录并生成个人 API Key，返回此处验证。请勿输入账号密码。",
                "Get a personal API key on Nexus Mods. Never enter your password here."));
            Line(L("只在内存里使用，结束游戏进程后自动退出。","The key is kept in memory until the app exits."));
            scroll!.AddSubview(Button(L("打开 N 网官网","Get API key"),new CGRect(0,y,155,44),
                ()=>Launch("https://www.nexusmods.com/users/myaccount?tab=api")));
            scroll.AddSubview(Button(L("验证并登录","Sign in with key"),new CGRect(166,y,166,44),()=>{
                var a=UIAlertController.Create("Nexus Mods",L("个人 API Key","Personal API key"),UIAlertControllerStyle.Alert);
                a.AddTextField(f=>{f.SecureTextEntry=true;f.AutocorrectionType=UITextAutocorrectionType.No;
                    f.AutocapitalizationType=UITextAutocapitalizationType.None;f.Placeholder="API Key";});
                a.AddAction(UIAlertAction.Create(L("取消","Cancel"),UIAlertActionStyle.Cancel,null));
                a.AddAction(UIAlertAction.Create(L("登录","Sign in"),UIAlertActionStyle.Default,_=>{
                    var secret=a.TextFields![0].Text??"";a.TextFields[0].Text="";
                    Run(async()=>{await nexus.Login(secret);return true;},ok=>{Tab(2);Notify(L("已登录","Signed in"));});
                }));
                Presenter.PresentViewController(a,true,null);
            },true));y+=52;
        }
        Line(L("普通账号请点「官网授权」，选择 Slow Download，再允许打开游戏。",
            "Choose Authorize, then Slow Download on Nexus and allow the game to open."));
    }
    void Add()
    {
        scroll!.AddSubview(Button(L("从「文件」导入 ZIP","Import ZIP from Files"),new CGRect(0,0,187,44),Pick,true));
        scroll.AddSubview(Button(nexus.User?.Name??L("登录 N 网","Sign in"),new CGRect(198,0,152,44),()=>Tab(2)));
        y=49;
        var link=new UITextField(new CGRect(0,y,w-114,44)){Text=linkText,Placeholder="https://www.nexusmods.com/stardewvalley/mods/…",
            BorderStyle=UITextBorderStyle.RoundedRect,KeyboardType=UIKeyboardType.Url,AutocapitalizationType=UITextAutocapitalizationType.None,
            AutocorrectionType=UITextAutocorrectionType.No,ClearButtonMode=UITextFieldViewMode.WhileEditing};
        link.EditingChanged+=(_,_)=>linkText=link.Text??"";
        scroll.AddSubview(link);
        scroll.AddSubview(Button(L("解析链接","Resolve"),new CGRect(w-106,y,106,44),()=>{
            link.ResignFirstResponder();
            linkText=link.Text??"";
            var parsed=Link.Parse(linkText);
            files.Clear();current=parsed;
            if(nexus.User==null){Draw();Notify(L("未登录。可到官网手动下载，或先登录后再次解析。","Sign in and resolve again, or download from the website."));return;}
            Draw();
            Run(()=>nexus.Lookup(parsed),list=>{files=list;Draw();Notify(L($"找到 {list.Count} 个文件",$"Found {list.Count} files"));});
        },true));
        y+=48;
        if(current is not Link target){
            Line(L("支持 N 网星露谷 Mod 页面、文件链接及 nxm 链接。","Paste a Stardew Valley Nexus mod, file or nxm link."));
            Line(L("仅安装 ZIP。其他格式请先在电脑上解压后重新压缩为 ZIP。","ZIP only. Repack other formats as ZIP on your computer first."));
            return;
        }
        scroll.AddSubview(Button($"Nexus #{target.Mod}  ↗",new CGRect(0,y,169,44),()=>Launch(target.Page)));
        scroll.AddSubview(Label(L("普通账号选 Slow Download 并返回游戏","Choose Slow Download and return to the game"),new CGRect(178,y,w-181,36)));
        y+=44;
        foreach(var file in files){
            scroll.AddSubview(Label(file.Name,new CGRect(4,y,w-122,44),true));
            bool website=target.Auth.Length==0&&nexus.User?.Premium!=true;
            scroll.AddSubview(Button(website?L("官网授权 ↗","Authorize ↗"):L("下载并安装","Install"),new CGRect(w-110,y+1,110,44),()=>{
                Confirm(file.Name,website?L("官网确认后自动安装此文件。只安装信任的 Mod。","Install this file automatically after Nexus approval? Only use trusted mods."):
                    L("确认信任此来源？Mod 可能包含可执行代码。","Trust this source? Mods can contain executable code."),
                    website?L("去授权","Authorize"):L("安装","Install"),()=>{
                        if(!website){InstallFile(target,file.Id);return;}
                        requested=new Intent(target.Mod,file.Id,DateTimeOffset.UtcNow.AddMinutes(10));
                        Notify(L("在官网选 Slow Download，允许打开游戏。","Choose Slow Download and allow the game to open."));
                        Launch(target.Approval(file.Id));
                    });
            }));y+=47;
        }
    }
    void Added(List<Item> result)
    {
        changed=true;
        current=null;files.Clear();linkText="";requested=null;
        Tab(0);
        Notify(L($"已安装 {result.Count} 个 Mod，请重启游戏并检查前置。",$"Installed {result.Count} mods. Check dependencies and restart."));
    }
    void Pick()
    {
        picker=new UIDocumentPickerViewController(new[]{"public.zip-archive","com.pkware.zip-archive"},UIDocumentPickerMode.Import);
        picker.AllowsMultipleSelection=false;
        picker.DidPickDocumentAtUrls+=(_,args)=>{
            string? path=args.Urls.FirstOrDefault()?.Path;
            if(string.IsNullOrEmpty(path))return;
            Run(()=>Task.FromResult(library.Install(path)),Added);
        };
        Presenter.PresentViewController(picker,true,null);
    }
}
