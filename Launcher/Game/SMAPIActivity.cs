using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Text;
using Android.Util;
using Android.Views;
using AndroidX.Core.View;
using HarmonyLib;
using Java.Util;
using Microsoft.Xna.Framework;
using Launcher.Game;
using Launcher.Tool;
using StardewValley;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Launcher;

[Activity(
    Label = "@string/app_name",
    Icon = "@drawable/smapi_icon",
    Theme = "@style/Theme.Splash",
    AlwaysRetainTaskState = true,
    LaunchMode = LaunchMode.SingleInstance,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = (ConfigChanges.Keyboard
        | ConfigChanges.KeyboardHidden | ConfigChanges.Orientation
        | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize
        | ConfigChanges.UiMode))]
public class SMAPIActivity : AndroidGameActivity
{
    public static SMAPIActivity Instance { get; private set; }

    // Host contract members used by rewritten StardewValley.dll
    // (StardewGameRewriter retargets MainActivity references here)
    public bool IsDoingStorageMigration;
    private Action _callback;
    private bool _initialToolbarPaddingApplied;

    protected override void OnCreate(Bundle bundle)
    {
        // เกมรัน update/render บน dedicated thread; main thread ว่างสำหรับ lifecycle/input/overlay
        // และไม่โดน ANR ตอนโหลด mod/asset นาน ๆ
        RenderOnUIThread = false;
        ConfigureWindow();
        base.OnCreate(bundle);
        Console.WriteLine("SMAPIActivity.OnCreate() RenderOnUIThread=" + RenderOnUIThread);

        //activity ถูกสร้างซ้ำใน process ที่ init เกมไปแล้ว (เช่น "Don't keep activities")
        //init ซ้ำไม่ได้ ต้องฆ่า process ให้ระบบเปิด activity ใหม่ใน process สะอาด
        if (GameSession.HasStarted)
        {
            Console.WriteLine("process already initialized SMAPI, restarting");
            Android.OS.Process.KillProcess(Android.OS.Process.MyPid());
            return;
        }

        //init sdk
        Instance = this;
        ActivityTool.Init(this);

        //ready
        LaunchGame();
    }
    void LaunchGame()
    {
        Console.WriteLine("try launch game");
        GameSession.HasStarted = true;
        try
        {
            //ready to use all assemblies & references
            var harmony = new Harmony("Launcher");
            harmony.PatchAll();
            Console.WriteLine("harmony.PatchAll()");

            //Prepare Assemblies && fix bug
            GameAssemblyManager.LoadAssembly(GameAssemblyManager.StardewDllName);
            RenderThreadTool.Apply(harmony);

            //setup Activity
            Console.WriteLine("try integrate main activity");
            IntegrateStardewMainActivity();

            //ready
            Console.WriteLine("Stardew Activity Ready");
            //fix load lib
            NativeLibManager.Loads();

            Stardew_OnCreate();
        }
        catch (Exception ex)
        {
            ErrorDialogTool.Show(ex);
        }
    }
    void IntegrateStardewMainActivity()
    {
        Console.WriteLine("MainActivity.instance is unused; rewritten game IL calls SMAPIActivity.Instance");
    }

    //override method
    void Stardew_OnCreate()
    {
        Log.It("MainActivity.OnCreate");
        CheckAppPermissions();
    }

