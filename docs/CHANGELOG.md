# v1.0.0 - Grand Opening Edition (release candidate)

- Rolling last-good backups on successful saved-data replacement, using a temporary file and atomic replacement.
- Block writes to a data file when its JSON cannot be loaded; warn the user rather than silently replacing it.
- A failed wardrobe write stays visible and can be retried from Preferences.
- Failed companion bundles are not repeatedly retried automatically unless the file changes; manual import retries them.
- Photo writes use a temporary file before moving into place.
- Branding, data paths, commands, API level, gallery, dye previews, acquisition logic, and shopping workflows retained.
- New direct Dalamud installation guide and offline storage-check project; final CI and in-game tests required.

# Aether Brew Boutique v0.9.7.2 — Branding update

Formerly AetherWardrobe. The displayed plugin name, manifest, build message and copied market estimate now use Aether Brew Boutique. Use /aetherbrewboutique or the existing /aetherwardrobe command. InternalName, AetherWardrobe.dll, namespace, resource names, saved configuration and import filename format remain unchanged to preserve compatibility. Optional Chrome Companion v0.3.1 is a naming-only update; working v0.3.0 installations remain compatible. No shopping, inventory, acquisition, gallery or dye behavior changes. Build and test on Windows before replacing a working version.

See Aether_Brew_Boutique_Installation_Guide.pdf for setup and upgrade instructions.

# v0.9.7.1 — Signature Boutique

Visual-only update: larger existing mascot with bordered dialogue, refined gold frames and crystal glow, glossy cart buttons, framed dye swatches, ownership ticks, alternating equipment row accents and width-aware subtotal. No gallery or shopping logic changes. Build and in-game visual testing required.

# v0.9.7.0 — Boutique Luxury Polish

Visual-only pass: parchment-textured serif heading artwork, gold corner ornaments on panels and fitting-room frame, crystal dividers, warmer cream palette, double-framed subtotal and additional mascot dialogue. Existing gallery layout, mascot and banner retained; no new filters or changes to acquisition, inventory or pricing logic. Build and in-game visual testing required.

# v0.9.6.6 — Final Game Integration

- Market search uses AddonItemSearch.RunSearch(false) when the native board is already open; disable automatic submission in Preferences. Closed board still copies the name. Does not buy items.
- Optional Allagan Tools IPC: enable in Preferences > Inventory and saved ownership. Queries known current-character retainers and adds positive cached gear ownership only; no external dye deductions or purchase completion. Missing/incompatible IPC falls back to boutique snapshots. Session-only toggle.
- Duty unlock and related quest completion checks for resolved local records; recipe, vendor, event and store eligibility still needs verification.
- Expanded seasonal coverage with Choir and Night of Devilry sets plus explicit event names in FFXIV Collect sources. Exact product links only when verified.
- Gallery and companion unchanged. Build on Windows with Dalamud API 15; native interfaces and IPC not tested in game here.

# v0.9.6.4 — Expanded Acquisition

Adds verified Warden and Angelic bundles and secondary FFXIV Collect public Armoire catalogue lookup, exact English item names and explicit source types only. One catalogue request per session, retry after five minutes on failure. No character data sent. Generic store links for unresolved products; no invented bundle grouping. Community source availability is not live verification. Live endpoint and compilation not tested here. Data attribution: https://ffxivcollect.com/armoires and https://ffxivcollect.com/api/docs (non-commercial use).

# v0.9.6.3 — Exclusive Collections

Curated exact-name acquisition records for six outfit groups, with official product or event links and deduplicated paid bundles in the shopping bag, separate from gil totals. Coverage is not comprehensive; English names only; current availability/eligibility and prices are not verified. Adds recorded applied colours for retainer inventory pages (not equipped retainer gear), available to dye-only selection after rescanning. Saved colours may be stale. Automatic Market Board submission and Allagan Tools IPC remain unverified and are not implemented. Existing gallery and shopping workflow retained. Compile and live test required.

# v0.9.6.1 — Acquisition Explorer

Adds related-quest start map navigation using exact quest names/IDs and local issuer location data, with optional session-only local chat notifications for automatically detected inventory increases. Quest reward eligibility and event availability are not verified. Seasonal history, Online Store product mapping and automatic Market Board submission remain pending. Gallery unchanged. Compile and live testing required.

