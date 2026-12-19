using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private sealed record NavigationTarget(bool Duty, uint Id, string Name, bool Quest = false);
    private sealed record VendorPosition(uint Territory, uint Map, Vector3 Position, string Zone);
    private Dictionary<uint, VendorPosition[]>? vendorPositions;
    private Dictionary<string,uint[]>? dutyNames;
    private uint navigationErrorItem;
    private string navigationError = "";

    private VendorPosition[] FindVendorPositions(uint npcId)
    {
        // Use local Level rows rather than assuming Garland area IDs are map IDs.
        vendorPositions ??= data.GetExcelSheet<Level>()
            .Where(l => l.Object.RowId >= 1000000 && l.Object.RowId < 2000000 && l.Map.RowId != 0)
            .Select(l => new { Npc = l.Object.RowId, Map = l.Map.Value, Pos = new Vector3(l.X,l.Y,l.Z) })
            .Where(l => l.Map.TerritoryType.RowId != 0 && float.IsFinite(l.Pos.X) && float.IsFinite(l.Pos.Y) && float.IsFinite(l.Pos.Z))
            .GroupBy(l => l.Npc)
            .ToDictionary(g => g.Key, g => g.Select(l => new VendorPosition(l.Map.TerritoryType.RowId,l.Map.RowId,l.Pos,l.Map.PlaceName.Value.Name.ToString())).Distinct().ToArray());
        return vendorPositions.GetValueOrDefault(npcId) ?? Array.Empty<VendorPosition>();
    }

    private uint FindDuty(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return 0;
        // Garland's data is English; resolve exact, unique names against the English sheet.
        dutyNames ??= data.GetExcelSheet<ContentFinderCondition>(ClientLanguage.English)
            .Where(d => d.RowId != 0 && !string.IsNullOrWhiteSpace(d.Name.ToString()))
            .GroupBy(d => d.Name.ToString().Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(d => d.RowId).Distinct().ToArray(), StringComparer.OrdinalIgnoreCase);
        return dutyNames.TryGetValue(name.Trim(),out var ids) && ids.Length == 1 ? ids[0] : 0;
    }

    private void Navigate(uint itemId, System.Action action)
    {
        navigationErrorItem = itemId;
        navigationError = "";
        try {
            if (!client.IsLoggedIn || objects.LocalPlayer == null) throw new InvalidOperationException("Log in to a character first.");
            action();
        } catch (Exception ex) { navigationError = ex.Message; }
    }

    private unsafe void OpenDuty(uint dutyId)
    {
        var agent = AgentContentsFinder.Instance();
        if (agent == null) throw new InvalidOperationException("Duty Finder unavailable.");
        agent->OpenRegularDuty(dutyId, false);
    }

    private void DrawAcquisitionNavigation(uint itemId, NavigationTarget[] targets)
    {
        int index = 0;
        foreach (var target in targets) {
            ImGui.PushID("navigation" + index++);
            try {
                if (target.Quest) {
                    DrawQuestNavigation(itemId, target);
                } else if (target.Duty) {
                    var duty = FindDuty(target.Name);
                    if (duty == 0) continue;
                    DrawDutyUnlock(duty);
                    if (BoutiqueButton("Open Duty Finder",false)) Navigate(itemId,()=>OpenDuty(duty));
                    if (ImGui.IsItemHovered()) ImGui.SetTooltip("Open this duty's entry; does not queue or enter the duty.");
                } else {
                    var locations = FindVendorPositions(target.Id);
                    if (locations.Length == 0) continue;
                    string name = string.IsNullOrWhiteSpace(target.Name) ? "NPC #" + target.Id : target.Name;
                    for (int i=0; i<Math.Min(locations.Length,8); i++) {
                        var location = locations[i];
                        ImGui.PushID(i);
                        try {
                            if (targets.Length > 1 || locations.Length > 1) ImGui.TextWrapped(name + (string.IsNullOrWhiteSpace(location.Zone)?"":" | " + location.Zone));
                            else if (!string.IsNullOrWhiteSpace(location.Zone)) ImGui.TextWrapped(location.Zone);
                            if (BoutiqueButton("Open Vendor Map",false)) Navigate(itemId,()=> {
                                if (!gameGui.OpenMapWithMapLink(location.Territory,location.Map,location.Position)) throw new InvalidOperationException("Could not open this map.");
                            });
                            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Show the NPC's recorded location on the in-game map.");
                        } finally { ImGui.PopID(); }
                    }
                }
            } catch (Exception ex) { navigationErrorItem=itemId; navigationError=ex.Message; }
            finally { ImGui.PopID(); }
        }
    }
}
