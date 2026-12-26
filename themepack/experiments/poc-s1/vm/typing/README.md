# S1 raw-input VM typing scripts (experiment only)

These scripts are the minimal retained set for reproducing `../evidence/s1-raw-input-01/` in the isolated VM. They are test harnesses, not product code. They run in the logged-in console session via scheduled tasks (`/IT`) because PowerShell Direct runs in session 0.

| script | purpose |
| --- | --- |
| `select-weasel.ps1` | Click the tray IME indicator (1747,1051 @1920×1080), open the "键盘布局" menu, choose 小狼毫 (1600,938). |
| `typing6.ps1` | Official Weasel 0.18.0 baseline: WinForms text host, type `nihao`, screenshot candidate window, press space, log committed text (`你好`). |
| `typing8.ps1` | Our build-01 TSF: same as typing6 plus logs loaded `weasel`/`rime` modules from the host process (proves `C:\ThemePack\build-weaselx64.dll` is loaded). |

Exploratory scripts (Notepad attempts, Win+Space attempts, IME menu probes, classic Win32 host) were removed after the retained path was verified. See `../evidence/s1-raw-input-01/README.md` for the full method and pitfalls. Scripts use fixed screen coordinates for the 1920×1080 test VM; adjust for other resolutions.
