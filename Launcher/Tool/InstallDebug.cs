using Google.Android.Material.Dialog;
using Launcher.UI;
using System;
using System.Collections.Generic;
using Xamarin.Essentials;

namespace Launcher.Tool;

/// <summary>
/// Trace ของขั้นตอนติดตั้ง mod — ใช้หาสาเหตุเคส "เลือกไฟล์แล้วไม่มีอะไรเกิดขึ้น"
/// เปิดดูได้ด้วยการกดค้างที่ปุ่ม + บนหน้า Mods
/// </summary>
internal static class InstallDebug
{
    const int MaxLines = 150;
    static readonly List<string> Lines = new();

    public static void Log(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {message}";
        Lines.Add(line);
        if (Lines.Count > MaxLines)
            Lines.RemoveAt(0);
        Console.WriteLine("[install-debug] " + line);
    }

    /// <summary>โชว์ trace ที่เก็บไว้ (ไม่ล้าง — กด Copy ส่งกลับมาได้)</summary>
    public static void ShowDialog(string title = "Install Debug")
    {
        var text = Lines.Count == 0 ? "(no log yet)" : string.Join("\n", Lines);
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
