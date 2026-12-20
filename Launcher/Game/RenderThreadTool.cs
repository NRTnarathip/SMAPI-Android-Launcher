using System;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace Launcher.Game;

/// <summary>
/// รองรับ RenderOnUIThread=false (game loop รันบน dedicated worker thread ของ MonoGame):
/// GameView.Run() ต้องเรียก Resume() ก่อน ไม่งั้น worker เห็น state Exited_GameThread แล้วปิดตัวเอง (จอดำ)
/// ส่วน game-thread identity / Game1.IsOnMainThread patch ย้ายไปอยู่ฝั่ง SMAPI แล้ว
/// (src/SMAPI/Android/Threading/GameThreadAffinity.cs)
/// </summary>
internal static class RenderThreadTool
{
    public static void Apply(Harmony harmony)
    {
        var run = AccessTools.Method(typeof(MonoGameAndroidGameView), nameof(MonoGameAndroidGameView.Run), Type.EmptyTypes);
        if (run is null)
        {
            Console.WriteLine("MonoGameAndroidGameView.Run not found; render thread patch disabled");
            return;
        }

        harmony.Patch(run, prefix: new HarmonyMethod(AccessTools.Method(typeof(RenderThreadTool), nameof(BeforeRun))));
        Console.WriteLine("RenderThreadTool.Apply()");
    }

    static void BeforeRun(MonoGameAndroidGameView __instance)
    {
        if (!__instance.RenderOnUIThread)
        {
            Console.WriteLine("RenderThreadTool: Resume() before Run()");
            __instance.Resume();
        }
    }
}
