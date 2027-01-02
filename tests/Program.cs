using XLGIOS;
using System.IO.Compression;
using System.Text;
using System.Net;
using System.Text.Json;
static void Check(bool valid){if(!valid)throw new Exception("check failed");}
static void Throws(string reason,Action act){
    try{act();}catch(InvalidDataException ex) when(ex.Message==reason){return;}
    throw new Exception("Expected "+reason);
}
var lan = new LanCodec();
var plain = new byte[]{1,2,3};
Check(ReferenceEquals(plain,lan.CompressAbove(plain,4)));
using(var stream = new MemoryStream(plain)){
    stream.Position=1;
    Check(!lan.TryDecompressStream(stream,out _) && stream.Position==1);
}
var random = new Random(42);
foreach(int size in new[]{0,1,14,15,16,270,65536,1000000}){
    var payload=new byte[size];
    random.NextBytes(payload);
    for(int i=size/2;i<size;i++)payload[i]=42;
    var packet=lan.CompressAbove(payload,0);
    Check(packet[0]==127 && lan.DecompressBytes(packet).SequenceEqual(payload));
    using var stream=new MemoryStream(packet.Concat(plain).ToArray());
    Check(lan.TryDecompressStream(stream,out var decoded) && decoded.SequenceEqual(payload));
    Check(stream.Position==packet.Length);
    Throws("Invalid LAN packet",()=>lan.DecompressBytes(packet[..^1]));
}
Throws("Invalid LAN packet",()=>lan.DecompressBytes(new byte[]{127,3,0,0,0,4,0,0,0,0,0,0}));
var root=Directory.CreateTempSubdirectory("xlg-ios-check-");
try{
    var pad=new PadInput<int>();
    var keys=new List<int>();
    pad.Down(1);pad.Down(1);pad.Down(2);pad.Up(1);
    pad.Tick(keys.Add);Check(keys.Order().SequenceEqual(new[]{1,2}));
    keys.Clear();pad.Tick(keys.Add);Check(keys.SequenceEqual(new[]{2}));
    pad.Up(2);pad.Down(3);pad.Cancel(3);Check(!pad.Active);
    pad.Down(1);pad.Clear();Check(!pad.Active);
    Check(PadInput<int>.Slot(0,-1)==11&&PadInput<int>.Slot(11,1)==0);
    Console.WriteLine("PASS: quick taps, held keys, simultaneous presses, cancellation, reset and item cycling.");
    Check(FieldLayout.Fit(404,92,150,34,56,4,756,340)==(329d,75d,150d,34d));
    Check(FieldLayout.Fit(404,230,150,34,56,4,756,147)==(329d,113d,150d,34d));
    Check(FieldLayout.Fit(25,5,62,26,56,4,756,147)==(56d,4d,112d,32d));
    Check(FieldLayout.Fit(785,100,164,48,56,4,756,147)==(592d,76d,164d,48d));
    Console.WriteLine("PASS: inline text position, keyboard clearance and safe-area margins.");
    Check(ColorInput.DragValue(-2,128)==0&&ColorInput.DragValue(129,128)==100);
    Check(ColorInput.DragValue(64,128)==50&&ColorInput.DragValue(32,128)==25);
    Check(ColorInput.Step(67,-1,0)==66&&ColorInput.Step(67,1,0)==68);
    Check(ColorInput.Step(67,-1,1300)==64&&ColorInput.Step(99,1,1300)==100);
    Check(ColorInput.Step(1,-1,1300)==0&&ColorInput.Step(0,-1,0)==0);
    Console.WriteLine("PASS: slider taps, drag endpoints, hold acceleration and clamping.");
    var tools=new ToolSelection();
    tools.Request(11,null,1,100);
    Check(tools.Target(100)==0);
    tools.Request(11,null,1,105);
    Check(tools.Target(106)==1);
    tools.Request(11,8,0,110);
    Check(tools.Target(111)==8&&tools.Target(1360)==-1);
    tools.Request(0,null,-1,2000);
    Check(tools.Target(2001)==11);
    tools.Clear();
    Check(tools.Target(2002)==-1);
    Check(ToolSelection.Lift(21,1125,375,1)==87);
    Check(ToolSelection.Lift(21,1125,375,1.25)==70);
    Check(ToolSelection.Lift(0,1125,375,1)==81);
    Console.WriteLine("PASS: tool tap, rapid L/R, pending selection, expiry, reset, scaled iPhone insets.");
    var lib=new Library(root.FullName);
    Check(DialogueChoice.Move(0,2,2)==1&&DialogueChoice.Move(1,2,0)==0);
    Check(DialogueChoice.Move(0,2,0)==0&&DialogueChoice.Move(1,2,2)==1);
    Check(DialogueChoice.CanConfirm(1,2,1)&&DialogueChoice.CanConfirm(0,2,0));
    Check(!DialogueChoice.CanConfirm(-1,2,-1)&&!DialogueChoice.CanConfirm(1,2,0)&&!DialogueChoice.CanConfirm(2,2,2));
    var fishingKeys=new PadInput<string>();
    fishingKeys.Down("A");int presses=0;
    for(int tick=0;tick<60;tick++)fishingKeys.Tick(k=>presses++);
    fishingKeys.Up("A");fishingKeys.Tick(k=>presses++);
    Check(presses==60&&!fishingKeys.Active);
    Console.WriteLine("PASS: dialogue response bounds, mismatched selection and sustained fishing input.");
    for(int bits=0;bits<32;bits++)
        Check(SkipPolicy.CanSkipEvent((bits&1)!=0,(bits&2)!=0,(bits&4)!=0,(bits&8)!=0,(bits&16)!=0)==(bits==3));
    var scene=new object();
    Check(SkipPolicy.SameScene(scene,scene,null)&&!SkipPolicy.SameScene(scene,new object(),null));
    Check(!SkipPolicy.SameScene(null,null,null)&&!SkipPolicy.SameScene(scene,scene,scene));
    Console.WriteLine("PASS: scene eligibility, dialogue choices, scene changes and duplicate skip prevention.");
    Check(TouchZones.MapHit(10,10,0,0,15,15)<TouchZones.MapHit(10,10,0,0,25,25));
    Check(double.IsPositiveInfinity(TouchZones.MapHit(200,200,0,0,20,20)));
    Check(double.IsPositiveInfinity(TouchZones.DirectionCost(-15,0,1)));
    Check(TouchZones.DirectionCost(22,0,1)<TouchZones.DirectionCost(22,20,1));
    var bindings=Directory.CreateDirectory(Path.Combine(root.FullName,"bindings")).FullName;
    File.WriteAllText(Path.Combine(bindings,"config.json"),"""
        {"EventListKey":"N","OpenPhoneKey":"End","RotatePhoneKey":"PageDown",
          "ToggleIncomingCallsKey":"None","SecretKey":"K","ApiKey":"P","Language":"N",
          "Controls":{"ToggleDebug":"F3","HotKeys":["N","Ctrl + N, LeftShift + J"]}}
        """);
    static string? KnownKey(string k)=>new[]{"N","K","P","End","PageDown","F3","LeftControl","LeftShift","J","None"}.FirstOrDefault(x=>string.Equals(k,x,StringComparison.OrdinalIgnoreCase));
    var catalog=new ShortcutCatalog(lib.Root,KnownKey);
    var sample=new Item("Sample","Sample","1.0",bindings,true,Array.Empty<string>());
    catalog.Scan(new[]{sample with {Enabled=false}});
    Check(catalog.Auto.Count==0);
    catalog.Scan(new[]{sample});
    Check(catalog.Auto.Count==6 && catalog.Auto.Any(k=>k.Chord=="LeftControl + N"));
    Check(!catalog.Auto.Any(k=>k.Chord is "P" or "K" or "None"));
    catalog.Add("My action","shift+K");catalog.Toggle(catalog.Auto[0]);
    Throws("duplicate-key",()=>catalog.Add("Again","LeftShift + K"));
    Throws("key",()=>catalog.Add("Invalid","K;F3"));
    var reopened=new ShortcutCatalog(lib.Root,KnownKey);
    Check(reopened.Manual.Single().Chord=="LeftShift + K"&&reopened.Hidden.Contains("N"));
    reopened.Remove(reopened.Manual[0]);
    Check(new ShortcutCatalog(lib.Root,KnownKey).Manual.Count==0);
    Console.WriteLine("PASS: map hit regions, directional navigation, config detection, privacy, chords and persistence.");
    string input=Path.Combine(root.FullName,"New.zip");
    void Archive(params (string name,string data)[] entries){
        using var z=new ZipArchive(File.Create(input),ZipArchiveMode.Create);
        foreach(var x in entries){
            using var file=z.CreateEntry(x.name).Open();
            file.Write(Encoding.UTF8.GetBytes(x.data));
        }
    }
    string Manifest(string id,string? loader=null)=>JsonSerializer.Serialize(new{
        Name=id,Version="1.0.0",UniqueID=id,EntryDll=loader==null?"Mod.dll":null,
        ContentPackFor=loader==null?null:new{UniqueID=loader}});
    Archive(("Many/A/manifest.json",Manifest("One")),("Many/A/Mod.dll","DATA"),
        ("Many/B/manifest.json",Manifest("Two","One")));
    var result=lib.Install(input);
    Check(result.Count==2);
    var first=lib.Read().Single(x=>x.Id=="One");
    var second=lib.Read().Single(x=>x.Id=="Two");
    Throws("config-missing",()=>new ModConfig(lib,first));
    Throws("protected",()=>new ModConfig(lib,first with {Id="XLGIOS.Manager"}));
    Throws("config-changed",()=>new ModConfig(lib,first with {Path=root.FullName}));
    string configPath=Path.Combine(first.Path,"Config.json");
    string sampleConfig="""
        {
          // user comment
          "Enabled": false, "EnabledText": "false",
          "Number": 18.250, "Keep": 90071992547409931234,
          "Client": {"Name":"星露谷","Hotkeys":["N","End"],"Optional":null,},
          "api_key":"secret",
        }
        """;
    File.WriteAllText(configPath,sampleConfig,new UTF8Encoding(true));
    byte[] oldConfig=File.ReadAllBytes(configPath);
    var config=new ModConfig(lib,first);
    Check(config.Root.Children.Count==6&&!config.Dirty&&!config.HasBackup);
    Check(config.At(new[]{5}).Secret&&config.Root.ContainsSecret&&!config.At(new[]{4,1}).ContainsSecret);
    Throws("config-type",()=>config.Set(new[]{0},"1"));
    Throws("config-type",()=>config.Set(new[]{2},"oops"));
    Throws("config-type",()=>config.Set(new[]{2},"2, \"Extra\": true"));
    Throws("config-type",()=>config.Set(new[]{4,1},"[bad]"));
    Check(!config.Dirty&&File.ReadAllBytes(configPath).SequenceEqual(oldConfig));
    config.Set(new[]{0},"true");
    config.Set(new[]{1},"true");
    config.Set(new[]{2},"-3.5e2");
    config.Set(new[]{4,0},"中文 \"Quote\"\nline");
    config.Set(new[]{4,1,1},"F5");
    config.Set(new[]{4,2},"null");
    config.Set(new[]{4,2},"true");
    Check(config.At(new[]{4,2}).Type==JsonTokenType.True);
    Check(config.Text(config.At(new[]{4,1,1}))=="F5");
    config.Set(new[]{4,1},"[\"N\",\"Ctrl + N\",\"End\"]");
    Check(config.Dirty&&File.ReadAllBytes(configPath).SequenceEqual(oldConfig));
    config.Save();
    Check(!config.Dirty&&config.HasBackup&&File.ReadAllBytes(configPath).AsSpan().StartsWith(Encoding.UTF8.Preamble));
    var applied=new ModConfig(lib,first);
    Check(applied.At(new[]{0}).Type==JsonTokenType.True&&applied.At(new[]{1}).Type==JsonTokenType.String);
    Check(applied.Text(applied.At(new[]{4,0}))=="中文 \"Quote\"\nline"&&applied.At(new[]{4,1}).Children.Count==3);
    Check(File.ReadAllText(configPath).Contains("// user comment")&&File.ReadAllText(configPath).Contains("\"Keep\": 90071992547409931234"));
    applied.Restore();
    Check(applied.Dirty&&File.ReadAllText(configPath)!=sampleConfig);
    applied.Save();
    Check(File.ReadAllBytes(configPath).SequenceEqual(oldConfig));
    config.Set(new[]{0},"false");
    File.WriteAllText(configPath,"{\"external\":true}");
    Throws("config-changed",()=>config.Save());
    Check(File.ReadAllText(configPath)=="{\"external\":true}");
    foreach(var bad in new[]{"{broken","{\"a\":1,\"a\":2}","[]","{\"bad\":true}{}"}){
        File.WriteAllText(configPath,bad);
        Throws("config-json",()=>new ModConfig(lib,first));
        Check(File.ReadAllText(configPath)==bad);
    }
    File.WriteAllBytes(configPath,new byte[1024*1024+1]);
    Throws("config-size",()=>new ModConfig(lib,first));
    File.Delete(configPath);
    if(!OperatingSystem.IsWindows()){
        string outside=Path.Combine(root.FullName,"outside.json");
        File.WriteAllText(outside,"{}");
        File.CreateSymbolicLink(configPath,outside);
        Throws("unsafe",()=>new ModConfig(lib,first));
        File.Delete(configPath);
        Check(File.ReadAllText(outside)=="{}");
    }
    File.WriteAllBytes(configPath,oldConfig);
    Console.WriteLine("PASS: typed config, nested fields, arrays, UTF-8, backup, conflict and malformed input.");
    Throws("duplicate",()=>lib.Install(input));
    Throws("required",()=>lib.Change(first));
    lib.Change(second);lib.Change(first);
    var disabledConfig=new ModConfig(lib,lib.Read().Single(x=>x.Id=="One"));
    disabledConfig.Set(new[]{0},"true");
    disabledConfig.Save();
    Check(!disabledConfig.Dirty);
    Throws("config-changed",()=>new ModConfig(lib,first));
    Check(lib.Read().All(x=>!x.Enabled));
    Throws("missing",()=>lib.Change(lib.Read().Single(x=>x.Id=="Two")));
    lib.Change(lib.Read().Single(x=>x.Id=="One"));
    lib.Change(lib.Read().Single(x=>x.Id=="Two"));
    Check(lib.Read().All(x=>x.Enabled));
    lib.Change(second,true);
    Check(lib.Read().Count==1&&Directory.EnumerateFiles(Path.Combine(lib.Root,"Backup"),"manifest.json",SearchOption.AllDirectories).Any());
    lib.Restore(lib.Backups().Single());
    Check(!lib.Read().Single(x=>x.Id=="Two").Enabled);
    lib.Change(lib.Read().Single(x=>x.Id=="Two"),true);
    Archive(("manifest.json",Manifest("XLGIOS.Manager")),("Mod.dll","DATA"));
    Throws("protected",()=>lib.Install(input));
    Archive(("../evil","a"));
    Throws("unsafe",()=>lib.Install(input));
    Archive(("M/manifest.json",Manifest("Three")),("M/Mod.dll","DATA"),("A/manifest.json",Manifest("One")),("A/Mod.dll","DATA"));
    Throws("duplicate",()=>lib.Install(input));
    Check(lib.Read().Count==1);
    Archive(("manifest.json",Manifest("Simple","One")));
    Check(lib.Install(input).Count==1);
    Console.WriteLine("PASS: multi-mod ZIP, install, dependencies, disable, re-enable, backup, duplicate, traversal, protected IDs, atomic rejection.");
    var l=Link.Parse("https://www.nexusmods.com/stardewvalley/mods/1915?tab=files&file_id=200");
    Check(l.File==200 && l.Mod==1915);
    Check(l.Approval(200)=="https://www.nexusmods.com/stardewvalley/mods/1915?tab=files&file_id=200&nmm=1");
    Throws("link",()=>l.Approval(201));
    var testCallback=Link.Parse($"nxm://stardewvalley/mods/1915/files/200?key=test&expires={DateTimeOffset.UtcNow.ToUnixTimeSeconds()+600}&user_id=123");
    Throws("account",()=>testCallback.Check("456"));
    testCallback.Check("123");
    Throws("link",()=>Link.Parse("nxm://stardewvalley/mods/1/files/2?key=a&key=b&expires=2090000000"));
    Throws("expired",()=>Link.Parse("nxm://stardewvalley/mods/1915/files/200?key=demo&expires=1"));
    Throws("link",()=>Link.Parse("https://evil.test/stardewvalley/mods/1915"));
    var nxm=Link.Parse($"nxm://stardewvalley/mods/1915/files/200?key=demo&expires={DateTimeOffset.UtcNow.ToUnixTimeSeconds()+600}");
    var client=new Nexus(new Fake());
    await client.Login("mock-api-key");
    Check(client.User?.Name=="demo");
    var files=await client.Lookup(nxm);
    Check(files.Count==1 && files[0].Id==200);
    string saved=await client.Download(nxm,200,root.FullName);
    Check(File.ReadAllText(saved)=="data");
    client.Logout();Check(client.User==null);
    Console.WriteLine("PASS: Nexus parsing, mock login, files, authorized transfer, CDN isolation, logout.");
}finally{root.Delete(true);}

sealed class Fake:HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
        Uri u=req.RequestUri!;
        bool api=u.Host=="api.nexusmods.com";
        if(api!=req.Headers.Contains("apikey"))throw new Exception("Key exposure");
        string body=u.AbsolutePath switch{
            "/v1/users/validate.json"=>"{\"name\":\"demo\",\"is_premium\":false}",
            "/v1/games/stardewvalley/mods/1915/files.json"=>"{\"files\":[{\"file_id\":200,\"name\":\"sample\",\"version\":\"1.0\"}]}",
            "/v1/games/stardewvalley/mods/1915/files/200/download_link.json" when u.Query.Contains("key=demo")=>"[{\"URI\":\"https://files.nexus-cdn.com/test\"}]",
            "/test"=>"data",
            _=>throw new Exception("Unknown request")
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)});
    }
}
