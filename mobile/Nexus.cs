using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace XLGIOS;

internal sealed record Link(int Mod,int File,string Auth,string UserId="",long Expires=0)
{
    internal string Page=>$"https://www.nexusmods.com/stardewvalley/mods/{Mod}?tab=files";
    internal string Approval(int file)=>file>0 && (File==0 || file==File)
        ?Page+$"&file_id={file}&nmm=1":throw new InvalidDataException("link");
    internal void Check(string uid){
        if(Expires>0 && Expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds())throw new InvalidDataException("expired");
        if(UserId.Length>0&&uid.Length>0&&UserId!=uid)throw new InvalidDataException("account");
    }
    internal static Link Parse(string raw)
    {
        string input=raw.Trim();
        if(input.Length>4096 || input.Any(char.IsControl) || input.Contains('\\')) throw new InvalidDataException("link");
        if(input.StartsWith("www.nexusmods.com/")||input.StartsWith("nexusmods.com/")) input="https://"+input;
        if(!Uri.TryCreate(input,UriKind.Absolute,out var uri) || uri.UserInfo!="" || !uri.IsDefaultPort)
            throw new InvalidDataException("link");
        bool nxm=uri.Scheme=="nxm" && uri.Host=="stardewvalley";
        if(!nxm && !(uri.Scheme=="https" && uri.Host is "www.nexusmods.com" or "nexusmods.com"))
            throw new InvalidDataException("link");
        var match=Regex.Match(uri.AbsolutePath,nxm?@"^/mods/([0-9]+)/files/([0-9]+)/?$":@"^/stardewvalley/mods/([0-9]+)(?:/files)?/?$",RegexOptions.IgnoreCase);
        if(!match.Success||!int.TryParse(match.Groups[1].Value,out var mod)||mod<1) throw new InvalidDataException("link");
        var q=new Dictionary<string,string>();
        foreach(var p in uri.Query.TrimStart('?').Split('&')){
            var pair=p.Split('=',2);
            if(pair.Length==2 && !q.TryAdd(pair[0],Uri.UnescapeDataString(pair[1])))throw new InvalidDataException("link");
        }
        string? fid=nxm?match.Groups[2].Value:q.GetValueOrDefault("file_id");
        int file=0;
        if(fid!=null && (!int.TryParse(fid,out file)||file<1)) throw new InvalidDataException("link");
        string auth="",uid=nxm?q.GetValueOrDefault("user_id")??"":"";
        if(uid.Length>0 && !Regex.IsMatch(uid,@"^[0-9]{1,20}$"))throw new InvalidDataException("link");
        long expiry=0;
        if(nxm && (q.ContainsKey("key")||q.ContainsKey("expires"))){
            if(string.IsNullOrEmpty(q.GetValueOrDefault("key")) || !long.TryParse(q.GetValueOrDefault("expires"),out long exp)
                || exp<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()) throw new InvalidDataException("expired");
            if(!Regex.IsMatch(q["key"],@"^[a-zA-Z0-9_~+/=.-]{1,1024}$"))throw new InvalidDataException("link");
            auth="?key="+Uri.EscapeDataString(q["key"])+"&expires="+exp;expiry=exp;
        }
        return new(mod,file,auth,uid,expiry);
    }
}
internal sealed record RemoteFile(int Id,string Name);
internal sealed record Account(string Name,bool Premium,string Id);
internal sealed class Nexus
{
    const string Api="https://api.nexusmods.com/v1/";
    const string Game="games/stardewvalley/mods/";
    readonly HttpClient http;
    string key="";
    internal Account? User {get;private set;}
    internal Nexus(HttpMessageHandler? handler=null)
    {
        http=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
            {Timeout=TimeSpan.FromSeconds(50)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("XLGIOS/1.2.0");
    }
    internal void Logout(){key="";User=null;}
    async Task<JsonElement> Request(string path,string? candidate=null)
    {
        var secret=candidate??key;
        if(!Regex.IsMatch(secret,@"^[!-~]{6,1024}$")) throw new InvalidDataException("login");
        using var req=new HttpRequestMessage(HttpMethod.Get,Api+path);
        req.Headers.Add("apikey",secret);
        req.Headers.Add("Application-Name","XLGIOS");
        req.Headers.Add("Application-Version","1.2.0");
        using var resp=await http.SendAsync(req).ConfigureAwait(false);
        if(!resp.IsSuccessStatusCode)
            throw new InvalidDataException((int)resp.StatusCode switch{401=>"login",403=>"permission",410=>"expired",429=>"limit",_=>"network"});
        using var json=JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
        return json.RootElement.Clone();
    }
    internal async Task Login(string secret)
    {
        var data=await Request("users/validate.json",secret.Trim()).ConfigureAwait(false);
        if(!data.TryGetProperty("name",out var name) || string.IsNullOrWhiteSpace(name.GetString()))
            throw new InvalidDataException("login");
        key=secret.Trim();
        User=new Account(name.GetString()!,data.TryGetProperty("is_premium",out var p)&&p.ValueKind==JsonValueKind.True,
            data.TryGetProperty("user_id",out var id)?id.ToString():"");
    }
    internal async Task<List<RemoteFile>> Lookup(Link link)
    {
        var json=await Request($"{Game}{link.Mod}/files.json").ConfigureAwait(false);
        var list=new List<RemoteFile>();
        foreach(var f in json.GetProperty("files").EnumerateArray())
        {
            int id=f.GetProperty("file_id").GetInt32();
            int category=f.TryGetProperty("category_id",out var cat)&&cat.ValueKind==JsonValueKind.Number?cat.GetInt32():0;
            if((link.File!=0 && link.File!=id)|| category is 6 or 7 || (category==4&&link.File==0))continue;
            string name=f.GetProperty("name").ToString()+" · "+f.GetProperty("version").ToString();
            list.Add(new RemoteFile(id,name));
        }
        return list;
    }
    internal async Task<string> Download(Link link,int file,string cache)
    {
        link.Check(User?.Id??"");
        if(file<=0 || (link.File!=0 && link.File!=file))throw new InvalidDataException("link");
        var json=await Request($"{Game}{link.Mod}/files/{file}/download_link.json{link.Auth}").ConfigureAwait(false);
        if(json.GetArrayLength()==0)throw new InvalidDataException("permission");
        var url=new Uri(json[0].GetProperty("URI").GetString()!);
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(6));
        var ct=timeout.Token;
        for(int i=0;i<4;i++){
            if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo!="" ||
               !Regex.IsMatch(url.Host,@"^([a-z0-9-]+\.)*(nexus-cdn\.com|nexusmods\.com|nexusmods\.net)$"))
                throw new InvalidDataException("network");
            using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)response.StatusCode is >=300 and <400 && response.Headers.Location!=null){
                url=new Uri(url,response.Headers.Location);
                continue;
            }
            if(!response.IsSuccessStatusCode)throw new InvalidDataException("network");
            if(response.Content.Headers.ContentLength>Library.MaxZip)throw new InvalidDataException("size");
            var path=Path.Combine(cache,Guid.NewGuid().ToString("N")+".zip");
            try{
                using var src=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
                byte[] bytes=new byte[81920];
                int n;
                while((n=await src.ReadAsync(bytes,ct).ConfigureAwait(false))>0){
                    if(dest.Length+n>Library.MaxZip)throw new InvalidDataException("size");
                    await dest.WriteAsync(bytes.AsMemory(0,n),ct).ConfigureAwait(false);
                }
                return path;
            }catch{File.Delete(path);throw;}
        }
        throw new InvalidDataException("network");
    }
}
