## Desktop v1.4.2 · In-game manager v1.5.2

[English setup and upgrade guide](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/blob/v1.4.2/README.md) · [简体中文说明](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/blob/v1.4.2/README.zh-CN.md)

- Fixed missing runtime dependencies and SMAPI startup failures on iOS. Automatic `nxm://` handling on iPhone and iPad is opt-in.
- Added in-game mod management, native text entry, controller focus, keyboard shortcuts, and location labels on the map.
- Improved tool switching, dialogue confirmation and fishing controls. Supported scenes now have a skip button.

**Before building an IPA**, install your PC copy of Stardew Valley, SMAPI 4.5.0 or newer and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). The packer fetches and verifies the iOS runtime on your computer. Sign the generated IPA separately.

**Upgrading an existing installation?** Back up your saves and mods. Fully quit the game and update `Mods/XLGIOS.Manager` from the locally exported Mods ZIP. If your Mods folder already contains files, updating only the IPA may leave the old manager installed.

## 中文说明

- 修复 iOS 启动时缺少依赖和 SMAPI 初始化失败的问题。默认兼容模式关闭手机自动接收 `nxm://`，保留粘贴授权链接和导入 ZIP。
- 新增游戏内模组管理、原位文字输入、手柄选框、快捷键和地图地点说明。
- 优化工具切换、对话确认与钓鱼操作，可跳过的剧情会显示「跳过动画」。

**打包前**请安装电脑版《星露谷物语》、SMAPI 4.5.0 或更高版本和 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。首次打包会在本机下载并校验 iOS 运行时。生成的 IPA 需要自行签名。

**旧版升级**请先备份存档和模组，完全退出游戏，然后用电脑端导出的 Mods ZIP 更新 `Mods/XLGIOS.Manager`。如果手机 Mods 目录非空，单独覆盖安装 IPA 可能仍会加载旧插件。

## Downloads / 下载

Choose the archive for your computer and extract it completely. The Mac app uses ad hoc signing and has no Apple notarization. Verify the archive against `SHA256SUMS.txt`.

按电脑系统和处理器选择压缩包，完整解压后启动。Mac 版使用本地签名，未经 Apple 公证。可用 `SHA256SUMS.txt` 核对下载文件。

| Platform / 平台 | Archive suffix / 文件名后缀 |
| --- | --- |
| Windows x64 | `windows-x64.zip` |
| macOS · Apple silicon | `macos-arm64.zip` |
| macOS · Intel | `macos-x64.zip` |
| Linux · x86_64 | `linux-x64.tar.gz` |
| Linux · ARM64 | `linux-arm64.tar.gz` |

Only desktop tools and checksums are published. Game files, IPAs, player mods and signing credentials stay local.

仅发布桌面打包工具和校验值，游戏本体、IPA、玩家模组和签名材料都留在本机。
