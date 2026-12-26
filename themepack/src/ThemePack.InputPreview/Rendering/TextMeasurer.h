#pragma once
#include "../Utilities/Win32Headers.h"
#include <d2d1.h>
#include <dwrite.h>
#include <wincodec.h>
#include <wrl/client.h>
#include <string>

/// 持有 D2D/DWrite/WIC 工厂并提供文本格式/布局创建与文本测量；不拥有渲染目标。
/// 保持与重构前一致使用 struct（成员默认 public，供 PreviewCanvas/PngEncoder 直接取工厂）。
struct TextMeasurer {
    /// DirectWrite 工厂，用于创建文本格式与文本布局。
    Microsoft::WRL::ComPtr<IDWriteFactory> dwrite;
    /// Direct2D 工厂，用于创建 WIC 位图渲染目标。
    Microsoft::WRL::ComPtr<ID2D1Factory> d2d;
    /// WIC 成像工厂，用于创建位图、输出流与 PNG 编码器。
    Microsoft::WRL::ComPtr<IWICImagingFactory> wic;

    /// 创建 WIC、D2D、DWrite 三个工厂；任一 HRESULT 失败即抛出异常。
    void Init();
    /// 按字体族、字号（DIP）、字重创建禁换行、左对齐、顶端对齐的文本格式，语言标记 zh-CN。
    Microsoft::WRL::ComPtr<IDWriteTextFormat> Format(const std::wstring& family, float pointSizeDip, DWRITE_FONT_WEIGHT weight);
    /// 用固定 2000×400 DIP 的版心为文本创建不换行布局。
    Microsoft::WRL::ComPtr<IDWriteTextLayout> Layout(const std::wstring& text, IDWriteTextFormat* format);
    /// 测量单行文本宽高（DIP）；空文本输出 0×0；宽度取 m.width 与含尾随空白宽度的较大值。
    void Measure(const std::wstring& text, const std::wstring& family, float sizeDip, DWRITE_FONT_WEIGHT weight,
                 float& width, float& height);
};
