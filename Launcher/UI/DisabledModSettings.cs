using Launcher.Tool;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;

namespace Launcher.UI;

/// <summary>
/// อ่าน/บันทึก DisabledMods ใน files/.smapi/settings.json
/// ถ้าไฟล์มี field นี้จะใช้โหมดใหม่ (เก็บ UniqueID) แทนการ rename โฟลเดอร์แบบ legacy
/// </summary>
internal static class DisabledModSettings
{
    public static string SettingsPath => Path.Combine(
        FileTool.ExternalFilesDir, ".smapi", "settings.json");

    public static JObject TryRead()
    {
        try
        {
            return File.Exists(SettingsPath)
                ? JObject.Parse(File.ReadAllText(SettingsPath))
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static bool SupportsDisabledMods(JObject settings) =>
        settings?["DisabledMods"] is JArray;

    public static string NormalizeKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;

        return key.Trim().Replace('\\', '/').TrimEnd('/');
    }

    public static HashSet<string> ReadKeys(JObject settings)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (settings?["DisabledMods"] is not JArray disabledMods)
            return keys;

        foreach (var token in disabledMods)
        {
            if (token.Type != JTokenType.String)
                continue;

            var key = NormalizeKey(token.Value<string>());
            if (key.Length > 0)
                keys.Add(key);
        }

        return keys;
    }

    /// <summary>เพิ่ม UniqueID เข้า DisabledMods</summary>
    public static bool TryAdd(string key, out string error)
    {
        key = NormalizeKey(key);
        if (key.Length == 0)
        {
            error = "Mod UniqueID is empty";
            return false;
        }

        var settings = TryRead();
        if (!SupportsDisabledMods(settings))
        {
            error = "DisabledMods is missing from settings.json";
            return false;
        }

        var disabledMods = (JArray)settings["DisabledMods"];
        foreach (var token in disabledMods)
        {
            if (token.Type == JTokenType.String
                && string.Equals(NormalizeKey(token.Value<string>()), key, StringComparison.OrdinalIgnoreCase))
            {
                error = null;
                return true;
            }
        }

        disabledMods.Add(key);
        return TrySave(settings, out error);
    }

    /// <summary>ลบ entry ที่ตรงกับ key ของ mod (UniqueID / folder / relative path) ออกจาก DisabledMods</summary>
    public static bool TryRemove(IEnumerable<string> keys, out string error)
    {
        var toRemove = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            var normalized = NormalizeKey(key);
            if (normalized.Length > 0)
                toRemove.Add(normalized);
        }

        var settings = TryRead();
        if (!SupportsDisabledMods(settings))
        {
            error = "DisabledMods is missing from settings.json";
            return false;
        }

        var disabledMods = (JArray)settings["DisabledMods"];
        bool removed = false;
        for (int i = disabledMods.Count - 1; i >= 0; i--)
        {
            var token = disabledMods[i];
            if (token.Type != JTokenType.String)
                continue;

            if (!toRemove.Contains(NormalizeKey(token.Value<string>())))
                continue;

            disabledMods.RemoveAt(i);
            removed = true;
        }

        if (!removed)
        {
            error = null;
            return true;
        }

        return TrySave(settings, out error);
    }

    static bool TrySave(JObject settings, out string error)
    {
        try
        {
            string path = SettingsPath;
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, settings.ToString(Formatting.Indented));
            File.Move(tempPath, path, overwrite: true);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}

/// <summary>ค่า DisabledMods / NoMods ที่อ่านไว้ครั้งเดียวตอน scan mods</summary>
public sealed class DisabledModsSnapshot
{
    readonly HashSet<string> _keys;

    public bool Supported { get; }

    /// <summary>SMAPI ตั้ง NoMods ไว้ = ข้าม mod ทั้งหมดตอนรันเกม</summary>
    public bool NoMods { get; }

    DisabledModsSnapshot(bool supported, HashSet<string> keys, bool noMods)
    {
        Supported = supported;
        _keys = keys;
        NoMods = noMods;
    }

    public static DisabledModsSnapshot Load()
    {
        var settings = DisabledModSettings.TryRead();
        bool supported = DisabledModSettings.SupportsDisabledMods(settings);
        bool noMods = settings?.Value<bool?>("NoMods") ?? false;
        return new DisabledModsSnapshot(
            supported,
            supported
                ? DisabledModSettings.ReadKeys(settings)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            noMods);
    }

    public bool Contains(IEnumerable<string> keys)
    {
        if (!Supported)
            return false;

        foreach (var key in keys)
        {
            if (_keys.Contains(key))
                return true;
        }

        return false;
    }
}
