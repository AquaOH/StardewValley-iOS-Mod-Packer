using System.IO.Compression;
using System.Text.Json;

namespace XLGIOS;

internal sealed record Item(string Id, string Name, string Version, string Path, bool Enabled, string[] Needs)
{
    internal bool IsCore => Id.Equals("XLGIOS.Manager",StringComparison.OrdinalIgnoreCase)
        || Id.Equals("com.deadakj.sdviostouchcontrols", StringComparison.OrdinalIgnoreCase);
}

internal sealed class Library
{
    internal const long MaxZip = 512L << 20;
    const long MaxExpanded = 1536L << 20;
    static readonly StringComparer Compare = StringComparer.OrdinalIgnoreCase;
    readonly string active, disabled, backup;
    internal readonly string Root;
    internal Library(string docs)
    {
        active=Path.Combine(docs,"Mods");
        Root=Path.Combine(docs,"XLGIOS");
        disabled=Path.Combine(Root,"Disabled");
        backup=Path.Combine(Root,"Backup");
        foreach(var d in new[]{active,Root,disabled,backup})
        {
            Directory.CreateDirectory(d);
            NoLink(d);
        }
    }

    internal static void NoLink(string path)
    {
        if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("unsafe");
    }
    internal string ConfigPath(Item mod)
    {
        if(mod.IsCore)throw new InvalidDataException("protected");
        var folder=mod.Enabled?active:disabled;
        NoLink(Root);
        NoLink(folder);
        var current=Read().FirstOrDefault(m=>m.Path==mod.Path&&m.Id==mod.Id&&m.Enabled==mod.Enabled);
        if(current==null||current.IsCore)throw new InvalidDataException("config-changed");
        NoLink(current.Path);
        var matches=Directory.EnumerateFiles(current.Path).Where(f=>Compare.Equals(Path.GetFileName(f),"config.json")).Take(2).ToList();
        if(matches.Count>1)throw new InvalidDataException("config-duplicate");
        return matches.FirstOrDefault()??Path.Combine(current.Path,"config.json");
    }
    static bool Field(JsonElement o,string name,out JsonElement value)
    {
        if(o.ValueKind==JsonValueKind.Object)
            foreach(var p in o.EnumerateObject())
                if(Compare.Equals(name,p.Name)){value=p.Value; return true;}
        value=default;
        return false;
    }
    static string Text(JsonElement obj,string name)=>Field(obj,name,out var v)?v.ToString().Trim():"";
    static string Clean(string rel)
    {
        string[] parts=rel.Replace('\\','/').Split('/');
        if(parts.Length>40 || parts.Any(p=>p.Length==0 || p.Length>240 || p=="." || p==".." ||
                    p.Contains(':') || p.Any(char.IsControl) || p.EndsWith(' ') || p.EndsWith('.')))
            throw new InvalidDataException("unsafe");
        return string.Join("/",parts);
    }
    static Item Parse(string dir,bool enabled)
    {
        var path=Path.Combine(dir,"manifest.json");
        NoLink(path);
        if(new FileInfo(path).Length>1024*1024) throw new InvalidDataException("manifest");
        using var json=JsonDocument.Parse(File.ReadAllText(path),new JsonDocumentOptions{
            AllowTrailingCommas=true, CommentHandling=JsonCommentHandling.Skip});
        var o=json.RootElement;
        string uid=Text(o,"UniqueID"), name=Text(o,"Name"), ver=Text(o,"Version"), dll=Text(o,"EntryDll");
        if(uid.Length is 0 or >256 || name.Length==0 || ver.Length==0) throw new InvalidDataException("manifest");
        var needs=new HashSet<string>(Compare);
        if(Field(o,"ContentPackFor",out var cp) && Text(cp,"UniqueID") is {Length:>0} id) needs.Add(id);
        if(dll.Length>0)
        {
            string entry=Path.Combine(dir,Clean(dll));
            if(!File.Exists(entry)) throw new InvalidDataException("entry");
            NoLink(entry);
        }
        else if(needs.Count==0) throw new InvalidDataException("manifest");
        if(Field(o,"Dependencies",out var deps) && deps.ValueKind==JsonValueKind.Array)
            foreach(var d in deps.EnumerateArray())
                if(!Compare.Equals(Text(d,"IsRequired"),"false") && Text(d,"UniqueID") is {Length:>0} key) needs.Add(key);
        return new Item(uid,name,ver,dir,enabled,needs.ToArray());
    }

    static IEnumerable<string> Folders(string dir)
    {
        foreach(var d in Directory.EnumerateDirectories(dir))
        {
            if(Path.GetFileName(d).StartsWith('.') || Path.GetFileName(d)=="__MACOSX" ||
               File.GetAttributes(d).HasFlag(FileAttributes.ReparsePoint)) continue;
            if(File.Exists(Path.Combine(d,"manifest.json"))) yield return d;
            else foreach(var sub in Folders(d)) yield return sub;
        }
    }
    internal int Invalid {get; private set;}
    internal List<Item> Read()
    {
        Invalid=0;
        var list=new List<Item>();
        foreach(var root in new[]{active,disabled})
            foreach(var dir in Folders(root))
                try{list.Add(Parse(dir,root==active));}
                catch(Exception ex) when(ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException){Invalid++;}
        return list.OrderBy(m=>m.IsCore).ThenBy(m=>m.Name,Compare).ToList();
    }
    internal static string[] Missing(Item m,IEnumerable<Item> list) =>
        m.Needs.Where(id=>!list.Any(x=>x.Enabled&&Compare.Equals(x.Id,id))).ToArray();

