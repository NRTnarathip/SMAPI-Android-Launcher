using System.Collections.Generic;
using Xamarin.Essentials;

namespace Launcher;

/// <summary>
/// Looks up UI text in the current language. Keys are the English source strings and English is
/// the default, so a missing entry simply falls back to English. See Launcher/docs/localization.md.
/// </summary>
internal static class L10nTool
{
    public const string DefaultCode = "en";

    /// <summary>Language code and its display name written in that language.</summary>
    public static readonly (string Code, string Name)[] Languages =
    {
        ("en", "English"),
        ("zh-CN", "简体中文"),
        ("zh-TW", "繁體中文"),
        ("ja", "日本語"),
        ("ru", "Русский"),
        ("vi", "Tiếng Việt"),
    };

    public static string Current { get; private set; } = DefaultCode;

    static readonly Dictionary<string, Dictionary<string, string>> Table = new()
    {
        ["zh-CN"] = new Dictionary<string, string>
        {
            ["Home"] = "首页",
            ["Mods"] = "模组",
            ["Log"] = "日志",
            ["Settings"] = "设置",
            ["Cancel"] = "取消",
            ["OK"] = "确定",
            ["Delete"] = "删除",
            ["Enable"] = "启用",
            ["Disable"] = "禁用",
            ["All"] = "全部",
            ["Installed"] = "已安装",
            ["Missing"] = "未安装",
            ["Download"] = "下载",
            ["New Version"] = "新版本",
            ["Latest"] = "已是最新",
            ["Check Update"] = "检查更新",
            ["Checking…"] = "检查中…",
            ["Game version "] = "游戏版本 ",
            ["Play Game"] = "开始游戏",
            ["Download Game From Store"] = "从商店下载游戏",
            ["Please Update Game"] = "请更新游戏",
            ["SMAPI is not installed. Install SMAPI from the SMAPI card first."] = "尚未安装 SMAPI，请先在 SMAPI 卡片中安装。",
            [" is not supported. Please update Stardew Valley."] = " 不受支持，请更新《星露谷物语》。",
            ["Search mods"] = "搜索模组",
            ["No mods found."] = "未找到模组。",
            ["Reinstall"] = "重新安装",
            ["Uninstall"] = "卸载",
            ["Theme"] = "主题",
            ["Dark"] = "深色",
            ["Christmas"] = "圣诞",
            ["Screen Orientation"] = "屏幕方向",
            ["Auto"] = "自动",
            ["Portrait"] = "竖屏",
            ["Landscape"] = "横屏",
            ["Play Game Shortcut"] = "开始游戏快捷方式",
            ["Add to Home Screen"] = "添加到主屏幕",
            ["Language"] = "语言",
            ["Install"] = "安装",
            ["Saves"] = "存档",
            ["Export"] = "导出",
            ["Install Debug Log"] = "安装调试日志",
            ["View Log"] = "查看日志",
            ["+ Add"] = "+ 添加",
            ["All ({0})"] = "全部（{0}）",
            ["Enable ({0})"] = "启用（{0}）",
            ["Disable ({0})"] = "禁用（{0}）",
            ["Please wait, another task is still running"] = "请等待，另一个任务仍在运行",
        },
        ["zh-TW"] = new Dictionary<string, string>
        {
            ["Home"] = "首頁",
            ["Mods"] = "模組",
            ["Log"] = "日誌",
            ["Settings"] = "設定",
            ["Cancel"] = "取消",
            ["OK"] = "確定",
            ["Delete"] = "刪除",
            ["Enable"] = "啟用",
            ["Disable"] = "停用",
            ["All"] = "全部",
            ["Installed"] = "已安裝",
            ["Missing"] = "未安裝",
            ["Download"] = "下載",
            ["New Version"] = "新版本",
            ["Latest"] = "已是最新",
            ["Check Update"] = "檢查更新",
            ["Checking…"] = "檢查中…",
            ["Game version "] = "遊戲版本 ",
            ["Play Game"] = "開始遊戲",
            ["Download Game From Store"] = "從商店下載遊戲",
            ["Please Update Game"] = "請更新遊戲",
            ["SMAPI is not installed. Install SMAPI from the SMAPI card first."] = "尚未安裝 SMAPI，請先在 SMAPI 卡片中安裝。",
            [" is not supported. Please update Stardew Valley."] = " 不受支援，請更新《星露谷物語》。",
            ["Search mods"] = "搜尋模組",
            ["No mods found."] = "找不到模組。",
            ["Reinstall"] = "重新安裝",
            ["Uninstall"] = "解除安裝",
            ["Theme"] = "主題",
            ["Dark"] = "深色",
            ["Christmas"] = "聖誕",
            ["Screen Orientation"] = "螢幕方向",
            ["Auto"] = "自動",
            ["Portrait"] = "直向",
            ["Landscape"] = "橫向",
            ["Play Game Shortcut"] = "開始遊戲捷徑",
            ["Add to Home Screen"] = "加入主畫面",
            ["Language"] = "語言",
            ["Install"] = "安裝",
            ["Saves"] = "存檔",
            ["Export"] = "匯出",
            ["Install Debug Log"] = "安裝除錯日誌",
            ["View Log"] = "檢視日誌",
            ["+ Add"] = "+ 新增",
            ["All ({0})"] = "全部（{0}）",
            ["Enable ({0})"] = "啟用（{0}）",
            ["Disable ({0})"] = "停用（{0}）",
            ["Please wait, another task is still running"] = "請稍候，另一個工作仍在執行",
        },
        ["ja"] = new Dictionary<string, string>
        {
            ["Home"] = "ホーム",
            ["Mods"] = "MOD",
            ["Log"] = "ログ",
            ["Settings"] = "設定",
            ["Cancel"] = "キャンセル",
            ["OK"] = "OK",
            ["Delete"] = "削除",
            ["Enable"] = "有効にする",
            ["Disable"] = "無効にする",
            ["All"] = "すべて",
            ["Installed"] = "インストール済み",
            ["Missing"] = "未インストール",
            ["Download"] = "ダウンロード",
            ["New Version"] = "新しいバージョン",
            ["Latest"] = "最新です",
            ["Check Update"] = "更新を確認",
            ["Checking…"] = "確認中…",
            ["Game version "] = "ゲームのバージョン ",
            ["Play Game"] = "ゲームを開始",
            ["Download Game From Store"] = "ストアからゲームをダウンロード",
            ["Please Update Game"] = "ゲームを更新してください",
            ["SMAPI is not installed. Install SMAPI from the SMAPI card first."] = "SMAPIがインストールされていません。先にSMAPIカードからインストールしてください。",
            [" is not supported. Please update Stardew Valley."] = " はサポートされていません。スターデューバレーを更新してください。",
            ["Search mods"] = "MODを検索",
            ["No mods found."] = "MODが見つかりません。",
            ["Reinstall"] = "再インストール",
            ["Uninstall"] = "アンインストール",
            ["Theme"] = "テーマ",
            ["Dark"] = "ダーク",
            ["Christmas"] = "クリスマス",
            ["Screen Orientation"] = "画面の向き",
            ["Auto"] = "自動",
            ["Portrait"] = "縦向き",
            ["Landscape"] = "横向き",
            ["Play Game Shortcut"] = "ゲーム開始ショートカット",
            ["Add to Home Screen"] = "ホーム画面に追加",
            ["Language"] = "言語",
            ["Install"] = "インストール",
            ["Saves"] = "セーブデータ",
            ["Export"] = "エクスポート",
            ["Install Debug Log"] = "インストールのデバッグログ",
            ["View Log"] = "ログを表示",
            ["+ Add"] = "+ 追加",
            ["All ({0})"] = "すべて（{0}）",
            ["Enable ({0})"] = "有効（{0}）",
            ["Disable ({0})"] = "無効（{0}）",
            ["Please wait, another task is still running"] = "別のタスクが実行中です。しばらくお待ちください",
        },
        ["ru"] = new Dictionary<string, string>
        {
            ["Home"] = "Главная",
            ["Mods"] = "Моды",
            ["Log"] = "Журнал",
            ["Settings"] = "Настройки",
            ["Cancel"] = "Отмена",
            ["OK"] = "ОК",
            ["Delete"] = "Удалить",
            ["Enable"] = "Включить",
            ["Disable"] = "Отключить",
            ["All"] = "Все",
            ["Installed"] = "Установлено",
            ["Missing"] = "Не установлено",
            ["Download"] = "Скачать",
            ["New Version"] = "Новая версия",
            ["Latest"] = "Актуальная версия",
            ["Check Update"] = "Проверить обновления",
            ["Checking…"] = "Проверка…",
            ["Game version "] = "Версия игры ",
            ["Play Game"] = "Начать игру",
            ["Download Game From Store"] = "Скачать игру из магазина",
            ["Please Update Game"] = "Обновите игру",
            ["SMAPI is not installed. Install SMAPI from the SMAPI card first."] = "SMAPI не установлен. Сначала установите его в карточке SMAPI.",
            [" is not supported. Please update Stardew Valley."] = " не поддерживается. Обновите Stardew Valley.",
            ["Search mods"] = "Поиск модов",
            ["No mods found."] = "Моды не найдены.",
            ["Reinstall"] = "Переустановить",
            ["Uninstall"] = "Удалить",
            ["Theme"] = "Тема",
            ["Dark"] = "Тёмная",
            ["Christmas"] = "Рождество",
            ["Screen Orientation"] = "Ориентация экрана",
            ["Auto"] = "Авто",
            ["Portrait"] = "Портрет",
            ["Landscape"] = "Ландшафт",
            ["Play Game Shortcut"] = "Ярлык запуска игры",
            ["Add to Home Screen"] = "Добавить на главный экран",
            ["Language"] = "Язык",
            ["Install"] = "Установить",
            ["Saves"] = "Сохранения",
            ["Export"] = "Экспорт",
            ["Install Debug Log"] = "Журнал отладки установки",
            ["View Log"] = "Открыть журнал",
            ["+ Add"] = "+ Добавить",
            ["All ({0})"] = "Все ({0})",
            ["Enable ({0})"] = "Включено ({0})",
            ["Disable ({0})"] = "Отключено ({0})",
            ["Please wait, another task is still running"] = "Подождите, другая задача ещё выполняется",
        },
        ["vi"] = new Dictionary<string, string>
        {
            ["Home"] = "Trang chủ",
            ["Mods"] = "Mod",
            ["Log"] = "Nhật ký",
            ["Settings"] = "Cài đặt",
            ["Cancel"] = "Hủy",
            ["OK"] = "OK",
            ["Delete"] = "Xóa",
            ["Enable"] = "Bật",
            ["Disable"] = "Tắt",
            ["All"] = "Tất cả",
            ["Installed"] = "Đã cài đặt",
            ["Missing"] = "Chưa cài đặt",
            ["Download"] = "Tải xuống",
            ["New Version"] = "Phiên bản mới",
            ["Latest"] = "Đã là mới nhất",
            ["Check Update"] = "Kiểm tra cập nhật",
            ["Checking…"] = "Đang kiểm tra…",
            ["Game version "] = "Phiên bản trò chơi ",
            ["Play Game"] = "Chơi game",
            ["Download Game From Store"] = "Tải game từ cửa hàng",
            ["Please Update Game"] = "Vui lòng cập nhật game",
            ["SMAPI is not installed. Install SMAPI from the SMAPI card first."] = "Chưa cài SMAPI. Vui lòng cài từ thẻ SMAPI trước.",
            [" is not supported. Please update Stardew Valley."] = " không được hỗ trợ. Vui lòng cập nhật Stardew Valley.",
            ["Search mods"] = "Tìm mod",
            ["No mods found."] = "Không tìm thấy mod.",
            ["Reinstall"] = "Cài lại",
            ["Uninstall"] = "Gỡ cài đặt",
            ["Theme"] = "Chủ đề",
            ["Dark"] = "Tối",
            ["Christmas"] = "Giáng sinh",
            ["Screen Orientation"] = "Hướng màn hình",
            ["Auto"] = "Tự động",
            ["Portrait"] = "Dọc",
            ["Landscape"] = "Ngang",
            ["Play Game Shortcut"] = "Lối tắt chơi game",
            ["Add to Home Screen"] = "Thêm vào màn hình chính",
            ["Language"] = "Ngôn ngữ",
            ["Install"] = "Cài đặt",
            ["Saves"] = "Bản lưu",
            ["Export"] = "Xuất",
            ["Install Debug Log"] = "Nhật ký gỡ lỗi cài đặt",
            ["View Log"] = "Xem nhật ký",
            ["+ Add"] = "+ Thêm",
            ["All ({0})"] = "Tất cả ({0})",
            ["Enable ({0})"] = "Bật ({0})",
            ["Disable ({0})"] = "Tắt ({0})",
            ["Please wait, another task is still running"] = "Vui lòng đợi, một tác vụ khác vẫn đang chạy",
        },
    };

