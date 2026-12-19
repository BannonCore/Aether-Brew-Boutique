using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using System.Diagnostics;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private readonly IChatGui chat;
    private readonly HashSet<(string Slot,uint Id)> dyeOnly = new();
    private string shopperNotice = "";
    private void DrawItemIconActions(uint id, string name)
    {
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(name + "\nClick: local chat item link (click the link for native details)\nRight-click: item actions");
        if (ImGui.IsItemClicked(ImGuiMouseButton.Left)) PrintItemLink(id);
        if (ImGui.BeginPopupContextItem("item-actions")) {
            if(ImGui.MenuItem("Show item link in local chat")) PrintItemLink(id);
            if(ImGui.MenuItem("Copy item name")) ImGui.SetClipboardText(name);
            try {
                if(data.GetExcelSheet<Item>().GetRowOrDefault(id) is {} row && !row.IsUntradable) {
                    if(ImGui.MenuItem("Search on Market Board")) PrepareMarketSearch(id);
                    if(ImGui.MenuItem("Copy Market Board search name")) ImGui.SetClipboardText(name);
                    if(ImGui.MenuItem("Open Universalis")) Process.Start(new ProcessStartInfo($"https://universalis.app/market/{id}"){UseShellExecute=true});
                }
            } catch(Exception ex) { shopperNotice=ex.Message; }
            if(IsCraftable(id) && ImGui.MenuItem("Find crafting recipe")) OpenShopperRecipe(id);
            ImGui.EndPopup();
        }
    }
    private void PrintItemLink(uint id) {
        try { if(client.IsLoggedIn) chat.Print(SeString.CreateItemLink(id,false)); }
        catch(Exception ex) { shopperNotice=ex.Message; }
    }
    private unsafe void OpenShopperRecipe(uint id) {
        try { if(!client.IsLoggedIn) return; var agent=FFXIVClientStructs.FFXIV.Client.UI.Agent.AgentRecipeNote.Instance(); if(agent!=null) agent->SearchRecipeByItemId(id,0); }
        catch(Exception ex) { shopperNotice=ex.Message; }
    }
    // Only actual inventory stains, never Glamourer appearance. Choose a single copy
    // for both channels; do not combine matching colours from two separate copies.
    private (byte A,byte B,string Source)? BestOwnedStains(GearDetail p)
    {
        if(!client.IsLoggedIn || !owned.ContainsKey(p.Id)) return null;
        (byte A,byte B,string Source)? best=null; int score=-1;
        foreach(var (type,location) in ownershipContainers) {
            // Equipped gear can have a glamour overlay. Limit to inventory/armoury copies.
            if(location=="Equipped gear") continue;
            try {
                foreach(var item in inventory.GetInventoryItems(type)) {
                    if(item.IsEmpty || item.Quantity==0 || item.BaseItemId!=p.Id || item.Stains.Length<p.Channels) continue;
                    byte a=item.Stains.Length>0?item.Stains[0]:(byte)0, b=item.Stains.Length>1?item.Stains[1]:(byte)0;
                    int matches=(p.Channels>=1 && p.A.HasValue && p.A.Value==a?1:0)+(p.Channels>=2 && p.B.HasValue && p.B.Value==b?1:0);
                    if(matches>score) { score=matches; best=(a,b,location); }
                }
            } catch { }
        }
        if(ownershipActor!=0 && ownershipActor==snapshotCharacter &&
           storageSnapshots.TryGetValue("Glamour Dresser",out var dresser) && dresser.Stains!=null && dresser.Stains.TryGetValue(p.Id,out var pairs)) {
            foreach(ushort pair in pairs) {
                byte a=(byte)(pair & 255), b=(byte)(pair >> 8);
                int matches=(p.Channels>=1 && p.A.HasValue && p.A.Value==a?1:0)+(p.Channels>=2 && p.B.HasValue && p.B.Value==b?1:0);
                if(matches>score) { score=matches; best=(a,b,dresserScanned?"Glamour Dresser":"Glamour Dresser (saved "+dresser.ScannedAt.ToLocalTime().ToString("g")+")"); }
            }
        }
        if(ownershipActor!=0 && ownershipActor==snapshotCharacter) {
            foreach(var storage in storageSnapshots.Where(x=>x.Key.StartsWith("Retainer:") && !x.Key.EndsWith(":gear"))) {
                if(storage.Value.Stains==null || !storage.Value.Stains.TryGetValue(p.Id,out var retainerPairs)) continue;
                foreach(ushort pair in retainerPairs) {
                    byte a=(byte)(pair & 255), b=(byte)(pair >> 8);
                    int matches=(p.Channels>=1 && p.A.HasValue && p.A.Value==a?1:0)+(p.Channels>=2 && p.B.HasValue && p.B.Value==b?1:0);
                    if(matches>score) { score=matches; best=(a,b,(storage.Value.DisplayName??storage.Key)+(liveStorageKeys.Contains(storage.Key)?"":" (saved "+storage.Value.ScannedAt.ToLocalTime().ToString("g")+")")); }
                }
            }
        }
        return best;
    }
    private bool DyeOnlyEligible(GearDetail p) => p.Channels>0 && details.Count(x=>x.Id==p.Id)==1 && BestOwnedStains(p).HasValue;
    private bool DyeOnlySelected(GearDetail p) => dyeOnly.Contains((p.Slot,p.Id)) && !InShoppingBag(p) && DyeOnlyEligible(p);
    private IEnumerable<byte> NeededStains(GearDetail p,bool selectedOnly) {
        var existing=selectedOnly && DyeOnlySelected(p)?BestOwnedStains(p):null;
        if(p.Channels>=1 && p.A is byte a && a!=0 && (!existing.HasValue || existing.Value.A!=a)) yield return a;
        if(p.Channels>=2 && p.B is byte b && b!=0 && (!existing.HasValue || existing.Value.B!=b)) yield return b;
    }
    private void DrawOwnedColours(GearDetail p) {
        if(p.Channels==0 || BestOwnedStains(p) is not {} s) return;
        ImGui.TextWrapped("Owned copy — "+s.Source+": "+DyeName(s.A)+(p.Channels>=2?" / "+DyeName(s.B):""));
        if(!DyeOnlyEligible(p)) return;
        bool selected=DyeOnlySelected(p);
        if(BoutiqueButton(selected?"Dyes only: selected":"Add dyes only",selected)) {
            if(selected) dyeOnly.Remove((p.Slot,p.Id));
            else { selectedShoppingGear.Remove((p.Slot,p.Id)); dyeOnly.Add((p.Slot,p.Id)); }
        }
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("Use an existing inventory, armoury, dresser or retainer copy; only nonmatching dye channels are counted. Saved dresser or retainer colours may be outdated. No equipment purchase.");
    }
    private void DrawShopperSummary() {
        int ownedCount=details.Count(p=>owned.ContainsKey(p.Id));
        int buy=ShoppingGear().Count();
        var only=details.Where(DyeOnlySelected).ToArray();
        int matched=only.Sum(p=> {
            var s=BestOwnedStains(p); if(!s.HasValue) return 0;
            return (p.Channels>=1 && p.A is byte a && a!=0 && a==s.Value.A?1:0)+(p.Channels>=2 && p.B is byte b && b!=0 && b==s.Value.B?1:0);
        });
        ImGui.TextWrapped($"Outfit pieces owned (including saved): {ownedCount}/{details.Count}");
        ImGui.TextWrapped($"Equipment selected: {buy} | Existing copies selected: {only.Length}");
        ImGui.TextWrapped($"Matching dyes already applied: {matched} | Dye applications needed: {RequiredDyes().Sum(x=>x.Count)}");
        if(buy>0 || dyeOnly.Count>0) if(BoutiqueButton("Clear Shopping Bag",false)) { ResetShoppingSelection(); bagPricePending=false; observedBagKey=null; }
        if(shopperNotice.Length>0) ImGui.TextWrapped(shopperNotice);
    }
}
