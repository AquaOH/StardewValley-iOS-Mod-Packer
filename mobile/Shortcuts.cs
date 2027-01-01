using System.Text.Json;
using System.Text.RegularExpressions;

namespace XLGIOS;

internal sealed record Shortcut(string Name,string Chord,string Source="");

internal sealed class ShortcutCatalog
{
    readonly Func<string,string?> canonical;
    readonly string file;
    internal List<Shortcut> Manual {get;}=new();
    internal List<Shortcut> Auto {get;}=new();
    internal HashSet<string> Hidden {get;}=new(StringComparer.OrdinalIgnoreCase);
    internal int Skipped {get;private set;}

    internal ShortcutCatalog(string root,Func<string,string?> key)
    {
        canonical=key;
        file=Path.Combine(root,"shortcuts.json");
        if(!File.Exists(file))return;
        Check(file);
        using var doc=JsonDocument.Parse(File.ReadAllText(file));
        if(doc.RootElement.TryGetProperty("manual",out var entries))
            foreach(var item in entries.EnumerateArray()){
                var chord=Parse(item.GetProperty("chord").GetString());
                var name=item.GetProperty("name").GetString()??"";
                if(chord!=null)Manual.Add(new(name,chord));
            }
        if(doc.RootElement.TryGetProperty("hidden",out var hidden))
            foreach(var item in hidden.EnumerateArray())
                if(item.GetString() is string chord)Hidden.Add(chord);
    }
    static void Check(string path)
    {
        if(new FileInfo(path).Length>1024*1024||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("unsafe");
    }
    internal string? Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>96)return null;
        var keys=new List<string>();
        foreach(string part in text.Split('+',StringSplitOptions.TrimEntries)){
            if(part.Length==0||part.Length>32||!part.All(char.IsAsciiLetterOrDigit))return null;
            var name=part.ToLowerInvariant() switch{
                "ctrl" or "control" or "lctrl"=>"LeftControl","shift"=>"LeftShift","alt"=>"LeftAlt",
                "esc"=>"Escape","return"=>"Enter","pgup"=>"PageUp","pgdn"=>"PageDown",
                _ when part.Length==1&&char.IsAsciiDigit(part[0])=>"D"+part,
                _=>part
            };
            var valid=canonical(name);
            if(valid==null||valid=="None"||keys.Contains(valid)||keys.Count>=4)return null;
            keys.Add(valid);
        }
        return string.Join(" + ",keys);
    }
    internal void Scan(IEnumerable<Item> items)
    {
        Auto.Clear();Skipped=0;
        foreach(var item in items.Where(m=>m.Enabled&&!m.IsCore)){
            var path=Path.Combine(item.Path,"config.json");
            if(!File.Exists(path))continue;
            try{
                Check(path);
                using var doc=JsonDocument.Parse(File.ReadAllText(path),new JsonDocumentOptions{
                    AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip,MaxDepth=28});
                Walk(doc.RootElement,item.Name,"",false);
            }catch(Exception ex)when(ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException){Skipped++;}
        }
    }
    static readonly Regex Sensitive=new("password|api.?key|secret|cookie|auth|user.?id|access.?key|token|private|credential",RegexOptions.IgnoreCase);
    static readonly Regex Binding=new(@"(key(s|binds?|bindings?)?|hotkeys?|bindings?|binds?|buttons?|controls?|shortcuts?|keymap|input|toggle|openmenu)$|^(Keybind|HotKey|Shortcut|ButtonTo|Toggle)",RegexOptions.IgnoreCase);
    void Walk(JsonElement node,string source,string label,bool binding)
    {
        if(Auto.Count>=128)return;
        if(node.ValueKind==JsonValueKind.Object){
            foreach(var field in node.EnumerateObject()){
                if(Sensitive.IsMatch(field.Name)||field.Name.Length>72)continue;
                Walk(field.Value,source,field.Name,binding||Binding.IsMatch(field.Name));
            }
        }else if(node.ValueKind==JsonValueKind.Array){
            foreach(var value in node.EnumerateArray())Walk(value,source,label,binding);
        }else if(binding&&node.ValueKind==JsonValueKind.String){
            string value=node.GetString()??"";
            if(value.Length>256)return;
            foreach(string alternative in value.Split(',')){
                var chord=Parse(alternative);
                if(chord==null)continue;
                int index=Auto.FindIndex(h=>h.Chord==chord);
                if(index<0)Auto.Add(new(label,chord,source));
                else if(!Auto[index].Source.Contains(source,StringComparison.OrdinalIgnoreCase))
                    Auto[index]=Auto[index] with { Source=Auto[index].Source+" / "+source };
            }
        }
    }
    internal void Add(string name,string text)
    {
        var chord=Parse(text)??throw new InvalidDataException("key");
        if(Manual.Any(x=>x.Chord==chord))throw new InvalidDataException("duplicate-key");
        name=name.Trim();
        if(name.Length>40||name.Any(char.IsControl)||Manual.Count>=64)throw new InvalidDataException("length");
        Manual.Add(new(name.Length==0?chord:name,chord));
        try{Save();}catch{Manual.RemoveAt(Manual.Count-1);throw;}
    }
    internal void Remove(Shortcut shortcut)
    {
        int index=Manual.IndexOf(shortcut);
        if(index<0)return;
        Manual.RemoveAt(index);
        try{Save();}catch{Manual.Insert(index,shortcut);throw;}
    }
    internal void Toggle(Shortcut shortcut)
    {
        bool add=Hidden.Add(shortcut.Chord);
        if(!add)Hidden.Remove(shortcut.Chord);
        try{Save();}catch{if(add)Hidden.Remove(shortcut.Chord);else Hidden.Add(shortcut.Chord);throw;}
    }
    void Save()
    {
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
            using(var writer=new Utf8JsonWriter(stream)){
                writer.WriteStartObject();writer.WriteStartArray("manual");
                foreach(var row in Manual){
                    writer.WriteStartObject();writer.WriteString("name",row.Name);
                    writer.WriteString("chord",row.Chord);writer.WriteEndObject();
                }
                writer.WriteEndArray();writer.WriteStartArray("hidden");
                foreach(string chord in Hidden)writer.WriteStringValue(chord);
                writer.WriteEndArray();writer.WriteEndObject();
            }
            File.Move(tmp,file,true);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
