# Stardew Valley iOS Mod Packer · 操作指南

**只提供打包工具。** 仓库和 Release 不包含星露谷游戏本体、IPA、SMAPI 二进制文件、玩家 Mod 或已编译的手机管理器。需要自行准备电脑版游戏和 [SMAPI](https://smapi.io/)。首次打包从 [SDViosport](https://github.com/DeadAKJ/SDViosport/releases/tag/latest) 获取运行时并在本机校验 SHA-256。也可提前将已验证的运行时放在数据目录的 `runtime/StardewValley-iOS.ipa`。

生成 IPA 需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。打包器在临时目录里适配 SMAPI 的资源路径和日志功能，保留电脑游戏原文件。勾选「手机 Mod 管理器」时会在本机编译该插件。默认兼容模式支持手动粘贴授权链接和导入 ZIP，手机自动接收 `nxm://` 需要单独开启。

## 普通账号接收 nxm 链接

Windows 和 Linux 在设置中开启 nxm 接收，macOS 由系统管理默认应用。手机自动唤起需勾选「手机 Mod 管理器」和「手机自动接收 nxm 链接」，并签名安装完整 IPA。如果签名工具无法正确签署嵌套组件，请使用默认兼容模式。用同一个 N 网账号登录浏览器和工坊，粘贴普通链接，选文件，点「官网授权并安装」或「官网授权」。在 N 网选择 Slow Download，允许打开工坊或游戏。已选择的匹配文件将自动下载，其他外部链接需要确认。

网页链接不包含有效的临时授权。请通过官网生成，不要手动改前缀。电脑端下载完成后，默认加入 IPA 打包清单。需要给电脑游戏安装时点「另装到电脑版游戏」。手机端请回到标题画面处理，装好后完全关闭并重开游戏。

## 手机 MODS 管理器

首次安装新版 IPA 后，等待 SMAPI 加载，在游戏标题画面点左上角的 **MODS**。手机端可导入 ZIP、登录 Nexus Mods、解析链接、停用、恢复和移除模组。修改后完全退出并重启游戏。点 EN / 中文可以切换界面语言。

升级到 v1.5.0 时，请先备份存档和 MOD，重新打包并覆盖安装 IPA。若手机仍加载旧插件，请按[升级步骤](README.zh-CN.md#从旧版升级)更新 XLGIOS.Manager 和 SDViOSTouchControls。仅导出 Mods.zip 无法更新游戏中的 Harmony 挂接点。

### 编辑模组配置

1. 在标题画面打开 **MODS → 我的模组**，点模组右侧的 **配置**。编辑器读取手机上该模组已有的 `config.json`。文件不存在时，可先启用模组并重启一次游戏。部分模组不会生成配置文件。
2. 点开关切换状态，或点数值、文本并选择 **应用**。进入分组或列表可逐项编辑。要增减列表项，可选 **编辑整个列表 · JSON**。小数请使用英文小数点。**应用** 只修改草稿。
3. 点 **保存** 后完全退出并重启游戏。点 **上一级** 返回父分组，在最外层点 **返回** 可以放弃未保存的修改。点 **上次备份** 只载入草稿，确认内容后再点 **保存** 即可恢复。

已启用和已停用的普通模组都可以编辑。保存时会在 `XLGIOS/ConfigBackups` 为该模组保留一份上次配置，未编辑部分的注释和排版保持原样。如果文件已被其他程序修改，请重新打开配置。配置和备份可能包含个人信息，请勿公开分享。

支持不超过 1 MiB、最多 20,000 个值的 UTF-8 JSON 对象。编辑器检查 JSON 语法和基本类型，具体取值范围和键名由模组决定。内置组件和使用其他存储方式的模组不支持此功能。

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

## 第一次使用

1. Windows 双击 **StardewValley-iOS-Mod-Packer.exe**，macOS 打开 **StardewValley-iOS-Mod-Packer.app**，Linux 运行 `./StardewValley-iOS-Mod-Packer`。默认浏览器会打开 [本机 WebUI](http://127.0.0.1:17816/)。程序只监听本机，无需安装 Python。完整保留程序目录。Mac 应用未经 Apple 公证。
2. 看顶部的游戏版本和 SMAPI 版本。未自动找到时，点「更换目录」粘贴含有 `Stardew Valley.dll`、`Content`、`StardewModdingAPI.dll` 和 `smapi-internal` 的电脑游戏目录。需要先在电脑上安装 [SMAPI](https://smapi.io/)。
3. 首次建议仅勾选 **Content Patcher** 测试。它是加载内容包的框架，本身通常不会让游戏画面发生明显变化。勾选手机管理器后，程序才会在本机编译并加入该组件。
4. 核对右侧清单，点 **生成 IPA**，等待文件校验通过。点「输出目录」获取以 `-unsigned.ipa` 结尾的文件。相邻的 JSON 报告记录版本、所选 Mod、SHA-256 和验证范围。每次生成新文件，不覆盖旧包。
5. 使用自己的签名方式安装。Windows 可使用 [Sideloadly 官网](https://sideloadly.io/) 提供的工具，依照官网要求准备环境，连接 iPhone / iPad，选设备，将完整 IPA 拖入签名工具并按提示签名安装。本工坊不接收 Apple ID、证书或密码。
6. 首次运行让程序完成初始化，建议开新档测试。先另行备份重要存档。运行时随包带有屏幕触控组件，游戏资源、SMAPI 和所选 Mod 都已经装入一个 IPA。

网页右上角的电源图标可以关闭本地服务。所有标签页关闭、约 1 小时没有活动时程序也会自动退出。

## 文件位置

Windows 使用程序旁边的 `output` 和 `mod_library`。Mac 的数据根目录是 `~/Library/Application Support/XLGIOS`，Linux 默认是 `~/.local/share/XLGIOS`。各平台均使用相同的英文目录名和 `settings.json`，可以从界面点「输出目录」直接打开。

## 添加 Mod

- **电脑已有**　自动扫描游戏的 Mods 目录，包括 Stardrop 多层目录。勾选需要的条目即可。
- **粘贴 N 网链接**　例如 [Content Patcher](https://www.nexusmods.com/stardewvalley/mods/1915)。点「解析链接」，可以根据清单的 Nexus 编号匹配本机版本。无需登录即可使用已有版本或打开手动下载页。
- **N 网在线下载**　点「登录 N 网」并验证[个人 API Key](https://www.nexusmods.com/users/myaccount?tab=api)，解析后选择具体文件再下载。密钥只在当前页面使用，刷新后重新填写。直接下载受[官网权限](https://github.com/Nexus-Mods/node-nexus-api/blob/master/docs/classes/_nexus_.nexus.md#getdownloadurls)限制。普通账号可配合同账号的有效 `nxm://stardewvalley/mods/…/files/…?key=…&expires=…` 链接使用，也可在网页手动下载。不要将 API Key 或授权链接发给他人。
- **本地文件**　拖入 ZIP，或用「选择文件」添加多个压缩包。7Z 和 RAR 使用本机 7-Zip，Mac 和 Linux 可从 PATH 查找 7zz 或 7z。也可点「添加文件夹」直接选已解压的完整 Mod。每个压缩包或文件夹上限 1 GiB，解包上限 3 GiB、4 万项。必须含有效的 `manifest.json`，不支持裸 DLL、纯 XNB 替换包或安装程序。
- **依赖**　自动带上库里唯一匹配的必要前置，检查清单声明的最低 SMAPI 版本、前置数字版本及重名。缺少前置时先导入对应 Mod。有多个同 ID 版本时请明确选一个。选新版本会替换旧选择。部分 Mod 的作者会在说明里另列要求，请一并查看。
- **文件与隐私**　导入文件保存在「mod_library」，可通过列表右上角的文件夹图标查看。清空选择不会删除任何文件。默认跳过各 Mod 根目录的 `config.json`，可勾选沿用。打包不包含电脑存档、备份、Steam 客户端、Windows EXE 或网页中的 API Key。其他 Mod 自带数据仍可能进入包内，请只使用可信的 Mod，打出的游戏包留作个人使用。没有发布或上传功能。

## 手机上看不到 Mod 时

先打开 iOS「文件」→「我的 iPhone」或「我的 iPad」→「Stardew Valley」。若手机同时安装多个版本，选择含有 `ErrorLogs` 和 `Mods` 的移植版目录。

- 在 `ErrorLogs/SMAPI-latest.txt` 中查看已加载和跳过的 Mod。启动失败或回到原版时查看 `ErrorLogs/engine-latest.log`。进入标题画面本身不能证明 SMAPI 已正常加载。
- [上游启动逻辑](https://github.com/DeadAKJ/SDViosport/blob/81a2fba392ca9e6e8c7279af43bb96cecba235db/src/SDViOS/Loader/GameHost.cs#L282-L297)只在手机 Mods 目录为空时复制整包里的 Mod。覆盖安装已有版本时，可用「仅导出 Mods.zip」，解压后将内层各 Mod 文件夹合并到手机的 Mods 下。保留 SDViOSTouchControls，避免出现 Mods/Mods。备份后再更换旧版本，避免重复安装同一 Mod。
- 若大整合包闪退，先减少到 Content Patcher，再分批添加。依赖桌面系统组件、特殊按键或复杂运行时修改的 Mod 可能不兼容。依赖扩展地图的存档不宜在缺 Mod 的情况下保存。
- 测试包使用 PC 1.6.15、SMAPI 4.5.2、Content Patcher 2.9.1。运行时声明 iOS 14.0 及以上、ARM64。Windows 打包并签名后，已在 iPhone 13 mini 上验证游戏启动、模组加载、农场操作、地图和快捷键。iPad、RAR 导入和 N 网真实账号下载仍待验证。

## 原理与来源

本工具使用 [DeadAKJ/SDViosport](https://github.com/DeadAKJ/SDViosport) 的[预编译 iOS 运行时](https://github.com/DeadAKJ/SDViosport/releases/tag/latest)，按[本体文件清单](https://github.com/DeadAKJ/SDViosport/blob/81a2fba392ca9e6e8c7279af43bb96cecba235db/tools/bundle_game.py)从自己的 PC 安装目录组装 IPA。保留运行时的 iOS 版 MonoGame 和 Harmony，沿用上游触控组件。这个过程无需在 Windows 上重新编译 iOS 原生代码，也不会修改 App Store 应用。第三方移植的兼容性与 SMAPI 官方支持的平台有区别。

固定运行时文件为 `runtime/StardewValley-iOS.ipa`。其 SHA-256 为 `5fa6b31b38e51f8d83d58252127a5197f52d71cd204125ec941d75d602b4fe27`。GitHub 的 latest 标签可能变化。请勿直接用其他 IPA 替换。N 网接入仅用于本机个人测试，相关限制见 [Nexus Mods API 使用说明](https://help.nexusmods.com/article/114-api-terms-of-use)。

## 源码与复现

安装 Python 3.13 和 .NET 8 SDK，在项目根目录创建并激活 Python 虚拟环境，运行 python -m pip install -r src/requirements.txt。准备好本机游戏和 SMAPI 后，依次用 Python 运行 src/prepare_runtime.py、src/build_mobile.py 和 src/server.py。

- `python -m unittest discover -s src -p 'test_*.py'` 运行清单、依赖、压缩包、来源检查、运行时与 N 网模拟测试。
- 安装 playwright 并准备好本机 Edge 后，`python src/test_web.py` 在临时目录测试浏览器流程。加上 `--build` 会在临时目录实际打包。浏览器测试使用装有 Content Patcher 的本机游戏，其中 SVE 依赖测试在已安装对应 Mod 时执行。
