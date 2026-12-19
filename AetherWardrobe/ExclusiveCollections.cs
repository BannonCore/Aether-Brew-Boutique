using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;
using System.Diagnostics;
using Newtonsoft.Json.Linq;
namespace AetherWardrobe;
public sealed partial class Plugin
{
    private sealed record ExclusiveSource(string Bundle, string Kind, string History, string Url, bool Paid, string[] Items);
    // Curated exact English item names. Never classify an unknown item by a name prefix.
    private static readonly ExclusiveSource[] exclusiveSources = [
        new("Choir Attire","Online Store / historical seasonal reward","Starlight Celebration (2018); check current store availability.","https://store.finalfantasyxiv.com/ffxivstore/en-us/product/615",true,["Choir Hat","Choir Robe","Choir Shoes"]),
        new("Night of Devilry Attire","Online Store / historical seasonal reward","All Saints' Wake (2024); recorded Online Store source. Check current availability.","https://ffxivcollect.com/armoires/890",true,["Night of Devilry Horns","Night of Devilry Shirt","Night of Devilry Fingerless Gloves","Night of Devilry Trousers","Night of Devilry Boots"]),
        new("The Warden's Attire","Online Store","Paid outfit bundle; check current regional price and availability.","https://store.finalfantasyxiv.com/ffxivstore/en-us/product/1087",true,["The Warden's Wreath","The Warden's Dress","The Warden's Vambraces","The Warden's Tanga","The Warden's Thighboots","The Warden's Earring"]),
        new("Angelic Attire","Online Store","Paid outfit bundle; check current regional price and availability.","https://store.finalfantasyxiv.com/ffxivstore/en-us/product/434",true,["Angelic Slops","Angelic Chaplets","Angelic Circlet","Angelic Wings","Angelic Thighboots"]),
        new("Faerie Tale Prince's Attire","Online Store","Paid outfit bundle; verify current regional price and availability on the product page.","https://store.finalfantasyxiv.com/ffxivstore/en-us/product/449",true,["Faerie Tale Prince's Circlet","Faerie Tale Prince's Vest","Faerie Tale Prince's Gloves","Faerie Tale Prince's Slops","Faerie Tale Prince's Boots"]),
        new("Faerie Tale Princess's Attire","Online Store","Paid outfit bundle; verify current regional price and availability on the product page.","https://store.finalfantasyxiv.com/ffxivstore/en-us/product/450",true,["Faerie Tale Princess's Tiara","Faerie Tale Princess's Dress","Faerie Tale Princess's Gloves","Faerie Tale Princess's Long Skirt","Faerie Tale Princess's Heels"]),
        new("Grisly Bear Attire","Seasonal reward","All Saints' Wake 2026 (15 October–2 November, Pacific dates). Event ended; later availability not verified.","https://na.finalfantasyxiv.com/blog/003906.html",false,["Grisly Bear Head","Grisly Bear Suit"]),
        new("Lucian Prince's Attire","Seasonal collaboration reward","A Nocturne for Heroes (FFXV); documented rerun 24 September–13 October 2026. Event ended; future availability unknown.","https://na.finalfantasyxiv.com/lodestone/topics/detail/ce9a589b2272b39e2987a7ef349b445c29b537b3",false,["Lucian Prince's Jacket","Lucian Prince's Fingerless Glove","Lucian Prince's Bottoms","Lucian Prince's Boots"]),
        new("Metian Attire","Seasonal collaboration reward","The Path Infernal (FFXVI); check official event page for dates and eligibility.","https://na.finalfantasyxiv.com/lodestone/special/ffxvi/e86ytg2ko3",false,["Metian Vest","Metian Gauntlets","Metian Chausses","Metian Sollerets"]),
        new("Housemaid Attire","Promotional reward (historical)","2016 Europe/Australia/New Zealand campaign. This historical source does not establish current availability.","https://na.finalfantasyxiv.com/lodestone/topics/detail/9303c603b00fb18f64bd7d0beaeba8eead0ebecd",false,["Housemaid's Brim","Housemaid's Apron Dress","Housemaid's Wristdresses","Housemaid's Bloomers","Housemaid's Pumps"])
    ];
    private ExclusiveSource? ExclusiveFor(uint id) {
        try { if(data.GetExcelSheet<Item>().GetRowOrDefault(id) is {} item) return exclusiveSources.FirstOrDefault(s=>s.Items.Contains(item.Name.ToString(),StringComparer.OrdinalIgnoreCase)); } catch { }
        return null;
    }
    // Public community catalogue, not a character ownership request. One fetch per session,
    // with a delayed retry on failure. Only explicit source types are classified.
    private sealed record CollectSource(string Type,string Text,string Url);
    private Dictionary<string,CollectSource[]>? collectSources;
    private Task<Dictionary<string,CollectSource[]>>? collectTask;
    private long collectRetry;
    private async Task<Dictionary<string,CollectSource[]>> FetchCollectSources(CancellationToken ct) {
        var root=await MarketJson("https://ffxivcollect.com/api/armoires?lang=en",ct).ConfigureAwait(false);
        if(root["results"] is not JArray rows || rows.Count==0) throw new InvalidDataException("Empty Armoire catalogue");
        var entries=new Dictionary<string,List<CollectSource>>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in rows.OfType<JObject>()) {
            string name=AcqString(row["name"]).Trim();
            long id=Number(row["id"]);
            if(name.Length==0 || id<=0)continue;
            foreach(var source in AcqArray(row["sources"]).OfType<JObject>()) {
                string type=AcqString(source["type"]).Trim(), text=AcqString(source["text"]).Trim();
                if(!IsCollectStore(type) && !IsCollectEvent(type)) {
                    // Some catalogue source types are generic; accept explicit named event evidence only.
                    var eventNames=new[]{"Starlight Celebration","All Saints' Wake","Hatching-tide","Valentione's Day","Little Ladies' Day","Moonfire Faire","The Rising","Heavensturn","Make It Rain"};
                    if(eventNames.Any(e=>text.Contains(e,StringComparison.OrdinalIgnoreCase))) type="Seasonal Event";
                    else continue;
                }
                if(!entries.TryGetValue(name,out var list))entries[name]=list=new();
                list.Add(new(type,text,"https://ffxivcollect.com/armoires/"+id));
            }
        }
        if(entries.Count==0)throw new InvalidDataException("No recognised exclusive acquisition records");
        return entries.ToDictionary(x=>x.Key,x=>x.Value.Distinct().ToArray(),StringComparer.OrdinalIgnoreCase);
    }
    private static bool IsCollectStore(string type) => type.Equals("Online Store",StringComparison.OrdinalIgnoreCase) || type.Equals("Mog Station",StringComparison.OrdinalIgnoreCase) || type.Equals("Mogstation",StringComparison.OrdinalIgnoreCase);
    private static bool IsCollectEvent(string type) => type.Equals("Seasonal Event",StringComparison.OrdinalIgnoreCase) || type.Equals("Seasonal",StringComparison.OrdinalIgnoreCase) || type.Equals("Promotion",StringComparison.OrdinalIgnoreCase) || type.Equals("Promotional",StringComparison.OrdinalIgnoreCase) || type.Equals("Campaign",StringComparison.OrdinalIgnoreCase) || type.Equals("Collaboration",StringComparison.OrdinalIgnoreCase);
    private void PumpCollectSources() {
        if(collectTask is {IsCompleted:true} done) {
            collectTask=null;
            try {collectSources=done.GetAwaiter().GetResult();} catch {collectRetry=Environment.TickCount64+300000;}
        }
        if(collectSources==null && collectTask==null && Environment.TickCount64>=collectRetry)
            collectTask=FetchCollectSources(marketCancel.Token);
    }
    private CollectSource[] CollectFor(uint id) {
        try { if(collectSources!=null && data.GetExcelSheet<Item>().GetRowOrDefault(id) is {} item && collectSources.TryGetValue(item.Name.ToString().Trim(),out var sources))return sources; } catch { }
        return Array.Empty<CollectSource>();
    }
    private bool DrawCollectSources(uint id,ExclusiveSource? curated) {
        var sources=CollectFor(id);
        int index=0;
        foreach(var source in sources) {
            bool store=IsCollectStore(source.Type);
            if(curated!=null && (store==curated.Paid))continue;
            ImGui.PushID("collect-source"+index++);
            try {
                DrawSourceLine((store?"Online Store":source.Type)+(source.Text.Length>0 && !source.Text.Equals(source.Type,StringComparison.OrdinalIgnoreCase)?": "+source.Text:""),store?SourceKind.Store:SourceKind.Seasonal);
                ImGui.Indent();
                try {
                    ImGui.TextWrapped(store?"Real-money source; exact bundle and current availability not verified.":"Recorded event or promotion; current availability not verified.");
                    if(BoutiqueButton("View FFXIV Collect source",false)) {
                        try { Process.Start(new ProcessStartInfo(source.Url){UseShellExecute=true}); } catch(Exception ex) {shopperNotice=ex.Message;}
                    }
                    if(store && BoutiqueButton("Open Online Store",false)) {
                        try { Process.Start(new ProcessStartInfo("https://store.finalfantasyxiv.com/ffxivstore/en-us/"){UseShellExecute=true}); } catch(Exception ex) {shopperNotice=ex.Message;}
                    }
                } finally {ImGui.Unindent();}
            } finally {ImGui.PopID();}
        }
        return sources.Length>0;
    }
    private void DrawExclusive(ExclusiveSource source) {
        DrawSourceLine(source.Kind+": "+source.Bundle,source.Paid?SourceKind.Store:SourceKind.Seasonal);
        ImGui.Indent();
        try {
            ImGui.TextWrapped(source.History);
            if(source.Paid) ImGui.TextWrapped("Real-money purchase; not included in gil estimates.");
            if(BoutiqueButton(source.Paid?(source.Url.Contains("store.finalfantasyxiv.com/")?"View Online Store Product":"View acquisition source"):"View official event information",false)) {
                try { Process.Start(new ProcessStartInfo(source.Url){UseShellExecute=true}); } catch(Exception ex) { shopperNotice=ex.Message; }
            }
        } finally { ImGui.Unindent(); }
    }
    private void DrawExclusiveBag(IEnumerable<uint> ids,List<string> copy) {
        var bundles=ids.Select(ExclusiveFor).Where(s=>s!=null && s.Paid).Select(s=>s!).DistinctBy(s=>s.Bundle).ToArray();
        if(bundles.Length==0)return;
        BoutiqueHeading("Online Store bundles");
        ImGui.TextWrapped("Separate real-money purchases; current price and eligibility not verified.");
        copy.Add("Online Store bundles (not included in gil totals):");
        foreach(var source in bundles) {
            ImGui.PushID(source.Bundle);
            try { DrawExclusive(source); copy.Add(source.Bundle+" — "+source.Url); } finally { ImGui.PopID(); }
        }
    }
}
