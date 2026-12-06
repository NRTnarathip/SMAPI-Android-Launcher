using Google.Android.Material.Dialog;
using Launcher.Tool;
using System;
using Xamarin.Essentials;

namespace Launcher;

internal static class ErrorDialogTool
{
    // you will got error when you alert.Show() & Finish() it
    //example case
    // android.view.WindowLeaked: Activity crc644389b739a03c2b33.SMAPIActivity has leaked window DecorView@fd80140[Error Dialog] that was originally added here
    public static void Show(Exception exception, string title = null)
    {
        title ??= L10nTool.T("Exception Dialog");

        if (exception is null)
            return;

        Console.WriteLine("try show error dialog: " + exception);

        if (MainThread.IsMainThread == false)
        {
            TaskTool.RunMainThread(() =>
            {
                Show(exception, title);
            });
            return;
        }

        new MaterialAlertDialogBuilder(ActivityTool.CurrentActivity)
            .SetTitle(title)
            .SetMessage(exception.ToString())
            .SetPositiveButton(L10nTool.T("OK"), (c, ev) => { })
            .Show();

        Clipboard.SetTextAsync(exception.ToString());
    }
}
