#pragma once
#include "../../Models/Color.h"
#include "../../Utilities/Win32Headers.h"
#include <d2d1.h>

/// 生成圆角矩形几何，并把半径夹取到 [0, min(width, height)/2]。
D2D1_ROUNDED_RECT MakeRoundRect(float x, float y, float width, float height, float radius);
/// 设置画刷颜色后填充圆角矩形（左上角 x,y，宽高为 DIP/D2D 绘制单位）。
void FillRound(ID2D1RenderTarget* target, ID2D1SolidColorBrush* brush, float x, float y, float width, float height,
               float radius, const Color& color);
/// 设置画刷颜色后描边圆角矩形；描边宽度 ≤0 时不绘制。
void StrokeRound(ID2D1RenderTarget* target, ID2D1SolidColorBrush* brush, float x, float y, float width, float height,
                 float radius, const Color& color, float strokeWidth);
