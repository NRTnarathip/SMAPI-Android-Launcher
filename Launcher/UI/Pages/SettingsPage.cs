using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using Orientation = Android.Widget.Orientation;

namespace Launcher.UI.Pages;

/// <summary>
/// หน้า Settings: ธีมของ launcher (dark / christmas) และทิศทางหน้าจอ
/// แต่ละค่าเป็น select field: หัวข้อด้านบน + กล่องค่าที่กดแล้วเปิด list ให้เลือก
/// เปลี่ยนธีมแล้ว recreate activity เพื่อให้ทุกหน้าใช้สีใหม่
/// </summary>
internal sealed class SettingsPage : LinearLayout
{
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
        body.SetPadding(UI.Dp(context, 16), UI.Dp(context, 16),
                        UI.Dp(context, 16), UI.Dp(context, 24));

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
            { TopMargin = UI.Dp(context, 16) });

        body.AddView(CreateSelectField(context, L10nTool.T("Screen Orientation"),
            [L10nTool.T("Auto"), L10nTool.T("Portrait"), L10nTool.T("Landscape")],
            LauncherOrientation.Current,
            index => ApplyOrientation(context, index)),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 16) });

        body.AddView(CreateActionField(context, L10nTool.T("Play Game Shortcut"),
            L10nTool.T("Add to Home Screen"),
            () => ShortcutTool.RequestPlayGameShortcut(context)),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 16) });

        body.AddView(CreateActionField(context, L10nTool.T("Install Debug Log"),
            L10nTool.T("View Log"),
            () => InstallDebug.ShowDialog()),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 16) });

        body.AddView(new SocialSection(context),
            new LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
            { TopMargin = UI.Dp(context, 24) });
    }

    /// <summary>โครง field แบบสองชั้น: หัวข้อด้านบน + กล่องแถวที่กดได้ (ใช้ร่วมกันทั้ง select และ action)</summary>
    static LinearLayout CreateFieldShell(Context context, string title, out LinearLayout box)
    {
        var field = new LinearLayout(context) { Orientation = Orientation.Vertical };

        var titleView = new TextView(context) { Text = title };
        titleView.SetTextSize(ComplexUnitType.Sp, 13);
        titleView.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        titleView.SetPadding(UI.Dp(context, 4), 0, 0, UI.Dp(context, 6));
        field.AddView(titleView);

        box = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        box.SetGravity(GravityFlags.CenterVertical);
        box.SetPadding(UI.Dp(context, 16), 0, UI.Dp(context, 12), 0);
        box.Clickable = true;
        box.Focusable = true;
        box.Background = UI.CreateRippleDrawable(context,
            LauncherTheme.CardBackgroundHex,
            LauncherTheme.ChipRadiusDp,
            LauncherTheme.DividerHex);
        field.AddView(box, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, UI.Dp(context, 52)));
        return field;
    }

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
