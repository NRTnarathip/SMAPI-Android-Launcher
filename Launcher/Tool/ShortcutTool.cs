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
            ToastNotifyTool.Notify(L10nTool.T("Home screen shortcuts need Android 8.0+"));
            return;
        }

        var manager = (ShortcutManager)context.GetSystemService(Context.ShortcutService);

        if (manager.IsRequestPinShortcutSupported is false)
        {
            ToastNotifyTool.Notify(L10nTool.T("Your launcher does not support home screen shortcuts"));
            return;
        }

        var shortcut = new ShortcutInfo.Builder(context, PlayGameShortcutId)
            .SetShortLabel(L10nTool.T("Play Game"))
            .SetLongLabel(L10nTool.T("Play Game"))
            .SetIcon(Icon.CreateWithResource(context, Resource.Drawable.ic_shortcut))
            .SetIntent(AdbExtraTool.CreateStartGameIntent(context))
            .Build();

        try
        {
            manager.RequestPinShortcut(shortcut, null);
        }
        catch (Exception ex)
        {
            ToastNotifyTool.Notify(L10nTool.T("Cannot create shortcut: ") + ex.Message);
        }
    }
}
