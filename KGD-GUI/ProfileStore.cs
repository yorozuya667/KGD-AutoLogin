using System.Collections.Generic;
using System.IO;
using System;
using System.Text.Json;

namespace KGD_GUI;

static class ProfileStore
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KnpAuto");
    static readonly string FilePath = Path.Combine(Dir, "profiles.json");

    public static List<Profile> Load()
    {
        Directory.CreateDirectory(Dir);
        if (!File.Exists(FilePath)) return new();
        return JsonSerializer.Deserialize<List<Profile>>(File.ReadAllText(FilePath)) ?? new();
    }

    public static void Save(List<Profile> profiles)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true }));
    }
}
