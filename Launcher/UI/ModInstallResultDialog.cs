using Android.App;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Widget;
using System;
using System.Collections.Generic;
using Orientation = Android.Widget.Orientation;

namespace Launcher.UI;

/// <summary>
/// สรุปผลติดตั้ง mod: จัดกลุ่มตาม archive ต้นทาง (zip/rar) — ไฟล์ที่มีหลาย mod (mod pack) มีหัวข้อชื่อไฟล์
/// ไฟล์ที่มี mod เดียวแสดงแค่ชื่อ + version สีทั้งหมดมาจาก <see cref="LauncherTheme"/> ตามธีมที่เลือก
/// </summary>
internal sealed class ModInstallResultDialog : Dialog
{
    const int MaxListHeightDp = 360;

    public ModInstallResultDialog(Activity activity,
        IReadOnlyList<ModInstallResult> results, IReadOnlyList<string> failures) : base(activity)
    {
        RequestWindowFeature((int)WindowFeatures.NoTitle);
        Window?.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));

        int totalMods = 0;
        foreach (var result in results)
            totalMods += result.Mods.Count;

        var root = new FrameLayout(activity);
        root.SetPadding(UI.Dp(activity, 24), UI.Dp(activity, 24),
                        UI.Dp(activity, 24), UI.Dp(activity, 24));

        var card = new LinearLayout(activity) { Orientation = Orientation.Vertical };
        card.Background = LauncherTheme.CreateSurfaceDrawable(
            activity, LauncherTheme.CardBackgroundHex, 20, LauncherTheme.DividerHex);
        card.SetPadding(UI.Dp(activity, 20), UI.Dp(activity, 18),
                        UI.Dp(activity, 20), UI.Dp(activity, 12));
        root.AddView(card, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var title = new TextView(activity)
        {
            Text = totalMods == 0 ? L10nTool.T("Install Failed") : totalMods == 1 ? L10nTool.T("Installed Mod") : L10nTool.T("Installed Mods"),
        };
        title.SetTextSize(ComplexUnitType.Sp, 18);
        title.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        title.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        card.AddView(title);

        var subtitle = new TextView(activity);
        subtitle.SetTextSize(ComplexUnitType.Sp, 12);
        subtitle.SetTextColor(LauncherTheme.Parse(
            failures.Count > 0 ? LauncherTheme.StatusErrorTextHex : LauncherTheme.TextSecondaryHex));
        subtitle.SetPadding(0, UI.Dp(activity, 4), 0, 0);

        var summary = $"{Count(results.Count + failures.Count, "file")} · {Count(totalMods, "mod")}";
        if (failures.Count > 0)
            summary += " · " + string.Format(L10nTool.T("{0} failed"), failures.Count);
        subtitle.Text = summary;
        card.AddView(subtitle);

        var list = CreateList(activity, results, failures);
        var scroll = new ScrollView(activity) { FillViewport = false };
        scroll.AddView(list, new ScrollView.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var scrollParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        { TopMargin = UI.Dp(activity, 12) };
        card.AddView(scroll, scrollParams);

        // จำกัดความสูงตามเนื้อหาจริง (ไม่เกิน MaxListHeightDp) — ScrollView ไม่มี maxHeight
        scroll.Post(() =>
        {
            int target = Math.Min(UI.Dp(Context, MaxListHeightDp), list.Height);
            if (target > 0 && scrollParams.Height != target)
            {
                scrollParams.Height = target;
                scroll.LayoutParameters = scrollParams;
            }
        });

        var ok = new TextView(activity) { Text = "OK", Gravity = GravityFlags.Center };
        ok.SetTextSize(ComplexUnitType.Sp, 14);
        ok.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        ok.SetTextColor(LauncherTheme.Parse(LauncherTheme.AccentHex));
        ok.SetPadding(UI.Dp(activity, 20), UI.Dp(activity, 10),
                      UI.Dp(activity, 20), UI.Dp(activity, 10));
        ok.SetMinHeight(UI.Dp(activity, 44));
        ok.Clickable = true;
        ok.Focusable = true;
        ok.Background = UI.CreateRippleDrawable(activity, null, LauncherTheme.ChipRadiusDp);
        ok.Click += (s, e) => Dismiss();

        var okRow = new LinearLayout(activity) { Orientation = Orientation.Horizontal };
        okRow.SetGravity(GravityFlags.End);
        okRow.SetPadding(0, UI.Dp(activity, 8), 0, 0);
        okRow.AddView(ok);
        card.AddView(okRow, new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        SetContentView(root);
        SetCancelable(true);
        SetCanceledOnTouchOutside(true);
    }

    static LinearLayout CreateList(Activity activity,
        IReadOnlyList<ModInstallResult> results, IReadOnlyList<string> failures)
    {
        var list = new LinearLayout(activity) { Orientation = Orientation.Vertical };
        bool firstGroup = true;

        foreach (var result in results)
        {
            bool isPack = result.Mods.Count > 1;
            int groupTop = firstGroup ? 0 : UI.Dp(activity, 12);
            firstGroup = false;

            if (isPack)
            {
                var header = new TextView(activity) { Text = result.ZipFileName };
                header.SetTextSize(ComplexUnitType.Sp, 11);
                header.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
                header.SetTypeface(LauncherTheme.BodyTypeface, TypefaceStyle.Normal);
                header.SetSingleLine(true);
                header.Ellipsize = TextUtils.TruncateAt.Middle;
                list.AddView(header, RowParams(activity, groupTop));
            }

            bool firstRow = true;
            foreach (var (name, version) in result.Mods)
            {
                int top = isPack ? 0 : firstRow ? groupTop : UI.Dp(activity, 2);
                firstRow = false;
                list.AddView(CreateModRow(activity, name, version), RowParams(activity, top));
            }
        }

        if (failures.Count > 0)
        {
            var header = new TextView(activity) { Text = L10nTool.T("Failed") };
            header.SetTextSize(ComplexUnitType.Sp, 11);
            header.SetTextColor(LauncherTheme.Parse(LauncherTheme.StatusErrorTextHex));
            header.SetTypeface(LauncherTheme.BodyTypeface, TypefaceStyle.Normal);
            header.SetPadding(0, UI.Dp(activity, 4), 0, 0);
            list.AddView(header, RowParams(activity, firstGroup ? 0 : UI.Dp(activity, 12)));

            foreach (var failure in failures)
            {
                var line = new TextView(activity) { Text = failure };
                line.SetTextSize(ComplexUnitType.Sp, 11);
                line.SetTextColor(LauncherTheme.Parse(LauncherTheme.StatusErrorTextHex));
                line.SetLineSpacing(0, 1.15f);
                list.AddView(line, RowParams(activity, UI.Dp(activity, 4)));
            }
        }

        return list;
    }

    static LinearLayout CreateModRow(Activity activity, string name, string version)
    {
        var row = new LinearLayout(activity) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.CenterVertical);

        var nameView = new TextView(activity) { Text = name };
        nameView.SetTextSize(ComplexUnitType.Sp, 14);
        nameView.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        nameView.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        nameView.SetSingleLine(true);
        nameView.Ellipsize = TextUtils.TruncateAt.End;
        row.AddView(nameView, new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f));

        var versionView = new TextView(activity) { Text = version };
        versionView.SetTextSize(ComplexUnitType.Sp, 12);
        versionView.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        versionView.SetTypeface(LauncherTheme.BodyTypeface, TypefaceStyle.Normal);
        versionView.SetSingleLine(true);
        var versionParams = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
        versionParams.LeftMargin = UI.Dp(activity, 12);
        row.AddView(versionView, versionParams);

        return row;
    }

    static LinearLayout.LayoutParams RowParams(Activity activity, int topMargin)
    {
        return new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        { TopMargin = topMargin };
    }

    // "1 file" / "{0} files": keys are looked up so each language can pluralise its own way
    static string Count(int count, string noun) => string.Format(
        L10nTool.T(count == 1 ? "1 " + noun : "{0} " + noun + "s"), count);

    public override void Show()
    {
        base.Show();
        Window?.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        Window?.SetDimAmount(0.6f);
    }
}