# v0.9.6.0 — Smart Acquisition

Adds persistent personal inventory count baselines and automatic checklist completion when net new copies meet selected quantities. Manual overrides remain authoritative. Dye shortage rows remain visible after stock covers them; automatic dye completion requires matching personal stock growth. Transfers from storage can look like new acquisitions; no purchase or loot event attribution. Existing saved stock calculations and gallery unchanged. Automatic market submission, quest navigation and notifications remain pending. Compile and live testing required.

# v0.9.5.9 — Shopping Companion

Adds an expandable acquisition checklist with manual completion, grouped by source, remaining known cost, and per-character saved progress for the exact outfit and bag selection. Recreate the same selection to recover progress after restart. Existing dye-stock deduction remains automatic. No automatic equipment completion or native search submission added.

# v0.9.5.8 — Smart Market Shopping

Based on the tested v0.9.5.7. Fetches selected items and mapped dyes separately for all five Materia worlds (up to 100 listings per item per world, batched). Existing 15-second refresh interval retained; requests are sequential. Market section shows observed whole-stack purchase estimates, stock, upload age and potential Sephirot savings; no data and insufficient observed stock are distinguished. Shopping plan groups selected quotes by world or NPC and compares the same priced items against the best feasible single market world plus NPCs. Prices are crowdsourced, not live guarantees. Greedy whole-stack estimates are not globally optimal; taxes, travel time and unknown prices excluded. No automatic search submission, remote board opening, travel or purchasing. Gallery unchanged. Compilation and in-game testing required.

# v0.9.5.7 — Market Board Assist

Based on v0.9.5.5, without Fashion Discovery changes. Search on Market Board fills the native item search text field only when its agent and addon are active/ready/shown, and copies the localized item name as a fallback. User presses Search manually. No remote opening, purchases or automatic submission. Native integration is experimental and requires in-game testing.

# v0.9.5.5 — Game Integration

Native duty, merchant, quest and monster icons, exact single-currency item icons when resolved, custom fallbacks. Dresser stain pairs are saved per character and per actual copy; filled consolidated outfit slots are undyed. Open dresser once to populate new data. Saved stains may be stale; no direct Market Board search added. Native compile and in-game validation pending.

# v0.9.5.4 — Personal Shopper

Adds local chat item links, right-click item actions, clear bag, summary, and explicit dye-only selection for single-copy inventory/armoury matches. Native Market Board search and direct tooltip opening remain pending. Saved storage stains are not inferred.

# v0.9.5.4 — Smart Dye Management

Saved dye quantities default to enabled; disable in Preferences for live-only counts. Required dyes show colour swatches, per-location counts and saved scan dates, including fully covered requirements. Saved stock may be stale or double-count moved items.

# v0.9.5.2 — Extended Inventory

Experimental: open each saddlebag and retainer inventory to record it. Live dye stock is deducted after shared dye item grouping; saved stock deduction is optional because moved items may be counted twice. Retainer equipped snapshots require loaded equipment containers. No third-party integration.

# v0.9.5.2 — Outfit Ownership

Reads filled outfit slots using MirageStoreSetItem and MirageManager.IsSetSlotUnlocked. Open the dresser once again to rebuild the previous snapshot. No native compilation or live testing performed. API reference: https://github.com/Spibane/DungeonDrip (DresserReader and OutfitCatalog).

# v0.9.5 — Smart Inventory

Local per-character snapshots of loaded Glamour Dresser and Armoire data, refreshed automatically even when the boutique window is closed. Saved ownership is marked as last recorded. Preferences shows scan times and a clear button. No external inventory plugin integration in this release: IPC contracts not verified. Retainers, saddlebag and outfit-set expansion remain pending.

# v0.9.4.9 — Owned Equipment

Hotfix: merge repeated acquisition headings and duplicate duty/NPC targets before display; keep distinct sources and vendor locations.

Acquisition actions now appear immediately under their matching source in both equipment cards and shopping bag details. The general acquisition guide remains at the bottom. Local recipe detection remains available even when external source data is unavailable.

# v0.9.4.6 — Interactive Acquisition

Build hotfix: qualify System.Action in AcquisitionNavigation.cs to resolve CS0104. No navigation behavior changes.

