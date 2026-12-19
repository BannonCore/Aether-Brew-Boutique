using Dalamud.Bindings.ImGui;
using System.Text.Json;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private sealed record ProgressState(string[] Completed, Dictionary<uint,int>? Baseline = null, string[]? Automatic = null, string[]? Overrides = null, Dictionary<uint,int>? DyeTargets = null, Dictionary<uint,int>? DyeBaselines = null);
    private Dictionary<string,ProgressState> shoppingProgress = new();
    private ulong progressCharacter;
    private string progressNotice = "";
    private bool progressReadBlocked;
    private bool acquisitionNotifications;
    private string ProgressPath => Path.Combine(Path.GetDirectoryName(path)!, $"shopping-progress-{progressCharacter}.json");
    private bool LoadProgress() {
        if(!client.IsLoggedIn || !playerState.IsLoaded || playerState.ContentId==0) return false;
        var id=playerState.ContentId;
        if(progressCharacter==id) return true;
        progressCharacter=id; shoppingProgress=new(); progressNotice=""; progressReadBlocked=false;
        try { if(File.Exists(ProgressPath)) shoppingProgress=SafeStorage.Read<Dictionary<string,ProgressState>>(ProgressPath); }
        catch(Exception ex) { progressReadBlocked=true; progressNotice="Shopping progress could not be loaded. Disk writes blocked; restore a backup with FFXIV closed. "+ex.Message; }
        return true;
    }
    private void SaveProgress() {
        if(progressReadBlocked) return;
        try { SafeStorage.Write(ProgressPath,shoppingProgress); progressNotice=""; }
        catch(Exception ex) { progressNotice="Could not save shopping progress: "+ex.Message; }
    }
    private void DrawShoppingProgress(string bagKey,(MarketLine Line,MarketQuote? Q)[] selected,List<string> copy, MarketNeed[] gearNeeds, MarketNeed[] dyeNeeds) {
        if(!LoadProgress()) return;
        string scope=(lastPreview??"current appearance")+"|"+bagKey+"|"+string.Join(";",details.Where(p=>InShoppingBag(p)||DyeOnlySelected(p)).OrderBy(p=>p.Slot).Select(p=>$"{p.Slot}:{p.Id}:{p.A}:{p.B}:{DyeOnlySelected(p)}"));
        shoppingProgress.TryGetValue(scope,out var saved);
        var completed=(saved?.Completed??[]).ToHashSet();
        var automatic=(saved?.Automatic??[]).ToHashSet();
        var overrides=(saved?.Overrides??[]).ToHashSet();
        var baseline=saved?.Baseline??new Dictionary<uint,int>();
        var dyeTargets=saved?.DyeTargets??new Dictionary<uint,int>();
        var dyeBaselines=saved?.DyeBaselines??new Dictionary<uint,int>();
        bool dirty=false;
        bool ready=personalProgressReady && ownershipActor==progressCharacter;
        foreach(var need in gearNeeds) if(ready && !baseline.ContainsKey(need.Id)) { baseline[need.Id]=personalProgressCounts.GetValueOrDefault(need.Id); dirty=true; }
        foreach(var need in dyeNeeds) if(!dyeTargets.ContainsKey(need.Id) && ready) {
            dyeTargets[need.Id]=Math.Max(0,need.Count-DyeStock(need.Id));
            dyeBaselines[need.Id]=personalProgressCounts.GetValueOrDefault(need.Id); dirty=true;
        }
        string RowKey(MarketNeed n)=>$"{n.Id}:{n.Count}";
        var dyeIds=dyeNeeds.Select(n=>n.Id).ToHashSet();
        var rows=selected.Where(x=>!dyeIds.Contains(x.Line.Need.Id)).Select(x=>(Need:x.Line.Need,Q:x.Q,Key:RowKey(x.Line.Need),Dye:false,Remaining:x.Line.Need.Count)).ToList();
        foreach(var need in dyeNeeds) {
            int remaining=Math.Max(0,need.Count-DyeStock(need.Id));
            int target=Math.Max(dyeTargets.GetValueOrDefault(need.Id,remaining),remaining);
            if(target==0) continue;
            var row=need with { Count=target };
            var quote=selected.FirstOrDefault(x=>x.Line.Need.Id==need.Id).Q;
            rows.Add((row,quote,"dye:"+need.Id,true,remaining));
        }
        void Persist() { shoppingProgress[scope]=new(completed.ToArray(),baseline,automatic.ToArray(),overrides.ToArray(),dyeTargets,dyeBaselines); SaveProgress(); }
        foreach(var row in rows) {
            if(!ready || overrides.Contains(row.Key) || completed.Contains(row.Key)) continue;
            bool found;
            if(row.Dye) found=dyeTargets.GetValueOrDefault(row.Need.Id)>0 && row.Remaining==0 && dyeBaselines.TryGetValue(row.Need.Id,out int dyeStart) && personalProgressCounts.GetValueOrDefault(row.Need.Id)-dyeStart>=dyeTargets[row.Need.Id];
            else found=baseline.TryGetValue(row.Need.Id,out int start) && personalProgressCounts.GetValueOrDefault(row.Need.Id)-start>=row.Need.Count;
            if(found) { completed.Add(row.Key); automatic.Add(row.Key); dirty=true;
                if(acquisitionNotifications) { try { chat.Print($"[Aether Brew Boutique] Acquired: {row.Need.Count} x {row.Need.Name} (inventory increase detected)"); } catch { } }
            }
        }
        if(dirty) Persist();
        if(rows.Count==0) return;
        bool Done(string key)=>completed.Contains(key);
        long RemainingCost()=>rows.Where(x=>!Done(x.Key)).Sum(x=>x.Q?.Cost??0);
        int Unknown()=>rows.Count(x=>!Done(x.Key)&&x.Q==null&&x.Remaining>0);
        int count=rows.Count(x=>Done(x.Key));
        if(ImGui.TreeNode("Acquisition checklist")) {
            ImGui.TextWrapped($"{count}/{rows.Count} shopping lines acquired");
            ImGui.ProgressBar((float)count/rows.Count,new System.Numerics.Vector2(-1,0));
            ImGui.TextWrapped($"Remaining known cost: {RemainingCost():N0} gil | {Unknown()} unpriced");
            ImGui.TextWrapped(ready?"Watching increases in personal inventory, equipped gear and Armoury Chest. Transfers from storage can also count; use manual overrides if needed.":"Waiting for a complete personal inventory scan. Manual checkboxes remain available.");
            ImGui.TextWrapped("Saved storage does not confirm a new acquisition. Checkboxes and starting counts are saved for this exact selection.");
            foreach(var group in rows.GroupBy(x=>x.Q?.World??(x.Dye&&x.Remaining==0?"Dyes covered by stock":"Other acquisitions")).OrderBy(g=>g.Key)) {
                ImGui.TextWrapped(group.Key);
                foreach(var row in group) {
                    ImGui.PushID("progress-"+row.Key);
                    bool check=Done(row.Key);
                    if(ImGui.Checkbox("##acquired",ref check)) {
                        overrides.Add(row.Key); automatic.Remove(row.Key);
                        if(check) completed.Add(row.Key); else completed.Remove(row.Key);
                        Persist();
                    }
                    ImGui.SameLine();
                    string status=check?(automatic.Contains(row.Key)?" | increase detected":" | manually acquired"):row.Dye&&row.Remaining==0?" | covered by stock; verify acquisition":row.Q!=null?$" | {row.Q.Cost:N0} gil":" | acquisition required";
                    ImGui.TextWrapped($"{row.Need.Count} x {row.Need.Name}"+status+(row.Dye&&!check?$" | {row.Remaining} still needed":""));
                    if(!check && ready && !row.Dye && baseline.TryGetValue(row.Need.Id,out int initial)) ImGui.TextWrapped($"New copies detected: {Math.Clamp(personalProgressCounts.GetValueOrDefault(row.Need.Id)-initial,0,row.Need.Count)}/{row.Need.Count}");
                    ImGui.PopID();
                }
            }
            if(ImGui.Button("Reset shopping progress")) { completed.Clear(); automatic.Clear(); overrides.Clear(); baseline.Clear(); dyeTargets.Clear(); dyeBaselines.Clear(); shoppingProgress.Remove(scope); SaveProgress(); }
            if(progressNotice.Length>0) ImGui.TextWrapped(progressNotice);
            ImGui.TreePop();
        }
        copy.Add("Acquisition checklist (personal inventory increases or manual confirmation)");
        foreach(var row in rows) copy.Add($"[{(Done(row.Key)?"x":" ")}] {row.Need.Count} x {row.Need.Name} | {row.Q?.World??"Other acquisitions"}"+(automatic.Contains(row.Key)?" | increase detected":""));
        copy.Add($"Remaining known cost: {RemainingCost():N0} gil; {Unknown()} unpriced.");
    }
}
