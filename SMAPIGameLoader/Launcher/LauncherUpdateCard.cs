using Android.Content;
using Android.Util;
using Android.Views;
using Android.Widget;
using Octokit;
using System;
using Xamarin.Essentials;

namespace SMAPIGameLoader.Launcher;

/// <summary>
/// การ์ดใน Settings: เช็ค release tag ล่าสุดของ repo launcher บน GitHub
/// ถ้ามีใหม่กว่ากดปุ่มเพื่อเปิดหน้า release
/// </summary>
internal sealed class LauncherUpdateCard : InfoCard
{
    const string Owner = "NRTnarathip";
    const string Repo = "SMAPI-Android-Launcher";
    const string ReleasesUrl = "https://github.com/" + Owner + "/" + Repo + "/releases/latest";

    enum UpdateState { Idle, Checking, CanUpdate, Latest }

    readonly TextView _latestVersion;
    readonly Button _checkButton;
    UpdateState _state;

    public LauncherUpdateCard(Context context) : base(context)
    {
        AddHeader("Launcher Update").Visibility = ViewStates.Gone;
        AddDivider();
        AddRow("Current Version", AppInfo.VersionString);
        _latestVersion = AddRow("Latest Version");

        var actions = new LinearLayout(Context) { Orientation = Orientation.Horizontal };
        _checkButton = CreateActionButton("Check Update", OnClickCheck, primary: false);
        actions.AddView(_checkButton);
        Content.AddView(actions, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = UI.Dp(Context, 12)
        });

        SetState(UpdateState.Idle);
    }

    static Version CurrentVersion =>
        Version.TryParse(AppInfo.VersionString, out var version) ? version : new Version(0, 0, 0);

    async void OnClickCheck(object sender, EventArgs e)
    {
        if (_state == UpdateState.CanUpdate)
        {
            OpenReleasePage();
            return;
        }

        if (_state != UpdateState.Idle)
            return;

        SetState(UpdateState.Checking);
        try
        {
            var github = new GitHubClient(new ProductHeaderValue("SMAPI-Android-Launcher"));
            var release = await github.Repository.Release.GetLatest(Owner, Repo);
            var latest = SMAPIInstaller.ParseVersion(release.TagName);
            if (latest == null)
            {
                SetState(UpdateState.Idle);
                Toast.MakeText(Context, "Failed to check update", ToastLength.Short)?.Show();
                return;
            }

            _latestVersion.Text = latest.ToString();
            SetState(latest > CurrentVersion ? UpdateState.CanUpdate : UpdateState.Latest);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Check launcher update failed: " + ex);
            SetState(UpdateState.Idle);
            Toast.MakeText(Context, "Failed to check update", ToastLength.Short)?.Show();
        }
    }

    void OpenReleasePage()
    {
        try
        {
            Context.StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(ReleasesUrl)));
        }
        catch (Exception)
        {
            Toast.MakeText(Context, "No app can open this link", ToastLength.Short)?.Show();
        }
    }

    void SetState(UpdateState state)
    {
        _state = state;

        string text, backgroundHex, textHex;
        bool enabled = true;
        switch (state)
        {
            case UpdateState.Checking:
                text = "Checking…";
                backgroundHex = LauncherTheme.SurfaceVariantHex;
                textHex = LauncherTheme.TextSecondaryHex;
                enabled = false;
                break;
            case UpdateState.CanUpdate:
                text = "Download";
                backgroundHex = LauncherTheme.UpdateButtonHex;
                textHex = LauncherTheme.TextOnPrimaryHex;
                break;
            case UpdateState.Latest:
                text = "Latest";
                backgroundHex = LauncherTheme.SurfaceVariantHex;
                textHex = LauncherTheme.TextSecondaryHex;
                enabled = false;
                break;
            default:
                text = "Check Update";
                backgroundHex = LauncherTheme.SurfaceVariantHex;
                textHex = LauncherTheme.TextPrimaryHex;
                break;
        }

        _checkButton.Text = text;
        _checkButton.Enabled = enabled;
        _checkButton.Alpha = enabled ? 1f : 0.6f;
        _checkButton.SetTextColor(LauncherTheme.Parse(textHex));
        _checkButton.Background = UI.CreateRippleDrawable(
            Context, backgroundHex, LauncherTheme.ChipRadiusDp);
    }
}
