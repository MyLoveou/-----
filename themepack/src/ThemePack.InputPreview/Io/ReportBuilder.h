#pragma once
#include "../Models/Context.h"
#include "../Models/PreviewLayout.h"
#include "../Models/ThemeDoc.h"
#include "../Utilities/Win32Headers.h"
#include <string>

/// 按既有字段顺序生成单行报告 JSON（themepack-preview-render/v0.1）；除 elapsedMs 与 out 外由输入和布局决定。
std::string BuildRenderReport(const ThemeDoc& theme, const Context& context, const PreviewLayout& layout,
                              UINT pixelWidth, UINT pixelHeight, int dpi, long long elapsedMs,
                              const std::wstring& outPath);
