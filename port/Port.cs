// Adapt a private copy of SMAPI to the bundled game layout before signing.
using Mono.Cecil;
using Mono.Cecil.Cil;

if(args.Length==3 && args[0]=="--scan"){
    using var readResolver=new DefaultAssemblyResolver();
    readResolver.AddSearchDirectory(Path.GetDirectoryName(args[1])!);
    readResolver.AddSearchDirectory(Path.Combine(Path.GetDirectoryName(args[1])!,"smapi-internal"));
    using var vanilla=ModuleDefinition.ReadModule(args[1]);
    Weave.Prepare(vanilla,args[2],readResolver,true);
    return;
}
if (args.Length != 3 || File.Exists(args[2])) throw new ArgumentException("Expected SMAPI input, iOS host and new output.");
using var resolver = new DefaultAssemblyResolver();
var game = Path.GetDirectoryName(Path.GetFullPath(args[0]))!;
resolver.AddSearchDirectory(game);
resolver.AddSearchDirectory(Path.Combine(game, "smapi-internal"));
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1])));
using var smapi = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { AssemblyResolver = resolver });
using var host = AssemblyDefinition.ReadAssembly(args[1]);
var module = smapi.MainModule;
var gameHost = host.MainModule.GetType("SDViOS.Loader.GameHost");
var bundle = module.ImportReference(gameHost.Methods.Single(m => m.Name == "get_BundleDir" && m.IsPublic && m.IsStatic));
var setup = gameHost.Methods.Single(m => m.Name == "InitializeFileSystem").Body.Instructions;

MethodReference HostMethod(string signature) => module.ImportReference(
    setup.Select(i => i.Operand).OfType<MethodReference>().First(m => m.FullName == signature));

// iOS has no desktop terminal. Keep SMAPI's file logger and the existing encoding.
var logging = module.GetType("StardewModdingAPI.Framework.Logging.LogManager");
foreach (var loggerMethod in logging.Methods.Where(m => m.HasBody))
    foreach (var i in loggerMethod.Body.Instructions)
    {
        if (i.OpCode != OpCodes.Call || i.Operand is not MethodReference method ||
            method.DeclaringType.FullName != "System.Console") continue;
        if (method.Name is "set_InputEncoding" or "set_OutputEncoding" or "set_Title"
            && method.Parameters.Count == 1)
        {
            i.OpCode = OpCodes.Pop;
            i.Operand = null;
        }
        else if (method.Name == "ReadKey" && method.Parameters.Count == 0 && i.Next.OpCode == OpCodes.Pop)
        {
            // Exit and old crash prompts cannot wait for a keyboard on iOS.
            i.OpCode = i.Next.OpCode = OpCodes.Nop;
            i.Operand = null;
        }
    }

// The host loads SMAPI from its writable cache. That directory has no Content/.
// Use the same TitleContainer property as GameHost, keeping mods, logs and saves in Documents.
var early = module.GetType("StardewModdingAPI.EarlyConstants");
var init = early.Methods.Single(m => m.Name == ".cctor");
var ops = init.Body.Instructions;
if (ops[0].Operand is not MethodReference { Name: "GetExecutingAssembly" } ||
    ops[1].Operand is not MethodReference { Name: "get_Location" } ||
    ops[2].Operand is not MethodReference { Name: "GetDirectoryName" } ||
    ops[3].Operand is not FieldReference { Name: "<GamePath>k__BackingField" })
    throw new InvalidDataException("Unrecognized SMAPI game directory initialization.");
ops[0].Operand = bundle;
ops.RemoveAt(1);
ops.RemoveAt(1);
var title = setup.Select(i => i.Operand).OfType<TypeReference>().First(t => t.FullName == "Microsoft.Xna.Framework.TitleContainer");
var il = init.Body.GetILProcessor();
var start = ops[0];
void Add(Instruction instruction) => il.InsertBefore(start, instruction);
Add(il.Create(OpCodes.Ldtoken, module.ImportReference(title)));
Add(il.Create(OpCodes.Call, HostMethod("System.Type System.Type::GetTypeFromHandle(System.RuntimeTypeHandle)")));
Add(il.Create(OpCodes.Ldstr, "Location"));
Add(il.Create(OpCodes.Ldc_I4, 56)); // Static, Public, NonPublic
Add(il.Create(OpCodes.Callvirt, HostMethod("System.Reflection.PropertyInfo System.Type::GetProperty(System.String,System.Reflection.BindingFlags)")));
Add(il.Create(OpCodes.Ldnull));
Add(il.Create(OpCodes.Call, bundle));
Add(il.Create(OpCodes.Callvirt, HostMethod("System.Void System.Reflection.PropertyInfo::SetValue(System.Object,System.Object)")));

// SMAPI initially detects Apple's desktop layout before the host configures its platform.
// Resolve the bundled Content folder explicitly, including for integrity checks.
var content = module.GetType("StardewModdingAPI.Constants").Methods.Single(m => m.Name == "GetContentFolderPath");
var combine = content.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>()
    .First(m => m.FullName == "System.String System.IO.Path::Combine(System.String,System.String)");
content.Body = new MethodBody(content);
var path = content.Body.GetILProcessor();
path.Emit(OpCodes.Call, bundle);
path.Emit(OpCodes.Ldstr, "Content");
path.Emit(OpCodes.Call, combine);
path.Emit(OpCodes.Ret);
var workspace=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;
resolver.AddSearchDirectory(workspace);
Weave.Loader(module,workspace);
smapi.Write(args[2]);
LanPort.Build(Path.Combine(game,"Stardew Valley.dll"), Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[2]))!,"Stardew Valley.dll"),resolver);
