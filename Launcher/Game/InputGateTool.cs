using System;
using HarmonyLib;
using StardewValley;
using StardewValley.Menus;

namespace Launcher.Game;

/// <summary>
/// ปิด touch/hover ที่ window เกมระหว่างโหลด (ก่อน title menu พร้อม หรือ loadingMode)
/// เพื่อไม่ให้ Android input dispatch timeout 5 วิ กลายเป็น ANR dialog ตอน main thread ค้างโหลด mod/asset
/// </summary>
internal static class InputGateTool
{
    static bool _inputEnabled;
    static bool _titleReady;
    static int _lastMode = -1;

    public static void Reset()
    {
        _inputEnabled = false;
        _titleReady = false;
        _lastMode = -1;
    }

    public static void Apply(Harmony harmony)
    {
        var update = AccessTools.Method(typeof(Game1), nameof(Game1.Instance_Update));
        if (update is null)
        {
            Console.WriteLine("Game1.Instance_Update not found; input gate disabled");
            return;
        }

        var prefix = new HarmonyMethod(AccessTools.Method(typeof(InputGateTool), nameof(BeforeGameUpdate)));
        harmony.Patch(update, prefix: prefix);
    }

    static void BeforeGameUpdate()
    {
        var activity = SMAPIActivity.Instance;
        if (activity is null)
            return;

        bool enabled = IsReadyForInput();
        if (enabled == _inputEnabled)
            return;

        _inputEnabled = enabled;
        activity.SetGameInputEnabled(enabled);
    }

    static bool IsReadyForInput()
    {
        int mode = Game1.gameMode;

        if (mode == 0)
        {
            // latch หลัง title พร้อม: เปิด submenu (Load/New Game) แล้ว condition จะไม่จริงแต่ต้องกดได้ต่อ
            if (_lastMode != 0)
                _titleReady = false;
            if (!_titleReady && IsTitleMenuReady())
                _titleReady = true;
        }
        else
        {
            _titleReady = false;
        }

        _lastMode = mode;

        return mode switch
        {
            0 => _titleReady,
            6 => false, // loadingMode
            _ => true,
        };
    }

    static bool IsTitleMenuReady()
    {
        return Game1.activeClickableMenu is TitleMenu titleMenu
            && TitleMenu.subMenu is null
            && titleMenu.titleInPosition
            && titleMenu.buttonsToShow >= TitleMenu.numberOfButtons
            && !titleMenu.isTransitioningButtons
            && !titleMenu.transitioningCharacterCreationMenu
            && titleMenu.logoFadeTimer <= 0
            && titleMenu.fadeFromWhiteTimer <= 0;
    }
}
