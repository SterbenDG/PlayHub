# Changelog

## v1.3.1 (2026-12-12)
- Added native **Maximize / Restore** (`□` / `❐`) titlebar button, **double-click titlebar** toggle, and **F11** shortcut, respecting the Windows taskbar (`WM_GETMINMAXINFO`).
- Added smooth **8-edge & corner window resizing** (`WM_NCHITTEST` border grips) plus drag-down-from-maximized support.
- Widened the `⚙ Customize` drawer and Theme Preset cards so `"Midnight Purple"` and all theme labels display cleanly without text clipping.

## v1.3.0 (2026-12-12)
- **Additional Store Auto-Discovery:** Added automatic scanning for **GOG Galaxy**, **Xbox / Game Pass PC** (`XboxGames`), **Ubisoft Connect**, **EA App / Origin**, and **Riot Games** (`VALORANT`, `League of Legends`, etc.) without needing Desktop shortcuts.
- **Automatic Poster Cover Fetching:** In **Posters** mode, automatically discovers local game cover art and fetches missing vertical HD game posters asynchronously in the background.
- **System Tray & Minimize on Launch:** Added System Tray icon (`Open PlayHub`, `Organize Desktop Now`, `Exit`), optional auto-minimize to tray when launching games, and automatic restore when your game session ends.
- **Playtime Tracking:** Tracks real session duration (`stats.txt`) across Steam, Epic, GOG, Ubisoft, Xbox, Riot, and standalone `.exe` games and displays total hours/minutes on game cards.
- **Drag & Drop:** Drop `.exe`, `.lnk`, `.url`, or folders anywhere onto PlayHub to add them instantly, or drop `.png`/`.jpg`/`.ico` directly onto a card to set its icon or poster.
- **Custom Tags / Collections:** Added custom tags (`Tags / Collections...`) with dynamic `#Tag` filter pills below the tab bar.
- **GitHub Auto-Updater:** Checks GitHub Releases (`SterbenDG/PlayHub`) for newer versions with a 1-click **Update** flow.
- **Profile Backup & Public Desktop Admin Import:** Added `.zip` profile export/import and optional UAC prompt to move locked `C:\Users\Public\Desktop` shortcuts into `Desktop\Games` / `Desktop\Launchers`.

## v1.2.1 (2026-12-12)
- Added automatic Desktop organization: detects game & launcher shortcuts (`.lnk` / `.url`) on the Desktop and moves them cleanly into `Desktop\Games` and `Desktop\Launchers` (leaving browsers, chat apps, and `PlayHub.lnk` untouched).
- Added live Desktop shortcut watcher: newly installed Steam/Epic/standalone shortcuts dropped on Desktop are automatically moved into `Desktop\Games` or `Desktop\Launchers`.
- Added **Auto-Organize Desktop** option during installation (`PlayHub_Setup.exe`), plus an **Auto-Organize Desktop: On/Off** toggle, **Organize Desktop Now** button (`⚙ Customize` and `+ Add`), and subtle status toast notifications.

## v1.2.0 (2026-12-11)
- Added standalone native WPF Installer & Windows Apps Uninstaller (`PlayHub_Setup.exe`).
- Added `+ Add` quick menu & custom scan folders (`folders.txt` + `%LOCALAPPDATA%\PlayHub\CustomShortcuts`) for any PC without `Desktop\Games`.
- Added **Posters / Covers** view mode using Steam `librarycache` covers and custom cover selection.
- Added **Themes & Customization** drawer (`⚙ Customize`): 6 themes, accent color overrides, card sizes, corner styles, glass transparency, and custom wallpaper background with dim control.
- Added slim themed scrollbar, launch counter / recently played sorting, in-app `Rename...`, `Change Icon...`, `Hide from Library`, and `Ctrl+F` / `Enter` / `Esc` shortcuts.
- Fixed GOG `.ico` RGB noise using WPF `IconBitmapDecoder` + `PrivateExtractIcons`.
- Fixed `Show in Folder` for Steam/Epic/CurseForge wrapper shortcuts.
