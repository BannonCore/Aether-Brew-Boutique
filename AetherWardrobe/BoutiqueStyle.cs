using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace AetherWardrobe;

public sealed partial class Plugin
{
    private bool boutiqueTheme = true;
    private static Vector4 Tone(uint rgb, float alpha = 1f) => new(((rgb >> 16) & 255)/255f, ((rgb >> 8) & 255)/255f, (rgb & 255)/255f, alpha);
    private int PushBoutiqueStyle()
    {
        if (!boutiqueTheme) return 0;
        var colors = new (ImGuiCol, uint)[] {
            (ImGuiCol.Text,0x50382A),(ImGuiCol.TextDisabled,0x796653),
            (ImGuiCol.WindowBg,0xF6EFE3),(ImGuiCol.ChildBg,0xFFFCF6),(ImGuiCol.PopupBg,0xFFFCF6),
            (ImGuiCol.Border,0xC5A371),(ImGuiCol.FrameBg,0xEADCC8),(ImGuiCol.FrameBgHovered,0xD8EAF5),(ImGuiCol.FrameBgActive,0xC0DFF2),
            (ImGuiCol.TitleBg,0xE8DAC5),(ImGuiCol.TitleBgActive,0xD9EAF5),(ImGuiCol.TitleBgCollapsed,0xE8DAC5),
            (ImGuiCol.Button,0xF0E1C8),(ImGuiCol.ButtonHovered,0xD0E8F7),(ImGuiCol.ButtonActive,0xA9D4EE),
            (ImGuiCol.Header,0xE8DAC5),(ImGuiCol.HeaderHovered,0xD0E8F7),(ImGuiCol.HeaderActive,0xA9D4EE),
            (ImGuiCol.CheckMark,0x246D98),(ImGuiCol.SliderGrab,0x438DB9),(ImGuiCol.SliderGrabActive,0x246D98),
            (ImGuiCol.Separator,0xC9B494),(ImGuiCol.ScrollbarBg,0xEEE3D2),(ImGuiCol.ScrollbarGrab,0xBDA98D),
            (ImGuiCol.Tab,0xE8DAC5),(ImGuiCol.TabHovered,0xC4E5F7)
        };
        foreach (var (key,value) in colors) ImGui.PushStyleColor(key,Tone(value));
        return colors.Length;
    }
    private string? headerPath;
    private string? headerFailure;
    private string PrepareHeader()
    {
        if (headerPath != null) return headerPath;
        var directory = Path.Combine(Path.GetDirectoryName(path)!, "boutique-art");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "header-0931.png");
        using var source = typeof(Plugin).Assembly.GetManifestResourceStream("AetherWardrobe.BoutiqueHeader.png")
            ?? throw new InvalidOperationException("Embedded header resource is missing.");
        using (var output = File.Create(file)) source.CopyTo(output);
        headerPath = file;
        return file;
    }
    private void DrawBoutiqueHeader()
    {
        if (boutiqueTheme) {
            try {
                var file = PrepareHeader();
                if (textures.GetFromFile(file).TryGetWrap(out var tex,out var error) && tex != null) {
                    float available = Math.Max(1, ImGui.GetContentRegionAvail().X);
                    float width = Math.Min(available, Math.Max(1, ImGui.GetContentRegionAvail().Y * .26f * tex.Width / Math.Max(1f,tex.Height)));
                    float height = width * tex.Height / Math.Max(1f,tex.Width);
                    ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (available-width)*.5f);
                    ImGui.Image(tex.Handle,new Vector2(width,height));
                    headerFailure = null;
                    return;
                }
                headerFailure = error == null ? "Loading embedded artwork..." : error.ToString();
            } catch (Exception ex) { headerFailure = ex.Message; }
        }
        ImGui.TextUnformatted("AETHER BREW BOUTIQUE | v0.9.7.1");
        ImGui.TextUnformatted("Fashion for every adventure. Styled by Bannon.");
        if (boutiqueTheme && headerFailure != null) ImGui.TextWrapped("Banner: " + headerFailure);
    }
}
