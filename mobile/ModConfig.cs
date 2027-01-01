using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace XLGIOS;

// Offsets are in the original UTF-8 buffer, including any BOM. Replace only
// the edited token so unrelated numbers, comments and whitespace survive.
internal sealed class ConfigValue
{
    internal readonly string Name;
    internal readonly JsonTokenType Type;
    internal readonly int Start;
    internal int End;
    internal readonly List<ConfigValue> Children=new();
    internal bool Container=>Type is JsonTokenType.StartObject or JsonTokenType.StartArray;
    internal bool Boolean=>Type is JsonTokenType.True or JsonTokenType.False;
    internal bool Secret {get;}
    internal bool ContainsSecret=>Secret||Children.Any(child=>child.ContainsSecret);
    internal ConfigValue(string name,JsonTokenType type,int start,bool parentSecret)
    {
        Name=name;Type=type;Start=start;
        string key=name.Replace("_","").Replace("-","").Replace(" ","").ToLowerInvariant();
        Secret=parentSecret||key.Contains("password")||key.Contains("secret")||key.Contains("token")||
            key.Contains("apikey")||key.Contains("credential")||key.Contains("cookie")||key.Contains("privatekey");
    }
}

internal sealed class ModConfig
{
    const int MaxBytes=1024*1024;
    static readonly UTF8Encoding Utf8=new(false,true);
    static readonly JsonReaderOptions Options=new(){AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip,MaxDepth=48};
    readonly Library library;
    readonly Item item;
    readonly string path,backup;
    byte[] original,draft;
    internal ConfigValue Root {get;private set;}
    internal string Name=>item.Name;
    internal bool Dirty=>!original.AsSpan().SequenceEqual(draft);
    internal bool HasBackup=>File.Exists(backup);

    internal ModConfig(Library owner,Item mod)
    {
        library=owner;item=mod;
        path=owner.ConfigPath(mod);
        var key=Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(mod.Id.ToUpperInvariant())));
        backup=Path.Combine(owner.Root,"ConfigBackups",key+".json");
        original=draft=Read(path);
        Root=Parse(draft);
    }
    static byte[] Read(string file)
    {
        if(!File.Exists(file))throw new InvalidDataException("config-missing");
        Library.NoLink(file);
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>MaxBytes)throw new InvalidDataException("config-size");
        byte[] data=new byte[(int)stream.Length];
        stream.ReadExactly(data);
        return data;
    }
    static ConfigValue Parse(byte[] data)
    {
        if(data.Length>MaxBytes)throw new InvalidDataException("config-size");
        try{Utf8.GetCharCount(data);}catch(DecoderFallbackException e){throw new InvalidDataException("config-json",e);}
        int offset=data.AsSpan().StartsWith(Encoding.UTF8.Preamble)?3:0;
        var reader=new Utf8JsonReader(data.AsSpan(offset),Options);
        int count=0;
        try{
            if(!reader.Read()||reader.TokenType!=JsonTokenType.StartObject)throw new InvalidDataException("config-json");
            var root=ReadNode(ref reader,"",offset,false,ref count);
            if(reader.Read())throw new InvalidDataException("config-json");
            return root;
        }catch(Exception e)when(e is JsonException or InvalidOperationException){
            throw new InvalidDataException("config-json",e);
        }
    }
    static ConfigValue ReadNode(ref Utf8JsonReader reader,string name,int offset,bool secret,ref int count)
    {
        if(++count>20000)throw new InvalidDataException("config-size");
        var node=new ConfigValue(name,reader.TokenType,offset+(int)reader.TokenStartIndex,secret);
        if(node.Container){
            bool obj=node.Type==JsonTokenType.StartObject;
            var names=obj?new HashSet<string>(StringComparer.Ordinal):null;
            while(true){
                if(!reader.Read())throw new InvalidDataException("config-json");
                if(reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray)break;
                string key;
                if(obj){
                    key=reader.GetString()!;
                    if(!names!.Add(key)||!reader.Read())throw new InvalidDataException("config-json");
                }else key=$"[{node.Children.Count}]";
                node.Children.Add(ReadNode(ref reader,key,offset,node.Secret,ref count));
            }
        }else if(node.Type==JsonTokenType.String)reader.GetString();
        node.End=offset+(int)reader.BytesConsumed;
        return node;
    }

    internal ConfigValue At(IEnumerable<int> indices)
    {
        var entry=Root;
        foreach(var i in indices)entry=entry.Children[i];
        return entry;
    }
    internal string Text(ConfigValue node)
    {
        var bytes=draft.AsSpan(node.Start,node.End-node.Start);
        if(node.Type!=JsonTokenType.String)return Utf8.GetString(bytes);
        var reader=new Utf8JsonReader(bytes);
        reader.Read();
        return reader.GetString()!;
    }
    internal void Set(IReadOnlyList<int> indices,string value)
    {
        if(indices.Count==0)throw new InvalidDataException("config-type");
        var entry=At(indices);
        if(value==Text(entry))return;
        if(value.Length>MaxBytes)throw new InvalidDataException("config-size");
        byte[] replacement;
        if(entry.Type==JsonTokenType.String){
            using var stream=new MemoryStream();
            using(var writer=new Utf8JsonWriter(stream))writer.WriteStringValue(value);
            replacement=stream.ToArray();
        }else{
            replacement=Utf8.GetBytes(value.Trim());
            try{
                var r=new Utf8JsonReader(replacement,Options);
                if(!r.Read())throw new InvalidDataException("config-type");
                bool isToggle=entry.Boolean&&r.TokenType is JsonTokenType.True or JsonTokenType.False;
                if(r.TokenType!=entry.Type&&!isToggle&&entry.Type!=JsonTokenType.Null)
                    throw new InvalidDataException("config-type");
                r.Skip();
                if(r.Read())throw new InvalidDataException("config-type");
            }catch(JsonException ex){throw new InvalidDataException("config-type",ex);}
        }
        int length=draft.Length-(entry.End-entry.Start)+replacement.Length;
        if(length>MaxBytes)throw new InvalidDataException("config-size");
        var next=new byte[length];
        draft.AsSpan(0,entry.Start).CopyTo(next);
        replacement.CopyTo(next,entry.Start);
        draft.AsSpan(entry.End).CopyTo(next.AsSpan(entry.Start+replacement.Length));
        var root=Parse(next);
        draft=next;Root=root;
    }
    internal void Restore()
    {
        CheckBackupFolder(false);
        var previous=Read(backup);
        var root=Parse(previous);
        draft=previous;Root=root;
    }
    void CheckBackupFolder(bool create)
    {
        Library.NoLink(library.Root);
        string dir=Path.GetDirectoryName(backup)!;
        if(create)Directory.CreateDirectory(dir);
        Library.NoLink(dir);
        if(File.Exists(backup))Library.NoLink(backup);
    }
    void VerifyUnchanged()
    {
        if(library.ConfigPath(item)!=path||!File.Exists(path)||!original.AsSpan().SequenceEqual(Read(path)))
            throw new InvalidDataException("config-changed");
    }
    static void Write(string file,byte[] data,Action? beforeReplace=null)
    {
        string temp=Path.Combine(Path.GetDirectoryName(file)!,".config-"+Guid.NewGuid().ToString("N")+".tmp");
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(data);stream.Flush(true);
            }
            beforeReplace?.Invoke();
            File.Move(temp,file,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal void Save()
    {
        if(!Dirty)return;
        VerifyUnchanged();
        CheckBackupFolder(true);
        Write(backup,original);
        Write(path,draft,VerifyUnchanged);
        original=draft;
    }
}
