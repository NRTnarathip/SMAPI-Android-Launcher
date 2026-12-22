using Octokit;
using Launcher.Tool;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using StardewValley.Network;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Launcher.UI;

internal static class SMAPIInstaller
{
    public const string GitOwner = "NRTnarathip";
    public const string SMAPIGitRepoName = "SMAPI-Android";
    public const string SMAPIGitRepoUrl = $"https://github.com/{GitOwner}/{SMAPIInstaller.SMAPIGitRepoName}";
    public const string LauncherGitRepoName = "SMAPI-Android-Launcher";
    public const string LauncherGithubRepoUrl = $"https://github.com/{GitOwner}/{SMAPIInstaller.LauncherGitRepoName}";
    public const string NexusModsUrl = "https://nexusmods.com/stardewvalley/mods/44436";
    static readonly object MetadataSync = new();
    static string _metadataStamp;
    static string _cachedCommitHash = "";
    static bool _cachedIsDirty;
    static long _cachedBuildTimestamp;
    static Version _cachedVersion = new Version(0, 0, 0, 0);
    static string _cachedBuildType = "Release";

    static string GetMetadataStamp()
    {
        try
        {
            string path = GetInstallFilePath;
            if (File.Exists(path) is false)
                return "";
            var info = new FileInfo(path);
            return $"{info.Length}:{info.LastWriteTimeUtc.Ticks}";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>อ่าน metadata จาก StardewModdingAPI.dll ครั้งเดียวต่อไฟล์ (CommitHash/IsDirty/BuildTimestamp/Version/BuildType) — ต้องถือ MetadataSync</summary>
    static void EnsureMetadataLocked()
    {
        string stamp = GetMetadataStamp();
        if (stamp == _metadataStamp)
            return;

        _metadataStamp = stamp;
        _cachedCommitHash = "";
        _cachedIsDirty = false;
        _cachedBuildTimestamp = 0;
        _cachedVersion = new Version(0, 0, 0, 0);
        _cachedBuildType = "Release";
        if (stamp.Length == 0)
            return;

        try
        {
            using var stream = File.OpenRead(GetInstallFilePath);
            var assembly = Mono.Cecil.AssemblyDefinition.ReadAssembly(stream);
            var mainModule = assembly.MainModule;

            var buildInfo = mainModule.Types.SingleOrDefault(
                t => t.FullName == "StardewModdingAPI.Android.AndroidBuildInfo");
            if (buildInfo is not null)
            {
                string commitHash = buildInfo.Fields.SingleOrDefault(
                    p => p.Name == "CommitHash")?.Constant as string;
                if (commitHash is not null)
                {
                    _cachedCommitHash = commitHash;
                    _cachedIsDirty = buildInfo.Fields.SingleOrDefault(
                        p => p.Name == "IsDirty")?.Constant is bool isDirty && isDirty;
                }
                else
                {
                    // assemblies built before git commit info recorded the Unix build time in BuildCode
                    string legacyBuildCode = buildInfo.Fields.SingleOrDefault(
                        p => p.Name == "BuildCode")?.Constant as string;
                    _cachedCommitHash = legacyBuildCode ?? "";
                    if (long.TryParse(legacyBuildCode, out var legacyTimestamp))
                        _cachedBuildTimestamp = legacyTimestamp;
                }

                var buildTimestampField = buildInfo.Fields.SingleOrDefault(
                    p => p.Name == "BuildTimestamp");
                if (buildTimestampField?.Constant is long buildTimestamp)
                    _cachedBuildTimestamp = buildTimestamp;

                // assemblies built before BuildType existed are unverified test builds
                string buildType = buildInfo.Fields.SingleOrDefault(
                    p => p.Name == "BuildType")?.Constant as string;
                _cachedBuildType = buildType is "Release" ? "Release" : "Debug";
            }

            var constantsType = mainModule.Types.SingleOrDefault(
                t => t.FullName == "StardewModdingAPI.EarlyConstants");
            string version = constantsType?.Fields.SingleOrDefault(
                p => p.Name == "RawApiVersionForAndroid")?.Constant as string;
            if (Version.TryParse(version, out var parsedVersion))
                _cachedVersion = parsedVersion;
        }
        catch
        {
            // ไฟล์ SMAPI เสีย/อ่านไม่ได้: คงค่า default ("" / false / 0 / 0.0.0.0 / Release)
        }
    }

    /// <summary>The git short SHA of the installed SMAPI build (or the legacy numeric build code for old assemblies).</summary>
    public static string GetCommitHash()
    {
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            return _cachedCommitHash;
        }
    }

    /// <summary>Whether the installed SMAPI build was made from a working tree with uncommitted changes.</summary>
    public static bool IsDirty()
    {
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            return _cachedIsDirty;
        }
    }