    /// <summary>Call once before any UI is built (LauncherActivity.OnCreate).</summary>
    public static void Init()
    {
        var saved = Preferences.Get("app_language", null);
        Current = IsSupported(saved) ? saved : Detect();
    }

    public static void Set(string code)
    {
        Current = IsSupported(code) ? code : DefaultCode;
        Preferences.Set("app_language", Current);
    }

    /// <summary>Matches the system language; anything else stays English.</summary>
    static string Detect()
    {
        var lang = (Java.Util.Locale.Default?.ToString() ?? "").Replace('_', '-');
        if (lang.StartsWith("zh"))
        {
            return lang.StartsWith("zh-TW") || lang.StartsWith("zh-HK") || lang.StartsWith("zh-MO")
                ? "zh-TW"
                : "zh-CN";
        }

        foreach (var (code, _) in Languages)
            if (lang.StartsWith(code))
                return code;

        return DefaultCode;
    }

    static bool IsSupported(string code)
    {
        return code == DefaultCode || (code is not null && Table.ContainsKey(code));
    }

    /// <summary>Returns the translation of <paramref name="key"/>, or the key itself.</summary>
    public static string T(string key)
    {
        if (Current == DefaultCode)
            return key;
        if (Table.TryGetValue(Current, out var dict) && dict.TryGetValue(key, out var value))
            return value;
        return key;
    }
}
