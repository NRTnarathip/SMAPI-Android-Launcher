using Newtonsoft.Json.Linq;
using Launcher.Tool;
using SharpCompress.Archives;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace Launcher.UI;

internal static class ModInstaller
{
    public static string ModsDirPath = Path.Combine(FileTool.ExternalFilesDir, "Mods");
    public static Version GetMinGameVersion(JObject manifest)
    {
        try
        {
            return new Version(manifest["MinimumGameVersion"].ToString());
        }
        catch
        {
            return null;
        }
    }
    public static Version GetMinSMAPIVersion(JObject manifest)
    {
        try
        {
            return new Version(manifest["MinimumApiVersion"].ToString());
        }
        catch
        {
            return null;
        }
    }
    public static bool AssertModISupport(JObject manifest)
    {
        if (SMAPIInstaller.IsInstalled is false)
        {
            ToastNotifyTool.Notify("Can't check mod, please install SMAPI first!!");
            return false;
        }

        //must be 1.6++
        var minGameVersion = GetMinGameVersion(manifest);
        if (minGameVersion != null && minGameVersion < new Version(1, 6, 0))
        {
            ToastNotifyTool.Notify("Not support for game version 1.6");
            return false;
        }

        //check smapi must be 4.0.00++
        var minSMAPIVersion = GetMinSMAPIVersion(manifest);
        if (minSMAPIVersion != null & minSMAPIVersion < new Version(4, 0, 0))
        {
            ToastNotifyTool.Notify("Not support for game version 1.6");
            return false;
        }

        bool isContentPack = manifest.ContainsKey("ContentPackFor");
        return true;
    }

    //Install Mod Zip Single, Pack Mods
    public static ModInstallResult InstallModPackZip(string zipFilePath, ZipArchive zip)
    {
        //extract mod
        ExtractModZipFile(zipFilePath, zip, ModTool.ModsDir);

        var result = new ModInstallResult { ZipFileName = Path.GetFileName(zipFilePath) };
        foreach (var entry in zip.Entries.Where(entry => entry.Name == ModTool.ManifiestFileName))
            result.Mods.Add(ReadModNameVersion(entry));

        return result;
    }

    static (string Name, string Version) ReadModNameVersion(ZipArchiveEntry entry)
    {
        var manifest = JObject.Parse(ReadManifest(entry));
        return (
            manifest["Name"]?.ToString() ?? "(unknown)",
            manifest["Version"]?.ToString() ?? "?");
    }

