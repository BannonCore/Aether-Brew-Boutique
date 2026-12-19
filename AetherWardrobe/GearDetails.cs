using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Lumina.Excel.Sheets;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
using System.Numerics;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private sealed record GearDetail(string Slot, uint Id, string Name, uint Icon, int Level, string Jobs, bool Untradable, int Channels, byte? A, byte? B, string? AppearanceAlias = null);
    private List<GearDetail> details = new();
    // Explicit selections are keyed by slot AND item, so identical rings can be selected independently.
    private readonly HashSet<(string Slot,uint Id)> selectedShoppingGear = new();
    private bool InShoppingBag(GearDetail p) => selectedShoppingGear.Contains((p.Slot,p.Id));
    private IEnumerable<GearDetail> ShoppingGear() => details.Where(InShoppingBag);
    private void ResetShoppingSelection() { selectedShoppingGear.Clear(); dyeOnly.Clear(); }
    private string gearStatus = "Try on an outfit, then read the current appearance.";
    private ulong detailsActor;
    private long nextGearRead;
    private bool autoGearRead = true;
    private static readonly (string Label, string[] Keys)[] detailSlots = [
        ("Head", ["Head"]), ("Body", ["Body"]), ("Hands", ["Hands"]), ("Legs", ["Legs"]), ("Feet", ["Feet"]),
        ("Main hand", ["MainHand", "Mainhand"]), ("Off hand", ["OffHand", "Offhand"]), ("Earrings", ["Ears"]),
        ("Necklace", ["Neck"]), ("Bracelets", ["Wrists"]), ("Right ring", ["RFinger", "RightRing"]), ("Left ring", ["LFinger", "LeftRing"])];
    private void ClearGearDetails() { details.Clear(); detailsActor = 0; nextGearRead = 0; gearStatus = "Read the current appearance after it has loaded."; }
    private void RefreshGearDetails()
    {
        try {
            var actor = LocalActor();
            LoadPalette();
            var state = ReadState(actor.Index);
            if (state["Equipment"] is not JObject equipment) throw new InvalidDataException("No equipment in Glamourer state.");
            var items = data.GetExcelSheet<Item>();
            var result = new List<GearDetail>();
            int unknown = 0, absent = 0, unknownDyes = 0;
            foreach (var slot in detailSlots) {
                var o = slot.Keys.Select(k => equipment[k]).OfType<JObject>().FirstOrDefault();
                if (o == null || o["ItemId"]?.Type != JTokenType.Integer) { absent++; continue; }
                ulong id = o["ItemId"]!.Value<ulong>();
                if (id == 0) continue;
                if (id > uint.MaxValue || items.GetRowOrDefault((uint)id) is not { } item || string.IsNullOrWhiteSpace(item.Name.ToString())) { unknown++; continue; }
                // The current appearance can resolve the shared invisible wrist model to a wedding item.
                // Recommend the equivalent ordinary glamour item for acquisition; leave the actor untouched.
                uint shoppingId = InvisibleBracelets.ShoppingItemId(slot.Label, (uint)id);
                string? appearanceAlias = null;
                if (shoppingId != (uint)id && items.GetRowOrDefault(shoppingId) is { } equivalent
                    && !string.IsNullOrWhiteSpace(equivalent.Name.ToString())) {
                    appearanceAlias = item.Name.ToString();
                    item = equivalent;
                    id = shoppingId;
                }
                int channels = Math.Min(2,(int)item.DyeCount);
                byte? a = null, b = null;
                if (channels > 0) { try { var stains = ReadStains(o); a = stains.Item1; b = stains.Item2; } catch { unknownDyes++; } }
                string jobs = "Unknown";
                try { jobs = item.ClassJobCategory.Value.Name.ToString(); } catch { }
                result.Add(new(slot.Label,(uint)id,item.Name.ToString(),item.Icon,item.LevelEquip,jobs,item.IsUntradable,channels,a,b,appearanceAlias));
            }
            if (detailsActor != 0 && detailsActor != actor.Actor) ResetShoppingSelection();
            selectedShoppingGear.RemoveWhere(k => !result.Any(p => p.Slot == k.Slot && p.Id == k.Id));
            dyeOnly.RemoveWhere(k => !result.Any(p => p.Slot == k.Slot && p.Id == k.Id));
            details = result; detailsActor = actor.Actor;
            gearStatus = $"Read {result.Count} items from current appearance. {unknown} unrecognized IDs; {absent} missing slot fields; {unknownDyes} unreadable dye entries.";
        } catch (Exception ex) { ClearGearDetails(); gearStatus = "Gear read failed: " + ex.Message; }
        finally { nextGearRead = Environment.TickCount64 + 2000; }
    }
    private IEnumerable<(byte Id,int Count)> RequiredDyes(bool selectedOnly = true) => (selectedOnly ? details.Where(p=>InShoppingBag(p)||DyeOnlySelected(p)) : details).SelectMany(p=>NeededStains(p,selectedOnly)).GroupBy(x=>x).OrderBy(x=>DyeName(x.Key)).Select(x=>(x.Key,x.Count()));
    private string GearDyes(GearDetail p) => p.Channels == 0 ? "Not dyeable" : (p.A.HasValue ? DyeName(p.A.Value) : "Unknown") + (p.Channels == 2 ? " / " + (p.B.HasValue ? DyeName(p.B.Value) : "Unknown") : "");
    private void OpenGearGuide(string name)
    {
        try { Process.Start(new ProcessStartInfo("https://ffxiv.gamerescape.com/w/index.php?search=" + Uri.EscapeDataString(name)) { UseShellExecute = true }); }
        catch (Exception ex) { gearStatus = "Guide could not open: " + ex.Message; }
    }
    private void DrawGearDetails(bool includeMarket = true)
    {
        try { if (detailsActor != 0 && LocalActor().Actor != detailsActor) { ResetShoppingSelection(); ClearGearDetails(); } } catch { ResetShoppingSelection(); ClearGearDetails(); }
        if (details.Count == 0 || (autoGearRead && Environment.TickCount64 >= nextGearRead)) {
            if (Environment.TickCount64 >= nextGearRead) RefreshGearDetails();
        }
        if (details.Count == 0) { ImGui.TextWrapped(gearStatus); return; }
        PumpAcquisition(details.Select(p=>p.Id));
        DrawOwnershipToolbar();
        int signatureRow=0;
        foreach (var p in details) {
            ImGui.PushID(p.Slot);
            try {
                var rowStart=ImGui.GetCursorScreenPos();
                float rowX = ImGui.GetCursorPosX();
                float rowWidth = ImGui.GetContentRegionAvail().X;
                float bagWidth = Math.Max(ImGui.CalcTextSize("Add to Bag").X, ImGui.CalcTextSize("In Bag").X) + 26f;
                bool sideBySide = rowWidth >= bagWidth + 230f;
                float bagX = rowX + Math.Max(0, rowWidth - bagWidth);
                ImGui.BeginGroup();
                try { if (p.Icon != 0 && textures.GetFromGameIcon(new GameIconLookup(p.Icon)).TryGetWrap(out var tex,out _) && tex != null) { ImGui.Image(tex.Handle,new Vector2(56,56)); DrawItemIconActions(p.Id,p.Name); ImGui.SameLine(); } } catch { }
                ImGui.BeginGroup();
                if (sideBySide) ImGui.PushTextWrapPos(bagX - 12f);
                try {
                    ImGui.TextColored(Tone(boutiqueTheme?0x246D98u:0x75CFFFu), p.Slot.ToUpperInvariant());
                    if(boutiqueTheme) ImGui.PushStyleColor(ImGuiCol.Text,Tone(0x382619));
                    try { ImGui.TextWrapped(p.Name); } finally { if(boutiqueTheme) ImGui.PopStyleColor(); }
                    if (p.AppearanceAlias != null) {
                        ImGui.TextWrapped("Invisible glamour equivalent");
                        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Glamourer reported " + p.AppearanceAlias + ". The shopping item shown has the same invisible appearance.");
                    }
                    ImGui.TextWrapped($"Level {p.Level} | {p.Jobs} | {(p.Untradable ? "Untradeable" : "Potentially marketable")}");
                    if(p.Channels==0) ImGui.TextWrapped("Colours: Not dyeable");
                    else {
                        DrawDyeSwatch(p.A??0,"gear-a", "Colour 1: "+(p.A.HasValue?DyeName(p.A.Value):"Unknown"));
                        if(p.Channels>=2) DrawDyeSwatch(p.B??0,"gear-b", "Colour 2: "+(p.B.HasValue?DyeName(p.B.Value):"Unknown"));
                    }
                    DrawOwnership(p.Id);
                    DrawOwnedColours(p);
                    DrawStorefrontPrice(p);
                    // Slot and item scoped so each piece can be expanded independently.
                    if (ImGui.TreeNode($"Acquisition method##{p.Id}")) {
                        try {
                            DrawAcquisition(p.Id);
                            if (BoutiqueButton("Acquisition guide",false)) OpenGearGuide(p.Name);
                        } finally { ImGui.TreePop(); }
                    }
                } finally { if (sideBySide) ImGui.PopTextWrapPos(); }
                ImGui.EndGroup();
                ImGui.EndGroup();
                if (sideBySide) ImGui.SameLine(bagX);
                else ImGui.SetCursorPosX(bagX);
                bool included = InShoppingBag(p);
                if (BoutiqueButton(included ? "In Bag##cart" : "Add to Bag##cart", included, new Vector2(Math.Min(bagWidth,Math.Max(1,rowWidth)),0))) {
                    if (included) selectedShoppingGear.Remove((p.Slot,p.Id));
                    else { dyeOnly.Remove((p.Slot,p.Id)); selectedShoppingGear.Add((p.Slot,p.Id)); }
                }
                if (ImGui.IsItemHovered()) ImGui.SetTooltip(included ? "Remove this piece from your shopping bag" : "Add this piece to your shopping bag");
                if(boutiqueTheme) {
                    float bottom=ImGui.GetCursorScreenPos().Y;
                    if(bottom>rowStart.Y+4) ImGui.GetWindowDrawList().AddLine(rowStart-new Vector2(2,-2),new Vector2(rowStart.X-2,bottom-2),Ink((signatureRow%2==0)?0xC5A371u:0xE4CDA4u),2f);
                }
                signatureRow++;
                ImGui.Spacing(); BoutiqueDivider();
            } finally { ImGui.PopID(); }
        }
        if (includeMarket) DrawMarketPrices(true);
    }
}
