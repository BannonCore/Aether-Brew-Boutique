# Aether Brew Boutique

<p align="center"><img src="AetherWardrobe/Assets/boutique-mascot.png" width="190" alt="Bannon, the Aether Brew Boutique mascot"></p>

**Fashion for every adventure. Styled by Bannon.**

An unofficial FFXIV glamour wardrobe and shopping assistant, from the Aether Brew Café community.

- Browse saved Eorzea Collection outfits and photographs.
- Try on glamours and preview both supported dye channels.
- Inspect equipment, acquisition sources, and saved inventory.
- Build a shopping bag, compare Materia prices, and track progress.

## Installing through Dalamud

**Release status:** the first repository build (v0.9.7.2) has been installed and tested. The 1.0.0 Grand Opening candidate is undergoing final checks. The repository index points to the latest approved installable release; source ZIPs are not plugin installers.

To install the approved release:

1. Open FFXIV through a compatible XIVLauncher/Dalamud installation.
2. Enter `/xlsettings` and open Experimental > Custom Plugin Repositories.
3. Add `https://raw.githubusercontent.com/BannonCore/Aether-Brew-Boutique/main/pluginmaster.json`, enable the entry, and save.
4. Open `/xlplugins`, search for **Aether Brew Boutique** and install.
5. Install and enable compatible Glamaholic and Glamourer separately for fitting, restoration and dye preview.
6. Enter `/aetherbrewboutique` (or the legacy `/aetherwardrobe`).

**Existing users:** back up the entire AetherWardrobe configuration folder and disable/remove the old development DLL location before installing through the repository. Keep the old build for rollback. The internal identity stays AetherWardrobe; verify data retention during the first repository install.

## Optional Chrome Companion

Download the Companion ZIP from Releases when available, extract into a permanent folder, then visit `chrome://extensions`, enable Developer mode, and select Load unpacked. Choose the extracted Companion folder containing manifest.json. Existing Companion 0.3.0 remains compatible.

## Compatibility and limitations

- Current source candidate: **1.0.0 Grand Opening Edition**, Dalamud API 15, .NET 10, Windows x64. Final build and in-game regression testing required.
- Market comparisons are designed around **Sephirot and Materia**, not a dynamic home-world selector.
- Universalis estimates can be stale; saved inventories may also be stale. Some acquisition sources, seasonal rewards and eligibility are not indexed.
- The plugin previews appearances through existing plugins and can open native acquisition interfaces; it does not make purchases.
- Network lookups include item IDs for Garland Tools and Universalis, and publicly available dye and armoire catalogues. The Chrome extension exports a local file, and only captures on explicit request. Do not share personal screenshots or logs without review.
- Third-party game plugins are unofficial and may violate game rules. Game patches may break compatibility. Not affiliated with Square Enix, Eorzea Collection or Dalamud.

## Documentation

- [Installation and upgrade guide](docs/Aether_Brew_Boutique_Installation_Guide.pdf)
- [Maintainer publishing instructions](docs/PUBLISHING.md)
- [Release history](docs/CHANGELOG.md)

## Source and support

File reproducible bug reports in Issues with the plugin version, Dalamud API version, steps and redacted errors. The project contains an experimental AI-assisted implementation and is not an official Dalamud repository submission.

Review distribution rights for all artwork and third-party data before publishing; no new license has been assigned by this package.
