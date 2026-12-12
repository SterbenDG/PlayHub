using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

using SD = System.Drawing;
using SDD = System.Drawing.Drawing2D;
using SDI = System.Drawing.Imaging;

[assembly: AssemblyTitle("PlayHub")]
[assembly: AssemblyDescription("Lightweight Native Windows Game Launcher")]
[assembly: AssemblyProduct("PlayHub")]
[assembly: AssemblyCompany("Sterben")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Sterben")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: AssemblyFileVersion("1.3.1.0")]

namespace PlayHub
{
    public class ShortcutItem
    {
        public string Name { get; set; }
        public string BaseName { get; set; }
        public string CleanName { get; set; }
        public string Path { get; set; }
        public string TargetPath { get; set; }
        public string WorkingFolder { get; set; }
        public string SteamAppId { get; set; }
        public string EpicAppName { get; set; }
        public string LaunchArgs { get; set; }
        public string SourceTag { get; set; }
        public string Category { get; set; }
        public ImageSource IconImage { get; set; }
        public ImageSource PosterImage { get; set; }
        public Image PosterImageControl { get; set; }
        public TextBlock PosterTitleTextBlock { get; set; }
        public TextBlock PosterMetaTextBlock { get; set; }
        public bool PosterChecked { get; set; }
        public bool IsFavorite { get; set; }
        public int PlayCount { get; set; }
        public long LastPlayedTicks { get; set; }
        public long PlaySeconds { get; set; }
        public List<string> Tags { get; set; }
        public TextBlock StarTextBlock { get; set; }
    }

    public class App : Application
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private static System.Threading.Mutex instanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null)
            {
                bool orgDesktop = false;
                string desktopOverride = null;
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--organize-desktop", StringComparison.OrdinalIgnoreCase))
                        orgDesktop = true;
                    else if (string.Equals(args[i], "--desktop-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                        desktopOverride = args[++i];
                }
                if (orgDesktop)
                {
                    try
                    {
                        new MainWindow(true, desktopOverride);
                    }
                    catch { }
                    return;
                }
            }

            bool createdNew = false;
            instanceMutex = new System.Threading.Mutex(true, @"Local\PlayHubSingleInstanceMutex", out createdNew);
            if (!createdNew)
            {
                try
                {
                    IntPtr hwnd = FindWindow(null, "PlayHub");
                    if (hwnd != IntPtr.Zero)
                    {
                        ShowWindow(hwnd, 9);
                        SetForegroundWindow(hwnd);
                    }
                }
                catch { }
                return;
            }

            string crashLog = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlayHub\\crash.log");
            try
            {
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    try { File.WriteAllText(crashLog, "Unhandled: " + e.ExceptionObject.ToString() + "\n"); } catch { }
                };

                App app = new App();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    try { File.WriteAllText(crashLog, "Dispatcher: " + e.Exception.ToString() + "\n"); } catch { }
                };

                MainWindow win = new MainWindow();
                app.Run(win);
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(crashLog, "MainCatch: " + ex.ToString() + "\n"); } catch { }
                MessageBox.Show("Fatal error starting PlayHub:\n" + ex.Message, "PlayHub Error");
            }
            finally
            {
                if (instanceMutex != null)
                {
                    try { instanceMutex.ReleaseMutex(); instanceMutex.Dispose(); } catch { }
                }
            }
        }
    }

    public class ThemePalette
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public bool IsLight { get; set; }
        public Color WindowBg { get; set; }
        public Color TitleBg { get; set; }
        public Color FooterBg { get; set; }
        public Color RootBorder { get; set; }
        public Color CardBg { get; set; }
        public Color CardHoverBg { get; set; }
        public Color CardBorder { get; set; }
        public Color InputBg { get; set; }
        public Color InputBorder { get; set; }
        public Color TabActiveBg { get; set; }
        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color TextMuted { get; set; }
        public Color AccentPrimary { get; set; }
        public Color AccentSecondary { get; set; }
        public Color MenuBg { get; set; }
        public Color MenuBorder { get; set; }
        public Color MenuHoverBg { get; set; }
        public Color StarInactive { get; set; }
    }

    public class UserSettings
    {
        public string ThemeId = "Midnight";
        public string AccentHex = "Auto";
        public string CardSize = "Medium";
        public string CornerStyle = "Rounded";
        public int OpacityPercent = 100;
        public string SortMode = "Name";
        public bool ShowHeaders = true;
        public string ViewMode = "Icons";
        public bool ShowMeta = true;
        public string BackgroundImagePath = "";
        public int BackgroundDim = 70;
        public bool AutoOrganizeDesktop = true;
        public bool ShowTrayIcon = true;
        public bool MinimizeToTrayOnLaunch = true;
        public bool AutoFetchCovers = true;
        public long LastUpdateCheckTicks = 0;
    }

    public partial class MainWindow : Window
    {
        private List<ShortcutItem> allItems = new List<ShortcutItem>();
        private List<ShortcutItem> lastFilteredItems = new List<ShortcutItem>();
        private HashSet<string> favoriteNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> hiddenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> aliasMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, int> playCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, long> lastPlayedMap = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, long> playSecondsMap = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private string overrideDesktopDir = null;
        private WrapPanel tagFilterBar;

        private string favFilePath;
        private string hiddenFilePath;
        private string settingsFilePath;
        private string statsFilePath;
        private string aliasesFilePath;
        private string foldersFilePath;
        private string customShortcutsDir;
        private string iconCacheDir;
        private string coversDir;
        private string currentFilter = "All";
        private string searchQuery = "";
        private List<string> customFolders = new List<string>();
        private List<string> steamLibraries = new List<string>();
        private List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        private System.Windows.Threading.DispatcherTimer watchDebounceTimer;

        private UserSettings userSettings = new UserSettings();
        private Dictionary<string, ThemePalette> themeMap = new Dictionary<string, ThemePalette>(StringComparer.OrdinalIgnoreCase);
        private List<ThemePalette> themeList = new List<ThemePalette>();

        private Border rootBorder;
        private Grid rootLayer;
        private Image bgImageControl;
        private Border bgTintOverlay;
        private Border titleBorder;
        private Border footerBorder;
        private Border searchBorder;
        private TextBlock brandText;
        private TextBlock subBrand;
        private Button refreshBtn;
        private Button addBtn;
        private Button settingsBtn;
        private Button minBtn;
        private Button maxBtn;
        private Button closeBtn;

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_MINMAXINFO
        {
            public WIN32_POINT ptReserved;
            public WIN32_POINT ptMaxSize;
            public WIN32_POINT ptMaxPosition;
            public WIN32_POINT ptMinTrackSize;
            public WIN32_POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct WIN32_MONITORINFO
        {
            public int cbSize;
            public WIN32_RECT rcMonitor;
            public WIN32_RECT rcWork;
            public int dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref WIN32_MONITORINFO lpmi);

        private Grid settingsOverlay;
        private Border settingsDrawer;
        private StackPanel settingsContent;

        private Grid renameOverlay;
        private Border renameBoxCard;
        private TextBox renameInput;
        private TextBlock renameTitleText;
        private ShortcutItem renameTargetItem;

        private Border toastBorder;
        private TextBlock toastText;
        private System.Windows.Threading.DispatcherTimer toastTimer;

        private StackPanel contentStack;
        private TextBox searchBox;
        private TextBlock searchPlaceholder;
        private TextBlock countBlock;
        private TextBlock statsFooter;

        private Button btnAll;
        private Button btnFav;
        private Button btnGames;
        private Button btnLaunchers;

        public MainWindow() : this(false, null)
        {
        }

        public MainWindow(bool organizeDesktopOnly) : this(organizeDesktopOnly, null)
        {
        }

        public MainWindow(bool organizeDesktopOnly, string desktopDirOverride)
        {
            overrideDesktopDir = desktopDirOverride;
            InitializeStoragePaths();

            if (organizeDesktopOnly)
            {
                LoadSettings();
                DiscoverSteamLibraries();
                LoadFavorites();
                LoadCustomFolders();
                int mg, ml, ps;
                OrganizeDesktopShortcuts(true, out mg, out ml, out ps);
                return;
            }

            Title = "PlayHub";
            Width = 980;
            Height = 700;
            MinWidth = 720;
            MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            AllowDrop = true;
            DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effects = DragDropEffects.Copy;
                else
                    e.Effects = DragDropEffects.None;
                e.Handled = true;
            };
            Drop += (s, e) => HandleWindowDrop(e);

            SourceInitialized += (s, e) =>
            {
                HwndSource hs = PresentationSource.FromVisual(this) as HwndSource;
                if (hs != null) hs.AddHook(WndProc);
            };
            StateChanged += (s, e) => UpdateMaximizeVisualState();

            Closed += (s, e) => {
                DisposeTrayIcon();
                try {
                    foreach (var w in watchers) { w.EnableRaisingEvents = false; w.Dispose(); }
                } catch { }
            };

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    if (renameOverlay != null && renameOverlay.Visibility == Visibility.Visible)
                    {
                        CloseRenameDialog();
                        e.Handled = true;
                    }
                    else if (settingsOverlay != null && settingsOverlay.Visibility == Visibility.Visible)
                    {
                        ToggleSettingsDrawer(false);
                        e.Handled = true;
                    }
                    else if (searchBox != null && !string.IsNullOrEmpty(searchBox.Text))
                    {
                        searchBox.Text = "";
                        e.Handled = true;
                    }
                }
                else if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    if (searchBox != null)
                    {
                        if (settingsOverlay != null && settingsOverlay.Visibility == Visibility.Visible)
                            ToggleSettingsDrawer(false);
                        searchBox.Focus();
                        searchBox.SelectAll();
                        e.Handled = true;
                    }
                }
                else if (e.Key == Key.F11)
                {
                    ToggleMaximizeRestore();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    if (renameOverlay != null && renameOverlay.Visibility == Visibility.Visible)
                    {
                        CommitRename();
                        e.Handled = true;
                    }
                    else if ((settingsOverlay == null || settingsOverlay.Visibility != Visibility.Visible) &&
                             lastFilteredItems.Count > 0 &&
                             searchBox != null &&
                             (searchBox.IsKeyboardFocused || !string.IsNullOrEmpty(searchQuery)))
                    {
                        LaunchItem(lastFilteredItems[0], false);
                        e.Handled = true;
                    }
                }
            };

            InitThemes();
            LoadSettings();
            DiscoverSteamLibraries();
            LoadFavorites();
            LoadHidden();
            LoadStats();
            LoadAliases();
            LoadCustomFolders();
            LoadTags();
            ScanItems();
            BuildWindowUI();
            InitializeTrayIcon();
            RefreshTagBar();
            ApplyThemeAndSettings();
            SetFilter("All");
            SetupFolderWatchers();
            CheckForUpdatesAsync(false);
        }

        private void InitializeStoragePaths()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string hubDir = System.IO.Path.Combine(appData, "PlayHub");
            string legacyDir = System.IO.Path.Combine(appData, "GameLauncher");
            Directory.CreateDirectory(hubDir);

            // Migrate user config/favorites/stats from legacy GameLauncher dir once if needed
            if (Directory.Exists(legacyDir))
            {
                string[] migFiles = new string[] { "favorites.txt", "hidden.txt", "settings.txt", "stats.txt", "aliases.txt" };
                foreach (string mf in migFiles)
                {
                    string srcFile = System.IO.Path.Combine(legacyDir, mf);
                    string dstFile = System.IO.Path.Combine(hubDir, mf);
                    if (File.Exists(srcFile) && !File.Exists(dstFile))
                    {
                        try { File.Copy(srcFile, dstFile, false); } catch { }
                    }
                }
            }

            customShortcutsDir = System.IO.Path.Combine(hubDir, "CustomShortcuts");
            Directory.CreateDirectory(customShortcutsDir);
            iconCacheDir = System.IO.Path.Combine(hubDir, "iconcache");
            coversDir = System.IO.Path.Combine(iconCacheDir, "covers");
            Directory.CreateDirectory(iconCacheDir);
            Directory.CreateDirectory(coversDir);
            string cacheMarker = System.IO.Path.Combine(iconCacheDir, ".v2");
            if (!File.Exists(cacheMarker))
            {
                try
                {
                    foreach (string oldPng in Directory.GetFiles(iconCacheDir, "*.png"))
                    {
                        try { File.Delete(oldPng); } catch { }
                    }
                    File.WriteAllText(cacheMarker, "2");
                }
                catch { }
            }
            favFilePath = System.IO.Path.Combine(hubDir, "favorites.txt");
            hiddenFilePath = System.IO.Path.Combine(hubDir, "hidden.txt");
            settingsFilePath = System.IO.Path.Combine(hubDir, "settings.txt");
            statsFilePath = System.IO.Path.Combine(hubDir, "stats.txt");
            aliasesFilePath = System.IO.Path.Combine(hubDir, "aliases.txt");
            foldersFilePath = System.IO.Path.Combine(hubDir, "folders.txt");
        }

        private bool isAutoScanning = false;
        private string lastLibrarySignature = "";

        private void SetupFolderWatchers()
        {
            foreach (FileSystemWatcher w in watchers)
            {
                try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
            }
            watchers.Clear();

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string gamesDir = System.IO.Path.Combine(desktop, "Games");
            string launchersDir = System.IO.Path.Combine(desktop, "Launchers");

            if (watchDebounceTimer == null)
            {
                watchDebounceTimer = new System.Windows.Threading.DispatcherTimer();
                watchDebounceTimer.Interval = TimeSpan.FromMilliseconds(1400);
                watchDebounceTimer.Tick += (s, e) =>
                {
                    watchDebounceTimer.Stop();
                    if (isAutoScanning) return;
                    try
                    {
                        isAutoScanning = true;
                        string prevSig = lastLibrarySignature;
                        DiscoverSteamLibraries();
                        ScanItems();
                        if (!string.Equals(prevSig, lastLibrarySignature, StringComparison.Ordinal))
                        {
                            ApplyFilter();
                        }
                    }
                    finally
                    {
                        isAutoScanning = false;
                    }
                };
            }

            SetupShortcutWatcher(desktop, true);
            SetupShortcutWatcher(gamesDir, false);
            SetupShortcutWatcher(launchersDir, false);
            SetupShortcutWatcher(customShortcutsDir, false);

            foreach (string cf in customFolders)
            {
                SetupShortcutWatcher(cf, false);
            }

            // Watch Steam appmanifest files so newly installed Steam games appear automatically
            foreach (string lib in steamLibraries)
            {
                string steamApps = System.IO.Path.Combine(lib, "steamapps");
                SetupManifestWatcher(steamApps, "appmanifest_*.acf");
            }

            // Watch Epic Games manifests
            SetupManifestWatcher(@"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests", "*.item");
        }

        private void SetupShortcutWatcher(string path, bool ignoreDeletes)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                FileSystemWatcher fsw = new FileSystemWatcher(path, "*.*");
                fsw.NotifyFilter = NotifyFilters.FileName;
                fsw.IncludeSubdirectories = false;
                fsw.EnableRaisingEvents = true;

                Action<string> triggerIfShortcut = (fullPath) =>
                {
                    if (!string.IsNullOrEmpty(fullPath))
                    {
                        string ext = System.IO.Path.GetExtension(fullPath);
                        if (!string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase))
                            return;
                    }
                    ScheduleAutoRescan();
                };

                fsw.Created += (s, e) => triggerIfShortcut(e.FullPath);
                if (!ignoreDeletes)
                {
                    fsw.Deleted += (s, e) => triggerIfShortcut(e.FullPath);
                }
                fsw.Renamed += (s, e) => triggerIfShortcut(e.FullPath);

                watchers.Add(fsw);
            }
            catch { }
        }

        private void SetupManifestWatcher(string path, string filter)
        {
            if (!Directory.Exists(path)) return;
            try
            {
                FileSystemWatcher fsw = new FileSystemWatcher(path, filter);
                fsw.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite;
                fsw.IncludeSubdirectories = false;
                fsw.EnableRaisingEvents = true;

                FileSystemEventHandler onChanged = (s, e) => ScheduleAutoRescan();
                fsw.Created += onChanged;
                fsw.Changed += onChanged;
                fsw.Deleted += onChanged;
                fsw.Renamed += (s, e) => ScheduleAutoRescan();

                watchers.Add(fsw);
            }
            catch { }
        }

        private void ScheduleAutoRescan()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!isAutoScanning && watchDebounceTimer != null)
                {
                    watchDebounceTimer.Stop();
                    watchDebounceTimer.Start();
                }
            }));
        }

        private void DiscoverSteamLibraries()
        {
            steamLibraries.Clear();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SteamPath");
                        if (val != null)
                        {
                            string sp = val.ToString().Replace('/', '\\');
                            if (Directory.Exists(sp)) steamLibraries.Add(sp);
                        }
                    }
                }
            }
            catch { }

            string defSteam = @"C:\Program Files (x86)\Steam";
            if (!steamLibraries.Contains(defSteam) && Directory.Exists(defSteam))
            {
                steamLibraries.Add(defSteam);
            }

            List<string> extra = new List<string>();
            foreach (string lib in steamLibraries)
            {
                string vdf = System.IO.Path.Combine(lib, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string[] lines = File.ReadAllLines(vdf);
                        foreach (string l in lines)
                        {
                            Match m = Regex.Match(l, @"""path""\s+""([^""]+)""");
                            if (m.Success)
                            {
                                string p = m.Groups[1].Value.Replace(@"\\", @"\");
                                if (Directory.Exists(p) && !steamLibraries.Contains(p) && !extra.Contains(p))
                                {
                                    extra.Add(p);
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            steamLibraries.AddRange(extra);
        }

        private void LoadFavorites()
        {
            favoriteNames.Clear();
            if (File.Exists(favFilePath))
            {
                try
                {
                    string[] lines = File.ReadAllLines(favFilePath);
                    foreach (string l in lines)
                    {
                        string t = l.Trim();
                        if (!string.IsNullOrEmpty(t)) favoriteNames.Add(t);
                    }
                }
                catch { }
            }
        }

        private void SaveFavorites()
        {
            try
            {
                File.WriteAllLines(favFilePath, favoriteNames);
            }
            catch { }
        }

        private void LoadHidden()
        {
            hiddenNames.Clear();
            if (File.Exists(hiddenFilePath))
            {
                try
                {
                    foreach (string l in File.ReadAllLines(hiddenFilePath))
                    {
                        string t = l.Trim();
                        if (!string.IsNullOrEmpty(t)) hiddenNames.Add(t);
                    }
                }
                catch { }
            }
        }

        private void SaveHidden()
        {
            try
            {
                File.WriteAllLines(hiddenFilePath, hiddenNames);
            }
            catch { }
        }

        private Color Hex(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private Color WithAlpha(Color c, byte alpha)
        {
            return Color.FromArgb(alpha, c.R, c.G, c.B);
        }

        private SolidColorBrush MakeBrush(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private void AddTheme(ThemePalette tp)
        {
            themeList.Add(tp);
            themeMap[tp.Id] = tp;
        }

        private void InitThemes()
        {
            themeList.Clear();
            themeMap.Clear();

            AddTheme(new ThemePalette
            {
                Id = "Midnight", DisplayName = "Midnight Purple", IsLight = false,
                WindowBg = Hex("#0F1019"), TitleBg = Hex("#090A12"), FooterBg = Hex("#0C0D15"), RootBorder = Hex("#26283D"),
                CardBg = Hex("#171827"), CardHoverBg = Hex("#23253E"), CardBorder = Hex("#292A40"),
                InputBg = Hex("#161826"), InputBorder = Hex("#2E314D"), TabActiveBg = Hex("#262842"),
                TextPrimary = Hex("#F8FAFC"), TextSecondary = Hex("#94A3B8"), TextMuted = Hex("#64748B"),
                AccentPrimary = Hex("#A855F7"), AccentSecondary = Hex("#F59E0B"),
                MenuBg = Hex("#161826"), MenuBorder = Hex("#373A56"), MenuHoverBg = Hex("#2B2D4A"),
                StarInactive = Hex("#475569")
            });

            AddTheme(new ThemePalette
            {
                Id = "Cyberpunk", DisplayName = "Cyber Neon", IsLight = false,
                WindowBg = Hex("#070B14"), TitleBg = Hex("#04070E"), FooterBg = Hex("#050911"), RootBorder = Hex("#16324A"),
                CardBg = Hex("#0D1526"), CardHoverBg = Hex("#13233D"), CardBorder = Hex("#1B3654"),
                InputBg = Hex("#0B1322"), InputBorder = Hex("#1E4063"), TabActiveBg = Hex("#13304A"),
                TextPrimary = Hex("#ECFEFF"), TextSecondary = Hex("#7DD3FC"), TextMuted = Hex("#38BDF8"),
                AccentPrimary = Hex("#06B6D4"), AccentSecondary = Hex("#EC4899"),
                MenuBg = Hex("#0B1322"), MenuBorder = Hex("#1E4E6E"), MenuHoverBg = Hex("#15324E"),
                StarInactive = Hex("#335577")
            });

            AddTheme(new ThemePalette
            {
                Id = "Crimson", DisplayName = "Crimson Ember", IsLight = false,
                WindowBg = Hex("#130B0E"), TitleBg = Hex("#0B0608"), FooterBg = Hex("#0E070A"), RootBorder = Hex("#3B1C24"),
                CardBg = Hex("#1E1116"), CardHoverBg = Hex("#301921"), CardBorder = Hex("#3A1F29"),
                InputBg = Hex("#1A0F13"), InputBorder = Hex("#472430"), TabActiveBg = Hex("#401B26"),
                TextPrimary = Hex("#FFF1F2"), TextSecondary = Hex("#FDA4AF"), TextMuted = Hex("#9F5F6D"),
                AccentPrimary = Hex("#EF4444"), AccentSecondary = Hex("#F59E0B"),
                MenuBg = Hex("#1B1014"), MenuBorder = Hex("#4D2632"), MenuHoverBg = Hex("#3B1B24"),
                StarInactive = Hex("#6B3A45")
            });

            AddTheme(new ThemePalette
            {
                Id = "Emerald", DisplayName = "Emerald Matrix", IsLight = false,
                WindowBg = Hex("#08130F"), TitleBg = Hex("#040B08"), FooterBg = Hex("#060F0B"), RootBorder = Hex("#16382C"),
                CardBg = Hex("#0E2019"), CardHoverBg = Hex("#153026"), CardBorder = Hex("#1B3D30"),
                InputBg = Hex("#0B1A14"), InputBorder = Hex("#1F4738"), TabActiveBg = Hex("#163D2F"),
                TextPrimary = Hex("#ECFDF5"), TextSecondary = Hex("#6EE7B7"), TextMuted = Hex("#34D399"),
                AccentPrimary = Hex("#10B981"), AccentSecondary = Hex("#FBBF24"),
                MenuBg = Hex("#0C1C16"), MenuBorder = Hex("#224D3C"), MenuHoverBg = Hex("#173B2E"),
                StarInactive = Hex("#2D5E4C")
            });

            AddTheme(new ThemePalette
            {
                Id = "Oceanic", DisplayName = "Oceanic Blue", IsLight = false,
                WindowBg = Hex("#0A1120"), TitleBg = Hex("#060B16"), FooterBg = Hex("#080E1B"), RootBorder = Hex("#1E2E4A"),
                CardBg = Hex("#111C33"), CardHoverBg = Hex("#1A2A4A"), CardBorder = Hex("#223459"),
                InputBg = Hex("#0F182B"), InputBorder = Hex("#263C66"), TabActiveBg = Hex("#1E3561"),
                TextPrimary = Hex("#F0F9FF"), TextSecondary = Hex("#93C5FD"), TextMuted = Hex("#60A5FA"),
                AccentPrimary = Hex("#3B82F6"), AccentSecondary = Hex("#38BDF8"),
                MenuBg = Hex("#101A2E"), MenuBorder = Hex("#2A4270"), MenuHoverBg = Hex("#1E3259"),
                StarInactive = Hex("#3B5580")
            });

            AddTheme(new ThemePalette
            {
                Id = "Nordic", DisplayName = "Nordic Light", IsLight = true,
                WindowBg = Hex("#F1F5F9"), TitleBg = Hex("#E2E8F0"), FooterBg = Hex("#E8EEF5"), RootBorder = Hex("#CBD5E1"),
                CardBg = Hex("#FFFFFF"), CardHoverBg = Hex("#F8FAFC"), CardBorder = Hex("#CBD5E1"),
                InputBg = Hex("#FFFFFF"), InputBorder = Hex("#CBD5E1"), TabActiveBg = Hex("#E0E7FF"),
                TextPrimary = Hex("#0F172A"), TextSecondary = Hex("#475569"), TextMuted = Hex("#64748B"),
                AccentPrimary = Hex("#6366F1"), AccentSecondary = Hex("#D97706"),
                MenuBg = Hex("#FFFFFF"), MenuBorder = Hex("#CBD5E1"), MenuHoverBg = Hex("#EEF2FF"),
                StarInactive = Hex("#94A3B8")
            });
        }

        private ThemePalette GetActiveTheme()
        {
            ThemePalette tp;
            if (!themeMap.TryGetValue(userSettings.ThemeId, out tp))
                tp = themeList[0];
            return tp;
        }

        private Color GetActiveAccent()
        {
            if (!string.IsNullOrEmpty(userSettings.AccentHex) &&
                !string.Equals(userSettings.AccentHex, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                try { return Hex(userSettings.AccentHex); } catch { }
            }
            return GetActiveTheme().AccentPrimary;
        }

        private void LoadStats()
        {
            playCounts.Clear();
            lastPlayedMap.Clear();
            playSecondsMap.Clear();
            if (!File.Exists(statsFilePath)) return;
            try
            {
                foreach (string l in File.ReadAllLines(statsFilePath))
                {
                    string[] p = l.Split('|');
                    if (p.Length >= 3)
                    {
                        string key = p[0].Trim();
                        int cnt = 0;
                        long ticks = 0;
                        long secs = 0;
                        int.TryParse(p[1].Trim(), out cnt);
                        long.TryParse(p[2].Trim(), out ticks);
                        if (p.Length >= 4) long.TryParse(p[3].Trim(), out secs);
                        if (!string.IsNullOrEmpty(key))
                        {
                            playCounts[key] = cnt;
                            lastPlayedMap[key] = ticks;
                            playSecondsMap[key] = secs;
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveStats()
        {
            try
            {
                HashSet<string> keys = new HashSet<string>(playCounts.Keys, StringComparer.OrdinalIgnoreCase);
                foreach (string k in playSecondsMap.Keys) keys.Add(k);
                List<string> lines = new List<string>();
                foreach (string k in keys)
                {
                    int cnt = playCounts.ContainsKey(k) ? playCounts[k] : 0;
                    long ticks = lastPlayedMap.ContainsKey(k) ? lastPlayedMap[k] : 0;
                    long secs = playSecondsMap.ContainsKey(k) ? playSecondsMap[k] : 0;
                    lines.Add(k + "|" + cnt + "|" + ticks + "|" + secs);
                }
                File.WriteAllLines(statsFilePath, lines);
            }
            catch { }
        }

        private void LoadAliases()
        {
            aliasMap.Clear();
            if (!File.Exists(aliasesFilePath)) return;
            try
            {
                foreach (string l in File.ReadAllLines(aliasesFilePath))
                {
                    int idx = l.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = l.Substring(0, idx).Trim();
                    string v = l.Substring(idx + 1).Trim();
                    if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(v))
                        aliasMap[k] = v;
                }
            }
            catch { }
        }

        private void SaveAliases()
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (var kvp in aliasMap)
                {
                    lines.Add(kvp.Key + "=" + kvp.Value);
                }
                File.WriteAllLines(aliasesFilePath, lines);
            }
            catch { }
        }

        private void LoadSettings()
        {
            if (!File.Exists(settingsFilePath)) return;
            try
            {
                foreach (string line in File.ReadAllLines(settingsFilePath))
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string k = line.Substring(0, idx).Trim();
                    string v = line.Substring(idx + 1).Trim();
                    if (k == "theme" && themeMap.ContainsKey(v)) userSettings.ThemeId = v;
                    else if (k == "accent") userSettings.AccentHex = v;
                    else if (k == "cardSize") userSettings.CardSize = v;
                    else if (k == "cornerStyle") userSettings.CornerStyle = v;
                    else if (k == "opacity")
                    {
                        int op;
                        if (int.TryParse(v, out op) && op >= 75 && op <= 100) userSettings.OpacityPercent = op;
                    }
                    else if (k == "sortMode") userSettings.SortMode = v;
                    else if (k == "showHeaders") userSettings.ShowHeaders = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "viewMode") userSettings.ViewMode = v;
                    else if (k == "showMeta") userSettings.ShowMeta = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                    else if (k == "bgImage") userSettings.BackgroundImagePath = v;
                    else if (k == "bgDim")
                    {
                        int bd;
                        if (int.TryParse(v, out bd) && bd >= 20 && bd <= 95) userSettings.BackgroundDim = bd;
                    }
                    else if (k == "autoOrganizeDesktop")
                    {
                        userSettings.AutoOrganizeDesktop = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (k == "showTrayIcon")
                    {
                        userSettings.ShowTrayIcon = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (k == "minimizeToTrayOnLaunch")
                    {
                        userSettings.MinimizeToTrayOnLaunch = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (k == "autoFetchCovers")
                    {
                        userSettings.AutoFetchCovers = !string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (k == "lastUpdateCheck")
                    {
                        long t;
                        if (long.TryParse(v, out t)) userSettings.LastUpdateCheckTicks = t;
                    }
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                string[] lines = new string[] {
                    "theme=" + userSettings.ThemeId,
                    "accent=" + userSettings.AccentHex,
                    "cardSize=" + userSettings.CardSize,
                    "cornerStyle=" + userSettings.CornerStyle,
                    "opacity=" + userSettings.OpacityPercent,
                    "sortMode=" + userSettings.SortMode,
                    "showHeaders=" + (userSettings.ShowHeaders ? "true" : "false"),
                    "viewMode=" + userSettings.ViewMode,
                    "showMeta=" + (userSettings.ShowMeta ? "true" : "false"),
                    "bgImage=" + (userSettings.BackgroundImagePath ?? ""),
                    "bgDim=" + userSettings.BackgroundDim,
                    "autoOrganizeDesktop=" + (userSettings.AutoOrganizeDesktop ? "true" : "false"),
                    "showTrayIcon=" + (userSettings.ShowTrayIcon ? "true" : "false"),
                    "minimizeToTrayOnLaunch=" + (userSettings.MinimizeToTrayOnLaunch ? "true" : "false"),
                    "autoFetchCovers=" + (userSettings.AutoFetchCovers ? "true" : "false"),
                    "lastUpdateCheck=" + userSettings.LastUpdateCheckTicks
                };
                File.WriteAllLines(settingsFilePath, lines);
            }
            catch { }
        }

        private void ApplyItemMetadata(ShortcutItem item)
        {
            string key = item.BaseName;
            string customName;
            if (aliasMap.TryGetValue(key, out customName) && !string.IsNullOrEmpty(customName))
            {
                item.CleanName = customName;
            }
            else
            {
                item.CleanName = key;
            }

            item.IsFavorite = favoriteNames.Contains(key);
            int cnt;
            if (playCounts.TryGetValue(key, out cnt)) item.PlayCount = cnt;
            long ticks;
            if (lastPlayedMap.TryGetValue(key, out ticks)) item.LastPlayedTicks = ticks;
            long secs;
            if (playSecondsMap.TryGetValue(key, out secs)) item.PlaySeconds = secs;
            List<string> tList;
            item.Tags = itemTagsMap.TryGetValue(key, out tList) ? new List<string>(tList) : new List<string>();
        }

        private void LoadCustomFolders()
        {
            customFolders.Clear();
            if (!File.Exists(foldersFilePath)) return;
            try
            {
                foreach (string l in File.ReadAllLines(foldersFilePath))
                {
                    string t = l.Trim();
                    if (!string.IsNullOrEmpty(t) && Directory.Exists(t) && !customFolders.Contains(t))
                        customFolders.Add(t);
                }
            }
            catch { }
        }

        private void SaveCustomFolders()
        {
            try { File.WriteAllLines(foldersFilePath, customFolders); } catch { }
        }

        private void ScanItems()
        {
            if (userSettings.AutoOrganizeDesktop)
            {
                int mg, ml, ps;
                OrganizeDesktopShortcuts(false, out mg, out ml, out ps);
            }

            allItems.Clear();

            HashSet<string> seenSteamIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenEpicApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string gamesDir = System.IO.Path.Combine(desktop, "Games");
            string launchersDir = System.IO.Path.Combine(desktop, "Launchers");

            ScanFolder(gamesDir, "Games", seenSteamIds, seenEpicApps, seenFolders, seenNames);
            ScanFolder(customShortcutsDir, "Games", seenSteamIds, seenEpicApps, seenFolders, seenNames);
            ScanFolder(launchersDir, "Launchers", seenSteamIds, seenEpicApps, seenFolders, seenNames);

            foreach (string cf in customFolders)
            {
                ScanCustomDirectory(cf, seenSteamIds, seenEpicApps, seenFolders, seenNames);
            }

            ScanSteamLibraries(seenSteamIds, seenFolders, seenNames);
            ScanEpicGames(seenEpicApps, seenFolders, seenNames);
            ScanAdditionalStores(seenFolders, seenNames);

            allItems.RemoveAll(it => hiddenNames.Contains(it.BaseName));
            allItems.Sort((a, b) => string.Compare(a.CleanName, b.CleanName, StringComparison.OrdinalIgnoreCase));

            List<string> sigParts = new List<string>(allItems.Count);
            foreach (ShortcutItem it in allItems)
            {
                sigParts.Add(it.Category + "|" + it.CleanName + "|" + it.Path);
            }
            lastLibrarySignature = string.Join("\n", sigParts);
        }

        private void ScanCustomDirectory(string folder, HashSet<string> seenSteamIds, HashSet<string> seenEpicApps, HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;

            ScanFolder(folder, "Games", seenSteamIds, seenEpicApps, seenFolders, seenNames);

            try
            {
                string[] topExes = Directory.GetFiles(folder, "*.exe", SearchOption.TopDirectoryOnly);
                foreach (string ex in topExes)
                {
                    string baseName = System.IO.Path.GetFileNameWithoutExtension(ex);
                    if (IsHelperExeName(baseName)) continue;
                    string norm = NormalizeGameName(baseName);
                    if (seenNames.Contains(norm)) continue;

                    ShortcutItem item = new ShortcutItem
                    {
                        Name = baseName,
                        BaseName = baseName,
                        CleanName = baseName,
                        Path = ex,
                        TargetPath = ex,
                        WorkingFolder = folder,
                        SourceTag = "Local",
                        Category = "Games"
                    };
                    ApplyItemMetadata(item);
                    item.IconImage = ResolveIcon(null, ex, folder, baseName, "Games");
                    allItems.Add(item);
                    RegisterSeenItem(item, seenSteamIds, seenEpicApps, seenFolders, seenNames);
                }

                foreach (string subDir in Directory.GetDirectories(folder))
                {
                    string cleanFolder = subDir.TrimEnd('\\', '/');
                    if (seenFolders.Contains(cleanFolder)) continue;

                    string dirName = System.IO.Path.GetFileName(subDir);
                    string mainExe = FindMainGameExe(subDir, dirName);
                    if (string.IsNullOrEmpty(mainExe)) continue;

                    string norm = NormalizeGameName(dirName);
                    if (seenNames.Contains(norm)) continue;

                    ShortcutItem item = new ShortcutItem
                    {
                        Name = dirName,
                        BaseName = dirName,
                        CleanName = dirName,
                        Path = mainExe,
                        TargetPath = mainExe,
                        WorkingFolder = subDir,
                        SourceTag = "Local",
                        Category = "Games"
                    };
                    ApplyItemMetadata(item);
                    item.IconImage = ResolveIcon(null, mainExe, subDir, dirName, "Games");
                    allItems.Add(item);
                    RegisterSeenItem(item, seenSteamIds, seenEpicApps, seenFolders, seenNames);
                }
            }
            catch { }
        }

        private string NormalizeGameName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string norm = Regex.Replace(name, @"[^\p{L}\p{N}]", "").ToLowerInvariant();
            return norm;
        }

        private void RegisterSeenItem(ShortcutItem item, HashSet<string> seenSteamIds, HashSet<string> seenEpicApps, HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            if (!string.IsNullOrEmpty(item.SteamAppId)) seenSteamIds.Add(item.SteamAppId);
            if (!string.IsNullOrEmpty(item.EpicAppName)) seenEpicApps.Add(item.EpicAppName);
            if (!string.IsNullOrEmpty(item.WorkingFolder))
                seenFolders.Add(item.WorkingFolder.TrimEnd('\\', '/'));
            string norm = NormalizeGameName(item.CleanName);
            if (!string.IsNullOrEmpty(norm)) seenNames.Add(norm);
        }

        private void ScanFolder(string folder, string category, HashSet<string> seenSteamIds, HashSet<string> seenEpicApps, HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            if (!Directory.Exists(folder)) return;

            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(folder, "*.lnk"));
            files.AddRange(Directory.GetFiles(folder, "*.url"));

            foreach (string file in files)
            {
                string rawName = System.IO.Path.GetFileNameWithoutExtension(file);
                string baseName = rawName.Replace("T ", " ").Replace(".exe - Shortcut", "").Replace(" - Shortcut", "").Trim();

                string resolvedTarget = null;
                string workingFolder = null;
                string steamAppId = null;
                string epicAppName = null;
                string iconPath = ExtractShortcutInfo(file, baseName, out resolvedTarget, out workingFolder, out steamAppId, out epicAppName);

                string sourceTag = category == "Launchers" ? "Launcher" : "Local";
                if (!string.IsNullOrEmpty(steamAppId)) sourceTag = "Steam";
                else if (!string.IsNullOrEmpty(epicAppName)) sourceTag = "Epic";
                else if (!string.IsNullOrEmpty(workingFolder) && workingFolder.IndexOf("curseforge", StringComparison.OrdinalIgnoreCase) >= 0) sourceTag = "CurseForge";

                ShortcutItem item = new ShortcutItem
                {
                    Name = rawName,
                    BaseName = baseName,
                    CleanName = baseName,
                    Path = file,
                    TargetPath = resolvedTarget,
                    WorkingFolder = workingFolder,
                    SteamAppId = steamAppId,
                    EpicAppName = epicAppName,
                    SourceTag = sourceTag,
                    Category = category
                };

                ApplyItemMetadata(item);
                item.IconImage = ResolveIcon(iconPath, resolvedTarget, workingFolder, baseName, category);
                allItems.Add(item);
                RegisterSeenItem(item, seenSteamIds, seenEpicApps, seenFolders, seenNames);
            }
        }

        private bool IsSteamUtilityApp(string appId, string name)
        {
            string[] ignoredIds = new string[] {
                "228980",  // Steamworks Common Redistributables
                "1070560", "1391110", "1628350", // Steam Linux Runtime
                "1493710", "1887720", "2180100", "2348590", "2805730", // Proton
                "858260", "961940", "996510", "1113280", "1245040", "1420170", // Proton older
                "250820"   // SteamVR
            };
            foreach (string id in ignoredIds)
            {
                if (string.Equals(appId, id, StringComparison.OrdinalIgnoreCase)) return true;
            }

            if (!string.IsNullOrEmpty(name))
            {
                if (name.IndexOf("Steamworks Common Redistributables", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Dedicated Server", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Redistributable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.StartsWith("Proton ", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private void ScanSteamLibraries(HashSet<string> seenSteamIds, HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            foreach (string lib in steamLibraries)
            {
                string steamApps = System.IO.Path.Combine(lib, "steamapps");
                if (!Directory.Exists(steamApps)) continue;

                string[] manifests = null;
                try { manifests = Directory.GetFiles(steamApps, "appmanifest_*.acf"); }
                catch { continue; }

                foreach (string mf in manifests)
                {
                    try
                    {
                        string content = File.ReadAllText(mf);
                        Match mId = Regex.Match(content, @"""appid""\s+""(\d+)""");
                        Match mName = Regex.Match(content, @"""name""\s+""([^""]+)""");
                        Match mDir = Regex.Match(content, @"""installdir""\s+""([^""]+)""");
                        Match mFlags = Regex.Match(content, @"""StateFlags""\s+""(\d+)""");

                        if (!mId.Success || !mName.Success || !mDir.Success) continue;

                        string appId = mId.Groups[1].Value;
                        string gameName = mName.Groups[1].Value.Trim();
                        string installDir = mDir.Groups[1].Value.Trim();

                        // Require StateFlags bit 4 (Fully Installed) so mid-download items wait until ready
                        if (mFlags.Success)
                        {
                            int flags = 0;
                            if (int.TryParse(mFlags.Groups[1].Value, out flags) && (flags & 4) == 0)
                                continue;
                        }

                        if (IsSteamUtilityApp(appId, gameName)) continue;

                        string fullDir = System.IO.Path.Combine(steamApps, "common", installDir);
                        if (!Directory.Exists(fullDir)) continue;

                        string cleanFolder = fullDir.TrimEnd('\\', '/');
                        string normName = NormalizeGameName(gameName);
                        if (seenSteamIds.Contains(appId) || seenFolders.Contains(cleanFolder) || seenNames.Contains(normName))
                            continue;

                        string mainExe = FindMainGameExe(fullDir, gameName);
                        string iconFallback = FindSteamLibraryIcon(appId);

                        ShortcutItem item = new ShortcutItem
                        {
                            Name = gameName,
                            BaseName = gameName,
                            CleanName = gameName,
                            Path = "steam://rungameid/" + appId,
                            TargetPath = !string.IsNullOrEmpty(mainExe) ? mainExe : fullDir,
                            WorkingFolder = fullDir,
                            SteamAppId = appId,
                            SourceTag = "Steam",
                            Category = "Games"
                        };

                        ApplyItemMetadata(item);
                        item.IconImage = ResolveIcon(iconFallback, mainExe, fullDir, gameName, "Games");
                        allItems.Add(item);
                        RegisterSeenItem(item, seenSteamIds, new HashSet<string>(), seenFolders, seenNames);
                    }
                    catch { }
                }
            }
        }

        private string FindSteamPosterPath(string appId)
        {
            if (string.IsNullOrEmpty(appId)) return null;
            foreach (string lib in steamLibraries)
            {
                string cacheDir = System.IO.Path.Combine(lib, @"appcache\librarycache\" + appId);
                if (!Directory.Exists(cacheDir)) continue;
                try
                {
                    string[] preferredNames = new string[] { "library_600x900.jpg", "library_capsule.jpg", "library_600x900_2x.jpg", "library_capsule_2x.jpg" };
                    string[] allFiles = Directory.GetFiles(cacheDir, "*.jpg", SearchOption.AllDirectories);
                    foreach (string pref in preferredNames)
                    {
                        foreach (string f in allFiles)
                        {
                            if (string.Equals(System.IO.Path.GetFileName(f), pref, StringComparison.OrdinalIgnoreCase))
                                return f;
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        private ImageSource ResolvePosterImage(ShortcutItem item)
        {
            try
            {
                string safeBase = Regex.Replace(item.BaseName, @"[^\w\-]", "_");
                string customPng = System.IO.Path.Combine(coversDir, safeBase + ".png");
                if (File.Exists(customPng))
                    return LoadPosterFromFile(customPng);

                string cachedJpg = System.IO.Path.Combine(coversDir, safeBase + ".jpg");
                if (File.Exists(cachedJpg))
                    return LoadPosterFromFile(cachedJpg);

                string localCover = FindLocalGameCoverPath(item);
                if (!string.IsNullOrEmpty(localCover) && File.Exists(localCover))
                    return LoadPosterFromFile(localCover);
            }
            catch { }
            return null;
        }

        private ImageSource LoadPosterFromFile(string path)
        {
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.DecodePixelWidth = 320;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        private string FindSteamLibraryIcon(string appId)
        {
            foreach (string lib in steamLibraries)
            {
                string cacheDir = System.IO.Path.Combine(lib, @"appcache\librarycache\" + appId);
                if (Directory.Exists(cacheDir))
                {
                    try
                    {
                        string[] icos = Directory.GetFiles(cacheDir, "*.ico", SearchOption.TopDirectoryOnly);
                        if (icos.Length > 0) return icos[0];
                    }
                    catch { }
                }
            }
            return null;
        }

        private void ScanEpicGames(HashSet<string> seenEpicApps, HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            string manifestsDir = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
            if (!Directory.Exists(manifestsDir)) return;

            string[] items = null;
            try { items = Directory.GetFiles(manifestsDir, "*.item"); }
            catch { return; }

            foreach (string itemFile in items)
            {
                try
                {
                    string text = File.ReadAllText(itemFile);

                    Match mIncomplete = Regex.Match(text, @"""bIsIncompleteInstall""\s*:\s*(true|false)", RegexOptions.IgnoreCase);
                    if (mIncomplete.Success && string.Equals(mIncomplete.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Match mLoc = Regex.Match(text, @"""InstallLocation""\s*:\s*""([^""]+)""");
                    Match mName = Regex.Match(text, @"""DisplayName""\s*:\s*""([^""]+)""");
                    Match mApp = Regex.Match(text, @"""AppName""\s*:\s*""([^""]+)""");
                    Match mMainApp = Regex.Match(text, @"""MainGameAppName""\s*:\s*""([^""]+)""");
                    Match mExe = Regex.Match(text, @"""LaunchExecutable""\s*:\s*""([^""]*)""");
                    Match mNs = Regex.Match(text, @"""CatalogNamespace""\s*:\s*""([^""]+)""");
                    Match mItem = Regex.Match(text, @"""CatalogItemId""\s*:\s*""([^""]+)""");

                    if (!mLoc.Success || !mName.Success || !mApp.Success) continue;

                    string appName = mApp.Groups[1].Value.Trim();
                    string mainApp = mMainApp.Success ? mMainApp.Groups[1].Value.Trim() : appName;
                    if (!string.IsNullOrEmpty(mainApp) && !string.Equals(mainApp, appName, StringComparison.OrdinalIgnoreCase))
                        continue; // Skip DLC manifests

                    string launchRel = mExe.Success ? mExe.Groups[1].Value.Trim().Replace('/', '\\') : "";
                    if (string.IsNullOrEmpty(launchRel)) continue;

                    string installLoc = mLoc.Groups[1].Value.Replace(@"\\", @"\").Trim();
                    if (!Directory.Exists(installLoc)) continue;

                    string displayName = mName.Groups[1].Value.Trim();
                    string cleanFolder = installLoc.TrimEnd('\\', '/');
                    string normName = NormalizeGameName(displayName);
                    if (seenEpicApps.Contains(appName) || seenFolders.Contains(cleanFolder) || seenNames.Contains(normName))
                        continue;

                    string exePath = System.IO.Path.Combine(installLoc, launchRel);
                    if (!File.Exists(exePath)) exePath = FindMainGameExe(installLoc, displayName);

                    string launchTarget = exePath;
                    if (mNs.Success && mItem.Success)
                    {
                        string ns = mNs.Groups[1].Value.Trim();
                        string cid = mItem.Groups[1].Value.Trim();
                        launchTarget = "com.epicgames.launcher://apps/" + ns + "%3A" + cid + "%3A" + appName + "?action=launch&silent=true";
                    }

                    if (string.IsNullOrEmpty(launchTarget)) continue;

                    ShortcutItem item = new ShortcutItem
                    {
                        Name = displayName,
                        BaseName = displayName,
                        CleanName = displayName,
                        Path = launchTarget,
                        TargetPath = !string.IsNullOrEmpty(exePath) ? exePath : installLoc,
                        WorkingFolder = installLoc,
                        EpicAppName = appName,
                        SourceTag = "Epic",
                        Category = "Games"
                    };

                    ApplyItemMetadata(item);
                    item.IconImage = ResolveIcon(null, exePath, installLoc, displayName, "Games");
                    allItems.Add(item);
                    RegisterSeenItem(item, new HashSet<string>(), seenEpicApps, seenFolders, seenNames);
                }
                catch { }
            }
        }

        private bool IsHelperExeName(string fileNameWithoutExt)
        {
            string[] skipTokens = new string[] {
                "crash", "unity", "unins", "redist", "vcredist", "dxsetup", "dotnet",
                "anticheat", "easyanticheat", "battleye", "start_protected_game",
                "language", "cleanup", "touchup", "activation", "ealink"
            };
            foreach (string tok in skipTokens)
            {
                if (fileNameWithoutExt.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private string FindMainGameExe(string folder, string cleanName)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
            try
            {
                List<string> candidates = new List<string>();
                candidates.AddRange(Directory.GetFiles(folder, "*.exe", SearchOption.TopDirectoryOnly));

                // Also inspect common binary subdirectories if top-level has no non-helper exe
                string[] subDirs = new string[] { "bin", "bin64", "Binaries", @"Binaries\Win64" };
                foreach (string sub in subDirs)
                {
                    string sp = System.IO.Path.Combine(folder, sub);
                    if (Directory.Exists(sp))
                    {
                        candidates.AddRange(Directory.GetFiles(sp, "*.exe", SearchOption.TopDirectoryOnly));
                    }
                }

                string normTarget = NormalizeGameName(cleanName);
                string fallback = null;
                foreach (string ex in candidates)
                {
                    string fn = System.IO.Path.GetFileNameWithoutExtension(ex);
                    if (IsHelperExeName(fn)) continue;

                    if (fallback == null) fallback = ex;

                    string normExe = NormalizeGameName(fn);
                    if (!string.IsNullOrEmpty(normTarget) && !string.IsNullOrEmpty(normExe))
                    {
                        if (normExe.IndexOf(normTarget, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            normTarget.IndexOf(normExe, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (fn.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0)
                                return ex;
                        }
                    }
                }

                // Prefer non-launcher fallback if available
                foreach (string ex in candidates)
                {
                    string fn = System.IO.Path.GetFileNameWithoutExtension(ex);
                    if (IsHelperExeName(fn)) continue;
                    if (fn.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0)
                        return ex;
                }

                return fallback;
            }
            catch { }
            return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint PrivateExtractIcons(
            string lpszFile, int nIconIndex, int cxIcon, int cyIcon,
            IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private bool IsBlankBitmap(BitmapSource bs)
        {
            if (bs == null || bs.PixelWidth <= 0 || bs.PixelHeight <= 0) return true;
            try
            {
                FormatConvertedBitmap fmt = new FormatConvertedBitmap(bs, PixelFormats.Bgra32, null, 0);
                int w = fmt.PixelWidth;
                int h = fmt.PixelHeight;
                int stride = w * 4;
                byte[] pixels = new byte[stride * h];
                fmt.CopyPixels(pixels, stride, 0);

                int nonBlank = 0;
                int total = w * h;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];
                    byte a = pixels[i + 3];
                    if (a > 20 && (r > 8 || g > 8 || b > 8))
                    {
                        nonBlank++;
                    }
                }
                return nonBlank < Math.Max(8, total / 100);
            }
            catch
            {
                return false;
            }
        }

        private BitmapSource ExtractIconFromIcoFile(string icoPath)
        {
            if (string.IsNullOrEmpty(icoPath) || !File.Exists(icoPath)) return null;
            try
            {
                using (FileStream fs = File.OpenRead(icoPath))
                {
                    IconBitmapDecoder dec = new IconBitmapDecoder(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    BitmapFrame best = null;
                    foreach (BitmapFrame frame in dec.Frames)
                    {
                        if (best == null || frame.PixelWidth > best.PixelWidth)
                            best = frame;
                    }
                    if (best != null && !IsBlankBitmap(best))
                    {
                        BitmapFrame frozen = BitmapFrame.Create(best);
                        frozen.Freeze();
                        return frozen;
                    }
                }
            }
            catch { }

            return ExtractHighResIconFromBinary(icoPath);
        }

        private BitmapSource ExtractHighResIconFromBinary(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;

            int[] sizes = new int[] { 128, 96, 64, 48, 32 };
            foreach (int sz in sizes)
            {
                try
                {
                    IntPtr[] hIcons = new IntPtr[1];
                    uint[] ids = new uint[1];
                    uint count = PrivateExtractIcons(filePath, 0, sz, sz, hIcons, ids, 1, 0);
                    if (count > 0 && hIcons[0] != IntPtr.Zero)
                    {
                        try
                        {
                            BitmapSource bs = Imaging.CreateBitmapSourceFromHIcon(
                                hIcons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            bs.Freeze();
                            if (!IsBlankBitmap(bs)) return bs;
                        }
                        finally
                        {
                            DestroyIcon(hIcons[0]);
                        }
                    }
                }
                catch { }
            }

            try
            {
                using (SD.Icon ico = SD.Icon.ExtractAssociatedIcon(filePath))
                {
                    if (ico != null)
                    {
                        using (SD.Bitmap bmp = ico.ToBitmap())
                        {
                            ImageSource src = ConvertBitmapToSource(bmp);
                            BitmapSource bs = src as BitmapSource;
                            if (bs != null && !IsBlankBitmap(bs))
                            {
                                bs.Freeze();
                                return bs;
                            }
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        private void SaveBitmapSourceToPng(BitmapSource bs, string cachePath)
        {
            try
            {
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bs));
                using (FileStream fs = File.Create(cachePath))
                {
                    enc.Save(fs);
                }
            }
            catch { }
        }

        private ImageSource ResolveIcon(string iconSource, string targetExe, string workingFolder, string cleanName, string category)
        {
            string safeName = Regex.Replace(cleanName, @"[^\w\-]", "_");
            string cachePath = System.IO.Path.Combine(iconCacheDir, safeName + ".png");

            if (File.Exists(cachePath))
            {
                try
                {
                    return LoadBitmapFromFile(cachePath);
                }
                catch { }
            }

            BitmapSource icoResult = null;
            // 1. Try explicit icon source (.ico or .exe) if valid and not cmd.exe
            if (!string.IsNullOrEmpty(iconSource) && File.Exists(iconSource) && iconSource.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) < 0)
            {
                if (iconSource.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    icoResult = ExtractIconFromIcoFile(iconSource);
                }
                else
                {
                    icoResult = ExtractHighResIconFromBinary(iconSource);
                }
            }

            // If .ico is small (e.g. Steam 32x32 .ico), see if game .exe has a sharper 128x128 icon
            if (icoResult == null || icoResult.PixelWidth < 48)
            {
                BitmapSource exeResult = null;
                if (!string.IsNullOrEmpty(targetExe) && File.Exists(targetExe) &&
                    targetExe.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) < 0 &&
                    targetExe.IndexOf("system32", StringComparison.OrdinalIgnoreCase) < 0 &&
                    !string.Equals(targetExe, iconSource, StringComparison.OrdinalIgnoreCase))
                {
                    exeResult = ExtractHighResIconFromBinary(targetExe);
                }

                if (exeResult == null && !string.IsNullOrEmpty(workingFolder) && Directory.Exists(workingFolder))
                {
                    string bestExe = FindMainGameExe(workingFolder, cleanName);
                    if (!string.IsNullOrEmpty(bestExe) && File.Exists(bestExe) &&
                        !string.Equals(bestExe, targetExe, StringComparison.OrdinalIgnoreCase))
                    {
                        exeResult = ExtractHighResIconFromBinary(bestExe);
                    }
                }

                if (exeResult != null && (icoResult == null || exeResult.PixelWidth > icoResult.PixelWidth))
                {
                    icoResult = exeResult;
                }
            }

            if (icoResult != null)
            {
                SaveBitmapSourceToPng(icoResult, cachePath);
                return icoResult;
            }

            // 4. Fallback: Letter badge with crisp high-dpi gradient
            using (SD.Bitmap badge = CreateLetterBadge(cleanName, category))
            {
                try { badge.Save(cachePath, SDI.ImageFormat.Png); } catch { }
                return ConvertBitmapToSource(badge);
            }
        }

        private string ExtractEpicAppNameFromUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            Match m = Regex.Match(url, @"com\.epicgames\.launcher://apps/([^?\s""]+)", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            string decoded = Uri.UnescapeDataString(m.Groups[1].Value);
            string[] parts = decoded.Split(':');
            return parts.Length >= 3 ? parts[2] : null;
        }

        private static string CleanShortcutDisplayName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "";
            return rawName.Replace("T ", " ").Replace(".exe - Shortcut", "").Replace(" - Shortcut", "").Trim();
        }

        private string ExtractShortcutInfo(string shortcutFilename, string cleanName, out string targetPath, out string workingFolder, out string steamAppId, out string epicAppName)
        {
            string rawTarget;
            string rawUrlOrArgs;
            return ExtractShortcutDetails(shortcutFilename, cleanName, out targetPath, out workingFolder, out steamAppId, out epicAppName, out rawTarget, out rawUrlOrArgs);
        }

        private string ExtractShortcutDetails(string shortcutFilename, string cleanName, out string targetPath, out string workingFolder, out string steamAppId, out string epicAppName, out string rawTarget, out string rawUrlOrArgs)
        {
            targetPath = null;
            workingFolder = null;
            steamAppId = null;
            epicAppName = null;
            rawTarget = null;
            rawUrlOrArgs = null;
            string iconFile = null;
            try
            {
                if (shortcutFilename.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                {
                    string[] urlLines = File.ReadAllLines(shortcutFilename);
                    string urlVal = null;
                    foreach (string line in urlLines)
                    {
                        if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                        {
                            urlVal = line.Substring(4).Trim();
                        }
                        else if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                        {
                            string p = line.Substring(9).Trim();
                            if (!string.IsNullOrEmpty(p) && File.Exists(p))
                                iconFile = p;
                        }
                    }

                    rawTarget = urlVal;
                    rawUrlOrArgs = urlVal;

                    if (!string.IsNullOrEmpty(urlVal))
                    {
                        targetPath = urlVal;
                        Match mSteam = Regex.Match(urlVal, @"steam://rungameid/(\d+)");
                        if (mSteam.Success)
                        {
                            steamAppId = mSteam.Groups[1].Value;
                            workingFolder = ResolveSteamFolder(steamAppId);
                        }
                        else if (urlVal.IndexOf("com.epicgames.launcher://", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            epicAppName = ExtractEpicAppNameFromUrl(urlVal);
                            workingFolder = ResolveEpicFolder(cleanName, urlVal);
                        }
                        else if (urlVal.IndexOf("curseforge://", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            workingFolder = ResolveCurseForgeFolder(cleanName);
                        }
                    }

                    string bestExe = FindMainGameExe(workingFolder, cleanName);
                    if (!string.IsNullOrEmpty(bestExe))
                    {
                        targetPath = bestExe;
                    }

                    return iconFile;
                }

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(shortcutFilename);
                targetPath = shortcut.TargetPath;
                rawTarget = targetPath;
                string args = shortcut.Arguments;
                rawUrlOrArgs = args;
                string workDir = shortcut.WorkingDirectory;
                string iconLoc = shortcut.IconLocation;

                if (!string.IsNullOrEmpty(iconLoc))
                {
                    string[] parts = iconLoc.Split(',');
                    if (parts.Length > 0)
                    {
                        string p = parts[0].Trim();
                        if (!string.IsNullOrEmpty(p) && File.Exists(p))
                        {
                            iconFile = p;
                        }
                    }
                }

                // Check if target is a wrapper (cmd.exe or powershell.exe)
                bool isCmdWrapper = !string.IsNullOrEmpty(targetPath) &&
                    (targetPath.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     targetPath.IndexOf("powershell.exe", StringComparison.OrdinalIgnoreCase) >= 0);

                if (isCmdWrapper && !string.IsNullOrEmpty(args))
                {
                    // Check for steam URL
                    Match mSteam = Regex.Match(args, @"steam://rungameid/(\d+)");
                    if (mSteam.Success)
                    {
                        steamAppId = mSteam.Groups[1].Value;
                        targetPath = "steam://rungameid/" + steamAppId;
                        workingFolder = ResolveSteamFolder(steamAppId);
                    }
                    // Check for Epic URL
                    else if (args.IndexOf("com.epicgames.launcher://", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        epicAppName = ExtractEpicAppNameFromUrl(args);
                        workingFolder = ResolveEpicFolder(cleanName, args);
                        targetPath = workingFolder;
                    }
                    // Check for CurseForge URL
                    else if (args.IndexOf("curseforge://", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        workingFolder = ResolveCurseForgeFolder(cleanName);
                        targetPath = workingFolder;
                    }
                    else
                    {
                        Match mStart = Regex.Match(args, @"start\s+""""\s+""([^""]+)""");
                        if (mStart.Success)
                        {
                            targetPath = mStart.Groups[1].Value;
                        }
                    }
                }

                // Direct file target
                if (!string.IsNullOrEmpty(targetPath) && !targetPath.StartsWith("steam://", StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(targetPath))
                    {
                        if (string.IsNullOrEmpty(workingFolder))
                            workingFolder = System.IO.Path.GetDirectoryName(targetPath);
                    }
                    else if (Directory.Exists(targetPath))
                    {
                        if (string.IsNullOrEmpty(workingFolder))
                            workingFolder = targetPath;
                    }
                }

                // Check shortcut WorkingDirectory
                if (string.IsNullOrEmpty(workingFolder) && !string.IsNullOrEmpty(workDir) && Directory.Exists(workDir))
                {
                    if (workDir.IndexOf("System32", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        workingFolder = workDir;
                    }
                }

                // If working folder found, try to locate main game executable
                if (!string.IsNullOrEmpty(workingFolder) && Directory.Exists(workingFolder))
                {
                    string best = FindMainGameExe(workingFolder, cleanName);
                    if (best != null && (string.IsNullOrEmpty(targetPath) || targetPath.StartsWith("steam://", StringComparison.OrdinalIgnoreCase) || isCmdWrapper))
                    {
                        targetPath = best;
                    }
                }
            }
            catch { }

            return iconFile;
        }

        private List<string> GetEpicInstallRoots()
        {
            List<string> roots = new List<string>();
            try
            {
                string manifestsDir = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
                if (!Directory.Exists(manifestsDir)) return roots;
                foreach (string itemFile in Directory.GetFiles(manifestsDir, "*.item"))
                {
                    try
                    {
                        string text = File.ReadAllText(itemFile);
                        Match mLoc = Regex.Match(text, @"""InstallLocation""\s*:\s*""([^""]+)""");
                        if (mLoc.Success)
                        {
                            string loc = mLoc.Groups[1].Value.Replace(@"\\", @"\").TrimEnd('\\', '/');
                            if (!string.IsNullOrEmpty(loc)) roots.Add(loc);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return roots;
        }

        private bool IsPathInsideRoot(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            string p = path.Replace('/', '\\').TrimEnd('\\');
            string r = root.Replace('/', '\\').TrimEnd('\\');
            return p.Equals(r, StringComparison.OrdinalIgnoreCase) ||
                   p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private bool HasGameEngineMarkers(string targetExe, string workingFolder)
        {
            if (!string.IsNullOrEmpty(targetExe))
            {
                string fn = System.IO.Path.GetFileName(targetExe);
                if (fn.EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase) ||
                    fn.EndsWith("-WinGDK-Shipping.exe", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            List<string> dirsToCheck = new List<string>();
            if (!string.IsNullOrEmpty(targetExe))
            {
                try
                {
                    string exeDir = System.IO.Path.GetDirectoryName(targetExe);
                    if (!string.IsNullOrEmpty(exeDir) && Directory.Exists(exeDir))
                    {
                        dirsToCheck.Add(exeDir);
                        string parent = System.IO.Path.GetDirectoryName(exeDir);
                        if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent) && parent.Length > 3)
                            dirsToCheck.Add(parent);
                    }
                }
                catch { }
            }
            if (!string.IsNullOrEmpty(workingFolder) && Directory.Exists(workingFolder) && !dirsToCheck.Contains(workingFolder))
            {
                dirsToCheck.Add(workingFolder);
            }

            string[] markerDlls = new string[] {
                "UnityPlayer.dll", "steam_api64.dll", "steam_api.dll", "steamclient64.dll",
                "EOSSDK-Win64-Shipping.dll", "EOSSDK-Win32-Shipping.dll", "Galaxy64.dll", "Galaxy.dll",
                "bink2w64.dll", "bink2w32.dll", "binkw32.dll", "nvngx_dlss.dll",
                "amd_fidelityfx_dx12.dll", "libxess.dll", "fmod.dll", "fmod64.dll",
                "fmodstudio.dll", "AkSoundEngine.dll", "XInput1_3.dll",
                "PhysX3_x64.dll", "PhysX3Common_x64.dll", "d3dx9_43.dll"
            };

            foreach (string dir in dirsToCheck)
            {
                try
                {
                    foreach (string dll in markerDlls)
                    {
                        if (File.Exists(System.IO.Path.Combine(dir, dll)))
                            return true;
                    }
                    if (Directory.Exists(System.IO.Path.Combine(dir, "Content\\Paks")) ||
                        Directory.Exists(System.IO.Path.Combine(dir, "Engine\\Binaries")))
                        return true;

                    foreach (string sub in Directory.GetDirectories(dir, "*_Data", SearchOption.TopDirectoryOnly))
                    {
                        if (File.Exists(System.IO.Path.Combine(sub, "globalgamemanagers")) ||
                            Directory.Exists(System.IO.Path.Combine(sub, "Managed")))
                            return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private string ClassifyDesktopShortcut(string cleanName, string targetPath, string workingFolder, string steamAppId, string epicAppName, string rawTarget, string rawUrlOrArgs, List<string> epicRoots)
        {
            if (string.IsNullOrEmpty(cleanName)) return null;

            string lowerName = cleanName.Trim().ToLowerInvariant();
            if (lowerName == "playhub" || lowerName == "uninstall playhub") return null;
            if (lowerName.StartsWith("uninstall ") || lowerName.StartsWith("remove ")) return null;

            string rawLower = (rawTarget ?? "").ToLowerInvariant();
            string resolvedLower = (targetPath ?? "").ToLowerInvariant();
            string argsLower = (rawUrlOrArgs ?? "").ToLowerInvariant();
            string folderLower = (workingFolder ?? "").ToLowerInvariant();

            if (rawLower.EndsWith("playhub.exe") || rawLower.EndsWith("uninstall.exe") ||
                resolvedLower.EndsWith("playhub.exe") || resolvedLower.EndsWith("uninstall.exe"))
                return null;

            // Leave standard HTTP/HTTPS web links untouched on Desktop
            if (rawLower.StartsWith("http://") || rawLower.StartsWith("https://"))
                return null;

            // Explicit non-game desktop application exclusions
            string rawExeName = "";
            try { rawExeName = System.IO.Path.GetFileNameWithoutExtension(rawTarget ?? "").ToLowerInvariant(); } catch { }
            string resExeName = "";
            try { resExeName = System.IO.Path.GetFileNameWithoutExtension(targetPath ?? "").ToLowerInvariant(); } catch { }

            string[] excludedExes = new string[] {
                "chrome", "msedge", "firefox", "brave", "opera", "vivaldi",
                "discord", "telegram", "whatsapp", "zoom", "teams", "ms-teams", "slack",
                "spotify", "vlc", "obs64", "obs32", "code", "devenv", "notepad++", "notepad",
                "winrar", "7zfm", "qbittorrent", "utorrent", "photoshop", "blender",
                "winword", "excel", "powerpnt", "outlook", "onedrive", "explorer",
                "nvidia app", "geforce experience", "radeonsoftware", "anydesk",
                "teamviewer", "rustdesk", "parsec", "putty", "filezilla", "wt", "pwsh"
            };
            foreach (string ex in excludedExes)
            {
                if (rawExeName == ex || resExeName == ex) return null;
            }

            // 1. Game launch URL protocols or per-game arguments take precedence over launcher checks
            if (!string.IsNullOrEmpty(steamAppId) || !string.IsNullOrEmpty(epicAppName))
                return "Games";

            if (argsLower.Contains("curseforge://") ||
                argsLower.Contains("uplay://launch") ||
                argsLower.Contains("origin://launchgame") ||
                argsLower.Contains("origin2://game/launch") ||
                argsLower.Contains("ea://launch") ||
                argsLower.Contains("goggalaxy://opengameview") ||
                argsLower.Contains("battlenet://") ||
                argsLower.Contains("--launch-product=") ||
                argsLower.Contains("-epicapp=") ||
                argsLower.Contains("-rungameid"))
                return "Games";

            // 2. Known game launchers & mod managers -> Launchers
            string[] launcherExes = new string[] {
                "steam", "epicgameslauncher", "galaxyclient", "eadesktop", "ealauncher",
                "origin", "ubisoftconnect", "upc", "uplay", "battle.net", "battle.net launcher",
                "riotclientservices", "riotclientux", "xboxpcapp", "playnite.desktopapp",
                "playnite.fullscreenapp", "heroic", "curseforge", "vortex", "modorganizer",
                "modrinth app", "prismlauncher", "multimc", "atlauncher", "gdlauncher",
                "minecraftlauncher", "ragemp_v", "fivem", "redm", "altv", "wgc", "lgc",
                "hyp", "itch", "amazon games", "rockstarservice", "plariumplay",
                "faceit", "tlauncher", "lunar client", "badlion client"
            };
            foreach (string le in launcherExes)
            {
                if (rawExeName == le || resExeName == le)
                    return "Launchers";
            }

            if ((rawExeName == "launcherpatcher" || resExeName == "launcherpatcher") &&
                (resolvedLower.Contains("\\rockstar games\\") || folderLower.Contains("\\rockstar games\\")))
                return "Launchers";

            string normName = NormalizeGameName(cleanName);
            string[] launcherNormNames = new string[] {
                "steam", "epicgameslauncher", "goggalaxy", "ea", "eaapp", "origin",
                "ubisoftconnect", "uplay", "battlenet", "rockstargameslauncher",
                "riotclient", "xbox", "playnite", "heroicgameslauncher", "heroic",
                "curseforge", "vortex", "modorganizer", "modrinth", "modrinthapp",
                "prismlauncher", "multimc", "atlauncher", "gdlauncher",
                "minecraftlauncher", "ragemultiplayer", "fivem", "redm", "altv",
                "novarplauncher", "amazongames", "itch", "hoyoplay",
                "wargamingnetgamecenter", "lestagamecenter", "vkplay",
                "tlauncher", "lunarclient", "badlionclient"
            };
            foreach (string ln in launcherNormNames)
            {
                if (normName == ln) return "Launchers";
            }

            if (lowerName.EndsWith(" rp launcher") || lowerName.EndsWith(" game launcher"))
                return "Launchers";

            // 3. Known game library folders, custom folders, favorites, or game engine markers -> Games
            foreach (string lib in steamLibraries)
            {
                string common = System.IO.Path.Combine(lib, @"steamapps\common");
                if (IsPathInsideRoot(targetPath, common) || IsPathInsideRoot(workingFolder, common))
                    return "Games";
            }

            foreach (string er in epicRoots)
            {
                if (IsPathInsideRoot(targetPath, er) || IsPathInsideRoot(workingFolder, er))
                    return "Games";
            }

            foreach (string cf in customFolders)
            {
                if (IsPathInsideRoot(targetPath, cf) || IsPathInsideRoot(workingFolder, cf))
                    return "Games";
            }

            foreach (string sr in GetAdditionalStoreRoots())
            {
                if (IsPathInsideRoot(targetPath, sr) || IsPathInsideRoot(workingFolder, sr))
                    return "Games";
            }

            string combinedPaths = (resolvedLower + "|" + rawLower + "|" + folderLower).Replace('/', '\\');
            string[] gamePathMarkers = new string[] {
                "\\steamapps\\common\\", "\\gog games\\", "\\xboxgames\\",
                "\\ubisoft game launcher\\games\\", "\\ea games\\", "\\origin games\\",
                "\\riot games\\valorant", "\\riot games\\league of legends",
                "\\games\\", "\\my games\\", "\\installed games\\", "\\repack\\"
            };
            foreach (string gm in gamePathMarkers)
            {
                if (combinedPaths.Contains(gm))
                    return "Games";
            }
            if (combinedPaths.Contains("\\epic games\\") && !combinedPaths.Contains("\\epic games\\launcher\\"))
                return "Games";

            if (favoriteNames.Contains(cleanName))
                return "Games";

            if (HasGameEngineMarkers(targetPath, workingFolder))
                return "Games";

            return null;
        }

        private bool MoveShortcutSafely(string srcFile, string destDir, string rawTarget, string rawUrlOrArgs, ref int permissionSkipped)
        {
            try
            {
                Directory.CreateDirectory(destDir);
                string fileName = System.IO.Path.GetFileName(srcFile);
                string destPath = System.IO.Path.Combine(destDir, fileName);

                if (!File.Exists(destPath))
                {
                    File.Move(srcFile, destPath);
                    return true;
                }

                // Compare with existing destination shortcut; overwrite cleanly if pointing to the same target/URL
                string dTarget, dWork, dSteam, dEpic, dRawTarget, dRawArgs;
                ExtractShortcutDetails(destPath, CleanShortcutDisplayName(System.IO.Path.GetFileNameWithoutExtension(destPath)),
                    out dTarget, out dWork, out dSteam, out dEpic, out dRawTarget, out dRawArgs);

                bool sameTarget =
                    (!string.IsNullOrEmpty(rawTarget) && string.Equals(rawTarget, dRawTarget, StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(rawUrlOrArgs ?? "", dRawArgs ?? "", StringComparison.OrdinalIgnoreCase)) ||
                    (string.IsNullOrEmpty(rawTarget) && string.IsNullOrEmpty(dRawTarget));

                if (sameTarget)
                {
                    string tmp = destPath + ".playhubtmp";
                    File.Copy(srcFile, tmp, true);
                    try
                    {
                        File.Delete(srcFile);
                    }
                    catch
                    {
                        try { File.Delete(tmp); } catch { }
                        throw;
                    }
                    try { File.Delete(destPath); } catch { }
                    File.Move(tmp, destPath);
                    return true;
                }

                string stem = System.IO.Path.GetFileNameWithoutExtension(srcFile);
                string ext = System.IO.Path.GetExtension(srcFile);
                int idx = 2;
                string altPath = System.IO.Path.Combine(destDir, stem + " (" + idx + ")" + ext);
                while (File.Exists(altPath) && idx < 100)
                {
                    idx++;
                    altPath = System.IO.Path.Combine(destDir, stem + " (" + idx + ")" + ext);
                }
                File.Move(srcFile, altPath);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                permissionSkipped++;
                return false;
            }
            catch
            {
                return false;
            }
        }

        private void OrganizeDesktopShortcuts(bool force, out int movedGames, out int movedLaunchers, out int permissionSkipped)
        {
            movedGames = 0;
            movedLaunchers = 0;
            permissionSkipped = 0;

            if (!force && !userSettings.AutoOrganizeDesktop) return;

            string userDesktop = !string.IsNullOrEmpty(overrideDesktopDir) && Directory.Exists(overrideDesktopDir)
                ? overrideDesktopDir
                : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            string gamesDir = System.IO.Path.Combine(userDesktop, "Games");
            string launchersDir = System.IO.Path.Combine(userDesktop, "Launchers");
            bool hadGamesDir = Directory.Exists(gamesDir);
            bool hadLaunchersDir = Directory.Exists(launchersDir);

            List<string> epicRoots = GetEpicInstallRoots();
            List<string> desktopRoots = new List<string>();
            if (!string.IsNullOrEmpty(userDesktop) && Directory.Exists(userDesktop))
                desktopRoots.Add(userDesktop);
            if (!string.IsNullOrEmpty(publicDesktop) && Directory.Exists(publicDesktop) &&
                !string.Equals(publicDesktop.TrimEnd('\\'), userDesktop.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                desktopRoots.Add(publicDesktop);

            foreach (string root in desktopRoots)
            {
                List<string> shortcutFiles = new List<string>();
                try
                {
                    shortcutFiles.AddRange(Directory.GetFiles(root, "*.lnk", SearchOption.TopDirectoryOnly));
                    shortcutFiles.AddRange(Directory.GetFiles(root, "*.url", SearchOption.TopDirectoryOnly));
                }
                catch { continue; }

                foreach (string file in shortcutFiles)
                {
                    try
                    {
                        string rawName = System.IO.Path.GetFileNameWithoutExtension(file);
                        string cleanName = CleanShortcutDisplayName(rawName);
                        string resolvedTarget, workingFolder, steamAppId, epicAppName, rawTarget, rawUrlOrArgs;
                        ExtractShortcutDetails(file, cleanName, out resolvedTarget, out workingFolder, out steamAppId, out epicAppName, out rawTarget, out rawUrlOrArgs);

                        string bucket = ClassifyDesktopShortcut(cleanName, resolvedTarget, workingFolder, steamAppId, epicAppName, rawTarget, rawUrlOrArgs, epicRoots);
                        if (bucket == "Launchers")
                        {
                            if (MoveShortcutSafely(file, launchersDir, rawTarget, rawUrlOrArgs, ref permissionSkipped))
                                movedLaunchers++;
                        }
                        else if (bucket == "Games")
                        {
                            if (MoveShortcutSafely(file, gamesDir, rawTarget, rawUrlOrArgs, ref permissionSkipped))
                                movedGames++;
                        }
                    }
                    catch { }
                }
            }

            if (watchers.Count > 0)
            {
                if (!hadGamesDir && Directory.Exists(gamesDir)) SetupShortcutWatcher(gamesDir, false);
                if (!hadLaunchersDir && Directory.Exists(launchersDir)) SetupShortcutWatcher(launchersDir, false);
            }
        }

        private string ResolveSteamFolder(string appId)
        {
            try
            {
                foreach (string lib in steamLibraries)
                {
                    string manifest = System.IO.Path.Combine(lib, @"steamapps\appmanifest_" + appId + ".acf");
                    if (File.Exists(manifest))
                    {
                        string[] lines = File.ReadAllLines(manifest);
                        foreach (string l in lines)
                        {
                            Match m = Regex.Match(l, @"""installdir""\s+""([^""]+)""");
                            if (m.Success)
                            {
                                string dirName = m.Groups[1].Value;
                                string full = System.IO.Path.Combine(lib, @"steamapps\common", dirName);
                                if (Directory.Exists(full))
                                {
                                    return full;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private string ResolveEpicFolder(string cleanName, string args)
        {
            try
            {
                string manifestsDir = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
                if (Directory.Exists(manifestsDir))
                {
                    string[] items = Directory.GetFiles(manifestsDir, "*.item");
                    foreach (string itemFile in items)
                    {
                        string text = File.ReadAllText(itemFile);
                        Match mLoc = Regex.Match(text, @"""InstallLocation""\s*:\s*""([^""]+)""");
                        Match mName = Regex.Match(text, @"""DisplayName""\s*:\s*""([^""]+)""");
                        Match mApp = Regex.Match(text, @"""AppName""\s*:\s*""([^""]+)""");

                        if (mLoc.Success)
                        {
                            string loc = mLoc.Groups[1].Value.Replace(@"\\", @"\");
                            bool match = false;

                            if (mName.Success && mName.Groups[1].Value.IndexOf(cleanName, StringComparison.OrdinalIgnoreCase) >= 0)
                                match = true;
                            else if (cleanName.IndexOf(mName.Groups[1].Value, StringComparison.OrdinalIgnoreCase) >= 0)
                                match = true;
                            else if (mApp.Success && args.IndexOf(mApp.Groups[1].Value, StringComparison.OrdinalIgnoreCase) >= 0)
                                match = true;

                            if (match && Directory.Exists(loc))
                            {
                                return loc;
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private string ResolveCurseForgeFolder(string cleanName)
        {
            try
            {
                string cfDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"curseforge\minecraft\Instances");
                if (Directory.Exists(cfDir))
                {
                    string direct = System.IO.Path.Combine(cfDir, cleanName);
                    if (Directory.Exists(direct)) return direct;

                    string[] dirs = Directory.GetDirectories(cfDir);
                    foreach (string d in dirs)
                    {
                        string dn = System.IO.Path.GetFileName(d);
                        if (dn.IndexOf(cleanName, StringComparison.OrdinalIgnoreCase) >= 0 || cleanName.IndexOf(dn, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return d;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private SD.Bitmap CreateLetterBadge(string name, string category)
        {
            SD.Bitmap bmp = new SD.Bitmap(96, 96);
            using (SD.Graphics g = SD.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SDD.SmoothingMode.AntiAlias;
                SD.Rectangle rect = new SD.Rectangle(4, 4, 88, 88);

                SD.Color c1 = category == "Games" ? SD.Color.FromArgb(99, 102, 241) : SD.Color.FromArgb(245, 158, 11);
                SD.Color c2 = category == "Games" ? SD.Color.FromArgb(168, 85, 247) : SD.Color.FromArgb(234, 88, 12);

                using (SDD.LinearGradientBrush brush = new SDD.LinearGradientBrush(rect, c1, c2, 45f))
                using (SDD.GraphicsPath path = new SDD.GraphicsPath())
                {
                    int r = 20;
                    int d = r * 2;
                    path.AddArc(4, 4, d, d, 180, 90);
                    path.AddArc(92 - d, 4, d, d, 270, 90);
                    path.AddArc(92 - d, 92 - d, d, d, 0, 90);
                    path.AddArc(4, 92 - d, d, d, 90, 90);
                    path.CloseFigure();
                    g.FillPath(brush, path);
                }

                string letter = name.Length > 0 ? name.Substring(0, 1).ToUpper() : "G";
                using (SD.Font font = new SD.Font("Segoe UI", 32, SD.FontStyle.Bold))
                using (SD.StringFormat sf = new SD.StringFormat { Alignment = SD.StringAlignment.Center, LineAlignment = SD.StringAlignment.Center })
                {
                    g.DrawString(letter, font, SD.Brushes.White, new SD.RectangleF(0, 0, 96, 96), sf);
                }
            }
            return bmp;
        }

        private ImageSource ConvertBitmapToSource(SD.Bitmap bmp)
        {
            IntPtr hBitmap = bmp.GetHbitmap();
            try
            {
                return Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
            finally
            {
                DeleteObject(hBitmap);
            }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private ImageSource LoadBitmapFromFile(string path)
        {
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        private double GetWindowCornerRadius()
        {
            if (userSettings.CornerStyle == "Sharp") return 6;
            if (userSettings.CornerStyle == "Pill") return 24;
            return 16;
        }

        private double GetCardCornerRadius()
        {
            if (userSettings.CornerStyle == "Sharp") return 4;
            if (userSettings.CornerStyle == "Pill") return 20;
            return 12;
        }

        private void GetCardDimensions(out double cardW, out double cardH, out double iconSz)
        {
            if (userSettings.ViewMode == "Posters")
            {
                if (userSettings.CardSize == "Compact")
                {
                    cardW = 128; cardH = 186; iconSz = 52;
                }
                else if (userSettings.CardSize == "Large")
                {
                    cardW = 186; cardH = 268; iconSz = 76;
                }
                else
                {
                    cardW = 154; cardH = 224; iconSz = 64;
                }
                return;
            }

            if (userSettings.CardSize == "Compact")
            {
                cardW = 118; cardH = 104; iconSz = 38;
            }
            else if (userSettings.CardSize == "Large")
            {
                cardW = 172; cardH = 148; iconSz = 58;
            }
            else
            {
                cardW = 142; cardH = 124; iconSz = 48;
            }
        }

        private void BuildWindowUI()
        {
            rootBorder = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1.5)
            };

            rootLayer = new Grid();
            rootLayer.SizeChanged += (s, e) => UpdateRootClip();

            // 0. Custom Background Wallpaper Layer + Dimming Overlay
            bgImageControl = new Image
            {
                Stretch = Stretch.UniformToFill,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(bgImageControl, BitmapScalingMode.HighQuality);

            bgTintOverlay = new Border
            {
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });

            // 1. Header Bar
            titleBorder = new Border { Background = Brushes.Transparent };
            titleBorder.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                {
                    ToggleMaximizeRestore();
                    e.Handled = true;
                    return;
                }
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    if (WindowState == WindowState.Maximized)
                    {
                        Point screenPos = PointToScreen(e.GetPosition(this));
                        double fracX = e.GetPosition(this).X / Math.Max(1, ActualWidth);
                        WindowState = WindowState.Normal;
                        Left = screenPos.X - Width * fracX;
                        Top = Math.Max(0, screenPos.Y - 24);
                    }
                    try { DragMove(); } catch { }
                }
            };

            Grid titleGrid = new Grid { Margin = new Thickness(18, 0, 12, 0) };

            StackPanel brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brandText = new TextBlock
            {
                Text = "PlayHub",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            subBrand = new TextBlock
            {
                Text = " |  Game Library",
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0)
            };
            countBlock = new TextBlock
            {
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            };

            refreshBtn = new Button
            {
                Content = "↻",
                Width = 28,
                Height = 28,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Refresh Library",
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            refreshBtn.Click += (s, e) =>
            {
                DiscoverSteamLibraries();
                LoadFavorites();
                LoadHidden();
                ScanItems();
                SetupFolderWatchers();
                ApplyFilter();
            };
            refreshBtn.MouseEnter += (s, e) => refreshBtn.Foreground = MakeBrush(GetActiveAccent());
            refreshBtn.MouseLeave += (s, e) => refreshBtn.Foreground = MakeBrush(GetActiveTheme().TextSecondary);

            settingsBtn = new Button
            {
                Content = "⚙  Customize",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(10, 4, 10, 4),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "Themes & Customization",
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            ControlTemplate sbTpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory sbBorder = new FrameworkElementFactory(typeof(Border));
            sbBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            sbBorder.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            sbBorder.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            sbBorder.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            sbBorder.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory sbCp = new FrameworkElementFactory(typeof(ContentPresenter));
            sbCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            sbCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            sbBorder.AppendChild(sbCp);
            sbTpl.VisualTree = sbBorder;
            settingsBtn.Template = sbTpl;

            settingsBtn.Click += (s, e) => ToggleSettingsDrawer(settingsOverlay == null || settingsOverlay.Visibility != Visibility.Visible);
            settingsBtn.MouseEnter += (s, e) =>
            {
                settingsBtn.BorderBrush = MakeBrush(GetActiveAccent());
                settingsBtn.Foreground = MakeBrush(GetActiveAccent());
            };
            settingsBtn.MouseLeave += (s, e) =>
            {
                ThemePalette tp = GetActiveTheme();
                settingsBtn.BorderBrush = MakeBrush(tp.CardBorder);
                settingsBtn.Foreground = MakeBrush(tp.TextSecondary);
            };

            addBtn = new Button
            {
                Content = "+  Add",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(10, 4, 10, 4),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = "Add Game or Folder",
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            addBtn.Template = sbTpl;
            addBtn.Click += (s, e) => OpenAddMenu();
            addBtn.MouseEnter += (s, e) =>
            {
                addBtn.BorderBrush = MakeBrush(GetActiveAccent());
                addBtn.Foreground = MakeBrush(GetActiveAccent());
            };
            addBtn.MouseLeave += (s, e) =>
            {
                ThemePalette tp = GetActiveTheme();
                addBtn.BorderBrush = MakeBrush(tp.CardBorder);
                addBtn.Foreground = MakeBrush(tp.TextSecondary);
            };

            brandStack.Children.Add(brandText);
            brandStack.Children.Add(subBrand);
            brandStack.Children.Add(countBlock);
            brandStack.Children.Add(refreshBtn);
            brandStack.Children.Add(addBtn);
            brandStack.Children.Add(settingsBtn);

            updatePillBtn = new Button
            {
                Content = "Update Available",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(10, 4, 10, 4),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            updatePillBtn.Template = sbTpl;
            updatePillBtn.Click += (s, e) => DownloadAndRunUpdate();
            brandStack.Children.Add(updatePillBtn);

            StackPanel windowControls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            minBtn = new Button
            {
                Content = "-",
                Width = 36,
                Height = 30,
                FontSize = 16,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Minimize"
            };
            minBtn.Click += (s, e) => WindowState = WindowState.Minimized;

            maxBtn = new Button
            {
                Content = "\uE922",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                Width = 36,
                Height = 30,
                FontSize = 10,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Maximize (F11 / Double-click titlebar)"
            };
            maxBtn.Click += (s, e) => ToggleMaximizeRestore();
            maxBtn.MouseEnter += (s, e) => maxBtn.Foreground = MakeBrush(GetActiveAccent());
            maxBtn.MouseLeave += (s, e) => maxBtn.Foreground = MakeBrush(GetActiveTheme().TextSecondary);

            closeBtn = new Button
            {
                Content = "X",
                Width = 36,
                Height = 30,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                ToolTip = "Close"
            };
            closeBtn.Click += (s, e) => Close();
            closeBtn.MouseEnter += (s, e) => closeBtn.Foreground = Brushes.Red;
            closeBtn.MouseLeave += (s, e) => closeBtn.Foreground = MakeBrush(GetActiveTheme().TextSecondary);

            windowControls.Children.Add(minBtn);
            windowControls.Children.Add(maxBtn);
            windowControls.Children.Add(closeBtn);

            titleGrid.Children.Add(brandStack);
            titleGrid.Children.Add(windowControls);
            titleBorder.Child = titleGrid;
            Grid.SetRow(titleBorder, 0);
            mainGrid.Children.Add(titleBorder);

            // 2. Control Bar (Tabs + Search)
            Border controlBorder = new Border { Margin = new Thickness(20, 14, 20, 10) };
            Grid controlGrid = new Grid();
            controlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            controlGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel tabsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            btnAll = CreateTabButton("All");
            btnFav = CreateTabButton("Favorites");
            btnGames = CreateTabButton("Games");
            btnLaunchers = CreateTabButton("Launchers");

            btnAll.Click += (s, e) => SetFilter("All");
            btnFav.Click += (s, e) => SetFilter("Favorites");
            btnGames.Click += (s, e) => SetFilter("Games");
            btnLaunchers.Click += (s, e) => SetFilter("Launchers");

            tabsPanel.Children.Add(btnAll);
            tabsPanel.Children.Add(btnFav);
            tabsPanel.Children.Add(btnGames);
            tabsPanel.Children.Add(btnLaunchers);
            Grid.SetColumn(tabsPanel, 0);
            controlGrid.Children.Add(tabsPanel);

            // Search
            searchBorder = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Width = 260,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6)
            };
            Grid searchInner = new Grid();
            searchPlaceholder = new TextBlock
            {
                Text = "Search games... (Ctrl+F)",
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 0, 0),
                IsHitTestVisible = false
            };
            searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0)
            };
            searchBox.TextChanged += (s, e) =>
            {
                searchQuery = searchBox.Text;
                searchPlaceholder.Visibility = string.IsNullOrEmpty(searchQuery) ? Visibility.Visible : Visibility.Collapsed;
                ApplyFilter();
            };

            searchInner.Children.Add(searchPlaceholder);
            searchInner.Children.Add(searchBox);
            searchBorder.Child = searchInner;
            Grid.SetColumn(searchBorder, 1);
            controlGrid.Children.Add(searchBorder);

            StackPanel controlStack = new StackPanel();
            controlStack.Children.Add(controlGrid);
            tagFilterBar = new WrapPanel
            {
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            controlStack.Children.Add(tagFilterBar);

            controlBorder.Child = controlStack;
            Grid.SetRow(controlBorder, 1);
            mainGrid.Children.Add(controlBorder);

            // 3. Scroll Content Area
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(18, 4, 18, 6),
                Padding = new Thickness(0, 0, 6, 0)
            };
            contentStack = new StackPanel();
            scroll.Content = contentStack;
            Grid.SetRow(scroll, 2);
            mainGrid.Children.Add(scroll);

            // 4. Footer Bar
            footerBorder = new Border
            {
                Padding = new Thickness(18, 0, 18, 0)
            };
            statsFooter = new TextBlock
            {
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            footerBorder.Child = statsFooter;
            Grid.SetRow(footerBorder, 3);
            mainGrid.Children.Add(footerBorder);

            // 5. Customization Overlay Drawer
            settingsOverlay = new Grid
            {
                Visibility = Visibility.Collapsed
            };
            Border backdrop = new Border
            {
                Background = MakeBrush(Color.FromArgb(120, 0, 0, 0))
            };
            backdrop.MouseLeftButtonDown += (s, e) => ToggleSettingsDrawer(false);

            settingsDrawer = new Border
            {
                Width = 374,
                HorizontalAlignment = HorizontalAlignment.Right,
                BorderThickness = new Thickness(1.5, 0, 0, 0),
                Padding = new Thickness(18, 16, 16, 16)
            };
            ScrollViewer drawerScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 0, 8, 0)
            };
            settingsContent = new StackPanel();
            drawerScroll.Content = settingsContent;
            settingsDrawer.Child = drawerScroll;

            settingsOverlay.Children.Add(backdrop);
            settingsOverlay.Children.Add(settingsDrawer);

            // 6. In-App Rename Modal Overlay
            renameOverlay = new Grid { Visibility = Visibility.Collapsed };
            Border renameBackdrop = new Border { Background = MakeBrush(Color.FromArgb(145, 0, 0, 0)) };
            renameBackdrop.MouseLeftButtonDown += (s, e) => CloseRenameDialog();

            renameBoxCard = new Border
            {
                Width = 360,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.5),
                Padding = new Thickness(20)
            };
            StackPanel renameStack = new StackPanel();
            renameTitleText = new TextBlock
            {
                Text = "Rename Game",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 12)
            };
            renameInput = new TextBox
            {
                FontSize = 13,
                Padding = new Thickness(8, 6, 8, 6),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel renameBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Button rReset = CreateModalBtn("Reset Default");
            rReset.Click += (s, e) => ResetRename();
            Button rCancel = CreateModalBtn("Cancel");
            rCancel.Click += (s, e) => CloseRenameDialog();
            Button rSave = CreateModalBtn("Save");
            rSave.FontWeight = FontWeights.Bold;
            rSave.Click += (s, e) => CommitRename();

            renameBtns.Children.Add(rReset);
            renameBtns.Children.Add(rCancel);
            renameBtns.Children.Add(rSave);
            renameStack.Children.Add(renameTitleText);
            renameStack.Children.Add(renameInput);
            renameStack.Children.Add(renameBtns);
            renameBoxCard.Child = renameStack;

            renameOverlay.Children.Add(renameBackdrop);
            renameOverlay.Children.Add(renameBoxCard);

            toastBorder = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 22, 44),
                Padding = new Thickness(14, 9, 14, 9),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            toastText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            toastBorder.Child = toastText;

            rootLayer.Children.Add(bgImageControl);
            rootLayer.Children.Add(bgTintOverlay);
            rootLayer.Children.Add(mainGrid);
            rootLayer.Children.Add(settingsOverlay);
            rootLayer.Children.Add(renameOverlay);
            rootLayer.Children.Add(toastBorder);
            rootBorder.Child = rootLayer;
            Content = rootBorder;
        }

        private void ShowToast(string message)
        {
            if (toastBorder == null || toastText == null) return;
            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();
            toastBorder.Background = MakeBrush(tp.MenuBg);
            toastBorder.BorderBrush = MakeBrush(accent);
            toastText.Foreground = MakeBrush(tp.TextPrimary);
            toastText.Text = message;
            toastBorder.Visibility = Visibility.Visible;

            if (toastTimer == null)
            {
                toastTimer = new System.Windows.Threading.DispatcherTimer();
                toastTimer.Interval = TimeSpan.FromSeconds(3.8);
                toastTimer.Tick += (s, e) =>
                {
                    toastTimer.Stop();
                    if (toastBorder != null) toastBorder.Visibility = Visibility.Collapsed;
                };
            }
            toastTimer.Stop();
            toastTimer.Start();
        }

        private void OrganizeDesktopAndNotify(bool force)
        {
            int mg, ml, ps;
            OrganizeDesktopShortcuts(force, out mg, out ml, out ps);
            ScanItems();
            ApplyThemeAndSettings();

            int total = mg + ml;
            if (total > 0)
            {
                ShowToast("Organized Desktop: moved " + mg + " game(s) & " + ml + " launcher(s)");
            }
            else if (ps > 0)
            {
                ShowToast("Some Public Desktop shortcuts require Admin rights to move");
            }
            else
            {
                ShowToast("Desktop is already organized");
            }
        }

        private Button CreateModalBtn(string text)
        {
            Button b = new Button
            {
                Content = text,
                FontSize = 12,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(6, 0, 0, 0),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            return b;
        }

        private void ToggleMaximizeRestore()
        {
            WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized;
        }

        private void UpdateMaximizeVisualState()
        {
            bool isMax = (WindowState == WindowState.Maximized);
            if (maxBtn != null)
            {
                maxBtn.Content = isMax ? "\uE923" : "\uE922";
                maxBtn.ToolTip = isMax ? "Restore Down" : "Maximize (F11 / Double-click titlebar)";
            }
            if (rootBorder != null)
            {
                double winR = isMax ? 0 : GetWindowCornerRadius();
                rootBorder.CornerRadius = new CornerRadius(winR);
                rootBorder.BorderThickness = new Thickness(isMax ? 0 : 1.5);
                if (titleBorder != null) titleBorder.CornerRadius = new CornerRadius(winR, winR, 0, 0);
                if (footerBorder != null) footerBorder.CornerRadius = new CornerRadius(0, 0, winR, winR);
            }
            UpdateRootClip();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0024) // WM_GETMINMAXINFO: keep maximized window inside Windows WorkArea (above Taskbar)
            {
                WIN32_MINMAXINFO mmi = (WIN32_MINMAXINFO)Marshal.PtrToStructure(lParam, typeof(WIN32_MINMAXINFO));
                IntPtr monitor = MonitorFromWindow(hwnd, 0x00000002 /* MONITOR_DEFAULTTONEAREST */);
                if (monitor != IntPtr.Zero)
                {
                    WIN32_MONITORINFO mi = new WIN32_MONITORINFO();
                    mi.cbSize = Marshal.SizeOf(typeof(WIN32_MONITORINFO));
                    if (GetMonitorInfo(monitor, ref mi))
                    {
                        mmi.ptMaxPosition.x = Math.Abs(mi.rcWork.Left - mi.rcMonitor.Left);
                        mmi.ptMaxPosition.y = Math.Abs(mi.rcWork.Top - mi.rcMonitor.Top);
                        mmi.ptMaxSize.x = Math.Abs(mi.rcWork.Right - mi.rcWork.Left);
                        mmi.ptMaxSize.y = Math.Abs(mi.rcWork.Bottom - mi.rcWork.Top);
                    }
                }
                Marshal.StructureToPtr(mmi, lParam, true);
                handled = true;
                return IntPtr.Zero;
            }
            else if (msg == 0x0084 && WindowState == WindowState.Normal) // WM_NCHITTEST: 8-edge resize borders
            {
                try
                {
                    long lp = lParam.ToInt64();
                    int screenX = (short)(lp & 0xFFFF);
                    int screenY = (short)((lp >> 16) & 0xFFFF);

                    Point pt = PointFromScreen(new Point(screenX, screenY));
                    double grip = 6.0;
                    double w = ActualWidth;
                    double h = ActualHeight;

                    bool left = pt.X >= 0 && pt.X <= grip;
                    bool right = pt.X >= w - grip && pt.X <= w;
                    bool top = pt.Y >= 0 && pt.Y <= grip;
                    bool bottom = pt.Y >= h - grip && pt.Y <= h;

                    if (top && left) { handled = true; return new IntPtr(13); }       // HTTOPLEFT
                    if (top && right) { handled = true; return new IntPtr(14); }      // HTTOPRIGHT
                    if (bottom && left) { handled = true; return new IntPtr(16); }    // HTBOTTOMLEFT
                    if (bottom && right) { handled = true; return new IntPtr(17); }   // HTBOTTOMRIGHT
                    if (left) { handled = true; return new IntPtr(10); }              // HTLEFT
                    if (right) { handled = true; return new IntPtr(11); }             // HTRIGHT
                    if (top) { handled = true; return new IntPtr(12); }               // HTTOP
                    if (bottom) { handled = true; return new IntPtr(15); }            // HTBOTTOM
                }
                catch { }
            }
            return IntPtr.Zero;
        }

        private void UpdateRootClip()
        {
            if (rootLayer == null || rootLayer.ActualWidth <= 0 || rootLayer.ActualHeight <= 0) return;
            double winR = (WindowState == WindowState.Maximized) ? 0 : Math.Max(0, GetWindowCornerRadius() - 1);
            RectangleGeometry geom = new RectangleGeometry(new Rect(0, 0, rootLayer.ActualWidth, rootLayer.ActualHeight), winR, winR);
            geom.Freeze();
            rootLayer.Clip = geom;
        }

        private string ColorToHexString(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", c.A, c.R, c.G, c.B);
        }

        private void ApplySlimScrollBarStyle(ThemePalette tp, Color accent)
        {
            try
            {
                string thumbNormal = ColorToHexString(WithAlpha(tp.TextMuted, 115));
                string thumbHover = ColorToHexString(accent);
                string xaml =
                    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='{x:Type ScrollBar}' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                    "  <Setter Property='Width' Value='7'/>" +
                    "  <Setter Property='MinWidth' Value='7'/>" +
                    "  <Setter Property='Background' Value='Transparent'/>" +
                    "  <Setter Property='Template'>" +
                    "    <Setter.Value>" +
                    "      <ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                    "        <Grid Background='Transparent'>" +
                    "          <Track Name='PART_Track' IsDirectionReversed='True'>" +
                    "            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                    "            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                    "            <Track.Thumb>" +
                    "              <Thumb>" +
                    "                <Thumb.Template>" +
                    "                  <ControlTemplate TargetType='{x:Type Thumb}'>" +
                    "                    <Border x:Name='tb' CornerRadius='3.5' Margin='1,2,1,2' Background='" + thumbNormal + "'/>" +
                    "                    <ControlTemplate.Triggers>" +
                    "                      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='tb' Property='Background' Value='" + thumbHover + "'/></Trigger>" +
                    "                      <Trigger Property='IsDragging' Value='True'><Setter TargetName='tb' Property='Background' Value='" + thumbHover + "'/></Trigger>" +
                    "                    </ControlTemplate.Triggers>" +
                    "                  </ControlTemplate>" +
                    "                </Thumb.Template>" +
                    "              </Thumb>" +
                    "            </Track.Thumb>" +
                    "          </Track>" +
                    "        </Grid>" +
                    "      </ControlTemplate>" +
                    "    </Setter.Value>" +
                    "  </Setter>" +
                    "</Style>";
                Style sbStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
                Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = sbStyle;
            }
            catch { }
        }

        private void ToggleSettingsDrawer(bool open)
        {
            if (settingsOverlay == null) return;
            if (open)
            {
                RefreshSettingsDrawer();
                settingsOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                settingsOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void ApplyThemeAndSettings()
        {
            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();
            byte alpha = (byte)Math.Round(userSettings.OpacityPercent * 255.0 / 100.0);
            double winR = (WindowState == WindowState.Maximized) ? 0 : GetWindowCornerRadius();

            rootBorder.CornerRadius = new CornerRadius(winR);
            rootBorder.BorderThickness = new Thickness(WindowState == WindowState.Maximized ? 0 : 1.5);
            rootBorder.Background = MakeBrush(WithAlpha(tp.WindowBg, alpha));
            rootBorder.BorderBrush = MakeBrush(tp.RootBorder);

            bool hasBg = !string.IsNullOrEmpty(userSettings.BackgroundImagePath) && File.Exists(userSettings.BackgroundImagePath);
            if (hasBg && bgImageControl != null)
            {
                try
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.DecodePixelWidth = 1400;
                    bi.UriSource = new Uri(userSettings.BackgroundImagePath, UriKind.Absolute);
                    bi.EndInit();
                    bi.Freeze();
                    bgImageControl.Source = bi;
                    bgImageControl.Visibility = Visibility.Visible;

                    byte dimAlpha = (byte)Math.Round(userSettings.BackgroundDim * 255.0 / 100.0);
                    bgTintOverlay.Background = MakeBrush(WithAlpha(tp.WindowBg, dimAlpha));
                    bgTintOverlay.Visibility = Visibility.Visible;
                }
                catch
                {
                    bgImageControl.Source = null;
                    bgImageControl.Visibility = Visibility.Collapsed;
                    bgTintOverlay.Visibility = Visibility.Collapsed;
                    hasBg = false;
                }
            }
            else if (bgImageControl != null)
            {
                bgImageControl.Source = null;
                bgImageControl.Visibility = Visibility.Collapsed;
                bgTintOverlay.Visibility = Visibility.Collapsed;
            }

            titleBorder.Background = MakeBrush(WithAlpha(tp.TitleBg, hasBg ? (byte)215 : alpha));
            titleBorder.CornerRadius = new CornerRadius(winR, winR, 0, 0);

            footerBorder.Background = MakeBrush(WithAlpha(tp.FooterBg, hasBg ? (byte)215 : alpha));
            footerBorder.CornerRadius = new CornerRadius(0, 0, winR, winR);

            brandText.Foreground = MakeBrush(tp.TextPrimary);
            subBrand.Foreground = MakeBrush(tp.TextMuted);
            countBlock.Foreground = MakeBrush(accent);
            statsFooter.Foreground = MakeBrush(tp.TextMuted);

            refreshBtn.Foreground = MakeBrush(tp.TextSecondary);
            if (addBtn != null)
            {
                addBtn.Background = MakeBrush(tp.CardBg);
                addBtn.BorderBrush = MakeBrush(tp.CardBorder);
                addBtn.Foreground = MakeBrush(tp.TextSecondary);
            }
            settingsBtn.Background = MakeBrush(tp.CardBg);
            settingsBtn.BorderBrush = MakeBrush(tp.CardBorder);
            settingsBtn.Foreground = MakeBrush(tp.TextSecondary);
            minBtn.Foreground = MakeBrush(tp.TextSecondary);
            if (maxBtn != null) maxBtn.Foreground = MakeBrush(tp.TextSecondary);
            closeBtn.Foreground = MakeBrush(tp.TextSecondary);

            searchBorder.Background = MakeBrush(tp.InputBg);
            searchBorder.BorderBrush = MakeBrush(tp.InputBorder);
            searchPlaceholder.Foreground = MakeBrush(tp.TextMuted);
            searchBox.Foreground = MakeBrush(tp.TextPrimary);
            searchBox.CaretBrush = MakeBrush(accent);

            if (settingsDrawer != null)
            {
                settingsDrawer.Background = MakeBrush(tp.TitleBg);
                settingsDrawer.BorderBrush = MakeBrush(tp.RootBorder);
                settingsDrawer.CornerRadius = new CornerRadius(0, winR, winR, 0);
            }

            if (renameBoxCard != null)
            {
                renameBoxCard.Background = MakeBrush(tp.TitleBg);
                renameBoxCard.BorderBrush = MakeBrush(tp.RootBorder);
                renameTitleText.Foreground = MakeBrush(tp.TextPrimary);
                renameInput.Background = MakeBrush(tp.InputBg);
                renameInput.BorderBrush = MakeBrush(tp.InputBorder);
                renameInput.Foreground = MakeBrush(tp.TextPrimary);
                renameInput.CaretBrush = MakeBrush(accent);
            }

            if (updatePillBtn != null)
            {
                updatePillBtn.Background = MakeBrush(accent);
                updatePillBtn.BorderBrush = MakeBrush(accent);
                updatePillBtn.Foreground = Brushes.White;
            }
            if (toastBorder != null)
            {
                toastBorder.Background = MakeBrush(tp.MenuBg);
                toastBorder.BorderBrush = MakeBrush(accent);
                toastText.Foreground = MakeBrush(tp.TextPrimary);
            }
            RefreshTagBar();

            ApplySlimScrollBarStyle(tp, accent);
            UpdateRootClip();

            SetFilter(currentFilter);
            if (settingsOverlay != null && settingsOverlay.Visibility == Visibility.Visible)
            {
                RefreshSettingsDrawer();
            }
        }

        private Button CreatePillOptionButton(string text, bool isSelected, ThemePalette tp, Color accent)
        {
            Button b = new Button
            {
                Content = text,
                FontSize = 11,
                FontWeight = isSelected ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isSelected ? MakeBrush(tp.IsLight ? Colors.White : tp.TextPrimary) : MakeBrush(tp.TextSecondary),
                Background = isSelected ? MakeBrush(accent) : MakeBrush(tp.CardBg),
                BorderBrush = isSelected ? MakeBrush(accent) : MakeBrush(tp.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            b.Template = tpl;
            return b;
        }

        private void AddDrawerSectionTitle(string title, ThemePalette tp)
        {
            settingsContent.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = MakeBrush(tp.TextMuted),
                Margin = new Thickness(0, 14, 0, 8)
            });
        }

        private void RefreshSettingsDrawer()
        {
            if (settingsContent == null) return;
            settingsContent.Children.Clear();

            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();

            // Header row
            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            hdr.Children.Add(new TextBlock
            {
                Text = "Customize PlayHub",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = MakeBrush(tp.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });
            Button closeDrawerBtn = new Button
            {
                Content = "✕",
                Width = 28,
                Height = 28,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Brushes.Transparent,
                Foreground = MakeBrush(tp.TextSecondary),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            closeDrawerBtn.Click += (s, e) => ToggleSettingsDrawer(false);
            hdr.Children.Add(closeDrawerBtn);
            settingsContent.Children.Add(hdr);

            // 1. Themes
            AddDrawerSectionTitle("THEME PRESET", tp);
            WrapPanel themeWrap = new WrapPanel();
            foreach (ThemePalette itemTheme in themeList)
            {
                ThemePalette captured = itemTheme;
                bool active = string.Equals(userSettings.ThemeId, captured.Id, StringComparison.OrdinalIgnoreCase);

                Border card = new Border
                {
                    Width = 156,
                    Margin = new Thickness(0, 0, 8, 8),
                    Padding = new Thickness(9, 8, 9, 8),
                    CornerRadius = new CornerRadius(8),
                    Background = MakeBrush(captured.WindowBg),
                    BorderBrush = active ? MakeBrush(accent) : MakeBrush(tp.CardBorder),
                    BorderThickness = new Thickness(active ? 2 : 1),
                    Cursor = Cursors.Hand
                };

                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                Border dot1 = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = MakeBrush(captured.CardBg), BorderBrush = MakeBrush(captured.RootBorder), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 4, 0) };
                Border dot2 = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = MakeBrush(captured.AccentPrimary), Margin = new Thickness(0, 0, 7, 0) };
                TextBlock lbl = new TextBlock
                {
                    Text = captured.DisplayName,
                    FontSize = 11,
                    FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = MakeBrush(captured.TextPrimary),
                    VerticalAlignment = VerticalAlignment.Center
                };
                sp.Children.Add(dot1);
                sp.Children.Add(dot2);
                sp.Children.Add(lbl);
                card.Child = sp;

                card.MouseLeftButtonDown += (s, e) =>
                {
                    userSettings.ThemeId = captured.Id;
                    SaveSettings();
                    ApplyThemeAndSettings();
                };
                themeWrap.Children.Add(card);
            }
            settingsContent.Children.Add(themeWrap);

            // 2. Accent Color Override
            AddDrawerSectionTitle("ACCENT COLOR", tp);
            WrapPanel accentWrap = new WrapPanel();
            string[] accentPresets = new string[] { "Auto", "#A855F7", "#06B6D4", "#EF4444", "#10B981", "#F59E0B", "#EC4899", "#3B82F6" };
            foreach (string ap in accentPresets)
            {
                string capturedHex = ap;
                bool active = string.Equals(userSettings.AccentHex, capturedHex, StringComparison.OrdinalIgnoreCase);
                if (capturedHex == "Auto")
                {
                    Button autoBtn = CreatePillOptionButton("Auto", active, tp, accent);
                    autoBtn.Click += (s, e) => { userSettings.AccentHex = "Auto"; SaveSettings(); ApplyThemeAndSettings(); };
                    accentWrap.Children.Add(autoBtn);
                }
                else
                {
                    Color c = Hex(capturedHex);
                    Border swatch = new Border
                    {
                        Width = 26,
                        Height = 26,
                        CornerRadius = new CornerRadius(13),
                        Background = MakeBrush(c),
                        BorderBrush = active ? MakeBrush(tp.TextPrimary) : MakeBrush(tp.CardBorder),
                        BorderThickness = new Thickness(active ? 2.5 : 1),
                        Margin = new Thickness(0, 0, 7, 6),
                        Cursor = Cursors.Hand,
                        ToolTip = capturedHex
                    };
                    swatch.MouseLeftButtonDown += (s, e) =>
                    {
                        userSettings.AccentHex = capturedHex;
                        SaveSettings();
                        ApplyThemeAndSettings();
                    };
                    accentWrap.Children.Add(swatch);
                }
            }
            settingsContent.Children.Add(accentWrap);

            // 3. View Mode (Icons vs Posters)
            AddDrawerSectionTitle("VIEW MODE", tp);
            WrapPanel viewWrap = new WrapPanel();
            Button bIcons = CreatePillOptionButton("Icons Grid", userSettings.ViewMode != "Posters", tp, accent);
            bIcons.Click += (s, e) => { userSettings.ViewMode = "Icons"; SaveSettings(); ApplyThemeAndSettings(); };
            Button bPosters = CreatePillOptionButton("Posters / Covers", userSettings.ViewMode == "Posters", tp, accent);
            bPosters.Click += (s, e) => { userSettings.ViewMode = "Posters"; SaveSettings(); ApplyThemeAndSettings(); };
            viewWrap.Children.Add(bIcons);
            viewWrap.Children.Add(bPosters);
            settingsContent.Children.Add(viewWrap);

            // 4. Card Size
            AddDrawerSectionTitle("CARD SIZE", tp);
            WrapPanel sizeWrap = new WrapPanel();
            foreach (string sz in new string[] { "Compact", "Medium", "Large" })
            {
                string captured = sz;
                Button b = CreatePillOptionButton(captured, userSettings.CardSize == captured, tp, accent);
                b.Click += (s, e) => { userSettings.CardSize = captured; SaveSettings(); ApplyThemeAndSettings(); };
                sizeWrap.Children.Add(b);
            }
            settingsContent.Children.Add(sizeWrap);

            // 5. Corner Roundness
            AddDrawerSectionTitle("CORNER STYLE", tp);
            WrapPanel cornerWrap = new WrapPanel();
            foreach (string cs in new string[] { "Sharp", "Rounded", "Pill" })
            {
                string captured = cs;
                Button b = CreatePillOptionButton(captured, userSettings.CornerStyle == captured, tp, accent);
                b.Click += (s, e) => { userSettings.CornerStyle = captured; SaveSettings(); ApplyThemeAndSettings(); };
                cornerWrap.Children.Add(b);
            }
            settingsContent.Children.Add(cornerWrap);

            // 6. Window Opacity & Background Wallpaper
            AddDrawerSectionTitle("WINDOW & WALLPAPER", tp);
            WrapPanel opWrap = new WrapPanel();
            int[] ops = new int[] { 100, 94, 86 };
            string[] opLabels = new string[] { "Solid 100%", "Sleek 94%", "Glass 86%" };
            for (int i = 0; i < ops.Length; i++)
            {
                int val = ops[i];
                Button b = CreatePillOptionButton(opLabels[i], userSettings.OpacityPercent == val, tp, accent);
                b.Click += (s, e) => { userSettings.OpacityPercent = val; SaveSettings(); ApplyThemeAndSettings(); };
                opWrap.Children.Add(b);
            }
            settingsContent.Children.Add(opWrap);

            WrapPanel bgWrap = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            bool hasBg = !string.IsNullOrEmpty(userSettings.BackgroundImagePath) && File.Exists(userSettings.BackgroundImagePath);
            Button bChooseBg = CreatePillOptionButton(hasBg ? "Change Wallpaper..." : "Background Image...", hasBg, tp, accent);
            bChooseBg.Click += (s, e) => ChooseBackgroundImage();
            bgWrap.Children.Add(bChooseBg);

            if (hasBg)
            {
                Button bClearBg = CreatePillOptionButton("Clear", false, tp, accent);
                bClearBg.Click += (s, e) => { userSettings.BackgroundImagePath = ""; SaveSettings(); ApplyThemeAndSettings(); };
                bgWrap.Children.Add(bClearBg);

                int[] dims = new int[] { 45, 70, 88 };
                string[] dimNames = new string[] { "Light Dim", "Med Dim", "Dark Dim" };
                for (int i = 0; i < dims.Length; i++)
                {
                    int dv = dims[i];
                    Button bd = CreatePillOptionButton(dimNames[i], userSettings.BackgroundDim == dv, tp, accent);
                    bd.Click += (s, e) => { userSettings.BackgroundDim = dv; SaveSettings(); ApplyThemeAndSettings(); };
                    bgWrap.Children.Add(bd);
                }
            }
            settingsContent.Children.Add(bgWrap);

            // 7. Layout & Sort
            AddDrawerSectionTitle("LAYOUT & SORTING", tp);
            WrapPanel layoutWrap = new WrapPanel();
            Button bSortName = CreatePillOptionButton("A-Z", userSettings.SortMode == "Name", tp, accent);
            bSortName.Click += (s, e) => { userSettings.SortMode = "Name"; SaveSettings(); ApplyThemeAndSettings(); };
            Button bSortFav = CreatePillOptionButton("★ First", userSettings.SortMode == "FavoritesFirst", tp, accent);
            bSortFav.Click += (s, e) => { userSettings.SortMode = "FavoritesFirst"; SaveSettings(); ApplyThemeAndSettings(); };
            Button bSortRecent = CreatePillOptionButton("Recent", userSettings.SortMode == "RecentlyPlayed", tp, accent);
            bSortRecent.Click += (s, e) => { userSettings.SortMode = "RecentlyPlayed"; SaveSettings(); ApplyThemeAndSettings(); };
            Button bSortMost = CreatePillOptionButton("Most Played", userSettings.SortMode == "MostPlayed", tp, accent);
            bSortMost.Click += (s, e) => { userSettings.SortMode = "MostPlayed"; SaveSettings(); ApplyThemeAndSettings(); };
            Button bHeaders = CreatePillOptionButton(userSettings.ShowHeaders ? "Headers: On" : "Headers: Off", userSettings.ShowHeaders, tp, accent);
            bHeaders.Click += (s, e) => { userSettings.ShowHeaders = !userSettings.ShowHeaders; SaveSettings(); ApplyThemeAndSettings(); };
            Button bMeta = CreatePillOptionButton(userSettings.ShowMeta ? "Badges: On" : "Badges: Off", userSettings.ShowMeta, tp, accent);
            bMeta.Click += (s, e) => { userSettings.ShowMeta = !userSettings.ShowMeta; SaveSettings(); ApplyThemeAndSettings(); };
            layoutWrap.Children.Add(bSortName);
            layoutWrap.Children.Add(bSortFav);
            layoutWrap.Children.Add(bSortRecent);
            layoutWrap.Children.Add(bSortMost);
            layoutWrap.Children.Add(bHeaders);
            layoutWrap.Children.Add(bMeta);
            settingsContent.Children.Add(layoutWrap);

            // 7b. Desktop Organization & Custom Folders Management
            AddDrawerSectionTitle("DESKTOP & CUSTOM FOLDERS", tp);
            WrapPanel folderActions = new WrapPanel();
            Button autoOrgBtn = CreatePillOptionButton(userSettings.AutoOrganizeDesktop ? "Auto-Organize Desktop: On" : "Auto-Organize Desktop: Off", userSettings.AutoOrganizeDesktop, tp, accent);
            autoOrgBtn.Click += (s, e) =>
            {
                userSettings.AutoOrganizeDesktop = !userSettings.AutoOrganizeDesktop;
                SaveSettings();
                if (userSettings.AutoOrganizeDesktop)
                    OrganizeDesktopAndNotify(false);
                else
                    ApplyThemeAndSettings();
            };
            Button orgNowBtn = CreatePillOptionButton("Organize Desktop Now", false, tp, accent);
            orgNowBtn.Click += (s, e) => OrganizeDesktopAndNotify(true);
            Button addGameDrawerBtn = CreatePillOptionButton("+ Add Game...", false, tp, accent);
            addGameDrawerBtn.Click += (s, e) => AddCustomGameDialog();
            Button addFolderDrawerBtn = CreatePillOptionButton("+ Add Folder...", false, tp, accent);
            addFolderDrawerBtn.Click += (s, e) => AddCustomFolderDialog();
            folderActions.Children.Add(autoOrgBtn);
            folderActions.Children.Add(orgNowBtn);
            if (HasBlockedPublicDesktopShortcuts())
            {
                Button pubAdminBtn = CreatePillOptionButton("Move Public Desktop (Admin)", false, tp, accent);
                pubAdminBtn.Click += (s, e) => RunPublicDesktopAdminOrganize();
                folderActions.Children.Add(pubAdminBtn);
            }
            folderActions.Children.Add(addGameDrawerBtn);
            folderActions.Children.Add(addFolderDrawerBtn);
            settingsContent.Children.Add(folderActions);

            foreach (string cf in customFolders)
            {
                string capturedFolder = cf;
                Border fRow = new Border
                {
                    Background = MakeBrush(tp.CardBg),
                    BorderBrush = MakeBrush(tp.CardBorder),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 5, 6, 5),
                    Margin = new Thickness(0, 4, 0, 0)
                };
                Grid fg = new Grid();
                fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock fLbl = new TextBlock
                {
                    Text = capturedFolder,
                    FontSize = 10.5,
                    Foreground = MakeBrush(tp.TextSecondary),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = capturedFolder
                };
                Button rmBtn = new Button
                {
                    Content = "✕",
                    Width = 22,
                    Height = 22,
                    FontSize = 11,
                    Background = Brushes.Transparent,
                    Foreground = MakeBrush(tp.TextMuted),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                rmBtn.Click += (s, e) =>
                {
                    customFolders.Remove(capturedFolder);
                    SaveCustomFolders();
                    ScanItems();
                    SetupFolderWatchers();
                    ApplyThemeAndSettings();
                };
                Grid.SetColumn(fLbl, 0);
                Grid.SetColumn(rmBtn, 1);
                fg.Children.Add(fLbl);
                fg.Children.Add(rmBtn);
                fRow.Child = fg;
                settingsContent.Children.Add(fRow);
            }

            // 8. System Tray & Behavior
            AddDrawerSectionTitle("BEHAVIOR & COVERS", tp);
            WrapPanel behWrap = new WrapPanel();
            Button trayBtn = CreatePillOptionButton(userSettings.ShowTrayIcon ? "Tray Icon: On" : "Tray Icon: Off", userSettings.ShowTrayIcon, tp, accent);
            trayBtn.Click += (s, e) =>
            {
                userSettings.ShowTrayIcon = !userSettings.ShowTrayIcon;
                SaveSettings();
                UpdateTrayVisibility();
                ApplyThemeAndSettings();
            };
            Button minLaunchBtn = CreatePillOptionButton(userSettings.MinimizeToTrayOnLaunch ? "Minimize on Launch: On" : "Minimize on Launch: Off", userSettings.MinimizeToTrayOnLaunch, tp, accent);
            minLaunchBtn.Click += (s, e) =>
            {
                userSettings.MinimizeToTrayOnLaunch = !userSettings.MinimizeToTrayOnLaunch;
                SaveSettings();
                ApplyThemeAndSettings();
            };
            Button fetchCoversBtn = CreatePillOptionButton(userSettings.AutoFetchCovers ? "Auto-Fetch Posters: On" : "Auto-Fetch Posters: Off", userSettings.AutoFetchCovers, tp, accent);
            fetchCoversBtn.Click += (s, e) =>
            {
                userSettings.AutoFetchCovers = !userSettings.AutoFetchCovers;
                SaveSettings();
                ApplyThemeAndSettings();
            };
            behWrap.Children.Add(trayBtn);
            behWrap.Children.Add(minLaunchBtn);
            behWrap.Children.Add(fetchCoversBtn);
            settingsContent.Children.Add(behWrap);

            // 9. Backup & Updates
            AddDrawerSectionTitle("BACKUP & UPDATES", tp);
            WrapPanel buWrap = new WrapPanel();
            Button exportBtn = CreatePillOptionButton("Export Backup (.zip)", false, tp, accent);
            exportBtn.Click += (s, e) => ExportProfileBackup();
            Button importBtn = CreatePillOptionButton("Import Backup (.zip)", false, tp, accent);
            importBtn.Click += (s, e) => ImportProfileBackup();
            Button updBtn = CreatePillOptionButton(!string.IsNullOrEmpty(availableUpdateVersion) ? "Update to " + availableUpdateVersion : "Check for Updates", !string.IsNullOrEmpty(availableUpdateVersion), tp, accent);
            updBtn.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(availableUpdateVersion)) DownloadAndRunUpdate();
                else CheckForUpdatesAsync(true);
            };
            buWrap.Children.Add(exportBtn);
            buWrap.Children.Add(importBtn);
            buWrap.Children.Add(updBtn);
            settingsContent.Children.Add(buWrap);

            // 10. Hidden Games Restore (if any)
            if (hiddenNames.Count > 0)
            {
                AddDrawerSectionTitle("HIDDEN ITEMS", tp);
                Button restoreBtn = CreatePillOptionButton("Restore Hidden Games (" + hiddenNames.Count + ")", false, tp, accent);
                restoreBtn.Click += (s, e) =>
                {
                    hiddenNames.Clear();
                    SaveHidden();
                    ScanItems();
                    ApplyThemeAndSettings();
                };
                settingsContent.Children.Add(restoreBtn);
            }

            // 11. Reset Defaults
            Button resetBtn = CreatePillOptionButton("Reset All to Default", false, tp, accent);
            resetBtn.Margin = new Thickness(0, 18, 0, 4);
            resetBtn.Click += (s, e) =>
            {
                userSettings = new UserSettings();
                SaveSettings();
                UpdateTrayVisibility();
                ApplyThemeAndSettings();
            };
            settingsContent.Children.Add(resetBtn);
        }

        private void RefreshTagBar()
        {
            if (tagFilterBar == null) return;
            tagFilterBar.Children.Clear();
            List<string> tags = GetAllDefinedTags();
            if (tags.Count == 0)
            {
                tagFilterBar.Visibility = Visibility.Collapsed;
                return;
            }

            tagFilterBar.Visibility = Visibility.Visible;
            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();

            Button allTagsBtn = CreatePillOptionButton("All Tags", string.IsNullOrEmpty(activeTagFilter), tp, accent);
            allTagsBtn.Margin = new Thickness(0, 0, 6, 0);
            allTagsBtn.Padding = new Thickness(9, 4, 9, 4);
            allTagsBtn.Click += (s, e) => { activeTagFilter = ""; RefreshTagBar(); ApplyFilter(); };
            tagFilterBar.Children.Add(allTagsBtn);

            foreach (string t in tags)
            {
                string tCopy = t;
                bool active = string.Equals(activeTagFilter, tCopy, StringComparison.OrdinalIgnoreCase);
                Button tb = CreatePillOptionButton("#" + tCopy, active, tp, accent);
                tb.Margin = new Thickness(0, 0, 6, 0);
                tb.Padding = new Thickness(9, 4, 9, 4);
                tb.Click += (s, e) =>
                {
                    activeTagFilter = active ? "" : tCopy;
                    RefreshTagBar();
                    ApplyFilter();
                };
                tagFilterBar.Children.Add(tb);
            }
        }

        private Button CreateTabButton(string text)
        {
            Button btn = new Button
            {
                Content = text,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(14, 7, 14, 7),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand
            };

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "tabBorder";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

            FrameworkElementFactory contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);
            template.VisualTree = borderFactory;
            btn.Template = template;

            return btn;
        }

        private void SetFilter(string filter)
        {
            currentFilter = filter;
            ThemePalette tp = GetActiveTheme();
            Button[] tabs = new Button[] { btnAll, btnFav, btnGames, btnLaunchers };
            foreach (Button b in tabs)
            {
                b.Background = Brushes.Transparent;
                b.Foreground = MakeBrush(tp.TextSecondary);
            }

            Button active = btnAll;
            if (filter == "Favorites") active = btnFav;
            else if (filter == "Games") active = btnGames;
            else if (filter == "Launchers") active = btnLaunchers;

            active.Background = MakeBrush(tp.TabActiveBg);
            active.Foreground = MakeBrush(tp.TextPrimary);

            ApplyFilter();
        }

        private void ApplyFilter()
        {
            contentStack.Children.Clear();
            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();

            int favCount = 0;
            int gameCount = 0;
            int launcherCount = 0;
            foreach (ShortcutItem it in allItems)
            {
                if (it.IsFavorite) favCount++;
                if (it.Category == "Games") gameCount++;
                if (it.Category == "Launchers") launcherCount++;
            }

            statsFooter.Text = "Library Stats: " + allItems.Count + " Total Items  •  " + gameCount + " Games  •  " + launcherCount + " Launchers  •  " + favCount + " Favorites  •  Theme: " + tp.DisplayName;

            List<ShortcutItem> filtered = new List<ShortcutItem>();
            foreach (ShortcutItem it in allItems)
            {
                if (currentFilter == "Favorites" && !it.IsFavorite) continue;
                if (currentFilter == "Games" && it.Category != "Games") continue;
                if (currentFilter == "Launchers" && it.Category != "Launchers") continue;

                if (!string.IsNullOrEmpty(activeTagFilter))
                {
                    if (it.Tags == null || !it.Tags.Exists(x => string.Equals(x, activeTagFilter, StringComparison.OrdinalIgnoreCase)))
                        continue;
                }

                if (!string.IsNullOrEmpty(searchQuery))
                {
                    if (it.CleanName.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                }
                filtered.Add(it);
            }

            if (userSettings.SortMode == "FavoritesFirst")
            {
                filtered.Sort((a, b) =>
                {
                    int favCmp = b.IsFavorite.CompareTo(a.IsFavorite);
                    if (favCmp != 0) return favCmp;
                    return string.Compare(a.CleanName, b.CleanName, StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (userSettings.SortMode == "RecentlyPlayed")
            {
                filtered.Sort((a, b) =>
                {
                    int recCmp = b.LastPlayedTicks.CompareTo(a.LastPlayedTicks);
                    if (recCmp != 0) return recCmp;
                    return string.Compare(a.CleanName, b.CleanName, StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (userSettings.SortMode == "MostPlayed")
            {
                filtered.Sort((a, b) =>
                {
                    int playCmp = b.PlayCount.CompareTo(a.PlayCount);
                    if (playCmp != 0) return playCmp;
                    return string.Compare(a.CleanName, b.CleanName, StringComparison.OrdinalIgnoreCase);
                });
            }

            lastFilteredItems = filtered;
            countBlock.Text = filtered.Count + " items";

            if (filtered.Count == 0)
            {
                TextBlock emptyBlock = new TextBlock
                {
                    Text = currentFilter == "Favorites" ? "No favorites yet. Click the star on any card or right-click to add it here!" : "No items found matching your search.",
                    Foreground = MakeBrush(tp.TextMuted),
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 60, 0, 0)
                };
                contentStack.Children.Add(emptyBlock);
                return;
            }

            if (!userSettings.ShowHeaders)
            {
                WrapPanel wrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
                foreach (ShortcutItem item in filtered)
                {
                    wrap.Children.Add(CreateAppCard(item, tp, accent));
                }
                contentStack.Children.Add(wrap);
                return;
            }

            // Group by category
            Dictionary<string, List<ShortcutItem>> groups = new Dictionary<string, List<ShortcutItem>>();
            foreach (ShortcutItem item in filtered)
            {
                string groupKey = item.Category;
                if (!groups.ContainsKey(groupKey)) groups[groupKey] = new List<ShortcutItem>();
                groups[groupKey].Add(item);
            }

            foreach (var kvp in groups)
            {
                // Section Header
                StackPanel header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 10, 0, 8) };
                TextBlock hTitle = new TextBlock
                {
                    Text = kvp.Key.ToUpper(),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = kvp.Key == "Games" ? MakeBrush(accent) : MakeBrush(tp.AccentSecondary)
                };
                TextBlock hCount = new TextBlock
                {
                    Text = " (" + kvp.Value.Count + ")",
                    FontSize = 11,
                    Foreground = MakeBrush(tp.TextMuted),
                    VerticalAlignment = VerticalAlignment.Center
                };
                header.Children.Add(hTitle);
                header.Children.Add(hCount);
                contentStack.Children.Add(header);

                // Card Grid
                WrapPanel wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
                foreach (ShortcutItem item in kvp.Value)
                {
                    wrap.Children.Add(CreateAppCard(item, tp, accent));
                }
                contentStack.Children.Add(wrap);
            }
        }

        private string FormatPlayMeta(ShortcutItem item)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(item.SourceTag) && item.SourceTag != "Launcher")
                parts.Add(item.SourceTag.ToUpperInvariant());
            if (item.PlaySeconds >= 60)
                parts.Add(FormatDurationShort(item.PlaySeconds));
            else if (item.PlayCount > 0)
                parts.Add(item.PlayCount + "x");
            if (item.LastPlayedTicks > 0)
            {
                DateTime dt = new DateTime(item.LastPlayedTicks, DateTimeKind.Utc).ToLocalTime();
                TimeSpan diff = DateTime.Now - dt;
                if (diff.TotalHours < 24 && dt.Date == DateTime.Now.Date) parts.Add("Today");
                else if (diff.TotalDays < 2) parts.Add("1d");
                else parts.Add(((int)diff.TotalDays) + "d");
            }
            return string.Join(" · ", parts);
        }

        private UIElement CreateAppCard(ShortcutItem item, ThemePalette tp, Color accent)
        {
            double cardW, cardH, iconSz;
            GetCardDimensions(out cardW, out cardH, out iconSz);
            double cardR = GetCardCornerRadius();
            bool isPosterMode = userSettings.ViewMode == "Posters";

            Border cardBorder = new Border
            {
                Width = cardW,
                Height = cardH,
                Margin = new Thickness(5),
                Background = MakeBrush(tp.CardBg),
                BorderBrush = MakeBrush(tp.CardBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(cardR),
                Cursor = Cursors.Hand,
                AllowDrop = true
            };
            cardBorder.DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effects = DragDropEffects.Copy;
                    cardBorder.BorderBrush = MakeBrush(accent);
                }
            };
            cardBorder.Drop += (s, e) => HandleCardImageDrop(item, e);

            string tip = item.CleanName;
            if (!string.IsNullOrEmpty(item.SourceTag)) tip += "  (" + item.SourceTag + ")";
            if (item.PlaySeconds >= 60) tip += "\nPlaytime: " + FormatDurationShort(item.PlaySeconds);
            if (item.PlayCount > 0) tip += "\nLaunched " + item.PlayCount + "x";
            if (item.Tags != null && item.Tags.Count > 0) tip += "\nTags: " + string.Join(", ", item.Tags);
            cardBorder.ToolTip = tip;

            Grid cardGrid = new Grid();
            string metaText = userSettings.ShowMeta ? FormatPlayMeta(item) : "";

            if (isPosterMode)
            {
                if (!item.PosterChecked)
                {
                    item.PosterChecked = true;
                    item.PosterImage = ResolvePosterImage(item);
                }
                RectangleGeometry clipGeom = new RectangleGeometry(new Rect(0, 0, Math.Max(1, cardW - 2), Math.Max(1, cardH - 2)), Math.Max(0, cardR - 1), Math.Max(0, cardR - 1));
                clipGeom.Freeze();
                cardGrid.Clip = clipGeom;

                if (item.PosterImage == null)
                {
                    // Stylized poster card fallback for games awaiting cover fetch or without poster art
                    Border gradBg = new Border
                    {
                        IsHitTestVisible = false,
                        Background = new LinearGradientBrush(
                            WithAlpha(accent, tp.IsLight ? (byte)32 : (byte)55),
                            tp.CardBg,
                            45)
                    };
                    cardGrid.Children.Add(gradBg);

                    Image centerIcon = new Image
                    {
                        Width = iconSz,
                        Height = iconSz,
                        Stretch = Stretch.Uniform,
                        Source = item.IconImage,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 0, 26)
                    };
                    RenderOptions.SetBitmapScalingMode(centerIcon, BitmapScalingMode.HighQuality);
                    cardGrid.Children.Add(centerIcon);
                }

                Image posterImg = new Image
                {
                    Source = item.PosterImage,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = item.PosterImage != null ? Visibility.Visible : Visibility.Collapsed
                };
                RenderOptions.SetBitmapScalingMode(posterImg, BitmapScalingMode.HighQuality);
                item.PosterImageControl = posterImg;
                cardGrid.Children.Add(posterImg);

                if (item.PosterImage == null && userSettings.AutoFetchCovers && item.Category == "Games")
                {
                    QueueBackgroundCoverFetch(item);
                }

                // Bottom gradient scrim for readable title over cover art
                Border scrim = new Border
                {
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Height = 76,
                    IsHitTestVisible = false,
                    Background = new LinearGradientBrush(
                        Color.FromArgb(0, 8, 9, 16),
                        Color.FromArgb(item.PosterImage != null ? (byte)235 : (byte)150, 8, 9, 16),
                        90)
                };
                cardGrid.Children.Add(scrim);

                StackPanel bottomInfo = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(8, 0, 8, 8),
                    IsHitTestVisible = false
                };
                TextBlock posterLabel = new TextBlock
                {
                    Text = item.CleanName,
                    FontSize = userSettings.CardSize == "Compact" ? 11 : 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = item.PosterImage != null ? Brushes.White : MakeBrush(tp.TextPrimary),
                    TextWrapping = TextWrapping.Wrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxHeight = 34,
                    LineHeight = 15
                };
                item.PosterTitleTextBlock = posterLabel;
                bottomInfo.Children.Add(posterLabel);
                if (!string.IsNullOrEmpty(metaText))
                {
                    TextBlock metaBlk = new TextBlock
                    {
                        Text = metaText,
                        FontSize = 9.5,
                        Foreground = item.PosterImage != null ? MakeBrush(Color.FromRgb(203, 213, 225)) : MakeBrush(tp.TextMuted),
                        Margin = new Thickness(0, 2, 0, 0)
                    };
                    item.PosterMetaTextBlock = metaBlk;
                    bottomInfo.Children.Add(metaBlk);
                }
                cardGrid.Children.Add(bottomInfo);
            }
            else
            {
                // Icons Grid Mode
                StackPanel cardStack = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 10, 6, 6)
                };

                Image img = new Image
                {
                    Width = iconSz,
                    Height = iconSz,
                    Stretch = Stretch.Uniform,
                    Source = item.IconImage,
                    Margin = new Thickness(0, 0, 0, userSettings.CardSize == "Compact" ? 5 : 7)
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                TextBlock label = new TextBlock
                {
                    Text = item.CleanName,
                    FontSize = userSettings.CardSize == "Compact" ? 10.5 : 11,
                    Foreground = MakeBrush(tp.TextPrimary),
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = cardW - 18,
                    MaxHeight = userSettings.ShowMeta && !string.IsNullOrEmpty(metaText) && userSettings.CardSize == "Compact" ? 16 : 30,
                    LineHeight = 13.5
                };

                cardStack.Children.Add(img);
                cardStack.Children.Add(label);

                if (!string.IsNullOrEmpty(metaText))
                {
                    cardStack.Children.Add(new TextBlock
                    {
                        Text = metaText,
                        FontSize = 9,
                        Foreground = MakeBrush(tp.TextMuted),
                        TextAlignment = TextAlignment.Center,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                cardGrid.Children.Add(cardStack);
            }

            // Star Button (Top Right)
            Border starBorder = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 5, 5, 0),
                Background = isPosterMode && item.PosterImage != null ? MakeBrush(Color.FromArgb(135, 10, 12, 20)) : Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            TextBlock starText = new TextBlock
            {
                Text = item.IsFavorite ? "\u2605" : "\u2606",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = item.IsFavorite ? MakeBrush(Color.FromRgb(250, 204, 21)) : MakeBrush(isPosterMode && item.PosterImage != null ? Color.FromRgb(226, 232, 240) : tp.StarInactive),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            item.StarTextBlock = starText;
            starBorder.Child = starText;

            Color starDefaultBg = isPosterMode && item.PosterImage != null ? Color.FromArgb(135, 10, 12, 20) : Colors.Transparent;
            starBorder.MouseEnter += (s, e) => starBorder.Background = MakeBrush(Color.FromArgb(75, accent.R, accent.G, accent.B));
            starBorder.MouseLeave += (s, e) => starBorder.Background = MakeBrush(starDefaultBg);

            starBorder.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                ToggleFavorite(item);
            };

            cardGrid.Children.Add(starBorder);
            cardBorder.Child = cardGrid;

            // Themed Context Menu (Right Click) — custom template, zero white gutter
            ContextMenu menu = CreateThemedContextMenu(tp);

            MenuItem mLaunch = CreateThemedMenuItem("Launch Game", FontWeights.Bold, tp);
            mLaunch.Click += (s, e) => LaunchItem(item, false);

            MenuItem mAdmin = CreateThemedMenuItem("Run as Administrator", FontWeights.Normal, tp);
            mAdmin.Click += (s, e) => LaunchItem(item, true);

            MenuItem mFav = CreateThemedMenuItem(item.IsFavorite ? "Remove from Favorites" : "Add to Favorites", FontWeights.Normal, tp);
            mFav.Click += (s, e) =>
            {
                ToggleFavorite(item);
                mFav.Header = item.IsFavorite ? "Remove from Favorites" : "Add to Favorites";
            };

            MenuItem mFolder = CreateThemedMenuItem("Show in Folder", FontWeights.Normal, tp);
            mFolder.Click += (s, e) => ShowInFolder(item);

            MenuItem mCopy = CreateThemedMenuItem("Copy Target Path", FontWeights.Normal, tp);
            mCopy.Click += (s, e) =>
            {
                string p = item.Path;
                if (!string.IsNullOrEmpty(item.TargetPath) &&
                    item.TargetPath.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) < 0 &&
                    item.TargetPath.IndexOf("system32", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    p = item.TargetPath;
                }
                else if (!string.IsNullOrEmpty(item.WorkingFolder) &&
                    item.WorkingFolder.IndexOf("system32", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    p = item.WorkingFolder;
                }
                Clipboard.SetText(p);
            };

            MenuItem mRename = CreateThemedMenuItem("Rename...", FontWeights.Normal, tp);
            mRename.Click += (s, e) => OpenRenameDialog(item);

            MenuItem mTags = CreateThemedMenuItem("Tags / Collections...", FontWeights.Normal, tp);
            mTags.Click += (s, e) => OpenTagsDialog(item);

            MenuItem mChangeIcon = CreateThemedMenuItem("Change Icon...", FontWeights.Normal, tp);
            mChangeIcon.Click += (s, e) => ChangeCustomIcon(item);

            MenuItem mChangeCover = CreateThemedMenuItem("Change Poster / Cover...", FontWeights.Normal, tp);
            mChangeCover.Click += (s, e) => ChangeCustomCover(item);

            bool isCustomShortcut = !string.IsNullOrEmpty(item.Path) &&
                item.Path.StartsWith(customShortcutsDir, StringComparison.OrdinalIgnoreCase);

            MenuItem mHide = CreateThemedMenuItem(isCustomShortcut ? "Remove Added Game" : "Hide from Library", FontWeights.Normal, tp);
            mHide.Click += (s, e) =>
            {
                if (isCustomShortcut)
                {
                    try { if (File.Exists(item.Path)) File.Delete(item.Path); } catch { }
                    allItems.Remove(item);
                    ApplyFilter();
                }
                else
                {
                    HideItem(item);
                }
            };

            menu.Items.Add(mLaunch);
            menu.Items.Add(mAdmin);
            menu.Items.Add(CreateThemedSeparator(tp));
            menu.Items.Add(mFav);
            menu.Items.Add(mTags);
            menu.Items.Add(mFolder);
            menu.Items.Add(mCopy);
            menu.Items.Add(CreateThemedSeparator(tp));
            menu.Items.Add(mRename);
            menu.Items.Add(mChangeIcon);
            menu.Items.Add(mChangeCover);
            menu.Items.Add(mHide);

            cardBorder.ContextMenu = menu;

            // Hover effects
            cardBorder.MouseEnter += (s, e) =>
            {
                cardBorder.Background = MakeBrush(tp.CardHoverBg);
                cardBorder.BorderBrush = MakeBrush(accent);
            };
            cardBorder.MouseLeave += (s, e) =>
            {
                cardBorder.Background = MakeBrush(tp.CardBg);
                cardBorder.BorderBrush = MakeBrush(tp.CardBorder);
            };

            cardBorder.MouseLeftButtonDown += (s, e) =>
            {
                LaunchItem(item, false);
            };

            return cardBorder;
        }

        private ContextMenu CreateThemedContextMenu(ThemePalette tp)
        {
            ContextMenu menu = new ContextMenu
            {
                Background = MakeBrush(tp.MenuBg),
                Foreground = MakeBrush(tp.TextPrimary),
                BorderBrush = MakeBrush(tp.MenuBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4)
            };

            ControlTemplate cmTemplate = new ControlTemplate(typeof(ContextMenu));
            FrameworkElementFactory cmBorder = new FrameworkElementFactory(typeof(Border));
            cmBorder.SetValue(Border.BackgroundProperty, MakeBrush(tp.MenuBg));
            cmBorder.SetValue(Border.BorderBrushProperty, MakeBrush(tp.MenuBorder));
            cmBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            cmBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            cmBorder.SetValue(Border.PaddingProperty, new Thickness(4, 5, 4, 5));
            var shadow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(0, 0, 0),
                BlurRadius = 18,
                ShadowDepth = 4,
                Opacity = tp.IsLight ? 0.22 : 0.7
            };
            shadow.Freeze();
            cmBorder.SetValue(FrameworkElement.EffectProperty, shadow);
            FrameworkElementFactory cmItemsPresenter = new FrameworkElementFactory(typeof(ItemsPresenter));
            cmBorder.AppendChild(cmItemsPresenter);
            cmTemplate.VisualTree = cmBorder;
            menu.Template = cmTemplate;
            return menu;
        }

        private void OpenAddMenu()
        {
            ThemePalette tp = GetActiveTheme();
            ContextMenu menu = CreateThemedContextMenu(tp);
            menu.PlacementTarget = addBtn;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;

            MenuItem mAddGame = CreateThemedMenuItem("Add Game (.exe / .lnk)...", FontWeights.Bold, tp);
            mAddGame.Click += (s, e) => AddCustomGameDialog();

            MenuItem mAddFolder = CreateThemedMenuItem("Add Folder to Scan...", FontWeights.Normal, tp);
            mAddFolder.Click += (s, e) => AddCustomFolderDialog();

            MenuItem mOrganize = CreateThemedMenuItem("Organize Desktop (Games & Launchers)", FontWeights.Normal, tp);
            mOrganize.Click += (s, e) => OrganizeDesktopAndNotify(true);

            menu.Items.Add(mAddGame);
            menu.Items.Add(mAddFolder);
            menu.Items.Add(CreateThemedSeparator(tp));
            menu.Items.Add(mOrganize);
            menu.IsOpen = true;
        }

        private void AddCustomGameDialog()
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog();
                dlg.Title = "Add Game or Shortcut to PlayHub";
                dlg.Filter = "Games & Shortcuts|*.exe;*.lnk;*.url|All Files|*.*";
                dlg.DereferenceLinks = false;
                if (dlg.ShowDialog() == true)
                {
                    string selected = dlg.FileName;
                    string ext = System.IO.Path.GetExtension(selected);
                    string baseName = System.IO.Path.GetFileNameWithoutExtension(selected);

                    if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase))
                    {
                        string dst = System.IO.Path.Combine(customShortcutsDir, System.IO.Path.GetFileName(selected));
                        File.Copy(selected, dst, true);
                    }
                    else
                    {
                        string dstLnk = System.IO.Path.Combine(customShortcutsDir, baseName + ".lnk");
                        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                        dynamic shell = Activator.CreateInstance(shellType);
                        dynamic sc = shell.CreateShortcut(dstLnk);
                        sc.TargetPath = selected;
                        sc.WorkingDirectory = System.IO.Path.GetDirectoryName(selected);
                        sc.Save();
                    }

                    ScanItems();
                    ApplyFilter();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add game: " + ex.Message, "PlayHub Error");
            }
        }

        private void AddCustomFolderDialog()
        {
            try
            {
                using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                {
                    fbd.Description = "Select a folder containing games or shortcuts to auto-scan:";
                    fbd.ShowNewFolderButton = false;
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string folder = fbd.SelectedPath;
                        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder) && !customFolders.Contains(folder))
                        {
                            customFolders.Add(folder);
                            SaveCustomFolders();
                            ScanItems();
                            SetupFolderWatchers();
                            ApplyThemeAndSettings();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add folder: " + ex.Message, "PlayHub Error");
            }
        }

        private Separator CreateThemedSeparator(ThemePalette tp)
        {
            Separator sep = new Separator();
            ControlTemplate sepTemplate = new ControlTemplate(typeof(Separator));
            FrameworkElementFactory sepBorder = new FrameworkElementFactory(typeof(Border));
            sepBorder.SetValue(Border.BackgroundProperty, MakeBrush(tp.MenuBorder));
            sepBorder.SetValue(Border.HeightProperty, 1.0);
            sepBorder.SetValue(Border.MarginProperty, new Thickness(8, 4, 8, 4));
            sepTemplate.VisualTree = sepBorder;
            sep.Template = sepTemplate;
            return sep;
        }

        private MenuItem CreateThemedMenuItem(string header, FontWeight weight, ThemePalette tp)
        {
            MenuItem mi = new MenuItem();
            mi.Header = header;
            mi.FontWeight = weight;
            mi.Foreground = MakeBrush(tp.TextPrimary);
            mi.Background = Brushes.Transparent;
            mi.BorderThickness = new Thickness(0);

            ControlTemplate ct = new ControlTemplate(typeof(MenuItem));
            FrameworkElementFactory outerBorder = new FrameworkElementFactory(typeof(Border));
            outerBorder.Name = "menuBorder";
            outerBorder.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            outerBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            outerBorder.SetValue(Border.MarginProperty, new Thickness(4, 2, 4, 2));
            outerBorder.SetValue(Border.PaddingProperty, new Thickness(12, 7, 16, 7));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.ContentSourceProperty, "Header");
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);

            outerBorder.AppendChild(cp);
            ct.VisualTree = outerBorder;

            Trigger highlightTrigger = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            highlightTrigger.Setters.Add(new Setter(Border.BackgroundProperty, MakeBrush(tp.MenuHoverBg), "menuBorder"));
            ct.Triggers.Add(highlightTrigger);

            mi.Template = ct;
            return mi;
        }

        private void ChooseBackgroundImage()
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog();
                dlg.Title = "Select Wallpaper Image for PlayHub";
                dlg.Filter = "Image Files|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All Files|*.*";
                if (dlg.ShowDialog() == true)
                {
                    userSettings.BackgroundImagePath = dlg.FileName;
                    SaveSettings();
                    ApplyThemeAndSettings();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load wallpaper: " + ex.Message, "PlayHub Error");
            }
        }

        private void ChangeCustomCover(ShortcutItem item)
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog();
                dlg.Title = "Select Custom Poster / Cover for " + item.CleanName;
                dlg.Filter = "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp|All Files|*.*";
                if (dlg.ShowDialog() == true)
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.DecodePixelWidth = 360;
                    bi.UriSource = new Uri(dlg.FileName, UriKind.Absolute);
                    bi.EndInit();
                    bi.Freeze();

                    string safeBase = Regex.Replace(item.BaseName, @"[^\w\-]", "_");
                    string coverPath = System.IO.Path.Combine(coversDir, safeBase + ".png");
                    SaveBitmapSourceToPng(bi, coverPath);
                    item.PosterImage = LoadPosterFromFile(coverPath);
                    userSettings.ViewMode = "Posters";
                    SaveSettings();
                    ApplyThemeAndSettings();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change cover: " + ex.Message, "PlayHub Error");
            }
        }

        private void OpenRenameDialog(ShortcutItem item)
        {
            if (renameOverlay == null) return;
            renameTargetItem = item;
            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();

            renameTitleText.Text = "Rename \"" + item.BaseName + "\"";
            renameInput.Text = item.CleanName;

            StackPanel rootStack = renameBoxCard.Child as StackPanel;
            if (rootStack != null && rootStack.Children.Count >= 3)
            {
                StackPanel btnRow = rootStack.Children[2] as StackPanel;
                if (btnRow != null)
                {
                    for (int i = 0; i < btnRow.Children.Count; i++)
                    {
                        Button b = btnRow.Children[i] as Button;
                        if (b == null) continue;
                        bool isPrimary = (i == 2);
                        b.Background = isPrimary ? MakeBrush(accent) : MakeBrush(tp.CardBg);
                        b.BorderBrush = isPrimary ? MakeBrush(accent) : MakeBrush(tp.CardBorder);
                        b.Foreground = isPrimary ? MakeBrush(tp.IsLight ? Colors.White : tp.TextPrimary) : MakeBrush(tp.TextSecondary);
                    }
                }
            }

            renameOverlay.Visibility = Visibility.Visible;
            renameInput.Focus();
            renameInput.SelectAll();
        }

        private void CloseRenameDialog()
        {
            if (renameOverlay != null) renameOverlay.Visibility = Visibility.Collapsed;
            renameTargetItem = null;
        }

        private void CommitRename()
        {
            if (renameTargetItem != null && renameInput != null)
            {
                string val = renameInput.Text.Trim();
                if (!string.IsNullOrEmpty(val))
                {
                    if (string.Equals(val, renameTargetItem.BaseName, StringComparison.Ordinal))
                    {
                        aliasMap.Remove(renameTargetItem.BaseName);
                    }
                    else
                    {
                        aliasMap[renameTargetItem.BaseName] = val;
                    }
                    SaveAliases();
                    ApplyItemMetadata(renameTargetItem);
                    allItems.Sort((a, b) => string.Compare(a.CleanName, b.CleanName, StringComparison.OrdinalIgnoreCase));
                    ApplyFilter();
                }
            }
            CloseRenameDialog();
        }

        private void ResetRename()
        {
            if (renameTargetItem != null)
            {
                aliasMap.Remove(renameTargetItem.BaseName);
                SaveAliases();
                ApplyItemMetadata(renameTargetItem);
                allItems.Sort((a, b) => string.Compare(a.CleanName, b.CleanName, StringComparison.OrdinalIgnoreCase));
                ApplyFilter();
            }
            CloseRenameDialog();
        }

        private void ChangeCustomIcon(ShortcutItem item)
        {
            try
            {
                OpenFileDialog dlg = new OpenFileDialog();
                dlg.Title = "Select Custom Icon for " + item.CleanName;
                dlg.Filter = "Images & Icons|*.png;*.jpg;*.jpeg;*.ico;*.exe|All Files|*.*";
                if (dlg.ShowDialog() == true)
                {
                    string file = dlg.FileName;
                    BitmapSource newBs = null;
                    if (file.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    {
                        newBs = ExtractIconFromIcoFile(file);
                    }
                    else if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        newBs = ExtractHighResIconFromBinary(file);
                    }
                    else
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.DecodePixelWidth = 256;
                        bi.UriSource = new Uri(file, UriKind.Absolute);
                        bi.EndInit();
                        bi.Freeze();
                        newBs = bi;
                    }

                    if (newBs != null)
                    {
                        string safeName = Regex.Replace(item.BaseName, @"[^\w\-]", "_");
                        string cachePath = System.IO.Path.Combine(iconCacheDir, safeName + ".png");
                        SaveBitmapSourceToPng(newBs, cachePath);
                        item.IconImage = LoadBitmapFromFile(cachePath);
                        ApplyFilter();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change icon: " + ex.Message, "PlayHub Error");
            }
        }

        private void HideItem(ShortcutItem item)
        {
            hiddenNames.Add(item.BaseName);
            SaveHidden();
            allItems.Remove(item);
            ApplyFilter();
        }

        private void ToggleFavorite(ShortcutItem item)
        {
            item.IsFavorite = !item.IsFavorite;
            if (item.IsFavorite) favoriteNames.Add(item.BaseName);
            else favoriteNames.Remove(item.BaseName);
            SaveFavorites();

            if (item.StarTextBlock != null)
            {
                ThemePalette tp = GetActiveTheme();
                item.StarTextBlock.Text = item.IsFavorite ? "\u2605" : "\u2606";
                item.StarTextBlock.Foreground = item.IsFavorite ? MakeBrush(Color.FromRgb(250, 204, 21)) : MakeBrush(tp.StarInactive);
            }

            if (currentFilter == "Favorites" && !item.IsFavorite || userSettings.SortMode == "FavoritesFirst")
            {
                ApplyFilter();
            }
        }

        private void LaunchItem(ShortcutItem item, bool asAdmin)
        {
            try
            {
                bool isProtocol = !string.IsNullOrEmpty(item.Path) &&
                    (item.Path.StartsWith("steam://", StringComparison.OrdinalIgnoreCase) ||
                     item.Path.StartsWith("com.epicgames.launcher://", StringComparison.OrdinalIgnoreCase) ||
                     item.Path.StartsWith("uplay://", StringComparison.OrdinalIgnoreCase));

                ProcessStartInfo psi = new ProcessStartInfo();
                if (asAdmin && isProtocol && !string.IsNullOrEmpty(item.TargetPath) && File.Exists(item.TargetPath))
                {
                    psi.FileName = item.TargetPath;
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                }
                else
                {
                    psi.FileName = item.Path;
                    if (!string.IsNullOrEmpty(item.LaunchArgs)) psi.Arguments = item.LaunchArgs;
                    psi.UseShellExecute = true;
                    if (asAdmin && !isProtocol)
                    {
                        psi.Verb = "runas";
                    }
                }
                Process launched = Process.Start(psi);

                item.PlayCount++;
                item.LastPlayedTicks = DateTime.UtcNow.Ticks;
                playCounts[item.BaseName] = item.PlayCount;
                lastPlayedMap[item.BaseName] = item.LastPlayedTicks;
                SaveStats();

                bool minimized = false;
                if (userSettings.MinimizeToTrayOnLaunch && item.Category == "Games")
                {
                    MinimizeToTray();
                    minimized = true;
                }
                StartSessionMonitor(item, launched, minimized);

                if (userSettings.ShowMeta || userSettings.SortMode == "RecentlyPlayed" || userSettings.SortMode == "MostPlayed")
                {
                    ApplyFilter();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not launch item: " + ex.Message, "PlayHub Error");
            }
        }

        private void ShowInFolder(ShortcutItem item)
        {
            try
            {
                // 1. If we have a verified working/game installation folder
                if (!string.IsNullOrEmpty(item.WorkingFolder) &&
                    Directory.Exists(item.WorkingFolder) &&
                    item.WorkingFolder.IndexOf("System32", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    // If target executable exists in it, select that executable
                    if (!string.IsNullOrEmpty(item.TargetPath) &&
                        File.Exists(item.TargetPath) &&
                        item.TargetPath.IndexOf("System32", StringComparison.OrdinalIgnoreCase) < 0 &&
                        item.TargetPath.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        Process.Start("explorer.exe", "/select,\"" + item.TargetPath + "\"");
                        return;
                    }

                    // Look for the main game exe in the folder to select it directly
                    string best = FindMainGameExe(item.WorkingFolder, item.CleanName);
                    if (!string.IsNullOrEmpty(best) && File.Exists(best))
                    {
                        Process.Start("explorer.exe", "/select,\"" + best + "\"");
                        return;
                    }

                    // Otherwise open the game folder directly
                    Process.Start("explorer.exe", "\"" + item.WorkingFolder + "\"");
                    return;
                }

                // 2. Direct executable check
                if (!string.IsNullOrEmpty(item.TargetPath) &&
                    File.Exists(item.TargetPath) &&
                    item.TargetPath.IndexOf("System32", StringComparison.OrdinalIgnoreCase) < 0 &&
                    item.TargetPath.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Process.Start("explorer.exe", "/select,\"" + item.TargetPath + "\"");
                    return;
                }

                // 3. Fallback: select shortcut in Desktop\Games or Desktop\Launchers
                if (File.Exists(item.Path))
                {
                    Process.Start("explorer.exe", "/select,\"" + item.Path + "\"");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open folder: " + ex.Message, "PlayHub Error");
            }
        }
    }
}
