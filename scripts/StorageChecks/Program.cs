using AetherWardrobe;
using System.Text.Json;

static void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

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
