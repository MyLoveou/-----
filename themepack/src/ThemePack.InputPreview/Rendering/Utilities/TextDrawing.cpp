#include "TextDrawing.h"
#include "../TextMeasurer.h"

/// 为空文本直接返回；否则创建文本格式与布局，设置画刷颜色后用 DrawTextLayout 绘制。
void DrawTextAt(TextMeasurer& measurer, ID2D1RenderTarget* target, ID2D1SolidColorBrush* brush, const std::wstring& text,
                const std::wstring& family, float sizeDip, DWRITE_FONT_WEIGHT weight, float x, float y, const Color& color) {
    if (text.empty()) return;
    const auto format = measurer.Format(family, sizeDip, weight);
    const auto layout = measurer.Layout(text, format.Get());
    brush->SetColor(D2D1::ColorF(color.r, color.g, color.b, color.a));
    target->DrawTextLayout(D2D1::Point2F(x, y), layout.Get(), brush, D2D1_DRAW_TEXT_OPTIONS_NONE);
}
