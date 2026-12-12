using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("PlayHub Setup")]
[assembly: AssemblyDescription("Installer for PlayHub Game Launcher")]
[assembly: AssemblyProduct("PlayHub Setup")]
[assembly: AssemblyCompany("Sterben")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Sterben")]
[assembly: AssemblyVersion("1.3.1.0")]
[assembly: AssemblyFileVersion("1.3.1.0")]

namespace PlayHubInstaller
{
    public class App : Application
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                bool isUninstall = false;
                string exeName = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
                if (exeName.IndexOf("Uninstall", StringComparison.OrdinalIgnoreCase) >= 0)
                    isUninstall = true;

                if (args != null)
                {
                    foreach (string a in args)
                    {
                        if (string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(a, "/uninstall", StringComparison.OrdinalIgnoreCase))
                        {
                            isUninstall = true;
                        }
                    }
                }

                App app = new App();
                InstallerWindow win = new InstallerWindow(isUninstall);
                app.Run(win);
            }
            catch (Exception ex)
            {
                MessageBox.Show("PlayHub Setup Error:\n" + ex.Message, "PlayHub Setup");
            }
        }
    }

    public class InstallerWindow : Window
    {
        private bool uninstallMode;
        private TextBox pathBox;
        private CheckBox chkDesktop;
        private CheckBox chkOrganizeDesktop;
        private CheckBox chkStartMenu;
        private CheckBox chkStartup;
        private CheckBox chkLaunch;
        private CheckBox chkRemoveData;
        private ProgressBar progressBar;
        private TextBlock statusText;
        private Button actionBtn;
        private Button cancelBtn;

        public InstallerWindow(bool isUninstall)
        {
            uninstallMode = isUninstall;
            Title = isUninstall ? "Uninstall PlayHub" : "PlayHub Setup";
            Width = 520;
            Height = isUninstall ? 320 : 478;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;

            BuildUI();
        }

        private Color Hex(string h)
        {
            return (Color)ColorConverter.ConvertFromString(h);
        }

        private SolidColorBrush Br(string h)
        {
            SolidColorBrush b = new SolidColorBrush(Hex(h));
            b.Freeze();
            return b;
        }

        private ImageSource LoadEmbeddedIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("games.ico"))
                {
                    if (s != null)
                    {
                        IconBitmapDecoder dec = new IconBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                        BitmapFrame best = null;
                        foreach (BitmapFrame f in dec.Frames)
                        {
                            if (best == null || f.PixelWidth > best.PixelWidth) best = f;
                        }
                        if (best != null)
                        {
                            BitmapFrame frozen = BitmapFrame.Create(best);
                            frozen.Freeze();
                            return frozen;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private Button CreateStyledButton(string text, bool primary)
        {
            Button b = new Button
            {
                Content = text,
                FontSize = 12.5,
                FontWeight = primary ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = primary ? Brushes.White : Br("#CBD5E1"),
                Background = primary ? Br("#A855F7") : Br("#1E2033"),
                BorderBrush = primary ? Br("#A855F7") : Br("#323552"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(18, 8, 18, 8),
                Cursor = Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Br(primary ? "#9333EA" : "#292C45"), "bd"));
            tpl.Triggers.Add(hover);

            b.Template = tpl;
            return b;
        }

        private CheckBox CreateDarkCheckBox(string text, bool isChecked)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = Br("#E2E8F0"),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };
        }

        private void BuildUI()
        {
            Border root = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = Br("#0F1019"),
                BorderBrush = Br("#2E314D"),
                BorderThickness = new Thickness(1.5)
            };

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });

            // Header
            Border header = new Border
            {
                Background = Br("#090A12"),
                CornerRadius = new CornerRadius(16, 16, 0, 0),
                Padding = new Thickness(18, 0, 12, 0)
            };
            header.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };

            Grid hGrid = new Grid();
            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            ImageSource ico = LoadEmbeddedIcon();
            if (ico != null)
            {
                Image img = new Image { Width = 26, Height = 26, Source = ico, Margin = new Thickness(0, 0, 10, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                brand.Children.Add(img);
            }
            brand.Children.Add(new TextBlock
            {
                Text = uninstallMode ? "Uninstall PlayHub" : "PlayHub Setup",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = Br("#F8FAFC"),
                VerticalAlignment = VerticalAlignment.Center
            });
            brand.Children.Add(new TextBlock
            {
                Text = "  v1.3.1",
                FontSize = 12,
                Foreground = Br("#A855F7"),
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });

            Button xBtn = new Button
            {
                Content = "X",
                Width = 32,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Brushes.Transparent,
                Foreground = Br("#64748B"),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
            xBtn.Click += (s, e) => Close();
            hGrid.Children.Add(brand);
            hGrid.Children.Add(xBtn);
            header.Child = hGrid;
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // Body
            StackPanel body = new StackPanel { Margin = new Thickness(24, 18, 24, 10) };

            if (uninstallMode)
            {
                body.Children.Add(new TextBlock
                {
                    Text = "This will remove PlayHub from your computer, including its Start Menu and Desktop shortcuts.",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Br("#CBD5E1"),
                    FontSize = 12.5,
                    Margin = new Thickness(0, 0, 0, 16)
                });
                chkRemoveData = CreateDarkCheckBox("Also remove saved favorites, themes, and icon cache", false);
                body.Children.Add(chkRemoveData);
            }
            else
            {
                body.Children.Add(new TextBlock
                {
                    Text = "Fast, native Windows game launcher for Steam, Epic, GOG, and local games.",
                    Foreground = Br("#94A3B8"),
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 4)
                });
                body.Children.Add(new TextBlock
                {
                    Text = "MIT License  •  Copyright © 2026 Sterben",
                    Foreground = Br("#64748B"),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 0, 16)
                });

                body.Children.Add(new TextBlock
                {
                    Text = "INSTALL LOCATION",
                    Foreground = Br("#64748B"),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 6)
                });

                Grid pathRow = new Grid { Margin = new Thickness(0, 0, 0, 16) };
                pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                string defaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\PlayHub");
                pathBox = new TextBox
                {
                    Text = defaultDir,
                    Background = Br("#161826"),
                    Foreground = Br("#F1F5F9"),
                    BorderBrush = Br("#2E314D"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8, 6, 8, 6),
                    FontSize = 12,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                Button browseBtn = CreateStyledButton("Browse...", false);
                browseBtn.Padding = new Thickness(12, 6, 12, 6);
                browseBtn.Margin = new Thickness(8, 0, 0, 0);
                browseBtn.Click += (s, e) =>
                {
                    using (System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        fbd.SelectedPath = pathBox.Text;
                        if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        {
                            string sel = fbd.SelectedPath;
                            if (!sel.EndsWith("PlayHub", StringComparison.OrdinalIgnoreCase))
                                sel = Path.Combine(sel, "PlayHub");
                            pathBox.Text = sel;
                        }
                    }
                };
                Grid.SetColumn(pathBox, 0);
                Grid.SetColumn(browseBtn, 1);
                pathRow.Children.Add(pathBox);
                pathRow.Children.Add(browseBtn);
                body.Children.Add(pathRow);

                chkDesktop = CreateDarkCheckBox("Create Desktop shortcut", true);
                chkOrganizeDesktop = CreateDarkCheckBox("Auto-organize Desktop games & launchers into Desktop folders", true);
                chkStartMenu = CreateDarkCheckBox("Create Start Menu shortcuts", true);
                chkStartup = CreateDarkCheckBox("Start PlayHub when Windows starts", false);
                chkLaunch = CreateDarkCheckBox("Launch PlayHub after installation", true);

                body.Children.Add(chkDesktop);
                body.Children.Add(chkOrganizeDesktop);
                body.Children.Add(chkStartMenu);
                body.Children.Add(chkStartup);
                body.Children.Add(chkLaunch);
            }

            progressBar = new ProgressBar
            {
                Height = 6,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Background = Br("#1A1C2C"),
                Foreground = Br("#A855F7"),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 12, 0, 6)
            };
            statusText = new TextBlock
            {
                Text = uninstallMode ? "Ready to uninstall PlayHub." : "Ready to install PlayHub.",
                Foreground = Br("#94A3B8"),
                FontSize = 11
            };
            body.Children.Add(progressBar);
            body.Children.Add(statusText);

            Grid.SetRow(body, 1);
            grid.Children.Add(body);

            // Footer Buttons
            Border footer = new Border
            {
                Background = Br("#0C0D15"),
                CornerRadius = new CornerRadius(0, 0, 16, 16),
                Padding = new Thickness(24, 0, 24, 0)
            };
            StackPanel btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            cancelBtn = CreateStyledButton("Cancel", false);
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            cancelBtn.Click += (s, e) => Close();

            actionBtn = CreateStyledButton(uninstallMode ? "Uninstall" : "Install", true);
            actionBtn.Click += (s, e) =>
            {
                if (uninstallMode) RunUninstall();
                else RunInstall();
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(actionBtn);
            footer.Child = btnRow;
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);

            root.Child = grid;
            Content = root;
        }

        private void KillRunningPlayHub()
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName("PlayHub"))
                {
                    try
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private void ExtractResourceToFile(string resourceName, string targetPath)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (s == null) throw new Exception("Missing embedded resource: " + resourceName);
                using (FileStream fs = File.Create(targetPath))
                {
                    s.CopyTo(fs);
                }
            }
        }

        private void CreateShortcut(string shortcutPath, string targetPath, string args, string workDir, string iconPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic sc = shell.CreateShortcut(shortcutPath);
            sc.TargetPath = targetPath;
            if (!string.IsNullOrEmpty(args)) sc.Arguments = args;
            if (!string.IsNullOrEmpty(workDir)) sc.WorkingDirectory = workDir;
            if (!string.IsNullOrEmpty(iconPath)) sc.IconLocation = iconPath + ",0";
            sc.Save();
        }

        private void RunInstall()
        {
            string installDir = pathBox.Text.Trim();
            if (string.IsNullOrEmpty(installDir)) return;

            actionBtn.IsEnabled = false;
            cancelBtn.IsEnabled = false;

            try
            {
                statusText.Text = "Closing running PlayHub instances...";
                progressBar.Value = 15;
                KillRunningPlayHub();

                statusText.Text = "Extracting PlayHub files...";
                progressBar.Value = 40;
                Directory.CreateDirectory(installDir);

                string exePath = Path.Combine(installDir, "PlayHub.exe");
                string icoPath = Path.Combine(installDir, "PlayHub.ico");
                string uninstPath = Path.Combine(installDir, "Uninstall.exe");

                ExtractResourceToFile("PlayHub.exe", exePath);
                ExtractResourceToFile("games.ico", icoPath);

                string selfPath = Assembly.GetExecutingAssembly().Location;
                if (!string.Equals(selfPath, uninstPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(selfPath, uninstPath, true);
                }

                statusText.Text = "Creating shortcuts...";
                progressBar.Value = 70;

                if (chkDesktop.IsChecked == true)
                {
                    string deskLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "PlayHub.lnk");
                    CreateShortcut(deskLnk, exePath, "", installDir, icoPath);
                }

                if (chkStartMenu.IsChecked == true)
                {
                    string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), @"Programs\PlayHub");
                    Directory.CreateDirectory(smDir);
                    CreateShortcut(Path.Combine(smDir, "PlayHub.lnk"), exePath, "", installDir, icoPath);
                    CreateShortcut(Path.Combine(smDir, "Uninstall PlayHub.lnk"), uninstPath, "--uninstall", installDir, icoPath);
                }

                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (runKey != null)
                    {
                        if (chkStartup.IsChecked == true) runKey.SetValue("PlayHub", "\"" + exePath + "\"");
                        else runKey.DeleteValue("PlayHub", false);
                    }
                }

                statusText.Text = "Registering uninstaller in Windows Apps...";
                progressBar.Value = 90;

                using (RegistryKey uninstKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PlayHub"))
                {
                    if (uninstKey != null)
                    {
                        long kb = new FileInfo(exePath).Length / 1024 + 100;
                        uninstKey.SetValue("DisplayName", "PlayHub");
                        uninstKey.SetValue("DisplayVersion", "1.3.1");
                        uninstKey.SetValue("Publisher", "Sterben");
                        uninstKey.SetValue("InstallLocation", installDir);
                        uninstKey.SetValue("DisplayIcon", icoPath);
                        uninstKey.SetValue("UninstallString", "\"" + uninstPath + "\" --uninstall");
                        uninstKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        uninstKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        uninstKey.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
                    }
                }

                bool autoOrg = (chkOrganizeDesktop != null && chkOrganizeDesktop.IsChecked == true);
                SaveDesktopOrganizeSetting(autoOrg);

                if (autoOrg)
                {
                    statusText.Text = "Organizing Desktop games and launchers...";
                    progressBar.Value = 95;
                    try
                    {
                        Process orgProc = Process.Start(new ProcessStartInfo
                        {
                            FileName = exePath,
                            Arguments = "--organize-desktop",
                            WorkingDirectory = installDir,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                        if (orgProc != null) orgProc.WaitForExit(8000);
                    }
                    catch { }
                }

                progressBar.Value = 100;
                statusText.Text = "PlayHub installed successfully!";

                if (chkLaunch.IsChecked == true)
                {
                    Process.Start(new ProcessStartInfo { FileName = exePath, WorkingDirectory = installDir, UseShellExecute = true });
                    Close();
                }
                else
                {
                    cancelBtn.IsEnabled = true;
                    cancelBtn.Content = "Close";
                }
            }
            catch (Exception ex)
            {
                actionBtn.IsEnabled = true;
                cancelBtn.IsEnabled = true;
                statusText.Text = "Installation failed: " + ex.Message;
                MessageBox.Show("Installation error:\n" + ex.Message, "PlayHub Setup");
            }
        }

        private void SaveDesktopOrganizeSetting(bool enabled)
        {
            try
            {
                string hubDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlayHub");
                Directory.CreateDirectory(hubDataDir);
                string settingsPath = Path.Combine(hubDataDir, "settings.txt");
                System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
                bool updated = false;
                if (File.Exists(settingsPath))
                {
                    foreach (string l in File.ReadAllLines(settingsPath))
                    {
                        if (l.StartsWith("autoOrganizeDesktop=", StringComparison.OrdinalIgnoreCase))
                        {
                            lines.Add("autoOrganizeDesktop=" + (enabled ? "true" : "false"));
                            updated = true;
                        }
                        else
                        {
                            lines.Add(l);
                        }
                    }
                }
                if (!updated)
                {
                    lines.Add("autoOrganizeDesktop=" + (enabled ? "true" : "false"));
                }
                File.WriteAllLines(settingsPath, lines);
            }
            catch { }
        }

        private void RunUninstall()
        {
            actionBtn.IsEnabled = false;
            cancelBtn.IsEnabled = false;

            try
            {
                statusText.Text = "Stopping PlayHub...";
                progressBar.Value = 20;
                KillRunningPlayHub();

                string installDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                using (RegistryKey uninstKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PlayHub"))
                {
                    if (uninstKey != null)
                    {
                        object loc = uninstKey.GetValue("InstallLocation");
                        if (loc != null && Directory.Exists(loc.ToString())) installDir = loc.ToString();
                    }
                }

                statusText.Text = "Removing shortcuts and startup entry...";
                progressBar.Value = 50;

                string deskLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "PlayHub.lnk");
                if (File.Exists(deskLnk)) { try { File.Delete(deskLnk); } catch { } }

                string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), @"Programs\PlayHub");
                if (Directory.Exists(smDir)) { try { Directory.Delete(smDir, true); } catch { } }

                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (runKey != null) runKey.DeleteValue("PlayHub", false);
                }
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\PlayHub", false);

                if (chkRemoveData != null && chkRemoveData.IsChecked == true)
                {
                    string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlayHub");
                    if (Directory.Exists(dataDir)) { try { Directory.Delete(dataDir, true); } catch { } }
                }

                statusText.Text = "Removing program files...";
                progressBar.Value = 85;

                if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
                {
                    string exePath = Path.Combine(installDir, "PlayHub.exe");
                    string icoPath = Path.Combine(installDir, "PlayHub.ico");
                    if (File.Exists(exePath)) { try { File.Delete(exePath); } catch { } }
                    if (File.Exists(icoPath)) { try { File.Delete(icoPath); } catch { } }

                    string selfPath = Assembly.GetExecutingAssembly().Location;
                    string cmdArgs = "/c timeout /t 2 /nobreak >nul & del /f /q \"" + selfPath + "\" & rmdir \"" + installDir + "\"";
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmdArgs);
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    Process.Start(psi);
                }

                progressBar.Value = 100;
                statusText.Text = "PlayHub has been uninstalled.";
                MessageBox.Show("PlayHub was uninstalled cleanly.", "Uninstall PlayHub");
                Close();
            }
            catch (Exception ex)
            {
                actionBtn.IsEnabled = true;
                cancelBtn.IsEnabled = true;
                MessageBox.Show("Uninstall error:\n" + ex.Message, "Uninstall PlayHub");
            }
        }
    }
}
