#pragma once
#include "../Models/Context.h"
#include "../Models/PreviewLayout.h"
#include "../Models/Style.h"
#include "../Utilities/Win32Headers.h"
#include <string>

struct TextMeasurer;

/// 按布局与 DPI 计算像素尺寸，创建离屏画布并完成绘制/PNG 编码；通过 pixelWidth/pixelHeight 回传位图尺寸。
void RenderPreviewToPng(TextMeasurer& measurer, const Style& style, const Context& context, const PreviewLayout& layout,
                        int dpi, const std::wstring& outPath, UINT& pixelWidth, UINT& pixelHeight);
