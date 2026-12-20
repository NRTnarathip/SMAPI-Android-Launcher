using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Launcher.UI;

public class ModInfo
{
    public string NameUIText = "Unknown";
    public string VersionUIText = "Unknown";
    public string UniqueID { get; }

    readonly bool _disabledModsSupported;
    bool _disabledInSettings;

    public readonly string modName = "unknow";
    public readonly string modVersion = "unknow";
    public string ModFolderPath => modFolderPath;
    public string ManifestPath => modManifestPath;

    /// <summary>เวลาแก้ไขล่าสุดของ manifest.json ใช้สำหรับ sort by date</summary>
    public DateTime LastModified { get; private set; } = DateTime.MinValue;

    /// <summary>ขนาดรวมของโฟลเดอร์ mod (ไบต์) ใช้สำหรับ sort by size</summary>
    public long SizeBytes { get; private set; }
    public bool HasSize { get; private set; }

    public string DateUIText => LastModified == DateTime.MinValue
        ? "—"
        : LastModified.ToString("dd/MM/yyyy");

    public string SizeUIText
    {
        get
        {
            if (HasSize is false)
                return "—";

            double kb = SizeBytes / 1024d;
            return kb < 1024d ? $"{kb:0} KB" : $"{kb / 1024d:0.0} MB";
        }
    }

    string modFolderPath;
    string modManifestPath;
    public bool Enabled
    {
        get => IsEnable();
        set => ToggleMod(value);
    }
    public void ToggleMod(bool setNewActive)
    {
        if (setNewActive == Enabled) return;

        Console.WriteLine($"try toggle mod to: {setNewActive} for mod: {modFolderPath}");
        try
        {
            if (_disabledModsSupported)
                ToggleWithSettings(setNewActive);
            else
                RenameFolder(setNewActive);
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex, "Error try set mod active: " + modFolderPath);
        }
    }

    /// <summary>โหมดใหม่: เก็บ UniqueID ไว้ใน DisabledMods ของ settings.json แทนการ rename folder</summary>
    void ToggleWithSettings(bool setNewActive)
    {
        if (setNewActive)
        {
            if (DisabledModSettings.TryRemove(GetDisableKeys().ToList(), out string error) is false)
                throw new IOException("Failed to update settings.json: " + error);

            _disabledInSettings = false;

            // mod ที่ยัง disable แบบ legacy (มี "." นำหน้า) ต้อง rename กลับด้วย
            if (Path.GetFileName(modFolderPath).StartsWith('.'))
                RenameFolder(true);
            return;
        }

        if (DisabledModSettings.TryAdd(GetKeyForSettings(), out string addError) is false)
            throw new IOException("Failed to update settings.json: " + addError);

        _disabledInSettings = true;
    }

    void RenameFolder(bool enable)
    {
        var oldPath = modFolderPath;
        var parent = Path.GetDirectoryName(oldPath)!;
        var folderName = Path.GetFileName(oldPath);

        // ตัดจุดนำหน้าออกแค่ตัวเดียว (ถ้ามี) เพื่อไม่ทำชื่อจริงที่ขึ้นต้นด้วย "." เสียหาย
        var baseName = folderName.StartsWith(".") ? folderName.Substring(1) : folderName;
        var newName = enable ? baseName : "." + baseName;
        var newPath = Path.Combine(parent, newName);

        if (Directory.Exists(newPath))
            throw new IOException(string.Format("Target already exists: {0}", newPath));

        Directory.Move(oldPath, newPath);

        //update paths
        UpdatePaths(newPath);
    }

    void UpdatePaths(string newFolderPath)
    {
        modFolderPath = newFolderPath;
        modManifestPath = Path.Combine(newFolderPath, "manifest.json");
    }

    bool IsEnable()
    {
        if (_disabledInSettings)
            return false;

        var folderName = Path.GetFileName(modFolderPath);
        return !string.IsNullOrEmpty(folderName) && !folderName.StartsWith('.');
    }

    /// <summary>ค่าที่ SMAPI เทียบกับ DisabledMods: UniqueID, ชื่อโฟลเดอร์, path สัมพัทธ์จาก Mods</summary>
    IEnumerable<string> GetDisableKeys()
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        AddKey(keys, UniqueID);

        string folderName = Path.GetFileName(modFolderPath);
        AddKey(keys, folderName);

        bool hidden = folderName.StartsWith(".");
        string baseName = hidden ? folderName.Substring(1) : folderName;
        if (hidden)
            AddKey(keys, baseName);

        try
        {
            string relative = Path.GetRelativePath(ModTool.ModsDir, modFolderPath);
            AddKey(keys, relative);

            if (hidden && baseName.Length > 0)
            {
                string parent = Path.GetDirectoryName(relative);
                string baseRelative = string.IsNullOrEmpty(parent) || parent == "."
                    ? baseName
                    : Path.Combine(parent, baseName);
                AddKey(keys, baseRelative);
            }
        }
        catch (Exception)
        {
            // relative path คำนวณไม่ได้ก็ยังใช้ UniqueID / folder name ได้
        }

        return keys;
    }

    static void AddKey(HashSet<string> keys, string value)
    {
        string key = DisabledModSettings.NormalizeKey(value);
        if (key.Length > 0 && key != ".")
            keys.Add(key);
    }

    /// <summary>ค่าที่จะเขียนลง DisabledMods: ใช้ UniqueID ก่อน ถ้า manifest ไม่มีค่อยใช้ชื่อโฟลเดอร์</summary>
    string GetKeyForSettings()
    {
        string id = DisabledModSettings.NormalizeKey(UniqueID);
        if (id.Length > 0)
            return id;

        string folderName = Path.GetFileName(modFolderPath);
        if (folderName.StartsWith("."))
            folderName = folderName.Substring(1);
        return DisabledModSettings.NormalizeKey(folderName);
    }

    public void ComputeSize()
    {
        try
        {
            long total = 0;
            foreach (var filePath in Directory.EnumerateFiles(modFolderPath, "*", SearchOption.AllDirectories))
                total += new FileInfo(filePath).Length;
            SizeBytes = total;
            HasSize = true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error try compute size of mod: {modFolderPath}\n{ex}");
        }
    }

    public ModInfo(string manifestFilePath, DisabledModsSnapshot disabledMods = null)
    {
        UniqueID = null;
        _disabledModsSupported = disabledMods?.Supported == true;

        try
        {
            this.modManifestPath = manifestFilePath;
            this.modFolderPath = Path.GetDirectoryName(manifestFilePath);
            this.LastModified = File.GetLastWriteTime(manifestFilePath);

            var manifestText = File.ReadAllText(manifestFilePath);
            var manifest = JObject.Parse(manifestText);

            this.UniqueID = manifest["UniqueID"]?.ToString();
            this.modName = manifest["Name"]?.ToString();
            this.modVersion = manifest["Version"]?.ToString();

            this.NameUIText = modName;
            this.VersionUIText = string.Format("Version: {0}", modVersion);
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex, "Error try parser mod folder path: " + this.modFolderPath);
        }

        if (disabledMods is not null)
            _disabledInSettings = disabledMods.Contains(GetDisableKeys());

        this.NameUIText = modName;
        this.VersionUIText = string.Format("Version: {0}", modVersion);
    }

}