    /// <summary>The installed SMAPI build's commit hash, with a <c>-dirty</c> suffix when the working tree wasn't clean.</summary>
    public static string GetCommitLabel()
    {
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            return _cachedIsDirty ? $"{_cachedCommitHash}-dirty" : _cachedCommitHash;
        }
    }

    /// <summary>The Unix build time of the installed SMAPI build.</summary>
    public static long GetBuildTimestamp()
    {
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            return _cachedBuildTimestamp;
        }
    }

    public static Version GetCurrentVersion()
    {
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            return _cachedVersion;
        }
    }

    public static string GetBuildType()
    {
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            return _cachedBuildType;
        }
    }

    public static string GetCurrentVersionDisplay()
    {
        Version version;
        string buildType;
        lock (MetadataSync)
        {
            EnsureMetadataLocked();
            version = _cachedVersion;
            buildType = _cachedBuildType;
        }

        string versionText = version.ToString();
        return buildType == "Debug" ? $"{versionText}-Debug" : versionText;
    }

    public async static Task<Version?> AsyncGetGitLatestVersion()
    {
        try
        {
            var github = new GitHubClient(new ProductHeaderValue("SMAPI-Android-Launcher"));
            var release = await github.Repository.Release.GetLatest(
                SMAPIInstaller.GitOwner, SMAPIInstaller.SMAPIGitRepoName);

            return ParseVersion(release.TagName);
        }
        catch
        {
        }
        return null;
    }

    public static Version ParseVersion(string tag)
    {
        var match = Regex.Match(tag ?? "", @"\d+(?:\.\d+)+");
        return match.Success && Version.TryParse(match.Value, out var version) ? version : null;
    }

    static bool TryValidateSMAPIZip(string zipPath, out string error)
    {
        error = null;
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);

            // ตรวจจากเนื้อ zip ไม่ใช้ชื่อไฟล์ (ชื่อจาก SAF อาจถูกเปลี่ยน/เพี้ยน)
            // Android zip: <root>/StardewModdingAPI.dll + <root>/smapi-internal/...
            // PC zip: internal/... ไม่มี smapi-internal และไม่มี dll ที่ root
            string rootDir = null;
            ZipArchiveEntry smapiDllEntry = null;
            bool hasSmapiInternal = false;

            foreach (var entry in zip.Entries)
            {
                if (FileTool.IsEntryDirectory(entry))
                    continue;

                string fullName = entry.FullName.Replace('\\', '/');
                int slashIndex = fullName.IndexOf('/');
                if (slashIndex <= 0)
                {
                    error = "The zip does not contain a SMAPI folder. Select an original SMAPI Android zip.";
                    return false;
                }

                string entryRoot = fullName.Substring(0, slashIndex);
                if (rootDir is null)
                    rootDir = entryRoot;
                else if (string.Equals(rootDir, entryRoot, StringComparison.Ordinal) is false)
                {
                    error = "The zip contains files outside the SMAPI folder. Select an original SMAPI Android zip.";
                    return false;
                }

                string relative = fullName.Substring(slashIndex + 1);
                if (string.Equals(relative, StardewModdingAPIFileName, StringComparison.OrdinalIgnoreCase))
                    smapiDllEntry = entry;
                else if (relative.StartsWith("smapi-internal/", StringComparison.OrdinalIgnoreCase))
                    hasSmapiInternal = true;
            }

            if (smapiDllEntry is null || hasSmapiInternal is false)
            {
                error = "This zip is not an Android SMAPI build (missing StardewModdingAPI.dll or smapi-internal/).";
                return false;
            }

            using var dllStream = new MemoryStream();
            using (var entryStream = smapiDllEntry.Open())
                entryStream.CopyTo(dllStream);
            dllStream.Position = 0;

            using var assembly = Mono.Cecil.AssemblyDefinition.ReadAssembly(dllStream);
            var mainModule = assembly.MainModule;
            if (mainModule.Types.SingleOrDefault(
                    t => t.FullName == "StardewModdingAPI.Android.AndroidBuildInfo") is null)
            {
                error = "This zip contains a non-Android StardewModdingAPI.dll.";
                return false;
            }

            var constantsType = mainModule.Types.SingleOrDefault(
                t => t.FullName == "StardewModdingAPI.EarlyConstants");
            string versionText = constantsType?.Fields.SingleOrDefault(
                p => p.Name == "RawApiVersionForAndroid")?.Constant as string;
            if (Version.TryParse(versionText, out var version) is false)
            {
                error = "Could not read the SMAPI version from the zip.";
                return false;
            }

            if (version < MinimumRequiredVersion)
            {
                error = $"SMAPI {version} is too old. This launcher requires SMAPI {MinimumRequiredVersion} or newer.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine("SMAPI zip validation failed: " + ex);
            error = "The selected file is not a valid SMAPI Android zip.";
            return false;
        }
    }

    public static Action OnInstalledSMAPI;
    public static async void OnClickInstallSMAPIZip(object sender, EventArgs eventArgs)
    {
        try
        {

            var pick = await FilePickerTool.PickZipFile(title: "Please select the SMAPI Android zip file");
            if (pick == null)
                return;

            if (TryValidateSMAPIZip(pick.FullPath, out string error) is false)
            {
                DialogTool.Show("SMAPI Installer Error", error);
                return;
            }

            InstallSMAPIFromZipFile(pick.FullPath);
            OnInstalledSMAPI?.Invoke();

        }
        catch (Exception ex)
        {
            ToastNotifyTool.Notify(ex.ToString());
            Console.WriteLine(ex);
        }
    }
    static void InstallSMAPIFromZipFile(string smapiZipFilePath)
    {
        using (var zip = ZipFile.OpenRead(smapiZipFilePath))
        {
            var stardewDir = GameAssemblyManager.AssembliesDirPath;
            foreach (var entry in zip.Entries)
            {
                //folder entry has no file to write and would land as a junk file
                if (FileTool.IsEntryDirectory(entry))
                    continue;

                //remove first dir name
                //example
                //from 'SMAPI-4.1.10.2/Hello.dll'
                //to 'Hello.dll'

                string entryDirName = Path.GetDirectoryName(entry.FullName);
                string[] directoryNames = entryDirName.Split(Path.DirectorySeparatorChar);
                var rootDirName = directoryNames[0];
                var newEntryFileName = entry.FullName.Remove(0, rootDirName.Length + 1);

                // `.smapi/` belongs under files/ (not Stardew Assemblies/), and an existing
                // settings file (user edits) is merged with the new template on SMAPI update
                if (newEntryFileName.StartsWith(".smapi/", StringComparison.Ordinal)
                    || newEntryFileName.StartsWith(".smapi\\", StringComparison.Ordinal))
                {
                    string settingsFilePath = Path.Combine(FileTool.ExternalFilesDir, newEntryFileName);
                    if (IsSmapiSettingsPath(newEntryFileName))
                    {
                        InstallSmapiSettings(entry, settingsFilePath);
                        continue;
                    }
                    if (!File.Exists(settingsFilePath))
                        ZipFileTool.Extract(entry, settingsFilePath);
                    continue;
                }

                var destExtractFilePath = Path.Combine(stardewDir, newEntryFileName);
                ZipFileTool.Extract(entry, destExtractFilePath);
            }
        }

    }

    static bool IsSmapiSettingsPath(string relativePath) =>
        string.Equals(
            relativePath.Replace('\\', '/'),
            ".smapi/settings.json",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// อัปเดต settings.json: root-level merge — key ตรงกันและ type ตรงกันเก็บค่าเดิม
    /// ส่วน key ใหม่ได้ default จาก zip, key เก่าที่ไม่มีใน zip ถูกลบออก
    /// </summary>
    static void InstallSmapiSettings(ZipArchiveEntry entry, string settingsFilePath)
    {
        if (!File.Exists(settingsFilePath))
        {
            ZipFileTool.Extract(entry, settingsFilePath);
            return;
        }

        string existingText;
        try
        {
            existingText = File.ReadAllText(settingsFilePath);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Failed to read SMAPI settings.json, keeping existing: " + ex);
            return;
        }

        string templateText;
        using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
            templateText = reader.ReadToEnd();

        var template = JObject.Parse(templateText);
        JObject existing = null;
        try
        {
            existing = JObject.Parse(existingText);
        }
        catch (JsonException)
        {
            // broken settings file: back it up and replace with the new template
        }

        if (existing is null)
        {
            BackupSmapiSettings(settingsFilePath, existingText);
            WriteSmapiSettings(settingsFilePath, template);
            return;
        }

        var merged = MergeSmapiSettings(existing, template);
        if (JToken.DeepEquals(existing, merged))
            return;

        BackupSmapiSettings(settingsFilePath, existingText);
        WriteSmapiSettings(settingsFilePath, merged);
    }

    static JObject MergeSmapiSettings(JObject existing, JObject template)
    {
        var merged = (JObject)template.DeepClone();
        foreach (var existingProperty in existing.Properties())
        {
            var templateProperty = merged.Property(existingProperty.Name);
            if (templateProperty is null)
                continue;
            if (templateProperty.Value.Type != existingProperty.Value.Type)
                continue;

            templateProperty.Value = existingProperty.Value.DeepClone();
        }
        return merged;
    }

    static void BackupSmapiSettings(string settingsFilePath, string existingText)
    {
        try
        {
            File.WriteAllText(settingsFilePath + ".bak", existingText);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Failed to back up SMAPI settings.json: " + ex);
        }
    }

    static void WriteSmapiSettings(string settingsFilePath, JObject settings)
    {
        string tempPath = settingsFilePath + ".tmp";
        File.WriteAllText(tempPath, settings.ToString(Formatting.Indented));
        File.Move(tempPath, settingsFilePath, overwrite: true);
    }

    public static void UninstallSMAPI()
    {
        if (IsInstalled is false)
            return;
        File.Delete(GetInstallFilePath);
    }

    public const string StardewModdingAPIFileName = "StardewModdingAPI.dll";
    public static string GetInstallFilePath => Path.Combine(GameAssemblyManager.AssembliesDirPath, StardewModdingAPIFileName);
    public static bool IsInstalled => File.Exists(GetInstallFilePath);

    /// <summary>Minimum SMAPI version that supports the launcher's activity bridge (GameActivity.Current fallback).</summary>
    public static Version MinimumRequiredVersion { get; } = new(4, 5, 2, 3);
    public static bool IsSupportedVersion => IsInstalled && GetCurrentVersion() >= MinimumRequiredVersion;
}
