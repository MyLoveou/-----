#include "PreviewImage.h"
#include "PngEncoder.h"
#include "PreviewCanvas.h"
#include "PreviewRenderer.h"
#include "TextMeasurer.h"
#include <cmath>

/// 渲染到 PNG：像素尺寸 = ceil((窗口 + 2*shadowPad) * dpi / 96)，随后创建画布 → BeginDraw →
/// Draw → EndDraw → 释放目标 → WIC 编码；步骤顺序与重构前完全一致。
void RenderPreviewToPng(TextMeasurer& measurer, const Style& style, const Context& context, const PreviewLayout& layout,
                        int dpi, const std::wstring& outPath, UINT& pixelWidth, UINT& pixelHeight) {
    const float shadowPad = layout.shadowPad;
    const float canvasWidth = layout.windowW + 2 * shadowPad;
    const float canvasHeight = layout.windowH + 2 * shadowPad;
    pixelWidth = (UINT)std::ceil(canvasWidth * dpi / 96.0f);
    pixelHeight = (UINT)std::ceil(canvasHeight * dpi / 96.0f);
    PreviewCanvas canvas;
    canvas.Create(measurer, pixelWidth, pixelHeight, dpi);
    canvas.BeginDraw();
    PreviewRenderer renderer(measurer, canvas, style, context, layout);
    renderer.Draw();
    canvas.EndDraw();
    canvas.ReleaseTargets();
    EncodePng(measurer.wic.Get(), canvas.Bitmap(), pixelWidth, pixelHeight, outPath);
}
