using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private int boutiquePage;
    private int PushBoutiqueSpacing()
    {
        if (!boutiqueTheme) return 0;
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 7f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 9f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 9f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding,new Vector2(9,6));
        return 4;
    }
    private bool BoutiqueButton(string label, bool active, Vector2 size = default)
    {
        if (!boutiqueTheme) return ImGui.Button(label,size);
        ImGui.PushStyleColor(ImGuiCol.Button,Tone(active?0x277AAEu:0xF4E5CDu));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,Tone(active?0x358CC3u:0xE4D2B5u));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,Tone(active?0x1F6495u:0xDCC19Bu));
        ImGui.PushStyleColor(ImGuiCol.Text,Tone(active?0xFFFFFFu:0x50382Au));
        try {
            // Draw a glossy backing before the real interactive button.
            bool cart=label.EndsWith("##cart",StringComparison.Ordinal);
            if(cart && size.Y<=0) size.Y=ImGui.GetTextLineHeight()+ImGui.GetStyle().FramePadding.Y*2;
            if((size.X>120 && size.Y>=30) || (cart && size.X>=35 && size.Y>=16)) {
                var pos=ImGui.GetCursorScreenPos(); var end=pos+size; var d=ImGui.GetWindowDrawList();
                d.AddRectFilled(pos,end,Ink(active?0x17669Cu:0xEEDDC4u),8f);
                d.AddRectFilled(pos+new Vector2(3),new Vector2(end.X-3,pos.Y+size.Y*.48f),Ink(active?0x59AFDFu:0xFFFCF6u),5f);
                ImGui.PushStyleColor(ImGuiCol.Button,Tone(0xFFFFFF,0));
                ImGui.PushStyleColor(ImGuiCol.ButtonHovered,Tone(0xFFFFFF,.14f));
                ImGui.PushStyleColor(ImGuiCol.ButtonActive,Tone(0xFFFFFF,.24f));
                try { bool hit=ImGui.Button(label,size); FrameLast(active); if(!cart) { Crystal(pos+new Vector2(12,size.Y/2),8); Crystal(end-new Vector2(12,size.Y/2),8); } return hit; }
                finally { ImGui.PopStyleColor(3); }
            }
            bool clicked=ImGui.Button(label,size);
            FrameLast(active);
            var a=ImGui.GetItemRectMin(); var b=ImGui.GetItemRectMax();
            if(size.X>120 && b.Y-a.Y>25) { Crystal(new Vector2(a.X+10,(a.Y+b.Y)/2),7); Crystal(new Vector2(b.X-10,(a.Y+b.Y)/2),7); }
            return clicked;
        }
        finally { ImGui.PopStyleColor(4); }
    }
    private void DrawBoutiqueNavigation()
    {
        string[] labels = ["The Boutique", "Colour Studio", "Shop the Look", "Preferences"];
        if (ImGui.BeginTable("##boutique-nav",4)) {
            try { for (int i=0;i<labels.Length;i++) {
                ImGui.TableNextColumn();
                if (BoutiqueButton(labels[i],boutiquePage==i,new Vector2(Math.Max(1,ImGui.GetContentRegionAvail().X),44))) boutiquePage=i;
            }} finally { ImGui.EndTable(); }
        }
        BoutiqueDivider();
    }
    private void DrawBoutiqueCardPhoto(Entry e)
    {
        bool selected = lastPreview==e.Url;
        if (selected && boutiqueTheme) {
            ImGui.PushStyleColor(ImGuiCol.Border,Tone(0x369DD5));
        }
        try { Thumbnail(e); }
        finally { if(selected && boutiqueTheme) ImGui.PopStyleColor(); }
    }
    private void Panel(string id, string title, float width, float height, Action body)
    {
        bool shown=ImGui.BeginChild(id,new Vector2(width,height),true);
        try {
            if (!shown) return;
            BoutiqueHeading(title);
            body();
        } finally { ImGui.EndChild(); FrameLast(ornate:true); }
    }
    private void DrawBoutiqueLayout()
    {
        float w=ImGui.GetContentRegionAvail().X;
        if(w<1150) { DrawGallery(); return; }
        float h=Math.Max(330,ImGui.GetContentRegionAvail().Y-6);
        float gap=ImGui.GetStyle().ItemSpacing.X;
        float usable=w-gap*3-4;
        Panel("##boutique-gallery","The Boutique",usable*.30f,h,DrawGallery);
        ImGui.SameLine();
        Panel("##boutique-preview","The Fitting Room",usable*.24f,h,DrawSelectedPhoto);
        ImGui.SameLine();
        Panel("##boutique-gear","Shop the Look",usable*.29f,h,()=>DrawGearDetails(false));
        ImGui.SameLine();
        Panel("##boutique-bag","Your Shopping Bag",usable*.17f,h,()=>{
            if(boutiqueTheme) DrawLuxuryArt("boutique-mascot",ImGui.GetContentRegionAvail().X,132);
            string[] remarks=["Good fashion pairs perfectly with an Espresso con Panna.","Glamour is the true endgame!", "Untradeable? Looks like we are going adventuring!", "Looking fabulous is an adventure in itself.", "Save your gil for coffee. Narrie has already claimed the rest!", "A good glamour deserves a grand entrance.", "Excellent choice! Almost as fabulous as me. Almost.", "Your wardrobe called. It wants another adventure."];
            DrawMascotRemark(remarks[(int)((Environment.TickCount64/15000)%remarks.Length)]);
            BoutiqueDivider();
            DrawMarketPrices(true);
        });
    }
    private void DrawSelectedPhoto()
    {
        var entry=entries.FirstOrDefault(e=>e.Url==lastPreview);
        if(entry==null) { ImGui.TextWrapped("Choose an outfit from the boutique to see its photograph here."); return; }
        try {
            var file=PhotoFile(entry);
            if(file!=null && textures.GetFromFile(file).TryGetWrap(out var tex,out _) && tex!=null) {
                float w=Math.Max(1,ImGui.GetContentRegionAvail().X);
                float h=Math.Max(100,ImGui.GetContentRegionAvail().Y-130);
                float scale=Math.Min(w/Math.Max(1,tex.Width),h/Math.Max(1,tex.Height));
                ImGui.SetCursorPosX(ImGui.GetCursorPosX()+Math.Max(0,(w-tex.Width*scale)/2));
                ImGui.Image(tex.Handle,new Vector2(tex.Width*scale,tex.Height*scale));
                FrameLast(true,ornate:true);
            } else ImGui.TextWrapped("No imported photograph available.");
        } catch { ImGui.TextWrapped("Photograph unavailable."); }
        if(boutiqueTheme) { ImGui.SetWindowFontScale(1.25f); try { ImGui.TextWrapped(entry.Title); } finally { ImGui.SetWindowFontScale(1f); } } else ImGui.TextWrapped(entry.Title);
        if(!string.IsNullOrWhiteSpace(entry.Author)) ImGui.TextWrapped("By "+entry.Author);
        ImGui.TextWrapped("Community photograph | Preview on your character in-game.");
        if(BoutiqueButton("Try on again",true)) Preview(entry);
        if(ImGui.Button("Recolour this look")) boutiquePage=1;
    }
}
