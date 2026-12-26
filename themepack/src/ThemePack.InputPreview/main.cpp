// ThemePack.InputPreview — S1 read-only candidate-window renderer spike.
// 入口只负责参数解析/校验、帮助输出与顶层错误处理；模型、JSON、渲染、IO、CLI 分别位于同目录的
// Models/、Json/、Rendering/、Io/、Cli/、Utilities/。渲染器是自研 Direct2D 1.0 + DirectWrite + WIC
// 的只读 PNG 预览 harness，不接入 TSF/Server，不读写用户配置。产物仅作 WeaselThemePreview 可行性验证。
#include "Cli/CliParser.h"
#include "Cli/PreviewApplication.h"
#include "Utilities/TextEncoding.h"
#include <cstdio>
#include <exception>

// 沿用重构前的系统库清单，由 MSVC 自动链接（/MT 静态 CRT，x64）。
#pragma comment(lib, "d2d1.lib")
#pragma comment(lib, "dwrite.lib")
#pragma comment(lib, "windowscodecs.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "shlwapi.lib")

/// 进程入口：解析并校验 CLI；--help 返回 0；正常渲染返回 0；任何错误写 stderr 并返回 2。
int wmain(int argc, wchar_t** argv) {
    try {
        const CliOptions options = ParseCli(argc, argv);
        if (options.showHelp) {
            PrintCliHelp();
            return 0;
        }
        if (!ValidateCliOptions(options)) return 2;
        return PreviewApplication().Run(options);
    } catch (const std::exception& ex) {
        std::fwprintf(stderr, L"ERROR: %s\n", Utf8ToWide(ex.what()).c_str());
        return 2;
    }
}
