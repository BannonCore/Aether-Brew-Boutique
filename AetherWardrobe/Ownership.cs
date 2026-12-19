using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Dalamud.Utility;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private readonly IGameInventory inventory;
    private readonly IPlayerState playerState;
    public sealed record StorageSnapshot(DateTimeOffset ScannedAt, uint[] Items, Dictionary<uint,int>? Quantities = null, string? DisplayName = null, Dictionary<uint, ushort[]>? Stains = null);
    private Dictionary<string, StorageSnapshot> storageSnapshots = new();
    private ulong snapshotCharacter;
    private readonly Dictionary<uint,int> liveQuantities = new();
    private readonly Dictionary<uint,int> personalProgressCounts = new();
    private bool personalProgressReady;
    private readonly HashSet<string> liveStorageKeys = new();
    private bool useSavedDyes = true;
    private readonly Dictionary<string, Dictionary<uint,int>> liveDyeLocations = new();
    private sealed record DyeLocation(string Name, int Count, bool Saved, DateTimeOffset? ScannedAt);
    private IEnumerable<DyeLocation> DyeLocations(uint id)
    {
        foreach(var pair in liveDyeLocations.OrderBy(p=>p.Key))
            if(pair.Value.GetValueOrDefault(id)>0) yield return new(pair.Key,pair.Value[id],false,null);
        if(useSavedDyes && ownershipActor!=0 && ownershipActor==snapshotCharacter)
            foreach(var pair in storageSnapshots.Where(p=>!liveStorageKeys.Contains(p.Key)).OrderBy(p=>p.Key))
                if(pair.Value.Quantities?.GetValueOrDefault(id) is int count && count>0)
                    yield return new(pair.Value.DisplayName??pair.Key,count,true,pair.Value.ScannedAt);
    }
    private int DyeStock(uint id) => DyeLocations(id).Sum(x=>x.Count);
    private void AddQuantity(uint id,int count,string location) {
        if(id==0 || count<=0) return;
        liveQuantities[id]=liveQuantities.GetValueOrDefault(id)+count;
        if(!liveDyeLocations.TryGetValue(location,out var quantities)) liveDyeLocations[location]=quantities=new();
        quantities[id]=quantities.GetValueOrDefault(id)+count;
    }
    private unsafe bool TryReadStorage(GameInventoryType[] types,out Dictionary<uint,int> counts, Dictionary<uint, HashSet<ushort>>? stains=null)
    {
        counts=new();
        var manager=InventoryManager.Instance();
        if(manager==null) return false;
        foreach(var type in types) {
            var container=manager->GetInventoryContainer((InventoryType)(uint)type);
            if(container==null || !container->IsLoaded) return false;
            var items=inventory.GetInventoryItems(type);
            if(items.Length==0) return false;
            foreach(var item in items) if(!item.IsEmpty && item.Quantity>0) {
                counts[item.BaseItemId]=counts.GetValueOrDefault(item.BaseItemId)+(int)item.Quantity;
                if(stains!=null && item.Stains.Length>=2) {
                    if(!stains.TryGetValue(item.BaseItemId,out var pairs)) stains[item.BaseItemId]=pairs=new();
                    pairs.Add((ushort)(item.Stains[0] | (item.Stains[1]<<8)));
                }
            }
        }
        return true;
    }
    private void RecordCountedStorage(string key,string name,Dictionary<uint,int> counts, Dictionary<uint, HashSet<ushort>>? stains=null)
    {
        var colors=stains?.ToDictionary(p=>p.Key,p=>p.Value.OrderBy(x=>x).ToArray());
        liveStorageKeys.Add(key);
        foreach(var pair in counts) { RecordOwned(pair.Key,name); AddQuantity(pair.Key,pair.Value,name); }
        if(!storageSnapshots.TryGetValue(key,out var old) || old.DisplayName!=name || old.Quantities==null || old.Quantities.Count!=counts.Count || counts.Any(p=>old.Quantities.GetValueOrDefault(p.Key)!=p.Value) || (colors!=null && (old.Stains==null || old.Stains.Count!=colors.Count || colors.Any(p=>!old.Stains.TryGetValue(p.Key,out var prior) || !prior.SequenceEqual(p.Value)))) || DateTimeOffset.UtcNow-old.ScannedAt>TimeSpan.FromMinutes(5)) {
            storageSnapshots[key]=new(DateTimeOffset.UtcNow,counts.Keys.OrderBy(x=>x).ToArray(),counts,name,colors); SaveSnapshots();
        }
    }
    private unsafe void ScanExtendedStorage()
    {
        try {
            if(TryReadStorage([GameInventoryType.SaddleBag1,GameInventoryType.SaddleBag2],out var standard)) RecordCountedStorage("Saddlebag","Chocobo Saddlebag",standard);
            if(TryReadStorage([GameInventoryType.PremiumSaddleBag1,GameInventoryType.PremiumSaddleBag2],out var premium)) RecordCountedStorage("Premium saddlebag","Premium Saddlebag",premium);
        } catch { }
        try {
            // Only associate loaded pages with a retainer while its inventory window is open.
            if(gameGui.GetAddonByName("InventoryRetainer",1).Address!=0 || gameGui.GetAddonByName("InventoryRetainerLarge",1).Address!=0) {
                var manager=RetainerManager.Instance();
                var retainer=manager==null ? null : manager->GetActiveRetainer();
                if(retainer!=null && retainer->RetainerId!=0) {
                    string key="Retainer:"+retainer->RetainerId;
                    string name="Retainer: "+retainer->NameString;
                    var retainerColors=new Dictionary<uint,HashSet<ushort>>();
                    if(TryReadStorage([GameInventoryType.RetainerPage1,GameInventoryType.RetainerPage2,GameInventoryType.RetainerPage3,GameInventoryType.RetainerPage4,GameInventoryType.RetainerPage5,GameInventoryType.RetainerPage6,GameInventoryType.RetainerPage7],out var pages,retainerColors)) RecordCountedStorage(key,name,pages,retainerColors);
                    if(TryReadStorage([GameInventoryType.RetainerEquippedItems],out var gear)) RecordCountedStorage(key+":gear",name+" (equipped)",gear);
                }
            }
        } catch { }
        foreach(var pair in storageSnapshots.Where(p=>p.Value.Quantities!=null && !liveStorageKeys.Contains(p.Key)))
            foreach(var id in pair.Value.Items) RecordOwned(id,(pair.Value.DisplayName??pair.Key)+" (saved)");
    }

    
    private string snapshotError = "";
    private bool snapshotReadBlocked;
    private string SnapshotPath => Path.Combine(Path.GetDirectoryName(path)!, $"ownership-{snapshotCharacter}.json");
    private void LoadSnapshots(ulong character)
    {
        if(snapshotCharacter==character) return;
        snapshotCharacter=character; storageSnapshots=new(); snapshotError=""; snapshotReadBlocked=false;
        try { if(File.Exists(SnapshotPath)) storageSnapshots=SafeStorage.Read<Dictionary<string, StorageSnapshot>>(SnapshotPath); }
        catch { snapshotReadBlocked=true; snapshotError="Saved ownership data could not be read. Disk writes are blocked for this character; restore a backup with FFXIV closed."; }
    }
    private void SaveSnapshots()
    {
        if(snapshotReadBlocked) return;
        try { SafeStorage.Write(SnapshotPath,storageSnapshots); snapshotError=""; }
        catch { snapshotError="Could not save ownership data."; }
    }
    private void SnapshotStorage(string location, HashSet<uint> ids, Dictionary<uint, ushort[]>? stains = null)
    {
        bool changed=!storageSnapshots.TryGetValue(location,out var old) || !ids.SetEquals(old.Items);
        if(!changed && stains!=null) changed=old!.Stains==null || old.Stains.Count!=stains.Count || stains.Any(pair=>!old.Stains.TryGetValue(pair.Key,out var prior) || !prior.SequenceEqual(pair.Value));
        if(changed || DateTimeOffset.UtcNow-old!.ScannedAt>TimeSpan.FromMinutes(5)) {
            storageSnapshots[location]=new(DateTimeOffset.UtcNow,ids.OrderBy(x=>x).ToArray(), Stains:stains); SaveSnapshots();
        }
        foreach(var id in ids) RecordOwned(id,location);
    }
    private void UseSavedStorage(string location)
    {
        if(storageSnapshots.TryGetValue(location,out var saved)) foreach(var id in saved.Items) RecordOwned(id,location+" (saved)");
    }
    private void DrawOwnershipPreferences()
    {
        if(!ImGui.CollapsingHeader("Inventory and saved ownership")) return;
        if(!client.IsLoggedIn || !playerState.IsLoaded || playerState.ContentId==0) { ImGui.TextWrapped("Log in to inspect saved ownership."); return; }
        RefreshOwnership();
        DrawAllaganPreferences();
        ImGui.TextWrapped("Snapshots are stored locally per character. Open storage once to record it; saved items may have moved since the last scan.");
        ImGui.Checkbox("Use saved dye quantities (may be stale)",ref useSavedDyes);
        ImGui.TextWrapped("Saved dye counts are enabled by default. They may double-count moved stock or include consumed dyes; disable this option for live counts only.");
        foreach(var pair in storageSnapshots.OrderBy(x=>x.Key)) ImGui.TextWrapped($"{pair.Value.DisplayName??pair.Key}: {pair.Value.Items.Length} distinct items | {pair.Value.ScannedAt.ToLocalTime():g}");
        if(storageSnapshots.Count==0) ImGui.TextWrapped("No saved storage scans yet.");
        if(snapshotError.Length>0) ImGui.TextWrapped(snapshotError);
        if(ImGui.Button("Clear saved storage for this character")) { storageSnapshots.Clear(); SaveSnapshots(); ClearOwnership(); }
    }
    private readonly Dictionary<uint, HashSet<string>> owned = new();
    private ulong ownershipActor;
    private long nextOwnershipRead;
    private bool personalScanned, dresserScanned, armoireScanned;
    private string ownershipNote = "";
    private static readonly (GameInventoryType Type, string Location)[] ownershipContainers = [
        (GameInventoryType.Inventory1,"Inventory"), (GameInventoryType.Inventory2,"Inventory"),
        (GameInventoryType.Inventory3,"Inventory"), (GameInventoryType.Inventory4,"Inventory"),
        (GameInventoryType.EquippedItems,"Equipped gear"),
        (GameInventoryType.ArmoryMainHand,"Armoury Chest"), (GameInventoryType.ArmoryOffHand,"Armoury Chest"),
        (GameInventoryType.ArmoryHead,"Armoury Chest"), (GameInventoryType.ArmoryBody,"Armoury Chest"),
        (GameInventoryType.ArmoryHands,"Armoury Chest"), (GameInventoryType.ArmoryLegs,"Armoury Chest"),
        (GameInventoryType.ArmoryFeets,"Armoury Chest"), (GameInventoryType.ArmoryEar,"Armoury Chest"),
        (GameInventoryType.ArmoryNeck,"Armoury Chest"), (GameInventoryType.ArmoryWrist,"Armoury Chest"),
        (GameInventoryType.ArmoryRings,"Armoury Chest")];
    private void ClearOwnership()
    {
        ClearAllaganCounts(); personalProgressCounts.Clear(); personalProgressReady=false; owned.Clear(); liveQuantities.Clear(); liveDyeLocations.Clear(); liveStorageKeys.Clear(); ownershipActor=0; nextOwnershipRead=0;
        personalScanned=dresserScanned=armoireScanned=false; ownershipNote="";
    }
    private void RecordOwned(uint id, string location)
    {
        if(id==0) return;
        if(!owned.TryGetValue(id,out var locations)) owned[id]=locations=new();
        locations.Add(location);
    }
    private unsafe void RefreshOwnership()
    {
        ulong actor;
        try { if(!client.IsLoggedIn || !playerState.IsLoaded || playerState.ContentId==0) { ClearOwnership(); return; } actor=playerState.ContentId; } catch { ClearOwnership(); return; }
        LoadSnapshots(actor);
        if(actor!=ownershipActor) ClearOwnership();
        if(Environment.TickCount64<nextOwnershipRead) return;
        ownershipActor=actor; nextOwnershipRead=Environment.TickCount64+2000;
        personalProgressCounts.Clear(); personalProgressReady=false; owned.Clear(); liveQuantities.Clear(); liveDyeLocations.Clear(); liveStorageKeys.Clear(); personalScanned=true; dresserScanned=armoireScanned=false; 
        personalProgressReady=true;
        foreach(var (type, location) in ownershipContainers) {
            try {
                var items=inventory.GetInventoryItems(type);
                var invManager=InventoryManager.Instance();
                var container=invManager==null?null:invManager->GetInventoryContainer((InventoryType)(uint)type);
                if(container==null || !container->IsLoaded || items.Length==0) personalProgressReady=false;
                if(items.Length==0) personalScanned=false;
                foreach(var item in items) if(!item.IsEmpty && item.Quantity>0) { RecordOwned(item.BaseItemId,location); personalProgressCounts[item.BaseItemId]=personalProgressCounts.GetValueOrDefault(item.BaseItemId)+(int)item.Quantity; if(location=="Inventory") AddQuantity(item.BaseItemId,(int)item.Quantity,location); }
            } catch { personalScanned=false; personalProgressReady=false; }
        }
        try {
            var manager=MirageManager.Instance();
            if(manager!=null && manager->PrismBoxLoaded) {
                var ids=new HashSet<uint>();
                var outfits = data.GetExcelSheet<Lumina.Excel.Sheets.MirageStoreSetItem>();
                var box = manager->PrismBoxItemIds;
                var stain0=manager->PrismBoxStain0Ids;
                var stain1=manager->PrismBoxStain1Ids;
                var colours=new Dictionary<uint, HashSet<ushort>>();
                void AddColour(uint itemId, byte a, byte b) {
                    if(!colours.TryGetValue(itemId,out var pairs)) colours[itemId]=pairs=new();
                    pairs.Add((ushort)(a | (b << 8)));
                }
                for (int index = 0; index < box.Length; index++) {
                    if (box[index] == 0) continue;
                    uint id = ItemUtil.GetBaseId(box[index]).ItemId;
                    if (id == 0) continue;
                    if (!outfits.TryGetRow(id, out var outfit)) {
                        ids.Add(id);
                        if(index<stain0.Length && index<stain1.Length) AddColour(id,stain0[index],stain1[index]);
                        continue;
                    }
                    // A partially filled outfit must not imply ownership of every component.
                    uint[] components = [outfit.MainHand.RowId, outfit.OffHand.RowId,
                        outfit.Head.RowId, outfit.Body.RowId, outfit.Hands.RowId,
                        outfit.Legs.RowId, outfit.Feet.RowId, outfit.Earrings.RowId,
                        outfit.Necklace.RowId, outfit.Bracelets.RowId, outfit.Ring.RowId];
                    for (int slot = 0; slot < components.Length; slot++) {
                        if (components[slot] != 0 && manager->IsSetSlotUnlocked((uint)index, slot))
                            { ids.Add(components[slot]); AddColour(components[slot],0,0); }
                    }
                }
                SnapshotStorage("Glamour Dresser",ids,colours.ToDictionary(x=>x.Key,x=>x.Value.OrderBy(v=>v).ToArray()));
                dresserScanned=true;
            }
        } catch { dresserScanned=false; }
        try {
            var ui=UIState.Instance();
            if(ui!=null && ui->Cabinet.IsCabinetLoaded()) {
                var ids=new HashSet<uint>();
                foreach(var row in data.GetExcelSheet<Lumina.Excel.Sheets.Cabinet>())
                    if(row.Item.RowId!=0 && ui->Cabinet.IsItemInCabinet(row.RowId)) ids.Add(row.Item.RowId);
                SnapshotStorage("Armoire",ids);
                armoireScanned=true;
            }
        } catch { armoireScanned=false; }
        if(!dresserScanned) UseSavedStorage("Glamour Dresser");
        if(!armoireScanned) UseSavedStorage("Armoire");
        ScanExtendedStorage();
        ApplyAllaganOwnership();
    }
    private void DrawOwnershipToolbar()
    {
        RefreshOwnership();
        if(BoutiqueButton("Add all not found to bag",false)) {
            if(personalScanned) {
                int added=0;
                foreach(var p in details) if(!owned.ContainsKey(p.Id) && selectedShoppingGear.Add((p.Slot,p.Id))) added++;
                ownershipNote=$"Added {added} pieces not found in checked storage.";
            } else ownershipNote="Inventory not fully available; add pieces individually.";
        }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("Adds pieces not found in checked storage. Unchecked storage may contain them. Existing selections remain.");
        if(ownershipNote.Length>0) ImGui.TextWrapped(ownershipNote);
        ImGui.TextWrapped("Ownership: "+(personalScanned?"Inventory / Armoury / equipped checked":"Personal storage incomplete")+" | Dresser "+(dresserScanned?"live":storageSnapshots.ContainsKey("Glamour Dresser")?"saved":"not scanned")+" | Armoire "+(armoireScanned?"live":storageSnapshots.ContainsKey("Armoire")?"saved":"not scanned"));
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("Open dresser and armoire once to record them. Saved records may be stale. Open saddlebags and each retainer inventory to record their contents. Filled dresser outfit slots are included. Appearance alone does not prove ownership.");
    }
    private void DrawOwnership(uint id)
    {
        if(owned.TryGetValue(id,out var locations)) {
            if(boutiqueTheme) {
                var a=ImGui.GetCursorScreenPos(); float h=ImGui.GetTextLineHeight();
                var d=ImGui.GetWindowDrawList();
                d.AddCircleFilled(a+new System.Numerics.Vector2(h*.5f,h*.5f),h*.42f,Ink(0x567747));
                d.AddLine(a+new System.Numerics.Vector2(h*.26f,h*.50f),a+new System.Numerics.Vector2(h*.43f,h*.68f),Ink(0xFFFFFF),1.5f);
                d.AddLine(a+new System.Numerics.Vector2(h*.43f,h*.68f),a+new System.Numerics.Vector2(h*.74f,h*.32f),Ink(0xFFFFFF),1.5f);
                ImGui.Dummy(new System.Numerics.Vector2(h,h)); ImGui.SameLine();
            }
            ImGui.TextColored(Tone(boutiqueTheme?0x567747u:0x9EDC8Au),locations.All(x=>x.EndsWith(" (saved)",StringComparison.Ordinal))?"Owned (last recorded)":"Owned");
            ImGui.TextWrapped(string.Join(" / ",locations.OrderBy(x=>x)));
        } else {
            ImGui.TextColored(Tone(boutiqueTheme?0x98785Du:0xE4C398u),personalScanned?"Not found in checked storage":"Ownership not confirmed");
        }
    }
}
