namespace Launcher.Game;

/// <summary>สถานะของ process นี้ ไม่ผูกกับ Activity type ใด ๆ (การแตะ type ของเกมก่อนเวลาไป init framework ล่วงหน้า)</summary>
internal static class GameSession
{
    /// <summary>process นี้เคย init SMAPI/Stardew แล้ว — init ซ้ำใน process เดียวกันไม่ได้</summary>
    public static bool HasStarted;
}
