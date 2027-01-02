using System.Reflection;
using System.Text.Json;
using CoreGraphics;
using UIKit;

namespace XLGIOS;

internal static class HookStatus
{
    static MethodInfo? method;
    static string previous="";
    internal static string[] Read()
    {
        method??=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name=="XlgBridge")
            ?.GetType("XlgBridge.Dispatch")?.GetMethod("Report");
        return method?.Invoke(null,null) as string[]??[];
    }
    internal static void Trace(Action<string> log)
    {
        var rows=Read();
        var value=string.Join("; ",rows.GroupBy(r=>r.Split('\t')[0]).Select(g=>g.Key+" "+
            string.Join(", ",g.GroupBy(r=>r.Split('\t')[^1].Split(' ')[0]).Select(x=>x.Key+"="+x.Count()))));
        if(value==previous)return;
        var first=previous.Length==0;
        previous=value;
        log("Harmony bridge "+value);
        foreach(var line in rows.Where(r=>r.Contains("\terror ")||first&&r.Contains("\tskip ")).Take(30))log("Harmony "+line);
    }
}

internal sealed partial class ManagerView
{
    void Compatibility()
    {
        var rows=HookStatus.Read();
        string[] names={"ready","ran","skip","error","removed","LAN"};
        string[] labels=zh?["已注册","已执行","跳过","异常","已撤销","联机专用"]:["Ready","Ran","Skipped","Error","Removed","LAN"];
        Line(L("本次启动的补丁记录 · 安装或更新后请重启","Current session · Restart after installing or updating"),true);
        Line(L("未挂接的目标需重新打包。注册成功不代表功能已验证。","Rebuild for missing targets. Registration alone does not verify behavior."));
        foreach(var item in library.Read().Where(m=>!m.IsCore)){
            Line(item.Name+"  ·  "+item.Version,true);
            if(!item.Enabled){Line(L("已停用","Disabled"));continue;}
            try {
                var path=Directory.EnumerateFiles(item.Path).First(p=>Path.GetFileName(p).Equals("manifest.json",StringComparison.OrdinalIgnoreCase));
                Library.NoLink(path);
                using var json=JsonDocument.Parse(File.ReadAllText(path),new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
                var entry=json.RootElement.EnumerateObject().FirstOrDefault(p=>p.Name.Equals("EntryDll",StringComparison.OrdinalIgnoreCase)).Value;
                if(entry.ValueKind!=JsonValueKind.String){Line(L("内容包 · 取决于前置","Content pack · Check its framework"));continue;}
                var id=Path.GetFileNameWithoutExtension(entry.GetString());
                var group=rows.Where(r=>r.StartsWith(id+"\t",StringComparison.OrdinalIgnoreCase)).Select(r=>r.Split('\t')).ToList();
                if(group.Count==0){
                    var a=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name==id);
                    Line(a==null?L("未加载或需重启","Not loaded or restart required"):
                        a.GetReferencedAssemblies().Any(n=>n.Name=="0Harmony")?L("引用 Harmony，未观察到注册","Harmony referenced, no registrations observed"):
                        L("入口未直接引用 Harmony","No direct Harmony reference in entry DLL"));
                    continue;
                }
                Line(string.Join("  ·  ",Enumerable.Range(0,names.Length).Select(i=>(i,n:group.Count(r=>r[^1].Split(' ')[0]==names[i])))
                    .Where(x=>x.n>0).Select(x=>labels[x.i]+" "+x.n)));
                foreach(var row in group.OrderByDescending(r=>r[^1].StartsWith("error")||r[^1].StartsWith("skip"))){
                    int i=Array.IndexOf(names,row[^1].Split(' ')[0]);
                    var text=(i<0?row[^1]:labels[i]+row[^1][names[i].Length..])+"  ·  "+row[1].Split(" #")[0];
                    var label=Label(text,new CGRect(6,y,w-12,38),false,i is 2 or 3?red:i==1?green:muted);
                    label.Lines=2;scroll!.AddSubview(label);y+=40;
                }
            } catch {Line(L("清单无法读取，未验证","Manifest unreadable, unverified"));}
        }
    }
}
