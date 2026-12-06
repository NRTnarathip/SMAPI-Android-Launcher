using Google.Android.Material.Dialog;
using System;
using Xamarin.Essentials;

namespace Launcher.Tool;

internal class DialogTool
{
    internal static void Show(string title, string msg,
        string buttonOKName = null,
        string buttonCancelName = null,
        Action onClickYes = null, Action onClickCancel = null)
    {
        buttonOKName ??= L10nTool.T("OK");
        buttonCancelName ??= L10nTool.T("Cancel");
        TaskTool.RunMainThread(() =>
        {
            // MaterialAlertDialogBuilder เพื่อให้ dialog ใช้สีพื้นตามธีม launcher
            var builder = new MaterialAlertDialogBuilder(ActivityTool.CurrentActivity);
            builder.SetPositiveButton(buttonOKName, (sender, e) =>
            {
                onClickYes?.Invoke();
            });

            if (onClickCancel != null)
            {
                builder.SetNegativeButton(buttonCancelName, (sender, e) =>
                {
                    onClickCancel();
                });
            }

            builder.SetMessage(msg);
            builder.SetTitle(title);

            var dialog = builder.Create();
            dialog.Show();
        });
    }
}
