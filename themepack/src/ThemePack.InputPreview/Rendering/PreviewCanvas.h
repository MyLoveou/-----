#pragma once
#include "../Utilities/Win32Headers.h"
#include <d2d1.h>
#include <wincodec.h>
#include <wrl/client.h>

struct TextMeasurer;

/// 一次离屏渲染使用的 WIC 位图 + Direct2D WIC 渲染目标 + 单色画刷；负责创建、开始/结束绘制与释放。
class PreviewCanvas {
public:
    /// 按像素尺寸与 DPI 创建 32bppPBGRA 位图、D2D WIC 渲染目标与白色画刷，并设置灰度文本抗锯齿与逐图元抗锯齿。
    void Create(TextMeasurer& measurer, UINT pixelWidth, UINT pixelHeight, int dpi);
    /// 调用 BeginDraw 并把画布清为全透明（0,0,0,0）。
    void BeginDraw();
    /// 调用 EndDraw；D2D 报告失败时抛出异常。
    void EndDraw();
    /// 释放渲染目标与画刷（在 PNG 编码前调用，保持重构前的释放顺序）。
    void ReleaseTargets();
    /// 返回 D2D 渲染目标，供形状与文本绘制使用。
    ID2D1RenderTarget* Target();
    /// 返回所有绘制共用的单色画刷。
    ID2D1SolidColorBrush* Brush();
    /// 返回底层 WIC 位图，供 PNG 编码读取像素。
    IWICBitmap* Bitmap();

private:
    /// WIC 位图，像素格式 32bppPBGRA，作为离屏画布像素存储。
    Microsoft::WRL::ComPtr<IWICBitmap> bitmap_;
    /// Direct2D WIC 位图渲染目标，绘制命令的目标。
    Microsoft::WRL::ComPtr<ID2D1RenderTarget> target_;
    /// 形状与文本共用的单色画刷；每次绘制前设置颜色。
    Microsoft::WRL::ComPtr<ID2D1SolidColorBrush> brush_;
};
