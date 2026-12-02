using Google.Android.Material.Dialog;
using Launcher.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xamarin.Essentials;

namespace Launcher.Tool;

/// <summary>
/// Trace ของขั้นตอนติดตั้ง mod — ใช้หาสาเหตุเคส "เลือกไฟล์แล้วไม่มีอะไรเกิดขึ้น"
/// เก็บลงไฟล์ด้วย จึงยังเห็นได้หลัง process ถูกฆ่า/แอปถูกเปิดใหม่
/// เปิดดูได้ด้วยการกดค้างที่ปุ่ม + บนหน้า Mods
/// </summary>
internal static class InstallDebug
{
    const int MaxLines = 150;
    const long MaxFileBytes = 64 * 1024;
    static readonly List<string> Lines = new();
    static bool _loaded;

    static string LogFilePath => Path.Combine(FileTool.ExternalFilesDir, "install-debug.log");

    public static void Log(string message)
    {
        if (_loaded is false)
            LoadFromDisk();

        var line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        Lines.Add(line);
        if (Lines.Count > MaxLines)
            Lines.RemoveAt(0);
        Console.WriteLine("[install-debug] " + line);

        try { File.AppendAllText(LogFilePath, line + "\n"); }
        catch (Exception) { }
    }

    /// <summary>โหลด trace ของ session ก่อน ๆ จากไฟล์ (เรียกครั้งแรกที่ใช้)</summary>
    static void LoadFromDisk()
    {
        _loaded = true;
        try
        {
            if (!File.Exists(LogFilePath))
                return;

            var all = File.ReadAllLines(LogFilePath);
            var start = Math.Max(0, all.Length - MaxLines);
            for (int i = start; i < all.Length; i++)
                Lines.Add(all[i]);
            Lines.Add($"---- session {DateTime.Now:HH:mm:ss} ----");

            // ไฟล์โตข้าม session — ตัดให้เหลือ tails สั้น ๆ
            if (new FileInfo(LogFilePath).Length > MaxFileBytes)
                File.WriteAllLines(LogFilePath, Lines);
        }
        catch (Exception) { }
    }

    /// <summary>โชว์ trace ที่เก็บไว้ (ไม่ล้าง — กด Copy ส่งกลับมาได้)</summary>
    public static void ShowDialog(string title = "Install Debug")
    {
        if (_loaded is false)
            LoadFromDisk();

        var text = Lines.Count == 0
            ? "(no log yet)"
            : string.Join("\n", Enumerable.Reverse(Lines));
        TaskTool.RunMainThread(() =>
        {
            var activity = LauncherActivity.Instance ?? ActivityTool.CurrentActivity;
            if (activity is null || activity.IsFinishing)
                return;

            try
            {
                new MaterialAlertDialogBuilder(activity)
                    .SetTitle(title)
                    .SetMessage(text)
                    .SetPositiveButton("Close", (s, e) => { })
                    .SetNeutralButton("Copy", (s, e) => Clipboard.SetTextAsync(text))
                    .Show();
            }
            catch (Exception ex)
            {
                Console.WriteLine("[install-debug] dialog failed: " + ex);
            }
        });
    }
}
