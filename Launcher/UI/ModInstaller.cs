using Newtonsoft.Json.Linq;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xamarin.Essentials;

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
    public static string InstallModPackZip(string zipFilePath, ZipArchive zip)
    {
        //extract mod
        ExtractModZipFile(zipFilePath, zip, ModTool.ModsDir);

        //print log
        var entries = zip.Entries;
        var manifestEntires = entries.Where(entry => entry.Name == ModTool.ManifiestFileName).ToArray();
        var logBuilder = new StringBuilder();
        var fileInfo = new FileInfo(zipFilePath);
        logBuilder.AppendLine("Mod zip: " + fileInfo.Name);
        logBuilder.AppendLine("");
        logBuilder.AppendLine("List mods: " + manifestEntires.Length);
        for (int i = 0; i < manifestEntires.Length; i++)
        {
            var manifestEntry = manifestEntires[i];
            var modDir = manifestEntry.FullName.Replace($"/{ModTool.ManifiestFileName}", "");
            var dirInfo = new DirectoryInfo(modDir);
            logBuilder.AppendLine($"[{i + 1}]: {dirInfo.Name}");
        }

        return logBuilder.ToString();
    }
    public static async void OnClickInstallMod(Action OnInstalledCallback = null)
    {
        try
        {
            var files = await FilePickerTool.PickZipFiles();
            if (files is null || files.Count == 0)
                return;

            TaskTool.Run(LauncherActivity.Instance, () =>
            {
                InstallModZips(files, OnInstalledCallback);
                return Task.CompletedTask;
            });
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex);
        }
    }

    /// <summary>ติดตั้งหลายไฟล์แบบต่อเนื่อง: progress popup + สรุปผลท้ายงาน (ไฟล์เสียไม่หยุดทั้งชุด)</summary>
    static void InstallModZips(List<string> files, Action onInstalledCallback)
    {
        TaskTool.SetTitle("Installing Mods");
        var report = new StringBuilder();
        var failed = 0;

        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var fileName = Path.GetFileName(file);
            TaskTool.NewLine($"[{i + 1}/{files.Count}] {fileName}");
            TaskTool.SetProgress(i * 100 / files.Count);

            try
            {
                report.AppendLine(InstallModZip(file));
            }
            catch (Exception ex)
            {
                failed++;
                report.AppendLine($"Failed: {fileName}: {ex.Message}");
                TaskTool.NewLine("Failed: " + ex.Message);
            }
            finally
            {
                // ไฟล์เป็นสำเนาใน cache ที่ picker สร้างไว้ ใช้เสร็จแล้วลบได้
                try { File.Delete(file); } catch (Exception) { }
            }
        }

        TaskTool.SetProgress(100);
        TaskTool.NewLine($"Done: {files.Count - failed} installed, {failed} failed");

        // ปิด progress ก่อนแล้วค่อยสรุปผล ไม่ให้ dialog ซ้อนกัน
        TaskTool.CloseBusyDialog();
        DialogTool.Show(files.Count == 1 ? "Installed Mod" : "Installed Mods", report.ToString());
        TaskTool.RunMainThread(() => onInstalledCallback?.Invoke());
    }

    static string InstallModZip(string filePath)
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

        var modLogBuilder = new StringBuilder();
        modLogBuilder.AppendLine($"Name: {manifestJson["Name"]}");
        modLogBuilder.AppendLine($"Version: {manifestJson["Version"]}");
        modLogBuilder.AppendLine($"Author: {manifestJson["Author"]}");

        var minGameVersion = GetMinGameVersion(manifestJson);
        if (minGameVersion != null)
            modLogBuilder.AppendLine($"Minimum Game Version: " + minGameVersion);

        var minSMAPIVersion = GetMinSMAPIVersion(manifestJson);
        if (minSMAPIVersion != null)
            modLogBuilder.AppendLine($"Minimum SMAPI Version: " + minSMAPIVersion);

        return modLogBuilder.ToString();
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
