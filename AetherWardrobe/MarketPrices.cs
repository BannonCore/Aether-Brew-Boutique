using Dalamud.Bindings.ImGui;
using Newtonsoft.Json.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Numerics;
using Dalamud.Interface.Textures;
using Lumina.Excel.Sheets;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private sealed record MarketNeed(uint Id,string Name,int Count,bool Untradable);
    private sealed record DyeNeed(byte Id,string Name,int Count);
    private sealed record MarketListing(long Unit,int Quantity,string World,long Reviewed);
    private sealed record MarketQuote(long Cost,int Bought,string World,long Reviewed,long Uploaded);
    private sealed record MarketLine(MarketNeed Need,MarketQuote? Home,MarketQuote? Best);
    private sealed record MarketResult(string Key,DateTimeOffset Fetched,Dictionary<uint,JToken> Home,Dictionary<string,Dictionary<uint,JToken>> Worlds,Dictionary<int,uint> DyeMap,List<string> Notes);
    private readonly HttpClient marketHttp = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly CancellationTokenSource marketCancel = new();
    private Task<MarketResult>? marketTask;
    private readonly Dictionary<string,MarketResult> marketCache = new();
    private long nextMarketRequest;
    private string marketStatus = "Press refresh to retrieve crowdsourced listings.";
    private bool marketMateria = true;
    private string? observedBagKey;
    private bool bagPricePending;
    private long bagPriceDue;
    private const string PricingNotes = "Estimates buy whole observed stacks, cheapest unit first, on one world per item. Not guaranteed optimal or available; limited to 100 returned listings per item per world. Taxes and missing gear/dye data excluded; known dye stock deducted, gear ownership does not remove manual selections; known NPC base prices compared where available; vendor unlocks and discounts not checked. Dye counts exclude undyed and unreadable channels. Universalis and Garland Tools requests send item IDs and dye categories, not character identity.";
    private void DrawBagIcon(uint id) {
        try {
            if(data.GetExcelSheet<Item>().GetRowOrDefault(id) is {} item && item.Icon != 0 && textures.GetFromGameIcon(new GameIconLookup(item.Icon)).TryGetWrap(out var tex,out _) && tex != null) {
                ImGui.Image(tex.Handle,new Vector2(36,36)); DrawItemIconActions(id,item.Name.ToString()); ImGui.SameLine();
            }
        } catch { }
    }

    private static readonly string[] materiaWorlds = ["Bismarck","Ravana","Sephirot","Sophia","Zurvan"];
    private void DisposeMarket() { marketCancel.Cancel(); marketHttp.Dispose(); marketCancel.Dispose(); }
    private async Task<JToken> MarketJson(string url,CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get,url);
        req.Headers.UserAgent.ParseAdd("AetherWardrobe/0.9.7.2");
        using var response = await marketHttp.SendAsync(req,ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return JToken.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }
    private static long Number(JToken? t) => t?.Type == JTokenType.Integer ? t.Value<long>() : 0;
    private static MarketQuote? Quote(JToken? item,string world,int needed,bool dc)
    {
        if (item is not JObject obj || obj["listings"] is not JArray rows) return null;
        var listings = rows.OfType<JObject>().Where(r=>r["onMannequin"]?.Value<bool>() != true)
            .Select(r=>new MarketListing(Number(r["pricePerUnit"]),(int)Math.Clamp(Number(r["quantity"]),0,99999),dc ? r["worldName"]?.Value<string>() ?? "" : world,Number(r["lastReviewTime"])))
            .Where(r=>r.Unit>0 && r.Unit<=int.MaxValue && r.Quantity>0 && r.World==world).OrderBy(r=>r.Unit).ToArray();
        long cost=0, oldest=long.MaxValue; int bought=0;
        foreach(var l in listings) {
            cost+=l.Unit*l.Quantity; bought+=l.Quantity; oldest=Math.Min(oldest,l.Reviewed);
            if(bought>=needed) break;
        }
        if(bought<needed) return null;
        long upload=dc ? Number(obj["worldUploadTimes"]?[world]) : Number(obj["lastUploadTime"]);
        return new(cost,bought,world,oldest==long.MaxValue?0:oldest,upload);
    }
    private static JToken? ItemResponse(JToken response,uint id) => response["items"] is JObject map ? map[id.ToString()] : Number(response["itemID"])==id ? response : null;
    private async Task<Dictionary<uint,JToken>> FetchMarketScope(string scope,uint[] ids,CancellationToken ct)
    {
        var result=new Dictionary<uint,JToken>();
        foreach(var batch in ids.Chunk(20)) {
            var json=await MarketJson("https://universalis.app/api/v2/"+scope+"/"+string.Join(",",batch)+"?listings=100&entries=0",ct).ConfigureAwait(false);
            foreach(var id in batch) if(ItemResponse(json,id) is {} value) result[id]=value;
        }
        return result;
    }
    private async Task<MarketResult> FetchMarket(string key,MarketNeed[] gearNeeds,DyeNeed[] dyeNeeds,CancellationToken ct)
    {
        var notes=new List<string>(); var needs=gearNeeds.ToList(); var map=new Dictionary<int,uint>();
        if(dyeNeeds.Length>0) {
            try {
                var root=await MarketJson("https://data.xivdyetools.app/v1/dyes/consolidation-groups",ct).ConfigureAwait(false);
                var d=root["data"] ?? throw new InvalidDataException("Missing dye data");
                if(d["consolidationActive"]?.Value<bool>()!=true) throw new InvalidDataException("Dye consolidation not confirmed");
                foreach(var g in d["groups"]?.OfType<JObject>() ?? Enumerable.Empty<JObject>()) {
                    long id=Number(g["consolidatedItemID"]); if(id<=0 || id>uint.MaxValue) continue;
                    foreach(var dye in g["dyes"]?.OfType<JObject>() ?? Enumerable.Empty<JObject>()) map[(int)Number(dye["stainID"])]=(uint)id;
                }
                foreach(var dye in d["unconsolidated"]?["dyes"]?.OfType<JObject>() ?? Enumerable.Empty<JObject>()) {
                    long id=Number(dye["itemID"]); if(id>0 && id<=uint.MaxValue) map[(int)Number(dye["stainID"])]=(uint)id;
                }
                foreach(var dye in dyeNeeds) {
                    if(!map.TryGetValue(dye.Id,out var id)) continue;
                    string name=id switch {52254=>"Standard Spectrum Dye",52255=>"Wide Spectrum #1 Dye",52256=>"Wide Spectrum #2 Dye",_=>dye.Name+" dye"};
                    needs.Add(new(id,name,dye.Count,false));
                }
            } catch(Exception ex) when (!ct.IsCancellationRequested) { notes.Add("Dye mapping unavailable: "+ex.Message+". Dye costs excluded."); }
        }
        needs=needs.GroupBy(n=>n.Id).Select(g=>new MarketNeed(g.Key,g.First().Name,g.Sum(n=>n.Count),g.Any(n=>n.Untradable))).ToList();
        var ids=needs.Where(n=>!n.Untradable).Select(n=>n.Id).ToArray();
        var home=new Dictionary<uint,JToken>(); var worlds=new Dictionary<string,Dictionary<uint,JToken>>();
        try { home=await FetchMarketScope("Sephirot",ids,ct).ConfigureAwait(false); } catch(Exception ex) when(!ct.IsCancellationRequested) { notes.Add("Sephirot request failed: "+ex.Message); }
        foreach(var world in materiaWorlds.Where(w=>w!="Sephirot")) {
            try { worlds[world]=await FetchMarketScope(world,ids,ct).ConfigureAwait(false); }
            catch(Exception ex) when(!ct.IsCancellationRequested) { notes.Add(world+" request failed: "+ex.Message); }
        }
        return new(key,DateTimeOffset.UtcNow,home,worlds,map,notes);
    }
    private List<MarketLine> SelectedMarketLines(MarketResult result, MarketNeed[] gearNeeds, DyeNeed[] dyeNeeds, List<string> notes)
    {
        var needs=gearNeeds.ToList();
        foreach(var dye in dyeNeeds) {
            if(!result.DyeMap.TryGetValue(dye.Id,out var id)) { notes.Add($"Unmapped dye: {dye.Count} x {dye.Name}"); continue; }
            string name=id switch {52254=>"Standard Spectrum Dye",52255=>"Wide Spectrum #1 Dye",52256=>"Wide Spectrum #2 Dye",_=>dye.Name+" dye"};
            needs.Add(new(id,name,dye.Count,false));
        }
        needs=needs.GroupBy(n=>n.Id).Select(g=>new MarketNeed(g.Key,g.First().Name,g.Sum(n=>n.Count),g.Any(n=>n.Untradable))).ToList();
        // Deduct stock once per mapped dye item, after grouping shared spectrum colours.
        var dyeIds=dyeNeeds.Where(d=>result.DyeMap.ContainsKey(d.Id)).Select(d=>result.DyeMap[d.Id]).ToHashSet();
        needs=needs.Select(n=>dyeIds.Contains(n.Id) ? n with { Count=Math.Max(0,n.Count-DyeStock(n.Id)) } : n).Where(n=>n.Count>0).ToList();
        var lines=new List<MarketLine>();
        foreach(var n in needs) {
            MarketQuote? h=null,b=null;
            if(!n.Untradable) {
                h=Quote(result.Home.GetValueOrDefault(n.Id),"Sephirot",n.Count,false);
                var candidates=materiaWorlds.Select(w=>WorldQuote(result,n.Id,w,n.Count)).OfType<MarketQuote>().ToList();
                b=candidates.OrderBy(q=>q.Cost).ThenBy(q=>q.World=="Sephirot"?0:1).FirstOrDefault();
            }
            lines.Add(new(n,h,b));
        }
        return lines;
    }
    private static string QuoteAge(MarketQuote q)
    {
        if(q.Reviewed<=0 || q.Reviewed>253402300799L) return "listing age unknown";
        var age=DateTimeOffset.UtcNow-DateTimeOffset.FromUnixTimeSeconds(q.Reviewed);
        return $"oldest listing check {Math.Max(0,age.TotalHours):0.0}h ago";
    }
    private void DrawMarketPrices(bool alwaysOpen = false)
    {
        if(marketTask is { IsCompleted:true } finished) {
            marketTask=null;
            try { var result=finished.GetAwaiter().GetResult(); if(marketCache.Count>=16)marketCache.Clear(); marketCache[result.Key]=result; marketStatus="Price request completed."; }
            catch(Exception ex) { marketStatus="Price request failed: "+ex.Message; }
        }
        RefreshOwnership();
        if(!alwaysOpen && !ImGui.CollapsingHeader("Market Board Assistant"))return;
        DrawShopperSummary();
        var selectedNeeds=ShoppingGear().GroupBy(p=>p.Id).Select(g=>new MarketNeed(g.Key,g.First().Name,g.Count(),g.Any(p=>p.Untradable))).OrderBy(n=>n.Id).ToArray();
        var selectedDyes=RequiredDyes().Select(d=>new DyeNeed(d.Id,DyeName(d.Id),d.Count)).OrderBy(d=>d.Id).ToArray();
        string key=string.Join(";",selectedNeeds.Select(n=>$"{n.Id}:{n.Count}:{n.Untradable}"))+"|"+string.Join(";",selectedDyes.Select(d=>$"{d.Id}:{d.Count}"));
        marketCache.TryGetValue(key,out var cached);
        if(observedBagKey != key) {
            observedBagKey=key; bagPricePending=selectedNeeds.Length>0 || selectedDyes.Length>0;
            bagPriceDue=Environment.TickCount64+650;
        }
        if(selectedNeeds.Length==0 && selectedDyes.Length==0) { ImGui.TextWrapped("No purchases needed or selected. Add equipment or dyes in Shop the Look."); BoutiqueTotal("0 gil"); return; }
        ImGui.TextWrapped("Sephirot / Materia");
        ImGui.Checkbox("Compare Materia",ref marketMateria);
        if(BoutiqueButton("Refresh prices",true)) { bagPricePending=true; bagPriceDue=Environment.TickCount64; }
        if(bagPricePending && marketTask==null && Environment.TickCount64>=Math.Max(nextMarketRequest,bagPriceDue)) {
            bagPricePending=false;
            nextMarketRequest=Environment.TickCount64+15000;
            marketStatus="Fetching market listings and dye mapping...";
            marketTask=FetchMarket(key,selectedNeeds,selectedDyes,marketCancel.Token);
        }
        if(bagPricePending) ImGui.TextWrapped("Price update queued...");
        else if(marketTask!=null) ImGui.TextWrapped("Updating prices...");
        else ImGui.TextWrapped(marketStatus);
        // Reuse observations from other bag selections until the exact bag refresh completes.
        bool exactPrices=cached!=null;
        if(cached==null && marketCache.Count>0) {
            var home=new Dictionary<uint,JToken>(); var worlds=new Dictionary<string,Dictionary<uint,JToken>>(); var map=new Dictionary<int,uint>();
            var observations=marketCache.Values.OrderBy(r=>r.Fetched).ToArray();
            foreach(var r in observations) {
                foreach(var x in r.Home) home[x.Key]=x.Value;
                foreach(var world in r.Worlds) {
                    if(!worlds.TryGetValue(world.Key,out var items)) worlds[world.Key]=items=new();
                    foreach(var x in world.Value) items[x.Key]=x.Value;
                }
                foreach(var x in r.DyeMap) map[x.Key]=x.Value;
            }
            cached=new MarketResult(key,observations[0].Fetched,home,worlds,map,new());
        }
        bool havePrices=cached!=null;
        cached ??= new MarketResult(key,DateTimeOffset.UtcNow,new(),new(),new(),new());
        var age=DateTimeOffset.UtcNow-cached.Fetched;
        if(exactPrices) ImGui.TextWrapped($"Fetched {age.TotalMinutes:0.0} minutes ago"+(age.TotalMinutes>=5?" (refresh recommended)":""));
        if(havePrices && !exactPrices) ImGui.TextWrapped("Showing cached observations while the bag updates.");
        var selectionNotes=new List<string>(cached.Notes.Where(n=>selectedDyes.Length>0 || !n.StartsWith("Dye mapping unavailable:")));
        var lines=SelectedMarketLines(cached,selectedNeeds,selectedDyes,selectionNotes);
        var dyeGroups=selectedDyes.Where(d=>cached.DyeMap.ContainsKey(d.Id)).GroupBy(d=>cached.DyeMap[d.Id]).ToArray();
        PumpAcquisition(lines.Select(l=>l.Need.Id));
        var selected=lines.Select(l=>{
            var q=marketMateria?l.Best:l.Home;
            if(acquisitionCache.TryGetValue(l.Need.Id,out var a) && a.Gil is long price && (q==null || price*l.Need.Count<q.Cost))
                return (Line:l,Q:(MarketQuote?)new MarketQuote(price*l.Need.Count,l.Need.Count,"NPC: "+a.Vendor,0,0));
            return (Line:l,Q:q);
        }).ToArray();
        long total=selected.Sum(x=>x.Q?.Cost??0); int unknown=selected.Count(x=>x.Q==null);
        BoutiqueHeading("Known subtotal");
        BoutiqueTotal(havePrices || selected.Any(x=>x.Q!=null) ? $"{total:N0} gil" : "Awaiting prices");
        ImGui.TextWrapped($"Known subtotal | {unknown} item types unpriced"+(selectionNotes.Count>0?" | additional exclusions below":""));
        var comparable=lines.Where(l=>l.Home!=null && l.Best!=null).ToArray();
        if(marketMateria && comparable.Length>0) ImGui.TextWrapped($"Savings on comparable items: {comparable.Sum(l=>l.Home!.Cost-l.Best!.Cost):N0} gil ({comparable.Length} item types)");
        var copy=new List<string>{"Aether Brew Boutique market estimate - "+(marketMateria?"Materia":"Sephirot"),exactPrices ? "Fetched: "+cached.Fetched.ToString("u") : "Partial cached or pending prices"};
        DrawExclusiveBag(selectedNeeds.Select(n=>n.Id),copy);
        DrawWorldShoppingPlan(cached,selected,copy);
        DrawShoppingProgress(key,selected,copy,selectedNeeds,dyeGroups.Select(g=>new MarketNeed(g.Key,g.Key switch {52254=>"Standard Spectrum Dye",52255=>"Wide Spectrum #1 Dye",52256=>"Wide Spectrum #2 Dye",_=>g.First().Name+" dye"},g.Sum(d=>d.Count),false)).ToArray());
        if(dyeGroups.Length>0) {
            BoutiqueHeading("Required dyes");
            foreach(var group in dyeGroups) {
                int required=group.Sum(d=>d.Count), stock=DyeStock(group.Key), buy=Math.Max(0,required-stock);
                string name=group.Key switch {52254=>"Standard Spectrum Dye",52255=>"Wide Spectrum #1 Dye",52256=>"Wide Spectrum #2 Dye",_=>group.First().Name+" dye"};
                ImGui.PushID("dye-stock-"+group.Key);
                try {
                    DrawBagIcon(group.Key); ImGui.BeginGroup();
                    ImGui.TextWrapped(name);
                    foreach(var d in group) DrawDyeSwatch(d.Id,"bag-"+d.Id,$"{d.Name} x {d.Count}");
                    string summary=$"Required: {required} | Owned: {stock} | Buy: {buy}";
                    ImGui.TextWrapped(summary); copy.Add(name+": "+summary);
                    foreach(var location in DyeLocations(group.Key)) {
                        string line=$"{location.Name}: {location.Count}"+(location.Saved?$" (saved {location.ScannedAt?.ToLocalTime():g})":" (live)");
                        ImGui.TextWrapped(line); copy.Add(line);
                    }
                    if(buy>0) {
                        if(ImGui.TreeNode("World prices")) { DrawWorldPrices(group.Key,buy); ImGui.TreePop(); }
                        DrawMarketSearch(group.Key);
                    }
                    if(buy==0) ImGui.TextColored(Tone(boutiqueTheme?0x567747u:0x9AC87Au),"Already have enough");
                    if(DyeLocations(group.Key).Any(x=>x.Saved)) ImGui.TextWrapped("Saved quantities may be outdated or double-count moved stock.");
                    ImGui.EndGroup(); BoutiqueDivider();
                } finally { ImGui.PopID(); }
            }
        }
        foreach(var x in selected) {
            var n=x.Line.Need; var q=x.Q;
            string priceLabel=q==null?(n.Untradable?"Acquisition required":(!exactPrices && (bagPricePending || marketTask!=null)?"Price pending":"Price unavailable")):$"{q.Cost:N0} gil";
            string text=$"{n.Count} x {n.Name}: "+(q==null?priceLabel:$"{q.Cost:N0} gil on {q.World} (buy {q.Bought}; {(q.World.StartsWith("NPC:")?"listed base price; eligibility not checked":QuoteAge(q))})");
            copy.Add(text);
            ImGui.PushID("market"+n.Id);
            try {
                DrawBagIcon(n.Id); ImGui.BeginGroup();
                ImGui.TextWrapped($"{n.Count} x {n.Name}");
                ImGui.TextColored(Tone(boutiqueTheme?0x246D98u:0x75CFFFu),priceLabel);
                if(q!=null) DrawSourceLine(q.World+(q.Bought>n.Count?$" | Buy stack of {q.Bought}":""),q.World.StartsWith("NPC:")?SourceKind.Vendor:SourceKind.Market);
                if(acquisitionCache.TryGetValue(n.Id,out var acq)) {
                    foreach(var source in acq.Sources.Take(2)) copy.Add(source);
                    if(q==null && acq.Sources.Length>0) DrawSourceLine(acq.Sources[0]);
                }
                if(ImGui.TreeNode("Details")) {
                    ImGui.TextWrapped(text);
                    DrawAcquisition(n.Id,n.Count);
                    if (BoutiqueButton("Acquisition guide",false)) OpenGearGuide(n.Name);
                    if(!n.Untradable && ImGui.Button("Open Universalis")) { try { Process.Start(new ProcessStartInfo($"https://universalis.app/market/{n.Id}"){UseShellExecute=true}); } catch(Exception ex){marketStatus=ex.Message;} }
                    ImGui.TreePop();
                }
                ImGui.EndGroup(); BoutiqueDivider();
            } finally { ImGui.PopID(); }
        }
        foreach(var d in selectedDyes.Where(d=>!cached.DyeMap.ContainsKey(d.Id))) { ImGui.TextWrapped($"{d.Count} x {d.Name} (dye item not yet mapped)"); }
        foreach(var note in selectionNotes) { ImGui.TextWrapped(note); copy.Add(note); }
        copy.Add($"Shopping bag | Known subtotal: {total:N0} gil; {unknown} item types unpriced. Taxes and missing appearance data excluded; known dye stock deducted.");
        if(BoutiqueButton("Copy shopping list",true))ImGui.SetClipboardText(string.Join(Environment.NewLine,copy));

    }
}
