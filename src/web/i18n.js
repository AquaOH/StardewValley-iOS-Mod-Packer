'use strict';
// Source language is Simplified Chinese. Translate text nodes, never HTML or form values.
(()=>{
let en=localStorage.getItem('xlgios.lang')==='en';
const dictionary={
'兼容性检测':'Compatibility',
'Harmony 兼容性检测':'Harmony compatibility',
'仅分析本地文件，不运行 Mod。候选方法包含重载，数量不代表已生效的补丁。请在手机 MODS → 兼容性查看运行结果。':'Local static scan only. Candidate methods include overloads, not confirmed patches. See MODS → Harmony on your phone for live results.',
'正在分析本地程序集…':'Analyzing local assemblies…',
'内容包，需核对前置':'Content pack · check its framework',
'未发现直接引用':'No direct Harmony reference',
'无法完整分析':'Incomplete scan',
'待真机验证':'Needs device verification',
'存在未支持项':'Unsupported features detected',
'未定位游戏方法':'No target identified',
'候选方法':'Candidates',
'手动注册点':'Patch calls',
'特性类':'Patch classes',
'动态选择':'Dynamic selection',
'排除方法':'Excluded',
'未找到 Mod':'No mods found',
'手机自动接收 nxm 链接（实验性）':'Receive nxm links on iOS (experimental)',
'默认兼容模式保留管理器和手动粘贴。额外的链接组件若签名失败，会导致游戏启动闪退。':'Compatibility mode keeps the manager and pasted links. An invalid signature on the extra URL framework can prevent launch.',
'兼容模式的启动文件校验失败。':'The compatibility build does not match the original launcher.',
'首次打包会从 GitHub 下载并校验 iOS 运行时。生成 IPA 需要 .NET 8 SDK，用于在本机适配 SMAPI。':'The first build downloads and verifies the iOS runtime from GitHub. Building an IPA requires .NET 8 SDK to adapt SMAPI locally.',
'请先安装 .NET 8 SDK，用于在本机适配 SMAPI 和编译手机管理器。':'Install .NET 8 SDK to adapt SMAPI locally and compile the manager.',
'适配 iOS 资源目录与 SMAPI 日志':'Preparing iOS content paths and SMAPI logging',
'无法适配 SMAPI，请检查 .NET 8 SDK、游戏版本和 SMAPI 安装。':'Could not adapt SMAPI. Check .NET 8 SDK, the game version and your SMAPI installation.',
'SMAPI 校验失败。':'SMAPI validation failed.',
'正在本机准备 iOS 组件…':'Preparing iOS components locally…',
'本地编译手机管理器失败，请检查 .NET 8 SDK 和 SMAPI。':'Local manager build failed. Check the .NET 8 SDK and SMAPI.',
'无法获取 iOS 运行时，请检查网络或手动放置已校验的运行时。':'Cannot download the iOS runtime. Check connectivity or provide the verified runtime locally.',
'本机运行 · XLGIOS 1.3':'Local session · XLGIOS 1.3',
'普通账号选好文件后点「官网授权并安装」，在 N 网点 Slow Download 并允许打开工坊。也可从官网的 Mod Manager Download 进入。临时授权由官网生成，不能用地址替换生成。':'Select a file, choose Authorize & install, then Slow Download on Nexus. Allow the workshop to open. Mod Manager Download also works. Only Nexus can issue the temporary authorization.',
'已接收 N 网链接':'NXM enabled','由其他程序接收':'Another handler is active','未开启':'Not registered','关闭接收':'Disable','开启接收':'Enable',
'请在系统默认应用中检查 nxm 关联。工坊不会覆盖其他管理器。':'Another app owns nxm. Check Windows default apps.',
'只接收本机星露谷链接。官网确认后，工坊会自动下载刚刚选择的文件并加入打包清单。':'After authorization, the selected Stardew Valley file is downloaded into your build.',
'官网授权并安装 ↗':'Authorize & install ↗','普通账号请在 N 网选择 Slow Download，允许浏览器打开工坊，然后返回此页。':'Choose Slow Download on Nexus, allow the app to open and return here.',
'请在官网完成下载授权。无需手动复制 nxm 链接。':'Finish authorization on Nexus. The link will be received automatically.',
'请允许弹出 N 网授权页。':'Allow the Nexus pop-up.','下载并安装':'Download & install','忽略':'Dismiss','另装到电脑版游戏':'Also install on PC',
'授权未通过，请在官网用同一账号重新选择管理器下载。':'Authorization failed. Choose manager download with the same Nexus account.',
'N 网拒绝访问，请检查账号或文件权限。':'Nexus denied access. Check your account or file permissions.',
'请在官网和工坊使用同一 N 网账号。':'Use the same Nexus account on both sides.',
'该授权已过期或已处理，请重新从 N 网获取。':'Already handled or expired. Authorize a new link.',
'电脑版中已存在同一模组，不会覆盖。':'The PC mod is already installed. No files overwritten.',
'星露谷 · IPA 工坊':'XLGIOS · IPA Workshop','星露谷':'XLGIOS','IPA 工坊':'IPA Workshop','星露谷物语':'Stardew Valley',
'使用说明':'Guide','设置':'Settings','关闭':'Close','关闭本地服务':'Stop local service','已连接本机游戏':'Local game connected',
'请检查游戏目录':'Check your game directory','正在读取本机游戏':'Reading local game','更换目录':'Change folder',
'添加 Mod':'Add mods','登录 N 网':'Sign in to Nexus','粘贴 N 网 Mod 链接或 nxm:// 链接':'Paste a Nexus Mods URL or nxm:// link','N 网 Mod 链接':'Nexus Mods URL',
'解析链接':'Resolve','拖入 Mod 压缩包':'Drop mod archives here','ZIP、7Z、RAR · 可多选':'ZIP, 7Z, RAR · Multiple files',
'选择文件':'Browse','添加文件夹':'Add folder','Mod 库':'Mod library','打开导入目录':'Open library','重新扫描':'Rescan',
'全部':'All','已导入':'Imported','已选':'Selected','搜索名称、作者或 ID':'Search name, author or ID','搜索 Mod':'Search mods',
'打包清单':'Build contents','游戏本体':'Base game','含完整 Content 资源':'All Content assets included',
'SMAPI 与触控组件':'SMAPI & touch controls','手机 Mod 管理器':'In-game mod manager','标题画面 → MODS · 中文 / EN':'Title screen → MODS · 中文 / EN',
'清空选择':'Clear','沿用 Mod 的 config.json':'Include mod config.json files','预计打包体积':'Estimated size',
'生成 IPA':'Build IPA','仅导出 Mods.zip':'Export Mods.zip','输出目录':'Output folder',
'生成的 IPA 需另行签名安装。首次启动会将所选 Mod 复制到空的 Mods 目录。':'Sign the IPA before installing. Bundled mods are copied only if the device’s Mods folder is empty. ',
'了解兼容性':'Compatibility','本机运行 · XLGIOS 1.1':'Local session · XLGIOS 1.1','基于':'Built with',
'电脑游戏目录':'PC game directory','请选择装有 SMAPI 的星露谷根目录。程序只读取本体与 Mod，不复制电脑版存档。':'Choose your Stardew Valley folder with SMAPI. Saves are never copied.',
'管理 N 网账号':'Manage Nexus account','取消':'Cancel','应用设置':'Apply','完成':'Done','退出登录':'Sign out','普通账号':'Standard account',
'账号仅在当前网页使用，刷新页面即退出。手机端需要单独登录。':'Reloading signs you out. Sign in separately on your phone.',
'在 N 网官网登录并获取个人 API Key。工坊通过官方接口验证账号，不收集密码。':'Sign in on Nexus Mods to get a personal API key. The official API verifies your account. Never enter your password here.',
'通过 Nexus Mods 授权登录 ↗':'Sign in with Nexus Mods ↗','个人 API Key':'Personal API key','粘贴密钥，请勿输入账号密码':'Paste your key, never your password',
'登录官网并获取密钥 ↗':'Get a key on Nexus Mods ↗','密钥仅在当前页面使用，不会写入文件或 IPA。普通账号可使用授权的 nxm 链接或手动下载。':'Your key stays in this session. Standard users can use authorized nxm links or download manually.',
'验证并登录':'Verify and sign in','已退出 N 网账号':'Signed out','正在验证账号…':'Verifying account…','登录成功':'Signed in',
'请允许打开登录窗口。':'Allow the login pop-up.','请在 N 网官网完成授权…':'Authorize on Nexus Mods…','授权失败或已超时，请重试。':'Authorization failed or timed out. Retry.',
'从选 Mod 到首次启动':'From selection to first launch','1　准备游戏':'1   Prepare the game',
'使用自己的 PC 版星露谷 1.6.15 和 SMAPI。程序复用第三方 SDViosport 的 iOS 运行时，不修改 App Store 版，也不会将本体或存档上传。':'Use your own PC game (1.6.15) with SMAPI. This uses the third-party SDViosport host, leaves the App Store app untouched, and keeps your game and saves local.',
'2　添加可信的 Mod':'2   Add trusted mods',
'N 网链接可以匹配已安装的 Mod。填写个人 API Key 后可查看文件，按账号权限下载。也能拖入压缩包、选择已解压的 Mod 文件夹。勾选后自动带上库里能找到的必要前置。建议先用 Content Patcher 测试，再分批加其他 Mod。':'Resolve a Nexus link to match installed mods. Sign in with a personal API key to list files and download when authorized. Drop archives or choose a folder. Required dependencies in the library are selected automatically. Test Content Patcher first.',
'3　签名并安装':'3   Sign and install',
'点击「生成 IPA」，在输出目录找到 unsigned.ipa。使用自己的签名方式安装，例如在 Windows 的':'Build an IPA, then open your output folder and sign the unsigned.ipa file with your own signing tool, e.g.',
'中选择设备和 IPA。这里不需要 Apple ID。首次建议用新存档，先备份旧存档。':'on Windows. Select the device and IPA. This builder does not need an Apple ID. Back up your saves before testing.',
'4　检查加载情况':'4   Check loading',
'在 iOS「文件」→「我的 iPhone」→「Stardew Valley」查看 ErrorLogs。已有 Mods 时，覆盖安装不会同步新选择。可导出 Mods.zip，解压后合并需要的子目录，保留 SDViOSTouchControls。不要在 Mods 下再套一层 Mods。':'In Files → On My iPhone → Stardew Valley, check ErrorLogs. If Mods already contains files, an upgrade will not replace them. Merge the folders from Mods.zip into Mods, preserving SDViOSTouchControls. Avoid a nested Mods/Mods folder.',
'5　手机管理器':'5   In-game manager',
'在游戏标题画面点 MODS。可导入 ZIP、登录 N 网、解析链接、启用或停用 Mod。完全关闭游戏后重新打开以应用变更。升级前先备份存档和 Mod，重新打包并安装 IPA，按 README 更新 XLGIOS.Manager 和 SDViOSTouchControls。':'Tap MODS on the title screen to import ZIPs, sign in to Nexus, resolve links and enable or disable mods. Restart the game after changes. Back up saves and mods before upgrading. Rebuild and install the IPA, then follow the README to update XLGIOS.Manager and SDViOSTouchControls.',
'第三方移植存在兼容性差异。打包校验不代表所有 Mod 都能在真机启动。只使用自己信任的 Mod，不要分享包含付费游戏内容的 IPA。':'Package verification cannot guarantee mod compatibility on this port. Use trusted mods only. Keep bundled game files private.',
'自动前置':'Required','仅打包游戏、SMAPI 和触控组件':'Only built-in components','代码 Mod':'Code mod','内容包':'Content pack','电脑':'PC','导入':'Imported','前置':'Required','此处没有匹配的 Mod':'No matching mods',
'已重新扫描 Mod 库':'Library rescanned','设置已应用':'Settings saved','请先粘贴 N 网 Mod 链接':'Paste a Nexus link first','正在解析链接…':'Resolving link…',
'在 N 网手动下载 ↗':'Manual download ↗','使用本机版本':'Use local copy','已加入打包清单':'Added to build','选择 Mod 文件':'Select file','下载并添加':'Download & add','正在从 N 网下载并检查文件…':'Downloading and checking files…',
'填写个人 API Key':'Sign in with API key','也可以手动下载后拖入下方区域。':'Or download manually and drop the file below.','此链接没有可选文件。':'No matching files.',
'Mods.zip 已导出':'Mods.zip exported','IPA 已生成，待签名':'IPA ready for signing','打开输出目录':'Open output folder','准备文件':'Preparing files',
'检查游戏和 Mod 文件':'Checking game and mods','写入 iOS 运行时与屏幕触控':'Writing iOS host and touch controls','逐项校验压缩包':'Verifying archive','计算 SHA-256':'Computing SHA-256',
'关闭本地服务？下次双击程序即可重新打开。':'Stop the local service? Double-click the app to restart it.',
'服务已关闭，可以关闭此标签页。':'Service stopped. You can close this tab.',
'个人 API Key 无效，请检查设置。':'Invalid personal API key.','账号验证失败，请检查 API Key。':'Account verification failed. Check your key.',
'请在设置中输入个人 API Key。':'Enter a personal API key.','N 网没有授权直下。可使用官网生成的 nxm 链接，或手动下载并拖入。':'Direct download unavailable. Use an authorized nxm link or download manually.',
'找不到该 Mod 或文件。':'Mod or file not found.','下载授权已过期，请重新获取。':'Authorization expired. Get a new link.',
'N 网请求次数已达限制，请稍后重试。':'Nexus rate limit reached. Retry later.','连接 N 网 API 失败，请检查网络或改用本地导入。':'Nexus API unavailable. Check the network or import locally.',
'nxm 链接不完整或已过期，请从 N 网重新获取。':'Incomplete or expired nxm link. Generate a new one.',
'请粘贴星露谷的 N 网链接，例如 https://www.nexusmods.com/stardewvalley/mods/1915':'Paste a Stardew Valley Nexus link, e.g. https://www.nexusmods.com/stardewvalley/mods/1915',
'请选择本机游戏根目录，应包含 Stardew Valley.dll。':'Choose a local game folder containing Stardew Valley.dll.',
'选择 Steam 游戏根目录，应包含 Stardew Valley.dll 和 Content 文件夹。':'Choose a Steam folder with Stardew Valley.dll and Content.',
'请先在电脑版游戏目录安装 SMAPI。':'Install SMAPI in the PC game directory first.',
'SDViosport 运行时缺失或 SHA-256 不匹配，请还原随附的运行时。':'SDViosport is missing or mismatched. Restore the included runtime.',
'文件过大，请分批导入。':'Files too large. Import in smaller batches.','操作失败，请刷新页面。':'Operation failed. Reload and try again.',
'无法连接本地服务。请重新打开程序并检查输出目录。':'Local service unavailable. Restart and check the output folder.',
'压缩包损坏或压缩方式不受支持。':'Corrupt or unsupported archive.','超过 1 GiB 限制。':'Exceeds 1 GiB.',
'文件读写失败，请检查目录权限、文件占用和剩余空间。':'Check file permissions, open handles and free space.',
'无法处理此项，请检查文件或链接格式。':'Check the file or link format.',
'未识别到 SMAPI Mod。请使用含 manifest.json 的完整 Mod。':'No SMAPI mods found. Include the full mod with manifest.json.',
'Frontier Farm 和 Grandpa’s Farm 会替换同一张农场地图，请二选一。':'Frontier Farm and Grandpa’s Farm conflict. Pick one.',
'请添加 ZIP、7Z、RAR 压缩包，或包含 manifest.json 的文件夹。':'Choose a ZIP, 7Z, RAR, or a folder with manifest.json.',
'输出磁盘空间不足。':'Not enough free disk space.'
};
function translate(text){
 const s=text.trim();
 if(!en||!s||!/[一-龥]/.test(s))return text;
 const rendered=dictionary[s]??s.replace(/^PC 版 /,'PC ').replace('未找到','not found')
   .replace(/^已选 (\d+) 个 Mod/,'Selected $1').replace(/含 (\d+) 个前置/,'$1 required')
   .replace(' · 代码 Mod',' · Code mod').replace(' · 内容包',' · Content pack')
   .replace(/^正在导入 /,'Importing ').replace(/^已从 N 网添加 (\d+) 个 Mod。/,'Imported $1 from Nexus.')
   .replace(/^已添加 (\d+) 个 Mod。/,'Added $1 mods. ').replace(' 个 Mod · 文件校验通过',' mods · Verified')
   .replace(' 缺少前置 ',' requires ').replace(' 需要 ',' needs ').replaceAll(' 或更高版本。',' or later.')
   .replace(/^写入 /,'Writing ').replace(/^移除 /,'Remove ').replace('以下内容未导入','Skipped')
   .replace(' 有多个版本，请仅选一个。',' has multiple versions. Choose one.')
   .replace(/请为 (.+?) 手动选择一个版本。/,'Choose a version of $1.')
   .replace(/^Mod 目录重名：/,'Duplicate folder: ').replace('缺少本体文件：','Missing files: ');
 return text.replace(s,()=>rendered);
}
window.uiText=translate;
const originals=new WeakMap();
function update(node){
 if(node.nodeType===3){
   const parent=node.parentElement;
   if(!parent||parent.closest('script,style,.text strong,.picked span,.ver,option,#username,#avatar,#nxFiles')||
     (parent.id==='keyLabel' && node.data!=='登录 N 网' && node.data!=='Sign in to Nexus'))return;
   const old=originals.get(node);
   const source=old&&old.rendered===node.data?old.source:node.data;
   const rendered=translate(source);
   originals.set(node,{rendered,source});
   if(rendered!==node.data)node.data=rendered;
 }else if(node.nodeType===1){
   for(const item of ['title','aria-label','placeholder']){
     const attr=node.getAttributeNode(item);
     if(!attr)continue;
     if(!originals.has(attr))originals.set(attr,attr.value);
     attr.value=translate(originals.get(attr));
   }
   for(const child of node.childNodes)update(child);
 }
}
function apply(){
 document.documentElement.lang=en?'en':'zh-CN';
 document.getElementById('language').textContent=en?'中文':'EN';
 update(document.documentElement);
}
document.getElementById('language').onclick=()=>{
 en=!en;localStorage.setItem('xlgios.lang',en?'en':'zh');apply();
};
apply();
new MutationObserver(changes=>{for(const c of changes)for(const n of c.addedNodes)update(n)})
  .observe(document.body,{childList:true,subtree:true});
})();
