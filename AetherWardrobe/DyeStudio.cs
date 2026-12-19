using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using Newtonsoft.Json.Linq;
using System.Numerics;
using System.Text.Json;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private readonly IDataManager data;
    private readonly IObjectTable objects;
    private sealed record Dye(byte Id, string Name, uint Color);
    private sealed record Piece(string Slot, byte ApiSlot, ulong Item, byte A, byte B, int Channels, string Name);
    private sealed record Change(Piece Before, Piece After);
    private static readonly (string Name, byte Id)[] dyeSlots = [("Head",3),("Body",4),("Hands",5),("Legs",7),("Feet",8)];
    private List<Dye>? palette;
    private List<Piece> gear = new();
    private readonly List<List<Change>> undoDyes = new();
    private ulong dyeActor;
    private int dyeIndex, selectedSlot = 1, channel = 1;
    private byte selectedDye;
    private string dyeSearch = "", dyeStatus = "Try on a glamour, then read current outfit.";
    private bool favouritesDyesOnly;
    private HashSet<byte>? favouriteDyes;
    private bool dyeFavouriteReadBlocked;
    private string DyeFavoritesPath => Path.Combine(Path.GetDirectoryName(path)!, "dye-favourites.json");
    private void ClearDyeSession() { ClearGearDetails(); gear.Clear(); undoDyes.Clear(); dyeActor = 0; dyeStatus = "Read current outfit after the preview has appeared."; }
    private void LoadPalette()
    {
        if (palette != null) return;
        var list = new List<Dye> { new(0,"Undyed",0x808080) };
        foreach (var row in data.GetExcelSheet<Stain>()) {
            string name = row.Name.ToString();
            if (row.RowId is > 0 and < 255 && !string.IsNullOrWhiteSpace(name) && row.Color != 0)
                list.Add(new((byte)row.RowId,name,row.Color));
        }
        palette = list.OrderBy(x=>x.Id).ToList();
        try { favouriteDyes = File.Exists(DyeFavoritesPath) ? SafeStorage.Read<HashSet<byte>>(DyeFavoritesPath) : new(); }
        catch { favouriteDyes = new(); dyeFavouriteReadBlocked = true; }
    }
    private (int Index, ulong Actor) LocalActor()
    {
        if (!client.IsLoggedIn || objects.LocalPlayer is not { } player) throw new InvalidOperationException("Log in first.");
        return (player.ObjectIndex, player.GameObjectId);
    }
    private JObject ReadState(int index)
    {
        var (ec,state) = pi.GetIpcSubscriber<int,uint,(int,JObject?)>("Glamourer.GetState").InvokeFunc(index,0u);
        if (ec != 0 || state == null) throw new InvalidOperationException("Glamourer GetState error " + ec);
        return state;
    }
    private static (byte,byte) ReadStains(JObject obj)
    {
        if (obj["Stains"] is JArray arr && arr.Count <= 2 && arr.All(x=>x.Type == JTokenType.Integer))
            return (arr.Count>0 ? arr[0]!.Value<byte>() : (byte)0, arr.Count>1 ? arr[1]!.Value<byte>() : (byte)0);
        if (obj["Stain"]?.Type == JTokenType.Integer || obj["Stain1"]?.Type == JTokenType.Integer || obj["Stain2"]?.Type == JTokenType.Integer)
            return ((obj["Stain1"] ?? obj["Stain"])?.Value<byte>() ?? 0, obj["Stain2"]?.Value<byte>() ?? 0);
        throw new InvalidDataException("Unrecognized dye data: " + string.Join(", ",obj.Properties().Select(p=>p.Name)));
    }
    private List<Piece> ReadGear(int index)
    {
        var state = ReadState(index);
        if (state["Equipment"] is not JObject equipment) throw new InvalidDataException("No equipment object in Glamourer state.");
        var result = new List<Piece>();
        var items = data.GetExcelSheet<Item>();
        foreach(var slot in dyeSlots) {
            if (equipment[slot.Name] is not JObject o || o["ItemId"]?.Type != JTokenType.Integer) continue;
            ulong id = o["ItemId"]!.Value<ulong>();
            if (id == 0 || id > uint.MaxValue || items.GetRowOrDefault((uint)id) is not { } item || item.DyeCount == 0) continue;
            var (a,b) = ReadStains(o);
            result.Add(new(slot.Name,slot.Id,id,a,b,Math.Min(2,(int)item.DyeCount),item.Name.ToString()));
        }
        return result;
    }
    private void ReadOutfit()
    {
        try { var actor = LocalActor(); var current = ReadGear(actor.Index); ClearDyeSession(); dyeActor=actor.Actor; dyeIndex=actor.Index; gear=current; dyeStatus=$"Read {gear.Count} dyeable clothing slots."; }
        catch(Exception ex) { ClearDyeSession(); dyeStatus="Read failed: " + ex.Message; }
    }
    private List<Piece> CheckOutfit()
    {
        var actor=LocalActor();
        if (dyeActor == 0 || actor.Actor != dyeActor || actor.Index != dyeIndex) throw new InvalidOperationException("Read current outfit again.");
        var current=ReadGear(actor.Index);
        if (!current.SequenceEqual(gear)) throw new InvalidOperationException("Appearance changed outside Dye Studio. Read current outfit again.");
        return current;
    }
    private void WritePiece(Piece p)
    {
        // Use a list: byte arrays serialize as Base64 in Json.NET IPC conversion.
        var ec=pi.GetIpcSubscriber<int,byte,ulong,IReadOnlyList<byte>,uint,ulong,int>("Glamourer.SetItem.V3").InvokeFunc(dyeIndex,p.ApiSlot,p.Item,new List<byte> { p.A, p.B },0u,1ul);
        if(ec!=0) throw new InvalidOperationException($"{p.Slot}: Glamourer error {ec}");
    }
    private void ApplyDye(bool all)
    {
        var batch=new List<Change>();
        try {
            var current=CheckOutfit();
            foreach(var p in current.Where(p=>(all || p.Slot==dyeSlots[selectedSlot].Name) && p.Channels>=channel)) {
                var changed=channel==1?p with { A=selectedDye }:p with { B=selectedDye };
                if(changed==p) continue;
                WritePiece(changed); batch.Add(new(p,changed)); gear[gear.IndexOf(p)]=changed;
            }
            dyeStatus=$"Changed {batch.Count} slot(s). Undyeable channels skipped.";
        } catch(Exception ex) { dyeStatus="Dye preview stopped: " + ex.Message; }
        finally { if(batch.Count>0) undoDyes.Add(batch); }
    }
    private void UndoDye(bool all)
    {
        try {
            CheckOutfit();
            do {
                if(undoDyes.Count==0) break;
                var batch=undoDyes[^1];
                while(batch.Count>0) {
                    var c=batch[^1]; WritePiece(c.Before); gear[gear.IndexOf(c.After)]=c.Before; batch.RemoveAt(batch.Count-1);
                }
                undoDyes.RemoveAt(undoDyes.Count-1);
            } while(all && undoDyes.Count>0);
            dyeStatus=all?"Dye session reset.":"Last dye action undone.";
        } catch(Exception ex) { dyeStatus="Undo stopped: " + ex.Message; }
    }
    private void DrawDyeStudio()
    {
        try { LoadPalette(); }
        catch(Exception ex) { ImGui.TextWrapped("Palette unavailable: " + ex.Message); return; }
        ImGui.TextWrapped("Try on a glamour and verify it has loaded. Read the current outfit before editing. Changes are local previews only.");
        if(ImGui.Button("Read current outfit")) ReadOutfit();
        ImGui.TextWrapped(dyeStatus);
        for(int i=0;i<dyeSlots.Length;i++) {
            if(i>0) ImGui.SameLine();
            if(ImGui.RadioButton(dyeSlots[i].Name,selectedSlot==i)) selectedSlot=i;
        }
        var piece=gear.FirstOrDefault(p=>p.Slot==dyeSlots[selectedSlot].Name);
        ImGui.TextWrapped(piece==null?"No dyeable item read for this slot":$"{piece.Name} | {piece.Channels} channel(s) | {DyeName(piece.A)} / {DyeName(piece.B)}");
        if(ImGui.RadioButton("Dye channel 1",channel==1)) channel=1;
        ImGui.SameLine(); if(ImGui.RadioButton("Dye channel 2",channel==2)) channel=2;
        ImGui.InputText("Search dyes",ref dyeSearch,128);
        ImGui.Checkbox("Favourite dyes only",ref favouritesDyesOnly);
        ImGui.TextUnformatted("Selected: " + DyeName(selectedDye));
        if(dyeFavouriteReadBlocked) ImGui.TextWrapped("Saved dye favourites could not be read; saving is blocked. Restore a backup with FFXIV closed.");
        if(ImGui.Button(favouriteDyes!.Contains(selectedDye)?"Remove favourite dye":"Favourite selected dye")) {
            if(!favouriteDyes.Add(selectedDye)) favouriteDyes.Remove(selectedDye);
            try { if(!dyeFavouriteReadBlocked) SafeStorage.Write(DyeFavoritesPath,favouriteDyes); } catch(Exception ex) { dyeStatus="Favourite save failed: " + ex.Message; }
        }
        if(ImGui.BeginChild("##dyepalette",new Vector2(0,180),true)) {
            foreach(var dye in palette!.Where(d=>d.Name.Contains(dyeSearch,StringComparison.OrdinalIgnoreCase)&&(!favouritesDyesOnly||favouriteDyes.Contains(d.Id)))) {
                var c=dye.Color; var color=new Vector4(((c>>16)&255)/255f,((c>>8)&255)/255f,(c&255)/255f,1);
                ImGui.ColorButton("##swatch"+dye.Id,color); ImGui.SameLine();
                if(ImGui.Selectable(dye.Name+"##dye"+dye.Id,selectedDye==dye.Id)) selectedDye=dye.Id;
            }
        }
        ImGui.EndChild();
        if(ImGui.Button("Preview selected slot")) ApplyDye(false);
        ImGui.SameLine(); if(ImGui.Button("Preview whole outfit")) ApplyDye(true);
        if(ImGui.Button("Undo dye")) UndoDye(false);
        ImGui.SameLine(); if(ImGui.Button("Reset session dyes")) UndoDye(true);
        ImGui.TextWrapped("Dye changes are temporary previews. Undo history is session-only.");
    }
    private void DrawDyeSwatch(byte id, string scope, string label)
    {
        var dye=palette?.FirstOrDefault(d=>d.Id==id);
        if(dye!=null && id!=0) {
            ImGui.ColorButton("##dye-swatch-"+scope, Tone(dye.Color));
            if(boutiqueTheme) FrameLast();
            ImGui.SameLine();
        }
        ImGui.TextWrapped(label);
    }
    private string DyeName(byte id) => palette?.FirstOrDefault(d=>d.Id==id)?.Name ?? $"Stain {id}";
}
