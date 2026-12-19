using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private HashSet<uint>? craftableItems;
    private string craftingLogError = "";
    private uint craftingLogErrorItem;

    private bool IsCraftable(uint itemId)
    {
        if (craftableItems == null)
        {
            try
            {
                craftableItems = data.GetExcelSheet<Recipe>()
                    .Select(r => r.ItemResult.RowId).Where(id => id != 0).ToHashSet();
            }
            catch { return false; }
        }
        return craftableItems.Contains(itemId);
    }

    private unsafe void DrawCraftingLog(uint itemId)
    {
        if (!IsCraftable(itemId)) return;
        DrawRecipeUnlock(itemId);
        if (BoutiqueButton("Open Crafting Log", false))
        {
            craftingLogErrorItem = itemId;
            craftingLogError = "";
            try
            {
                if (!client.IsLoggedIn || objects.LocalPlayer == null)
                    throw new InvalidOperationException("Log in to a character first.");
                var agent = AgentRecipeNote.Instance();
                if (agent == null) throw new InvalidOperationException("Crafting Log unavailable.");
                agent->SearchRecipeByItemId(itemId, 0);
            }
            catch (Exception ex) { craftingLogError = ex.Message; }
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Find this item's recipes in the in-game Crafting Log.");
        if (craftingLogErrorItem == itemId && craftingLogError.Length > 0)
            ImGui.TextWrapped(craftingLogError);
    }
}
