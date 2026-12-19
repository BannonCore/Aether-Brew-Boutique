using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private bool submitMarketSearch = true;
    private uint marketSearchNoticeItem;
    private string marketSearchNotice = "";
    private bool CanMarketSearch(uint id) {
        try { return id != 0 && data.GetExcelSheet<Item>().GetRowOrDefault(id) is {} item && !item.IsUntradable; }
        catch { return false; }
    }
    private void DrawMarketSearch(uint id) {
        if(!CanMarketSearch(id)) return;
        if(BoutiqueButton("Search on Market Board",false)) PrepareMarketSearch(id);
        if(ImGui.IsItemHovered()) ImGui.SetTooltip("Fill the item name in an already-open Market Board; otherwise copy the name for manual search. Automatic submission is configurable in Preferences.");
        if(marketSearchNoticeItem==id && marketSearchNotice.Length>0) ImGui.TextWrapped(marketSearchNotice);
    }
    private unsafe void PrepareMarketSearch(uint id) {
        marketSearchNoticeItem=id;
        marketSearchNotice="";
        try {
            if(!CanMarketSearch(id) || data.GetExcelSheet<Item>().GetRowOrDefault(id) is not {} item) return;
            string name=item.Name.ToString();
            if(string.IsNullOrWhiteSpace(name)) return;
            // Always provide a clipboard fallback, even if the native UI is unavailable.
            ImGui.SetClipboardText(name);
            marketSearchNotice="Item name copied. Open a Market Board, paste the name and press Search.";
            shopperNotice=marketSearchNotice;
            if(!client.IsLoggedIn || objects.LocalPlayer==null) return;
            var agent=AgentItemSearch.Instance();
            if(agent==null || !agent->IsAgentActive() || !agent->IsAddonReady() || !agent->IsAddonShown()) return;
            var addon=(AddonItemSearch*)gameGui.GetAddonByName("ItemSearch",1).Address;
            if(addon==null || addon->SearchTextInput==null) return;
            addon->SearchTextInput->SetText(name);
            marketSearchNotice="Item name entered. Press Search on the Market Board (clipboard fallback available).";
            if(submitMarketSearch && addon->SearchButton != null) {
                addon->RunSearch(false);
                marketSearchNotice="Market Board search requested for "+name+".";
            }
        } catch(Exception ex) {
            marketSearchNotice="Market Board input unavailable; use the copied item name if available. "+ex.Message;
        }
        shopperNotice=marketSearchNotice;
    }
}
