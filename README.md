# Stardew Valley iOS Mod Packer

**English** · [简体中文](README.zh-CN.md)

Build an unsigned iOS IPA on Windows, macOS, or Linux using your own PC copy of Stardew Valley, SMAPI, and mods. The optional **XLGIOS Mod Manager** adds a **MODS** button to the title screen so you can manage mods directly on your iPhone or iPad. Both interfaces support English and Simplified Chinese.

[Download the latest release](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/latest) · [Chinese user guide](GUIDE.md) · [License](LICENSE) · [Upstream iOS runtime](https://github.com/DeadAKJ/SDViosport)

**Bring your own game and mods.** The repository and release packages exclude the game, IPA files, SMAPI binaries, player mods, and the compiled in-game manager. Your game files and build outputs stay on your computer.

The packer uses [SDViosport](https://github.com/DeadAKJ/SDViosport) to run the PC game on iOS. It leaves the App Store installation untouched. Windows has been tested through IPA creation. The local web service passed self-tests on both x64 and ARM64 versions of macOS and Linux. The macOS graphical launcher, live Nexus account authorization, and gameplay on a signed iPhone or iPad build still need verification.

## Download and launch

Pick the archive for your computer from [Releases](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases). Each filename starts with `StardewValley-iOS-Mod-Packer-vX.Y.Z-`. Extract the entire archive and keep its files together.

| Computer | Filename ending | How to start |
| --- | --- | --- |
| Windows x64 | `windows-x64.zip` | Double-click `StardewValley-iOS-Mod-Packer.exe` in a writable folder. |
| Mac with Apple silicon | `macos-arm64.zip` | Open `StardewValley-iOS-Mod-Packer.app`. |
| Mac with Intel processor | `macos-x64.zip` | Open `StardewValley-iOS-Mod-Packer.app`. |
| Linux x86_64 | `linux-x64.tar.gz` | Run `./StardewValley-iOS-Mod-Packer` in the extracted folder. |
| Linux ARM64 | `linux-arm64.tar.gz` | Run `./StardewValley-iOS-Mod-Packer` in the extracted folder. |

The desktop tool includes its runtime. Building an IPA requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). The packer adapts SMAPI's content paths and console logging in a temporary directory. Your PC installation stays unchanged.

- **macOS** targets macOS 11 or later. The app has an ad hoc signature and has not been signed with an Apple Developer ID or notarized. macOS may block it from opening.
- **Linux** targets desktop distributions that use glibc. Keep the `lib` directory and preserve executable permissions. Run `./StardewValley-iOS-Mod-Packer --self-test` to check bundled resources and the local service.

## Build your first IPA

1. Install the PC game and [SMAPI](https://smapi.io/). The tested setup used Stardew Valley 1.6.15, SMAPI 4.5.2, and Content Patcher 2.9.1. The in-game manager requires SMAPI 4.5.0 or later.
2. Launch the packer and open the [local web interface](http://127.0.0.1:17816/). Refresh any tab left open from a previous version. Select **EN** in the top bar to switch to English.
3. Check the game version and folder. If detection fails, select **Change folder** and enter the directory containing `Stardew Valley.dll`. On macOS, you can select the game bundle or its `Contents/MacOS` directory.
4. Select installed mods, import files or folders, or paste a Nexus Mods link. The packer selects required dependencies available in your library and flags missing or duplicate versions. For a first test, start with Content Patcher alone.
5. Select **In-game mod manager** to compile the manager locally. Leave **Receive nxm links on iOS** unchecked for the default compatibility mode. The manager can still import ZIPs and accept pasted authorized links.
6. Click **Build IPA**. The first build downloads the [SDViosport runtime](https://github.com/DeadAKJ/SDViosport/releases/tag/latest) and verifies its SHA-256 digest. You can also place the verified runtime at `runtime/StardewValley-iOS.ipa` under the data directory before building.
7. Open **Output folder** to find the `*-unsigned.ipa` file and its JSON report. Sign and install the IPA with your preferred tool, such as [Sideloadly](https://sideloadly.io/). The packer itself needs no Apple ID or signing certificate.

Back up important saves and use a new save for testing. If you included the manager, look for **MODS** in the upper-left corner of the title screen after SMAPI loads.

## Where your files go

| Platform | Data directory |
| --- | --- |
| Windows | The folder containing `StardewValley-iOS-Mod-Packer.exe` |
| macOS | `~/Library/Application Support/XLGIOS` |
| Linux | `$XDG_DATA_HOME/XLGIOS`, usually `~/.local/share/XLGIOS` |

The packer creates `output` and `mod_library` here and saves preferences in `settings.json`. It preserves the original paths inside mods and leaves game assets and saves in place. To migrate from an older release, close the app first and copy your old outputs, library, and settings into this directory. Back up any files that would be overwritten.

## Nexus Mods

### Sign in

Select **Sign in to Nexus** on the desktop or **Account** in the mobile manager. Get a [personal API key from Nexus Mods](https://www.nexusmods.com/users/myaccount?tab=api) and paste it into the app. The packer validates it through the official `/v1/users/validate.json` endpoint. Never enter your account password in the packer.

Sign in separately on each device. The key stays in memory and is cleared when you refresh the web page or quit the game. It is excluded from the settings file, IPA, and Git repository.

### Install with a standard account

1. Use the same Nexus account in your browser and the packer or in-game manager.
2. Paste a [Stardew Valley mod page](https://www.nexusmods.com/stardewvalley/mods/1915) or a link containing `file_id`. Select **Resolve**, then choose the file you want.
3. Select **Authorize & install** on desktop or **Authorize** on mobile. This opens the [Nexus manager download page](https://github.com/Nexus-Mods/NexusMods.App/blob/main/src/NexusMods.Abstractions.Telemetry/NexusModsURLBuilder.cs) for that file.
4. On Nexus, choose **Mod Manager Download** or **Slow Download** as prompted. Allow the browser to open the packer or game. Only the file you just selected can install automatically. Other incoming links require confirmation.

On desktop, the mod joins your IPA build list. Select **Also install on PC** only if you want to copy it to the PC game's Mods folder. On iOS, return to the title screen to process the download, then fully quit and reopen the game.

You can also paste a valid `nxm://stardewvalley/mods/…/files/…` link. [Nexus issues the temporary authorization](https://github.com/Nexus-Mods/node-nexus-api/blob/master/docs/classes/_nexus_.nexus.md#getdownloadurls) for standard accounts. Changing `https` to `nxm` cannot generate the required `key` and `expires` values. Keep authorized links private. If authorization expires, the browser fails to open the app, or the author offers no manager download, retry on Nexus or import a manually downloaded ZIP.

### Link handling by platform

- **Windows** — Enable `nxm://` in **Settings**. Register it again after moving the EXE. The packer changes only the current user's association and leaves another manager's registration intact. Disabling it removes the packer's own registration.
- **Linux** — The desktop environment needs `xdg-open` and `xdg-mime`. Enabling the handler registers `app.xlgios.desktop` in your user applications directory.
- **macOS** — The app bundle declares the `nxm` scheme. macOS manages the default handler.
- **iPhone and iPad** — Automatic link handling is experimental. Enable both the manager and **Receive nxm links on iOS**, then sign the entire IPA including nested frameworks. Updating the plugin ZIP alone cannot register the scheme. If a crash report mentions an invalid signature for `XLGIOSLinks.framework`, rebuild with automatic handling off and sign the new IPA with the same app identifier.

**Optional desktop SSO.** The [official SSO integration](https://github.com/Nexus-Mods/sso-integration-demo) requires a project-specific application slug from Nexus Mods. Set `XLGIOS_NEXUS_SLUG` before starting the desktop tool to enable browser authorization. This project has no registered slug and uses personal API keys by default. Review the [Nexus Mods API policy](https://help.nexusmods.com/article/114-api-terms-of-use) before distributing an integration.

## Manage mods on iPhone or iPad

Open **MODS** on the title screen. **Fully quit and reopen the game after making changes.** The manager does not modify loaded mods while you are playing on a farm.

| Screen | What you can do |
| --- | --- |
| **My mods** | View names, versions, IDs, and missing dependencies. Enable, disable, or remove mods. Restore removed mods from **Backups**, then enable them manually. |
| **Add mods** | Import a ZIP from Files or resolve a Nexus link and select a download. Install only mods you trust, since they can execute code. |
| **Account** | Sign in with a personal API key, check your username and membership, or sign out. |
| **中文 / EN** | Switch languages. The manager initially follows the device language and saves your selection in `XLGIOS/language.txt`. The desktop interface remembers its language in the browser. |

Disabled mods move to `XLGIOS/Disabled`. Removed mods move to `XLGIOS/Backup`. The manager and touch controls are protected. Back up a mod's configuration before removing it to install an update. Disable dependent mods before removing a dependency.

Mobile imports support ZIP files up to 512 MiB, with a maximum of 1.5 GiB unpacked and 30,000 entries. One ZIP can contain several mods. Install missing dependencies separately on the device. Desktop imports also support folders, 7Z, and RAR. For 7Z and RAR, install 7-Zip. Linux and macOS can use `7zz` or `7z` on PATH.

### Upgrades and troubleshooting

[SDViosport copies bundled mods on first launch](https://github.com/DeadAKJ/SDViosport/blob/81a2fba392ca9e6e8c7279af43bb96cecba235db/src/SDViOS/Loader/GameHost.cs#L282-L297) only when the device's Mods folder is empty. To upgrade an existing installation, back up your saves and mods, update the IPA, and fully quit the game. Export **Mods.zip** from the desktop tool with the manager selected. Extract it and copy the entire `XLGIOS.Manager` folder to **Files → On My iPhone or iPad → Stardew Valley → Mods**. Check that the manifest is at `Mods/XLGIOS.Manager/manifest.json`.

If **MODS** is missing, check `ErrorLogs/SMAPI-latest.txt` and `ErrorLogs/engine-latest.log`. The manager requires SMAPI to start successfully. If the game crashes at launch, move recently added mods out of Mods using Files. Avoid saving over an existing farm while required expansions are missing.

### Touch controls

Tap **▶▶ Skip scene** in the upper right during the title animation, the new-game intro or a skippable cutscene. The button uses the game’s own skip action, including for standard mod events. It hides during choices, regular gameplay and loading. It never skips a scene automatically.

- Open **MODS** on the title screen. **Keys** opens the shortcut panel. It also appears under **⚙ → Hotkeys**.
- In character creation, drag a color slider directly, or select a row with up/down and tap left/right to adjust one step. Hold to repeat. Each picker has hue, saturation and brightness controls.
- Tap a character creation field to edit in place. The field moves up only when the iOS keyboard would cover it. Tap **Done** on the keyboard to confirm, or tap outside to dismiss it.
- Menus start with a gold focus ring. Move with the arrows, confirm with A, and go back with B. L / R switch inventory tabs. Left and right adjust sliders and plus/minus options. Use **Hide** for direct touch or **Pad** to restore menu navigation. Some mod menus require direct taps.
- Tap a toolbar slot or press L / R to switch items on touch-down. The most recent request can wait up to 1.25 seconds for a tool animation to finish. The toolbar and touch targets stay above the bottom gesture area. iOS controls the Home indicator.
- When going to bed or answering a question, select a response with the arrows, then press **A**. If the text is still appearing, the first tap finishes the line. During the fishing minigame, hold **A** or **X** to lift the bar and release to let it drop. **B** cancels fishing.
- On the farm, drag the stick to move. A interacts, X uses tools, Y opens the menu, B goes back, and L / R cycle inventory slots. These bindings assume the default PC controls. In **⚙**, change button size or adjust game UI scaling once a farm is loaded.
- This touch layer runs on the PC game. Individual game screens and custom mod menus retain their own layouts.

### Shortcuts and maps

Tap **Keys** for actions from enabled mods. The manager reads keyboard bindings in each mod's local `config.json` when the panel opens. Use **Manage** to hide or restore detections. Choose **＋ Add** for a key or chord such as `End`, `F2`, or `Ctrl + N`. Custom shortcuts and hidden keys are saved in `XLGIOS/shortcuts.json`. Mod settings are left intact. Hardcoded bindings and custom formats may need manual entries. Only keyboard shortcuts are supported. Two mods listening for the same key may both respond.

Taps on the map select locations. The focus outline and location label follow the selected marker. Tapping empty space leaves the page open. Use **Back** or B to leave it, or L/R to change tabs. The manager reads the current map's live points, including standard [modded world map tooltips](https://stardewvalleywiki.com/Modding%3AWorld_map). A texture overlay by itself has no location data. Standalone custom map menus may use their own input and rendering.

Touches beginning in the lower-left stick area stay with the stick while you drag. Touching outside the protected area still works normally.

## Publish a release

After committing your changes to `main`, push an unused tag in the form `vX.Y.Z`. Replace `v1.3.3` in both commands with your chosen version.

~~~sh
git tag -a v1.3.3 -m "Release v1.3.3"
git push origin v1.3.3
~~~

[GitHub Actions](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/actions/workflows/release.yml) checks the source inventory, runs Python and C# tests, and builds all three platforms in parallel on Windows runners. Windows uses PyInstaller, macOS uses Zig and ad hoc signing, and Linux uses Go. The workflow checks archive contents, architectures, and hashes, then runs service self-tests on both Linux and macOS architectures. Windows runs its self-test during the build.

Once all five packages pass, the workflow publishes them and `SHA256SUMS.txt` in a public release. Branch pushes do not publish a release. Manual runs on a branch are for verification only.

## Build from source

Use PowerShell 7, Python 3.13, and Go 1.25 on Windows x64. Public builds require no game installation, SMAPI files, or personal accounts. Dependencies are pinned in `src/requirements.txt` and `desktop/dependencies.json`. The build downloads rcodesign for Mac packaging and verifies its checksum.

~~~powershell
python -m venv .venv
$python = (Resolve-Path .\.venv\Scripts\python.exe).Path
& $python -m pip install -r src/requirements.txt
& $python -m unittest discover -s src -p 'test_*.py'
$env:RELEASE_TAG = 'v1.3.3'
& $python src/release.py all
~~~

Replace `all` with `windows`, `linux`, or `macos` to build one platform. Packages are written to `dist`.

To run the full service from source, install the .NET 8 SDK, the game, and SMAPI on your computer. Run `src/prepare_runtime.py`, `src/build_mobile.py`, and `src/server.py` in that order with the virtual environment's Python interpreter. All steps that require the game run locally.

## License and credits

The original code and documentation use the [MITNC-1.1 · MIT + No Capture license](LICENSE), identifier `LicenseRef-MITNC-1.1`, based on the [upstream v1.1 template](https://github.com/the-shop/mitnc/tree/v1.1). This is a source-available license with restrictions. SDViosport, SMAPI, Stardew Valley, third-party libraries, and individual mods retain their respective licenses and rights.

Keep IPAs containing the game for personal use. Do not upload or redistribute them.
