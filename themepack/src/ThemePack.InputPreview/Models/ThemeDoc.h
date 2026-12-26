#pragma once
#include "../Models/Style.h"
#include <string>

/// 一个主题文档：报告用元数据 + 渲染用样式，来自 Theme JSON。
struct ThemeDoc {
    /// 主题唯一标识（themeId，默认 "dev.themepack.s1.unknown"），写入报告。
    std::wstring themeId;
    /// 主题显示名（name，默认 "Unnamed"），写入报告。
    std::wstring name;
    /// 主题预设名（preset，默认 "dark"），写入报告。
    std::wstring preset;
    /// 渲染用样式，来自 theme JSON 的 style 对象。
    Style style;
};
