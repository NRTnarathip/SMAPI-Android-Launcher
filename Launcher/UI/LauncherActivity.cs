using _Microsoft.Android.Resource.Designer;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Widget;
using AndroidX.AppCompat.App;
using AndroidX.Core.View;
using Launcher.Game;
using Launcher.UI.Pages;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Xamarin.Essentials;
using static Android.Provider.DocumentsContract;


namespace Launcher.UI;

[Activity(
    Label = "@string/app_name",
    MainLauncher = true,
    Theme = "@style/Theme.SMAPILauncher",
    AlwaysRetainTaskState = true,
    LaunchMode = LaunchMode.SingleInstance,
    ScreenOrientation = ScreenOrientation.FullSensor
)]
public class LauncherActivity : AppCompatActivity
{
    public static LauncherActivity Instance { get; private set; }

    private static bool IsDeviceSupport => IntPtr.Size == 8;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        Instance = this;
        base.OnCreate(savedInstanceState);
        InstallDebug.Log("app: onCreate");

        // เปิดจากไอคอน = session ใหม่ (Home/recents ไม่มาทาง OnCreate). ถ้า process นี้เคยรันเกม
        // ไปแล้วต้อง restart process: SMAPI/Stardew init ซ้ำใน process เดิมไม่ได้ (ItemRegistry duplicate)
        if (GameSession.HasStarted)
        {
            RestartAppProcess();
            return;
        }

        Platform.Init(this, savedInstanceState);
        ActivityTool.Init(this);
        L10nTool.Init();

        //assert
        AssertRequirement();

        //ready
        LauncherTheme.Load();
        LauncherOrientation.Apply(this);
        SetupLauncherPage();
        SetDarkMode();

        //run utils scripts
        ProcessAdbExtras();

#if DEBUG
        RegisterMcpReceiver();
#endif
    }

#if DEBUG
    private McpDebugReceiver? _mcpReceiver;

    private void RegisterMcpReceiver()
    {
        _mcpReceiver = new McpDebugReceiver();
        var filter = new IntentFilter(McpDebugReceiver.Action);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
            RegisterReceiver(_mcpReceiver, filter, ReceiverFlags.Exported);
        else
            RegisterReceiver(_mcpReceiver, filter);
    }

    private void UnregisterMcpReceiver()
    {
        if (_mcpReceiver is null)
            return;

        UnregisterReceiver(_mcpReceiver);
        _mcpReceiver = null;
    }
