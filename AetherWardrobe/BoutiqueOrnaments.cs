using System.Numerics;
using Dalamud.Bindings.ImGui;
namespace AetherWardrobe;
public sealed partial class Plugin
{
    private static uint Ink(uint rgb, uint alpha=255) => (alpha<<24) | ((rgb & 255)<<16) | (rgb & 0xFF00) | ((rgb>>16)&255);
    private void Crystal(Vector2 c,float r)
    {
        var d=ImGui.GetWindowDrawList();
        d.AddCircleFilled(c,r*1.65f,Ink(0x78CFFF,18));
        d.AddCircleFilled(c,r*1.45f,Ink(0x78CFFF,34));
        d.AddCircleFilled(c,r*1.12f,Ink(0x78CFFF,40));
        var t=c-new Vector2(0,r); var b=c+new Vector2(0,r);
        var l=c-new Vector2(r*.55f,0); var q=c+new Vector2(r*.55f,0);
        d.AddTriangleFilled(t,l,b,Ink(0xA7E8FF)); d.AddTriangleFilled(t,b,q,Ink(0x369FD8));
        d.AddTriangleFilled(t,c,b,Ink(0xE2F9FF));
        d.AddLine(t,l,Ink(0x247CAD)); d.AddLine(l,b,Ink(0x247CAD)); d.AddLine(b,q,Ink(0x247CAD)); d.AddLine(q,t,Ink(0x247CAD));
    }
    private void FrameLast(bool selected=false, bool ornate=false)
    {
        if(!boutiqueTheme)return;
        var a=ImGui.GetItemRectMin(); var b=ImGui.GetItemRectMax();
        var d=ImGui.GetWindowDrawList();
        d.AddRect(a,b,Ink(selected?0x369EDBu:0xA77D42u),5f);
        if(ornate && b.X-a.X>30 && b.Y-a.Y>30) d.AddRect(a+new Vector2(1),b-new Vector2(1),Ink(0xC6A05C),4f);
        if(b.X-a.X>20 && b.Y-a.Y>20) d.AddRect(a+new Vector2(3),b-new Vector2(3),Ink(selected?0xB9E9FFu:0xE4CDA4u),3f);
        if(ornate && b.X-a.X>55 && b.Y-a.Y>55) {
            foreach(var corner in new[] {(a,1f,1f),(new Vector2(b.X,a.Y),-1f,1f),(new Vector2(a.X,b.Y),1f,-1f),(b,-1f,-1f)}) {
                var (o,sx,sy)=corner;
                Vector2 P(float x,float y)=>o+new Vector2(x*sx,y*sy);
                d.AddLine(P(6,19),P(6,6),Ink(0xA77D42),2f);
                d.AddLine(P(6,6),P(19,6),Ink(0xA77D42),2f);
                d.AddLine(P(9,15),P(15,9),Ink(0xD8B77D),2f);
                d.AddTriangleFilled(P(7,7),P(14,7),P(7,14),Ink(0xC6A05C));
                d.AddCircleFilled(P(19,6),2f,Ink(0xD8B77D));
                d.AddCircleFilled(P(6,19),2f,Ink(0xD8B77D));
            }
        }
    }
    private void BoutiqueDivider()
    {
        if(!boutiqueTheme) { ImGui.Separator(); return; }
        var a=ImGui.GetCursorScreenPos(); float w=Math.Max(1,ImGui.GetContentRegionAvail().X);
        var d=ImGui.GetWindowDrawList(); var c=a+new Vector2(w/2,5);
        if(w>32) {
            d.AddLine(a+new Vector2(2,5),c-new Vector2(9,0),Ink(0xD4B783));
            d.AddLine(c+new Vector2(9,0),a+new Vector2(w-2,5),Ink(0xD4B783));
            Crystal(c,5);
        }
        ImGui.Dummy(new Vector2(1,10));
    }
    private readonly Dictionary<string,string> luxuryArt = new();
    private bool DrawLuxuryArt(string name, float width, float maxHeight)
    {
        try {
            if (!luxuryArt.TryGetValue(name,out var file)) {
                var dir=Path.Combine(Path.GetDirectoryName(path)!,"boutique-art"); Directory.CreateDirectory(dir);
                file=Path.Combine(dir,"luxury-0970-"+name+".png");
                using var source=typeof(Plugin).Assembly.GetManifestResourceStream("AetherWardrobe.Assets."+name+".png");
                if(source==null)return false;
                using(var output=File.Create(file))source.CopyTo(output);
                luxuryArt[name]=file;
            }
            if(!textures.GetFromFile(file).TryGetWrap(out var tex,out _) || tex==null)return false;
            float scale=Math.Min(width/Math.Max(1,tex.Width),maxHeight/Math.Max(1,tex.Height));
            ImGui.SetCursorPosX(ImGui.GetCursorPosX()+Math.Max(0,(width-tex.Width*scale)/2));
            ImGui.Image(tex.Handle,new Vector2(tex.Width*scale,tex.Height*scale)); return true;
        } catch { return false; }
    }
    private void BoutiqueHeading(string title)
    {
        string? art=title switch { "The Boutique"=>"gallery", "The Fitting Room"=>"fitting", "Shop the Look"=>"gear", "Your Shopping Bag"=>"bag", "Known subtotal"=>"subtotal", "Required dyes"=>"dyes", _=>null };
        if(boutiqueTheme && art!=null && DrawLuxuryArt("heading-"+art,ImGui.GetContentRegionAvail().X,45))return;
        ImGui.TextUnformatted(title); ImGui.Separator();
    }
    private void DrawMascotRemark(string remark)
    {
        if(!boutiqueTheme) { ImGui.TextWrapped(remark); return; }
        float w=Math.Max(1,ImGui.GetContentRegionAvail().X);
        if(w<48) { ImGui.TextWrapped(remark); return; }
        var a=ImGui.GetCursorScreenPos();
        var d=ImGui.GetWindowDrawList();
        ImGui.BeginGroup();
        try {
            ImGui.SetCursorScreenPos(a+new Vector2(9,8));
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX()+Math.Max(1,w-18));
            try { ImGui.TextWrapped(remark); ImGui.TextColored(Tone(0x98785D),"Bannon | Personal shopper"); }
            finally { ImGui.PopTextWrapPos(); }
        } finally { ImGui.EndGroup(); }
        float h=Math.Max(34,ImGui.GetItemRectMax().Y-a.Y+8);
        d.AddRect(a,a+new Vector2(w,h),Ink(0xB99560),8f);
        d.AddTriangleFilled(a+new Vector2(w/2-5,0),a+new Vector2(w/2,-5),a+new Vector2(w/2+5,0),Ink(0xB99560));
        ImGui.SetCursorScreenPos(a+new Vector2(0,h+5));
    }
    private void BoutiqueTotal(string value)
    {
        if(!boutiqueTheme) { ImGui.TextUnformatted(value); return; }
        var a=ImGui.GetCursorScreenPos(); float w=Math.Max(1,ImGui.GetContentRegionAvail().X);
        var d=ImGui.GetWindowDrawList();
        float normalWidth=Math.Max(1,ImGui.CalcTextSize(value).X);
        float scale=Math.Clamp((w-16)/normalWidth,1f,1.9f);
        float h=ImGui.GetTextLineHeight()*scale+24;
        d.AddRectFilled(a,a+new Vector2(w,h),Ink(0xEDF5FA),9f);
        d.AddRect(a,a+new Vector2(w,h),Ink(0xA77D42),9f);
        if(w>12) d.AddRect(a+new Vector2(3),a+new Vector2(w-3,h-3),Ink(0xC5A371),6f);
        ImGui.SetWindowFontScale(scale);
        try { var text=ImGui.CalcTextSize(value); ImGui.SetCursorScreenPos(a+new Vector2(Math.Max(0,(w-text.X)/2),Math.Max(0,(h-text.Y)/2))); ImGui.TextColored(Tone(0x17669C),value); }
        finally { ImGui.SetWindowFontScale(1f); }
        ImGui.SetCursorScreenPos(a+new Vector2(0,h+5));
    }
}
