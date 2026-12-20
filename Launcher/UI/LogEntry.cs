using Android.Text;
using System;
using System.Collections.Generic;

namespace Launcher.UI;

/// <summary>ตำแหน่งชื่อม็อดที่ match ในบรรทัด log (คำนวณครั้งเดียวตอนโหลด/เปลี่ยนรายชื่อม็อด)</summary>
internal readonly struct LogModMatch
{
    public int Start { get; }
    public int Length { get; }
    public string Name { get; }

    public LogModMatch(int start, int length, string name)
    {
        Start = start;
        Length = length;
        Name = name;
    }
}

/// <summary>ผลการค้นหาชื่อม็อดทั้งหมดในหนึ่งบรรทัด</summary>
internal sealed class LogMatchResult
{
    public static readonly LogMatchResult Empty =
        new(Array.Empty<LogModMatch>(), Array.Empty<string>());

    public LogModMatch[] Matches { get; }
    public string[] ModNames { get; }

    public LogMatchResult(LogModMatch[] matches, string[] modNames)
    {
        Matches = matches;
        ModNames = modNames;
    }
}

internal static class LogModMatcher
{
    /// <summary>เตรียมรายชื่อม็อด: ตัดค่าว่าง แล้วเรียงชื่อยาวก่อนกันชื่อสั้นที่เป็น prefix แย่ง match</summary>
    public static string[] PrepareNames(IReadOnlyList<string> names)
    {
        if (names is null || names.Count == 0)
            return Array.Empty<string>();

        var sorted = new List<string>(names.Count);
        foreach (var name in names)
        {
            if (!string.IsNullOrEmpty(name))
                sorted.Add(name);
        }
        if (sorted.Count == 0)
            return Array.Empty<string>();

        sorted.Sort((a, b) =>
        {
            int lengthOrder = b.Length.CompareTo(a.Length);
            return lengthOrder != 0 ? lengthOrder : string.CompareOrdinal(a, b);
        });
        return sorted.ToArray();
    }

    public static bool SameNames(string[] a, string[] b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    public static LogMatchResult Find(string text, string[] sortedNames)
    {
        if (sortedNames.Length == 0 || string.IsNullOrEmpty(text))
            return LogMatchResult.Empty;

        List<LogModMatch> matches = null;
        foreach (var name in sortedNames)
        {
            int index = 0;
            while ((index = text.IndexOf(name, index, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = index + name.Length;
                bool overlap = false;
                if (matches is not null)
                {
                    for (int i = 0; i < matches.Count; i++)
                    {
                        var m = matches[i];
                        if (index < m.Start + m.Length && m.Start < end)
                        {
                            overlap = true;
                            break;
                        }
                    }
                }

                if (overlap)
                {
                    index = end;
                    continue;
                }

                matches ??= new List<LogModMatch>();
                matches.Add(new LogModMatch(index, name.Length, name));
                index = end;
            }
        }

        if (matches is null)
            return LogMatchResult.Empty;

        matches.Sort((a, b) => a.Start.CompareTo(b.Start));

        var matchArray = matches.ToArray();
        var modNames = new List<string>(matchArray.Length);
        foreach (var match in matchArray)
        {
            if (!modNames.Contains(match.Name))
                modNames.Add(match.Name);
        }

        return new LogMatchResult(matchArray, modNames.ToArray());
    }
}

/// <summary>หนึ่งบรรทัดของ SMAPI log พร้อมระดับความรุนแรงที่ใช้ทั้ง filter และสี</summary>
internal sealed class LogEntry
{
    internal enum Kind
    {
        Info = 0,
        Debug = 1,
        Trace = 2,
        Warn = 3,
        Error = 4,
        /// <summary>บรรทัดต่อเนื่อง/บรรทัดว่าง ที่ไม่มีหัว "[เวลา LEVEL source]"</summary>
        Other = 5,
    }

    public string Text { get; }
    public Kind Level { get; }
    public LogModMatch[] Matches { get; private set; } = Array.Empty<LogModMatch>();
    public string[] ModNames { get; private set; } = Array.Empty<string>();

    /// <summary>ข้อความที่ใส่ span highlight แล้ว — สร้างครั้งแรกตอน bind แล้วใช้ซ้ำ</summary>
    public SpannableString Linked { get; set; }

    LogEntry(string text, Kind level)
    {
        Text = text;
        Level = level;
    }

    public void ApplyMatches(LogMatchResult result)
    {
        Matches = result.Matches;
        ModNames = result.ModNames;
        Linked = null;
    }

    /// <summary>
    /// บรรทัด SMAPI หน้าตาเป็น "[09:25:12 ERROR SMAPI] ข้อความ" จึงอ่านระดับจากส่วนหัวของบรรทัด
    /// </summary>
    public static LogEntry Parse(string line)
    {
        // ครอบหัวบรรทัด "[HH:MM:SS LEVEL SOURCE]" — 24 ตัวอักษรพอสำหรับอ่าน LEVEL
        string head = line.Length > 24 ? line.Substring(0, 24) : line;

        if (head.Contains("ERROR") || head.Contains("ALERT"))
            return new LogEntry(line, Kind.Error);
        if (head.Contains("WARN"))
            return new LogEntry(line, Kind.Warn);
        if (head.Contains("INFO"))
            return new LogEntry(line, Kind.Info);
        if (head.Contains("TRACE"))
            return new LogEntry(line, Kind.Trace);
        if (head.Contains("DEBUG"))
            return new LogEntry(line, Kind.Debug);

        return new LogEntry(line, Kind.Other);
    }
}
