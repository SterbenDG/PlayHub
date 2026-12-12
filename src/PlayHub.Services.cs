using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

using SD = System.Drawing;
using WF = System.Windows.Forms;

namespace PlayHub
{
    public partial class MainWindow
    {
        private class ActiveGameSession
        {
            public ShortcutItem Item;
            public DateTime StartUtc;
            public DateTime LastTickUtc;
            public int MatchedPid;
            public string ExeStem;
            public string WorkingFolder;
            public bool ProcessSeen;
            public int AccumulatedSeconds;
            public bool MinimizedToTray;
        }

        private WF.NotifyIcon trayIcon;
        private System.Windows.Threading.DispatcherTimer playtimeTimer;
        private List<ActiveGameSession> activeSessions = new List<ActiveGameSession>();
        private Dictionary<string, List<string>> itemTagsMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private string activeTagFilter = "";
        private HashSet<string> coverFetchInFlight = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> coverFetchMissed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object coverQueueLock = new object();
        private string availableUpdateVersion = "";
        private string availableUpdateInstallerUrl = "";
        private string availableUpdatePageUrl = "";
        private Button updatePillBtn;

        // =========================================================================
        // 1. SYSTEM TRAY
        // =========================================================================
        private void InitializeTrayIcon()
        {
            if (trayIcon != null) return;
            try
            {
                trayIcon = new WF.NotifyIcon();
                trayIcon.Text = "PlayHub Game Launcher";
                try
                {
                    trayIcon.Icon = SD.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                }
                catch
                {
                    trayIcon.Icon = SD.SystemIcons.Application;
                }

                WF.ContextMenuStrip cms = new WF.ContextMenuStrip();
                cms.Items.Add("Open PlayHub", null, (s, e) => Dispatcher.BeginInvoke((Action)RestoreFromTray));
                cms.Items.Add("Organize Desktop Now", null, (s, e) => Dispatcher.BeginInvoke((Action)(() => { RestoreFromTray(); OrganizeDesktopAndNotify(true); })));
                cms.Items.Add(new WF.ToolStripSeparator());
                cms.Items.Add("Exit PlayHub", null, (s, e) => Dispatcher.BeginInvoke((Action)Close));
                trayIcon.ContextMenuStrip = cms;
                trayIcon.DoubleClick += (s, e) => Dispatcher.BeginInvoke((Action)RestoreFromTray);
                trayIcon.Visible = userSettings.ShowTrayIcon;
            }
            catch { }
        }

        private void UpdateTrayVisibility()
        {
            if (trayIcon == null) InitializeTrayIcon();
            if (trayIcon != null)
            {
                trayIcon.Visible = userSettings.ShowTrayIcon || Visibility == Visibility.Hidden;
            }
        }

        private void MinimizeToTray()
        {
            InitializeTrayIcon();
            if (trayIcon != null) trayIcon.Visible = true;
            Hide();
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Focus();
            UpdateTrayVisibility();
        }

        private void DisposeTrayIcon()
        {
            try
            {
                if (trayIcon != null)
                {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                    trayIcon = null;
                }
            }
            catch { }
        }

        // =========================================================================
        // 2. PLAYTIME TRACKING
        // =========================================================================
        private void StartSessionMonitor(ShortcutItem item, Process directProc, bool minimizedToTray)
        {
            string exeStem = "";
            if (!string.IsNullOrEmpty(item.TargetPath) && item.TargetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                try { exeStem = System.IO.Path.GetFileNameWithoutExtension(item.TargetPath); } catch { }
            }

            ActiveGameSession sess = new ActiveGameSession
            {
                Item = item,
                StartUtc = DateTime.UtcNow,
                LastTickUtc = DateTime.UtcNow,
                MatchedPid = (directProc != null && !directProc.HasExited) ? directProc.Id : 0,
                ExeStem = exeStem,
                WorkingFolder = item.WorkingFolder ?? "",
                ProcessSeen = (directProc != null),
                AccumulatedSeconds = 0,
                MinimizedToTray = minimizedToTray
            };
            activeSessions.Add(sess);

            if (playtimeTimer == null)
            {
                playtimeTimer = new System.Windows.Threading.DispatcherTimer();
                playtimeTimer.Interval = TimeSpan.FromSeconds(5);
                playtimeTimer.Tick += (s, e) => TickPlaytimeMonitor();
            }
            if (!playtimeTimer.IsEnabled) playtimeTimer.Start();
        }

