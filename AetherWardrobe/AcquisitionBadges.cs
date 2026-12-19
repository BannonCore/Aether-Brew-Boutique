using System.Numerics;
using Dalamud.Interface.Textures;
using Lumina.Excel.Sheets;
using Dalamud.Bindings.ImGui;
namespace AetherWardrobe;
public sealed partial class Plugin
{
    private enum SourceKind { Unknown, Dungeon, Raid, Trial, Duty, Tomestone, Market, Vendor, Craft, Quest, Seasonal, Pvp, Saucer, Store, Currency, Monster }
    private static SourceKind ClassifySource(string text) {
        var s=text.ToLowerInvariant();
        if(s.Contains("tomestone") || s.Contains("poetics"))return SourceKind.Tomestone;
        if(s.Contains("wolf mark") || s.Contains("pvp") || s.Contains("trophy crystal"))return SourceKind.Pvp;
        if(s.Contains("gold saucer") || s.Contains(" mgp"))return SourceKind.Saucer;
        if(s.Contains("online store") || s.Contains("mog station"))return SourceKind.Store;
        if(s.Contains("seasonal") || s.Contains("seasonal event"))return SourceKind.Seasonal;
        if(s.StartsWith("npc vendor") || s.StartsWith("npc:"))return SourceKind.Vendor;
        if(s.StartsWith("market board"))return SourceKind.Market;
        if(s.StartsWith("dungeon"))return SourceKind.Dungeon;
        if(s.StartsWith("raid") || s.StartsWith("alliance raid"))return SourceKind.Raid;
        if(s.StartsWith("trial"))return SourceKind.Trial;
        if(s.StartsWith("duty"))return SourceKind.Duty;
        if(s.StartsWith("crafted"))return SourceKind.Craft;
        if(s.StartsWith("related quest") || s.StartsWith("quest"))return SourceKind.Quest;
        if(s.StartsWith("exchange"))return SourceKind.Currency;
        if(s.StartsWith("monster"))return SourceKind.Monster;
        return SourceKind.Unknown;
    }
    private readonly Dictionary<string,uint> currencyIcons = new(StringComparer.OrdinalIgnoreCase);
    private uint CurrencyIcon(string text) {
        if(!text.StartsWith("Exchange cost:",StringComparison.OrdinalIgnoreCase)) return 0;
        var parts=text.Substring("Exchange cost:".Length).Trim().Split(" x ",2,StringSplitOptions.None);
        if(parts.Length!=2 || parts[1].Contains(',')) return 0;
        var name=parts[1].Trim();
        if(currencyIcons.TryGetValue(name,out uint cached)) return cached;
        uint icon=0;
        try {
            foreach(var row in data.GetExcelSheet<Item>()) {
                if(string.Equals(row.Name.ToString(),name,StringComparison.OrdinalIgnoreCase)) { icon=row.Icon; break; }
            }
        } catch { }
        currencyIcons[name]=icon; return icon;
    }
    private void AcquisitionIcon(SourceKind kind, string text="") {
        float size=Math.Max(17f,ImGui.GetTextLineHeight());
        uint native=CurrencyIcon(text);
        if(native==0) native=kind switch {
            SourceKind.Dungeon=>61801u, SourceKind.Raid=>61802u, SourceKind.Trial=>61804u,
            SourceKind.Pvp=>61806u, SourceKind.Vendor=>60413u, SourceKind.Quest=>61431u,
            SourceKind.Monster=>60004u, _=>0u
        };
        try {
            if(native!=0 && textures.GetFromGameIcon(new GameIconLookup(native)).TryGetWrap(out var tex,out _) && tex!=null) {
                ImGui.Image(tex.Handle,new Vector2(size,size)); ImGui.SameLine(); return;
            }
        } catch { }
        var p=ImGui.GetCursorScreenPos(); var d=ImGui.GetWindowDrawList();
        uint color=Ink(kind switch { SourceKind.Vendor=>0x567747u, SourceKind.Market=>0x287BADu, SourceKind.Raid or SourceKind.Trial=>0x77569Au, SourceKind.Tomestone or SourceKind.Currency=>0x287F88u, SourceKind.Pvp=>0xA64E4Eu, SourceKind.Craft or SourceKind.Quest=>0x966B38u, SourceKind.Seasonal or SourceKind.Saucer=>0xA67A35u, SourceKind.Store=>0x98739Fu, SourceKind.Unknown=>0x777777u, _=>0x547EA2u });
        uint white=Ink(0xFFFFFFu); Vector2 V(float x,float y)=>p+new Vector2(x*size/20,y*size/20);
        void L(float x,float y,float a,float b)=>d.AddLine(V(x,y),V(a,b),white,1.5f);
        void R(float x,float y,float a,float b)=>d.AddRect(V(x,y),V(a,b),white,1f);
        d.AddRectFilled(p,p+new Vector2(size),color,4f);
        switch(kind) {
            case SourceKind.Dungeon: R(4,6,16,17); L(4,6,4,3); L(8,6,8,3); L(12,6,12,3); L(16,6,16,3); R(8,11,12,17); break;
            case SourceKind.Raid: L(4,4,16,4); L(4,4,5,12); L(16,4,15,12); L(5,12,10,17); L(15,12,10,17); L(10,6,10,13); break;
            case SourceKind.Trial: case SourceKind.Pvp: L(4,4,16,16); L(16,4,4,16); L(3,12,8,17); L(12,17,17,12); break;
            case SourceKind.Tomestone: R(6,3,14,17); L(8,6,12,6); L(8,9,12,9); L(8,12,12,12); break;
            case SourceKind.Market: R(4,8,16,16); L(3,8,5,4); L(5,4,15,4); L(15,4,17,8); L(8,4,7,8); L(12,4,13,8); L(4,12,16,12); break;
            case SourceKind.Vendor: R(5,9,15,16); L(7,9,7,5); L(7,5,13,5); L(13,5,13,9); L(8,13,12,13); break;
            case SourceKind.Craft: L(5,16,13,8); R(8,4,16,8); break;
            case SourceKind.Quest: R(5,4,15,16); L(7,7,13,7); L(7,10,13,10); L(7,13,11,13); break;
            case SourceKind.Seasonal: case SourceKind.Store: R(4,7,16,16); L(10,7,10,16); L(4,10,16,10); L(10,7,6,3); L(10,7,14,3); break;
            case SourceKind.Saucer: case SourceKind.Currency: L(10,3,16,10); L(16,10,10,17); L(10,17,4,10); L(4,10,10,3); L(10,6,10,14); break;
            case SourceKind.Monster: L(5,4,7,11); L(10,3,11,11); L(15,4,14,11); L(6,14,10,17); L(10,17,14,14); break;
            case SourceKind.Duty: L(10,3,17,10); L(17,10,10,17); L(10,17,3,10); L(3,10,10,3); break;
            default: L(7,6,10,4); L(10,4,13,6); L(13,6,10,10); L(10,10,10,12); L(10,15,10,16); break;
        }
        ImGui.Dummy(new Vector2(size)); ImGui.SameLine();
    }
    private void DrawSourceLine(string text, SourceKind? kind=null) {
        AcquisitionIcon(kind ?? ClassifySource(text),text); ImGui.TextWrapped(text);
    }
}
