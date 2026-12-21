using Android.App;
using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using Launcher.Tool;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Xamarin.Essentials;
using Orientation = Android.Widget.Orientation;
using SwitchCompat = AndroidX.AppCompat.Widget.SwitchCompat;

namespace Launcher.UI.Pages;

/// <summary>
/// หน้า Settings: ธีมของ launcher (dark / christmas) และทิศทางหน้าจอ
/// แต่ละค่าเป็น select field: หัวข้อด้านบน + กล่องค่าที่กดแล้วเปิด list ให้เลือก
/// เปลี่ยนธีมแล้ว recreate activity เพื่อให้ทุกหน้าใช้สีใหม่
/// </summary>
internal sealed class SettingsPage : LinearLayout
{
    readonly SwitchCompat _smapiNoMods;
    readonly SwitchCompat _smapiAdb;
    readonly SwitchCompat _smapiSkipIntro;
    readonly SwitchCompat _smapiRewriteCacheEnabled;
    readonly TextView _smapiStatus;
    bool _updatingSmapiToggles;
    int _smapiRefreshToken;

    public SettingsPage(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent);

        AddView(new PageHeader(context, L10nTool.T("Settings")), new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));

        var body = new LinearLayout(context) { Orientation = Orientation.Vertical };
        body.SetPadding(UI.Dp(context, 16), UI.Dp(context, 12),
                        UI.Dp(context, 16), UI.Dp(context, 16));

        var scroll = new ScrollView(context) { FillViewport = false };
        scroll.AddView(body, new ScrollView.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));
        AddView(scroll, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        // The language list lives in L10nTool.Languages so the picker cannot drift from the table
        var languages = L10nTool.Languages;
        int langIndex = 0;
        for (int i = 0; i < languages.Length; i++)
        {
            if (languages[i].Code == L10nTool.Current)
            {
                langIndex = i;
                break;
            }
        }
        var langNames = new string[languages.Length];
        for (int i = 0; i < languages.Length; i++)
            langNames[i] = languages[i].Name;

        body.AddView(CreateSelectField(context, L10nTool.T("Language"),
            langNames,
            langIndex,
            index =>
            {
                L10nTool.Set(languages[index].Code);
                ActivityTool.CurrentActivity?.Recreate();
            }),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        body.AddView(CreateSelectField(context, L10nTool.T("Theme"),
            [L10nTool.T("Dark"), L10nTool.T("Christmas")],
            LauncherTheme.CurrentName == LauncherTheme.ChristmasName ? 1 : 0,
            index => ApplyTheme(context, index == 1 ? LauncherTheme.ChristmasName : LauncherTheme.DarkName)),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });

        body.AddView(CreateSelectField(context, L10nTool.T("Screen Orientation"),
            [L10nTool.T("Auto"), L10nTool.T("Portrait"), L10nTool.T("Landscape")],
            LauncherOrientation.Current,
            index => ApplyOrientation(context, index)),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });

        body.AddView(CreateActionField(context, L10nTool.T("Play Game Shortcut"),
            L10nTool.T("Add to Home Screen"),
            () => ShortcutTool.RequestPlayGameShortcut(context)),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });

        body.AddView(CreateActionField(context, L10nTool.T("Install Debug Log"),
            L10nTool.T("View Log"),
            () => InstallDebug.ShowDialog()),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });

        var smapiHeader = new TextView(context) { Text = "SMAPI Settings" };
        smapiHeader.SetTextSize(ComplexUnitType.Sp, 17);
        smapiHeader.SetTextColor(LauncherTheme.Parse(LauncherTheme.CardTitleHex));
        smapiHeader.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        smapiHeader.SetPadding(UI.Dp(context, 4), 0, 0, UI.Dp(context, 4));
        body.AddView(smapiHeader, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        { TopMargin = UI.Dp(context, 16) });

        var smapiNote = new TextView(context)
        {
            Text = "Developer settings. If you are not a developer, do not edit these options."
        };
        smapiNote.SetTextSize(ComplexUnitType.Sp, 12);
        smapiNote.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        smapiNote.SetPadding(UI.Dp(context, 4), 0, 0, 0);
        body.AddView(smapiNote, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        { TopMargin = UI.Dp(context, 4) });

        body.AddView(CreateToggleField(context, "Disable All Mods", out _smapiNoMods),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });
        body.AddView(CreateToggleField(context, "ADB Integration", out _smapiAdb),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });
        body.AddView(CreateToggleField(context, "Skip Intro", out _smapiSkipIntro),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });
        body.AddView(CreateToggleField(context, "Rewrite Cache", out _smapiRewriteCacheEnabled),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 8) });

        _smapiStatus = new TextView(context);
        _smapiStatus.SetTextSize(ComplexUnitType.Sp, 13);
        _smapiStatus.SetTextColor(LauncherTheme.Parse(LauncherTheme.StatusErrorTextHex));
        _smapiStatus.SetPadding(UI.Dp(context, 4), 0, 0, 0);
        _smapiStatus.Visibility = ViewStates.Gone;
        body.AddView(_smapiStatus, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        { TopMargin = UI.Dp(context, 8) });

        _smapiNoMods.CheckedChange += (s, e) => SaveSmapiToggle(_smapiNoMods, e.IsChecked,
            (settings, value) => settings["NoMods"] = value);
        _smapiAdb.CheckedChange += (s, e) => SaveSmapiToggle(_smapiAdb, e.IsChecked,
            (settings, value) => settings["Adb"] = value);
        _smapiSkipIntro.CheckedChange += (s, e) => SaveSmapiToggle(_smapiSkipIntro, e.IsChecked,
            (settings, value) => settings["SkipIntro"] = value);
        _smapiRewriteCacheEnabled.CheckedChange += (s, e) => SaveSmapiToggle(_smapiRewriteCacheEnabled, e.IsChecked,
            (settings, value) =>
            {
                if (settings["RewriteCache"] is not JObject rewriteCache)
                {
                    rewriteCache = new JObject();
                    settings["RewriteCache"] = rewriteCache;
                }
                rewriteCache["Enabled"] = value;
            });

        RefreshSmapiFields();

        body.AddView(new SocialSection(context),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 16) });
    }

    /// <summary>โครง field แบบสองชั้น: หัวข้อด้านบน + กล่องแถวที่กดได้ (ใช้ร่วมกันทั้ง select และ action)</summary>
    static LinearLayout CreateFieldShell(Context context, string title, out LinearLayout box)
    {
        var field = new LinearLayout(context) { Orientation = Orientation.Vertical };

        var titleView = new TextView(context) { Text = title };
        titleView.SetTextSize(ComplexUnitType.Sp, 13);
        titleView.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        titleView.SetPadding(UI.Dp(context, 4), 0, 0, UI.Dp(context, 4));
        field.AddView(titleView);

        box = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        box.SetGravity(GravityFlags.CenterVertical);
        box.SetPadding(UI.Dp(context, 10), 0, UI.Dp(context, 8), 0);
        box.Clickable = true;
        box.Focusable = true;
        box.Background = UI.CreateRippleDrawable(context,
            LauncherTheme.CardBackgroundHex,
            LauncherTheme.ChipRadiusDp,
            LauncherTheme.DividerHex);
        field.AddView(box, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, UI.Dp(context, 48)));
        return field;
    }

    protected override void OnVisibilityChanged(View changedView, ViewStates visibility)
    {
        base.OnVisibilityChanged(changedView, visibility);
        if (changedView == this && visibility == ViewStates.Visible)
            RefreshSmapiFields();
    }

    static string SmapiSettingsPath => System.IO.Path.Combine(
        FileTool.ExternalFilesDir, ".smapi", "settings.json");

    /// <summary>อ่านค่าจาก files/.smapi/settings.json (ไฟล์มาจาก zip install หรือถูกสร้างโดย SMAPI ตอนเริ่มเกมครั้งแรก)</summary>
    void RefreshSmapiFields()
    {
        int token = ++_smapiRefreshToken;

        Task.Run(() =>
        {
            bool available = false;
            bool noMods = false;
            bool adb = false;
            bool skipIntro = false;
            bool rewriteCacheEnabled = true;
            string error = null;
            string path = SmapiSettingsPath;
            try
            {
                if (!File.Exists(path))
                    throw new FileNotFoundException(path);
                var settings = JObject.Parse(File.ReadAllText(path));
                noMods = settings.Value<bool?>("NoMods") ?? false;
                adb = settings.Value<bool?>("Adb") ?? false;
                skipIntro = settings.Value<bool?>("SkipIntro") ?? false;
                var rewriteCache = settings["RewriteCache"] as JObject;
                rewriteCacheEnabled = rewriteCache?.Value<bool?>("Enabled") ?? true;
                available = true;
            }
            catch (Exception ex)
            {
                // missing or invalid settings.json: disable toggles until the zip install or SMAPI creates it
                error = ex is FileNotFoundException
                    ? "SMAPI settings unavailable: settings.json not found."
                    : "SMAPI settings unavailable: settings.json could not be read.";
            }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (token != _smapiRefreshToken)
                    return;

                _updatingSmapiToggles = true;
                try
                {
                    _smapiNoMods.Checked = available && noMods;
                    _smapiAdb.Checked = available && adb;
                    _smapiSkipIntro.Checked = available && skipIntro;
                    _smapiRewriteCacheEnabled.Checked = available && rewriteCacheEnabled;
                }
                finally
                {
                    _updatingSmapiToggles = false;
                }

                _smapiNoMods.Enabled = available;
                _smapiAdb.Enabled = available;
                _smapiSkipIntro.Enabled = available;
                _smapiRewriteCacheEnabled.Enabled = available;
                _smapiNoMods.Alpha = available ? 1f : 0.4f;
                _smapiAdb.Alpha = available ? 1f : 0.4f;
                _smapiSkipIntro.Alpha = available ? 1f : 0.4f;
                _smapiRewriteCacheEnabled.Alpha = available ? 1f : 0.4f;

                _smapiStatus.Text = error ?? "";
                _smapiStatus.Visibility = available ? ViewStates.Gone : ViewStates.Visible;
            });
        });
    }

    void SaveSmapiToggle(SwitchCompat toggle, bool value, Action<JObject, bool> update)
    {
        if (_updatingSmapiToggles)
            return;

        // toggle ที่ผู้ใช้เพิ่งแก้ชนะผล refresh ที่ยังโหลดค้างอยู่
        _smapiRefreshToken++;

        try
        {
            string path = SmapiSettingsPath;
            var settings = JObject.Parse(File.ReadAllText(path));
            update(settings, value);
            string tempPath = path + ".tmp";
            File.WriteAllText(tempPath, settings.ToString(Formatting.Indented));
            File.Move(tempPath, path, overwrite: true);
            return;
        }
        catch
        {
            // fall through: revert the toggle and tell the user
        }

        _updatingSmapiToggles = true;
        toggle.Checked = !value;
        _updatingSmapiToggles = false;
        Toast.MakeText(Context, "Failed to save SMAPI settings", ToastLength.Short)?.Show();
    }

    /// <summary>แถวเดียว: ชื่อ setting ทางซ้าย + toggle ทางขวา</summary>
    static LinearLayout CreateToggleField(Context context, string title, out SwitchCompat toggle)
    {
        var box = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        box.SetGravity(GravityFlags.CenterVertical);
        box.SetPadding(UI.Dp(context, 10), 0, UI.Dp(context, 6), 0);
        box.Clickable = true;
        box.Focusable = true;
        box.Background = UI.CreateRippleDrawable(context,
            LauncherTheme.CardBackgroundHex,
            LauncherTheme.ChipRadiusDp,
            LauncherTheme.DividerHex);
        box.LayoutParameters = new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, UI.Dp(context, 52));

        var titleView = new TextView(context) { Text = title };
        titleView.SetTextSize(ComplexUnitType.Sp, 15);
        titleView.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        titleView.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        box.AddView(titleView, new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f));

        var toggleView = new SwitchCompat(context);
        toggleView.ThumbTintList = TintStates(LauncherTheme.AccentHex, LauncherTheme.TextSecondaryHex);
        toggleView.TrackTintList = TintStates(LauncherTheme.StatusOkBackgroundHex,
                                              LauncherTheme.SurfaceVariantHex);
        box.AddView(toggleView, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));

        box.Click += (s, e) =>
        {
            if (toggleView.Enabled)
                toggleView.Toggle();
        };
        toggle = toggleView;
        return box;
    }

    static ColorStateList TintStates(string checkedHex, string normalHex) =>
        new(
            new[] { new[] { Android.Resource.Attribute.StateChecked }, new int[0] },
            new[]
            {
                LauncherTheme.Parse(checkedHex).ToArgb(),
                LauncherTheme.Parse(normalHex).ToArgb(),
            });

    /// <summary>แถวกดได้ที่ทำงานทันที (ไม่ใช่เลือกค่า) — เช่น "Add to Home Screen"</summary>
    static LinearLayout CreateActionField(Context context, string title,
        string actionText, Action onClick)
    {
        var field = CreateFieldShell(context, title, out var box);

        var actionView = new TextView(context) { Text = actionText };
        actionView.SetTextSize(ComplexUnitType.Sp, 15);
        actionView.SetTextColor(LauncherTheme.Parse(LauncherTheme.AccentHex));
        actionView.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        box.AddView(actionView, new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f));

        var chevron = new TextView(context) { Text = "›" };
        chevron.SetTextSize(ComplexUnitType.Sp, 15);
        chevron.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        chevron.SetPadding(UI.Dp(context, 8), 0, 0, 0);
        box.AddView(chevron);

        box.Click += (s, e) => onClick();
        return field;
    }

    static LinearLayout CreateSelectField(Context context, string title,
        string[] items, int selectedIndex, Action<int> onSelected)
    {
        var field = CreateFieldShell(context, title, out var box);
        int selected = selectedIndex;

        var valueView = new TextView(context) { Text = items[selected] };
        valueView.SetTextSize(ComplexUnitType.Sp, 15);
        valueView.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        valueView.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        box.AddView(valueView, new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f));

        var chevron = new TextView(context) { Text = "▾" };
        chevron.SetTextSize(ComplexUnitType.Sp, 15);
        chevron.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        chevron.SetPadding(UI.Dp(context, 8), 0, 0, 0);
        box.AddView(chevron);

        ListPopupWindow? popup = null;
        long dismissedAt = 0;

        void ShowPopup()
        {
            // tap นอก popup ปิดก่อน click จะถึง box: กันเปิดใหม่ทันทีในจังหวะเดียวกัน
            if (Environment.TickCount64 - dismissedAt < 300)
                return;

            if (popup != null && popup.IsShowing)
            {
                popup.Dismiss();
                return;
            }

            var options = new List<string>();
            var indices = new List<int>();
            for (int i = 0; i < items.Length; i++)
            {
                if (i == selected)
                    continue;
                options.Add(items[i]);
                indices.Add(i);
            }

            if (popup == null)
            {
                popup = new ListPopupWindow(context)
                {
                    AnchorView = box,
                    Width = box.Width,
                };
                popup.SetBackgroundDrawable(CreatePopupBackground(context));
                popup.DismissEvent += (s, e) => dismissedAt = Environment.TickCount64;
            }

            popup.SetAdapter(new DropdownAdapter(context, options.ToArray()));
            popup.SetOnItemClickListener(new ItemClickListener(position =>
            {
                popup.Dismiss();
                selected = indices[position];
                valueView.Text = items[selected];
                onSelected(selected);
            }));
            popup.Show();
        }

        box.Click += (s, e) => ShowPopup();
        return field;
    }

    //popup ใช้สีตามธีมปัจจุบัน (ListPopupWindow default สีดำจาก base theme)
    static Drawable CreatePopupBackground(Context context)
    {
        var background = new GradientDrawable();
        background.SetShape(ShapeType.Rectangle);
        background.SetCornerRadius(UI.Dp(context, LauncherTheme.ChipRadiusDp));
        background.SetColor(LauncherTheme.Parse(LauncherTheme.CardBackgroundHex));
        background.SetStroke(UI.Dp(context, 1), LauncherTheme.Parse(LauncherTheme.DividerHex));
        return background;
    }

    static void ApplyTheme(Context context, string themeName)    {
        if (LauncherTheme.CurrentName == themeName)
            return;

        LauncherTheme.Set(themeName);
        if (context is Activity activity)
            activity.Recreate();
    }

    static void ApplyOrientation(Context context, int value)
    {
        if (LauncherOrientation.Current == value)
            return;

        LauncherOrientation.Set(value);
        if (context is Activity activity)
            LauncherOrientation.Apply(activity);
    }

    sealed class ItemClickListener : Java.Lang.Object, AdapterView.IOnItemClickListener
    {
        readonly Action<int> _onClick;

        public ItemClickListener(Action<int> onClick) => _onClick = onClick;

        public void OnItemClick(AdapterView? parent, View? view, int position, long id)
            => _onClick(position);
    }

    /// <summary>แถวใน popup: สีตามธีมปัจจุบัน (ตัวที่เลือกไม่ขึ้นในลิสต์)</summary>
    sealed class DropdownAdapter : ArrayAdapter<string>
    {
        public DropdownAdapter(Context context, string[] items)
            : base(context, Android.Resource.Layout.SimpleListItem1, items)
        {
        }

        public override View GetView(int position, View? convertView, ViewGroup parent)
        {
            var context = Context!;
            var row = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetPadding(UI.Dp(context, 16), UI.Dp(context, 12),
                           UI.Dp(context, 16), UI.Dp(context, 12));
            row.Background = UI.CreateRippleDrawable(context, null, LauncherTheme.ChipRadiusDp);

            var text = new TextView(context) { Text = GetItem(position) };
            text.SetTextSize(ComplexUnitType.Sp, 15);
            text.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
            text.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
            row.AddView(text, new LinearLayout.LayoutParams(
                0, ViewGroup.LayoutParams.WrapContent, 1f));

            return row;
        }
    }
}