    internal List<Item> Backups()
    {
        var list=new List<Item>();
        foreach(var dir in Folders(backup)){
            try{list.Add(Parse(dir,false));}
            catch(Exception ex) when(ex is InvalidDataException or JsonException or IOException or UnauthorizedAccessException){}
        }
        return list;
    }

    internal void Restore(Item previous)
    {
        var item=Backups().SingleOrDefault(x=>x.Id==previous.Id && x.Path==previous.Path);
        if(item==null || item.IsCore)throw new InvalidDataException("protected");
        var list=Read();
        string dest=Path.Combine(disabled,Path.GetFileName(item.Path));
        if(Directory.Exists(dest) || list.Any(m=>Compare.Equals(m.Id,item.Id)))throw new InvalidDataException("duplicate");
        Directory.Move(item.Path,dest);
    }

    internal void Change(Item old,bool remove=false)
    {
        var list=Read();
        var m=list.FirstOrDefault(x=>x.Path==old.Path && x.Id==old.Id && x.Enabled==old.Enabled);
        if(m==null || m.IsCore) throw new InvalidDataException("protected");
        if(m.Enabled && list.Any(x=>x.Enabled && x.Needs.Contains(m.Id,Compare)))
            throw new InvalidDataException("required");
        if(!remove && !m.Enabled)
        {
            if(Missing(m,list).Length>0) throw new InvalidDataException("missing");
            if(list.Any(x=>x.Enabled && Compare.Equals(x.Id,m.Id))) throw new InvalidDataException("duplicate");
        }
        string root=remove?Path.Combine(backup,Guid.NewGuid().ToString("N")):m.Enabled?disabled:active;
        Directory.CreateDirectory(root);
        NoLink(root);
        string dest=Path.Combine(root,Path.GetFileName(m.Path));
        if(Directory.Exists(dest)) throw new InvalidDataException("duplicate");
        Directory.Move(m.Path,dest);
    }

    static void Extract(string path,string stage)
    {
        if(new FileInfo(path).Length>MaxZip) throw new InvalidDataException("size");
        using var zip=ZipFile.OpenRead(path);
        if(zip.Entries.Count>30000) throw new InvalidDataException("size");
        long total=0,actual=0;
        var paths=new HashSet<string>(Compare);
        var buffer=new byte[81920];
        foreach(var e in zip.Entries)
        {
            var raw=e.FullName.Replace('\\','/');
            if(raw.StartsWith("__MACOSX/") || raw.EndsWith("/.DS_Store")) continue;
            var clean=Clean(raw.TrimEnd('/'));
            if(((e.ExternalAttributes>>16)&0xf000)==0xa000 || !paths.Add(clean.Normalize()))
                throw new InvalidDataException("unsafe");
            if(raw.EndsWith('/')) continue;
            if(e.Length<0 || e.Length>MaxExpanded-total) throw new InvalidDataException("size");
            total+=e.Length;
            var output=Path.Combine(stage,clean);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            using var src=e.Open();
            using var dest=new FileStream(output,FileMode.CreateNew,FileAccess.Write);
            int n;
            while((n=src.Read(buffer,0,buffer.Length))>0)
            {
                actual+=n;
                if(actual>MaxExpanded) throw new InvalidDataException("size");
                dest.Write(buffer,0,n);
            }
            if(dest.Length!=e.Length) throw new InvalidDataException("archive");
        }
    }
    internal List<Item> Install(string path)
    {
        string stage=Path.Combine(Root,".install-"+Guid.NewGuid().ToString("N"));
        var moved=new List<(string From,string To)>();
        Directory.CreateDirectory(stage);
        try
        {
            string input=Path.Combine(stage,"Imported");
            Directory.CreateDirectory(input);
            Extract(path,input);
            var ids=Read().Select(x=>x.Id).ToHashSet(Compare);
            var folders=new HashSet<string>(Compare){"XLGIOS.Manager","SDViOSTouchControls"};
            var pending=new List<Item>();
            foreach(string folder in Folders(stage))
            {
                var item=Parse(folder,true);
                if(item.IsCore) throw new InvalidDataException("protected");
                if(!ids.Add(item.Id)) throw new InvalidDataException("duplicate");
                var name=folder==input?"Mod-"+Guid.NewGuid().ToString("N")[..10]:Path.GetFileName(folder);
                var target=Path.Combine(active,name);
                if(!folders.Add(name)||Directory.Exists(target)||Directory.Exists(Path.Combine(disabled,name)))
                    throw new InvalidDataException("duplicate");
                pending.Add(item with {Path=target});
                moved.Add((folder,target));
            }
            if(moved.Count==0) throw new InvalidDataException("manifest");
            int installed=0;
            try
            {
                foreach(var m in moved){Directory.Move(m.From,m.To); installed++;}
                return pending;
            }
            catch
            {
                foreach(var m in moved.Take(installed).Reverse()) Directory.Move(m.To,m.From);
                throw;
            }
        }
        finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
}