    // window flags must be applied before super.OnCreate(), like the official MainActivity
    void ConfigureWindow()
    {
        RequestWindowFeature(WindowFeatures.NoTitle);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R)
        {
            Window!.Attributes!.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.Always;
        }
        else if (Build.VERSION.SdkInt >= BuildVersionCodes.P)
        {
            Window!.Attributes!.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
        }
        Window!.SetFlags(WindowManagerFlags.Fullscreen, WindowManagerFlags.Fullscreen);
        Window!.SetFlags(WindowManagerFlags.KeepScreenOn, WindowManagerFlags.KeepScreenOn);
        WindowCompat.SetDecorFitsSystemWindows(Window, false);
    }

    //Start Instance Game
    void OnCreatePartTwo()
    {
        Log.It("MainActivity.OnCreatePartTwo");
        SetupDisplaySettings();
        SetPaddingForMenus();

        var err = StartGameWithSMAPI();
        if (err != null)
        {
            ToastNotifyTool.Notify("error try run SMAPI: " + err.ToString());
            ErrorDialogTool.Show(err);
        }
    }

    Game1 _game1 => Game1.game1;
    protected override void OnResume()
    {
        Log.It("MainActivity.OnResume");
        base.OnResume();
        var game = _game1;
        if (game != null)
        {
            // game state belongs to MonoGame's dedicated update thread
            InvokeOnGameThread(() => game.OnAppResume());
        }

        RequestedOrientation = ScreenOrientation.SensorLandscape;
        SetImmersive();
    }
    protected override void OnPause()
    {
        Log.It("MainActivity.OnPause");
        base.OnPause();

        // Mirror OnResume: game state belongs to MonoGame's dedicated update thread. Dispatching
        // avoids racing the game loop if base.OnPause() couldn't stop the thread synchronously.
        var game = _game1;
        if (game != null)
        {
            InvokeOnGameThread(() => game.OnAppPause());

            // emergencyBackup() can run a full save; keep it off the UI thread (SMAPI disables
            // it on Android, but the patch only applies when some mods are loaded).
            InvokeOnGameThread(Game1.emergencyBackup);
        }
    }
    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus)
        {
            RequestedOrientation = ScreenOrientation.SensorLandscape;
            SetImmersive();
        }
    }

    void SetImmersive()
    {
        if (Window?.DecorView is null)
            return;

        WindowCompat.SetDecorFitsSystemWindows(Window, false);
        var controller = WindowCompat.GetInsetsController(Window, Window.DecorView);
        controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
        controller.Hide(WindowInsetsCompat.Type.SystemBars());
    }
    public bool CheckStorageMigration()
    {
        Console.WriteLine("Bypass Farm Migration");
        return false;
    }

    public void PromptForPermissionsIfNecessary(Action callback = null)
    {
        Log.It("SMAPIActivity.PromptForPermissionsIfNecessary...");
        if (HasPermissions)
        {
            if (callback != null)
            {
                Log.It("SMAPIActivity.PromptForPermissionsIfNecessary has permissions, calling callback");
                callback();
            }
            return;
        }

        Log.It("SMAPIActivity.PromptForPermissionsIfNecessary doesn't have permissions, prompt for them");
        _callback = callback;
        RunOnUi(PromptForPermissionsWithReasonFirst);
    }

    public void ShowDiskFullDialogue()
    {
        if (!IsOnUiThread())
        {
            RunOnUiThread(ShowDiskFullDialogue);
            return;
        }

        Log.It("SMAPIActivity.ShowDiskFullDialogue");
        string message = "Disk full. You need to free up some space to continue.";
        if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.de)
        {
            message = "Festplatte voll. Sie müssen etwas Platz schaffen, um fortzufahren.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.es)
        {
            message = "Disco lleno. Necesitas liberar algo de espacio para continuar.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.fr)
        {
            message = "Disque plein. Vous devez libérer de l'espace pour continuer.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.hu)
        {
            message = "Megtelt a lemez. Szüksége van egy kis hely felszabadítására a folytatáshoz.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.it)
        {
            message = "Disco pieno. È necessario liberare spazio per continuare.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.ja)
        {
            message = "ディスクがいっぱいです。続行するにはスペースをいくらか解放する必要があります。";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.ko)
        {
            message = "디스크 꽉 참. 계속하려면 여유 공간을 확보해야합니다.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.pt)
        {
            message = "Disco cheio. Você precisa liberar algum espaço para continuar.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.ru)
        {
            message = "Диск полон. Вам нужно освободить место, чтобы продолжить.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.tr)
        {
            message = "Disk dolu. Devam etmek için biraz alan boşaltmanız gerekiyor.";
        }
        else if (LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.zh)
        {
            message = "存储空间已满，请释放一些存储空间再继续。";
        }
        AlertDialog.Builder builder = new AlertDialog.Builder(this);
        builder.SetMessage(message);
        builder.SetCancelable(false);
        builder.SetPositiveButton("OK", delegate
        {
        });
        Dialog dialog = builder.Create();
        if (!IsFinishing)
        {
            dialog.Show();
        }
    }

    private void OpenAppSettingsOnPhone()
    {
        Intent intent = new Intent();
        intent.SetAction("android.settings.APPLICATION_DETAILS_SETTINGS");
        var data = Android.Net.Uri.FromParts("package", PackageName, null);
        intent.SetData(data);
        StartActivity(intent);
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        Log.It("SMAPIActivity.OnRequestPermissionsResult requestCode:" + requestCode + " len:" + permissions.Length);
        if (permissions.Length == 0)
        {
            Log.It("SMAPIActivity.OnRequestPermissionsResult no permissions returned, RETURNING");
            return;
        }
        string languageCode = Locale.Default.Language.Substring(0, 2);
        int num = 0;
        if (requestCode == 0)
        {
            for (int i = 0; i < grantResults.Length; i++)
            {
                Log.It("SMAPIActivity.OnRequestPermissionsResult permission:" + permissions[i] + ", granted:" + grantResults[i]);
                if (grantResults[i] == Permission.Granted)
                {
                    num++;
                }
                else
                {
                    if (grantResults[i] != Permission.Denied)
                    {
                        continue;
                    }
                    Log.It("SMAPIActivity.OnRequestPermissionsResult PERMISSION " + permissions[i] + " DENIED!");
                    try
                    {
                        AlertDialog.Builder builder = new AlertDialog.Builder(this);
                        builder.SetCancelable(false);
                        if (ShouldShowRequestPermissionRationale(permissions[i]))
                        {
                            builder.SetMessage(PermissionMessageA(languageCode));
                            builder.SetPositiveButton(GetOKString(languageCode), delegate
                            {
                                Log.It("SMAPIActivity.OnRequestPermissionsResult PromptForPermissions D");
                                PromptForPermissions();
                            });
                        }
                        else
                        {
                            builder.SetMessage(PermissionMessageB(languageCode));
                            builder.SetPositiveButton(GetOKString(languageCode), delegate
                            {
                                OpenAppSettingsOnPhone();
                            });
                        }
                        Dialog dialog = builder.Create();
                        if (!IsFinishing)
                        {
                            dialog.Show();
                        }
                        return;
                    }
                    catch (Java.Lang.IllegalArgumentException)
                    {
                        Finish();
                        return;
                    }
                }
            }
        }
        if (num == permissions.Length)
        {
            if (_callback != null)
            {
                Log.It("SMAPIActivity.OnRequestPermissionsResult permissions granted, calling callback");
                Action callback = _callback;
                _callback = null;
                InvokeOnGameThread(callback);
                return;
            }
            Log.It("SMAPIActivity.OnRequestPermissionsResult " + num + "/" + permissions.Length + " granted, check for licence...");
            OnCreatePartTwo();
        }
    }

    public void LogPermissions()
    {
        Log.It("MainActivity.LogPermissions method PackageManager: , AccessNetworkState:" + PackageManager.CheckPermission("android.permission.ACCESS_NETWORK_STATE", PackageName).ToString() + ", AccessWifiState:" + PackageManager.CheckPermission("android.permission.ACCESS_WIFI_STATE", PackageName).ToString() + ", Internet:" + PackageManager.CheckPermission("android.permission.INTERNET", PackageName).ToString() + ", Vibrate:" + PackageManager.CheckPermission("android.permission.VIBRATE", PackageName));
        if (Build.VERSION.SdkInt >= BuildVersionCodes.M)
        {
            Log.It("MainActivity.LogPermissions: , AccessNetworkState:" + CheckSelfPermission("android.permission.ACCESS_NETWORK_STATE").ToString() + ", AccessWifiState:" + CheckSelfPermission("android.permission.ACCESS_WIFI_STATE").ToString() + ", Internet:" + CheckSelfPermission("android.permission.INTERNET").ToString() + ", Vibrate:" + CheckSelfPermission("android.permission.VIBRATE"));
        }
    }
    public bool HasPermissions
    {
        get
        {
            if (PackageManager.CheckPermission("android.permission.ACCESS_NETWORK_STATE", PackageName) == Permission.Granted
                && PackageManager.CheckPermission("android.permission.ACCESS_WIFI_STATE", PackageName) == Permission.Granted
                && PackageManager.CheckPermission("android.permission.INTERNET", PackageName) == Permission.Granted
                && PackageManager.CheckPermission("android.permission.VIBRATE", PackageName) == Permission.Granted)
            {
                return true;
            }
            return false;
        }
    }

    public void CheckAppPermissions()
    {
        LogPermissions();
        if (HasPermissions)
        {
            Log.It("MainActivity.CheckAppPermissions permissions already granted.");
            OnCreatePartTwo();
        }
        else
        {
            Log.It("MainActivity.CheckAppPermissions PromptForPermissions C");
            PromptForPermissionsWithReasonFirst();
        }
    }
    public static string PermissionMessageA(string languageCode)
    {
        return languageCode switch
        {
            "de" => "Du musst die Erlaubnis zum Lesen/Schreiben auf dem externen Speicher geben, um das Spiel zu speichern und Speicherstände auf andere Plattformen übertragen zu können. Bitte gib diese Genehmigung, um spielen zu können.",
            "es" => "Para guardar la partida y transferir partidas guardadas a y desde otras plataformas, se necesita permiso para leer/escribir en almacenamiento externo. Concede este permiso para poder jugar.",
            "ja" => "外部機器への読み込み/書き出しの許可が、ゲームのセーブデータの保存や他プラットフォームとの双方向のデータ移行実行に必要です。プレイを続けるには許可をしてください。",
            "pt" => "Para salvar o jogo e transferir jogos salvos entre plataformas é necessário permissão para ler/gravar em armazenamento externo. Forneça essa permissão para jogar.",
            "ru" => "Для сохранения игры и переноса сохранений с/на другие платформы нужно разрешение на чтение-запись на внешнюю память. Дайте разрешение, чтобы начать играть.",
            "ko" => "게임을 저장하려면 외부 저장공간에 대한 읽기/쓰기 권한이 필요합니다. 또한 저장 데이터 이전 기능을 허용해 다른 플랫폼에서 게임 진행상황을 가져올 때에도 권한이 필요합니다. 게임을 플레이하려면 권한을 허용해 주십시오.",
            "tr" => "Oyunu kaydetmek ve kayıtları platformlardan platformlara taşımak için harici depolamada okuma/yazma izni gereklidir. Lütfen oynayabilmek için izin verin.",
            "fr" => "Une autorisation de lecture / écriture sur un stockage externe est requise pour sauvegarder le jeu et vous permettre de transférer des sauvegardes vers et depuis d'autres plateformes. Veuillez donner l'autorisation afin de jouer.",
            "hu" => "A játék mentéséhez, és ahhoz, hogy a különböző platformok között hordozhasd a játékmentést, engedélyezned kell a külső tárhely olvasását/írását, Kérjük, a játékhoz engedélyezd ezeket.",
            "it" => "È necessaria l'autorizzazione a leggere/scrivere su un dispositivo di memorizzazione esterno per salvare la partita e per consentire di trasferire i salvataggi da e su altre piattaforme. Concedi l'autorizzazione per giocare.",
            "zh" => "《星露谷物语》请求获得授权用来保存游戏数据以及访问线上功能。",
            _ => "Read/write to external storage permission is required to save the game, and to allow to you transfer saves to and from other platforms. Please give permission in order to play.",
        };
    }
    public static string PermissionMessageB(string languageCode)
    {
        return languageCode switch
        {
            "de" => "Bitte geh in die Handy-Einstellungen > Apps > Stardew Valley > Berechtigungen und aktiviere den Speicher, um das Spiel zu spielen.",
            "es" => "En el teléfono, ve a Ajustes > Aplicaciones > Stardew Valley > Permisos y activa Almacenamiento para jugar al juego.",
            "ja" => "設定 > アプリ > スターデューバレー > 許可の順に開いていき、ストレージを有効にしてからゲームをプレイしましょう。",
            "pt" => "Acesse Configurar > Aplicativos > Stardew Valley > Permissões e ative Armazenamento para jogar.",
            "ru" => "Перейдите в меню Настройки > Приложения > Stardew Valley > Разрешения и дайте доступ к памяти, чтобы начать играть.",
            "ko" => "휴대전화의 설정 > 어플리케이션 > 스타듀 밸리 > 권한 에서 저장공간을 활성화한 뒤 게임을 플레이해 주십시오.",
            "tr" => "Lütfen oyunu oynayabilmek için telefonda Ayarlar > Uygulamalar > Stardew Valley > İzinler ve Depolamayı etkinleştir yapın.",
            "fr" => "Veuillez aller dans les Paramètres du téléphone> Applications> Stardew Valley> Autorisations, puis activez Stockage pour jouer.",
            "hu" => "Lépje be a telefonodon a Beállítások > Alkalmazások > Stardew Valley > Engedélyek menübe, majd engedélyezd a Tárhelyet a játékhoz.",
            "it" => "Nel telefono, vai su Impostazioni > Applicazioni > Stardew Valley > Autorizzazioni e attiva Memoria archiviazione per giocare.",
            "zh" => "可在“设置-权限隐私-按应用管理权限-星露谷物语”进行设置，并打开“电话”、“读取位置信息”、“存储”权限。",
            _ => "Please go into phone Settings > Apps > Stardew Valley > Permissions, and enable Storage to play the game.",
        };

    }
    public static string GetOKString(string languageCode)
    {
        return languageCode switch
        {
            "de" => "OK",
            "es" => "DE ACUERDO",
            "ja" => "OK",
            "pt" => "Está bem",
            "ru" => "Хорошо",
            "ko" => "승인",
            "tr" => "tamam",
            "fr" => "D'accord",
            "hu" => "rendben",
            "it" => "ok",
            "zh" => "确定",
            _ => "OK",
        };
    }

    private void PromptForPermissionsWithReasonFirst()
    {
        if (!IsOnUiThread())
        {
            RunOnUiThread(PromptForPermissionsWithReasonFirst);
            return;
        }

        Log.It("MainActivity.PromptForPermissionsWithReasonFirst...");
        if (!HasPermissions)
        {
            AlertDialog.Builder builder = new AlertDialog.Builder(this);
            string languageCode = Locale.Default.Language.Substring(0, 2);
            builder.SetMessage(PermissionMessageA(languageCode));
            builder.SetCancelable(false);
            builder.SetPositiveButton(GetOKString(languageCode), delegate
            {
                Log.It("MainActivity.PromptForPermissionsWithReasonFirst PromptForPermissions A");
                PromptForPermissions();
            });
            Dialog dialog = builder.Create();
            if (!IsFinishing)
            {
                dialog.Show();
            }
        }
        else
        {
            Log.It("MainActivity.PromptForPermissionsWithReasonFirst PromptForPermissions B");
            PromptForPermissions();
        }
    }
    private string[] requiredPermissions => [
        "android.permission.ACCESS_NETWORK_STATE", "android.permission.ACCESS_WIFI_STATE",
        "android.permission.INTERNET", "android.permission.VIBRATE"
    ];
    private string[] deniedPermissionsArray
    {
        get
        {
            List<string> list = new List<string>();
            string[] array = requiredPermissions;
            for (int i = 0; i < array.Length; i++)
            {
                if (PackageManager.CheckPermission(array[i], PackageName) != 0)
                {
                    list.Add(array[i]);
                }
            }
            return list.ToArray();
        }
    }
    public void PromptForPermissions()
    {
        if (!IsOnUiThread())
        {
            RunOnUiThread(PromptForPermissions);
            return;
        }

        Log.It("MainActivity.PromptForPermissions requesting permissions...deniedPermissionsArray:" + deniedPermissionsArray.Length);
        string[] array = deniedPermissionsArray;
        if (array.Length != 0)
        {
            Log.It("PromptForPermissions permissionsArray:" + array.Length);
            for (int i = 0; i < array.Length; i++)
            {
                Log.It("PromptForPermissions permissionsArray[" + i + "]: " + array[i]);
            }
            RequestPermissions(array, 0);
        }
    }

    static string GetSMAPIFilePath => Path.Combine(GameAssemblyManager.AssembliesDirPath, "StardewModdingAPI.dll");
    public Exception StartGameWithSMAPI()
    {
        Exception exOut = null;
        try
        {
            //setup patch game vanilla
            Log.Setup();

            var smapiFilePath = GetSMAPIFilePath;
            if (File.Exists(smapiFilePath) == false)
            {
                Console.WriteLine("error StardewModdingAPI.dll file not found");
                exOut = new Exception(string.Format("Error file: {0} not found", smapiFilePath));
            }

            var smapi = Assembly.LoadFrom(smapiFilePath);
            var programType = smapi.GetType("StardewModdingAPI.Program");
            var mainMethod = programType.GetMethod("Main", BindingFlags.Static | BindingFlags.Public);
            var args = new object[] { new string[] { } };
            mainMethod.Invoke(null, args);
        }
        catch (Exception err)
        {
            Console.WriteLine("failed start SMAPI");
            Console.WriteLine(err);
            exOut = err;
        }
        return exOut;
    }
    public void StartGameVanilla()
    {
        Console.WriteLine("try start game with vanilla");
        try
        {
            //setup game patch
            Log.Setup();

            //ready create instance game
            var gameRunner = new GameRunner();
            GameRunner.instance = gameRunner;
            SetContentView((View)GameRunner.instance.Services.GetService(typeof(View)));
            Console.WriteLine("done set content view");
            Console.WriteLine("try run Game Runner: " + GameRunner.instance);
            GameRunner.instance.Run();
            Console.WriteLine("done GameRunner.Run()");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }

    public int GetBuild()
    {
        Context context = Application.Context;
        PackageManager packageManager = context.PackageManager;
        PackageInfo packageInfo = packageManager.GetPackageInfo(context.PackageName, (PackageInfoFlags)0);
        return packageInfo.VersionCode;
    }
    public void SetPaddingForMenus()
    {
        Log.It("MainActivity.SetPaddingForMenus build:" + GetBuild());
        var decor = Window?.DecorView;
        if (decor is null)
            return;

        ViewCompat.SetOnApplyWindowInsetsListener(decor, new CutoutInsetListener(this));
        var current = ViewCompat.GetRootWindowInsets(decor);
        if (current is not null)
            ApplyCutoutInsets(current, allowFallback: true);
        else
            ApplyPaddingFallback();
        ViewCompat.RequestApplyInsets(decor);
    }

    void ApplyCutoutInsets(WindowInsetsCompat insets, bool allowFallback)
    {
        // Once the game loads options, the player's toolbar padding setting owns
        // toolbarPaddingX/xEdge; never override it (e.g. late insets after options load).
        if (_initialToolbarPaddingApplied || HasLoadedOptions())
        {
            DetachInsetsListener();
            return;
        }

        if (Build.VERSION.SdkInt >= BuildVersionCodes.P)
        {
            var cutout = insets.GetInsets(WindowInsetsCompat.Type.DisplayCutout());
            if (cutout.Left > 0 || cutout.Right > 0)
            {
                _initialToolbarPaddingApplied = true;
                int num = Math.Max(cutout.Left, cutout.Right);
                Game1.xEdge = Math.Min(90, num);
                Game1.toolbarPaddingX = num;
                Log.It("MainActivity.SetPaddingForMenus CUT OUT toolbarPaddingX:" + Game1.toolbarPaddingX + ", xEdge:" + Game1.xEdge);
                DetachInsetsListener();
                return;
            }
        }

        if (allowFallback)
        {
            _initialToolbarPaddingApplied = true;
            ApplyPaddingFallback();
        }

        // The listener was only a one-shot probe for the first insets delivery.
        DetachInsetsListener();
    }

    static bool HasLoadedOptions()
    {
        return Game1.game1?.instanceOptions != null;
    }

    void DetachInsetsListener()
    {
        if (Window?.DecorView is { } decor)
            ViewCompat.SetOnApplyWindowInsetsListener(decor, null);
    }

    void ApplyPaddingFallback()
    {
        DisplayMetrics displayMetrics = new DisplayMetrics();
        WindowManager.DefaultDisplay.GetRealMetrics(displayMetrics);
        if (displayMetrics.HeightPixels >= 1920 || displayMetrics.WidthPixels >= 1920)
        {
            Game1.xEdge = 20;
            Game1.toolbarPaddingX = 20;
        }
    }

    sealed class CutoutInsetListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        readonly SMAPIActivity _activity;

        public CutoutInsetListener(SMAPIActivity activity)
        {
            _activity = activity;
        }

        public WindowInsetsCompat OnApplyWindowInsets(View v, WindowInsetsCompat insets)
        {
            _activity.ApplyCutoutInsets(insets, allowFallback: false);
            return insets;
        }
    }

    static bool IsOnUiThread()
    {
        var looper = Looper.MyLooper();
        return looper != null && looper == Looper.MainLooper;
    }

    void RunOnUi(Action action)
    {
        if (IsOnUiThread())
            action();
        else
            RunOnUiThread(action);
    }

    static void InvokeOnGameThread(Action callback)
    {
        // Enqueue from the calling thread so callbacks preserve call order (OnPause ->
        // OnResume) and the UI thread never blocks waiting on the paused game thread.
        var task = new System.Threading.Tasks.Task(callback);
        var enqueue = FindSmapiType("StardewModdingAPI.Android.Threading.AsyncTaskDispatcher")
            ?.GetMethod("EnqueueMainThread", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null,
                new[] { typeof(System.Threading.Tasks.Task), typeof(string) }, null);
        if (enqueue is not null)
        {
            try
            {
                enqueue.Invoke(null, new object[] { task, null });
                return;
            }
            catch (Exception ex)
            {
                Console.WriteLine("InvokeOnGameThread enqueue failed: " + ex);
            }
        }

        // Fallback for older SMAPI without the queue API (fire-and-forget).
        var runOnMainThread = FindSmapiType("StardewModdingAPI.Android.Threading.MainThreadDispatcher")
            ?.GetMethod("RunOnMainThread", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Action), typeof(string) }, null);
        if (runOnMainThread is null)
        {
            Console.WriteLine("InvokeOnGameThread: MainThreadDispatcher not found; invoking inline");
            callback();
            return;
        }

        System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                runOnMainThread.Invoke(null, new object[] { callback, null });
            }
            catch (Exception ex)
            {
                Console.WriteLine("InvokeOnGameThread failed: " + ex);
            }
        });
    }

    static Type FindSmapiType(string fullName)
    {
        var type = Type.GetType(fullName + ", StardewModdingAPI", false);
        if (type is not null)
            return type;

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            type = assembly.GetType(fullName, false);
            if (type is not null)
                return type;
        }
        return null;
    }
    public static void SetupDisplaySettings()
    {
        var MobileDisplayType = typeof(MainActivity).Assembly.GetType("StardewValley.Mobile.MobileDisplay");
        MobileDisplayType.GetMethod("SetupDisplaySettings", BindingFlags.Static | BindingFlags.Public).Invoke(null, null);
    }
}
