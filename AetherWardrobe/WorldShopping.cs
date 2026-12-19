using Dalamud.Bindings.ImGui;
using Newtonsoft.Json.Linq;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private static JToken? WorldItem(MarketResult result,uint id,string world) =>
        world=="Sephirot" ? result.Home.GetValueOrDefault(id) :
        result.Worlds.TryGetValue(world,out var items) ? items.GetValueOrDefault(id) : null;
    private static MarketQuote? WorldQuote(MarketResult result,uint id,string world,int quantity) =>
        Quote(WorldItem(result,id,world),world,quantity,false);

    private static string UploadAge(JToken? item) {
        long ms=Number(item?["lastUploadTime"]);
        if(ms<=0 || ms>253402300799999L) return "upload age unknown";
        var age=DateTimeOffset.UtcNow-DateTimeOffset.FromUnixTimeMilliseconds(ms);
        return $"uploaded {Math.Max(0,age.TotalHours):0.0}h ago";
    }
    private void DrawWorldPrices(uint id,int quantity) {
        var observations=materiaWorlds.Select(world=> {
            var result=marketCache.Values.Where(r=>WorldItem(r,id,world)!=null).OrderByDescending(r=>r.Fetched).FirstOrDefault();
            var item=result==null?null:WorldItem(result,id,world);
            return (World:world,Item:item,Quote:Quote(item,world,quantity,false));
        }).ToArray();
        var best=observations.Select(o=>o.Quote).OfType<MarketQuote>().OrderBy(q=>q.Cost).FirstOrDefault();
        var home=observations.First(o=>o.World=="Sephirot").Quote;
        ImGui.TextWrapped($"Materia comparison | {quantity} needed");
        if(observations.All(o=>o.Item==null)) { ImGui.TextWrapped("Add to bag to retrieve world prices."); return; }
        foreach(var o in observations) {
            var rows=(o.Item?["listings"] as JArray)?.OfType<JObject>().Where(r=>r["onMannequin"]?.Value<bool>()!=true && Number(r["pricePerUnit"])>0 && Number(r["quantity"])>0).ToArray();
            string count=rows==null?"":$" | {rows.Length} observed stacks, {rows.Sum(r=>Number(r["quantity"])):N0} units";
            string label=$"{o.World}{(o.World=="Sephirot"?" (home)":"")}: "+(o.Quote==null?(o.Item==null?"No data":"Insufficient observed stock"):$"{o.Quote.Cost:N0} gil (buy {o.Quote.Bought})")+count;
            if(o.Quote!=null && best!=null && o.Quote.Cost==best.Cost) {
                ImGui.TextColored(Tone(boutiqueTheme?0x526E44u:0xA2D088u),o.World+" - lowest observed cost");
                ImGui.TextWrapped(label.Substring(label.IndexOf(": ")+2));
            } else ImGui.TextWrapped(label);
            if(o.Item!=null) ImGui.TextWrapped(UploadAge(o.Item));
        }
        if(home!=null && best!=null && home.Cost>best.Cost) ImGui.TextWrapped($"Potential saving vs Sephirot: {home.Cost-best.Cost:N0} gil ({100.0*(home.Cost-best.Cost)/home.Cost:0.0}%)");
        ImGui.TextWrapped("Observed stacks only; availability and taxes not guaranteed.");
    }
    private void DrawWorldShoppingPlan(MarketResult result,(MarketLine Line,MarketQuote? Q)[] selected,List<string> copy) {
        var priced=selected.Where(x=>x.Q!=null).ToArray();
        if(priced.Length==0) return;
        var groups=priced.GroupBy(x=>x.Q!.World).OrderBy(g=>g.Key).ToArray();
        var plan=new List<string>{"Purchases by source (observed prices)"};
        foreach(var group in groups) {
            plan.Add($"{group.Key}: {group.Sum(x=>x.Q!.Cost):N0} gil");
            foreach(var x in group) plan.Add($"  {x.Line.Need.Name} x {x.Q!.Bought} | {x.Q.Cost:N0} gil");
        }
        if(marketMateria) {
            // Compare exactly the same priced item types, including NPC alternatives. Unknowns are excluded from every plan.
            var oneWorld=new List<(string World,long Cost)>();
            foreach(var world in materiaWorlds) {
                long sum=0; bool complete=true;
                foreach(var x in priced) {
                    var n=x.Line.Need;
                    var q=n.Untradable?null:WorldQuote(result,n.Id,world,n.Count);
                    long? cost=q?.Cost;
                    if(acquisitionCache.TryGetValue(n.Id,out var a) && a.Gil is long gil) {
                        long vendor=gil*n.Count;
                        if(cost==null || vendor<cost) cost=vendor;
                    }
                    if(cost==null) { complete=false; break; }
                    sum+=cost.Value;
                }
                if(complete) oneWorld.Add((world,sum));
            }
            long multi=priced.Sum(x=>x.Q!.Cost);
            if(oneWorld.Count>0) {
                var single=oneWorld.OrderBy(x=>x.Cost).First();
                plan.Add($"Best single market world (+ NPCs): {single.World} | {single.Cost:N0} gil");
                plan.Add($"Extra savings by mixing worlds: {Math.Max(0,single.Cost-multi):N0} gil");
            } else plan.Add("No single world has enough observed stock for all priced items.");
            plan.Add("Comparison covers priced items only; travel time and taxes excluded.");
        }
        copy.AddRange(plan);
        if(ImGui.TreeNode("Shopping plan by world")) {
            foreach(var line in plan) ImGui.TextWrapped(line);
            ImGui.TreePop();
        }
    }
}
