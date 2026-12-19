using System.Text.Json;

namespace AetherWardrobe;

// Keep the old file untouched until the new JSON has been written successfully.
internal static class SafeStorage
{
    internal static T Read<T>(string file) where T : class
        => JsonSerializer.Deserialize<T>(File.ReadAllText(file))
            ?? throw new InvalidDataException("Saved JSON is null.");

    internal static void Write<T>(string file, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + ".tmp";
        try {
            File.WriteAllText(temp, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(file)) File.Replace(temp, file, file + ".last-good.bak");
            else File.Move(temp, file);
        }
        finally {
            // Cleanup must never hide a write/replace error.
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }
}