        private bool IsSessionProcessRunning(ActiveGameSession sess)
        {
            try
            {
                if (sess.MatchedPid > 0)
                {
                    try
                    {
                        Process p = Process.GetProcessById(sess.MatchedPid);
                        if (p != null && !p.HasExited) return true;
                    }
                    catch { sess.MatchedPid = 0; }
                }

                bool hasFolder = !string.IsNullOrEmpty(sess.WorkingFolder) &&
                                 sess.WorkingFolder.IndexOf("System32", StringComparison.OrdinalIgnoreCase) < 0;
                bool hasStem = !string.IsNullOrEmpty(sess.ExeStem) &&
                               !sess.ExeStem.Equals("cmd", StringComparison.OrdinalIgnoreCase) &&
                               !sess.ExeStem.Equals("explorer", StringComparison.OrdinalIgnoreCase) &&
                               !sess.ExeStem.Equals("steam", StringComparison.OrdinalIgnoreCase);

                if (!hasFolder && !hasStem) return false;

                Process[] procs = Process.GetProcesses();
                foreach (Process p in procs)
                {
                    try
                    {
                        if (p.Id <= 4) continue;
                        if (hasStem && string.Equals(p.ProcessName, sess.ExeStem, StringComparison.OrdinalIgnoreCase))
                        {
                            sess.MatchedPid = p.Id;
                            return true;
                        }
                        if (hasFolder)
                        {
                            string modPath = null;
                            try { modPath = p.MainModule.FileName; } catch { }
                            if (!string.IsNullOrEmpty(modPath) &&
                                modPath.StartsWith(sess.WorkingFolder, StringComparison.OrdinalIgnoreCase) &&
                                !IsHelperExeName(System.IO.Path.GetFileNameWithoutExtension(modPath)))
                            {
                                sess.MatchedPid = p.Id;
                                return true;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        private void TickPlaytimeMonitor()
        {
            if (activeSessions.Count == 0)
            {
                if (playtimeTimer != null) playtimeTimer.Stop();
                return;
            }

            DateTime now = DateTime.UtcNow;
            bool statsDirty = false;
            List<ActiveGameSession> ended = new List<ActiveGameSession>();

            foreach (ActiveGameSession sess in activeSessions)
            {
                bool running = IsSessionProcessRunning(sess);
                double sinceStart = (now - sess.StartUtc).TotalSeconds;
                double delta = Math.Max(0, (now - sess.LastTickUtc).TotalSeconds);
                sess.LastTickUtc = now;

                if (running)
                {
                    sess.ProcessSeen = true;
                    int addSec = (int)Math.Round(delta);
                    if (addSec > 0 && addSec < 120)
                    {
                        sess.AccumulatedSeconds += addSec;
                        long prev = 0;
                        playSecondsMap.TryGetValue(sess.Item.BaseName, out prev);
                        long total = prev + addSec;
                        playSecondsMap[sess.Item.BaseName] = total;
                        sess.Item.PlaySeconds = total;
                        statsDirty = true;
                    }
                }
                else
                {
                    // Allow 45 seconds grace period for Steam/Epic/Ubisoft wrapper launch before giving up
                    if (sess.ProcessSeen || sinceStart > 45)
                    {
                        ended.Add(sess);
                    }
                }
            }

            if (statsDirty) SaveStats();

            foreach (ActiveGameSession sess in ended)
            {
                activeSessions.Remove(sess);
                if (sess.MinimizedToTray && Visibility == Visibility.Hidden)
                {
                    RestoreFromTray();
                }
                if (sess.AccumulatedSeconds >= 10)
                {
                    ShowToast(sess.Item.CleanName + ": +" + FormatDurationShort(sess.AccumulatedSeconds) + " played");
                    ApplyFilter();
                }
            }

            if (activeSessions.Count == 0 && playtimeTimer != null)
            {
                playtimeTimer.Stop();
            }
        }

        private string FormatDurationShort(long totalSeconds)
        {
            if (totalSeconds < 60) return totalSeconds + "s";
            long mins = totalSeconds / 60;
            if (mins < 60) return mins + "m";
            double hrs = totalSeconds / 3600.0;
            return hrs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "h";
        }

        // =========================================================================
        // 3. LOCAL & ONLINE COVER ART DISCOVERY
        // =========================================================================
        private string FindLocalGameCoverPath(ShortcutItem item)
        {
            try
            {
                if (!string.IsNullOrEmpty(item.SteamAppId))
                {
                    string sp = FindSteamPosterPath(item.SteamAppId);
                    if (!string.IsNullOrEmpty(sp)) return sp;
                }

                if (!string.IsNullOrEmpty(item.WorkingFolder) && Directory.Exists(item.WorkingFolder))
                {
                    string[] candidates = new string[] {
                        "boxart.png", "boxart.jpg", "cover.png", "cover.jpg",
                        "poster.png", "poster.jpg", "hero.png", "hero.jpg"
                    };
                    foreach (string c in candidates)
                    {
                        string p = System.IO.Path.Combine(item.WorkingFolder, c);
                        if (File.Exists(p)) return p;
                    }

                    // Xbox Content images defined in MicrosoftGame.config
                    string cfg = System.IO.Path.Combine(item.WorkingFolder, "MicrosoftGame.config");
                    if (File.Exists(cfg))
                    {
                        string xml = File.ReadAllText(cfg);
                        Match mSplash = Regex.Match(xml, @"SplashScreenImage=""([^""]+)""", RegexOptions.IgnoreCase);
                        if (mSplash.Success)
                        {
                            string sp = System.IO.Path.Combine(item.WorkingFolder, mSplash.Groups[1].Value.Replace('/', '\\'));
                            if (File.Exists(sp)) return sp;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private string BuildCleanCoverQuery(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string q = Regex.Replace(name, @"\([^\)]*\)|\[[^\]]*\]", " ");
            q = Regex.Replace(q, @"™|®|©", "");
            q = Regex.Replace(q, @"[-:_]+", " ");
            q = Regex.Replace(q, @"([a-z])([A-Z])", "$1 $2");
            q = Regex.Replace(q, @"\b(Definitive Edition|Game of the Year Edition|GOTY|Remastered|Deluxe Edition|Gold Edition|Complete Edition|Enhanced Edition|Director'?s Cut|Demo)\b", " ", RegexOptions.IgnoreCase);
            q = Regex.Replace(q, @"\s+", " ").Trim();
            return q;
        }

        private void QueueBackgroundCoverFetch(ShortcutItem item)
        {
            if (item == null || item.Category != "Games") return;
            string safeBase = Regex.Replace(item.BaseName, @"[^\w\-]", "_");
            string missMarker = System.IO.Path.Combine(coversDir, safeBase + ".miss");
            if (File.Exists(missMarker)) return;

            lock (coverQueueLock)
            {
                if (coverFetchInFlight.Contains(safeBase) || coverFetchMissed.Contains(safeBase)) return;
                coverFetchInFlight.Add(safeBase);
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                    string query = BuildCleanCoverQuery(item.CleanName);
                    if (query.Length < 2)
                    {
                        lock (coverQueueLock) { coverFetchMissed.Add(safeBase); }
                        return;
                    }

                    string searchUrl = "https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(query) + "&l=english&cc=US";
                    string json = null;
                    using (WebClient wc = new WebClient())
                    {
                        wc.Encoding = System.Text.Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "PlayHub/1.3");
                        json = wc.DownloadString(searchUrl);
                    }

                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    var dict = ser.Deserialize<Dictionary<string, object>>(json);
                    if (dict != null && dict.ContainsKey("items"))
                    {
                        System.Collections.IList itemsArr = dict["items"] as System.Collections.IList;
                        if (itemsArr != null && itemsArr.Count > 0)
                        {
                            List<string> candidateIds = new List<string>();
                            string normQ = NormalizeGameName(query);
                            // First pass: exact normalized title matches
                            foreach (object obj in itemsArr)
                            {
                                var entry = obj as Dictionary<string, object>;
                                if (entry == null) continue;
                                string sName = entry.ContainsKey("name") ? entry["name"].ToString() : "";
                                string normS = NormalizeGameName(sName);
                                if (normS == normQ && entry.ContainsKey("id"))
                                    candidateIds.Add(entry["id"].ToString());
                            }
                            // Second pass: containment fallback (avoiding 3-char false positives)
                            if (normQ.Length >= 4)
                            {
                                foreach (object obj in itemsArr)
                                {
                                    var entry = obj as Dictionary<string, object>;
                                    if (entry == null || !entry.ContainsKey("id")) continue;
                                    string idStr = entry["id"].ToString();
                                    if (candidateIds.Contains(idStr)) continue;
                                    string sName = entry.ContainsKey("name") ? entry["name"].ToString() : "";
                                    string normS = NormalizeGameName(sName);
                                    bool partialMatch = normQ.Length >= 10
                                        ? (normS.Contains(normQ) || normQ.Contains(normS))
                                        : (normS.StartsWith(normQ) || normQ.StartsWith(normS));
                                    if (!string.IsNullOrEmpty(normS) && partialMatch)
                                        candidateIds.Add(idStr);
                                }
                            }

                            string outPath = System.IO.Path.Combine(coversDir, safeBase + ".jpg");
                            bool downloaded = false;
                            using (WebClient imgClient = new WebClient())
                            {
                                imgClient.Headers.Add("User-Agent", "PlayHub/1.3");
                                foreach (string cid in candidateIds)
                                {
                                    string[] urls = new string[] {
                                        "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + cid + "/library_600x900_2x.jpg",
                                        "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + cid + "/library_600x900.jpg",
                                        "https://cdn.cloudflare.steamstatic.com/steam/apps/" + cid + "/library_600x900.jpg",
                                        "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/" + cid + "/header.jpg"
                                    };
                                    foreach (string u in urls)
                                    {
                                        try
                                        {
                                            imgClient.DownloadFile(u, outPath);
                                            if (File.Exists(outPath) && new FileInfo(outPath).Length > 4096)
                                            {
                                                downloaded = true;
                                                break;
                                            }
                                        }
                                        catch { }
                                    }
                                    if (downloaded) break;
                                }
                            }

                            if (downloaded)
                            {
                                Dispatcher.BeginInvoke((Action)(() =>
                                {
                                    try
                                    {
                                        ImageSource img = LoadPosterFromFile(outPath);
                                        if (img != null)
                                        {
                                            item.PosterImage = img;
                                            item.PosterChecked = true;
                                            if (item.PosterImageControl != null)
                                            {
                                                item.PosterImageControl.Source = img;
                                                item.PosterImageControl.Visibility = Visibility.Visible;
                                            }
                                            if (item.PosterTitleTextBlock != null)
                                                item.PosterTitleTextBlock.Foreground = Brushes.White;
                                            if (item.PosterMetaTextBlock != null)
                                                item.PosterMetaTextBlock.Foreground = MakeBrush(Color.FromRgb(203, 213, 225));
                                        }
                                    }
                                    catch { }
                                }));
                                return;
                            }
                        }
                    }

                    lock (coverQueueLock) { coverFetchMissed.Add(safeBase); }
                    try { File.WriteAllText(missMarker, DateTime.UtcNow.ToString("o")); } catch { }
                }
                catch
                {
                    lock (coverQueueLock) { coverFetchMissed.Add(safeBase); }
                }
                finally
                {
                    lock (coverQueueLock) { coverFetchInFlight.Remove(safeBase); }
                }
            });
        }

        // =========================================================================
        // 4. DRAG & DROP SUPPORT
        // =========================================================================
        private void HandleWindowDrop(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;

            int addedGames = 0;
            int addedFolders = 0;

            foreach (string p in paths)
            {
                try
                {
                    if (Directory.Exists(p))
                    {
                        if (!customFolders.Contains(p))
                        {
                            customFolders.Add(p);
                            addedFolders++;
                        }
                    }
                    else if (File.Exists(p))
                    {
                        string ext = System.IO.Path.GetExtension(p);
                        if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase))
                        {
                            string dst = System.IO.Path.Combine(customShortcutsDir, System.IO.Path.GetFileName(p));
                            File.Copy(p, dst, true);
                            addedGames++;
                        }
                        else if (string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            string baseName = System.IO.Path.GetFileNameWithoutExtension(p);
                            string dstLnk = System.IO.Path.Combine(customShortcutsDir, baseName + ".lnk");
                            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                            dynamic shell = Activator.CreateInstance(shellType);
                            dynamic sc = shell.CreateShortcut(dstLnk);
                            sc.TargetPath = p;
                            sc.WorkingDirectory = System.IO.Path.GetDirectoryName(p);
                            sc.Save();
                            addedGames++;
                        }
                    }
                }
                catch { }
            }

            if (addedFolders > 0) SaveCustomFolders();
            if (addedGames > 0 || addedFolders > 0)
            {
                ScanItems();
                SetupFolderWatchers();
                ApplyThemeAndSettings();
                ShowToast("Added " + addedGames + " game(s) and " + addedFolders + " folder(s)");
            }
        }

        private void HandleCardImageDrop(ShortcutItem item, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;

            string first = paths[0];
            if (!File.Exists(first)) return;
            string ext = System.IO.Path.GetExtension(first).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp" && ext != ".ico" && ext != ".webp")
                return;

            e.Handled = true;
            try
            {
                string safeBase = Regex.Replace(item.BaseName, @"[^\w\-]", "_");
                if (userSettings.ViewMode == "Posters")
                {
                    string customPng = System.IO.Path.Combine(coversDir, safeBase + ".png");
                    if (File.Exists(System.IO.Path.Combine(coversDir, safeBase + ".miss")))
                        File.Delete(System.IO.Path.Combine(coversDir, safeBase + ".miss"));
                    using (SD.Image srcImg = SD.Image.FromFile(first))
                    {
                        srcImg.Save(customPng, SD.Imaging.ImageFormat.Png);
                    }
                    item.PosterImage = LoadPosterFromFile(customPng);
                    item.PosterChecked = true;
                    ShowToast("Updated poster for " + item.CleanName);
                }
                else
                {
                    string customCache = System.IO.Path.Combine(iconCacheDir, safeBase + ".png");
                    using (SD.Image srcImg = SD.Image.FromFile(first))
                    using (SD.Bitmap scaled = new SD.Bitmap(128, 128))
                    using (SD.Graphics g = SD.Graphics.FromImage(scaled))
                    {
                        g.InterpolationMode = SD.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(srcImg, 0, 0, 128, 128);
                        scaled.Save(customCache, SD.Imaging.ImageFormat.Png);
                    }
                    item.IconImage = LoadBitmapFromFile(customCache);
                    ShowToast("Updated icon for " + item.CleanName);
                }
                ApplyFilter();
            }
            catch (Exception ex)
            {
                ShowToast("Could not apply dropped image: " + ex.Message);
            }
        }

        // =========================================================================
        // 5. CUSTOM TAGS / COLLECTIONS
        // =========================================================================
        private string GetTagsFilePath()
        {
            return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(settingsFilePath), "tags.txt");
        }

        private void LoadTags()
        {
            itemTagsMap.Clear();
            string path = GetTagsFilePath();
            if (!File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;
                    string gameKey = line.Substring(0, idx).Trim();
                    string rawTags = line.Substring(idx + 1).Trim();
                    List<string> list = new List<string>();
                    foreach (string t in rawTags.Split('|'))
                    {
                        string clean = t.Trim();
                        if (!string.IsNullOrEmpty(clean) && !list.Contains(clean))
                            list.Add(clean);
                    }
                    if (list.Count > 0) itemTagsMap[gameKey] = list;
                }
            }
            catch { }
        }

        private void SaveTags()
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (var kvp in itemTagsMap)
                {
                    if (kvp.Value != null && kvp.Value.Count > 0)
                        lines.Add(kvp.Key + "=" + string.Join("|", kvp.Value));
                }
                File.WriteAllLines(GetTagsFilePath(), lines);
            }
            catch { }
        }

        private List<string> GetAllDefinedTags()
        {
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in itemTagsMap)
            {
                if (kvp.Value == null) continue;
                foreach (string t in kvp.Value) unique.Add(t);
            }
            List<string> sorted = new List<string>(unique);
            sorted.Sort(StringComparer.OrdinalIgnoreCase);
            return sorted;
        }

        private void OpenTagsDialog(ShortcutItem item)
        {
            ThemePalette tp = GetActiveTheme();
            Color accent = GetActiveAccent();

            Window dlg = new Window
            {
                Title = "Tags - " + item.CleanName,
                Width = 380,
                Height = 320,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize
            };

            Border root = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = MakeBrush(tp.WindowBg),
                BorderBrush = MakeBrush(accent),
                BorderThickness = new Thickness(1.5),
                Padding = new Thickness(18)
            };

            StackPanel stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = "Tags for " + item.CleanName,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = MakeBrush(tp.TextPrimary),
                Margin = new Thickness(0, 0, 0, 10)
            });

