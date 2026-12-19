using AetherWardrobe;
using System.Text.Json;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

// The equivalents are only resolved in the read-only shopping view and only for the wrists.
foreach (uint id in new uint[] { 8693, 8694, 8695, 9545, 9546, 9547 }) {
    Check(InvisibleBracelets.ShoppingItemId("Bracelets", id) == 9294, "Invisible wristlet alias " + id);
    Check(InvisibleBracelets.ShoppingItemId("Right ring", id) == id, "Other slots unchanged");
}
Check(InvisibleBracelets.ShoppingItemId("Bracelets", 9294) == 9294, "Emperor bracelet unchanged");
Check(InvisibleBracelets.ShoppingItemId("Bracelets", 10000) == 10000, "Unrelated bracelet unchanged");
Check(InvisibleBracelets.ShoppingItemId("Bracelets", 0) == 0, "Empty slot unchanged");
Console.WriteLine("Invisible bracelet checks passed.");

string root = Path.Combine(Path.GetTempPath(), "BoutiqueStorageTest-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try {
    string p = Path.Combine(root, "wardrobe.json");
    SafeStorage.Write(p, new[] { "first" });
    Check(SafeStorage.Read<string[]>(p).SequenceEqual(new[] { "first" }), "First save");
    SafeStorage.Write(p, new[] { "second" });
    Check(SafeStorage.Read<string[]>(p).SequenceEqual(new[] { "second" }), "Second save");
    Check(SafeStorage.Read<string[]>(p + ".last-good.bak").SequenceEqual(new[] { "first" }), "First backup");
    SafeStorage.Write(p, new[] { "third" });
    Check(SafeStorage.Read<string[]>(p + ".last-good.bak").SequenceEqual(new[] { "second" }), "Rolling backup");
    Directory.CreateDirectory(p + ".tmp");
    bool failed = false;
    try { SafeStorage.Write(p, new[] { "not saved" }); } catch (IOException) { failed = true; } catch (UnauthorizedAccessException) { failed = true; }
    Check(failed && SafeStorage.Read<string[]>(p).SequenceEqual(new[] { "third" }), "Write failure preserves previous JSON");
    Directory.Delete(p + ".tmp");
    File.WriteAllText(p, "null");
    bool rejected = false;
    try { SafeStorage.Read<string[]>(p); } catch (InvalidDataException) { rejected = true; }
    Check(rejected && File.ReadAllText(p) == "null", "Null JSON rejected without changing input");
    File.WriteAllText(p, "{broken");
    rejected = false;
    try { SafeStorage.Read<string[]>(p); } catch (JsonException) { rejected = true; }
    Check(rejected && File.ReadAllText(p) == "{broken", "Malformed JSON rejected without changing input");
    Check(SafeStorage.Read<string[]>(p + ".last-good.bak").SequenceEqual(new[] { "second" }), "Backup remains intact");
    Console.WriteLine("Storage checks passed.");
}
finally { Directory.Delete(root, recursive: true); }
