using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.OS;
using System;

namespace Launcher.Tool;

/// <summary>
/// ปักหมุด shortcut "Play Game" ที่ home screen: แตะแล้วเปิด launcher พร้อม extra
/// ให้ LauncherActivity กด Play Game เองทันที
/// </summary>
internal static class ShortcutTool
{
    const string PlayGameShortcutId = "play-game";

    public static void RequestPlayGameShortcut(Context context)
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O)
        {
            ToastNotifyTool.Notify("Home screen shortcuts need Android 8.0+");
            return;
        }

        var manager = (ShortcutManager)context.GetSystemService(Context.ShortcutService);

        foreach (var pinned in manager.PinnedShortcuts)
        {
            if (pinned.Id != PlayGameShortcutId)
                continue;

            ToastNotifyTool.Notify("Play Game shortcut is already on your home screen");
            return;
        }

        if (manager.IsRequestPinShortcutSupported is false)
        {
            ToastNotifyTool.Notify("Your launcher does not support home screen shortcuts");
            return;
        }

        var shortcut = new ShortcutInfo.Builder(context, PlayGameShortcutId)
            .SetShortLabel("Play Game")
            .SetLongLabel("Play Stardew Valley with SMAPI")
            .SetIcon(Icon.CreateWithResource(context, Resource.Drawable.smapi_icon))
            .SetIntent(AdbExtraTool.CreateStartGameIntent(context))
            .Build();

        try
        {
            manager.RequestPinShortcut(shortcut, null);
        }
        catch (Exception ex)
        {
            ToastNotifyTool.Notify("Cannot create shortcut: " + ex.Message);
        }
    }
}