            List<string> current = new List<string>();
            if (itemTagsMap.ContainsKey(item.BaseName))
                current.AddRange(itemTagsMap[item.BaseName]);

            WrapPanel pillsWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            Action rebuildPills = null;
            rebuildPills = () =>
            {
                pillsWrap.Children.Clear();
                HashSet<string> pool = new HashSet<string>(GetAllDefinedTags(), StringComparer.OrdinalIgnoreCase);
                foreach (string def in new string[] { "Co-op", "Multiplayer", "RPG", "Story", "Backlog", "Completed" })
                    pool.Add(def);
                foreach (string c in current) pool.Add(c);

                List<string> all = new List<string>(pool);
                all.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string tag in all)
                {
                    string tCopy = tag;
                    bool active = current.Exists(x => string.Equals(x, tCopy, StringComparison.OrdinalIgnoreCase));
                    Button pb = CreatePillOptionButton((active ? "✓ " : "") + tCopy, active, tp, accent);
                    pb.Click += (s, e) =>
                    {
                        int idx = current.FindIndex(x => string.Equals(x, tCopy, StringComparison.OrdinalIgnoreCase));
                        if (idx >= 0) current.RemoveAt(idx);
                        else current.Add(tCopy);
                        rebuildPills();
                    };
                    pillsWrap.Children.Add(pb);
                }
            };
            rebuildPills();
            stack.Children.Add(pillsWrap);

            Grid addRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox newTagBox = new TextBox
            {
                Background = MakeBrush(tp.InputBg),
                Foreground = MakeBrush(tp.TextPrimary),
                CaretBrush = MakeBrush(tp.TextPrimary),
                BorderBrush = MakeBrush(tp.InputBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 12
            };
            Button addTagBtn = CreatePillOptionButton("+ Add Tag", false, tp, accent);
            addTagBtn.Margin = new Thickness(8, 0, 0, 0);
            Action addNewTag = () =>
            {
                string val = (newTagBox.Text ?? "").Trim().Replace("|", "").Replace("=", "");
                if (!string.IsNullOrEmpty(val) && !current.Exists(x => string.Equals(x, val, StringComparison.OrdinalIgnoreCase)))
                {
                    current.Add(val);
                    newTagBox.Text = "";
                    rebuildPills();
                }
            };
            addTagBtn.Click += (s, e) => addNewTag();
            newTagBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) addNewTag(); };
            Grid.SetColumn(newTagBox, 0);
            Grid.SetColumn(addTagBtn, 1);
            addRow.Children.Add(newTagBox);
            addRow.Children.Add(addTagBtn);
            stack.Children.Add(addRow);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = CreateModalBtn("Cancel");
            cancelBtn.Background = MakeBrush(tp.CardBg);
            cancelBtn.Foreground = MakeBrush(tp.TextSecondary);
            cancelBtn.BorderBrush = MakeBrush(tp.CardBorder);
            cancelBtn.Click += (s, e) => dlg.Close();

            Button saveBtn = CreateModalBtn("Save Tags");
            saveBtn.Background = MakeBrush(accent);
            saveBtn.Foreground = Brushes.White;
            saveBtn.BorderBrush = MakeBrush(accent);
            saveBtn.Click += (s, e) =>
            {
                if (current.Count > 0) itemTagsMap[item.BaseName] = current;
                else itemTagsMap.Remove(item.BaseName);
                item.Tags = new List<string>(current);
                SaveTags();
                if (!string.IsNullOrEmpty(activeTagFilter) && !GetAllDefinedTags().Contains(activeTagFilter))
                    activeTagFilter = "";
                RefreshTagBar();
                ApplyFilter();
                dlg.Close();
            };
            btns.Children.Add(cancelBtn);
            btns.Children.Add(saveBtn);
            stack.Children.Add(btns);

            root.Child = stack;
            dlg.Content = root;
            dlg.ShowDialog();
        }

        // =========================================================================
        // 6. GITHUB AUTO-UPDATE CHECKER
        // =========================================================================
        private void CheckForUpdatesAsync(bool manual)
        {
            if (!manual)
            {
                long nowTicks = DateTime.UtcNow.Ticks;
                if (userSettings.LastUpdateCheckTicks > 0 &&
                    (nowTicks - userSettings.LastUpdateCheckTicks) < TimeSpan.FromHours(24).Ticks)
                    return;
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                    string apiUrl = "https://api.github.com/repos/SterbenDG/PlayHub/releases/latest";
                    string json;
                    using (WebClient wc = new WebClient())
                    {
                        wc.Encoding = System.Text.Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "PlayHub-Updater/1.3");
                        json = wc.DownloadString(apiUrl);
                    }

                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    var rel = ser.Deserialize<Dictionary<string, object>>(json);
                    if (rel == null || !rel.ContainsKey("tag_name")) return;

                    string tag = rel["tag_name"].ToString().Trim();
                    string htmlUrl = rel.ContainsKey("html_url") ? rel["html_url"].ToString() : "https://github.com/SterbenDG/PlayHub/releases";
                    string setupUrl = "";
                    if (rel.ContainsKey("assets"))
                    {
                        System.Collections.IList assets = rel["assets"] as System.Collections.IList;
                        if (assets != null)
                        {
                            foreach (object aObj in assets)
                            {
                                var asset = aObj as Dictionary<string, object>;
                                if (asset == null) continue;
                                string aName = asset.ContainsKey("name") ? asset["name"].ToString() : "";
                                if (string.Equals(aName, "PlayHub_Setup.exe", StringComparison.OrdinalIgnoreCase) &&
                                    asset.ContainsKey("browser_download_url"))
                                {
                                    setupUrl = asset["browser_download_url"].ToString();
                                    break;
                                }
                            }
                        }
                    }

                    Version currentVer = Assembly.GetExecutingAssembly().GetName().Version;
                    string cleanTag = tag.TrimStart('v', 'V');
                    Version remoteVer;
                    if (!Version.TryParse(cleanTag, out remoteVer)) return;

                    userSettings.LastUpdateCheckTicks = DateTime.UtcNow.Ticks;
                    Dispatcher.BeginInvoke((Action)(() =>
                    {
                        SaveSettings();
                        if (remoteVer > currentVer)
                        {
                            availableUpdateVersion = tag;
                            availableUpdateInstallerUrl = setupUrl;
                            availableUpdatePageUrl = htmlUrl;
                            if (updatePillBtn != null)
                            {
                                updatePillBtn.Content = "Update " + tag;
                                updatePillBtn.Visibility = Visibility.Visible;
                            }
                            ShowToast("New version available: PlayHub " + tag + "!");
                        }
                        else if (manual)
                        {
                            ShowToast("PlayHub is up to date (v" + currentVer.ToString(3) + ")");
                        }
                    }));
                }
                catch
                {
                    if (manual)
                    {
                        Dispatcher.BeginInvoke((Action)(() => ShowToast("Could not reach GitHub updates right now")));
                    }
                }
            });
        }

        private void DownloadAndRunUpdate()
        {
            if (!string.IsNullOrEmpty(availableUpdateInstallerUrl))
            {
                ShowToast("Downloading PlayHub " + availableUpdateVersion + "...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                        string tempSetup = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PlayHub_Setup_" + availableUpdateVersion + ".exe");
                        using (WebClient wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "PlayHub-Updater/1.3");
                            wc.DownloadFile(availableUpdateInstallerUrl, tempSetup);
                        }
                        Dispatcher.BeginInvoke((Action)(() =>
                        {
                            Process.Start(new ProcessStartInfo { FileName = tempSetup, UseShellExecute = true });
                            Close();
                        }));
                    }
                    catch
                    {
                        Dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (!string.IsNullOrEmpty(availableUpdatePageUrl))
                                Process.Start(new ProcessStartInfo { FileName = availableUpdatePageUrl, UseShellExecute = true });
                        }));
                    }
                });
            }
            else if (!string.IsNullOrEmpty(availableUpdatePageUrl))
            {
                Process.Start(new ProcessStartInfo { FileName = availableUpdatePageUrl, UseShellExecute = true });
            }
        }

        // =========================================================================
        // 7. PROFILE BACKUP EXPORT & IMPORT (.ZIP)
        // =========================================================================
        private void ExportProfileBackup()
        {
            try
            {
                SaveFileDialog sfd = new SaveFileDialog
                {
                    Title = "Export PlayHub Profile Backup",
                    Filter = "PlayHub Backup (*.zip)|*.zip",
                    FileName = "PlayHub_Backup_" + DateTime.Now.ToString("yyyyMMdd") + ".zip"
                };
                if (sfd.ShowDialog() != true) return;

                string hubDir = System.IO.Path.GetDirectoryName(settingsFilePath);
                string stageDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PlayHubExport_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stageDir);
                try
                {
                    string[] filesToCopy = new string[] {
                        "settings.txt", "favorites.txt", "hidden.txt", "stats.txt",
                        "aliases.txt", "folders.txt", "tags.txt"
                    };
                    foreach (string fn in filesToCopy)
                    {
                        string src = System.IO.Path.Combine(hubDir, fn);
                        if (File.Exists(src)) File.Copy(src, System.IO.Path.Combine(stageDir, fn), true);
                    }

                    string[] dirsToCopy = new string[] { "CustomShortcuts", "iconcache" };
                    foreach (string dn in dirsToCopy)
                    {
                        string srcD = System.IO.Path.Combine(hubDir, dn);
                        if (Directory.Exists(srcD)) CopyDirectoryRecursive(srcD, System.IO.Path.Combine(stageDir, dn));
                    }

                    if (File.Exists(sfd.FileName)) File.Delete(sfd.FileName);
                    ZipFile.CreateFromDirectory(stageDir, sfd.FileName);
                    ShowToast("Profile backup saved!");
                }
                finally
                {
                    try { Directory.Delete(stageDir, true); } catch { }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Export failed: " + ex.Message, "PlayHub Backup");
            }
        }

        private void ImportProfileBackup()
        {
            try
            {
                OpenFileDialog ofd = new OpenFileDialog
                {
                    Title = "Import PlayHub Profile Backup",
                    Filter = "PlayHub Backup (*.zip)|*.zip"
                };
                if (ofd.ShowDialog() != true) return;

                string hubDir = System.IO.Path.GetDirectoryName(settingsFilePath);
                string hubDirFull = System.IO.Path.GetFullPath(hubDir);

                using (ZipArchive archive = ZipFile.OpenRead(ofd.FileName))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string destPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(hubDirFull, entry.FullName));
                        // Guard against zip-slip path traversal
                        if (!destPath.StartsWith(hubDirFull + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            continue;
                        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destPath));
                        entry.ExtractToFile(destPath, true);
                    }
                }

                LoadSettings();
                LoadFavorites();
                LoadHidden();
                LoadStats();
                LoadAliases();
                LoadCustomFolders();
                LoadTags();
                ScanItems();
                SetupFolderWatchers();
                RefreshTagBar();
                ApplyThemeAndSettings();
                ShowToast("Profile backup restored!");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Import failed: " + ex.Message, "PlayHub Backup");
            }
        }

        private void CopyDirectoryRecursive(string srcDir, string dstDir)
        {
            Directory.CreateDirectory(dstDir);
            foreach (string f in Directory.GetFiles(srcDir))
            {
                File.Copy(f, System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(f)), true);
            }
            foreach (string d in Directory.GetDirectories(srcDir))
            {
                CopyDirectoryRecursive(d, System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(d)));
            }
        }
    }
}
