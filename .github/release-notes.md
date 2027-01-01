## Desktop v1.4.3 · In-game manager v1.6.0

[English setup and upgrade guide](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/blob/v1.4.3/README.md) · [简体中文说明](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/blob/v1.4.3/README.zh-CN.md)

### Edit mod settings on iPhone and iPad

- Open **MODS → My mods → Config** on the title screen. Edit switches, numbers, text, key bindings, nested groups and lists directly in the mod's local `config.json`.
- **Apply** edits a draft. **Save** checks the file and keeps a backup. Use **Restore** to preview the previous settings before saving. Fully quit and reopen the game to apply changes.
- If a config is missing, enable the mod and restart once. Mods that use other storage formats are unsupported.
- The original project code and documentation now use the [MIT License](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/blob/v1.4.3/LICENSE).

**Before building an IPA**, install your PC copy of Stardew Valley, SMAPI 4.5.0 or newer and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). The packer fetches and verifies the iOS runtime on your computer. Sign the generated IPA separately.

**Upgrading an existing installation?** Back up your saves and mods. Fully quit the game and update `Mods/XLGIOS.Manager` from the locally exported Mods ZIP. If your Mods folder already contains files, updating only the IPA may leave the old manager installed.

## 中文说明

### 在手机上修改模组配置

- 标题画面进入 **MODS → 我的模组 → 配置**，直接编辑本地 `config.json` 的开关、数字、文本、按键、嵌套分组和列表。
- **应用** 修改草稿，**保存** 时校验文件并自动备份。点 **上次备份** 可以预览旧配置。保存后完全退出并重启游戏。
- 若没有配置文件，请先启用模组并重启一次游戏。使用其他存储格式的模组暂不支持。
- 项目原创代码和文档已改用 [MIT 许可证](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/blob/v1.4.3/LICENSE)。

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
