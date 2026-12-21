using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Widget;
using AndroidX.RecyclerView.Widget;
using Google.Android.Material.Dialog;
using Launcher.Tool;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xamarin.Essentials;

namespace Launcher.UI.Pages;


internal sealed class ModManagerPage : LinearLayout
{
    const int PageSize = 30;
    const string SortModePrefKey = "mod_manager_sort_mode";
    const string SortDescendingPrefKey = "mod_manager_sort_descending";

    const int MenuSortDate = 11;
    const int MenuSortName = 12;
    const int MenuSortSize = 13;

    const int FilterAll = 0;
    const int FilterEnabled = 1;
    const int FilterDisabled = 2;

    private enum SortMode { Date, Name, Size }

    private readonly Context _context;
    private readonly List<ModInfo> _mods = new();
    private readonly List<ModInfo> _visibleMods = new(); // ผลหลังกรองด้วยคำค้น (ยังไม่แบ่งหน้า)
    private readonly List<ModInfo> _pageMods = new();    // เฉพาะ mod ของหน้าที่กำลังดูอยู่ (ตัวที่ list แสดง)
    private readonly ModAdapter _adapter;
    private readonly LinearLayout _emptyView;
    private readonly TextView _emptyText;
    private readonly TextView _emptyHint;
    private readonly TextView _sortButton;
    private readonly TextView _installButton;
    private readonly LinearLayout _noModsBanner;
    private readonly RecyclerView _list;
    private readonly RecyclerScrollBar _scrollBar;
    private readonly PagerBar _pager;
    private readonly EditText _searchInput;
    private readonly ImageView _searchClear;
    private readonly TextView[] _filterChips = new TextView[3];
    private int _filter = FilterAll;
    private SortMode _sortMode = SortMode.Date;
    private bool _sortDescending = true;
    private int _page;
    private int _blinkToken;
    private int _refreshToken;
    private bool _loading;
    private bool _loadedOnce;
    private bool _noModsEnabled;
    private string _pendingScrollToMod;

    /// <summary>เรียกบน UI thread หลังโหลดรายการ mod รอบล่าสุดเสร็จ (ให้หน้า Log อัปเดตชื่อ mod ที่ highlight)</summary>
    public Action OnModsLoaded { get; set; }

    public ModManagerPage(Context context) : base(context)
    {
        _context = context;
        _sortMode = LoadSortMode();
        _sortDescending = Preferences.Get(SortDescendingPrefKey, true);
        Orientation = Orientation.Vertical;
        SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent);

        // ===== Header (ใช้ PageHeader ร่วมกับ HomePage เพื่อให้ title ตรงกัน) =====
        var pageHeader = new PageHeader(context, L10nTool.T("Mods"));
        _installButton = CreateInstallButton(context);
        _sortButton = CreateSortButton(context);
        pageHeader.Actions.AddView(_installButton);
        pageHeader.Actions.AddView(_sortButton);

