using System;
using System.Threading;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;

namespace Launcher.Game;

/// <summary>
/// รองรับ RenderOnUIThread=false (game loop รันบน dedicated worker thread ของ MonoGame):
/// 1) GameView.Run() ต้องเรียก Resume() ก่อน ไม่งั้น worker เห็น state Exited_GameThread แล้วปิดตัวเอง (จอดำ)
/// 2) Game1.IsOnMainThread() เช็ค !Thread.IsBackground ซึ่ง worker thread เป็น background → false
///    ทำให้ PushUIMode/SetRenderTarget ถูกข้ามและเกมไม่วาด UI; bind thread ที่รัน Game.DoInitialize/DoUpdate
///    แล้วให้ IsOnMainThread คืน true บน thread นั้น
/// </summary>
internal static class RenderThreadTool
{
    static int _gameThreadId = -1;

    public static void Apply(Harmony harmony)
    {
        var run = AccessTools.Method(typeof(MonoGameAndroidGameView), nameof(MonoGameAndroidGameView.Run), Type.EmptyTypes);
        if (run is null)
        {
            Console.WriteLine("MonoGameAndroidGameView.Run not found; render thread patch disabled");
            return;
        }

        harmony.Patch(run, prefix: new HarmonyMethod(AccessTools.Method(typeof(RenderThreadTool), nameof(BeforeRun))));

        var doInitialize = AccessTools.Method(typeof(Microsoft.Xna.Framework.Game), "DoInitialize");
        if (doInitialize is not null)
            harmony.Patch(doInitialize, prefix: new HarmonyMethod(AccessTools.Method(typeof(RenderThreadTool), nameof(BindGameThread))));

        var doUpdate = AccessTools.Method(typeof(Microsoft.Xna.Framework.Game), "DoUpdate");
        if (doUpdate is not null)
            harmony.Patch(doUpdate, prefix: new HarmonyMethod(AccessTools.Method(typeof(RenderThreadTool), nameof(BindGameThreadIfNeeded))));

        var isOnMainThread = AccessTools.Method(typeof(Game1), nameof(Game1.IsOnMainThread));
        if (isOnMainThread is not null)
            harmony.Patch(isOnMainThread, prefix: new HarmonyMethod(AccessTools.Method(typeof(RenderThreadTool), nameof(BeforeIsOnMainThread))));
        else
            Console.WriteLine("Game1.IsOnMainThread not found; off-thread UI draws will be skipped");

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

    static void BindGameThread()
    {
        int id = Thread.CurrentThread.ManagedThreadId;
        if (id == _gameThreadId)
            return;

        _gameThreadId = id;
        Console.WriteLine("RenderThreadTool: game thread bound " + id);
    }

    static void BindGameThreadIfNeeded()
    {
        if (Thread.CurrentThread.ManagedThreadId != _gameThreadId)
            BindGameThread();
    }

    static bool BeforeIsOnMainThread(ref bool __result)
    {
        __result = _gameThreadId >= 0
            ? Thread.CurrentThread.ManagedThreadId == _gameThreadId
            : !Thread.CurrentThread.IsBackground;
        return false;
    }
}
