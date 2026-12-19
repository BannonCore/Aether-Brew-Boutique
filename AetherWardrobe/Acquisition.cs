using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;
using Newtonsoft.Json.Linq;
using System.Net.Http;
namespace AetherWardrobe;
public sealed partial class Plugin
{
    private sealed record AcquisitionSource(string[] Lines, NavigationTarget[] Targets, bool Craft = false);
    private sealed record AcquisitionInfo(AcquisitionSource[] Groups, long? Gil, string Vendor) {
        public string[] Sources => Groups.SelectMany(g=>g.Lines).Distinct().ToArray();
    }
    private readonly Dictionary<uint,AcquisitionInfo> acquisitionCache = new();
    private readonly Dictionary<uint,long> acquisitionRetry = new();
    private Task<(uint Id,AcquisitionInfo Info)>? acquisitionTask;
    private uint acquisitionActive;
    private long acquisitionNext;
    private static string AcqString(JToken? t) => t?.Type == JTokenType.String ? t.Value<string>() ?? "" : "";
    private static IEnumerable<JToken> AcqArray(JToken? t) => t is JArray a ? a : Enumerable.Empty<JToken>();
    private static string AcqId(JToken? t) => t is JValue ? t.ToString() : "";
    private async Task<(uint Id,AcquisitionInfo Info)> FetchAcquisition(uint id,CancellationToken ct)
    {
        var root=await MarketJson($"https://www.garlandtools.org/db/doc/item/en/3/{id}.json",ct).ConfigureAwait(false);
        if(root["item"] is not JObject item || AcqId(item["id"])!=id.ToString()) throw new InvalidDataException("Unexpected item response");
        var parts=AcqArray(root["partials"]).OfType<JObject>().ToArray();
        JObject? Part(string type,JToken? key) => parts.FirstOrDefault(p=>AcqString(p["type"])==type && AcqId(p["id"])==AcqId(key))?["obj"] as JObject;
        string Name(string type,JToken? key) => AcqString(Part(type,key)?["n"]);
        string Npc(JToken key) {
            var p=Part("npc",key); string n=AcqString(p?["n"]); if(n.Length==0)return "NPC #"+AcqId(key);
            if(p?["a"] is JValue area && area.Type==JTokenType.Integer) n+=" [area #"+area+"]";
            if(p?["c"] is JArray c && c.Count>=2 && c[0] is JValue && c[1] is JValue) n+=$" (X: {c[0]}, Y: {c[1]})";
            return n;
        }
        var groups=new List<AcquisitionSource>();
        NavigationTarget[] NpcTargets(IEnumerable<JToken> keys) => keys
            .Where(k=>uint.TryParse(AcqId(k),out uint npcId) && npcId>=1000000 && npcId<2000000)
            .Select(k=>new NavigationTarget(false,uint.Parse(AcqId(k)),Name("npc",k))).Distinct().ToArray();
        var vendorKeys=AcqArray(item["vendors"]).Where(v=>v is JValue).ToArray();
        var vendors=vendorKeys.Select(Npc).Distinct().ToArray();
        long? gil=vendors.Length>0 && Number(item["price"])>0 ? Number(item["price"]) : null;
        foreach(var key in vendorKeys.Take(8)) {
            groups.Add(new(new[]{"NPC vendor: "+Npc(key)+(gil.HasValue?$" — {gil.Value:N0} gil each (listed base price)":"")},NpcTargets(new[]{key})));
        }
        foreach(var key in AcqArray(item["instances"])) {
            var p=Part("instance",key); string n=AcqString(p?["n"]); if(n.Length==0)continue;
            var targets=uint.TryParse(AcqId(key),out uint dutyId)?new[]{new NavigationTarget(true,dutyId,n)}:Array.Empty<NavigationTarget>();
            string kind=AcqString(p?["t"]); string level=Number(p?["min_lvl"])>0?" • Level "+Number(p?["min_lvl"]):"";
            groups.Add(new(new[]{(kind.Length>0?kind:"Duty reward")+": "+n+level},targets));
        }
        foreach(var key in AcqArray(item["drops"])) { string n=Name("mob",key); if(n.Length>0)groups.Add(new(new[]{"Monster drop: "+n},Array.Empty<NavigationTarget>())); }
        foreach(var key in AcqArray(item["quests"])) { string n=Name("quest",key); if(n.Length>0)groups.Add(new(new[]{"Related quest: "+n+" (check reward eligibility)"},uint.TryParse(AcqId(key),out uint questId)?new[]{new NavigationTarget(false,questId,n,true)}:Array.Empty<NavigationTarget>())); }
        var craftLines=new List<string>();
        foreach(var recipe in AcqArray(item["craft"]).OfType<JObject>()) {
            var mats=AcqArray(recipe["ingredients"]).OfType<JObject>().Select(m=> {string n=Name("item",m["id"]);return Number(m["amount"])+" x "+(n.Length>0?n:"Item #"+AcqId(m["id"]));});
            craftLines.Add("Crafted item"+(Number(recipe["lvl"])>0?" • Level "+Number(recipe["lvl"]):"")+": "+string.Join(", ",mats));
        }
        if(craftLines.Count>0)groups.Add(new(craftLines.Distinct().ToArray(),Array.Empty<NavigationTarget>(),true));
        foreach(var shop in AcqArray(item["tradeShops"]).OfType<JObject>()) {
            var keys=AcqArray(shop["npcs"]).Where(v=>v is JValue).ToArray();
            var name=AcqString(shop["shop"]); var npcs=string.Join("; ",keys.Select(Npc));
            var lines=new List<string>{"Exchange shop: "+(name.Length>0?name:"Special currency")+(npcs.Length>0?" — "+npcs:"")};
            foreach(var listing in AcqArray(shop["listings"]).OfType<JObject>()) {
                var rewards=AcqArray(listing["item"]).OfType<JObject>().ToArray();
                if(!rewards.Any(r=>AcqId(r["id"])==id.ToString()))continue;
                var costs=AcqArray(listing["currency"]).OfType<JObject>().Select(c=> {string n=Name("item",c["id"]);return Number(c["amount"])+" x "+(n.Length>0?n:"Currency #"+AcqId(c["id"]));});
                if(costs.Any())lines.Add("Exchange cost: "+string.Join(", ",costs));
            }
            groups.Add(new(lines.Distinct().ToArray(),NpcTargets(keys)));
        }
        // Garland can repeat the same duty or acquisition record (e.g. multiple loot entries).
        // Merge identical display groups before the limit, retaining distinct destinations.
        var uniqueGroups = groups
            .Select(g => g with { Lines = g.Lines.Select(line => line.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() })
            .GroupBy(g => string.Join("\n", g.Lines), StringComparer.OrdinalIgnoreCase)
            .Select(g => new AcquisitionSource(g.First().Lines,
                g.SelectMany(source => source.Targets)
                    .GroupBy(t => t.Quest ? "quest:" + t.Id : t.Duty ? "duty:" + t.Name.Trim() : "npc:" + t.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(targets => targets.First()).ToArray(),
                g.Any(source => source.Craft)))
            .Take(30).ToArray();
        return (id,new(uniqueGroups,gil,vendors.FirstOrDefault()??"NPC vendor"));
    }
    private void PumpAcquisition(IEnumerable<uint> ids) {
        PumpCollectSources();
        if(acquisitionTask is {IsCompleted:true} done) {
            acquisitionTask=null;
            try {var r=done.GetAwaiter().GetResult(); acquisitionCache[r.Id]=r.Info;} catch {acquisitionRetry[acquisitionActive]=Environment.TickCount64+120000;}
            acquisitionNext=Environment.TickCount64+1000;
        }
        if(acquisitionTask!=null || Environment.TickCount64<acquisitionNext)return;
        uint id=ids.FirstOrDefault(x=>x>0 && !acquisitionCache.ContainsKey(x) && acquisitionRetry.GetValueOrDefault(x)<=Environment.TickCount64);
        if(id==0)return;
        acquisitionActive=id; acquisitionTask=FetchAcquisition(id,marketCancel.Token);
    }
    private void DrawAcquisition(uint id,int quantity=1) {
        bool craftShown=false;
        DrawAvailabilityNote(id);
        var exclusive=ExclusiveFor(id);
        if(exclusive!=null) DrawExclusive(exclusive);
        bool collectFound=DrawCollectSources(id,exclusive);
        if(acquisitionCache.TryGetValue(id,out var a)) {
            if(a.Groups.Length==0 && !IsCraftable(id) && exclusive==null && !collectFound) DrawSourceLine(collectTask!=null?"Checking additional acquisition catalogue...":collectSources==null?"Additional acquisition catalogue unavailable":"Source not listed yet");
            int index=0;
            foreach(var group in a.Groups) {
                ImGui.PushID("source"+index++);
                try {
                    foreach(var line in group.Lines) DrawSourceLine(line);
                    ImGui.Indent();
                    try {
                        if(group.Craft) { DrawCraftingLog(id); craftShown=true; }
                        DrawAcquisitionNavigation(id,group.Targets);
                    } finally { ImGui.Unindent(); }
                } finally { ImGui.PopID(); }
            }
        } else DrawSourceLine(acquisitionRetry.GetValueOrDefault(id)>Environment.TickCount64?"Source temporarily unavailable":"Finding acquisition source...");
        if(!craftShown && IsCraftable(id)) {
            DrawSourceLine("Crafted item • Recipe available",SourceKind.Craft);
            ImGui.Indent();
            try { DrawCraftingLog(id); } finally { ImGui.Unindent(); }
        }
        if(CanMarketSearch(id)) {
            DrawSourceLine("Market Board",SourceKind.Market);
            ImGui.Indent();
            try { DrawWorldPrices(id,quantity); DrawMarketSearch(id); } finally { ImGui.Unindent(); }
        }
        if(navigationErrorItem==id && navigationError.Length>0) ImGui.TextWrapped(navigationError);
    }
    // Use only observed listings already fetched by the cart. Never query every gallery item.
    private void DrawStorefrontPrice(GearDetail p) {
        MarketQuote? best=null;
        if(!p.Untradable) {
            foreach(var r in marketCache.Values.OrderByDescending(r=>r.Fetched)) {
                if(!materiaWorlds.Any(w=>WorldItem(r,p.Id,w)!=null)) continue;
                best=Quote(r.Home.GetValueOrDefault(p.Id),"Sephirot",1,false);
                if(marketMateria) {
                    foreach(var world in materiaWorlds) {
                        var q=WorldQuote(r,p.Id,world,1);
                        if(q!=null && (best==null || q.Cost<best.Cost))best=q;
                    }
                }
                break;
            }
        }
        if(acquisitionCache.TryGetValue(p.Id,out var a) && a.Gil is long gil && (best==null || gil<=best.Cost)) {
            AcquisitionIcon(SourceKind.Vendor);
            ImGui.TextColored(Tone(boutiqueTheme?0x526E44u:0xA2D088u),$"{gil:N0} gil | NPC base price");
        } else if(best!=null) {
            AcquisitionIcon(SourceKind.Market);
            ImGui.TextColored(Tone(boutiqueTheme?0x246D98u:0x75CFFFu),$"{best.Cost:N0} gil | {best.World}");
            if(best.Bought>1) ImGui.TextWrapped($"Listing stack: {best.Bought}");
        } else ImGui.TextWrapped(p.Untradable?"Untradeable":"Add to bag to check market price");
    }
}
