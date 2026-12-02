using Android.App;
using Launcher.Tool;
using SharpCompress.Archives;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Launcher.UI;

/// <summary>อ่าน/import/export save ใน Android/data/abc.smapi.gameloader/files/Saves</summary>
internal static class SaveManagerTool
{
    const string SavesDirName = "Saves";
    const string SaveGameInfoFileName = "SaveGameInfo";
    const string EmergencySaveFileName = "EMERGENCY_SAVE";

    public static string GetSavesDir() => Path.Combine(FileTool.ExternalFilesDir, SavesDirName);

    /// <summary>โฟลเดอร์ save = โฟลเดอร์ลูกที่มีไฟล์ SaveGameInfo (ไฟล์อื่นปนมาไม่สน)</summary>
    public static List<SaveGameInfo> ListSaves()
    {
        var saves = new List<SaveGameInfo>();
        var root = GetSavesDir();
        if (Directory.Exists(root) is false)
            return saves;

        foreach (var dir in Directory.GetDirectories(root))
        {
            if (File.Exists(Path.Combine(dir, SaveGameInfoFileName)) is false)
                continue;

            saves.Add(new SaveGameInfo
            {
                Name = Path.GetFileName(dir),
                DirectoryPath = dir,
                LastWriteTime = Directory.GetLastWriteTime(dir),
            });

            ReadSaveInfo(saves[saves.Count - 1]);
        }

        saves.Sort((a, b) => b.LastWriteTime.CompareTo(a.LastWriteTime));
        return saves;
    }

    /// <summary>farmName + วันในเกม อยู่ใน SaveGameInfo root element ตรง ๆ</summary>
    static void ReadSaveInfo(SaveGameInfo save)
    {
        try
        {
            var root = XDocument.Load(Path.Combine(save.DirectoryPath, SaveGameInfoFileName)).Root;
            save.FarmName = ((string)root?.Element("farmName"))?.Trim() ?? "";
            save.FarmType = ReadFarmType(save);

            if (long.TryParse((string)root?.Element("money"), out var money))
            {
                save.Money = money;
                save.HasMoney = true;
            }

            if (long.TryParse((string)root?.Element("millisecondsPlayed"), out var playTime))
            {
                save.PlayTimeMilliseconds = playTime;
                save.HasPlayTime = true;
            }

            var day = root?.Element("dayOfMonthForSaveGame");
            var season = root?.Element("seasonForSaveGame");
            var year = root?.Element("yearForSaveGame");
            if (day is null || season is null || year is null)
                return;

            save.Day = (int)day;
            save.Season = (int)season;
            save.Year = (int)year;
            if (save.Season is < 0 or > 3)
                return;

            save.HasGameDate = true;
        }
        catch (Exception)
        {
            // SaveGameInfo เสีย/ฟอร์แมตแปลก: ปล่อย HasGameDate=false ให้ UI แสดงแค่ modified
        }
    }

