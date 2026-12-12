using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PlayHub
{
    public partial class MainWindow
    {
        private void ScanAdditionalStores(HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            ScanGogGames(seenFolders, seenNames);
            ScanXboxGames(seenFolders, seenNames);
            ScanUbisoftGames(seenFolders, seenNames);
            ScanEaGames(seenFolders, seenNames);
            ScanRiotGames(seenFolders, seenNames);
        }

        private bool IsAlreadyRegistered(string folder, string displayName, HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            if (!string.IsNullOrEmpty(folder))
            {
                string clean = folder.TrimEnd('\\', '/');
                if (seenFolders.Contains(clean)) return true;
            }
            string norm = NormalizeGameName(displayName);
            if (!string.IsNullOrEmpty(norm) && seenNames.Contains(norm)) return true;
            return false;
        }

        private void AddDiscoveredStoreGame(
            string displayName,
            string launchPath,
            string launchArgs,
            string targetExe,
            string workingFolder,
            string iconPath,
            string sourceTag,
            HashSet<string> seenFolders,
            HashSet<string> seenNames)
        {
            if (string.IsNullOrEmpty(displayName) || string.IsNullOrEmpty(workingFolder)) return;
            if (IsAlreadyRegistered(workingFolder, displayName, seenFolders, seenNames)) return;

            ShortcutItem item = new ShortcutItem
            {
                Name = displayName,
                BaseName = displayName,
                CleanName = displayName,
                Path = string.IsNullOrEmpty(launchPath) ? targetExe : launchPath,
                LaunchArgs = launchArgs,
                TargetPath = !string.IsNullOrEmpty(targetExe) ? targetExe : workingFolder,
                WorkingFolder = workingFolder,
                SourceTag = sourceTag,
                Category = "Games"
            };

            ApplyItemMetadata(item);
            item.IconImage = ResolveIcon(iconPath, targetExe, workingFolder, displayName, "Games");
            allItems.Add(item);
            RegisterSeenItem(item, new HashSet<string>(), new HashSet<string>(), seenFolders, seenNames);
        }

        private void ScanGogGames(HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            string[] regPaths = new string[] {
                @"SOFTWARE\WOW6432Node\GOG.com\Games",
                @"SOFTWARE\GOG.com\Games"
            };

            foreach (string regPath in regPaths)
            {
                try
                {
                    using (RegistryKey gamesKey = Registry.LocalMachine.OpenSubKey(regPath))
                    {
                        if (gamesKey == null) continue;
                        foreach (string subName in gamesKey.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey gk = gamesKey.OpenSubKey(subName))
                                {
                                    if (gk == null) continue;
                                    object dependsObj = gk.GetValue("dependsOn");
                                    string gameName = (gk.GetValue("gameName") ?? "").ToString().Trim();
                                    string path = (gk.GetValue("path") ?? "").ToString().Trim();
                                    string exe = (gk.GetValue("exe") ?? "").ToString().Trim();

                                    if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) continue;
                                    // Skip DLC-only registry entries unless they point to their own valid exe
                                    if (dependsObj != null && !string.IsNullOrEmpty(dependsObj.ToString()) && (string.IsNullOrEmpty(exe) || !File.Exists(exe)))
                                        continue;

                                    if (string.IsNullOrEmpty(gameName)) gameName = System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
                                    if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                                        exe = FindMainGameExe(path, gameName);
                                    if (string.IsNullOrEmpty(exe)) continue;

                                    AddDiscoveredStoreGame(gameName, exe, null, exe, path, null, "GOG", seenFolders, seenNames);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
        }

        private void ScanXboxGames(HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    string xboxRoot = System.IO.Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                    if (!Directory.Exists(xboxRoot)) continue;

                    foreach (string gameDir in Directory.GetDirectories(xboxRoot))
                    {
                        try
                        {
                            string folderTitle = System.IO.Path.GetFileName(gameDir);
                            string contentDir = System.IO.Path.Combine(gameDir, "Content");
                            string activeDir = Directory.Exists(contentDir) ? contentDir : gameDir;

                            string displayName = folderTitle;
                            string iconCandidate = null;
                            string cfgPath = System.IO.Path.Combine(activeDir, "MicrosoftGame.config");
                            if (File.Exists(cfgPath))
                            {
                                try
                                {
                                    string xml = File.ReadAllText(cfgPath);
                                    Match mTitle = Regex.Match(xml, @"DefaultDisplayName=""([^""]+)""", RegexOptions.IgnoreCase);
                                    if (mTitle.Success && !mTitle.Groups[1].Value.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                                        displayName = mTitle.Groups[1].Value.Trim();

                                    Match mLogo = Regex.Match(xml, @"StoreLogo=""([^""]+)""", RegexOptions.IgnoreCase);
                                    if (!mLogo.Success) mLogo = Regex.Match(xml, @"Square150x150Logo=""([^""]+)""", RegexOptions.IgnoreCase);
                                    if (mLogo.Success)
                                    {
                                        string lp = System.IO.Path.Combine(activeDir, mLogo.Groups[1].Value.Replace('/', '\\'));
                                        if (File.Exists(lp)) iconCandidate = lp;
                                    }
                                }
                                catch { }
                            }

                            string launchHelper = System.IO.Path.Combine(activeDir, "gamelaunchhelper.exe");
                            string mainExe = FindMainGameExe(activeDir, displayName);
                            string targetExe = File.Exists(launchHelper) ? launchHelper : mainExe;
                            if (string.IsNullOrEmpty(targetExe)) continue;

                            AddDiscoveredStoreGame(displayName, targetExe, null, !string.IsNullOrEmpty(mainExe) ? mainExe : targetExe, activeDir, iconCandidate, "Xbox", seenFolders, seenNames);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private void ScanUbisoftGames(HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            string[] regPaths = new string[] {
                @"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs",
                @"SOFTWARE\Ubisoft\Launcher\Installs"
            };

            foreach (string regPath in regPaths)
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(regPath))
                    {
                        if (key == null) continue;
                        foreach (string installId in key.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey gk = key.OpenSubKey(installId))
                                {
                                    if (gk == null) continue;
                                    string installDir = (gk.GetValue("InstallDir") ?? "").ToString().Replace('/', '\\').TrimEnd('\\');
                                    if (string.IsNullOrEmpty(installDir) || !Directory.Exists(installDir)) continue;

                                    string folderName = System.IO.Path.GetFileName(installDir);
                                    string mainExe = FindMainGameExe(installDir, folderName);
                                    string displayName = folderName;
                                    if (!string.IsNullOrEmpty(mainExe) && File.Exists(mainExe))
                                    {
                                        try
                                        {
                                            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(mainExe);
                                            if (!string.IsNullOrEmpty(fvi.ProductName) && fvi.ProductName.Length > 2 && fvi.ProductName.Length < 60 &&
                                                fvi.ProductName.IndexOf("Ubisoft", StringComparison.OrdinalIgnoreCase) < 0)
                                                displayName = fvi.ProductName.Trim();
                                        }
                                        catch { }
                                    }

                                    AddDiscoveredStoreGame(displayName, "uplay://launch/" + installId + "/0", null, mainExe, installDir, null, "Ubisoft", seenFolders, seenNames);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
        }

        private void ScanEaGames(HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            string[] regPaths = new string[] {
                @"SOFTWARE\WOW6432Node\Origin Games",
                @"SOFTWARE\Origin Games",
                @"SOFTWARE\WOW6432Node\EA Games",
                @"SOFTWARE\EA Games"
            };

            foreach (string regPath in regPaths)
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(regPath))
                    {
                        if (key == null) continue;
                        foreach (string sub in key.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey gk = key.OpenSubKey(sub))
                                {
                                    if (gk == null) continue;
                                    string installDir = (gk.GetValue("Install Dir") ?? gk.GetValue("InstallDir") ?? "").ToString().Replace('/', '\\').TrimEnd('\\');
                                    string displayName = (gk.GetValue("DisplayName") ?? sub).ToString().Trim();
                                    if (string.IsNullOrEmpty(installDir) || !Directory.Exists(installDir)) continue;

                                    string mainExe = FindMainGameExe(installDir, displayName);
                                    if (string.IsNullOrEmpty(mainExe)) continue;

                                    AddDiscoveredStoreGame(displayName, mainExe, null, mainExe, installDir, null, "EA", seenFolders, seenNames);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
        }

        private void ScanRiotGames(HashSet<string> seenFolders, HashSet<string> seenNames)
        {
            try
            {
                string riotClientExe = null;
                string installsJson = @"C:\ProgramData\Riot Games\RiotClientInstalls.json";
                if (File.Exists(installsJson))
                {
                    try
                    {
                        string text = File.ReadAllText(installsJson);
                        Match mRc = Regex.Match(text, @"""rc_default""\s*:\s*""([^""]+)""");
                        if (!mRc.Success) mRc = Regex.Match(text, @"""rc_live""\s*:\s*""([^""]+)""");
                        if (mRc.Success)
                        {
                            string p = mRc.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\');
                            if (File.Exists(p)) riotClientExe = p;
                        }
                    }
                    catch { }
                }

                string metaRoot = @"C:\ProgramData\Riot Games\Metadata";
                if (!Directory.Exists(metaRoot)) return;

                foreach (string prodDir in Directory.GetDirectories(metaRoot))
                {
                    string prodFolder = System.IO.Path.GetFileName(prodDir);
                    if (prodFolder.IndexOf("Riot Client", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    try
                    {
                        string[] yamlFiles = Directory.GetFiles(prodDir, "*.product_settings.yaml");
                        foreach (string yf in yamlFiles)
                        {
                            string content = File.ReadAllText(yf);
                            Match mPath = Regex.Match(content, @"product_install_full_path:\s*""?([^\r\n""]+)""?");
                            if (!mPath.Success) continue;

                            string installPath = mPath.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\').Trim().TrimEnd('\\');
                            if (string.IsNullOrEmpty(installPath) || !Directory.Exists(installPath)) continue;

                            string prodKey = System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(yf));
                            string displayName = prodFolder.Replace(".live", "").Replace('_', ' ').Trim();
                            if (string.Equals(prodKey, "valorant", StringComparison.OrdinalIgnoreCase)) displayName = "VALORANT";
                            else if (string.Equals(prodKey, "league_of_legends", StringComparison.OrdinalIgnoreCase)) displayName = "League of Legends";
                            else if (string.Equals(prodKey, "bacon", StringComparison.OrdinalIgnoreCase)) displayName = "Legends of Runeterra";

                            string mainExe = FindMainGameExe(installPath, displayName);
                            string launchPath = !string.IsNullOrEmpty(riotClientExe) ? riotClientExe : mainExe;
                            string launchArgs = !string.IsNullOrEmpty(riotClientExe) ? ("--launch-product=" + prodKey + " --launch-patchline=live") : null;
                            if (string.IsNullOrEmpty(launchPath)) continue;

                            AddDiscoveredStoreGame(displayName, launchPath, launchArgs, mainExe, installPath, null, "Riot", seenFolders, seenNames);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        private List<string> GetAdditionalStoreRoots()
        {
            List<string> roots = new List<string>();
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    string xb = System.IO.Path.Combine(drive.RootDirectory.FullName, "XboxGames");
                    if (Directory.Exists(xb)) roots.Add(xb);
                }
            }
            catch { }
            return roots;
        }

        private bool HasBlockedPublicDesktopShortcuts()
        {
            try
            {
                string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string publicDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                if (string.IsNullOrEmpty(publicDesktop) || !Directory.Exists(publicDesktop)) return false;
                if (string.Equals(publicDesktop.TrimEnd('\\'), userDesktop.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return false;

                List<string> files = new List<string>();
                files.AddRange(Directory.GetFiles(publicDesktop, "*.lnk", SearchOption.TopDirectoryOnly));
                files.AddRange(Directory.GetFiles(publicDesktop, "*.url", SearchOption.TopDirectoryOnly));
                if (files.Count == 0) return false;

                List<string> epicRoots = GetEpicInstallRoots();
                foreach (string f in files)
                {
                    string cleanName = CleanShortcutDisplayName(System.IO.Path.GetFileNameWithoutExtension(f));
                    string resolvedTarget, workingFolder, steamAppId, epicAppName, rawTarget, rawUrlOrArgs;
                    ExtractShortcutDetails(f, cleanName, out resolvedTarget, out workingFolder, out steamAppId, out epicAppName, out rawTarget, out rawUrlOrArgs);
                    string bucket = ClassifyDesktopShortcut(cleanName, resolvedTarget, workingFolder, steamAppId, epicAppName, rawTarget, rawUrlOrArgs, epicRoots);
                    if (bucket != null) return true;
                }
            }
            catch { }
            return false;
        }

        private void RunPublicDesktopAdminOrganize()
        {
            try
            {
                string selfExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string userDesktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = selfExe,
                    Arguments = "--organize-desktop --desktop-dir \"" + userDesktop + "\"",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process p = Process.Start(psi);
                if (p != null)
                {
                    p.WaitForExit(15000);
                }
                OrganizeDesktopAndNotify(true);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                ShowToast("Admin permission cancelled");
            }
            catch (Exception ex)
            {
                ShowToast("Could not organize Public Desktop: " + ex.Message);
            }
        }
    }
}
