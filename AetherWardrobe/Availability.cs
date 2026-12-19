using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
namespace AetherWardrobe;
public sealed partial class Plugin
{
    private Dictionary<uint,uint[]>? instanceByDuty;
    private unsafe void DrawDutyUnlock(uint duty) {
        if(!client.IsLoggedIn || !playerState.IsLoaded) return;
        try {
            instanceByDuty ??= data.GetExcelSheet<Lumina.Excel.Sheets.InstanceContent>().Where(x=>x.ContentFinderCondition.RowId!=0).GroupBy(x=>x.ContentFinderCondition.RowId).ToDictionary(g=>g.Key,g=>g.Select(x=>x.RowId).Distinct().ToArray());
            if(!instanceByDuty.TryGetValue(duty,out var ids) || ids.Length!=1) return;
            bool unlocked=UIState.IsInstanceContentUnlocked(ids[0]);
            ImGui.TextWrapped(unlocked?"Duty unlocked on this character (entry requirements still apply).":"Duty not unlocked on this character; check unlock quest.");
        } catch { ImGui.TextWrapped("Duty unlock status unavailable."); }
    }
    private unsafe void DrawQuestCompletion(NavigationTarget target) {
        if(!client.IsLoggedIn || !playerState.IsLoaded) return;
        try {
            var row=data.GetExcelSheet<Quest>().GetRowOrDefault(target.Id);
            if(row is not {} q || !string.Equals(q.Name.ToString().Trim(),target.Name.Trim(),StringComparison.OrdinalIgnoreCase) || q.RowId<65536) return;
            var ui=UIState.Instance(); if(ui==null)return;
            ImGui.TextWrapped(ui->IsUnlockLinkUnlockedOrQuestCompleted(q.RowId)?"Related quest completed; reward eligibility may vary.":"Related quest not completed; prerequisites may apply.");
        } catch { ImGui.TextWrapped("Quest completion status unavailable."); }
    }
    private void DrawRecipeUnlock(uint itemId) { ImGui.TextWrapped("Recipe listed; crafting level and recipe-book unlock may be required."); }
    private void DrawAvailabilityNote(uint id) {
        if(ExclusiveFor(id)!=null || CollectFor(id).Length>0) ImGui.TextWrapped("Event/store availability: check the linked source for current eligibility.");
    }
}
