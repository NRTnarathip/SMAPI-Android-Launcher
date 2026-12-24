using Android.Content;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using Octokit;
using System;
using Xamarin.Essentials;

namespace Launcher.UI;

public class GameInfoCard : InfoCard
{
    const string Owner = "NRTnarathip";
    const string Repo = "SMAPI-Android-Launcher";
    const string ReleasesUrl = "https://github.com/" + Owner + "/" + Repo + "/releases/latest";

    enum UpdateState { Idle, Checking, CanUpdate, Latest }

    readonly TextView _newVersionBadge;
    readonly TextView _latestVersion;
    readonly ViewGroup _actions;
    readonly Button _checkButton;
    UpdateState _state;

    public GameInfoCard(Context context) : base(context)
    {
        var installed = GameApkTool.IsInstalled;

        var status = AddHeader("Launcher & Game");
        SetStatus(status, installed, "Installed", "Missing");
        _newVersionBadge = AddHeaderBadge(status);
        _newVersionBadge.Text = "New Version";
        _newVersionBadge.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextOnPrimaryHex));
        if (_newVersionBadge.Background is GradientDrawable badgeBg)
            badgeBg.SetColor(LauncherTheme.Parse(LauncherTheme.UpdateButtonHex));
        _newVersionBadge.Visibility = ViewStates.Gone;

        AddDivider();

        //AddRow("Launcher Version", AppInfo.VersionString);
        AddRow("Launcher Version", GetLauncherVersionLabel());
        _latestVersion = AddRow("Launcher Latest Version");
        AddRow("Launcher Commit", GetLauncherCommitLabel());
        AddRow("Launcher Build Code", AppInfo.BuildString);
        AddRow("Launcher Build Date", GetLauncherBuildDateText());
        AddRow("Game Version", GameApkTool.CurrentGameVersion.ToString());
        AddRow("Minimum Requirements Version", GameApkTool.SupportMinimumGameVersion.ToString());
        AddRow("Verify", GetVerifyText(installed));

        _actions = new ActionFlowRow(Context) { CenterChildren = true };
        _actions.SetPadding(0, UI.Dp(Context, 8), 0, 0);
        _checkButton = CreateActionButton("Check Update", OnClickCheck, primary: false);
        _actions.AddView(_checkButton, new ViewGroup.MarginLayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = UI.Dp(Context, 8)
        });
        Content.AddView(_actions);

        SetState(UpdateState.Idle);

        // ไม่มีเน็ต (wifi/mobile ปิด) = ไม่ต้องแสดงปุ่มเลย
        UpdateCheckVisibility();
        if (Connectivity.NetworkAccess == NetworkAccess.Internet)
            OnClickCheck(null, null); // refresh check every time
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        // ไม่ใช้ Connectivity.ConnectivityChanged: Essentials 1.7.7 ลงทะเบียน receiver
        // แบบไม่มี flags แล้ว Android 14+ (targetSdk 34+) โยน SecurityException ตอน start
        UpdateCheckVisibility();
    }

    void UpdateCheckVisibility()
    {
        bool online = Connectivity.NetworkAccess == NetworkAccess.Internet;
        _actions.Visibility = online ? ViewStates.Visible : ViewStates.Gone;

        if (!online)
        {
            _latestVersion.Text = "-";
            SetState(UpdateState.Idle);
        }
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

        _newVersionBadge.Visibility =
            state == UpdateState.CanUpdate ? ViewStates.Visible : ViewStates.Gone;

        _checkButton.Text = text;
        _checkButton.Enabled = enabled;
        _checkButton.Alpha = enabled ? 1f : 0.6f;
        _checkButton.SetTextColor(LauncherTheme.Parse(textHex));
        _checkButton.Background = UI.CreateRippleDrawable(
            Context, backgroundHex, LauncherTheme.ChipRadiusDp);
    }

    static string GetVerifyText(bool installed)
    {
        if (installed)
            return "Installed From " + GameApkTool.GameInstalledFromStoreName;

        if (GameApkTool.CurrentPackageInfo != null)
            return string.Format("Please Download Game Official From {0}", GameApkTool.GameInstalledFromStoreName);

        return "Please Download Game Official From Play Store Or Galaxy Store";
    }
    static string GetLauncherVersionLabel()
    {
        string version = AppInfo.VersionString;
        if (ApkTool.IsDebugMode)
            version += "-Debug";
        return version;
    }

    static string GetLauncherCommitLabel()
    {
        string commitHash = LauncherBuildInfo.CommitHash;
        if (string.IsNullOrEmpty(commitHash) || commitHash == "nogit")
            return "-";
        return LauncherBuildInfo.IsDirty ? $"{commitHash}-dirty" : commitHash;
    }

    static string GetLauncherBuildDateText()
    {
        var buildTime = DateTimeOffset
            .FromUnixTimeSeconds(long.Parse(AppInfo.BuildString))
            .ToLocalTime();
        return $"{buildTime:HH:mm:ss dd/MM/yyyy} (d/m/y)";
    }
}
