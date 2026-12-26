#pragma once
#include "CliOptions.h"

/// 解析 argv（跳过 argv[0]）：支持 --theme/--context/--out/--report/--dpi/--help/-h，未知参数或缺失值抛异常。
CliOptions ParseCli(int argc, wchar_t** argv);
/// 把原始帮助文本写到 stdout（逐字保持与重构前一致）。
void PrintCliHelp();
/// 校验必填路径与 DPI 范围；不合格时按原格式写 stderr 并返回 false（调用方以退出码 2 结束）。
bool ValidateCliOptions(const CliOptions& options);
