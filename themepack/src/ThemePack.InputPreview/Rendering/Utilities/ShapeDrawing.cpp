#include "ShapeDrawing.h"
#include <algorithm>

/// 构造 D2D1 圆角矩形；半径先夹到合法范围，避免 D2D 对超大半徑的退化处理。
D2D1_ROUNDED_RECT MakeRoundRect(float x, float y, float width, float height, float radius) {
    radius = std::max(0.0f, std::min(radius, std::min(width, height) / 2.0f));
    return D2D1::RoundedRect(D2D1::RectF(x, y, x + width, y + height), radius, radius);
}

/// 以 sRGB 浮点通道设置画刷颜色并填充圆角矩形，对应重构前的 FillRound。
void FillRound(ID2D1RenderTarget* target, ID2D1SolidColorBrush* brush, float x, float y, float width, float height,
               float radius, const Color& color) {
    brush->SetColor(D2D1::ColorF(color.r, color.g, color.b, color.a));
    target->FillRoundedRectangle(MakeRoundRect(x, y, width, height, radius), brush);
}

/// 以 sRGB 浮点通道设置画刷颜色并描边圆角矩形；宽度 ≤0 时保持无操作，对应重构前的 StrokeRound。
void StrokeRound(ID2D1RenderTarget* target, ID2D1SolidColorBrush* brush, float x, float y, float width, float height,
                 float radius, const Color& color, float strokeWidth) {
    if (strokeWidth <= 0) return;
    brush->SetColor(D2D1::ColorF(color.r, color.g, color.b, color.a));
    target->DrawRoundedRectangle(MakeRoundRect(x, y, width, height, radius), brush, strokeWidth);
}
