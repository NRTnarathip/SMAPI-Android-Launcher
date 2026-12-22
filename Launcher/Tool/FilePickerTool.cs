using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Launcher;

internal static class FilePickerTool
{
    /// <summary>request code ที่ LauncherActivity.OnActivityResult ส่งกลับมาให้ HandleActivityResult</summary>
    public const int RequestCode = 0x21A6;

    /// <summary>request code ของ ActionCreateDocument (export save)</summary>
    public const int ExportRequestCode = 0x21A7;

    static TaskCompletionSource<List<string>> _pending;
    static TaskCompletionSource<Android.Net.Uri> _pendingExport;

    /// <summary>picker ถูกเปิดอยู่และยังไม่ได้รับ onActivityResult</summary>
    internal static bool HasPending => _pending is not null;

    static readonly Xamarin.Essentials.FilePickerFileType FileTypeZip = new(
        new Dictionary<Xamarin.Essentials.DevicePlatform, IEnumerable<string>>
        {
            // */* — ชื่อ/นามสกุลไฟล์จาก SAF อาจเพี้ยน ให้ TryValidateSMAPIZip ตรวจจริงแทน
            { Xamarin.Essentials.DevicePlatform.Android, new[] { "*/*" } },
        });

    /// <summary>เลือกไฟล์เดียว (ใช้ Essentials: ไฟล์เดียวไม่ต้องส่ง ALLOW_MULTIPLE)</summary>
    public static async Task<Xamarin.Essentials.FileResult> PickZipFile(string title = null)
    {
        if (CheckStoragePermission() is false)
            return null;

        var options = new Xamarin.Essentials.PickOptions
        {
            PickerTitle = title ?? "Please select zip file",
            FileTypes = FileTypeZip,
        };
        return await Xamarin.Essentials.FilePicker.PickAsync(options);
    }

    /// <summary>
    /// เลือกไฟล์ mod (.zip/.rar) ได้หลายไฟล์ คืนเป็น path ของสำเนาใน cache dir
    /// (Xamarin.Essentials 1.7.7 ไม่ส่ง EXTRA_ALLOW_MULTIPLE จึงต้องเปิด picker เอง)
    /// </summary>
    public static Task<List<string>> PickZipFiles(string title = null)
    {
        if (CheckStoragePermission() is false)
        {
            InstallDebug.Log("pick: storage permission not granted");
            return Task.FromResult<List<string>>(null);
        }

        // DocumentsUI มอง .rar เป็น mime แปลก ๆ แล้วเทาไฟล์ทิ้งถ้าใส่ตัวกรอง — ใช้ */* แล้วตรวจ ext ตอนติดตั้ง
        return StartMultiPick(["*/*"]);
    }

    /// <summary>เลือก archive (.zip/.rar) ได้หลายไฟล์ — ใช้ */* แล้วให้ผู้เรียกตรวจนามสกุลเอง</summary>
    public static Task<List<string>> PickArchiveFiles()
    {
        if (CheckStoragePermission() is false)
        {
            InstallDebug.Log("pick: storage permission not granted");
            return Task.FromResult<List<string>>(null);
        }

        return StartMultiPick(["*/*"]);
    }

    static Task<List<string>> StartMultiPick(string[] mimeTypes)
    {
        var activity = Launcher.UI.LauncherActivity.Instance;
        if (activity is null)
        {
            InstallDebug.Log("pick: LauncherActivity.Instance is null");
            return Task.FromResult<List<string>>(null);
        }

        // ผลรอบก่อนไม่เคยกลับมา (activity/provider หาย) — ปล่อย task เก่าให้จบ ไม่งั้นค้างตลอด
        if (_pending is not null)
        {
            InstallDebug.Log("pick: previous picker still pending, aborting it");
            var stale = _pending;
            _pending = null;
            stale.TrySetResult(null);
        }

        InstallDebug.Log($"pick: start picker ({string.Join(",", mimeTypes)})");
        _pending = new TaskCompletionSource<List<string>>();

        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        if (mimeTypes.Length == 1)
        {
            intent.SetType(mimeTypes[0]);
        }
        else
        {
            // ACTION_OPEN_DOCUMENT: หลาย mime ต้อง type */* + EXTRA_MIME_TYPES
            intent.SetType("*/*");
            intent.PutExtra(Intent.ExtraMimeTypes, mimeTypes);
        }
        intent.PutExtra(Intent.ExtraAllowMultiple, true);
        try
        {
            activity.StartActivityForResult(intent, RequestCode);
        }
        catch (Exception ex)
        {
            InstallDebug.Log("pick: StartActivityForResult failed: " + ex.Message);
            _pending = null;
            throw;
        }

        return _pending.Task;
    }

    /// <summary>ให้ผู้ใช้เลือกปลายทางไฟล์ (SAF) คืน uri หรือ null ถ้ายกเลิก</summary>
    public static Task<Android.Net.Uri> PickExportFile(string fileName)
    {
        var activity = Launcher.UI.LauncherActivity.Instance;
        _pendingExport = new TaskCompletionSource<Android.Net.Uri>();

        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/zip");
        intent.PutExtra(Intent.ExtraTitle, fileName);
        activity.StartActivityForResult(intent, ExportRequestCode);
        return _pendingExport.Task;
    }

