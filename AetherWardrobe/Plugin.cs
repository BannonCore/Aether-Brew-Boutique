using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AetherWardrobe;

public sealed partial class Plugin : IDalamudPlugin
{
    public string Name => "Aether Brew Boutique";
    private readonly IDalamudPluginInterface pi;
    private readonly ICommandManager commands;
    private readonly IClientState client;
    private readonly IGameGui gameGui;
    private readonly string path;
    private readonly ITextureProvider textures;
    private readonly string photos;
    private float photoSize = 240f;
    private bool autoImport = true;
    private bool wardrobeReadBlocked;
    private string wardrobeSaveError = "";
    private long nextScan;
    private readonly Dictionary<string, (long Size, long Stamp)> seenBundles = new(StringComparer.OrdinalIgnoreCase);
    private string? lastPreview;
    private string restoreDesign = "";
    private bool wasLoggedIn;
    private string autoStatus = "Automatic imports enabled; scans Downloads every 5 seconds.";
    private bool grid = true, enlargeOnHover = true;
    private int columns = 3;
    private string importFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    private string localPhoto = "", localUrl = "";
    private sealed record Bundle(string Url, string Title, string Author, string? Photo);
    private string bulk = "", tagFilter = "", sort = "Newest added";
    private string? editing;
    private string editTitle = "", editTags = "", editAuthor = "";
    private int page;
    private const int PageSize = 12;
    private readonly List<Entry> entries = new();
    private bool open, favouritesOnly;
    private string url = "", title = "", filter = "", status = "Add an Eorzea Collection glamour link to begin.";
    public sealed record Entry(string Title, string Url, bool Favourite, string Tags = "", string Author = "");

    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IClientState client, ITextureProvider textures, IDataManager data, IObjectTable objects, IGameGui gameGui, IGameInventory inventory, IPlayerState playerState, IChatGui chat)
    {
        this.chat = chat; this.playerState = playerState; this.inventory = inventory; this.gameGui = gameGui; this.pi = pi; this.commands = commands; this.client = client; this.textures = textures; this.data = data; this.objects = objects;
        path = Path.Combine(pi.GetPluginConfigDirectory(), "wardrobe.json");
        photos = Path.Combine(Path.GetDirectoryName(path)!, "photos");
        try {
            if (File.Exists(path)) {
                var saved = SafeStorage.Read<List<Entry>>(path);
                entries.AddRange(saved.Where(e => e != null && Normalize(e.Url ?? "") != null).Select(e => e with { Url = Normalize(e.Url)!, Title = e.Title ?? "Untitled", Tags = e.Tags ?? "", Author = e.Author ?? "" }).DistinctBy(e => e.Url));
            }
        }
        catch (Exception ex) {
            wardrobeReadBlocked = true;
            wardrobeSaveError = "Wardrobe could not be loaded. Saving and imports are blocked to protect your data. Restore a backup with FFXIV closed. " + ex.Message;
        }

        commands.AddHandler("/aetherwardrobe", new CommandInfo((_, _) => open = !open) { HelpMessage = "Open Aether Brew Boutique (legacy command)." });
        commands.AddHandler("/aetherbrewboutique", new CommandInfo((_, _) => open = !open) { HelpMessage = "Open Aether Brew Boutique." });
        pi.UiBuilder.Draw += Draw;
        pi.UiBuilder.OpenMainUi += Show;
        pi.UiBuilder.OpenConfigUi += Show;
    }
    private void Show() => open = true;
    private void Save()
    {
        if (wardrobeReadBlocked) return;
        try {
            SafeStorage.Write(path, entries);
            wardrobeSaveError = "";
        }
        catch (Exception ex) { wardrobeSaveError = "Wardrobe save failed. Changes are not saved; retry in Preferences. " + ex.Message; }
    }
    private static string? Normalize(string input)
    {
        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var u) || u.Scheme != "https" || u.Host != "ffxiv.eorzeacollection.com" || !u.IsDefaultPort || u.UserInfo.Length != 0) return null;
        var m = Regex.Match(u.AbsolutePath, @"^/glamour/([0-9]+)(?:/[a-zA-Z0-9_-]+)?/?$");
        return m.Success ? "https://ffxiv.eorzeacollection.com/glamour/" + m.Groups[1].Value : null;
    }
    private void Add()
    {
        var link = Normalize(url);
        if (link == null) { status = "Paste a valid HTTPS Eorzea Collection glamour submission URL."; return; }
        if (entries.Any(e => e.Url == link)) { status = "Already in your wardrobe."; return; }
        entries.Insert(0, new Entry(string.IsNullOrWhiteSpace(title) ? "Glamour " + link.Split('/').Last() : title.Trim(), link, false));
        page = 0; url = title = ""; status = "Added to wardrobe."; Save();
    }
    private bool Dispatch(string command)
    {
        if (!client.IsLoggedIn) { status = "Log in to a character first."; return false; }
        try { var ok = commands.ProcessCommand(command); status = ok ? "Request sent. Check the receiving plugin for results." : "Command unavailable. Check that the required plugin is enabled."; return ok; }
        catch (Exception ex) { status = "Request failed: " + ex.Message; return false; }
    }
    private void Browse(string link)
    {
        try { if (link != "https://ffxiv.eorzeacollection.com/glamours" && Normalize(link) == null) return; Process.Start(new ProcessStartInfo(link) { UseShellExecute = true }); }
        catch (Exception ex) { status = "Could not open browser: " + ex.Message; }
    }
    private void BulkAdd()
    {
        int added = 0, skipped = 0;
        foreach (var line in bulk.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
            var parts = line.Split('|', 4, StringSplitOptions.TrimEntries);
            var link = Normalize(parts[0]);
            if (link == null || entries.Any(e => e.Url == link)) { skipped++; continue; }
            entries.Insert(0, new Entry(parts.Length > 1 && parts[1].Length > 0 ? parts[1] : "Glamour " + link.Split('/').Last(), link, false, parts.Length > 2 ? parts[2] : "", parts.Length > 3 ? parts[3] : ""));
           
            added++;
        }
        status = $"Imported {added}; skipped {skipped} invalid or duplicate links.";
        if (added > 0) { page = 0; Save(); }
    }
    private void PhotoFolder()
    {
        try { Directory.CreateDirectory(photos); Process.Start(new ProcessStartInfo(photos) { UseShellExecute = true }); }
        catch (Exception ex) { status = "Could not open photos: " + ex.Message; }
    }
    private string? PhotoFile(Entry e) => new[] { ".png", ".jpg", ".jpeg", ".webp" }.Select(ext => Path.Combine(photos, e.Url.Split('/').Last() + ext)).FirstOrDefault(File.Exists);
    private void ImportBundles(bool automatic = false)
    {
        if (wardrobeReadBlocked) return;
        int imported = 0, skipped = 0, failed = 0;
        int examined = 0;
        try {
            foreach (var file in Directory.EnumerateFiles(importFolder.Trim().Trim('"'), "AetherWardrobe-*.json")) {
                (long Size, long Stamp)? attempted = null;
                try {
                    var info = new FileInfo(file);
                    var fingerprint = (info.Length, info.LastWriteTimeUtc.Ticks);
                    if (automatic && seenBundles.TryGetValue(file, out var prior) && prior == fingerprint) continue;
                    if (automatic && DateTime.UtcNow - info.LastWriteTimeUtc < TimeSpan.FromSeconds(2)) continue;
                    if (automatic && examined >= 8) break;
                    examined++;
                    attempted = fingerprint;
                    if (info.Length > 10 * 1024 * 1024) throw new InvalidDataException("Bundle too large");
                    var bundle = JsonSerializer.Deserialize<Bundle>(File.ReadAllText(file));
                    var link = Normalize(bundle?.Url ?? "");
                    if (bundle == null || link == null) throw new InvalidDataException("Invalid URL");
                    var index = entries.FindIndex(e => e.Url == link);
                    var old = index < 0 ? null : entries[index];
                    var entry = old ?? new Entry("Glamour " + link.Split('/').Last(), link, false);
                    bool changed = old == null;
                    if (entry.Title == "Glamour " + link.Split('/').Last() && !string.IsNullOrWhiteSpace(bundle.Title)) { entry = entry with { Title = bundle.Title[..Math.Min(160, bundle.Title.Length)] }; changed = true; }
                    if (string.IsNullOrWhiteSpace(entry.Author) && !string.IsNullOrWhiteSpace(bundle.Author)) { entry = entry with { Author = bundle.Author[..Math.Min(160, bundle.Author.Length)] }; changed = true; }
                    if (PhotoFile(entry) == null && !string.IsNullOrEmpty(bundle.Photo)) { SavePhoto(entry, Convert.FromBase64String(bundle.Photo)); changed = true; }
                    seenBundles[file] = fingerprint;
                    if (!changed) { skipped++; continue; }
                    if (index < 0) entries.Insert(0, entry); else entries[index] = entry;
                    imported++;
                } catch {
                    // A bad bundle must not block later downloads. Manual import always retries it.
                    if (attempted is { } failedFingerprint) seenBundles[file] = failedFingerprint;
                    failed++;
                }
            }
            if (imported > 0) { Save(); page = 0; }
            if (!automatic || imported > 0 || failed > 0) {
                var message = $"Imported/updated {imported}; unchanged {skipped}; failed {failed}. Existing photos and favourites kept.";
                if (automatic) autoStatus = message; else status = message;
            }
        } catch (Exception ex) { if (automatic) autoStatus = "Auto import: " + ex.Message; else status = "Import failed: " + ex.Message; }
    }
    private void SavePhoto(Entry e, byte[] data)
    {
        if (data.Length < 12 || data.Length > 6 * 1024 * 1024) throw new InvalidDataException("Photo size invalid (max 6 MB)");
        string ext = data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff ? ".jpg" : data.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ? ".png" : throw new InvalidDataException("Use a PNG or JPEG photo");
        Directory.CreateDirectory(photos);
        var dest = Path.Combine(photos, e.Url.Split('/').Last() + ext);
        if (!File.Exists(dest)) {
            var temp = dest + ".tmp";
            try { File.WriteAllBytes(temp, data); File.Move(temp, dest, false); }
            finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
        }
    }
    private void ImportLocal()
    {
        try {
            var link = Normalize(localUrl); var e = entries.FirstOrDefault(x => x.Url == link);
            if (e == null) throw new InvalidDataException("Select a saved glamour URL first");
            if (PhotoFile(e) != null) throw new InvalidDataException("Photo already exists; remove it in Photo folder first if replacing");
            var file = localPhoto.Trim().Trim('"');
            if (new FileInfo(file).Length > 6 * 1024 * 1024) throw new InvalidDataException("Photo exceeds 6 MB");
            SavePhoto(e, File.ReadAllBytes(file)); status = "Local photo imported.";
        } catch (Exception ex) { status = "Photo import failed: " + ex.Message; }
    }
    private void RestoreAppearance()
    {
        var design = restoreDesign.Trim();
        if (design.Length == 0 || design.Contains('|') || design.Any(char.IsControl)) { status = "Enter the exact name of your saved Glamourer design (no pipe or control characters)."; return; }
        if (Dispatch("/glamour apply " + design + " | <me>")) { status = "Restore requested. Verify your appearance in-game; the command does not confirm success."; lastPreview = null; ResetShoppingSelection(); ClearOwnership(); ClearDyeSession(); }
    }
    private void Thumbnail(Entry e)
    {
        var id = e.Url.Split('/').Last();
        try {
            var file = PhotoFile(e);
            if (file != null && new FileInfo(file).Length <= 20 * 1024 * 1024) {
                if (textures.GetFromFile(file).TryGetWrap(out var tex, out var error) && tex != null) {
                    float limit = Math.Min(photoSize, Math.Max(1, ImGui.GetContentRegionAvail().X));
                    float scale = Math.Min(limit / Math.Max(1, tex.Width), photoSize / Math.Max(1, tex.Height));
                    ImGui.Image(tex.Handle, new Vector2(tex.Width * scale, tex.Height * scale));
                    FrameLast(lastPreview==e.Url);
                    bool clicked=ImGui.IsItemClicked();
                    bool hovered=ImGui.IsItemHovered(); bool heartHovered=false;
                    var imageMin=ImGui.GetItemRectMin(); var imageMax=ImGui.GetItemRectMax();
                    if(boutiqueTheme && imageMax.X-imageMin.X>45) {
                        var saved=ImGui.GetCursorScreenPos();
                        ImGui.SetCursorScreenPos(imageMax-new Vector2(32,imageMax.Y-imageMin.Y-4));
                        if(ImGui.Button(e.Favourite?"♥##photo-fav":"♡##photo-fav",new Vector2(28,26))) { int ix=entries.FindIndex(x=>x.Url==e.Url); if(ix>=0){entries[ix]=entries[ix] with {Favourite=!entries[ix].Favourite}; Save();} }
                        heartHovered=ImGui.IsItemHovered(); if(heartHovered) clicked=false;
                        ImGui.SetCursorScreenPos(saved);
                    }
                    if(clicked) Preview(e);
                    if (enlargeOnHover && hovered && !heartHovered) {
                        ImGui.BeginTooltip();
                        try { float large = Math.Min(480f / Math.Max(1, tex.Width), 480f / Math.Max(1, tex.Height)); ImGui.Image(tex.Handle, new Vector2(tex.Width * large, tex.Height * large)); }
                        finally { ImGui.EndTooltip(); }
                    }
                } else ImGui.TextUnformatted(error == null ? "Loading photo..." : "Photo unavailable");
                return;
            }
        } catch { ImGui.TextUnformatted("Photo unavailable"); return; }
        ImGui.TextUnformatted("No cover photo | ID " + id);
        if (ImGui.Button("Attach photo")) { localUrl = e.Url; status = "Glamour selected. Open Preferences > Companion and local photos to attach a photo."; }
    }
    private void Preview(Entry e) { if (Dispatch("/tryonglamourer " + e.Url)) { lastPreview = e.Url; ResetShoppingSelection(); ClearOwnership(); ClearDyeSession(); ClearGearDetails(); } }
    private void Draw()
    {
        if (!client.IsLoggedIn && wasLoggedIn) { restoreDesign = ""; lastPreview = null; ResetShoppingSelection(); ClearOwnership(); ClearDyeSession(); }
        wasLoggedIn = client.IsLoggedIn;
        if (!wardrobeReadBlocked && autoImport && Environment.TickCount64 >= nextScan) {
            nextScan = Environment.TickCount64 + 5000;
            ImportBundles(true);
        }
        if (client.IsLoggedIn) RefreshOwnership();
        if (!open) return;
        ImGui.SetNextWindowSize(new Vector2(1560, 890), ImGuiCond.FirstUseEver);
        int themeColors = PushBoutiqueStyle();
        int themeVars = PushBoutiqueSpacing();
        bool visible = ImGui.Begin("Aether Brew Boutique###AetherWardrobe", ref open);
        try {
            if (!visible) return;
            DrawBoutiqueHeader();
            ImGui.TextUnformatted("Grand Opening Edition | v1.0.0");
            if (wardrobeSaveError.Length > 0) ImGui.TextWrapped(wardrobeSaveError);
            if (ImGui.Button("Browse Eorzea Collection")) Browse("https://ffxiv.eorzeacollection.com/glamours");
            ImGui.SameLine(); if (ImGui.Button("Restore appearance")) RestoreAppearance();
            if (status != "Request sent. Check the receiving plugin for results." || boutiquePage == 3) ImGui.TextWrapped(status);
            DrawBoutiqueNavigation();
            switch (boutiquePage) {
                case 0: DrawBoutiqueLayout(); break;
                case 1: DrawDyeStudio(); break;
                case 2: DrawGearDetails(); break;
                default: DrawSettings(); break;
            }
        } finally { ImGui.End(); if (themeVars > 0) ImGui.PopStyleVar(themeVars); if (themeColors > 0) ImGui.PopStyleColor(themeColors); }
    }
    private void DrawSettings()
    {
            ImGui.Checkbox("Light Aether Brew theme", ref boutiqueTheme);
            if (!wardrobeReadBlocked && wardrobeSaveError.Length > 0 && ImGui.Button("Retry wardrobe save")) Save();
            DrawOwnershipPreferences();
            ImGui.Checkbox("Automatically submit Market Board search (this session)", ref submitMarketSearch);
            ImGui.Checkbox("Acquisition notifications in local chat (this session)", ref acquisitionNotifications);
            if (ImGui.CollapsingHeader("Equipment and pricing preferences")) {
                ImGui.Checkbox("Refresh equipment automatically", ref autoGearRead);
                if (ImGui.Button("Read current gear")) RefreshGearDetails();
                ImGui.TextWrapped(gearStatus);
                ImGui.TextWrapped(PricingNotes);
            }
            if (ImGui.CollapsingHeader("About this outfit")) ImGui.TextWrapped("Read-only view of your current Glamourer appearance, not the original submission. Try on a glamour first. Your existing dyes or accessories may be included.");
            if (ImGui.Button("Open Glamourer")) Dispatch("/glamourer");
            ImGui.SameLine(); if (ImGui.Button("Photo folder")) PhotoFolder();
            if (ImGui.CollapsingHeader("Companion and local photos", ImGuiTreeNodeFlags.DefaultOpen)) {
                ImGui.TextWrapped("No automated website requests. Import companion files from your Downloads folder or attach a local cover photo.");
                ImGui.Checkbox("Automatic companion import", ref autoImport);
                ImGui.TextWrapped(autoStatus);
                if (ImGui.InputText("Import folder", ref importFolder, 1024)) { seenBundles.Clear(); nextScan = Environment.TickCount64 + 5000; }
                if (ImGui.Button("Import companion downloads")) ImportBundles();
                ImGui.InputText("Saved glamour URL", ref localUrl, 1024);
                ImGui.InputText("Local PNG/JPG path", ref localPhoto, 1024);
                if (ImGui.Button("Attach local photo")) ImportLocal();
                ImGui.SliderFloat("Cover size", ref photoSize, 90f, 400f);
                ImGui.Checkbox("Enlarge photos on hover", ref enlargeOnHover);
                ImGui.Checkbox("Grid view", ref grid);
                if (grid) ImGui.SliderInt("Columns", ref columns, 2, 6);
            }
            if (ImGui.CollapsingHeader("Appearance restoration", ImGuiTreeNodeFlags.DefaultOpen)) {
                ImGui.TextWrapped("Save your current appearance as a named design in Glamourer first. Enter that exact design name below. The name is session-only; check it belongs to your current character.");
                ImGui.InputText("Original design name", ref restoreDesign, 256);
                if (ImGui.Button("Restore saved appearance")) RestoreAppearance();
            }
            if (ImGui.CollapsingHeader("Add glamour")) {
                ImGui.InputText("Submission URL", ref url, 1024);
                ImGui.InputText("Outfit title (optional)", ref title, 160);
                if (ImGui.Button("Add glamour to wardrobe")) Add();
            }
            if (ImGui.CollapsingHeader("Import multiple glamours")) {
                ImGui.TextWrapped("One URL per line, optionally: URL | Title | Tags | Creator. No website requests are made.");
                ImGui.InputTextMultiline("##bulk", ref bulk, 65536, new Vector2(-1, 100));
                if (ImGui.Button("Import links")) BulkAdd();
            }
    }
    private void DrawGallery()
    {
            ImGui.Separator();
            if (ImGui.InputText("Search", ref filter, 160)) page = 0;
            if (ImGui.InputText("Tag filter", ref tagFilter, 160)) page = 0;
            if (ImGui.Checkbox("Favourites only", ref favouritesOnly)) page = 0;
            ImGui.SameLine(); if (ImGui.Button("Sort: " + sort)) { sort = sort == "Newest added" ? "Title A-Z" : "Newest added"; page = 0; }
            var matches = entries.Where(e => (!favouritesOnly || e.Favourite) && (e.Title + " " + e.Url + " " + e.Tags + " " + e.Author).Contains(filter, StringComparison.OrdinalIgnoreCase) && e.Tags.Contains(tagFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            if (sort == "Title A-Z") matches = matches.OrderBy(e => e.Title, StringComparer.OrdinalIgnoreCase).ToList();
            if (matches.Count > 0 && ImGui.Button("Surprise me")) Preview(matches[Random.Shared.Next(matches.Count)]);
            if (matches.Count > 0) {
                int current = matches.FindIndex(e => e.Url == lastPreview);
                if (ImGui.Button("Previous outfit")) Preview(matches[current < 0 ? matches.Count - 1 : (current + matches.Count - 1) % matches.Count]);
                ImGui.SameLine(); if (ImGui.Button("Next outfit")) Preview(matches[(current + 1) % matches.Count]);
                var active = entries.FirstOrDefault(e => e.Url == lastPreview);
                if (active != null) ImGui.TextWrapped("Last requested preview: " + active.Title);
            }
            int pages = Math.Max(1, (matches.Count + PageSize - 1) / PageSize);
            page = Math.Clamp(page, 0, pages - 1);
            if (ImGui.Button("Previous")) page = Math.Max(0, page - 1);
            ImGui.SameLine(); ImGui.TextUnformatted($"Page {page + 1}/{pages} | {matches.Count} outfits");
            ImGui.SameLine(); if (ImGui.Button("Next")) page = Math.Min(pages - 1, page + 1);
            ImGui.Separator();
            bool table = grid && ImGui.BeginTable("wardrobe-grid", columns);
            try {
            foreach (var e in matches.Skip(page * PageSize).Take(PageSize).ToArray()) {
                if (table) ImGui.TableNextColumn();
                ImGui.PushID(e.Url);
                try {
                    
                    DrawBoutiqueCardPhoto(e);
                    ImGui.TextWrapped(e.Title);
                    if (!string.IsNullOrWhiteSpace(e.Author)) ImGui.TextUnformatted("Creator: " + e.Author);
                    if (!string.IsNullOrWhiteSpace(e.Tags)) ImGui.TextWrapped(e.Tags);
                    if (BoutiqueButton(lastPreview == e.Url ? "Requested" : "Try on", lastPreview == e.Url)) Preview(e);
                    ImGui.SameLine(); if (ImGui.Button(e.Favourite ? "Unfav" : "Fav")) { int ix=entries.FindIndex(x=>x.Url==e.Url); if(ix>=0){entries[ix]=entries[ix] with {Favourite=!entries[ix].Favourite}; Save();} }
                    if (ImGui.Button("Details...")) ImGui.OpenPopup("##outfit-actions");
                    if (ImGui.BeginPopup("##outfit-actions")) {
                        try {
                            if (ImGui.Button("Original post")) { Browse(e.Url); ImGui.CloseCurrentPopup(); }
                            if (ImGui.Button("Edit")) { editing = e.Url; editTitle = e.Title; editTags = e.Tags; editAuthor = e.Author; ImGui.CloseCurrentPopup(); }
                            if (ImGui.Button("Remove")) { entries.RemoveAll(x => x.Url == e.Url); Save(); ImGui.CloseCurrentPopup(); continue; }
                        } finally { ImGui.EndPopup(); }
                    }
                    if (editing == e.Url) {
                        ImGui.InputText("Title", ref editTitle, 160); ImGui.InputText("Tags", ref editTags, 256); ImGui.InputText("Creator", ref editAuthor, 160);
                        if (ImGui.Button("Save details")) { var idx = entries.FindIndex(x => x.Url == e.Url); if (idx >= 0) entries[idx] = entries[idx] with { Title = string.IsNullOrWhiteSpace(editTitle) ? e.Title : editTitle.Trim(), Tags = editTags.Trim(), Author = editAuthor.Trim() }; editing = null; Save(); }
                        ImGui.SameLine(); if (ImGui.Button("Cancel")) editing = null;
                    }
                    ImGui.Spacing(); ImGui.Separator();
                } finally { ImGui.PopID(); }
            }
            } finally { if (table) ImGui.EndTable(); }
    }
    public void Dispose()
    {
        pi.UiBuilder.Draw -= Draw; pi.UiBuilder.OpenMainUi -= Show; pi.UiBuilder.OpenConfigUi -= Show;
        DisposeMarket();
        commands.RemoveHandler("/aetherwardrobe");
        commands.RemoveHandler("/aetherbrewboutique");
    }
}