Adds native Duty Finder and vendor map actions to gear acquisition dropdowns and bag Details. Crafting Log and acquisition guide now also available in bag Details. Duty names must uniquely match the local English ContentFinderCondition sheet. Vendor IDs must resolve to local Level rows and map territory; all known positions (up to eight per NPC) are shown. Exchange vendors use the same map lookup when available. Missing records keep the guide fallback; no automated queueing, travel or purchases. Market Board native search and quest navigation are not implemented. Source only; compilation and live tests required.

# v0.9.4.4 — Crafting Log

Shop the Look keeps level, jobs, tradeability, colours and storefront price visible above a collapsed-by-default per-item Acquisition method tree. All source icons, alternative sources and the Acquisition guide button are inside that tree. Shopping bag and data retrieval unchanged. No companion update. Source only; Windows compilation and in-game testing required.

# v0.9.4.2 — Acquisition Badges

Compact gear and bag rows, cached market and NPC price labels, expandable item details and acquisition alternatives. No new data source; seasonal and online store coverage remains limited. Cart lookup remains selection-based; acquisition lookup also includes mapped dye items. C# compilation and live API testing required.

# v0.9.4 — Cleaner Cart Flow

New glamour previews and appearance restoration clear the bag. Equipment is opt-in using the existing right-aligned Add to Bag / In Bag buttons. Unchanged slot/item selections survive automatic equipment reads. Gear refresh controls and pricing limitations are now in Preferences > Equipment and pricing preferences. The Shop the Look utility block and redundant unpriced copy button are removed. Copy the selected list in Your Shopping Bag.

Bag contents and dye needs update immediately. Exact cached prices or partial observations are reused while a new asynchronous request is queued. Requests are grouped for 650 ms and separated by at least 15 seconds; only selected tradable items and mapped dyes are queried. Manual refresh remains available. Selected gear and mapped purchasable dye items use game icons. Unmapped dyes and unpriced items are identified, not treated as free. No automatic purchases. Vendor and acquisition indexing remains pending. No companion update. Build and test on Windows; not compiled in this environment.

# AetherWardrobe v0.9.1 — Market Board Assistant

Open Gear Details, read current gear, expand Market Board Assistant and click Refresh market prices. Toggle Materia comparison. Prices are session-cached by outfit; refresh after changing gear or dyes. Estimates use whole stacks and may be partial; taxes and ownership excluded. Dye mapping uses the public XIV Dye Tools consolidation endpoint. Requests send only item IDs to Universalis; no EC requests. No Chrome update required. Source only; compile and test on Windows.

API docs: https://docs.universalis.app/ and https://developers.xivdyetools.app/reference/dyes

# AetherWardrobe 0.9.0 — Equipment Assistant
Based on the user-tested 0.7.1 source. Requires .NET 10 SDK, Dalamud API 15, Glamaholic and Glamourer. Third-party plugins carry account risk.

## Upgrade
Extract to a new folder, run Build-Windows.bat, disable the old plugin, remove old Dev Plugin Locations and add the new Release DLL path. Restart FFXIV if needed. Open /aetherwardrobe. Check the visible v0.9.0 label and DLL file version 0.9.0.0. Keep 0.8.1 as backup. No Chrome Companion change needed.

## Interface
Gallery: search, tags, favourites, sort, grid, preview, previous/next, random and edit.
Dye Studio: read the current outfit after preview loads; choose slot, channel and dye; preview selected slot or whole outfit; undo/reset. No saved dye variation controls. Verified 0.7.1 list-based IPC payload retained.
Settings: companion auto-import, local cover photos, gallery size/columns/hover, manual and bulk links, original Glamourer design name. The design name remains session-only. Restore appearance is also available above the tabs.

Existing wardrobe, photos and dye favourites use the same paths. No collections or personal screenshot controls; no old collection, design or photo files deleted. No new remote website requests. Gallery settings remain session-only as in the base version. The bundled companion is unchanged.

Source update only: compilation and live game testing required. Test all three tabs, imports while closed, restoration, both dye channels, undo/reset and retained favourites.

