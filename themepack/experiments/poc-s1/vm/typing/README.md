# S1 VM typing scripts (experiment only)

These scripts are retained for reproducing `../evidence/s1-raw-input-01/` (upstream baseline) and `../evidence/s1-custom-ui-01/` (in-host custom UI) in the isolated VM. They are test harnesses, not product code. They run in the logged-in console session via scheduled tasks (`/IT`) because PowerShell Direct runs in session 0.

| script | purpose |
| --- | --- |
| `select-weasel4.ps1` | Kill OneDrive/SystemSettings, click tray IME indicator (1747,1051 @1920×1080), open the "键盘布局" menu, click 小狼毫 at (1600,940); screenshot tray. |
| `typing6.ps1` | Raw baseline (official Weasel 0.18.0): WinForms host, type `nihao`, screenshot upstream candidate window, press space, log `你好`. |
| `typing8.ps1` | Raw baseline (our build-01 TSF): same as typing6 plus logs loaded `weasel`/`rime` modules from the host process. |
| `typing9.ps1` | Custom UI (Aurora dark): sets `THEMEPACK_S1_THEME` / `THEMEPACK_S1_UI_LOG`, type `nihao`, screenshot custom candidate, space → log `你好`, prints `panel.log`. |
| `typing10-click.ps1` | Custom UI click: type `nihao`, click candidate 3 at about (305,246) → log `逆號`, `mouse.down/select index=2`, foreground. |
| `typing11-theme.ps1` | Custom UI Lumen light vertical theme; cursor left over candidate 3 (hover) → highlight/commit `逆號`. |

Notes:
- Coordinates are for the 1920×1080 / 100% DPI test VM; adjust for other resolutions.
- The OneDrive backup toast/first-run setup can cover the tray and steal focus. Kill `OneDrive`/`SystemSettings` (see `select-weasel4.ps1` and `prep-ui-test.ps1`); do not click the toast (it may open the OneDrive setup window).
- The "小狼毫" menu row center in the keyboard-layout flyout is ~`(1600, 940)` (earlier 938/885 attempts missed or hit the OneDrive window).
- Custom UI scripts rely on the official Weasel 0.18.0 server/data installed in the VM plus `C:\ThemePack\build-weaselx64-custom-ui-01.dll` and theme JSON under `C:\ThemePack\themes\`.
- Exploratory scripts (Notepad attempts, Win+Space attempts, IME menu probes, classic Win32 host, earlier wrong-coordinate selection scripts) were removed after the retained path was verified.
