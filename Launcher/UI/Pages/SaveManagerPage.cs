using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Views;
using Android.Widget;
using System;
using System.Collections.Generic;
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

        var header = new PageHeader(context, L10nTool.T("Saves"));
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
        button.ContentDescription = L10nTool.T("Import save");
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

        var leftColumn = new LinearLayout(context) { Orientation = Orientation.Vertical };
        leftColumn.SetGravity(GravityFlags.CenterHorizontal);
        leftColumn.LayoutParameters = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        { RightMargin = UI.Dp(context, 12) };

        leftColumn.AddView(CreateFarmTypeIcon(context, save.FarmType));

        var seasonIcon = CreateSeasonIcon(context, save.HasGameDate ? save.Season : -1);
        if (seasonIcon is not null)
            leftColumn.AddView(seasonIcon, new LinearLayout.LayoutParams(
                UI.Dp(context, 36), UI.Dp(context, 32))
            { TopMargin = UI.Dp(context, 6) });

        card.AddView(leftColumn);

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
                Text = string.Format(L10nTool.T("Day {0} · {1} · Year {2}"),
                    save.Day, L10nTool.T(SeasonNames[save.Season]), save.Year)
            };
            date.SetTextSize(ComplexUnitType.Sp, 13);
            date.SetTextColor(seasonColor);
            date.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
            dateRow.AddView(date);

            texts.AddView(dateRow);
        }

        if (save.HasMoney)
        {
            var moneyRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            moneyRow.SetGravity(GravityFlags.CenterVertical);
            moneyRow.SetPadding(0, UI.Dp(context, 6), 0, 0);
            moneyRow.AddView(CreateStatIcon(context, Resource.Drawable.coin));

            var money = new TextView(context)
            {
                Text = save.Money.ToString("N0", CultureInfo.InvariantCulture) + "g"
            };
            money.SetTextSize(ComplexUnitType.Sp, 12);
            money.SetTextColor(LauncherTheme.Parse("#E6C15A"));
            money.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
            money.SetPadding(UI.Dp(context, 4), 0, 0, 0);
            moneyRow.AddView(money);

            texts.AddView(moneyRow);
        }

        if (save.HasPlayTime)
        {
            var playTimeRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
            playTimeRow.SetGravity(GravityFlags.CenterVertical);
            playTimeRow.SetPadding(0, UI.Dp(context, 2), 0, 0);
            playTimeRow.AddView(CreateStatIcon(context, Resource.Drawable.clock));

            var playTime = new TextView(context)
            {
                Text = FormatPlayTime(save.PlayTimeMilliseconds)
            };
            playTime.SetTextSize(ComplexUnitType.Sp, 12);
            playTime.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
            playTime.SetSingleLine(true);
            playTime.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
            playTime.SetPadding(UI.Dp(context, 4), 0, 0, 0);
            playTimeRow.AddView(playTime);

            texts.AddView(playTimeRow);
        }

        var export = new TextView(context)
        {
            Text = L10nTool.T("Export"),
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

    /// <summary>ไอคอน farm type ทางซ้ายของการ์ด; ชนิดที่ไม่มีใน atlas กันที่ว่างไว้ให้ข้อความตรงกัน</summary>
    static ImageView CreateFarmTypeIcon(Context context, int farmType)
    {
        var icon = new ImageView(context);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);
        icon.LayoutParameters = new LinearLayout.LayoutParams(
            UI.Dp(context, 36), UI.Dp(context, 40));

        var bitmap = GetFarmTypeBitmap(context, farmType);
        if (bitmap is null)
        {
            icon.Visibility = ViewStates.Invisible;
            return icon;
        }

        // pixel art: ปิด filter เพื่อไม่ให้ขอบเบลอตอนขยาย
        var drawable = new Android.Graphics.Drawables.BitmapDrawable(context.Resources, bitmap);
        drawable.SetFilterBitmap(false);
        icon.SetImageDrawable(drawable);
        return icon;
    }

    /// <summary>ไอคอนฤดูจาก seasons.png (4 ช่องเท่ากัน: Spring/Summer/Fall/Winter)</summary>
    static ImageView CreateSeasonIcon(Context context, int season)
    {
        var bitmap = GetSeasonBitmap(context, season);
        if (bitmap is null)
            return null;

        var icon = new ImageView(context);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);

        // pixel art: ปิด filter เพื่อไม่ให้ขอบเบลอตอนขยาย
        var drawable = new Android.Graphics.Drawables.BitmapDrawable(context.Resources, bitmap);
        drawable.SetFilterBitmap(false);
        icon.SetImageDrawable(drawable);
        return icon;
    }

    static Bitmap GetSeasonBitmap(Context context, int season)
    {
        if (season is < 0 or > 3)
            return null;

        if (_seasonAtlas is null)
        {
            var options = new BitmapFactory.Options { InScaled = false };
            _seasonAtlas = BitmapFactory.DecodeResource(
                context.Resources, Resource.Drawable.seasons, options);
        }

        if (_seasonAtlas is null)
            return null;

        int cellWidth = _seasonAtlas.Width / 4;
        if (cellWidth <= 0)
            return null;

        return Bitmap.CreateBitmap(_seasonAtlas, season * cellWidth, 0,
            cellWidth, _seasonAtlas.Height);
    }

    static Bitmap _seasonAtlas;

    static Bitmap GetFarmTypeBitmap(Context context, int farmType)
    {
        if (farmType < 0)
            return null;

        EnsureFarmTypeAtlas(context);
        if (_farmTypeBounds is null || farmType >= _farmTypeBounds.Length)
            return null;

        var bounds = _farmTypeBounds[farmType];
        return Bitmap.CreateBitmap(_farmTypeAtlas, bounds.Left, bounds.Top,
            bounds.Width(), bounds.Height());
    }

    static Bitmap _farmTypeAtlas;
    static Rect[] _farmTypeBounds;

    static void EnsureFarmTypeAtlas(Context context)
    {
        if (_farmTypeBounds is not null)
            return;

        var options = new BitmapFactory.Options { InScaled = false };
        _farmTypeAtlas = BitmapFactory.DecodeResource(
            context.Resources, Resource.Drawable.farmtypes, options);
        _farmTypeBounds = _farmTypeAtlas is null
            ? Array.Empty<Rect>()
            : FindAtlasBounds(_farmTypeAtlas);
    }

    /// <summary>atlas ไม่ได้เป็น grid เป๊ะ (icon หนึ่งกว้าง 19px) — หาขอบจากคอลัมน์โปร่งใสแทน</summary>
    static Rect[] FindAtlasBounds(Bitmap bitmap)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;

        int top = -1;
        int bottom = -1;
        for (int y = 0; y < height; y++)
        {
            bool rowHasPixel = false;
            for (int x = 0; x < width; x++)
            {
                if ((bitmap.GetPixel(x, y) >> 24) != 0)
                {
                    rowHasPixel = true;
                    break;
                }
            }

            if (rowHasPixel)
            {
                if (top < 0)
                    top = y;
                bottom = y;
            }
        }

        if (top < 0)
            return Array.Empty<Rect>();

        var bounds = new List<Rect>();
        int start = -1;
        for (int x = 0; x < width; x++)
        {
            bool columnHasPixel = false;
            for (int y = top; y <= bottom; y++)
            {
                if ((bitmap.GetPixel(x, y) >> 24) != 0)
                {
                    columnHasPixel = true;
                    break;
                }
            }

            if (columnHasPixel && start < 0)
                start = x;
            else if (columnHasPixel is false && start >= 0)
            {
                bounds.Add(new Rect(start, top, x, bottom + 1));
                start = -1;
            }
        }

        if (start >= 0)
            bounds.Add(new Rect(start, top, width, bottom + 1));

        return bounds.ToArray();
    }

    static ImageView CreateStatIcon(Context context, int iconRes)
    {
        var icon = new ImageView(context);
        icon.SetImageResource(iconRes);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);
        icon.LayoutParameters = new LinearLayout.LayoutParams(
            UI.Dp(context, 16), UI.Dp(context, 16));
        return icon;
    }

    static string FormatPlayTime(long milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(milliseconds);
        return string.Format(L10nTool.T("{0}d {1}h {2}m {3}s"),
            (long)time.TotalDays, time.Hours, time.Minutes, time.Seconds);
    }

    static LinearLayout CreateEmptyView(Context context)
    {
        var empty = new LinearLayout(context) { Orientation = Orientation.Vertical };
        empty.SetGravity(GravityFlags.Center);

        var title = new TextView(context) { Text = L10nTool.T("No saves found.") };
        title.SetTextSize(ComplexUnitType.Sp, 16);
        title.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        title.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        title.Gravity = GravityFlags.Center;
        empty.AddView(title);

        var hint = new TextView(context)
        {
            Text = L10nTool.T("Tap + to import a save (.zip / .rar).")
        };
        hint.SetTextSize(ComplexUnitType.Sp, 13);
        hint.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        hint.Gravity = GravityFlags.Center;
        hint.SetPadding(0, UI.Dp(context, 6), 0, 0);
        empty.AddView(hint);

        return empty;
    }
}
