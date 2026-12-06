using Android.Content;
using Android.Views;
using System.Collections.Generic;

namespace Launcher.UI;

/// <summary>
/// แถวปุ่มแนวนอนที่ตัดบรรทัดให้เองเมื่อพื้นที่ไม่พอ (คล้าย CSS flex-wrap)
/// LinearLayout แนวนอนธรรมดาวัดปุ่มตัวท้ายด้วยความกว้างที่เหลือน้อยมาก
/// พอข้อความยาวขึ้น (เช่น ภาษาญี่ปุ่น) ปุ่มตัวสุดท้ายจะถูกบีบจนเหลือแค่สี่เหลี่ยมว่าง ๆ ตัวหนังสือหาย
/// </summary>
public class ActionFlowRow : ViewGroup
{
    /// <summary>จัดแต่ละบรรทัดไว้กลางความกว้างของแถว แทนการชิดซ้าย</summary>
    public bool CenterChildren { get; set; }

    public ActionFlowRow(Context context) : base(context)
    {
    }

    protected override LayoutParams GenerateDefaultLayoutParams()
    {
        return new MarginLayoutParams(LayoutParams.WrapContent, LayoutParams.WrapContent);
    }

    protected override LayoutParams GenerateLayoutParams(LayoutParams p)
    {
        return new MarginLayoutParams(p);
    }

    protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
    {
        var widthMode = MeasureSpec.GetMode(widthMeasureSpec);
        var widthSize = MeasureSpec.GetSize(widthMeasureSpec);
        int available = widthMode == MeasureSpecMode.Unspecified
            ? int.MaxValue
            : widthSize - PaddingLeft - PaddingRight;

        int x = 0, y = 0, lineHeight = 0, contentWidth = 0;
        for (int i = 0; i < ChildCount; i++)
        {
            var child = GetChildAt(i);
            if (child.Visibility == ViewStates.Gone)
                continue;
            // วัดให้เต็มความกว้างที่มี ไม่ใช่แค่ส่วนที่เหลือของบรรทัดปัจจุบัน
            MeasureChildWithMargins(child, widthMeasureSpec, 0, heightMeasureSpec, 0);

            var lp = (MarginLayoutParams)child.LayoutParameters;
            int w = child.MeasuredWidth + lp.LeftMargin + lp.RightMargin;
            int h = child.MeasuredHeight + lp.TopMargin + lp.BottomMargin;

            if (x > 0 && x + w > available)
            {
                // บรรทัดนี้เต็มแล้ว: ปุ่มถัดไปขึ้นบรรทัดใหม่ด้วยความกว้างเต็มของตัวเอง
                contentWidth = System.Math.Max(contentWidth, x);
                y += lineHeight;
                x = 0;
                lineHeight = 0;
            }

            x += w;
            lineHeight = System.Math.Max(lineHeight, h);
        }
        contentWidth = System.Math.Max(contentWidth, x);
        y += lineHeight;

        int width = widthMode == MeasureSpecMode.Exactly
            ? widthSize
            : ResolveSize(contentWidth + PaddingLeft + PaddingRight, widthMeasureSpec);
        int height = ResolveSize(PaddingTop + y + PaddingBottom, heightMeasureSpec);
        SetMeasuredDimension(width, height);
    }

    protected override void OnLayout(bool changed, int l, int t, int r, int b)
    {
        int available = r - l - PaddingLeft - PaddingRight;

        // แบ่งเป็นบรรทัดก่อน เพื่อรู้ความกว้างรวมของแต่ละบรรทัด (ใช้จัดกลาง)
        var lines = new List<(int Start, int End, int Width, int Height)>();
        int x = 0, lineStart = 0, lineWidth = 0, lineHeight = 0;
        for (int i = 0; i < ChildCount; i++)
        {
            var child = GetChildAt(i);
            if (child.Visibility == ViewStates.Gone)
                continue;
            var lp = (MarginLayoutParams)child.LayoutParameters;
            int w = child.MeasuredWidth + lp.LeftMargin + lp.RightMargin;
            int h = child.MeasuredHeight + lp.TopMargin + lp.BottomMargin;

            if (x > 0 && x + w > available)
            {
                lines.Add((lineStart, i, lineWidth, lineHeight));
                lineStart = i;
                lineWidth = 0;
                lineHeight = 0;
                x = 0;
            }

            x += w;
            lineWidth = System.Math.Max(lineWidth, x);
            lineHeight = System.Math.Max(lineHeight, h);
        }
        if (lineStart < ChildCount)
            lines.Add((lineStart, ChildCount, lineWidth, lineHeight));

        int y = 0;
        foreach (var line in lines)
        {
            int offset = CenterChildren ? System.Math.Max(0, (available - line.Width) / 2) : 0;
            int cx = offset;
            for (int i = line.Start; i < line.End; i++)
            {
                var child = GetChildAt(i);
                if (child.Visibility == ViewStates.Gone)
                    continue;
                var lp = (MarginLayoutParams)child.LayoutParameters;
                int left = PaddingLeft + cx + lp.LeftMargin;
                int top = PaddingTop + y + lp.TopMargin;
                child.Layout(left, top, left + child.MeasuredWidth, top + child.MeasuredHeight);
                cx += child.MeasuredWidth + lp.LeftMargin + lp.RightMargin;
            }
            y += line.Height;
        }
    }
}
