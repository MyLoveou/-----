#include "TextMeasurer.h"
#include "Utilities/HrCheck.h"
#include <algorithm>

/// 依次创建 WIC、D2D、DWrite 工厂；错误消息与重构前保持一致。
void TextMeasurer::Init() {
    CheckHr(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, __uuidof(IWICImagingFactory),
                             (void**)wic.GetAddressOf()), "WIC factory");
    CheckHr(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, __uuidof(ID2D1Factory), nullptr,
                              (void**)d2d.GetAddressOf()), "D2D factory");
    CheckHr(DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)dwrite.GetAddressOf()),
            "DWrite factory");
}

/// 创建文本格式并设置禁换行、左对齐、顶端对齐；任一步失败抛出带步骤名的 HRESULT 错误。
Microsoft::WRL::ComPtr<IDWriteTextFormat> TextMeasurer::Format(const std::wstring& family, float pointSizeDip,
                                                               DWRITE_FONT_WEIGHT weight) {
    Microsoft::WRL::ComPtr<IDWriteTextFormat> format;
    CheckHr(dwrite->CreateTextFormat(family.c_str(), nullptr, weight, DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL,
                                     pointSizeDip, L"zh-CN", format.GetAddressOf()), "CreateTextFormat");
    CheckHr(format->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP), "SetWordWrapping");
    CheckHr(format->SetTextAlignment(DWRITE_TEXT_ALIGNMENT_LEADING), "SetTextAlignment");
    CheckHr(format->SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT_NEAR), "SetParagraphAlignment");
    return format;
}

/// 以 2000×400 DIP 版心创建文本布局；不换行布局下 2000 DIP 足够容纳单行候选文本。
Microsoft::WRL::ComPtr<IDWriteTextLayout> TextMeasurer::Layout(const std::wstring& text, IDWriteTextFormat* format) {
    Microsoft::WRL::ComPtr<IDWriteTextLayout> layout;
    CheckHr(dwrite->CreateTextLayout(text.c_str(), (UINT32)text.size(), format, 2000.0f, 400.0f, layout.GetAddressOf()),
            "CreateTextLayout");
    return layout;
}

/// 空文本直接输出 0×0；否则创建格式与布局并读取 DWRITE_TEXT_METRICS 得到宽高。
void TextMeasurer::Measure(const std::wstring& text, const std::wstring& family, float sizeDip, DWRITE_FONT_WEIGHT weight,
                           float& width, float& height) {
    width = 0;
    height = 0;
    if (text.empty()) return;
    const auto format = Format(family, sizeDip, weight);
    const auto layout = Layout(text, format.Get());
    DWRITE_TEXT_METRICS metrics{};
    CheckHr(layout->GetMetrics(&metrics), "GetMetrics");
    width = std::max(metrics.widthIncludingTrailingWhitespace, metrics.width);
    height = metrics.height;
}