    public static async void OnClickImportSaves(Action onImported = null)
    {
        try
        {
            var files = await FilePickerTool.PickArchiveFiles();
            if (files is null || files.Count == 0)
                return;

            TaskTool.Run(LauncherActivity.Instance, () =>
            {
                ImportArchives(files, onImported);
                return Task.CompletedTask;
            });
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex);
        }
    }

    static void ImportArchives(List<string> files, Action onImported)
    {
        TaskTool.SetTitle("Importing Saves");
        var imported = new List<string>();
        var failures = new List<string>();

        for (int i = 0; i < files.Count; i++)
        {
            var fileName = Path.GetFileName(files[i]);
            TaskTool.NewLine($"[{i + 1}/{files.Count}] {fileName}");
            TaskTool.SetProgress(i * 100 / files.Count);

            try
            {
                var ext = Path.GetExtension(files[i]).ToLowerInvariant();
                if (ext is not (".zip" or ".rar"))
                    throw new InvalidDataException("Only .zip and .rar are supported");

                ImportArchive(files[i], imported);
            }
            catch (Exception ex)
            {
                failures.Add($"{fileName}: {ex.Message}");
                TaskTool.NewLine("Failed: " + ex.Message);
            }
            finally
            {
                FileTool.Delete(files[i]);
            }
        }

        TaskTool.SetProgress(100);
        TaskTool.NewLine($"Done: {imported.Distinct().Count()} saves, {failures.Count} failed");
        TaskTool.CloseBusyDialog();

        TaskTool.RunMainThread(() =>
        {
            DialogTool.Show("Save Import", BuildSummary(imported, failures));
            onImported?.Invoke();
        });
    }

    static void ImportArchive(string archivePath, List<string> imported)
    {
        var staging = Path.Combine(Application.Context.CacheDir.AbsolutePath, "save_import");
        DeleteDirectory(staging);
        Directory.CreateDirectory(staging);

        try
        {
            ExtractArchive(archivePath, staging);

            var archiveName = Path.GetFileNameWithoutExtension(archivePath);
            var saveDirs = FindSaveDirs(staging);
            if (saveDirs.Count == 0)
                throw new InvalidDataException("No save found: SaveGameInfo is missing");

            var savesRoot = GetSavesDir();
            foreach (var saveDir in saveDirs)
            {
                var name = saveDir == staging
                    ? archiveName
                    : Path.GetFileName(saveDir.TrimEnd(Path.DirectorySeparatorChar, '/'));

                // old layout บาง zip ครอบด้วยโฟลเดอร์ Saves/ ตรง ๆ: ชื่อโฟลเดอร์ไม่ใช่ชื่อ save
                if (string.Equals(name, SavesDirName, StringComparison.OrdinalIgnoreCase))
                    name = archiveName;

                name = SanitizeName(name);
                CopyDirectory(saveDir, Path.Combine(savesRoot, name));
                imported.Add(name);
            }

            RemoveEmergencySaveFile();
        }
        finally
        {
            DeleteDirectory(staging);
        }
    }

    /// <summary>root เองก็นับ (rar ที่แตกไฟล์ลอย) — shortcut: root save + save ลูกพร้อมกันจะถูก copy ซ้ำ, ยอมรับได้</summary>
    static List<string> FindSaveDirs(string root)
    {
        var result = new List<string>();
        if (File.Exists(Path.Combine(root, SaveGameInfoFileName)))
            result.Add(root);

        foreach (var dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories))
            if (File.Exists(Path.Combine(dir, SaveGameInfoFileName)))
                result.Add(dir);

        return result;
    }

    /// <summary>zip ใช้ BCL ได้ แต่ rar ต้อง SharpCompress — เลยใช้ extractor เดียวรองรับทั้งสอง</summary>
    static void ExtractArchive(string archivePath, string staging)
    {
        using var archive = ArchiveFactory.OpenArchive(archivePath);
        foreach (var entry in archive.Entries)
        {
            if (entry.IsDirectory)
                continue;

            var destPath = SafeJoin(staging, entry.Key);
            FileTool.MakeSureFilePath(destPath);
            using var input = entry.OpenEntryStream();
            using var output = File.Create(destPath);
            input.CopyTo(output);
        }
    }

    /// <summary>กัน path traversal จากชื่อ entry ใน archive ที่ผู้ใช้ pick มา (trust boundary)</summary>
    static string SafeJoin(string root, string relativePath)
    {
        var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var dest = Path.GetFullPath(Path.Combine(root, relativePath.Replace('\\', '/')));

        if (dest.StartsWith(rootFull, StringComparison.Ordinal) is false)
            throw new InvalidDataException("Unsafe archive entry: " + relativePath);

        return dest;
    }

    static void CopyDirectory(string sourceDir, string targetDir)
    {
        FileTool.MakeSureDirectory(targetDir);

        foreach (var file in Directory.GetFiles(sourceDir))
            File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)), true);

        foreach (var dir in Directory.GetDirectories(sourceDir))
            CopyDirectory(dir, Path.Combine(targetDir, Path.GetFileName(dir)));
    }

    static string SanitizeName(string name)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');

        name = name.Trim();
        if (name.Length == 0 || name is "." or "..")
            throw new InvalidDataException("Invalid save name");

        return name;
    }

    /// <summary>farm type อยู่ใน whichFarm ของไฟล์ save (ใกล้ท้ายไฟล์: 1.5 เป็น int, 1.6 เป็นชื่อ farm)</summary>
    static int ReadFarmType(SaveGameInfo save)
    {
        try
        {
            var files = Directory.GetFiles(save.DirectoryPath);
            var saveFilePath = files.FirstOrDefault(f => Path.GetFileName(f) == save.Name)
                ?? files.FirstOrDefault(f => Path.HasExtension(f) is false
                    && Path.GetFileName(f) != EmergencySaveFileName);
            if (saveFilePath is null)
                return -1;

            const int TailBytes = 256 * 1024;
            using var stream = File.OpenRead(saveFilePath);
            if (stream.Length > TailBytes)
                stream.Seek(-TailBytes, SeekOrigin.End);

            using var reader = new StreamReader(stream, Encoding.UTF8);
            var match = Regex.Match(reader.ReadToEnd(), "<whichFarm>([^<]+)</whichFarm>");
            return match.Success ? ParseFarmType(match.Groups[1].Value.Trim()) : -1;
        }
        catch (Exception)
        {
            return -1;
        }
    }

    static int ParseFarmType(string value)
    {
        // 1.5 เก็บเป็นตัวเลข (0=Standard .. 6=Beach); 7+ = custom farm
        if (int.TryParse(value, out var numeric))
            return numeric < 0 ? -1 : Math.Min(numeric, 7);

        // 1.6 เก็บเป็นชื่อ; index 7 = Meadowlands/custom farm icon
        return value switch
        {
            "Standard" => 0,
            "Riverland" => 1,
            "Forest" => 2,
            "Hilltop" => 3,
            "Wilderness" => 4,
            "FourCorners" => 5,
            "Beach" => 6,
            _ => 7,
        };
    }

    static string BuildSummary(List<string> imported, List<string> failures)
    {
        var names = imported.Distinct().ToList();
        var summary = new StringBuilder();
        summary.AppendLine($"Successfully imported {names.Count} save(s)");
        for (int i = 0; i < names.Count; i++)
            summary.AppendLine($"[{i + 1}] {names[i]}");

        if (failures.Count > 0)
        {
            summary.AppendLine();
            summary.AppendLine("Failed:");
            foreach (var failure in failures)
                summary.AppendLine(failure);
        }

        return summary.ToString();
    }

    public static async void ExportSave(SaveGameInfo save)
    {
        try
        {
            var uri = await FilePickerTool.PickExportFile(save.Name + ".zip");
            if (uri is null)
                return;

            TaskTool.Run(LauncherActivity.Instance, () =>
            {
                ExportSaveInternal(save, uri);
                return Task.CompletedTask;
            });
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex);
        }
    }

    static void ExportSaveInternal(SaveGameInfo save, Android.Net.Uri uri)
    {
        TaskTool.SetTitle("Exporting Save");
        TaskTool.NewLine(save.Name);

        var files = Directory.GetFiles(save.DirectoryPath, "*", SearchOption.AllDirectories);
        if (files.Length == 0)
            throw new InvalidDataException("Save folder is empty");

        using var output = Application.Context.ContentResolver.OpenOutputStream(uri);
        if (output is null)
            throw new IOException("Cannot open export destination");

        using var zip = new ZipArchive(output, ZipArchiveMode.Create, true);
        for (int i = 0; i < files.Length; i++)
        {
            var relative = Path.GetRelativePath(save.DirectoryPath, files[i]).Replace('\\', '/');
            var entry = zip.CreateEntry(save.Name + "/" + relative, CompressionLevel.Optimal);
            using (var entryStream = entry.Open())
            using (var input = File.OpenRead(files[i]))
                input.CopyTo(entryStream);

            TaskTool.SetProgress((i + 1) * 100 / files.Length);
        }

        TaskTool.NewLine($"Done: {files.Length} files");
        TaskTool.RunMainThread(() => ToastNotifyTool.Notify("Exported " + save.Name + ".zip"));
    }

    public static void RemoveEmergencySaveFile()
    {
        FileTool.Delete(Path.Combine(GetSavesDir(), EmergencySaveFileName));
    }

    static void DeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, true);
        }
        catch (Exception)
        {
            // best-effort cleanup ของ staging
        }
    }
}
