using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Text.Style;
using Android.Util;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using System;
using System.Collections.Generic;

namespace Launcher.UI;

/// <summary>แถว log หนึ่งบรรทัด ใช้ RecyclerView เพื่อไม่ให้ต้องสร้าง TextView หลายพันตัวพร้อมกัน</summary>
internal sealed class LogEntryAdapter : RecyclerView.Adapter
{
    // property ไม่ใช่ field เพราะสีต้องตามธีมที่เปลี่ยนได้ตอนรัน
    static Color ColorError => LauncherTheme.Parse(LauncherTheme.StatusErrorTextHex);
    static Color ColorWarn => LauncherTheme.Parse(LauncherTheme.WarningTextHex);
    static Color ColorInfo => LauncherTheme.Parse(LauncherTheme.TextPrimaryHex);
    static Color ColorMuted => LauncherTheme.Parse(LauncherTheme.TextSecondaryHex);
    static Color ColorOther => LauncherTheme.Parse(LauncherTheme.LogContinuationHex);
    static Color ColorAltRow => LauncherTheme.Parse(LauncherTheme.LogAltRowHex);

    readonly List<LogEntry> _entries = new();
    IReadOnlyList<string> _modNames = Array.Empty<string>();

    public override int ItemCount => _entries.Count;

    /// <summary>ชื่อม็อดที่ติดตั้งอยู่ — บรรทัดที่มีชื่อเหล่านี้จะถูก highlight และกดได้</summary>
    public Action<string> OnModClick { get; set; }

    public void SetModNames(IReadOnlyList<string> names)
    {
        // ชื่อยาวก่อน: กันชื่อสั้นที่เป็น prefix ของชื่อยาวแย่ง match (เช่น "Mod A" ใน "Mod ABC")
        var sorted = new List<string>(names);
        sorted.Sort((a, b) => b.Length.CompareTo(a.Length));
        _modNames = sorted;
    }

    public void Submit(IEnumerable<LogEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        NotifyDataSetChanged();
    }

    public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
    {
        var context = parent.Context;

        var text = new TextView(context);
        text.SetTextSize(ComplexUnitType.Sp, 11);
        text.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
        text.SetLineSpacing(0, 1.02f);
        text.SetIncludeFontPadding(false);
        text.SetTextIsSelectable(false);
        text.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 1),
            UI.Dp(context, 16), UI.Dp(context, 1));
        // ทั้งบรรทัดกดได้เมื่อมีชื่อม็อด (ClickableSpan อย่างเดียวไม่ตอบสนองบน RecyclerView นี้)
        text.Clickable = true;
        text.Click += (s, e) => OnLineClicked(text);

        return new LineHolder(text);
    }

    public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
    {
        var line = _entries[position];
        var lineHolder = (LineHolder)holder;
        var linked = BuildLineWithModLinks(line.Text, out var mods);
        if (linked is not null)
            lineHolder.Text.SetText(linked, TextView.BufferType.Spannable);
        else
            lineHolder.Text.Text = line.Text;
        lineHolder.Text.SetTextColor(ColorFor(line.Level));
        lineHolder.Text.Tag = mods is null ? null : new LineMods(mods);
        // แถวเว้นแถวพื้นอ่อน ๆ เพื่อให้อ่านง่ายว่าแต่ละบรรทัดแยกกัน
        lineHolder.Text.SetBackgroundColor(position % 2 == 0 ? Color.Transparent : ColorAltRow);
    }

    /// <summary>
    /// 1 mod = วาปไปเลย; มากกว่า 1 = เปิด anchored popup ให้เลือก
    /// </summary>
    void OnLineClicked(TextView text)
    {
        if (OnModClick is null || text.Tag is not LineMods line)
            return;

        if (line.Names.Count == 1)
        {
            OnModClick(line.Names[0]);
            return;
        }

        var menu = new AnchoredMenu(text.Context!);
        foreach (var name in line.Names)
        {
            string modName = name; // capture ต่อ loop รอบ
            menu.AddItem(Resource.Drawable.ic_nav_mods, "Mod: " + modName, null,
                () => OnModClick(modName));
        }
        menu.Show(text);
    }

    /// <summary>highlight ชื่อม็อดในบรรทัด; คืนรายชื่อที่เจอ (เรียงตามตำแหน่งในบรรทัด) ทาง out</summary>
    SpannableString BuildLineWithModLinks(string text, out List<string> mods)
    {
        mods = null;
        if (_modNames.Count == 0 || OnModClick is null)
            return null;

        var covered = new bool[text.Length];
        var matches = new List<(int Start, string Name)>();

        foreach (var name in _modNames)
        {
            if (string.IsNullOrEmpty(name))
                continue;

            int index = 0;
            while ((index = text.IndexOf(name, index, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = index + name.Length;

                bool overlap = false;
                for (int i = index; i < end; i++)
                {
                    if (!covered[i])
                        continue;
                    overlap = true;
                    break;
                }

                if (overlap)
                {
                    index = end;
                    continue;
                }

                for (int i = index; i < end; i++)
                    covered[i] = true;

                matches.Add((index, name));
                index = end;
            }
        }

        if (matches.Count == 0)
            return null;

        matches.Sort((a, b) => a.Start.CompareTo(b.Start));

        var accent = LauncherTheme.Parse(LauncherTheme.AccentHex);
        var highlight = LauncherTheme.Parse(LauncherTheme.SelectedCardBackgroundHex);
        var span = new SpannableString(text);
        mods = new List<string>(matches.Count);

        foreach (var (start, name) in matches)
        {
            int end = start + name.Length;
            span.SetSpan(new ForegroundColorSpan(accent), start, end, SpanTypes.ExclusiveExclusive);
            span.SetSpan(new BackgroundColorSpan(highlight), start, end, SpanTypes.ExclusiveExclusive);
            span.SetSpan(new StyleSpan(TypefaceStyle.Bold), start, end, SpanTypes.ExclusiveExclusive);

            // ชื่อเดียวกันโผล่หลายที่ในบรรทัดเดียว: แสดงใน popup ครั้งเดียว
            if (!mods.Contains(name))
                mods.Add(name);
        }

        return span;
    }

    static Color ColorFor(LogEntry.Kind level) => level switch
    {
        LogEntry.Kind.Error => ColorError,
        LogEntry.Kind.Warn => ColorWarn,
        LogEntry.Kind.Info => ColorInfo,
        LogEntry.Kind.Debug => ColorMuted,
        LogEntry.Kind.Trace => ColorMuted,
        _ => ColorOther,
    };

    /// <summary>ชื่อม็อดที่ match ในบรรทัด (เก็บใน View.Tag)</summary>
    sealed class LineMods : Java.Lang.Object
    {
        public List<string> Names { get; }

        public LineMods(List<string> names) => Names = names;
    }

    sealed class LineHolder : RecyclerView.ViewHolder
    {
        public TextView Text { get; }

        public LineHolder(TextView text) : base(text) => Text = text;
    }
}
