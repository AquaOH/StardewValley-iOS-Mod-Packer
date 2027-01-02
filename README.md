# Stardew Valley iOS Mod Packer

**English** · [简体中文](README.zh-CN.md) · [Download v1.5.0](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/tag/v1.5.0)

Build an IPA for your iPhone or iPad from your own PC copy of Stardew Valley. Pick mods in a local web interface, then manage them in the game from **MODS** on the title screen.

The download includes the desktop tool only. You supply the game, mods and signing credentials. Keep your IPA private.

## Get started

Install [SMAPI](https://smapi.io/) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). We tested Stardew Valley **1.6.15** with **SMAPI 4.5.2**.

1. [Download the archive for your computer](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/releases/tag/v1.5.0) and extract it completely.

   | Computer | Filename ending |
   | --- | --- |
   | Windows | `windows-x64.zip` |
   | Mac | `macos-arm64.zip` for Apple silicon or `macos-x64.zip` for Intel |
   | Linux | `linux-x64.tar.gz` or `linux-arm64.tar.gz` |

2. Open the app. On Linux, run `./StardewValley-iOS-Mod-Packer`. The Mac app is not notarized by Apple.
3. In the [local web interface](http://127.0.0.1:17816/), select **EN** and check the game folder. Choose installed mods, drop in ZIPs or paste a Nexus Mods link. Standard Nexus accounts can use **Slow Download** or import a ZIP.
4. Enable **In-game mod manager** and select **Build IPA**. The first build downloads and verifies the [SDViosport runtime](https://github.com/DeadAKJ/SDViosport).
5. Open the output folder. Sign the `*-unsigned.ipa` with your preferred signing tool and install it on your device.

## Upgrading an existing installation

**Back up `Saves` and `Mods` first.** Quit the game, rebuild the IPA with your mods selected, then sign and install it with the same app identifier.

An existing `Mods` folder can keep older plugins. If needed, open a copy of the new IPA as a ZIP. From `Payload/SDViOS.app/Mods/`, copy only `XLGIOS.Manager` and `SDViOSTouchControls` into the game's `Mods` folder. Keep your other mods and configs. Restart the game.

## What works in v1.5.0

- **Harmony support is experimental.** Use **Compatibility** on desktop to preview possible targets. On your device, **MODS → Harmony** in manager v1.7.0 shows which patches registered, ran or were skipped. Registration alone does not confirm that a feature works.
- **New mods** can use hooks already built into the IPA. If a target is missing, select the mod on desktop and rebuild. Common Prefix and Postfix patches are supported. Transpilers, finalizers, reverse patches and some dynamic targets are unsupported.
- **LAN co-op** was tested with SpaceCore 1.28.4. Match gameplay mods on both devices, host on the PC and join its local IP address. The host saves the farm.
- **Mod settings** are under **MODS → My mods → Config**. Restart after saving. If a mod has no `config.json` yet, enable it and launch the game once.

[Chinese guide](GUIDE.md) · [Report an issue](https://github.com/AquaOH/StardewValley-iOS-Mod-Packer/issues)

Original code and documentation are [MIT licensed](LICENSE). Stardew Valley, SMAPI, SDViosport and third-party mods retain their own licenses and rights.