#endif

    protected override void OnDestroy()
    {
        InstallDebug.Log("app: onDestroy");
#if DEBUG
        UnregisterMcpReceiver();
#endif
        base.OnDestroy();
    }

    protected override void OnResume()
    {
        base.OnResume();
        InstallDebug.Log("app: onResume");

        if (FilePickerTool.HasPending is false)
            return;

        // กลับมาจาก picker แล้วแต่ยังไม่มี onActivityResult = provider/OEM ไม่ส่งผลกลับมา
        _ = Task.Run(async () =>
        {
            await Task.Delay(1500);
            if (FilePickerTool.HasPending is false)
                return;

            InstallDebug.Log("pick: resumed while picker still pending — result never delivered");
            InstallDebug.ShowDialog("Install Debug — picker result not delivered");
        });
    }

    // ผลจาก zip picker ที่ FilePickerTool เปิดเอง
    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        FilePickerTool.HandleActivityResult(requestCode, resultCode, data);
    }

    private void SetDarkMode()
    {
        AppCompatDelegate.DefaultNightMode = AppCompatDelegate.ModeNightYes;
        Window?.SetStatusBarColor(LauncherTheme.Parse(LauncherTheme.HeaderBackgroundHex));
        Window?.SetNavigationBarColor(LauncherTheme.Parse(LauncherTheme.NavBarBackgroundHex));

        // ไอคอน status/nav bar ต้องตรงกับความสว่างของพื้นหลัง
        if (Window?.DecorView is null)
            return;

        // ใช้ compat controller เพราะ SystemUiVisibility แบบเก่าถูกเมินบน Android 15 (edge-to-edge บังคับ)
        var controller = WindowCompat.GetInsetsController(Window, Window.DecorView);
        controller.AppearanceLightStatusBars = LauncherTheme.StatusBarDarkIcons;
        controller.AppearanceLightNavigationBars = LauncherTheme.NavBarDarkIcons;
    }

    /// <summary>
    ///     Receive argument launch activity
    /// </summary>
    private void ProcessAdbExtras()
    {
        if (AdbExtraTool.ConsumeIsClickStartGame(Intent))
        {
            OnClickStartGame();
        }
    }

    // shortcut บน home screen: ถ้า launcher ยังอยู่ (singleInstance) ระบบส่ง intent มาทางนี้แทน OnCreate
    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        if (intent is not null && AdbExtraTool.ConsumeIsClickStartGame(intent))
            OnClickStartGame();
    }

    // เปิดจากไอคอน = session ใหม่: ถ้า process นี้เคยรันเกมมาแล้ว (กด Home/recents ไม่ผ่าน OnCreate)
    // ต้องฆ่า process ทิ้งให้ระบบเปิด launcher ใหม่ เพราะ SMAPI/Stardew static state init ซ้ำใน process เดิมไม่ได้
    static void RestartAppProcess()
    {
        Android.OS.Process.KillProcess(Android.OS.Process.MyPid());
    }

    private static bool AssetGameVerify()
    {
        try
        {
        }
        catch (Exception ex)
        {
            ToastNotifyTool.Notify("err;" + ex);
            return false;
        }

        return true;
    }

    private void AssertRequirement()
    {
        //check if 32bit not support
        if (IsDeviceSupport is false)
        {
            ToastNotifyTool.Notify("Not support on device 32bit");
            Finish();
            return;
        }
    }

    public const int HomeId = 1;
    public const int ModManagerId = 2;
    public const int LogPageId = 3;
    public const int SettingsPageId = 5;
    public const int SaveManagerId = 6;

    /// <summary>ชื่อหน้าปัจจุบัน (ใช้โดย McpDebugReceiver/GetState)</summary>
    public string CurrentPageName { get; private set; } = "home";

    private FrameLayout _container = null!;
    private View _homePage;
    private ModManagerPage _modPage;
    private SaveManagerPage _savePage;
    private LogPage _logPage;
    private SettingsPage _settingsPage;
    private ModJsonEditorPage _jsonEditorPage;
    private LinearLayout _nav = null!;
    private LinearLayout _navContainer = null!;
    private int _jsonBottomInset;
    private readonly List<(int Id, ImageView Icon, TextView Label)> _navItems = new();
    // static เพื่อคงแท็บเดิมหลัง Recreate ตอนสลับธีม
    private static int _selectedNavId = HomeId;

    private void SetupLauncherPage()
    {
        _container = new FrameLayout(this);
        _container.LayoutParameters = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f);

        // สร้างหน้าตอนเปิดแท็บครั้งแรก (ดู EnsurePage) — startup จึงสร้างแค่หน้าที่แสดงอยู่

        // Bottom navigation ทำเองแบบ compact (M3 BottomNavigationView ล็อก minHeight 80dp
        // และเหลือแถบว่างใต้ label ที่ปรับไม่ได้)
        _nav = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _nav.SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.NavBarBackgroundHex));
        _nav.SetPadding(0, UI.Dp(this, 4), 0, UI.Dp(this, 4));
        AddNavItem(HomeId, Resource.Drawable.ic_nav_home, L10nTool.T("Home"));
        AddNavItem(ModManagerId, Resource.Drawable.ic_nav_mods, L10nTool.T("Mods"));
        AddNavItem(LogPageId, Resource.Drawable.ic_nav_log, L10nTool.T("Log"));
        AddNavItem(SaveManagerId, Resource.Drawable.ic_nav_save, L10nTool.T("Saves"));
        AddNavItem(SettingsPageId, Resource.Drawable.ic_nav_settings, L10nTool.T("Settings"));

        // เส้นคั่นบาง ๆ ระหว่าง content กับ bottom nav
        var navDivider = new View(this);
        navDivider.SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.DividerHex));
        _navContainer = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _navContainer.AddView(navDivider, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, UI.Dp(this, 1)));
        _navContainer.AddView(_nav);

        // Root: แนวตั้ง ใช้เต็มจอ สีเดียวกับ header เพื่อให้แถบ status bar ด้านบนกลมกลืน
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.HeaderBackgroundHex));
        root.LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent);

        root.AddView(_container);
        root.AddView(_navContainer);
        SetContentView(root);

        // Android 15 บังคับ edge-to-edge: แอปวาดทับ status/nav bar จึงต้องกิน inset เอง
        // ไม่งั้น bottom nav จมใต้ gesture bar บนเครื่องที่บังคับ (ต่างกันแต่ละ OS)
        if (Window is not null)
        {
            WindowCompat.SetDecorFitsSystemWindows(Window, false);
            ViewCompat.SetOnApplyWindowInsetsListener(root, new SystemBarInsetListener(
                this, root, _nav, UI.Dp(this, 4)));
        }

        // run first page
        SelectNavItem(_selectedNavId);
    }

    View EnsurePage(int itemId)
    {
        switch (itemId)
        {
            case HomeId:
                if (_homePage is null)
                {
                    _homePage = new HomePage(this);
                    AddPage(_homePage);
                }
                return _homePage;

            case ModManagerId:
                if (_modPage is null)
                {
                    _modPage = new ModManagerPage(this);
                    _modPage.OnModsLoaded = SyncLogModNames;
                    AddPage(_modPage);
                }
                return _modPage;

            case SaveManagerId:
                if (_savePage is null)
                {
                    _savePage = new SaveManagerPage(this);
                    AddPage(_savePage);
                }
                return _savePage;

            case LogPageId:
                if (_logPage is null)
                {
                    _logPage = new LogPage(this);
                    AddPage(_logPage);
                }
                return _logPage;

            case SettingsPageId:
                if (_settingsPage is null)
                {
                    _settingsPage = new SettingsPage(this);
                    AddPage(_settingsPage);
                }
                return _settingsPage;

            default:
                return null;
        }
    }

    ModJsonEditorPage EnsureJsonEditorPage()
    {
        if (_jsonEditorPage is null)
        {
            _jsonEditorPage = new ModJsonEditorPage(this)
            {
                Visibility = ViewStates.Gone
            };
            _jsonEditorPage.SetPadding(0, 0, 0, _jsonBottomInset);
            _container.AddView(_jsonEditorPage);
        }
        return _jsonEditorPage;
    }

    void AddPage(View page)
    {
        page.Visibility = ViewStates.Gone;
        var lp = page.LayoutParameters ?? new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);

        // sub-page (json editor) ต้องอยู่ตัวสุดท้ายเสมอเพื่อวาดทับหน้าอื่น
        int jsonIndex = _jsonEditorPage is null ? -1 : _container.IndexOfChild(_jsonEditorPage);
        if (jsonIndex >= 0)
            _container.AddView(page, jsonIndex, lp);
        else
            _container.AddView(page, lp);
    }

    void SyncLogModNames()
    {
        if (_logPage is not null && _modPage is not null)
            _logPage.SetModNames(_modPage.GetModNames());
    }

    /// <summary>กัน bottom nav จมใต้ system nav bar และดัน content พ้น status bar</summary>
    sealed class SystemBarInsetListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        readonly LauncherActivity _activity;
        readonly View _root;
        readonly LinearLayout _nav;
        readonly int _navPad;

        public SystemBarInsetListener(LauncherActivity activity, View root, LinearLayout nav, int navPad)
        {
            _activity = activity;
            _root = root;
            _nav = nav;
            _navPad = navPad;
        }

        public WindowInsetsCompat OnApplyWindowInsets(View v, WindowInsetsCompat insets)
        {
            var bars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars());
            _root.SetPadding(0, bars.Top, 0, 0);
            _nav.SetPadding(0, _navPad, 0, _navPad + bars.Bottom);
            // sub-page ที่ซ่อน bottom nav ต้องกันระยะ nav bar เอง
            _activity._jsonBottomInset = bars.Bottom;
            _activity._jsonEditorPage?.SetPadding(0, 0, 0, bars.Bottom);
            return insets;
        }
    }

    void AddNavItem(int id, int iconRes, string label)
    {
        var item = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            Clickable = true,
            Focusable = true
        };
        item.SetGravity(GravityFlags.Center);
        item.SetPadding(0, UI.Dp(this, 4), 0, UI.Dp(this, 4));
        item.LayoutParameters = new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f);
        item.Background = UI.CreateRippleDrawable(this, null, LauncherTheme.ChipRadiusDp);

        var icon = new ImageView(this);
        icon.SetImageResource(iconRes);
        icon.LayoutParameters = new LinearLayout.LayoutParams(
            UI.Dp(this, 22), UI.Dp(this, 22));
        item.AddView(icon);

        var text = new TextView(this) { Text = label, Gravity = GravityFlags.Center };
        text.SetTextSize(ComplexUnitType.Sp, 12);
        text.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        text.SetPadding(0, UI.Dp(this, 2), 0, 0);
        item.AddView(text);

        item.Click += (s, e) => SelectNavItem(id);

        _nav.AddView(item);
        _navItems.Add((id, icon, text));
    }

    /// <summary>ไฮไลต์ tab ที่เลือก + สลับหน้า</summary>
    void SelectNavItem(int id)
    {
        _selectedNavId = id;
        var selected = LauncherTheme.Parse(LauncherTheme.AccentHex);
        var normal = LauncherTheme.Parse(LauncherTheme.NavInactiveHex);

        foreach (var (itemId, icon, label) in _navItems)
        {
            var color = itemId == id ? selected : normal;
            icon.SetColorFilter(color);
            label.SetTextColor(color);
        }

        ShowPage(id);
    }

    private void ShowPage(int itemId)
    {
        if (_jsonEditorPage is not null)
            _jsonEditorPage.Visibility = ViewStates.Gone;
        _navContainer.Visibility = ViewStates.Visible;

        EnsurePage(itemId);
        SetPageVisibility(_homePage, itemId == HomeId);
        SetPageVisibility(_modPage, itemId == ModManagerId);
        SetPageVisibility(_savePage, itemId == SaveManagerId);
        SetPageVisibility(_logPage, itemId == LogPageId);
        SetPageVisibility(_settingsPage, itemId == SettingsPageId);

        if (itemId == LogPageId)
            _logPage.Reload();

        // manifest.json แก้ได้จาก Edit manifest.json — ต้องอ่านชื่อ/version ใหม่ทุกครั้งที่กลับมาแท็บ Mods
        if (itemId == ModManagerId)
            _modPage.Refresh();

        // save ถูกเพิ่ม/ลบจากนอกแอปได้ — อ่านใหม่ทุกครั้งที่เข้าแท็บ
        if (itemId == SaveManagerId)
            _savePage.Refresh();

        CurrentPageName = itemId switch
        {
            ModManagerId => "mods",
            SaveManagerId => "saves",
            LogPageId => "log",
            SettingsPageId => "settings",
            _ => "home",
        };
    }

    static void SetPageVisibility(View page, bool visible)
    {
        if (page is not null)
            page.Visibility = visible ? ViewStates.Visible : ViewStates.Gone;
    }

    /// <summary>นำทางไปหน้าที่กำหนด (ใช้โดย McpDebugReceiver) — ต้องเรียกบน main thread</summary>
    public void NavigateTo(int itemId)
    {
        if (_selectedNavId == itemId)
            ShowPage(itemId);
        else
            SelectNavItem(itemId);
    }

    /// <summary>ชื่อม็อดที่ติดตั้งอยู่ (ให้หน้า Log เอาไป highlight)</summary>
    public IReadOnlyList<string> InstalledModNames
    {
        get
        {
            var modPage = (ModManagerPage)EnsurePage(ModManagerId);
            modPage.EnsureLoaded();
            return modPage.GetModNames();
        }
    }

    /// <summary>ไปหน้า Mods แล้วเลื่อนไปที่ mod ที่ชื่อตรงกัน (ใช้เมื่อกดชื่อม็อดใน log)</summary>
    public void OpenMod(string modName)
    {
        NavigateTo(ModManagerId);
        _modPage?.ScrollToMod(modName);
    }

    /// <summary>เปิดหน้าแก้ JSON ของ mod (sub-page ของแท็บ Mods)</summary>
    public void ShowModJsonEditor(ModInfo mod)
    {
        ShowJsonEditorPage();
        EnsureJsonEditorPage().Open(mod);
    }

    /// <summary>เปิด editor ของไฟล์ JSON ตาม path ตรง ๆ (ใช้โดย McpDebugReceiver)</summary>
    public bool ShowJsonFileEditor(string filePath)
    {
        if (!EnsureJsonEditorPage().OpenFile(filePath))
            return false;

        ShowJsonEditorPage();
        return true;
    }

    void ShowJsonEditorPage()
    {
        SelectNavItem(ModManagerId);
        var jsonEditor = EnsureJsonEditorPage();
        if (_modPage is not null)
            _modPage.Visibility = ViewStates.Gone;
        jsonEditor.Visibility = ViewStates.Visible;
        _navContainer.Visibility = ViewStates.Gone;
        CurrentPageName = "mod-config";
    }

    public override void OnBackPressed()
    {
        if (_jsonEditorPage is not null && _jsonEditorPage.Visibility == ViewStates.Visible)
        {
            if (_jsonEditorPage.HandleBack())
                return;

            // อยู่โหมด list แล้ว → กลับแท็บ Mods
            SelectNavItem(_selectedNavId);
            return;
        }

        base.OnBackPressed();
    }

    public void OnClickStartGame()
    {
        Console.WriteLine("On click start game");
        LaunchGameActivity(this);
        Console.WriteLine("done continue UI runner");
    }

    public static void LaunchGameActivity(Activity launcherActivity)
    {
        // cache hit: ไฟล์เกมพร้อมและไม่ต้อง clone → เริ่มเกมทันทีโดยไม่โชว์ busy dialog
        if (TaskTool.IsBusy is false
            && GameApkTool.IsGameVersionSupport
            && SMAPIInstaller.IsSupportedVersion
            && GameCloner.IsCloneRequired() is false)
        {
            try
            {
                GameCloner.LoadCachedAssemblies();
                StartSMAPIActivity(launcherActivity);
                return;
            }
            catch (Exception ex)
            {
                Console.WriteLine("cached launch failed, falling back to task flow: " + ex);
            }
        }

        TaskTool.Run(launcherActivity, async () =>
        {
            LaunchGameActivityInternal(launcherActivity);
        });
    }

    static void LaunchGameActivityInternal(Activity launcherActivity)
    {
        try
        {
            TaskTool.NewLine("Checking game version");
            if (GameApkTool.IsGameVersionSupport is false)
            {
                TaskTool.Fail(L10nTool.T("Game version ") + GameApkTool.CurrentGameVersion
                    + L10nTool.T(" is not supported. Please update Stardew Valley."));
                return;
            }

            TaskTool.NewLine("Checking SMAPI installation");
            if (SMAPIInstaller.IsInstalled is false)
            {
                TaskTool.Fail(L10nTool.T("SMAPI is not installed. Install SMAPI from the SMAPI card first."));
                return;
            }

            if (SMAPIInstaller.IsSupportedVersion is false)
            {
                TaskTool.Fail("SMAPI " + SMAPIInstaller.MinimumRequiredVersion
                    + " or newer is required (installed: " + SMAPIInstaller.GetCurrentVersionDisplay()
                    + "). Update SMAPI from the SMAPI card first.");
                return;
            }

            GameCloner.Setup();

            TaskTool.NewLine("Launching game...");
            StartSMAPIActivity(launcherActivity);
        }
        catch (Exception ex)
        {
            TaskTool.Fail(ex.Message);
        }
    }
    //prevent Load Game Assembly in scope function LaunchGameActivityInternal()
    static void StartSMAPIActivity(Activity launcherActivity)
    {
        var intent = new Intent(launcherActivity, typeof(SMAPIActivity));
        //ไม่ใช้ ClearTask: ถ้าเกมยังอยู่ใน background การสร้าง activity ใหม่ใน process เดิม
        //ทำให้ SMAPI init รอบสองพัง (ItemRegistry duplicate) แล้วจอขาว — ปล่อยให้ SingleInstance resume แทน
        intent.AddFlags(ActivityFlags.NewTask);
        launcherActivity.StartActivity(intent);
        launcherActivity.Finish();
    }

}