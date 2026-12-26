#include "PreviewCanvas.h"
#include "TextMeasurer.h"
#include "Utilities/HrCheck.h"

/// 创建 WIC 位图、D2D WIC 渲染目标与画刷；渲染属性（BGRA8 预乘、DPI、无 usage、默认特性级别）与重构前一致。
void PreviewCanvas::Create(TextMeasurer& measurer, UINT pixelWidth, UINT pixelHeight, int dpi) {
    CheckHr(measurer.wic->CreateBitmap(pixelWidth, pixelHeight, GUID_WICPixelFormat32bppPBGRA, WICBitmapCacheOnLoad,
                                       bitmap_.GetAddressOf()), "WIC CreateBitmap");
    D2D1_RENDER_TARGET_PROPERTIES properties = D2D1::RenderTargetProperties();
    properties.type = D2D1_RENDER_TARGET_TYPE_DEFAULT;
    properties.pixelFormat = D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED);
    properties.dpiX = (float)dpi;
    properties.dpiY = (float)dpi;
    properties.usage = D2D1_RENDER_TARGET_USAGE_NONE;
    properties.minLevel = D2D1_FEATURE_LEVEL_DEFAULT;
    CheckHr(measurer.d2d->CreateWicBitmapRenderTarget(bitmap_.Get(), &properties, target_.GetAddressOf()),
            "CreateWicBitmapRenderTarget");
    CheckHr(target_->CreateSolidColorBrush(D2D1::ColorF(D2D1::ColorF::White), brush_.GetAddressOf()),
            "CreateSolidColorBrush");
    target_->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
    target_->SetAntialiasMode(D2D1_ANTIALIAS_MODE_PER_PRIMITIVE);
}

/// 开始 D2D 绘制批次并清空为全透明；与重构前 BeginDraw/Clear 的调用位置一致。
void PreviewCanvas::BeginDraw() {
    target_->BeginDraw();
    target_->Clear(D2D1::ColorF(0, 0, 0, 0));
}

/// 结束绘制批次并把 HRESULT 交给 CheckHr；EndDraw 失败时抛出。
void PreviewCanvas::EndDraw() {
    CheckHr(target_->EndDraw(), "EndDraw");
}

/// 复位渲染目标与画刷（ComPtr::Reset），与重构前在 PNG 编码前的手动 Reset 一致。
void PreviewCanvas::ReleaseTargets() {
    target_.Reset();
    brush_.Reset();
}

/// 返回裸指针；生命周期由 PreviewCanvas 持有，调用方仅在本次绘制期间使用。
ID2D1RenderTarget* PreviewCanvas::Target() {
    return target_.Get();
}

/// 返回裸画刷指针；生命周期由 PreviewCanvas 持有，调用方仅在本次绘制期间使用。
ID2D1SolidColorBrush* PreviewCanvas::Brush() {
    return brush_.Get();
}

/// 返回裸位图指针；生命周期由 PreviewCanvas 持有，PNG 编码期间保持有效。
IWICBitmap* PreviewCanvas::Bitmap() {
    return bitmap_.Get();
}
