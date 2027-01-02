# Stardew Valley iOS Mod Packer

[English](README.md) · **简体中文** · [下载 v1.5.0](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/tag/v1.5.0)

用自己的电脑版《星露谷物语》制作能在 iPhone 或 iPad 上运行的 IPA。在电脑浏览器里选好 MOD，装到手机后，就能从游戏标题页的 **MODS** 管理模组。

下载包只含桌面工具。游戏、MOD 和签名材料需要自行准备。生成的 IPA 含游戏本体，请勿分享。

## 第一次打包

先安装 [SMAPI](https://smapi.io/) 和 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。实测使用游戏 **1.6.15** 和 **SMAPI 4.5.2**。

1. [下载对应电脑的压缩包](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/tag/v1.5.0)，完整解压。

   | 电脑 | 文件名后缀 |
   | --- | --- |
   | Windows | `windows-x64.zip` |
   | Mac | 苹果芯片选 `macos-arm64.zip`，Intel 选 `macos-x64.zip` |
   | Linux | `linux-x64.tar.gz` 或 `linux-arm64.tar.gz` |

2. 打开桌面程序。Linux 用户在解压目录运行 `./StardewValley-iOS-Mod-Packer`。Mac 版未经 Apple 公证。
3. 在[本地网页](http://127.0.0.1:17816/)确认游戏目录。可以勾选已安装的 MOD、拖入 ZIP 或粘贴 N 网链接。普通账号可在官网选 **Slow Download**，也可以手动下载后导入。
4. 勾选**手机 Mod 管理器**，点击**生成 IPA**。首次打包会自动下载并校验 [SDViosport 运行时](https://github.com/DeadAKJ/SDViosport)。
5. 打开输出目录，找到 `*-unsigned.ipa`，用自己的签名工具签名后安装到手机。

## 从旧版升级

**先备份 `Saves` 和 `Mods`。** 完全退出游戏，在电脑上勾选要用的 MOD，重新生成 IPA，沿用原来的应用标识签名并覆盖安装。

如果手机的 `Mods` 目录已有文件，覆盖安装后可能仍会加载旧插件。把新 IPA 复制一份，当作 ZIP 打开。从 `Payload/SDViOS.app/Mods/` 中取出 `XLGIOS.Manager` 和 `SDViOSTouchControls`，只更新手机游戏 `Mods` 目录里的这两个文件夹，保留其他 MOD 和配置，然后重启游戏。

## v1.5.0 能做什么

- **检查 Harmony 兼容性**。电脑点**兼容性检测**，预览可能用到的游戏方法。手机管理器 v1.7.0 中打开 **MODS → 兼容性**，查看哪些补丁已注册、实际执行或被跳过。注册成功不代表功能已经生效。
- **在手机上加 MOD**。新 MOD 可以使用 IPA 里已有的挂接点。如果提示缺少目标，请在电脑上勾选这个 MOD 后重新打包。当前支持常见的 Prefix 和 Postfix，暂不支持 Transpiler、Finalizer、ReversePatch 和部分动态目标。
- **局域网联机**。已用 SpaceCore 1.28.4 实测。两端保持玩法 MOD 一致，电脑开房，手机输入电脑的局域网 IP 加入。由房主保存进度。
- **修改 MOD 配置**。打开 **MODS → 我的模组 → 配置**，保存后重启游戏。如果没有 `config.json`，先启用该 MOD 并启动一次游戏。

[详细操作指南](GUIDE.md) · [反馈问题](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/issues)

项目原创代码和文档采用 [MIT 许可证](LICENSE)。游戏、SMAPI、SDViosport 和第三方 MOD 的权利与许可归各自作者所有。
