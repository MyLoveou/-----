#include "CliParser.h"
#include "../Utilities/Diagnostics.h"
#include "../Utilities/TextEncoding.h"
#include <cstdio>
#include <string>

namespace {

/// 取当前选项后的一个值并推进索引；缺值抛 "missing value for <name>"。
std::wstring TakeOptionValue(int argc, wchar_t** argv, int& index, const wchar_t* name) {
    if (index + 1 >= argc) Fail(std::string("missing value for ") + WideToUtf8(name));
    return argv[++index];
}

/// 把 --dpi 文本解析为整数；非整数（含溢出）抛 "--dpi must be integer"。
int ParseDpiValue(const std::wstring& raw) {
    try {
        return std::stoi(raw);
    } catch (...) {
        Fail("--dpi must be integer");
    }
}

} // namespace

/// 顺序扫描参数：匹配选项时取出值；--help/-h 立即返回 showHelp=true（不再扫描后续参数）；其余参数报 unknown。
CliOptions ParseCli(int argc, wchar_t** argv) {
    CliOptions options;
    for (int i = 1; i < argc; i++) {
        const std::wstring arg = argv[i];
        if (arg == L"--theme") options.themePath = TakeOptionValue(argc, argv, i, L"--theme");
        else if (arg == L"--context") options.contextPath = TakeOptionValue(argc, argv, i, L"--context");
        else if (arg == L"--out") options.outPath = TakeOptionValue(argc, argv, i, L"--out");
        else if (arg == L"--report") options.reportPath = TakeOptionValue(argc, argv, i, L"--report");
        else if (arg == L"--dpi") options.dpi = ParseDpiValue(TakeOptionValue(argc, argv, i, L"--dpi"));
        else if (arg == L"--help" || arg == L"-h") {
            options.showHelp = true;
            return options;
        } else {
            Fail("unknown argument: " + WideToUtf8(arg));
        }
    }
    return options;
}

/// 输出与重构前逐字一致的帮助文本：程序名、Usage 行与渲染器说明。
void PrintCliHelp() {
    std::wprintf(L"ThemePack.InputPreview (S1 read-only candidate renderer spike)\n\nUsage:\n  ThemePack.InputPreview --theme <theme.json> --context <context.json> --out <preview.png> [--dpi 96|144|192] [--report <report.json>]\n\nRenders a deterministic Direct2D/DirectWrite candidate window to a WIC PNG. No TSF/Server/network/user-profile access.\n");
}

/// 先检查 --theme/--context/--out 是否齐全，再检查 dpi ∈ [96,480]；错误消息与重构前逐字一致。
bool ValidateCliOptions(const CliOptions& options) {
    if (options.themePath.empty() || options.contextPath.empty() || options.outPath.empty()) {
        std::fwprintf(stderr, L"error: --theme, --context and --out are required (use --help)\n");
        return false;
    }
    if (options.dpi < 96 || options.dpi > 480) {
        std::fwprintf(stderr, L"error: --dpi must be in [96, 480]\n");
        return false;
    }
    return true;
}
