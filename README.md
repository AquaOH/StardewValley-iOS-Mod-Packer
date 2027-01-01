# Stardew Valley iOS Mod Packer

**English** · [简体中文](README.zh-CN.md)

Build a personal **Stardew Valley IPA** on Windows, macOS or Linux using your PC game, SMAPI and mods. The desktop web interface handles packaging. On iPhone or iPad, the optional **XLGIOS Mod Manager** adds a mod library, touch controls and shortcuts. Both interfaces support English and Simplified Chinese.

[Download the desktop packer](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/latest) · [Build your first IPA](#build-your-first-ipa) · [Upgrade an existing installation](#upgrades-and-troubleshooting) · [Edit configs](#edit-a-mods-config) · [Touch controls](#touch-controls) · [中文指南](GUIDE.md)

**Desktop v1.4.3 · In-game manager v1.6.0**

| What changed | How to use it |
| --- | --- |
| **New in v1.4.3** | Open **MODS → My mods → Config** to change mod settings, save a local backup, or restore the previous version. |
| Startup compatibility | The packer includes missing PC dependencies and adapts a temporary copy of SMAPI for iOS. Leave automatic `nxm://` handling off for the default compatibility mode. |
| In-game mod library | Open **MODS** on the title screen to install ZIPs, manage dependencies, or restore removed mods. |
| Touch and gamepad controls | Use the gold focus ring, edit text in place, adjust character colors, and switch tools above the iOS gesture area. |
| Shortcuts and map labels | **Keys** detects bindings in mod configs. Select a map marker to view its location details. |
| Scene, dialogue and fishing controls | Tap **Skip scene** where supported. Confirm a highlighted answer with **A**. Hold **A** or **X** to raise the fishing bar. |

**Before building**, install the PC game, [SMAPI](https://smapi.io/) 4.5.0 or later and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). You need the SDK for every IPA build, including builds without the manager. Sign the resulting IPA separately.

This project uses [SDViosport](https://github.com/DeadAKJ/SDViosport) and leaves the App Store installation untouched. The repository and public downloads exclude game files, IPAs, SMAPI binaries, player mods, compiled mobile plugins and personal signing materials.

**Tested configuration.** Windows generated an IPA from Stardew Valley 1.6.15, SMAPI 4.5.2 and Content Patcher 2.9.1. A signed build ran on an iPhone 13 mini with five code mods and two content packs. Testing covered the title screen, character creation, farm controls, the toolbar, map labels and shortcuts. The macOS and Linux packages have service checks. The macOS graphical launcher, iPad gameplay and live Nexus sign-in remain unverified. Individual mods may require desktop-only libraries or custom controls.

## Download and launch

Pick the archive for your computer from [Releases](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases). Each filename starts with `StardewValley-iOS-Mod-Packer-vX.Y.Z-`. Extract the entire archive and keep its files together.

| Computer | Filename ending | How to start |
| --- | --- | --- |
| Windows x64 | `windows-x64.zip` | Double-click `StardewValley-iOS-Mod-Packer.exe` in a writable folder. |
| Mac with Apple silicon | `macos-arm64.zip` | Open `StardewValley-iOS-Mod-Packer.app`. |
| Mac with Intel processor | `macos-x64.zip` | Open `StardewValley-iOS-Mod-Packer.app`. |
| Linux x86_64 | `linux-x64.tar.gz` | Run `./StardewValley-iOS-Mod-Packer` in the extracted folder. |
| Linux ARM64 | `linux-arm64.tar.gz` | Run `./StardewValley-iOS-Mod-Packer` in the extracted folder. |

The desktop app includes its Python runtime. Extract the full archive before launching it. The packer keeps your PC game files unchanged during IPA creation.

- **macOS** targets macOS 11 or later. The app has an ad hoc signature and has not been signed with an Apple Developer ID or notarized. macOS may block it from opening.
- **Linux** targets desktop distributions that use glibc. Keep the `lib` directory and preserve executable permissions. Run `./StardewValley-iOS-Mod-Packer --self-test` to check bundled resources and the local service.

## Build your first IPA

1. Install the prerequisites above. Run `dotnet --list-sdks` to check that an 8.x SDK is available.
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
| **My mods** | View names, versions, IDs, and missing dependencies. Edit settings, enable, disable, or remove mods. Restore removed mods from **Backups**, then enable them manually. |
| **Add mods** | Import a ZIP from Files or resolve a Nexus link and select a download. Install only mods you trust, since they can execute code. |
| **Account** | Sign in with a personal API key, check your username and membership, or sign out. |
| **中文 / EN** | Switch languages. The manager initially follows the device language and saves your selection in `XLGIOS/language.txt`. The desktop interface remembers its language in the browser. |

Disabled mods move to `XLGIOS/Disabled`. Removed mods move to `XLGIOS/Backup`. The manager and touch controls are protected. Back up a mod's configuration before removing it to install an update. Disable dependent mods before removing a dependency.

Mobile imports support ZIP files up to 512 MiB, with a maximum of 1.5 GiB unpacked and 30,000 entries. One ZIP can contain several mods. Install missing dependencies separately on the device. Desktop imports also support folders, 7Z, and RAR. For 7Z and RAR, install 7-Zip. Linux and macOS can use `7zz` or `7z` on PATH.

### Edit a mod's config

1. On the title screen, open **MODS → My mods → Config** next to a mod. This edits its existing `config.json` on the device. If the file is missing, enable the mod and restart the game once. Some mods never create a config.
2. Tap a toggle, or tap a value and choose **Apply**. Open groups and lists to edit nested values. For a list, **Edit list as JSON** lets you change its length. Use a decimal point for numbers. **Apply** changes the draft only.
3. Tap **Save**, then quit and reopen the game. **Back** goes up one level. At the top level, you can discard an unsaved draft. **Restore** loads the previous local backup into the draft. Review it and tap **Save** to restore it.

The manager edits enabled and disabled mods and keeps one previous version per mod in `XLGIOS/ConfigBackups`. It preserves comments and formatting outside the edited value. If the file changes while you edit, reopen it before saving. Configs and their backups may contain personal information. Keep them private.

The editor accepts UTF-8 JSON objects up to 1 MiB and 20,000 values. It checks JSON syntax and basic types. Each mod defines its own allowed values and key names. Built-in components and mods with custom storage are outside the editor's scope.

### Upgrades and troubleshooting

**Updating the IPA alone can leave the old mobile plugin installed.** [SDViosport copies bundled mods](https://github.com/DeadAKJ/SDViosport/blob/81a2fba392ca9e6e8c7279af43bb96cecba235db/src/SDViOS/Loader/GameHost.cs#L282-L297) only when the device’s `Mods` folder is empty.

1. Back up `Saves` and `Mods`, then fully quit the game. For startup fixes, rebuild and sign the IPA with the same app identifier before installing it over the existing app.
2. In the desktop app, select **In-game mod manager** and export **Mods.zip**. Extract the archive and copy just `Mods/XLGIOS.Manager` into the game’s `Mods` directory in Files. Keep the other mods and `SDViOSTouchControls` in place.
3. Check that `Mods/XLGIOS.Manager/manifest.json` shows `1.6.0`. Avoid a nested `Mods/Mods` directory. Restart the game and look for **MODS** on the title screen.

| Symptom | What to check |
| --- | --- |
| The IPA closes immediately | If the crash report mentions an invalid `XLGIOSLinks.framework` signature, turn off **Receive nxm links on iOS**, rebuild, and sign again. |
| The manager is missing or mods were skipped | Check `ErrorLogs/SMAPI-latest.txt` for the manager version, loaded mods and missing dependencies. Check `ErrorLogs/engine-latest.log` if SMAPI did not start. |
| A new mod causes a crash | Move the new mod out of `Mods` using Files and restart. Avoid saving over an existing farm while required expansions are missing. |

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

After committing your changes to `main`, push an unused tag in the form `vX.Y.Z`. Replace the example tag below with your chosen version.

~~~sh
git tag -a v1.4.4 -m "Release v1.4.4"
git push origin v1.4.4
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
dotnet run --project tests/MobileTests.csproj -c Release
$env:RELEASE_TAG = 'v1.4.3'
& $python src/release.py all
~~~

Replace `all` with `windows`, `linux`, or `macos` to build one platform. Packages are written to `dist`.

To run the full service from source, install the .NET 8 SDK, the game, and SMAPI on your computer. Run `src/prepare_runtime.py`, `src/build_mobile.py`, and `src/server.py` in that order with the virtual environment's Python interpreter. All steps that require the game run locally.

## License and credits

The original code and documentation are licensed under the [MIT License](LICENSE) (SPDX identifier `MIT`). SDViosport, SMAPI, Stardew Valley, third-party libraries and individual mods retain their respective licenses and rights.

Keep IPAs containing the game for personal use. Do not upload or redistribute them.
