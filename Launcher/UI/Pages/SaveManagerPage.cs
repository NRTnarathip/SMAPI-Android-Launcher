using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;
using Android.Widget;
using System;
using System.Globalization;

namespace Launcher.UI.Pages;

/// <summary>หน้า Saves: list save ใน files/Saves, import .zip/.rar, export .zip</summary>
internal sealed class SaveManagerPage : LinearLayout
{
    // ฤดูใน Stardew: 0=Spring 1=Summer 2=Fall 3=Winter
    static readonly string[] SeasonNames = ["Spring", "Summer", "Fall", "Winter"];
    static readonly string[] SeasonColors = ["#7CC576", "#F2C14E", "#E08A3C", "#6FB3D9"];

    readonly Context _context;
    readonly LinearLayout _list;
    readonly LinearLayout _empty;

    public SaveManagerPage(Context context) : base(context)
    {
        _context = context;
        Orientation = Orientation.Vertical;
        SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent);

        var header = new PageHeader(context, "Saves");
        header.Actions.AddView(CreateImportButton(context));
        AddView(header, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));

        var body = new FrameLayout(context);
        AddView(body, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        var scroll = new ScrollView(context) { FillViewport = false };
        _list = new LinearLayout(context) { Orientation = Orientation.Vertical };
        _list.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 12),
            UI.Dp(context, 16), UI.Dp(context, 20));
        scroll.AddView(_list, new ScrollView.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));
        body.AddView(scroll, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent));

        _empty = CreateEmptyView(context);
        body.AddView(_empty, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent));

        Refresh();
    }

    public void Refresh()
    {
        var saves = SaveManagerTool.ListSaves();
        _list.RemoveAllViews();

        var cardParams = new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent)
        {
            BottomMargin = UI.Dp(_context, 12)
        };

        foreach (var save in saves)
            _list.AddView(CreateSaveCard(_context, save), cardParams);

        bool isEmpty = saves.Count == 0;
        _list.Visibility = isEmpty ? ViewStates.Gone : ViewStates.Visible;
        _empty.Visibility = isEmpty ? ViewStates.Visible : ViewStates.Gone;
    }

    ImageButton CreateImportButton(Context context)
    {
        var button = new ImageButton(context);
        button.SetImageResource(Android.Resource.Drawable.IcInputAdd);
        button.SetColorFilter(LauncherTheme.Parse(LauncherTheme.HeaderTextHex));
        button.Background = UI.CreateRippleDrawable(
            context, LauncherTheme.HeaderPillHex, 20);
        button.ContentDescription = "Import save";
        button.SetPadding(
            UI.Dp(context, 10), UI.Dp(context, 10),
            UI.Dp(context, 10), UI.Dp(context, 10));

        int size = UI.Dp(context, 40);
        button.LayoutParameters = new LinearLayout.LayoutParams(size, size);
        button.Click += (s, e) => SaveManagerTool.OnClickImportSaves(Refresh);
        return button;
    }

    static LinearLayout CreateSaveCard(Context context, SaveGameInfo save)
    {
        var card = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        card.SetGravity(GravityFlags.CenterVertical);
        card.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 14),
            UI.Dp(context, 12), UI.Dp(context, 14));
        card.Background = LauncherTheme.CreateSurfaceDrawable(
            context, LauncherTheme.CardBackgroundHex,
            LauncherTheme.CardRadiusDp, LauncherTheme.DividerHex);

        var texts = new LinearLayout(context) { Orientation = Orientation.Vertical };
        card.AddView(texts, new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f));

        // ชื่อฟาร์มจาก farmName ใน SaveGameInfo; ไม่มีก็ใช้ชื่อโฟลเดอร์ save
        var title = string.IsNullOrEmpty(save.FarmName) ? save.Name : save.FarmName;
        var name = new TextView(context) { Text = title };
        name.SetTextSize(ComplexUnitType.Sp, 15);
        name.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        name.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        name.SetSingleLine(true);
        name.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        texts.AddView(name);

        if (save.HasGameDate)
        {
            var seasonColor = LauncherTheme.Parse(SeasonColors[save.Season]);

            var dateRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            dateRow.SetGravity(GravityFlags.CenterVertical);
            dateRow.SetPadding(0, UI.Dp(context, 6), 0, 0);

            var dot = new View(context);
            var dotBackground = new Android.Graphics.Drawables.GradientDrawable();
            dotBackground.SetShape(Android.Graphics.Drawables.ShapeType.Oval);
            dotBackground.SetColor(seasonColor);
            dot.Background = dotBackground;
            dateRow.AddView(dot, new LinearLayout.LayoutParams(
                UI.Dp(context, 7), UI.Dp(context, 7))
            { RightMargin = UI.Dp(context, 7) });

            var date = new TextView(context)
            {
                Text = $"{SeasonNames[save.Season]} {save.Day} · Year {save.Year}"
            };
            date.SetTextSize(ComplexUnitType.Sp, 13);
            date.SetTextColor(seasonColor);
            date.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
            dateRow.AddView(date);

            texts.AddView(dateRow);
        }

        if (save.HasMoney || save.HasPlayTime)
        {
            var statsRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            statsRow.SetGravity(GravityFlags.CenterVertical);
            statsRow.SetPadding(0, UI.Dp(context, 6), 0, 0);

            if (save.HasMoney)
            {
                var money = new TextView(context)
                {
                    Text = save.Money.ToString("N0", CultureInfo.InvariantCulture) + "g"
                };
                money.SetTextSize(ComplexUnitType.Sp, 12);
                money.SetTextColor(LauncherTheme.Parse("#E6C15A"));
                money.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
                statsRow.AddView(money);
            }

            if (save.HasMoney && save.HasPlayTime)
            {
                var separator = new TextView(context) { Text = "·" };
                separator.SetTextSize(ComplexUnitType.Sp, 12);
                separator.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
                separator.SetPadding(UI.Dp(context, 7), 0, UI.Dp(context, 7), 0);
                statsRow.AddView(separator);
            }

            if (save.HasPlayTime)
            {
                var playTime = new TextView(context)
                {
                    Text = "Played " + FormatPlayTime(save.PlayTimeSeconds)
                };
                playTime.SetTextSize(ComplexUnitType.Sp, 12);
                playTime.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
                playTime.SetSingleLine(true);
                playTime.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
                statsRow.AddView(playTime, new LinearLayout.LayoutParams(
                    0, ViewGroup.LayoutParams.WrapContent, 1f));
            }

            texts.AddView(statsRow);
        }

        var meta = new TextView(context)
        {
            Text = "Modified " + save.LastWriteTime.ToString("yyyy-MM-dd HH:mm")
        };
        meta.SetTextSize(ComplexUnitType.Sp, 12);
        meta.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        meta.SetPadding(0, UI.Dp(context, 4), 0, 0);
        texts.AddView(meta);

        var export = new TextView(context)
        {
            Text = "Export",
            Gravity = GravityFlags.Center,
            Clickable = true,
            Focusable = true
        };
        export.SetTextSize(ComplexUnitType.Sp, 13);
        export.SetTextColor(LauncherTheme.Parse(LauncherTheme.AccentHex));
        export.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        export.SetPadding(
            UI.Dp(context, 14), UI.Dp(context, 8),
            UI.Dp(context, 14), UI.Dp(context, 8));
        export.Background = UI.CreateRippleDrawable(context,
            LauncherTheme.SurfaceVariantHex,
            LauncherTheme.ChipRadiusDp,
            LauncherTheme.DividerHex);
        export.Click += (s, e) => SaveManagerTool.ExportSave(save);
        card.AddView(export, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent,
            ViewGroup.LayoutParams.WrapContent)
        { LeftMargin = UI.Dp(context, 12) });

        return card;
    }

    static string FormatPlayTime(long seconds)
    {
        var time = TimeSpan.FromSeconds(seconds);
        return $"{(long)time.TotalDays}d {time.Hours}h {time.Minutes}m {time.Seconds}s";
    }

    static LinearLayout CreateEmptyView(Context context)
    {
        var empty = new LinearLayout(context) { Orientation = Orientation.Vertical };
        empty.SetGravity(GravityFlags.Center);

        var title = new TextView(context) { Text = "No saves found." };
        title.SetTextSize(ComplexUnitType.Sp, 16);
        title.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        title.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        title.Gravity = GravityFlags.Center;
        empty.AddView(title);

        var hint = new TextView(context)
        {
            Text = "Tap + to import a save (.zip / .rar)."
        };
        hint.SetTextSize(ComplexUnitType.Sp, 13);
        hint.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        hint.Gravity = GravityFlags.Center;
        hint.SetPadding(0, UI.Dp(context, 6), 0, 0);
        empty.AddView(hint);

        return empty;
    }
}
