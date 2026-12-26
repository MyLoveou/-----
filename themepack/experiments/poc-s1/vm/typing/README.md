# S1 VM typing scripts (experiment only)

These scripts are retained for reproducing `../evidence/s1-raw-input-01/` (upstream baseline) and `../evidence/s1-custom-ui-01/` (in-host custom UI) in the isolated VM. They are test harnesses, not product code. They run in the logged-in console session via scheduled tasks (`/IT`) because PowerShell Direct runs in session 0.

| script | purpose |
| --- | --- |
| `select-weasel4.ps1` | Historical round-4 selection: kill OneDrive/SystemSettings, click tray indicator (1747,1051), then 小狼毫 at (1600,940). Tray icon layout can shift; use `select-weasel5.ps1` in round 5 (after OneDrive icon present: indicator 1712,1051). |
| `select-weasel5.ps1` | Round-5 selection: kill OneDrive/SystemSettings, click tray indicator (1712,1051 @1920×1080), then 小狼毫 at (1600,940); screenshot tray. Use this if tray layout matches round 5 (extra sync icon). |
| `typing6.ps1` | Raw baseline (official Weasel 0.18.0): WinForms host, type `nihao`, screenshot upstream candidate window, press space, log `你好`. |
| `typing8.ps1` | Raw baseline (our build-01 TSF): same as typing6 plus logs loaded `weasel`/`rime` modules from the host process. |
| `typing9.ps1` | Custom UI (Aurora dark): sets `THEMEPACK_S1_THEME` / `THEMEPACK_S1_UI_LOG`, type `nihao`, screenshot custom candidate, space → log `你好`, prints `panel.log`. |
| `typing10-click.ps1` | Custom UI click: type `nihao`, click candidate 3 at about (305,246) → log `逆號`, `mouse.down/select index=2`, foreground. |
| `typing11-theme.ps1` | Custom UI Lumen light vertical theme; cursor left over candidate 3 (hover) → highlight/commit `逆號`. |
| `typing12-ourserver.ps1` | Custom UI + **our WeaselServer build** + official data: Aurora dark, `nihao` → candidate → space `你好`; output `s1-server-our-build-01`. |
| `select-weasel6.ps1` | 150% DPI (144): DPI-aware; kill OneDrive, click tray indicator (1657,1040), then 小狼毫 at (1600,860); output `s1-dpi-150-win32-01`. |
| `select-weasel7.ps1` | 175% DPI (168): DPI-aware; click tray indicator (1620,1031), then 小狼毫 at (1600,833); output `s1-dpi-175-win32-01`. |
| `select-weasel6-open.ps1` / `select-weasel7-open.ps1` | Capture the IME keyboard-layout menu at 150%/175% for coordinate verification. |

Notes:
- Coordinates are for the 1920×1080 / 100% DPI test VM; adjust for other resolutions.
- The OneDrive backup toast/first-run setup can cover the tray and steal focus. Kill `OneDrive`/`SystemSettings` (see `select-weasel4.ps1` and `prep-ui-test.ps1`); do not click the toast (it may open the OneDrive setup window).
- The "小狼毫" menu row center in the keyboard-layout flyout is ~`(1600, 940)` (earlier 938/885 attempts missed or hit the OneDrive window). Tray IME indicator x changes with the number of tray icons: round 4 (1620-ish?) used 1747, round 5 with extra sync icon used 1712; always confirm with a screenshot before clicking.
- Custom UI scripts rely on the official Weasel 0.18.0 server/data installed in the VM plus `C:\ThemePack\build-weaselx64-custom-ui-01.dll` and theme JSON under `C:\ThemePack\themes\`.
- Exploratory scripts (Notepad attempts, Win+Space attempts, IME menu probes, classic Win32 host, earlier wrong-coordinate selection scripts) were removed after the retained path was verified.

DPI scripts (round 6): `../dpi150-shot.ps1`, `../dpi175-shot.ps1` (DPI-aware desktop/tray screenshots and DPI logs), `../probe-dpi-session.ps1` (probe task), `../setdpi-200-reboot.ps1` (PerMonitorSettings DpiValue + reboot); host controllers `hosts/win32-edit-host/host-win32-typing-dpi150.ps1` and `-dpi175.ps1` (DPI-aware PMv2). At 150% indicator was (1657,1040), 小狼毫 row (1600,860); at 175% (1620,1031)/(1600,833). 200% was not reached in this VM (DpiValue 4/5 stayed at 168).
