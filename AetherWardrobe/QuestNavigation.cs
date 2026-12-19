using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Lumina.Excel.Sheets;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private sealed record QuestDestination(string Npc, string Zone, uint Territory, uint Map, Vector3 Position);
    private readonly Dictionary<(uint, string), QuestDestination?> questDestinations = new();

    private QuestDestination? ResolveQuest(NavigationTarget target)
    {
        var key = (target.Id, target.Name);
        if (questDestinations.TryGetValue(key, out var cached)) return cached;
        QuestDestination? result = null;
        try {
            var sheet = data.GetExcelSheet<Quest>(ClientLanguage.English);
            var quest = sheet.GetRowOrDefault(target.Id);
            if (quest is not { } q || !string.Equals(q.Name.ToString().Trim(), target.Name.Trim(), StringComparison.OrdinalIgnoreCase)) {
                var matches = sheet.Where(x => string.Equals(x.Name.ToString().Trim(), target.Name.Trim(), StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                quest = matches.Length == 1 ? matches[0] : null;
            }
            if (quest is { } matched && matched.IssuerLocation.RowId != 0) {
                var level = matched.IssuerLocation.Value;
                if (level.Map.RowId == 0) return questDestinations[key] = null;
                var map = level.Map.Value;
                if (map.TerritoryType.RowId == 0) return questDestinations[key] = null;
                var pos = new Vector3(level.X, level.Y, level.Z);
                if (float.IsFinite(pos.X) && float.IsFinite(pos.Y) && float.IsFinite(pos.Z)) {
                    var npc = data.GetExcelSheet<ENpcResident>(ClientLanguage.English).GetRowOrDefault(matched.IssuerStart.RowId);
                    result = new QuestDestination(npc?.Singular.ToString() ?? "", map.PlaceName.Value.Name.ToString(), map.TerritoryType.RowId, map.RowId, pos);
                }
            }
        } catch { /* Leave acquisition guide as fallback. */ }
        questDestinations[key] = result;
        return result;
    }

    private void DrawQuestNavigation(uint itemId, NavigationTarget target)
    {
        var destination = ResolveQuest(target);
        if (destination == null) return;
        DrawQuestCompletion(target);
        ImGui.TextWrapped("Quest start: " + string.Join(" | ", new[]{destination.Npc, destination.Zone}.Where(x => !string.IsNullOrWhiteSpace(x))));
        if (BoutiqueButton("Show Quest Location", false)) Navigate(itemId, () => {
            if (!gameGui.OpenMapWithMapLink(destination.Territory, destination.Map, destination.Position)) throw new InvalidOperationException("Could not open quest map.");
        });
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Recorded starting location; quest and reward availability are not verified.");
    }
}
