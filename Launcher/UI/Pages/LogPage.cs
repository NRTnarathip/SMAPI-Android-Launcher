using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Xamarin.Essentials;

namespace Launcher.UI.Pages;

/// <summary>
/// หน้าแสดง SMAPI log ล่าสุด (อ่านจาก SmapiLogTool.GetLogFilePath())
/// มี filter ตามระดับ log, แบ่งหน้า ๆ ละ 100 บรรทัด และแชร์ขึ้น smapi.io
/// </summary>
internal sealed class LogPage : LinearLayout
{
    /// <summary>กัน log ยาวมาก ๆ กินหน่วยความจำ — เก็บเฉพาะบรรทัดท้าย ๆ</summary>
    const int MaxLines = 5000;

    const int PageSize = 100;
    const string FilterPrefKey = "log_filter_mask";

    static readonly LogEntry.Kind[] FilterKinds =
    {
        LogEntry.Kind.Info,
        LogEntry.Kind.Debug,
        LogEntry.Kind.Trace,
        LogEntry.Kind.Warn,
        LogEntry.Kind.Error,
    };

    readonly List<LogEntry> _allLines = new();
    readonly List<LogEntry> _filtered = new();
    readonly Dictionary<LogEntry.Kind, TextView> _chips = new();

    readonly TextView _metaText;
    readonly RecyclerView _list;
    readonly LogEntryAdapter _adapter;
    readonly LinearLayout _emptyView;
    readonly TextView _emptyTitle;
    readonly TextView _emptyHint;
    readonly TextView _emptyDetail;
    readonly PagerBar _pager;
    readonly RecyclerScrollBar _scrollBar;

    int _filterMask;
    int _page;
    int _refreshToken;
    int _linkToken;
    string[] _modNames = Array.Empty<string>();
    string _emptyDetailText = "";

    public LogPage(Context context) : base(context)
    {
        Orientation = Orientation.Vertical;
        SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent);

        _filterMask = Preferences.Get(FilterPrefKey, DefaultFilterMask());

        // ===== Header =====
        var header = new PageHeader(context, L10nTool.T("Log"));

        var reloadButton = CreateHeaderButton(context, Resource.Drawable.ic_refresh,
            LauncherTheme.HeaderTextHex, "Reload log");
        reloadButton.Click += (s, e) => Reload();
        header.Actions.AddView(reloadButton);

        var shareButton = CreateHeaderButton(context, Resource.Drawable.ic_share,
            LauncherTheme.HeaderTextHex, "Share log");
        shareButton.Click += (s, e) => SmapiLogTool.ShareLog();
        header.Actions.AddView(shareButton);

