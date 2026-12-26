#pragma once
#include <string>

/// 解析后的命令行选项；字段与 Preview CLI 的参数一一对应。
struct CliOptions {
    /// --theme 指定的主题 JSON 路径；必须提供。
    std::wstring themePath;
    /// --context 指定的候选上下文 JSON 路径；必须提供。
    std::wstring contextPath;
    /// --out 指定的 PNG 输出路径；必须提供，父目录自动创建。
    std::wstring outPath;
    /// --report 指定的报告 JSON 输出路径；为空时只写 stdout。
    std::wstring reportPath;
    /// --dpi 指定的渲染 DPI，默认 96，允许范围 [96, 480]。
    int dpi = 96;
    /// 是否遇到 --help/-h；为真时打印帮助并返回 0，不再校验必填参数或执行渲染。
    bool showHelp = false;
};