        AddView(pageHeader, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));

        // ---- filter chips: All / Enable / Disable (สไตล์เดียวกับ Log page, แสดงจำนวนด้วย) ----
        var chipsRow = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        chipsRow.SetGravity(GravityFlags.CenterVertical);
        chipsRow.SetPadding(
            UI.Dp(context, 16), UI.Dp(context, 10),
            UI.Dp(context, 16), 0);
        for (int filter = FilterAll; filter <= FilterDisabled; filter++)
        {
            var chip = CreateFilterChip(context, filter);
            _filterChips[filter] = chip;
            chipsRow.AddView(chip);
        }
        AddView(chipsRow);

        // ---- ช่องค้นหา อยู่ติดใต้ header ----
        var searchBar = new LinearLayout(context) { Orientation = Orientation.Horizontal };
        searchBar.SetGravity(GravityFlags.CenterVertical);
        searchBar.SetMinimumHeight(UI.Dp(context, 44));
        searchBar.SetPadding(
            UI.Dp(context, 12), 0, UI.Dp(context, 4), 0);
        searchBar.Background = LauncherTheme.CreateSurfaceDrawable(
            context, LauncherTheme.SurfaceVariantHex, LauncherTheme.ChipRadiusDp);
        AddView(searchBar, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            LeftMargin = UI.Dp(context, 16),
            RightMargin = UI.Dp(context, 16),
            TopMargin = UI.Dp(context, 10),
            BottomMargin = UI.Dp(context, 2)
        });

        var searchIcon = new ImageView(context);
        searchIcon.SetImageResource(Resource.Drawable.ic_search);
        searchIcon.SetColorFilter(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        searchIcon.LayoutParameters = new LinearLayout.LayoutParams(
            UI.Dp(context, 18), UI.Dp(context, 18));
        searchBar.AddView(searchIcon);

        _searchInput = new EditText(context)
        {
            Hint = L10nTool.T("Search mods"),
            Background = null,
            ImeOptions = Android.Views.InputMethods.ImeAction.Search,
            InputType = InputTypes.ClassText
        };
        _searchInput.SetSingleLine(true);
        _searchInput.SetTextSize(ComplexUnitType.Sp, 14);
        _searchInput.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        _searchInput.SetHintTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        _searchInput.SetPadding(UI.Dp(context, 10), 0, 0, 0);
        _searchInput.LayoutParameters = new LinearLayout.LayoutParams(
            0, ViewGroup.LayoutParams.WrapContent, 1f);
        _searchInput.TextChanged += OnSearchTextChanged;
        searchBar.AddView(_searchInput);

        _searchClear = new ImageView(context);
        _searchClear.SetImageResource(Resource.Drawable.ic_close);
        _searchClear.SetColorFilter(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        _searchClear.SetPadding(
            UI.Dp(context, 10), UI.Dp(context, 10),
            UI.Dp(context, 10), UI.Dp(context, 10));
        _searchClear.Visibility = ViewStates.Gone;
        _searchClear.ContentDescription = "Clear search";
        _searchClear.Click += (s, e) => _searchInput.Text = "";
        searchBar.AddView(_searchClear, new LinearLayout.LayoutParams(
            UI.Dp(context, 38), UI.Dp(context, 38)));

        // ---- แบนเนอร์เตือนเมื่อเปิด "Disable All Mods" ใน Settings ----
        _noModsBanner = CreateNoModsBanner(context);
        _noModsBanner.Visibility = ViewStates.Gone;
        AddView(_noModsBanner, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            LeftMargin = UI.Dp(context, 16),
            RightMargin = UI.Dp(context, 16),
            TopMargin = UI.Dp(context, 10)
        });

        // ---- Body: list + empty state ซ้อนกันใน FrameLayout ----
        var body = new FrameLayout(context);
        AddView(body, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, 0, 1f));

        _adapter = new ModAdapter(context, _pageMods, OnClickedModItem, ToggleMod);
        _list = new RecyclerView(context);
        _list.SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        // ไม่เว้น padding ขวา: ให้การ์ดห่างขอบจอเท่าขอบซ้าย (8dp จาก margin ของการ์ด)
        _list.SetPadding(0, UI.Dp(context, 12), 0, UI.Dp(context, 16));
        _list.SetClipToPadding(true);
        _list.SetLayoutManager(new LinearLayoutManager(context));
        _list.SetAdapter(_adapter);

        // ปิด change animation เพื่อให้ NotifyItemChanged (toggle on/off) อัปเดตสีทันที
        if (_list.GetItemAnimator() is SimpleItemAnimator animator)
            animator.SupportsChangeAnimations = false;
        body.AddView(_list, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent));

        var emptyView = new LinearLayout(context) { Orientation = Orientation.Vertical };
        emptyView.SetGravity(GravityFlags.Center);
        _emptyView = emptyView;

        _emptyText = new TextView(context) { Text = L10nTool.T("No mods found.") };
        _emptyText.SetTextSize(ComplexUnitType.Sp, 16);
        _emptyText.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextPrimaryHex));
        _emptyText.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        _emptyText.Gravity = GravityFlags.Center;
        emptyView.AddView(_emptyText);

        _emptyHint = new TextView(context) { Text = "Tap + to install your first mod." };
        _emptyHint.SetTextSize(ComplexUnitType.Sp, 13);
        _emptyHint.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        _emptyHint.Gravity = GravityFlags.Center;
        _emptyHint.SetPadding(0, UI.Dp(context, 6), 0, 0);
        emptyView.AddView(_emptyHint);

        body.AddView(emptyView, new FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.MatchParent));
        // ซ่อนไว้ก่อนจนกว่า refresh รอบแรกจะเสร็จ (กัน "No mods found." แวบขึ้นระหว่างโหลด)
        _emptyView.Visibility = ViewStates.Gone;

        // scrollbar อยู่ชิดขอบขวาจอ (thumb อยู่ในช่องว่าง 8dp ของการ์ดพอดี ไม่ทับสวิตช์)
        _scrollBar = RecyclerScrollBar.Attach(body, _list);

        // ===== Pager bar (แบบเดียวกับหน้า Log) =====
        AddView(PagerBar.CreateDivider(context));

        _pager = new PagerBar(context, _list,
            onFirst: () => GoToPage(0),
            onPrev: () => GoToPage(_page - 1),
            onNext: () => GoToPage(_page + 1),
            onLast: GoToLastMod);
        AddView(_pager, new LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent));
    }

    public void Refresh() => RefreshMods();

    /// <summary>โหลดรายการครั้งแรกถ้ายังไม่เคยโหลด (ใช้เมื่อต้องใช้ชื่อ mod โดยไม่เปิดแท็บ Mods)</summary>
    public void EnsureLoaded()
    {
        if (_loadedOnce || _loading)
            return;
        RefreshMods();
    }

    /// <summary>ชื่อม็อดที่ติดตั้งอยู่ทั้งหมด (ใช้ให้ log รู้ว่าจะ highlight ชื่อไหน)</summary>
    public IReadOnlyList<string> GetModNames()
    {
        var names = new List<string>(_mods.Count);
        foreach (var mod in _mods)
            if (!string.IsNullOrEmpty(mod.NameUIText))
                names.Add(mod.NameUIText);
        return names;
    }

    /// <summary>เลื่อน list ไปที่ mod ที่ชื่อตรงกัน (ข้ามหน้าให้เอง); ไม่มีคำค้นค้างอยู่</summary>
    public void ScrollToMod(string modName)
    {
        if (_searchInput.Text?.Length > 0)
            _searchInput.Text = "";

        _pendingScrollToMod = modName;
        if (_loading is false)
            ApplyPendingScroll();
    }

    /// <summary>ทำ scroll-to-mod ที่ค้างอยู่หลังรายการโหลดเสร็จ (ตอนกดชื่อ mod จากหน้า Log)</summary>
    void ApplyPendingScroll()
    {
        string modName = _pendingScrollToMod;
        if (modName is null)
            return;
        _pendingScrollToMod = null;

        int index = _visibleMods.FindIndex(m =>
            string.Equals(m.NameUIText, modName, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return;

        int targetPage = index / PageSize;
        if (targetPage != _page)
        {
            _page = targetPage;
            RefreshView(scrollToTop: false);
        }

        // รอ layout รอบนี้จบก่อน ไม่งั้น scroll ไปตำแหน่งที่ item ยังไม่ถูกสร้าง
        int position = index % PageSize;
        int token = ++_blinkToken;
        _list.Post(() =>
        {
            _list.ScrollToPosition(position);
            BlinkWhenReady(position, token, 0);
        });
    }

    /// <summary>รอจน item ถูก layout จริงแล้วค่อยกระพริบ (FindViewHolder คืน null ก่อนหน้านั้น)</summary>
    void BlinkWhenReady(int position, int token, int attempt)
    {
        if (token != _blinkToken)
            return;

        if (_list.FindViewHolderForAdapterPosition(position) is ModViewHolder)
        {
            BlinkStep(position, 0);
            return;
        }

        // ลองใหม่สั้น ๆ ไม่เกิน ~1 วินาที
        if (attempt < 20)
            _list.PostDelayed(() => BlinkWhenReady(position, token, attempt + 1), 50);
    }

    /// <summary>กระพริบการ์ด mod ที่เพิ่งวาปมา 3 รอบใน 1 วินาที</summary>
    void BlinkStep(int position, int step)
    {
        // หา holder ใหม่ทุก step: list อาจ rebind/สลับลำดับระหว่างกระพริบ
        bool on = step % 2 == 0;
        if (_list.FindViewHolderForAdapterPosition(position) is ModViewHolder holder)
            SetModHighlight(holder.ItemView, on);

        if (step >= 5)
            return;

        _list.PostDelayed(() => BlinkStep(position, step + 1), 166);
    }

    private TextView CreateInstallButton(Context context)
    {
        var button = new TextView(context)
        {
            Text = L10nTool.T("+ Add"),
            Gravity = GravityFlags.Center,
            Clickable = true,
            Focusable = true
        };
        button.SetTextSize(ComplexUnitType.Sp, 12);
        button.SetTextColor(LauncherTheme.Parse(LauncherTheme.AccentHex));
        button.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        button.SetPadding(
            UI.Dp(context, 12), UI.Dp(context, 9),
            UI.Dp(context, 12), UI.Dp(context, 9));
        button.Background = UI.CreateRippleDrawable(
            context, LauncherTheme.StatusOkBackgroundHex, LauncherTheme.ChipRadiusDp,
            LauncherTheme.StatusOkTextHex);
        button.ContentDescription = "Install mod";
        button.LayoutParameters = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.WrapContent,
            ViewGroup.LayoutParams.WrapContent)
        { RightMargin = UI.Dp(context, 8) };
        button.Click += InstallButton_Click;
        // กดค้าง = ดู install debug log (ไว้ให้ผู้ใช้ส่ง log ตอนติดตั้งไม่ทำงาน)
        button.LongClick += (s, e) =>
        {
            InstallDebug.ShowDialog();
            e.Handled = true;
        };
        return button;
    }

    private TextView CreateSortButton(Context context)
    {
        var button = new TextView(context)
        {
            Gravity = GravityFlags.Center,
            Clickable = true,
            Focusable = true
        };
        button.SetTextSize(ComplexUnitType.Sp, 12);
        button.SetTextColor(LauncherTheme.Parse(LauncherTheme.HeaderTextHex));
        button.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        button.SetPadding(
            UI.Dp(context, 12), UI.Dp(context, 9),
            UI.Dp(context, 12), UI.Dp(context, 9));
        button.Background = UI.CreateRippleDrawable(
            context, LauncherTheme.HeaderPillHex, LauncherTheme.ChipRadiusDp);
        button.Click += SortButton_Click;
        return button;
    }

    static LinearLayout CreateNoModsBanner(Context context)
    {
        var banner = new LinearLayout(context) { Orientation = Orientation.Vertical };
        banner.SetPadding(UI.Dp(context, 12), UI.Dp(context, 10),
                          UI.Dp(context, 12), UI.Dp(context, 10));

        var background = new GradientDrawable();
        background.SetShape(ShapeType.Rectangle);
        background.SetCornerRadius(UI.Dp(context, LauncherTheme.ChipRadiusDp));
        background.SetColor(LauncherTheme.Parse(LauncherTheme.StatusErrorBackgroundHex));
        background.SetStroke(UI.Dp(context, 1), LauncherTheme.Parse(LauncherTheme.WarningTextHex));
        banner.Background = background;

        var title = new TextView(context) { Text = "All mods are disabled" };
        title.SetTextSize(ComplexUnitType.Sp, 14);
        title.SetTextColor(LauncherTheme.Parse(LauncherTheme.WarningTextHex));
        title.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        banner.AddView(title);

        var hint = new TextView(context)
        {
            Text = "The game will start without loading any mods. Re-enable them in Settings."
        };
        hint.SetTextSize(ComplexUnitType.Sp, 12);
        hint.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextSecondaryHex));
        hint.SetPadding(0, UI.Dp(context, 4), 0, 0);
        banner.AddView(hint);

        return banner;
    }

    void SortButton_Click(object sender, EventArgs e)
    {
        var popup = new Android.Widget.PopupMenu(_context, _sortButton);
        popup.Menu!.Add(0, MenuSortDate, 0, SortMenuTitle(SortMode.Date));
        popup.Menu.Add(0, MenuSortName, 1, SortMenuTitle(SortMode.Name));
        popup.Menu.Add(0, MenuSortSize, 2, SortMenuTitle(SortMode.Size));
        popup.Menu.SetGroupCheckable(0, true, true);
        popup.Menu.FindItem(CurrentSortMenuItemId)?.SetChecked(true);

        popup.MenuItemClick += (s, args) =>
        {
            SortMode selected;
            switch (args.Item!.ItemId)
            {
                case MenuSortDate: selected = SortMode.Date; break;
                case MenuSortName: selected = SortMode.Name; break;
                case MenuSortSize: selected = SortMode.Size; break;
                default: return;
            }

            if (selected == _sortMode)
            {
                // กดโหมดเดิมซ้ำ = สลับทิศทาง
                _sortDescending = !_sortDescending;
            }
            else
            {
                _sortMode = selected;
                _sortDescending = DefaultDescending(selected);
            }

            SaveSortState();
            ApplySort();
        };

        popup.Show();
    }

    // ค่าเริ่มต้นของแต่ละโหมด: Date/Size ใหม่สุด-ใหญ่สุดก่อน, Name ก่อนตามตัวอักษร
    static bool DefaultDescending(SortMode mode) => mode != SortMode.Name;

    string SortMenuTitle(SortMode mode) =>
        mode == _sortMode ? $"{mode} {(_sortDescending ? "↓" : "↑")}" : mode.ToString();

    static SortMode LoadSortMode()
    {
        int stored = Preferences.Get(SortModePrefKey, (int)SortMode.Date);
        return Enum.IsDefined(typeof(SortMode), stored) ? (SortMode)stored : SortMode.Date;
    }

    void SaveSortState()
    {
        Preferences.Set(SortModePrefKey, (int)_sortMode);
        Preferences.Set(SortDescendingPrefKey, _sortDescending);
    }

    int CurrentSortMenuItemId => _sortMode switch
    {
        SortMode.Name => MenuSortName,
        SortMode.Size => MenuSortSize,
        _ => MenuSortDate,
    };

    void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _searchClear.Visibility = string.IsNullOrEmpty(e.Text?.ToString())
            ? ViewStates.Gone
            : ViewStates.Visible;
        ApplyList();
    }

    /// <summary>กรองตามคำค้น → เรียง → กลับไปหน้าแรก</summary>
    void ApplyList()
    {
        string query = (_searchInput.Text ?? "").Trim();

        _visibleMods.Clear();
        foreach (var mod in _mods)
        {
            if (_filter == FilterEnabled && !mod.Enabled)
                continue;
            if (_filter == FilterDisabled && mod.Enabled)
                continue;

            if (query.Length == 0 ||
                mod.NameUIText.Contains(query, StringComparison.OrdinalIgnoreCase))
                _visibleMods.Add(mod);
        }

        SortVisible();
        _page = 0;
        RefreshView(scrollToTop: true);

        bool hasMods = _mods.Count > 0;
        string noMatch = _filter switch
        {
            FilterEnabled => "No enabled mods.",
            FilterDisabled => "No disabled mods.",
            _ => string.Format("No mods match \"{0}\"", query),
        };
        _emptyText.Text = hasMods ? noMatch : L10nTool.T("No mods found.");
        _emptyHint.Text = hasMods
            ? (query.Length > 0 ? "Try a different name." : "Change the filter.")
            : "Tap + to install your first mod.";
    }

    /// <summary>เปลี่ยนโหมดเรียงจากเมนู — เนื้อหาเปลี่ยนลำดับทั้งชุด จึงกลับไปหน้าแรก</summary>
    void ApplySort()
    {
        SortVisible();
        _page = 0;
        RefreshView(scrollToTop: true);
    }

    /// <summary>เรียงใหม่หลังคำนวณขนาดเสร็จ โดยอยู่หน้าเดิม (ตำแหน่งในหน้าเปลี่ยนแต่ไม่กระโดดหน้า)</summary>
    void ApplySortInPlace()
    {
        SortVisible();
        RefreshView(scrollToTop: false);
    }

    void SortVisible()
    {
        Comparison<ModInfo> ascending = _sortMode switch
        {
            SortMode.Name => (a, b) => string.Compare(
                a.NameUIText, b.NameUIText, StringComparison.OrdinalIgnoreCase),
            SortMode.Size => (a, b) => a.SizeBytes.CompareTo(b.SizeBytes),
            _ => (a, b) => a.LastModified.CompareTo(b.LastModified),
        };

        _visibleMods.Sort((a, b) => _sortDescending ? ascending(b, a) : ascending(a, b));
        _sortButton.Text = $"Sort: {_sortMode} {(_sortDescending ? "↓" : "↑")}";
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

    int PageCount => Math.Max(1, (int)Math.Ceiling(_visibleMods.Count / (double)PageSize));

    /// <summary>ไปหน้าสุดท้ายแล้วเลื่อนถึง mod สุดท้ายของหน้านั้น</summary>
    void GoToLastMod()
    {
        int lastPage = PageCount - 1;
        if (_page != lastPage)
        {
            _page = lastPage;
            RefreshView(scrollToTop: false);
        }

        if (_pageMods.Count > 0)
            _list.ScrollToPosition(_pageMods.Count - 1);
    }

    /// <summary>แสดงเฉพาะ mod ของหน้าปัจจุบัน + อัปเดต pager/empty state</summary>
    void RefreshView(bool scrollToTop)
    {
        int pageCount = PageCount;
        if (_page >= pageCount)
            _page = pageCount - 1;
        if (_page < 0)
            _page = 0;

        int start = _page * PageSize;
        int count = Math.Min(PageSize, Math.Max(0, _visibleMods.Count - start));

        _pageMods.Clear();
        for (int i = 0; i < count; i++)
            _pageMods.Add(_visibleMods[start + i]);
        _adapter.NotifyDataSetChanged();
        _scrollBar.ResetThumb();

        bool hasVisible = count > 0;
        _list.Visibility = hasVisible ? ViewStates.Visible : ViewStates.Gone;
        _scrollBar.Visibility = _list.Visibility;
        // invalidate หลัง layout รอบนี้ ไม่งั้น thumb ที่วาดไว้ตอน list ยังมีของเก่าจะค้าง
        _scrollBar.Post(_scrollBar.ResetThumb);
        _emptyView.Visibility = hasVisible ? ViewStates.Gone : ViewStates.Visible;

        _pager.SetPage(
            hasVisible ? $"{_page + 1}/{pageCount} · {start + 1}-{start + count}" : "0/0",
            _page > 0,
            _page < pageCount - 1);

        if (scrollToTop)
            _list.ScrollToPosition(0);
    }

    void RefreshMods()
    {
        // จำหน้า/ตำแหน่ง scroll เดิม กลับมาแท็บ Mods แล้วจะได้ไม่เด้งไปหน้าแรก
        int savedPage = _page;
        int savedPosition = 0;
        int savedOffset = 0;
        if (_list.GetLayoutManager() is LinearLayoutManager layout && layout.ItemCount > 0)
        {
            savedPosition = Math.Max(0, layout.FindFirstVisibleItemPosition());
            if (layout.FindViewByPosition(savedPosition) is View first)
                savedOffset = first.Top - _list.PaddingTop;
        }

        int token = ++_refreshToken;
        _loading = true;

        // สแกนโฟลเดอร์ + parse manifest นอก UI thread แล้วค่อยอัปเดต list บน main thread
        Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var mods = new List<ModInfo>();
            bool noMods = false;
            Exception error = null;
            Console.WriteLine("Start Refresh Mods..");
            try
            {
                var manifestFiles = new List<string>();
                ModTool.FindManifestFile(ModTool.ModsDir, manifestFiles);
                var disabledMods = DisabledModsSnapshot.Load();
                noMods = disabledMods.NoMods;
                for (int i = 0; i < manifestFiles.Count; i++)
                    mods.Add(new ModInfo(manifestFiles[i], disabledMods));
            }
            catch (Exception ex)
            {
                error = ex;
                Console.WriteLine("Refresh Mods failed: " + ex);
            }
            long elapsed = sw.ElapsedMilliseconds;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (token != _refreshToken)
                    return;

                _loading = false;
                _loadedOnce = true;
                if (error is not null)
                    ErrorDialogTool.Show(error);

                _mods.Clear();
                _mods.AddRange(mods);

                _noModsEnabled = noMods;
                _noModsBanner.Visibility = noMods ? ViewStates.Visible : ViewStates.Gone;
                _adapter.TogglesEnabled = !noMods;

                //refresh
                ApplyList();
                UpdateFilterChips();
                RestoreScroll(savedPage, savedPosition, savedOffset);
                Console.WriteLine($"Refresh Mods done: {_mods.Count} mods in {elapsed} ms");
                RecomputeModSizes(token);
                ApplyPendingScroll();
                OnModsLoaded?.Invoke();
            });
        });
    }

    /// <summary>คืนหน้าและตำแหน่ง scroll ที่กำลังดูอยู่ก่อน refresh</summary>
    void RestoreScroll(int savedPage, int position, int offset)
    {
        if (savedPage <= 0 && position <= 0)
            return;

        _page = Math.Min(savedPage, PageCount - 1);
        RefreshView(scrollToTop: false);

        if (_pageMods.Count == 0)
            return;

        int target = Math.Min(position, _pageMods.Count - 1);
        if (_list.GetLayoutManager() is LinearLayoutManager layout)
            layout.ScrollToPositionWithOffset(target, offset);
    }

    /// <summary>
    /// คำนวณขนาดโฟลเดอร์ของทุก mod ใน background thread (ใช้แสดงผลและ sort by size)
    /// แล้ว sort + rebind ใหม่บน main thread เมื่อเสร็จ
    /// </summary>
    void RecomputeModSizes(int refreshToken)
    {
        if (_mods.Count == 0)
            return;

        var snapshot = _mods.ToArray();
        Task.Run(() =>
        {
            foreach (var mod in snapshot)
                mod.ComputeSize();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (refreshToken != _refreshToken)
                    return;
                ApplySortInPlace();
            });
        });
    }

    private void OnClickedModItem(ModInfo mod, View anchor) => ShowModActions(mod, anchor);

    /// <summary>
    /// Popup แบบ anchored: โผล่ใต้กล่อง mod ที่กด ชิดขอบซ้าย
    /// ถ้าด้านล่างไม่พอจะพลิกขึ้นด้านบนของ item แทน (ไม่ให้ล้นขอบจอ)
    /// </summary>
    private void ShowModActions(ModInfo mod, View anchor)
    {
        SetModHighlight(anchor, true);

        new AnchoredMenu(_context)
            .AddItem(Resource.Drawable.ic_folder, "Open Folder", null, () => OpenModFolder(mod))
            .AddItem(Resource.Drawable.ic_code, "Edit manifest.json", null,
                () => (_context as LauncherActivity)?.ShowJsonFileEditor(mod.ManifestPath))
            .AddItem(Resource.Drawable.ic_config, "Edit JSON Files", null,
                () => (_context as LauncherActivity)?.ShowModJsonEditor(mod))
            .AddDivider()
            .AddItem(Resource.Drawable.ic_delete, L10nTool.T("Delete"),
                LauncherTheme.StatusErrorTextHex, () => OnClickDeleteMod(mod))
            .OnDismiss(() => SetModHighlight(anchor, false))
            .Show(anchor);
    }

    /// <summary>ไฮไลต์การ์ด mod ที่กำลังเปิด popup อยู่ (พื้นเขียวเข้ม)</summary>
    private void SetModHighlight(View view, bool on)
    {
        if (view is not AndroidX.CardView.Widget.CardView card)
            return;

        card.SetCardBackgroundColor(LauncherTheme.Parse(on
            ? LauncherTheme.SelectedCardBackgroundHex
            : LauncherTheme.CardBackgroundHex));
    }

    private void ToggleMod(ModInfo mod)
    {
        if (_noModsEnabled)
            return;

        mod.Enabled = !mod.Enabled;
        UpdateFilterChips();

        //อยู่ในโหมดกรองอยู่ → mod อาจหลุด/เข้าชุดที่เห็น ต้องกรองใหม่
        if (_filter != FilterAll)
        {
            ApplyList();
            return;
        }

        int position = _pageMods.IndexOf(mod);
        if (position >= 0)
            _adapter.NotifyItemChanged(position);
    }

    TextView CreateFilterChip(Context context, int filter)
    {
        var chip = new TextView(context)
        {
            Text = filter switch
            {
                FilterEnabled => L10nTool.T("Enable"),
                FilterDisabled => L10nTool.T("Disable"),
                _ => L10nTool.T("All"),
            },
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

        ApplyChipStyle(chip, _filter == filter);

        chip.Click += (s, e) =>
        {
            _filter = filter;
            for (int i = FilterAll; i <= FilterDisabled; i++)
                ApplyChipStyle(_filterChips[i], i == _filter);
            ApplyList();
        };

        return chip;
    }

    void ApplyChipStyle(TextView chip, bool selected)
    {
        chip.SetTextColor(LauncherTheme.Parse(
            selected ? LauncherTheme.AccentHex : LauncherTheme.TextSecondaryHex));

        var background = new GradientDrawable();
        background.SetShape(ShapeType.Rectangle);
        background.SetCornerRadius(UI.Dp(_context, LauncherTheme.ChipRadiusDp));
        background.SetColor(LauncherTheme.Parse(
            selected ? LauncherTheme.StatusOkBackgroundHex : LauncherTheme.SurfaceVariantHex));
        if (selected)
            background.SetStroke(UI.Dp(_context, 1),
                LauncherTheme.Parse(LauncherTheme.StatusOkTextHex));

        chip.Background = background;
    }

    void UpdateFilterChips()
    {
        int enabled = 0;
        foreach (var mod in _mods)
        {
            if (mod.Enabled)
                enabled++;
        }

        _filterChips[FilterAll].Text = string.Format(L10nTool.T("All ({0})"), _mods.Count);
        _filterChips[FilterEnabled].Text = string.Format(L10nTool.T("Enable ({0})"), enabled);
        _filterChips[FilterDisabled].Text = string.Format(
            L10nTool.T("Disable ({0})"), _mods.Count - enabled);
    }

    private void OpenModFolder(ModInfo mod)
    {
        try
        {
            FileTool.OpenAppFiles(mod.ModFolderPath);
        }
        catch (Exception)
        {
            Toast.MakeText(_context, "Failed to open mod folder", ToastLength.Short)!.Show();
        }
    }

    private void OnClickDeleteMod(ModInfo mod)
    {
        new MaterialAlertDialogBuilder(_context)
            .SetTitle("Delete Mod!")
            .SetMessage(string.Format("Do you want delete \"{0}\"?", mod.NameUIText))
            .SetPositiveButton(L10nTool.T("Delete"), (s, e) =>
            {
                if (ModInstaller.TryDeleteMod(mod.ModFolderPath))
                {
                    RefreshMods();
                }
            })
            .SetNegativeButton(L10nTool.T("Cancel"), (s, e) => { })
            .Show();
    }

    private void InstallButton_Click(object sender, System.EventArgs e)
    {
        ModInstaller.OnClickInstallMod(() =>
        {
            RefreshMods();
        });
    }
}
