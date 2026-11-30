using Android.App;
using Android.Content.PM;
using Xamarin.Essentials;

namespace Launcher.UI;

/// <summary>ทิศทางหน้าจอของ launcher (หน้า UI เท่านั้น — เกมยังล็อกแนวนอนเหมือนเดิม)</summary>
internal static class LauncherOrientation
{
    const string PrefKey = "launcher_screen_orientation";

    public const int Auto = 0;
    public const int Portrait = 1;
    public const int Landscape = 2;

    public static int Current => Preferences.Get(PrefKey, Auto);

    public static void Set(int value) => Preferences.Set(PrefKey, value);

    public static ScreenOrientation ToScreenOrientation(int value) => value switch
    {
        Portrait => ScreenOrientation.Portrait,
        Landscape => ScreenOrientation.Landscape,
        _ => ScreenOrientation.User,
    };

    public static void Apply(Activity activity)
        => activity.RequestedOrientation = ToScreenOrientation(Current);
}
