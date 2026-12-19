using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game;
namespace AetherWardrobe;
public sealed partial class Plugin
{
    private bool useAllaganTools = false;
    private string allaganStatus = "Optional; enable to use cached retainer ownership.";
    private long nextAllaganRead;
    private string allaganKey = "";
    private readonly Dictionary<uint,HashSet<string>> allaganOwned = new();
    private void ClearAllaganCounts() { allaganOwned.Clear(); nextAllaganRead=0; allaganKey=""; }
    private void DrawAllaganPreferences() {
        if(ImGui.Checkbox("Use Allagan Tools retainer ownership (this session)",ref useAllaganTools)) { ClearAllaganCounts(); nextOwnershipRead=0; }
        ImGui.TextWrapped(allaganStatus);
        ImGui.TextWrapped("Checks cached retainer inventory only. Positive results supplement ownership; no dye quantity or acquisition progress is inferred from external snapshots.");
    }
    private unsafe void ApplyAllaganOwnership() {
        if(!useAllaganTools || !open) return;
        var ids=details.Select(p=>p.Id).Where(id=>id!=0).Distinct().OrderBy(id=>id).ToArray();
        if(ids.Length==0) return;
        string key=ownershipActor+":"+string.Join(",",ids);
        if(key!=allaganKey || Environment.TickCount64>=nextAllaganRead) {
            allaganKey=key; nextAllaganRead=Environment.TickCount64+15000; allaganOwned.Clear();
            try {
                if(!pi.GetIpcSubscriber<bool>("AllaganTools.IsInitialized").InvokeFunc()) { allaganStatus="Allagan Tools not ready; using boutique storage."; return; }
                var count=pi.GetIpcSubscriber<uint,ulong,uint,uint>("AllaganTools.ItemCount");
                var retainers=new Dictionary<ulong,string>();
                foreach(var entry in storageSnapshots) {
                    if(entry.Key.StartsWith("Retainer:",StringComparison.Ordinal) && ulong.TryParse(entry.Key[9..],out var rid) && rid!=0) retainers[rid]=entry.Value.DisplayName??entry.Key;
                }
                var manager=RetainerManager.Instance();
                if(manager!=null) for(uint i=0;i<10;i++) {
                    var r=manager->GetRetainerBySortedIndex(i);
                    if(r!=null && r->Available && r->RetainerId!=0) retainers[r->RetainerId]="Retainer: "+r->NameString;
                }
                foreach(var retainer in retainers) {
                    if(liveStorageKeys.Contains("Retainer:"+retainer.Key)) continue;
                    foreach(uint id in ids) {
                        ulong total=0;
                        for(uint page=10000;page<=10006;page++) total+=count.InvokeFunc(id,retainer.Key,page);
                        if(total==0) continue;
                        if(!allaganOwned.TryGetValue(id,out var locations)) allaganOwned[id]=locations=new();
                        locations.Add(retainer.Value+" via Allagan Tools (saved)");
                    }
                }
                allaganStatus=$"Allagan Tools ready; checked {retainers.Count} known retainers. Cached results may be stale.";
            } catch { allaganOwned.Clear(); allaganStatus="Allagan Tools unavailable or incompatible; using boutique storage."; }
        }
        foreach(var pair in allaganOwned) if(!owned.ContainsKey(pair.Key)) foreach(var location in pair.Value) RecordOwned(pair.Key,location);
    }
}
