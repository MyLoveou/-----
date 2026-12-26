#pragma once
#include "../../Models/Color.h"
#include "../../Utilities/Win32Headers.h"
#include <d2d1.h>
#include <dwrite.h>
#include <string>

struct TextMeasurer;

/// 在 (x, y) 以指定字体族、字号（DIP）、字重与颜色绘制单行文本；空文本直接返回。
void DrawTextAt(TextMeasurer& measurer, ID2D1RenderTarget* target, ID2D1SolidColorBrush* brush, const std::wstring& text,
                const std::wstring& family, float sizeDip, DWRITE_FONT_WEIGHT weight, float x, float y, const Color& color);