    static (string Name, string Version) ReadModNameVersion(IArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.OpenEntryStream());
        var manifest = JObject.Parse(reader.ReadToEnd());
        return (
            manifest["Name"]?.ToString() ?? "(unknown)",
            manifest["Version"]?.ToString() ?? "?");
    }
    public static async void OnClickInstallMod(Action OnInstalledCallback = null)
    {
        InstallDebug.Log("install: tap");
        try
        {
            var files = await FilePickerTool.PickZipFiles();
            InstallDebug.Log($"install: picker returned {(files is null ? "null" : files.Count + " file(s)")}");

            if (files is null)
            {
                // null = permission/provider/copy error (ยกเลิกจะได้ list ว่าง)
                InstallDebug.ShowDialog("Install Debug — no file received");
                return;
            }

            if (files.Count == 0)
                return;

            TaskTool.Run(LauncherActivity.Instance, () =>
            {
                InstallModZips(files, OnInstalledCallback);
                return Task.CompletedTask;
            });
        }
        catch (Exception ex)
        {
            InstallDebug.Log("install: failed: " + ex);
            ErrorDialogTool.Show(ex);
        }
    }

    /// <summary>ติดตั้งหลายไฟล์แบบต่อเนื่อง: progress popup + สรุปผลท้ายงาน (ไฟล์เสียไม่หยุดทั้งชุด)</summary>
    static void InstallModZips(List<string> files, Action onInstalledCallback)
    {
        InstallDebug.Log($"install: starting {files.Count} file(s)");
        TaskTool.SetTitle("Installing Mods");
        var results = new List<ModInstallResult>();
        var failures = new List<string>();

        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var fileName = Path.GetFileName(file);
            InstallDebug.Log($"install: [{i + 1}/{files.Count}] {fileName}");
            TaskTool.NewLine($"[{i + 1}/{files.Count}] {fileName}");
            TaskTool.SetProgress(i * 100 / files.Count);

            try
            {
                results.Add(InstallModFile(file));
                InstallDebug.Log($"install: installed {fileName}");
            }
            catch (Exception ex)
            {
                failures.Add($"{fileName}: {ex.Message}");
                InstallDebug.Log($"install: failed {fileName}: {ex.GetType().Name}: {ex.Message}");
                TaskTool.NewLine("Failed: " + ex.Message);
            }
            finally
            {
                // ไฟล์เป็นสำเนาใน cache ที่ picker สร้างไว้ ใช้เสร็จแล้วลบได้
                try { File.Delete(file); } catch (Exception) { }
            }
        }

        TaskTool.SetProgress(100);
        TaskTool.NewLine($"Done: {results.Count} installed, {failures.Count} failed");
        InstallDebug.Log($"install: done, {results.Count} installed, {failures.Count} failed");
        foreach (var failure in failures)
            InstallDebug.Log("install: " + failure);

        // ปิด progress ก่อนแล้วค่อยสรุปผล ไม่ให้ dialog ซ้อนกัน
        TaskTool.CloseBusyDialog();
        TaskTool.RunMainThread(() =>
        {
            new ModInstallResultDialog(LauncherActivity.Instance, results, failures).Show();
            onInstalledCallback?.Invoke();
        });
    }

    static ModInstallResult InstallModFile(string filePath)
    {
        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".rar" => InstallModRar(filePath),
            ".zip" => InstallModZip(filePath),
            _ => throw new Exception("Unsupported file type: " + Path.GetExtension(filePath)),
        };
    }

    /// <summary>rar: ใช้ SharpCompress (BCL อ่านไม่ได้) — manifest ทุกตัวใน archive นับเป็นม็อด</summary>
    static ModInstallResult InstallModRar(string filePath)
    {
        using var archive = ArchiveFactory.OpenArchive(filePath);
        var manifestEntries = archive.Entries
            .Where(entry => entry.IsDirectory is false
                && string.Equals(
                    Path.GetFileName(entry.Key?.Replace('\\', '/')),
                    ModTool.ManifiestFileName,
                    StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (manifestEntries.Length == 0)
            throw new Exception("Not found manifest.json");

        FileTool.ExtractArchiveTo(archive, ModsDirPath);

        var result = new ModInstallResult { ZipFileName = Path.GetFileName(filePath) };
        foreach (var entry in manifestEntries)
            result.Mods.Add(ReadModNameVersion(entry));

        return result;
    }

    static ModInstallResult InstallModZip(string filePath)
    {
        using var zip = ZipFile.OpenRead(filePath);
        var manifestEntires = zip.Entries
            .Where(entry => entry.Name == ModTool.ManifiestFileName).ToArray();

        if (manifestEntires.Length == 0)
            throw new Exception("Not found manifest.json");

        //mod pack: หลาย manifest ใน zip เดียว
        if (manifestEntires.Length > 1)
            return InstallModPackZip(filePath, zip);

        //try unpack into mods dir
        var manifestJson = JObject.Parse(ReadManifest(manifestEntires[0]));
        ExtractModZipFile(Path.GetFileName(filePath), zip, Path.Combine(ModsDirPath));

        return new ModInstallResult
        {
            ZipFileName = Path.GetFileName(filePath),
            Mods =
            {
                (manifestJson["Name"]?.ToString() ?? "(unknown)",
                 manifestJson["Version"]?.ToString() ?? "?"),
            },
        };
    }
    public static void ExtractModZipFile(string zipFilePath, ZipArchive zip, string outputDir)
    {
        //fix bug
        //if you have file with name == zip.fileNameWithoutExtension
        //example exist file "SpaceCore" 
        var fileNameNoExtens = new FileInfo(zipFilePath).Name.Replace(".zip", "");
        var checkFileExist = Path.Combine(outputDir, fileNameNoExtens);
        if (File.Exists(checkFileExist))
            File.Delete(checkFileExist);

        zip.ExtractToDirectory(outputDir, true);
    }
    public static string ReadManifest(ZipArchiveEntry entry)
    {
        string result;
        using (StreamReader reader = new StreamReader(entry.Open()))
        {
            result = reader.ReadToEnd();
        }
        return result;
    }
    internal static bool TryDeleteMod(string folderPath, bool cleaupParentFolder = false)
    {
        try
        {
            // check if is root Mods
            if (ModsDirPath == folderPath)
                return false;

            if (Directory.Exists(folderPath) is false)
                return false;

            Directory.Delete(folderPath, true);

            //clean up folder parent if need
            if (cleaupParentFolder)
            {
                var parentDir = Directory.GetParent(folderPath).FullName;
                if (parentDir != ModsDirPath)
                {
                    var dirs = Directory.GetDirectories(parentDir);
                    if (dirs.Length == 0)
                        Directory.Delete(parentDir, true);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            ErrorDialogTool.Show(ex);
            return true;
        }
    }
}