        AddView(header, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));

        // ===== Filter chips =====
        var chipsScroll = new HorizontalScrollView(context)
        {
            HorizontalScrollBarEnabled = false
        };
        var chipsRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        chipsRow.SetGravity(GravityFlags.CenterVertical);
        chipsRow.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 10),
            UI.Dp(context, 16), UI.Dp(context, 2));

        foreach (var kind in FilterKinds)
        {
            var chip = CreateFilterChip(context, kind);
            _chips[kind] = chip;
            chipsRow.AddView(chip);
        }

        chipsScroll.AddView(chipsRow);
        AddView(chipsScroll, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));

        // ===== Meta =====
        _metaText = new TextView(context);
        _metaText.SetTextSize(ComplexUnitType.Sp, 12);
        _metaText.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        _metaText.SetSingleLine(true);
        _metaText.Ellipsize = TextUtils.TruncateAt.End;
        _metaText.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 2),
            UI.Dp(context, 16), UI.Dp(context, 6));
        AddView(_metaText);

        // ===== Body =====
        var body = new FrameLayout(context);
        AddView(body, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        _adapter = new LogEntryAdapter
        {
            OnModClick = modName => (Context as LauncherActivity)?.OpenMod(modName),
        };
        _list = new RecyclerView(context);
        _list.SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        _list.SetPadding(0, UI.Dp(context, 4), 0, UI.Dp(context, 12));
        _list.SetClipToPadding(false);
        _list.SetLayoutManager(new LinearLayoutManager(context));
        _list.SetItemAnimator(null);
        _list.SetAdapter(_adapter);
        body.AddView(_list, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent));

        _emptyView = CreateEmptyView(context, out _emptyTitle, out _emptyHint, out _emptyDetail);
        body.AddView(_emptyView, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent));

        // scrollbar ลากได้ ชิดขอบขวาจอ (geometry/size มาจาก RecyclerScrollBar ร่วมกันทุกหน้า)
        _scrollBar = RecyclerScrollBar.Attach(body, _list);

        // ===== Pager bar =====
        AddView(PagerBar.CreateDivider(context));

        _pager = new PagerBar(context, _list,
            onFirst: () => GoToPage(0),
            onPrev: () => GoToPage(_page - 1),
            onNext: () => GoToPage(_page + 1),
            onLast: GoToLastLine); // หน้าสุดท้าย + เลื่อนถึงบรรทัดสุดท้ายเลย
        AddView(_pager, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));
    }

    // ===== Filter =====

    static int DefaultFilterMask()
    {
        int mask = 0;
        foreach (var kind in FilterKinds)
            mask |= 1 << (int)kind;
        return mask;
    }

    bool IsFilterEnabled(LogEntry.Kind kind) => (_filterMask & (1 << (int)kind)) != 0;

    TextView CreateFilterChip(Context context, LogEntry.Kind kind)
    {
        var chip = new TextView(context)
        {
            Text = kind.ToString().ToUpperInvariant(),
            Clickable = true,
            Focusable = true,
            Gravity = GravityFlags.Center
        };
        chip.SetTextSize(ComplexUnitType.Sp, 16);
        chip.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        chip.SetIncludeFontPadding(false);
        chip.SetPadding(
            UI.Dp(context, 15), UI.Dp(context, 7),
            UI.Dp(context, 15), UI.Dp(context, 7));
        chip.LayoutParameters = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent,
            ViewGroup.LayoutParams.WrapContent)
        { RightMargin = UI.Dp(context, 9) };

        ApplyChipStyle(chip, IsFilterEnabled(kind));

        chip.Click += (s, e) =>
        {
            _filterMask ^= 1 << (int)kind;
            Preferences.Set(FilterPrefKey, _filterMask);
            ApplyChipStyle(chip, IsFilterEnabled(kind));
            _page = 0;
            RefreshView(scrollToTop: true);
        };

        return chip;
    }

    void ApplyChipStyle(TextView chip, bool selected)
    {
        chip.SetTextColor(LauncherTheme.Parse(
            selected ? LauncherTheme.AccentHex : LauncherTheme.TextSecondaryHex));

        var background = new GradientDrawable();
        background.SetShape(ShapeType.Rectangle);
        background.SetCornerRadius(UI.Dp(Context, LauncherTheme.ChipRadiusDp));
        background.SetColor(LauncherTheme.Parse(
            selected ? LauncherTheme.StatusOkBackgroundHex : LauncherTheme.SurfaceVariantHex));
        if (selected)
            background.SetStroke(UI.Dp(Context, 1),
                LauncherTheme.Parse(LauncherTheme.StatusOkTextHex));

        chip.Background = background;
    }

    // ===== Paging =====

    void GoToPage(int page)
    {
        int pageCount = PageCount;
        if (page < 0 || page >= pageCount || page == _page)
            return;

        _page = page;
        RefreshView(scrollToTop: true);
    }

    int PageCount => Math.Max(1, (int)Math.Ceiling(_filtered.Count / (double)PageSize));

    /// <summary>ไปที่บรรทัดสุดท้ายของ log: สลับไปหน้าสุดท้ายแล้วเลื่อนลงล่างสุด</summary>
    void GoToLastLine()
    {
        int lastPage = PageCount - 1;
        if (_page != lastPage)
        {
            _page = lastPage;
            RefreshView(scrollToTop: false);
        }

        if (_adapter.ItemCount > 0)
            _list.ScrollToPosition(_adapter.ItemCount - 1);
    }

    // ===== UI helpers =====

    static ImageButton CreateHeaderButton(
        Context context, int iconResId, string tintHex, string description)
    {
        var button = new ImageButton(context);
        button.SetImageResource(iconResId);
        button.SetColorFilter(LauncherTheme.Parse(tintHex));
        button.Background = UI.CreateRippleDrawable(
            context, LauncherTheme.HeaderPillHex, 20);
        button.ContentDescription = description;
        button.SetPadding(
            UI.Dp(context, 10), UI.Dp(context, 10),
            UI.Dp(context, 10), UI.Dp(context, 10));

        int size = UI.Dp(context, 40);
        button.LayoutParameters = new LinearLayout.LayoutParams(size, size)
        { RightMargin = UI.Dp(context, 8) };
        return button;
    }

    static LinearLayout CreateEmptyView(
        Context context, out TextView title, out TextView hint, out TextView detail)
    {
        var empty = new LinearLayout(context) { Orientation = Orientation.Vertical };
        empty.SetGravity(GravityFlags.Center);
        empty.SetPadding(UI.Dp(context, 24), 0, UI.Dp(context, 24), 0);

        title = new TextView(context);
        title.SetTextSize(ComplexUnitType.Sp, 16);
        title.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        title.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        title.Gravity = GravityFlags.Center;
        empty.AddView(title);

        hint = new TextView(context);
        hint.SetTextSize(ComplexUnitType.Sp, 13);
        hint.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        hint.Gravity = GravityFlags.Center;
        hint.SetPadding(0, UI.Dp(context, 6), 0, 0);
        empty.AddView(hint);

        detail = new TextView(context);
        detail.SetTextSize(ComplexUnitType.Sp, 11);
        detail.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
        detail.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        detail.Gravity = GravityFlags.Center;
        detail.SetLineSpacing(0, 1.15f);
        detail.SetPadding(0, UI.Dp(context, 14), 0, 0);
        empty.AddView(detail);

        return empty;
    }

    // ===== Load / render =====

    /// <summary>อัปเดตชื่อ mod ที่ใช้ highlight เมื่อรายการ mod โหลดเสร็จทีหลัง</summary>
    public void SetModNames(IReadOnlyList<string> names)
    {
        var prepared = LogModMatcher.PrepareNames(names);
        if (LogModMatcher.SameNames(_modNames, prepared))
            return;

        _modNames = prepared;
        RecomputeMatches();
    }

    /// <summary>อ่าน log ใหม่จากดิสก์ (เรียกซ้ำได้ทุกครั้งที่เปิดหน้านี้)</summary>
    public void Reload()
    {
        var names = LogModMatcher.PrepareNames(
            (Context as LauncherActivity)?.InstalledModNames ?? Array.Empty<string>());
        _modNames = names;

        // จำบรรทัดที่กำลังอ่านอยู่ กลับมาแล้วจะได้ไม่เด้งไปบนสุด/หน้าแรก
        CaptureScroll(out int savedPosition, out int savedOffset);

        int token = ++_refreshToken;
        ++_linkToken;
        string path = SmapiLogTool.GetLogFilePath();

        // อ่านไฟล์ + parse บรรทัด + หา match ชื่อม็อดนอก UI thread (log อาจยาวหลายพันบรรทัด)
        Task.Run(() =>
        {
            var lines = new List<LogEntry>();
            string meta;
            string emptyDetail = "";
            bool missing = File.Exists(path) is false;

            if (missing)
            {
                meta = "No SMAPI log found";
                emptyDetail = path;
            }
            else
            {
                try
                {
                    string[] rawLines = File.ReadAllLines(path);
                    int start = Math.Max(0, rawLines.Length - MaxLines);
                    for (int i = start; i < rawLines.Length; i++)
                    {
                        var entry = LogEntry.Parse(rawLines[i]);
                        entry.ApplyMatches(LogModMatcher.Find(entry.Text, names));
                        lines.Add(entry);
                    }

                    var info = new FileInfo(path);
                    meta = $"{rawLines.Length:N0} lines · {info.Length / 1024f:F1} KB · {info.LastWriteTime:dd/MM/yyyy HH:mm}";
                    if (start > 0)
                        meta += $" · last {MaxLines:N0}";
                }
                catch (Exception ex)
                {
                    meta = "Failed to read log";
                    emptyDetail = ex.Message;
                }
            }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (token != _refreshToken)
                    return;

                _allLines.Clear();
                _allLines.AddRange(lines);
                _metaText.Text = meta;
                _emptyDetailText = emptyDetail;
                if (missing)
                    _page = 0;

                RefreshView(scrollToTop: false);
                RestoreScroll(savedPosition, savedOffset);

                // รายชื่อ mod อาจโหลดเสร็จระหว่างอ่าน log → คำนวณ highlight ใหม่ด้วยรายชื่อล่าสุด
                if (!LogModMatcher.SameNames(names, _modNames))
                    RecomputeMatches();
            });
        });
    }

    void CaptureScroll(out int position, out int offset)
    {
        position = 0;
        offset = 0;
        if (_list.GetLayoutManager() is LinearLayoutManager layout && layout.ItemCount > 0)
        {
            position = Math.Max(0, layout.FindFirstVisibleItemPosition());
            if (layout.FindViewByPosition(position) is View first)
                offset = first.Top - _list.PaddingTop;
        }
    }

    /// <summary>คำนวณตำแหน่งชื่อ mod ใหม่นอก UI thread เมื่อรายชื่อ mod เปลี่ยน แล้ว rebind บน main thread</summary>
    void RecomputeMatches()
    {
        if (_allLines.Count == 0)
            return;

        int token = ++_linkToken;
        var names = _modNames;
        var lines = _allLines.ToArray();
        CaptureScroll(out int savedPosition, out int savedOffset);

        Task.Run(() =>
        {
            var results = new LogMatchResult[lines.Length];
            for (int i = 0; i < lines.Length; i++)
                results[i] = LogModMatcher.Find(lines[i].Text, names);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (token != _linkToken)
                    return;

                for (int i = 0; i < lines.Length; i++)
                    lines[i].ApplyMatches(results[i]);

                RefreshView(scrollToTop: false);
                RestoreScroll(savedPosition, savedOffset);
            });
        });
    }

    /// <summary>คืนตำแหน่ง scroll ของหน้าเดิมหลัง reload เนื้อหา</summary>
    void RestoreScroll(int position, int offset)
    {
        if (_adapter.ItemCount == 0)
            return;

        int target = Math.Min(position, _adapter.ItemCount - 1);
        if (_list.GetLayoutManager() is LinearLayoutManager layout)
            layout.ScrollToPositionWithOffset(target, offset);
    }

    void BuildFilteredLines()
    {
        _filtered.Clear();

        // บรรทัดต่อเนื่อง (ไม่มีหัวระดับ) จะแสดงเฉพาะเมื่อบรรทัดหลักก่อนหน้าถูกแสดง
        bool lastShown = false;
        foreach (var line in _allLines)
        {
            bool show;
            if (line.Level == LogEntry.Kind.Other)
            {
                show = lastShown;
            }
            else
            {
                show = IsFilterEnabled(line.Level);
                lastShown = show;
            }

            if (show)
                _filtered.Add(line);
        }
    }

    void RefreshView(bool scrollToTop)
    {
        BuildFilteredLines();

        int pageCount = PageCount;
        if (_page >= pageCount)
            _page = pageCount - 1;
        if (_page < 0)
            _page = 0;

        int start = _page * PageSize;
        int count = Math.Min(PageSize, Math.Max(0, _filtered.Count - start));

        var pageLines = new List<LogEntry>(count);
        for (int i = 0; i < count; i++)
            pageLines.Add(_filtered[start + i]);
        _adapter.Submit(pageLines);
        _scrollBar.ResetThumb();

        bool hasLines = _filtered.Count > 0;
        _list.Visibility = hasLines ? ViewStates.Visible : ViewStates.Gone;
        _emptyView.Visibility = hasLines ? ViewStates.Gone : ViewStates.Visible;

        string pageLabel = hasLines
            ? $"{_page + 1}/{pageCount} · {start + 1}-{start + count}"
            : "0/0";
        if (!hasLines)
            SetEmptyState();

        _pager.SetPage(pageLabel, _page > 0, _page < pageCount - 1);

        if (scrollToTop)
            _list.ScrollToPosition(0);
    }

    void SetEmptyState()
    {
        if (_allLines.Count == 0)
        {
            _emptyTitle.Text = _emptyDetailText.StartsWith("/")
                ? "No log file yet."
                : "Failed to read log";
            _emptyHint.Text = "Launch the game once to generate a log.";
            _emptyDetail.Text = _emptyDetailText;
            return;
        }

        _emptyTitle.Text = "No lines match the filters.";
        _emptyHint.Text = "Enable more log levels above.";
        _emptyDetail.Text = "";
    }

}