## v0.9.0 Equipment Assistant
Upgrade using the same steps above, with v0.9.0 / file version 0.9.0.0. Keep the user-verified v0.8.1 backup. Open Gear Details after applying a glamour; automatic refresh while the tab is open is optional. Read-only Glamourer state, local Item and Stain sheets, icon display, equip level, class/job category, trade flag, two dye channels and clipboard shopping list. Acquisition guide buttons open Gamer Escape searches only on request. Accessory and weapon keys are best effort; missing fields and unresolved IDs are reported. Counts represent one dye per readable dyed channel, not actual inventory needs. Race/gender restriction decoding, direct source listings, inventory and live prices are not implemented. No new automated website requests. Compilation and live testing required.

## v0.9.3 — Aether Brew Boutique
Light cream theme, blue accents, Bannon logo, renamed tabs, clickable cover photos and last-requested indicator. Keep the Assets folder beside the built DLL; the project copies it automatically. Preferences has a session-only light theme toggle. Existing market logic and companion unchanged. NPC pricing and in-game acquisition database are not implemented in this stage. Current equipment guide links remain. The visual mockup is an inspiration, not an exact rendered interface. Build and test on Windows with Dalamud API 15.

## 0.9.3 illustrated boutique
The header uses artwork cropped from the approved reference. The gallery, fitting room, gear and market bag are independent scrollable panels when the available width is at least 1150 pixels; narrower windows use the original tabbed gallery. The fitting room shows the imported community photo, not a live 3D render. The existing market estimate remains read-only and requires refresh. NPC and dungeon/event lookup are not included. This source has not been compiled against Dalamud here.

## 0.9.3.1
Embedded PNG header is extracted into the plugin configuration artwork folder, avoiding assembly shadow-copy path issues. Header load failures are visible. Gallery actions are grouped into Details; the selected label no longer shifts card images. Existing wardrobe files are unchanged.


## v0.9.3.2
Visual polish: native interactive buttons with ornamental outlines and crystal accents, framed photos and panels, compact gear and market summaries. Existing acquisition placeholders remain. No changes to saved wardrobe or IPC. Build and test in Dalamud before replacing stable installation.

## v0.9.3.3
Fix CS1503 in decorative frame colours by using unsigned integer literals. No configuration or companion changes.

## v0.9.3.4 Luxury Edition
Glossy navigation, embedded serif heading artwork, mascot messages, favourite overlay and larger checkout total. Existing acquisition and pricing logic unchanged. Experimental: compile and test in Dalamud; heart glyphs depend on game font.

## v0.9.3.5 Shopping Bag Edition
Tick equipment in Shop the Look to include it in the shopping bag. Select all and Clear all are provided. Selection is session-only and resets on an explicit new preview or restoration. A repeated read of unchanged equipment preserves choices. Selected dye requirements and both clipboard lists follow the selection. Market refresh fetches the whole current outfit so toggling items can immediately recalculate from cached listings, including shared dye items and duplicate accessories. No new acquisition sources are included.

## v0.9.4 Boutique Cart Layout
Replaces equipment checkboxes with right-aligned Add to Bag / In Bag buttons, below the row when narrow. Moves About this outfit to Preferences. Selection, cached market prices, dye quantities and companion are unchanged. Extract to a new folder and build on Windows. Not compiled or tested in Dalamud here.

## v0.9.4 experimental acquisition assistant
Automatically requests Garland Tools item documents by item ID, sequentially, and caches results for the session. Displays known direct duty and monster drops, related quests, crafting ingredients, NPC vendors and exchange shops where supported by the response. Listed NPC base prices are compared against market quotes for selected items. Vendor eligibility, exact boss/coffer, historical seasonal and Online Store coverage, currency schema and location names are not guaranteed; numeric area IDs may appear. No automatic purchasing or character data transmission. Live API and Dalamud compilation have not been tested. Existing guide button remains as fallback.

## Crafting Log
Open the acquisition dropdown for a craftable item and click Open Crafting Log. Recipe availability is indexed from the local Recipe sheet; the game searches by result item ID, including multiple matching recipes. No crafting is automated. Native API compatibility and in-game behavior require testing.

## Ownership checks (experimental)
Read-only scans of personal inventory, equipped base items, Armoury Chest, loaded glamour dresser and loaded armoire. No appearance IDs are counted as owned. Retainers, saddlebag and consolidated dresser outfit-set components are not checked. Open dresser and armoire in an inn if their data is not loaded. Bulk add includes items not found in checked storage, not guaranteed missing items. Existing cart selections remain; manual add remains available for owned pieces. No automatic purchases. Inventory data is session-local.
