# Changelog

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
