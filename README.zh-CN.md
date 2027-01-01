# Stardew Valley iOS Mod Packer

[English](README.md) · **简体中文**

**只提供打包工具。** 仓库和 Release 不包含星露谷游戏本体、IPA、SMAPI 二进制文件、玩家 Mod 或已编译的手机管理器。需要自行准备电脑版游戏和 [SMAPI](https://smapi.io/)。首次打包从 [SDViosport](https://github.com/DeadAKJ/SDViosport/releases/tag/latest) 获取运行时并在本机校验 SHA-256。也可提前将已验证的运行时放在数据目录的 `runtime/StardewValley-iOS.ipa`。

生成 IPA 需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。打包器在临时目录里适配 SMAPI 的资源路径和日志功能，保留电脑游戏原文件。勾选「手机 Mod 管理器」时会在本机编译该插件。默认兼容模式支持手动粘贴授权链接和导入 ZIP，手机自动接收 `nxm://` 需要单独开启。

在 Windows、macOS 或 Linux 上选择自己的《星露谷物语》PC 版、SMAPI 和 Mod，生成一份供个人签名安装的 iOS IPA。内置的 **XLGIOS Mod Manager** 在游戏标题画面提供 `MODS` 入口，用于在 iPhone 或 iPad 上管理 Mod。电脑和手机界面支持简体中文与 English。

[下载最新版](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/latest) · 手机插件 1.5.2 · [使用说明](GUIDE.md) · [MITNC-1.1](LICENSE) · [上游 iOS 运行时](https://github.com/DeadAKJ/SDViosport)

> 本工具基于预编译的 SDViosport 运行时组装 IPA，手机管理器作为 SMAPI 插件加载。它不修改 App Store 应用。Windows 已实际生成 IPA，Linux 和 macOS 的 x64、ARM64 版本均通过了本地 Web 服务自检。尚未验证 Mac 图形界面启动、N 网真实账号授权或签名后的 iPhone / iPad 运行效果。

## 选择桌面发行包

从 [Releases](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases) 选择与系统及处理器匹配的文件，完整解压并保留附带文件。启动桌面工具无需安装 Python、Go 或 .NET。

| 系统 | 文件名 | 启动 |
| --- | --- | --- |
| Windows x64 | `StardewValley-iOS-Mod-Packer-vX.Y.Z-windows-x64.zip` | 双击 `StardewValley-iOS-Mod-Packer.exe` |
| Mac，Apple 芯片 | `StardewValley-iOS-Mod-Packer-vX.Y.Z-macos-arm64.zip` | 解压后打开 `StardewValley-iOS-Mod-Packer.app` |
| Mac，Intel | `StardewValley-iOS-Mod-Packer-vX.Y.Z-macos-x64.zip` | 解压后打开 `StardewValley-iOS-Mod-Packer.app` |
| Linux x86_64 | `StardewValley-iOS-Mod-Packer-vX.Y.Z-linux-x64.tar.gz` | 解压并在目录内运行 `./StardewValley-iOS-Mod-Packer` |
| Linux ARM64 | `StardewValley-iOS-Mod-Packer-vX.Y.Z-linux-arm64.tar.gz` | 解压并在目录内运行 `./StardewValley-iOS-Mod-Packer` |

macOS 目标版本为 11 及以上。应用使用本地 ad-hoc 签名，无 Apple Developer ID 签名和公证，系统可能阻止打开。Linux 包面向使用 glibc 的现代桌面发行版，保留 `lib` 目录及执行权限。可运行 `./StardewValley-iOS-Mod-Packer --self-test` 检查资源和本地服务。

### 数据位置

| 平台 | 数据目录 |
| --- | --- |
| Windows | `StardewValley-iOS-Mod-Packer.exe` 所在的可写目录 |
| macOS | `~/Library/Application Support/XLGIOS` |
| Linux | `$XDG_DATA_HOME/XLGIOS`，默认 `~/.local/share/XLGIOS` |

这里自动创建 `output` 和 `mod_library`。配置保存在 `settings.json`。游戏资源、存档以及 Mod 内部的路径保持原样。用户自行迁移旧版时，可以在关闭程序后将旧输出、Mod 库和设置分别移入上述位置，不要覆盖已有文件。

## 快速开始

1. 准备自己安装的 PC 版游戏和 [SMAPI](https://smapi.io/)。本次测试用游戏 1.6.15、SMAPI 4.5.2 与 Content Patcher 2.9.1。管理器最低要求 SMAPI 4.5.0。
2. 按上表启动程序，打开 [本机 WebUI](http://127.0.0.1:17816/)。旧网页升级后请先刷新。若未自动识别，请选择含 `Stardew Valley.dll` 的游戏目录。macOS 支持选择游戏包或其中的 `Contents/MacOS`。
3. 确认游戏目录。可以勾选电脑已装的 Mod、导入本地文件，或粘贴 Nexus Mods 链接。电脑端按清单补齐库中已有的必要前置，检测缺失和重复版本。首次建议仅选 Content Patcher。
4. 点击 **生成 IPA**，在「output」找到 `*-unsigned.ipa` 及同名 JSON 报告。请自行签名安装，例如使用 [Sideloadly](https://sideloadly.io/)。工坊不需要 Apple ID 或签名证书。
5. 建议先备份重要存档并用新存档测试。如果打包时勾选了「手机 Mod 管理器」，请等游戏载入标题画面，再点左上方的 **MODS** 按钮。

## 普通账号如何从网页安装

1. 在工坊或手机管理器中登录 N 网。浏览器和工坊需要使用同一个账号。
2. 粘贴星露谷的 HTTPS 页面链接，点「解析链接」并选择具体文件。电脑点「官网授权并安装」，手机点「官网授权」。工坊会拼出 N 网指定文件的[管理器下载页面](https://github.com/Nexus-Mods/NexusMods.App/blob/main/src/NexusMods.Abstractions.Telemetry/NexusModsURLBuilder.cs)。
3. 在官网按提示点 **Mod Manager Download** 或 **Slow Download**，再允许浏览器打开工坊或游戏。普通账号的临时参数 `key` 和 `expires` 来自 N 网，[无法从普通网页地址自行生成](https://github.com/Nexus-Mods/node-nexus-api/blob/master/docs/classes/_nexus_.nexus.md#getdownloadurls)。请勿分享带参数的链接。
4. 工坊只会自动安装刚才明确选择且匹配的文件。直接从浏览器收到的其他链接会先要求确认。电脑端自动加入打包清单，点「另装到电脑版游戏」才会写入电脑版 Mods 目录。手机端将 ZIP 装到游戏目录，完全关闭游戏再打开即可加载。

**Windows** 进入「设置」检查 `nxm://` 是否已开启。如果移动过 EXE 请重新关联。设置只修改当前用户的协议关联。Windows 的同一协议只能有一个默认程序，若已有 Vortex 或其他管理器，工坊不会强制覆盖。此处理器只接受星露谷下载链接。关闭接收会取消工坊自己的注册。

**iPhone / iPad** 自动唤起是实验功能，需要同时勾选「手机 Mod 管理器」和「手机自动接收 nxm 链接」并重新签名安装完整 IPA。请使用能签名嵌套 Framework 的工具。只替换插件 ZIP 无法添加系统协议。如果启动闪退且日志提示 `XLGIOSLinks.framework` 签名无效，请关闭自动接收后重新打包，使用相同的应用标识签名覆盖安装。收到链接后在标题画面处理。

如果浏览器未发起跳转、账号不符、授权过期或作者未提供管理器下载，可以重新走官网流程，或手动下载 ZIP 并导入。获得授权的 NXM 链接仍可直接粘贴。不要把地址中的 https 替换成 nxm。

## 手机上管理 Mod

| 位置 | 操作 |
| --- | --- |
| 我的模组 | 查看名称、版本、ID、缺少的必要前置。启用、停用、移除或从「移除记录」恢复。恢复后需手动启用。 |
| 添加模组 | 从系统「文件」选一个完整 ZIP，或粘贴 N 网链接，解析文件列表并选择安装。只安装信任的 Mod，插件可执行代码。 |
| N 网账号 | 在官网取得个人 API Key，返回游戏验证，查看账号名和会员状态，或退出登录。 |
| 中文 / EN | 默认跟随设备语言，手动选择保存在手机端 `XLGIOS/language.txt`。电脑端通过顶栏切换，选择保存在浏览器本地。 |

**改动在完全退出并重新打开游戏后生效。** 管理器不在已进入农场时修改加载中的 Mod。移除会把原目录移到 `XLGIOS/Backup`，停用会移到 `XLGIOS/Disabled`。核心管理器和触控组件受到保护。更新某个 Mod 前先备份其配置，移除旧版后再装新版。若要移除前置，应先停用依赖它的 Mod。

- 手机只导入 ZIP，每个文件最多 512 MiB，展开后最多 1.5 GiB、3 万项。支持包含多个独立 Mod 的 ZIP。手机端显示缺少的前置，需要自行补齐。电脑端还支持目录、7Z 和 RAR，后两种依赖 7-Zip。
- [SDViosport 首次运行逻辑](https://github.com/DeadAKJ/SDViosport/blob/81a2fba392ca9e6e8c7279af43bb96cecba235db/src/SDViOS/Loader/GameHost.cs#L282-L297)只会在手机的 Mods 目录为空时复制内置 Mod。旧用户请先备份存档和 Mods，更新 IPA 后完全退出游戏，解压工坊在本地生成的 Mods.zip，把整个 `XLGIOS.Manager` 文件夹更新到「文件 → 我的 iPhone / iPad → Stardew Valley → Mods」。正确路径为 `Mods/XLGIOS.Manager/manifest.json`。
- 若没有看到 MODS，先检查 `ErrorLogs/SMAPI-latest.txt` 和 `ErrorLogs/engine-latest.log`。管理器依赖 SMAPI 成功启动。发生启动崩溃时请在「文件」中把新装的 Mod 移出 Mods 再排查。不要在缺少必要扩展时覆盖保存原存档。

### 手机触控

标题动画、新游戏开场和允许跳过的剧情会在右上角显示 **▶▶ 跳过动画**。轻点一次即可跳过当前片段。使用标准事件系统并允许跳过的 MOD 剧情也支持。出现选项、正常游玩或加载资源时按钮会隐藏，剧情不会自动跳过。

- 标题画面的 **MODS** 会在游戏上方展开管理器。打开 **快捷键** 或 **⚙ → 快捷键** 可发送游戏按键。
- 创建角色时可直接拖动眼睛、头发和裤子的调色条。也可用上下键选中一行，点左右键微调，长按连续调节。每组从上到下依次为色相、饱和度和亮度。
- 点选姓名、农场名或喜爱物品即可原位编辑。用 iOS 键盘上的 **完成** 确认，或轻点空白处收起键盘。只有被键盘遮挡的输入框才会向上移动。
- 菜单默认显示手柄。金色选框跟随当前选项，方向键移动，A 确认，B 返回，背包界面用 L / R 切换分页。设置页的滑块和加减项可用左右键调节。点 **收起** 切换为直接点按，点 **手柄** 可恢复。部分第三方菜单只支持直接点按。
- 点工具格或按 L / R，按下时就切换物品。角色挥动工具时，最近一次选择最多保留 1.25 秒，动作结束后自动切换。底部工具栏和点击区域会一起上移，为 iOS 的主屏幕手势留出空间。底部横条的显示仍由 iOS 决定。
- 睡觉和其他问答框用方向键选中回答，按 **A** 确认。文字还没显示完时，第一次按 A 会先显示整句。钓鱼小游戏保留 ABXY，按住 **A** 或 **X** 让绿条上升，松开让它下降，**B** 取消钓鱼。
- 进入农场后，左摇杆移动，A 互动，X 使用工具，Y 打开菜单，B 返回，L / R 切换物品栏。**⚙** 可调整按键大小，进农场后还可设置游戏界面缩放。默认操作映射按电脑版标准键位设计。
- 这是电脑版游戏的触控适配。游戏内容和其他 Mod 的界面仍由各自的代码绘制。

### 快捷键和地图

- 点 **快捷键** 查看已启用 MOD 的按键。每次打开面板时会从各自的 `config.json` 读取键盘绑定。点 **管理** 可隐藏或恢复自动识别的项目，点 **＋ 添加** 可手动添加单键或组合键，例如 `End`、`F2`、`Ctrl + N`。手动项目和隐藏记录保存在 `XLGIOS/shortcuts.json`，不改动 MOD 的配置。写在代码里或使用特殊配置格式的按键可能需要手动添加。多个 MOD 绑定同一按键时，可能同时响应。
- 在地图上点地点，或用方向键移动选框，可查看地点信息。点地图空白处会停在当前页，用 **返回** 或 B 退出，L/R 切换分页。通过游戏[世界地图数据](https://stardewvalleywiki.com/Modding%3AWorld_map)添加地点和提示的 MOD 可以沿用此功能。仅更换地图贴图不会生成地点，自绘地图界面可能使用独立的点位与操作逻辑。
- 摇杆保护区覆盖摇杆和左下角外圈。从保护区起手并拖出仍按摇杆移动处理。区域外保留点按操作。

## 登录 Nexus Mods

- WebUI 选「登录 N 网」，手机选「N 网账号」。通过[N 网官网](https://www.nexusmods.com/users/myaccount?tab=api)获取个人 API Key，输入后调用官方 `/v1/users/validate.json` 核验。两端独立登录，不接受账号密码。密钥不写入工坊设置、IPA 或 Git。刷新网页或结束游戏进程后需重新登录。
- 支持 [普通 Mod 页面](https://www.nexusmods.com/stardewvalley/mods/1915)、带 `file_id` 的文件链接，以及同账号有效的 `nxm://stardewvalley/mods/…/files/…` 授权链接。直下受[账户和文件权限](https://github.com/Nexus-Mods/node-nexus-api/blob/master/docs/classes/_nexus_.nexus.md#getdownloadurls)限制。没有直下权限时，请在官网下载 ZIP 后导入。
- **可选网页 SSO**。只有 WebUI 支持。按 [Nexus Mods 官方 SSO 说明](https://github.com/Nexus-Mods/sso-integration-demo)取得本项目的应用标识后，在启动程序的进程环境中设置 `XLGIOS_NEXUS_SLUG`。程序会显示官方授权入口。未配置时使用个人 API Key 登录。项目未注册标识，也未借用其他应用的标识。公开发布前应核对[N 网 API 使用政策](https://help.nexusmods.com/article/114-api-terms-of-use)。

**Linux** 需要桌面环境提供 `xdg-open` 和 `xdg-mime`。设置中开启协议后会在当前用户的应用目录注册 `app.xlgios.desktop`。**macOS** 通过应用包声明 `nxm`，由系统管理默认程序。如果已有其他管理器接收链接，可以手动粘贴授权链接。三端都可通过文件夹和 ZIP 导入。7Z / RAR 另外需要 7-Zip，Linux 或 Mac 支持 PATH 中的 `7zz` 和 `7z`。

## 标签发布

维护者推送 `vX.Y.Z` 格式的正式版本标签时，[GitHub Actions](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/actions/workflows/release.yml) 会完成以下步骤。

1. 审核源文件列表，运行 Python 与 C# 测试。
2. 用 Windows 构建机并行运行三个平台的构建任务。Windows 使用 PyInstaller，macOS 使用 Zig 和本地签名，Linux 使用 Go。两个 Unix 平台各生成 x64 和 ARM64 版本。
3. 检查包内路径、处理器架构和校验值，在 Linux 与 macOS 对应架构运行服务自检。Windows 在构建时自检。
4. 五个制品都通过后，创建同名公开 Release，仅发布五个桌面包和 SHA256SUMS.txt。普通分支提交不会发版。在分支上手动触发工作流只做验证。

例如在 main 上提交更新后，使用一个尚未占用的版本号。

~~~sh
git tag -a v1.3.3 -m "Release v1.3.3"
git push origin v1.3.3
~~~

## 从源码构建

Windows x64 使用 PowerShell 7、Python 3.13 和 Go 1.25。公开发行包的构建不需要游戏、SMAPI 或个人账号，依赖版本见 `src/requirements.txt` 和 `desktop/dependencies.json`。Mac 打包所需的 rcodesign 会按固定校验值获取。

~~~powershell
python -m venv .venv
$python = (Resolve-Path .\.venv\Scripts\python.exe).Path
& $python -m pip install -r src/requirements.txt
& $python -m unittest discover -s src -p 'test_*.py'
$env:RELEASE_TAG = 'v1.3.3'
& $python src/release.py all
~~~

可将 `all` 替换为 `windows`、`linux` 或 `macos`。产物在 `dist`。开发时要从源码直接启动完整服务，可在自己的电脑准备 .NET 8 SDK、游戏和 SMAPI，依次运行 `src/prepare_runtime.py`、`src/build_mobile.py` 和 `src/server.py`。构建机只编译桌面工具和项目的 URL 入口，所有需要游戏的步骤都留在用户本机。

## 许可与来源


本项目原创代码和文档使用 [MITNC-1.1 · MIT + No Capture](LICENSE)，标识为 `LicenseRef-MITNC-1.1`，采用[上游 v1.1 模板](https://github.com/the-shop/mitnc/tree/v1.1)。这是一份附带限制的源码可用许可。SDViosport、SMAPI、游戏、第三方库和各 Mod 保留各自的许可及权利。包含游戏本体的 IPA 仅供个人使用，请勿上传或分发。
