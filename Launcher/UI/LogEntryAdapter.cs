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
    // cache สีต่อ adapter: เปลี่ยนธีมจะ Recreate activity → สร้าง adapter ใหม่
    readonly Color _colorError = LauncherTheme.Parse(LauncherTheme.StatusErrorTextHex);
    readonly Color _colorWarn = LauncherTheme.Parse(LauncherTheme.WarningTextHex);
    readonly Color _colorInfo = LauncherTheme.Parse(LauncherTheme.TextPrimaryHex);
    readonly Color _colorMuted = LauncherTheme.Parse(LauncherTheme.TextSecondaryHex);
    readonly Color _colorOther = LauncherTheme.Parse(LauncherTheme.LogContinuationHex);
    readonly Color _colorAltRow = LauncherTheme.Parse(LauncherTheme.LogAltRowHex);
    readonly Color _colorAccent = LauncherTheme.Parse(LauncherTheme.AccentHex);
    readonly Color _colorHighlight = LauncherTheme.Parse(LauncherTheme.SelectedCardBackgroundHex);

    readonly List<LogEntry> _entries = new();

    public override int ItemCount => _entries.Count;

    /// <summary>ชื่อม็อดที่ติดตั้งอยู่ — บรรทัดที่มีชื่อเหล่านี้จะถูก highlight และกดได้</summary>
    public Action<string> OnModClick { get; set; }

    public void Submit(IEnumerable<LogEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        NotifyDataSetChanged();
    }

    public override RecyclerView.ViewHolder OnCreateViewHolder(ViewGroup parent, int viewType)
    {
        var context = parent.Context;

        var text = new LineTextView(context);
        text.SetTextSize(ComplexUnitType.Sp, 11);
        text.SetTypeface(Typeface.Monospace, TypefaceStyle.Normal);
        text.SetLineSpacing(0, 1.02f);
        text.SetIncludeFontPadding(false);
        text.SetTextIsSelectable(false);
        text.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 1),
            UI.Dp(context, 16), UI.Dp(context, 1));
        // กดทั้งบรรทัดได้เมื่อมีชื่อม็อด
        text.Clickable = true;
        text.Click += (s, e) => OnLineClicked(text);

        return new LineHolder(text);
    }

    public override void OnBindViewHolder(RecyclerView.ViewHolder holder, int position)
    {
        var line = _entries[position];
        var lineHolder = (LineHolder)holder;
        if (OnModClick is not null && line.Matches.Length > 0)
        {
            var linked = line.Linked ??= BuildLinked(line);
            lineHolder.Text.SetText(linked, TextView.BufferType.Spannable);
        }
        else
        {
            lineHolder.Text.Text = line.Text;
        }
        lineHolder.Text.SetTextColor(ColorFor(line.Level));
        lineHolder.Text.Mods = line.ModNames;
        // แถวเว้นแถวพื้นอ่อน ๆ เพื่อให้อ่านง่ายว่าแต่ละบรรทัดแยกกัน
        lineHolder.Text.SetBackgroundColor(position % 2 == 0 ? Color.Transparent : _colorAltRow);
    }

    /// <summary>
    /// 1 mod = วาปไปเลย; มากกว่า 1 = เปิด anchored popup ให้เลือก
    /// </summary>
    void OnLineClicked(LineTextView text)
    {
        var line = text.Mods;
        if (OnModClick is null || line is null || line.Length == 0)
            return;

        if (line.Length == 1)
        {
            OnModClick(line[0]);
            return;
        }

        var menu = new AnchoredMenu(text.Context!);
        foreach (var name in line)
        {
            string modName = name; // capture ต่อ loop รอบ
            menu.AddItem(Resource.Drawable.ic_nav_mods, "Mod: " + modName, null,
                () => OnModClick(modName));
        }
        menu.Show(text);
    }

    /// <summary>สร้างข้อความ highlight จากตำแหน่งที่คำนวณไว้แล้ว (ทำครั้งเดียวต่อบรรทัด)</summary>
    SpannableString BuildLinked(LogEntry line)
    {
        var span = new SpannableString(line.Text);
        foreach (var match in line.Matches)
        {
            int end = match.Start + match.Length;
            span.SetSpan(new ForegroundColorSpan(_colorAccent), match.Start, end, SpanTypes.ExclusiveExclusive);
            span.SetSpan(new BackgroundColorSpan(_colorHighlight), match.Start, end, SpanTypes.ExclusiveExclusive);
            span.SetSpan(new StyleSpan(TypefaceStyle.Bold), match.Start, end, SpanTypes.ExclusiveExclusive);
        }
        return span;
    }

    Color ColorFor(LogEntry.Kind level) => level switch
    {
        LogEntry.Kind.Error => _colorError,
        LogEntry.Kind.Warn => _colorWarn,
        LogEntry.Kind.Info => _colorInfo,
        LogEntry.Kind.Debug => _colorMuted,
        LogEntry.Kind.Trace => _colorMuted,
        _ => _colorOther,
    };

    /// <summary>TextView ที่พกชื่อม็อดของบรรทัดนี้ไว้ (ใช้แทน View.Tag ที่ไม่รอดข้าม binding)</summary>
    sealed class LineTextView : TextView
    {
        public string[] Mods { get; set; }

        public LineTextView(Context context) : base(context) { }
    }

    sealed class LineHolder : RecyclerView.ViewHolder
    {
        public LineTextView Text { get; }

        public LineHolder(LineTextView text) : base(text) => Text = text;
    }
}