    internal static void HandleActivityResult(int requestCode, Result resultCode, Intent data)
    {
        if (requestCode == ExportRequestCode)
        {
            var pendingExport = _pendingExport;
            _pendingExport = null;
            if (pendingExport is null)
                InstallDebug.Log("pick: export result arrived but no pending export");
            pendingExport?.SetResult(resultCode == Result.Ok ? data?.Data : null);
            return;
        }

        if (requestCode != RequestCode)
            return;

        var pending = _pending;
        _pending = null;
        InstallDebug.Log(
            $"pick: result code={resultCode} pending={(pending is null ? "MISSING" : "ok")} " +
            $"uri={data?.Data} clip={data?.ClipData?.ItemCount ?? 0} type={data?.Type}");

        if (pending is null)
        {
            // activity/process ถูกสร้างใหม่ระหว่างเปิด picker → ไม่มีใครรอผลแล้ว
            InstallDebug.ShowDialog("Install Debug — picker result lost");
            return;
        }

        if (resultCode != Result.Ok || data is null)
        {
            InstallDebug.Log("pick: cancelled");
            pending.SetResult([]);
            return;
        }

        // คัดลอกไฟล์ mod ได้หลักสิบ-ร้อย MB: ต้องทำนอก main thread ไม่งั้น ANR
        var context = Launcher.UI.LauncherActivity.Instance;
        _ = Task.Run(() =>
        {
            var uris = new List<Android.Net.Uri>();
            if (data.Data is not null)
                uris.Add(data.Data);
            var clip = data.ClipData;
            if (clip is not null)
            {
                for (int i = 0; i < clip.ItemCount; i++)
                {
                    var uri = clip.GetItemAt(i)?.Uri;
                    if (uri is not null && uri != data.Data)
                        uris.Add(uri);
                }
            }

            InstallDebug.Log($"pick: copying {uris.Count} uri(s)");
            if (uris.Count == 0)
                InstallDebug.Log("pick: RESULT_OK but intent has no uri");

            var files = new List<string>();
            var failed = 0;
            foreach (var uri in uris)
            {
                try
                {
                    var path = CopyToCache(context, uri);
                    files.Add(path);
                    InstallDebug.Log("pick: copied " + Path.GetFileName(path));
                }
                catch (Exception ex)
                {
                    failed++;
                    InstallDebug.Log($"pick: copy failed {uri}: {ex.GetType().Name}: {ex.Message}");
                }
            }

            // 0 ไฟล์คือผู้ใช้กดยกเลิก แต่ถ้ามี uri แล้วคัดลอกไม่สำเร็จ = ปัญหาจริง ต้องโชว์ log
            pending.SetResult(uris.Count == 0 || failed == 0 ? files : null);
        });
    }

    //android 6 --> 10 ต้องขอ External read/write เอง; SAF ของ 11+ ไม่ต้อง
    static bool CheckStoragePermission()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.M || Build.VERSION.SdkInt > BuildVersionCodes.Q)
            return true;

        var activity = Launcher.UI.LauncherActivity.Instance;
        if (ContextCompat.CheckSelfPermission(activity, Manifest.Permission.ReadExternalStorage) == Permission.Granted
            && ContextCompat.CheckSelfPermission(activity, Manifest.Permission.WriteExternalStorage) == Permission.Granted)
            return true;

        ToastNotifyTool.Notify("Please Click Allow File Access Permission");
        ActivityCompat.RequestPermissions(activity,
            [Manifest.Permission.ReadExternalStorage, Manifest.Permission.WriteExternalStorage],
            1000);
        return false;
    }

    /// <summary>คัดลอก content uri (SAF) เป็นไฟล์จริงใน cache ให้ ZipFile อ่านได้</summary>
    static string CopyToCache(Context context, Android.Net.Uri uri)
    {
        var name = GetDisplayName(context, uri);
        var dir = Path.Combine(context.CacheDir.AbsolutePath, "zip_pick");
        Directory.CreateDirectory(dir);

        var path = Path.Combine(dir, name);
        using var input = context.ContentResolver.OpenInputStream(uri);
        using var output = File.Create(path);
        input.CopyTo(output);
        return path;
    }

    static string GetDisplayName(Context context, Android.Net.Uri uri)
    {
        try
        {
            using var cursor = context.ContentResolver.Query(uri, null, null, null, null);
            if (cursor is not null && cursor.MoveToFirst())
            {
                int index = cursor.GetColumnIndex(OpenableColumns.DisplayName);
                if (index >= 0 && cursor.GetString(index) is string displayName)
                    return displayName;
            }
        }
        catch (Exception)
        {
            // provider ไม่รองรับ query — ใช้ชื่อจาก path แทน
        }

        var segment = uri.LastPathSegment ?? "picked.zip";
        return segment.Contains('.') ? segment : "picked.zip";
    }
}
