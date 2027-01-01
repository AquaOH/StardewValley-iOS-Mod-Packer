using CoreGraphics;
using System.Text.Json;
using UIKit;

namespace XLGIOS;

internal sealed partial class ManagerView
{
    ModConfig? config;
    readonly List<int> configPath=new();
    readonly Stack<(int Start,double Offset)> configParents=new();
    const int FieldsPerPage=32;
    int configStart;
    double configOffset,modListOffset;

    string ConfigError(Exception e)=>e.Message switch{
        "config-missing"=>L("此模组没有 config.json。启用并重启游戏后再检查，部分模组不提供配置。",
            "No config.json. Enable the mod and restart first. Some mods have no config."),
        "config-json"=>L("配置不是有效的 JSON 对象，或包含重复字段。原文件未改动。",
            "Invalid JSON object or duplicate fields. The file is unchanged."),
        "config-duplicate"=>L("发现多个同名配置，请只保留一个 config.json。","Multiple config files. Keep one config.json."),
        "config-type"=>L("格式不正确，请保持原数据类型。数字用小数点，列表用 JSON 数组。",
            "Keep the original type. Use a decimal point for numbers and JSON syntax for lists."),
        "config-size"=>L("配置过大。最多 1 MiB、20,000 个值。","Config exceeds 1 MiB or 20,000 values."),
        "config-changed"=>L("模组或配置已更改。请返回并重新打开，未覆盖文件。","Mod or file changed. Reopen Config. No file was overwritten."),
        "unsafe"=>L("无法编辑链接文件。","Linked files cannot be edited."),
        _=>L("无法读写配置，请检查文件权限和剩余空间。","Cannot read or write config. Check permissions and free space.")
    };
    void OpenConfig(Item item)
    {
        try{
            var session=new ModConfig(library,item);
            modListOffset=(double)(scroll?.ContentOffset.Y??0);
            config=session;
            ResetConfigView();
            Draw();
            trace("Config opened");
        }catch(Exception ex){
            config=null;
            if(status?.Superview==null)Draw();
            Notify(ConfigError(ex));
        }
    }
    void ResetConfigView()
    {
        configPath.Clear();configParents.Clear();
        configStart=0;configOffset=0;message="";
    }
    void LeaveConfig()
    {
        config=null;
        ResetConfigView();
        Tab(0);
        if(scroll!=null)scroll.ContentOffset=new CGPoint(0,modListOffset);
    }
    void ConfigBack()
    {
        if(configPath.Count>0){
            configPath.RemoveAt(configPath.Count-1);
            (configStart,configOffset)=configParents.Pop();
            message="";Draw();return;
        }
        if(config?.Dirty==true){
            ConfigConfirm(L("放弃未保存的修改？","Discard unsaved changes?"),
                L("放弃","Discard"),LeaveConfig);
        }else LeaveConfig();
    }
    void ConfigConfirm(string prompt,string action,Action accept)
    {
        if(panel==null)return;
        var cover=new UIView(panel.Bounds){BackgroundColor=UIColor.FromWhiteAlpha(0,0.50f)};
        double width=Math.Min(420,w-24);
        var card=new UIView(new CGRect(((double)panel.Bounds.Width-width)/2,((double)panel.Bounds.Height-146)/2,width,146)){
            BackgroundColor=UIColor.White};
        card.Layer.CornerRadius=16;
        var question=Label(prompt,new CGRect(17,9,width-34,62),true);
        question.Lines=2;card.AddSubview(question);
        double half=(width-42)/2;
        card.AddSubview(Button(L("取消","Cancel"),new CGRect(16,81,half,48),cover.RemoveFromSuperview));
        card.AddSubview(Button(action,new CGRect(26+half,81,half,48),()=>{
            cover.RemoveFromSuperview();accept();
        },false,true));
        cover.AddSubview(card);panel.AddSubview(cover);
    }
    void SaveConfig()
    {
        if(config==null||!config.Dirty)return;
        try{
            config.Save();
            changed=true;
            message=L("已保存并备份原配置。完全退出游戏再打开以生效。","Saved with a backup. Quit and reopen the game to apply.");
            configOffset=(double)(scroll?.ContentOffset.Y??0);
            Draw();trace("Config saved");
        }catch(Exception ex){Notify(ConfigError(ex));}
    }
    void RestoreConfig()
    {
        if(config==null)return;
        void LoadBackup(){
            try{
                config.Restore();
                ResetConfigView();
                message=L("已载入上次备份，点「保存」后才会写入文件。","Previous version loaded. Tap Save to write it.");
                Draw();
            }catch(Exception ex){Notify(ConfigError(ex));}
        }
        if(config.Dirty)ConfigConfirm(L("用备份替换未保存的修改？","Replace unsaved changes with the backup?"),
            L("载入备份","Load backup"),LoadBackup);
        else LoadBackup();
    }
    static string Short(string value,int limit=96){
        var line=value.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
        if(line.Length<=limit)return line;
        int cut=char.IsHighSurrogate(line[limit-1])?limit-1:limit;
        return line[..cut]+"…";
    }
    string Kind(ConfigValue field)=>field.Type switch{
        JsonTokenType.StartArray=>L("列表","List"),
        JsonTokenType.StartObject=>L("分组","Group"),
        JsonTokenType.Number=>L("数字","Number"),
        JsonTokenType.String=>L("文本","Text"),
        JsonTokenType.Null=>"JSON",
        _=>L("开关","Switch")
    };
    void DrawConfig(UIView v,double x,double top)
    {
        var doc=config!;
        var node=doc.At(configPath);
        bool root=configPath.Count==0;
        v.AddSubview(Button(root?L("返回","Back"):L("上一级","Up"),new CGRect(x,top,78,46),ConfigBack));
        string heading=root?doc.Name:node.Name;
        v.AddSubview(Label(Short(heading,48),new CGRect(x+89,top,w-298,46),true));
        var restore=Button(L("上次备份","Restore"),new CGRect(x+w-199,top,105,46),RestoreConfig);
        restore.Enabled=doc.HasBackup;restore.Alpha=restore.Enabled?1f:0.44f;
        v.AddSubview(restore);
        var save=Button(doc.Dirty?L("保存 ●","Save •"):L("保存","Save"),new CGRect(x+w-86,top,86,46),SaveConfig,true);
        save.Enabled=doc.Dirty;save.Alpha=save.Enabled?1f:0.48f;v.AddSubview(save);
        string path="config.json";
        var part=doc.Root;
        foreach(int step in configPath){part=part.Children[step];path+="  ›  "+Short(part.Name,24);}
        string detail=message!=""?message:doc.Dirty?
            L("尚未保存，保存后需重启游戏。","Unsaved changes. Restart the game after saving."):path;
        status=Label(detail,new CGRect(x,top+48,w,29),false,doc.Dirty?red:muted);
        v.AddSubview(status);
        scroll=new UIScrollView(new CGRect(x,top+80,w,h-80)){AlwaysBounceVertical=true};
        v.AddSubview(scroll);
        double at=0;
        if(node.Type==JsonTokenType.StartArray&&!node.ContainsSecret){
            scroll.AddSubview(Button(L("编辑整个列表 · JSON","Edit list as JSON"),new CGRect(0,0,206,44),
                ()=>EditValue(configPath.ToArray(),node)));
            at=52;
        }
        if(node.Children.Count==0){
            scroll.AddSubview(Label(L("这里没有配置项。","No settings in this group."),new CGRect(4,at,w-8,44)));
            at+=48;
        }
        if(node.Children.Count>FieldsPerPage){
            var prev=Button(L("上一页","Previous"),new CGRect(0,at,106,44),()=>PageConfig(-1));
            var next=Button(L("下一页","Next"),new CGRect(w-106,at,106,44),()=>PageConfig(1));
            prev.Enabled=configStart>0;next.Enabled=configStart+FieldsPerPage<node.Children.Count;
            scroll.AddSubview(prev);scroll.AddSubview(next);
            scroll.AddSubview(Label($"{configStart+1} – {Math.Min(configStart+FieldsPerPage,node.Children.Count)} / {node.Children.Count}",
                new CGRect(120,at,w-240,44)));
            at+=52;
        }
        for(int i=configStart;i<Math.Min(configStart+FieldsPerPage,node.Children.Count);i++){
            int index=i;
            var field=node.Children[index];
            var route=configPath.Append(index).ToArray();
            var row=new UIView(new CGRect(0,at,w,60)){BackgroundColor=UIColor.White};
            row.Layer.CornerRadius=11;
            double rw=field.Boolean?96:field.Container?122:Math.Min(302,w*0.46);
            string name=Short(field.Name,54);
            row.AddSubview(Label(name,new CGRect(13,4,w-rw-36,29),true));
            row.AddSubview(Label(Kind(field),new CGRect(13,30,w-rw-36,23)));
            bool on=field.Type==JsonTokenType.True;
            string value=field.Container?$"{field.Children.Count}  ›":field.Secret?"••••••":
                field.Boolean?(on?L("开启","On"):L("关闭","Off")):Short(doc.Text(field),36);
            if(value=="")value=L("（空）","(empty)");
            var edit=Button(value,new CGRect(w-rw-8,7,rw,46),()=>{
                configOffset=(double)scroll!.ContentOffset.Y;
                if(field.Container){
                    configParents.Push((configStart,configOffset));configPath.Add(index);
                    configStart=0;configOffset=0;message="";Draw();
                }else if(field.Boolean){
                    try{doc.Set(route,on?"false":"true");message="";Draw();}
                    catch(Exception ex){Notify(ConfigError(ex));}
                }else EditValue(route,field);
            },on);
            edit.AccessibilityLabel=name+" · "+value;
            row.AddSubview(edit);scroll.AddSubview(row);at+=68;
        }
        scroll.ContentSize=new CGSize(w,Math.Max(at+8,h-79));
        scroll.ContentOffset=new CGPoint(0,Math.Clamp(configOffset,0,Math.Max(0,at+8-h+80)));
    }
    void PageConfig(int step){
        configStart+=step*FieldsPerPage;configOffset=0;Draw();
    }
    void EditValue(int[] route,ConfigValue field)
    {
        if(panel==null||config==null)return;
        var doc=config;
        configOffset=(double)(scroll?.ContentOffset.Y??0);
        var cover=new UIView(panel.Bounds){BackgroundColor=UIColor.FromWhiteAlpha(0,0.55f)};
        double left=(double)game!.SafeAreaInsets.Left+14,top=(double)game.SafeAreaInsets.Top+6;
        var card=new UIView(new CGRect(left,top,w,136)){BackgroundColor=UIColor.White};
        card.Layer.CornerRadius=14;
        var heading=Label(Short(field.Name,45)+"  ·  "+Kind(field),new CGRect(12,6,w-203,44),true);
        card.AddSubview(heading);
        string initial=doc.Text(field);
        bool multiline=!field.Secret&&(field.Container||initial.Contains('\n')||initial.Length>100);
        UITextField? single=null;
        UITextView? multi=null;
        void Cancel(){cover.EndEditing(true);cover.RemoveFromSuperview();}
        void Apply(){
            try{
                string text=single?.Text??multi?.Text??"";
                doc.Set(route,text);
                Cancel();message="";Draw();
            }catch(Exception ex){
                heading.Text=ConfigError(ex);heading.Lines=2;heading.TextColor=red;
                heading.Font=UIFont.SystemFontOfSize(13);
            }
        }
        card.AddSubview(Button(L("取消","Cancel"),new CGRect(w-184,6,80,44),Cancel));
        card.AddSubview(Button(L("应用","Apply"),new CGRect(w-97,6,86,44),Apply,true));
        if(multiline){
            multi=new UITextView(new CGRect(10,54,w-20,74)){
                Text=initial,Font=UIFont.SystemFontOfSize(15),TextColor=ink,BackgroundColor=light,
                AutocorrectionType=UITextAutocorrectionType.No,AutocapitalizationType=UITextAutocapitalizationType.None,
                SmartQuotesType=UITextSmartQuotesType.No,SmartDashesType=UITextSmartDashesType.No};
            multi.Layer.CornerRadius=8;card.AddSubview(multi);
        }else{
            single=new UITextField(new CGRect(10,59,w-20,51)){
                SecureTextEntry=field.Secret,Text=initial,Font=UIFont.SystemFontOfSize(16),
                BorderStyle=UITextBorderStyle.RoundedRect,ReturnKeyType=UIReturnKeyType.Done,
                KeyboardType=field.Type==JsonTokenType.Number?UIKeyboardType.NumbersAndPunctuation:UIKeyboardType.Default,
                AutocorrectionType=UITextAutocorrectionType.No,AutocapitalizationType=UITextAutocapitalizationType.None,
                SmartQuotesType=UITextSmartQuotesType.No,SmartDashesType=UITextSmartDashesType.No};
            single.EditingDidEndOnExit+=(_,_)=>Apply();
            card.AddSubview(single);
        }
        cover.AddSubview(card);panel.AddSubview(cover);
        if(single!=null)single.BecomeFirstResponder();else multi!.BecomeFirstResponder();
    }
}
