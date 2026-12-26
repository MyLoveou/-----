#include "ReportBuilder.h"
#include "../Utilities/StringEscape.h"
#include "../Utilities/TextEncoding.h"
#include <sstream>

/// 用 std::ostringstream 默认格式（float 6 位有效数字）依次拼接 schema、renderer、主题/上下文元数据、
/// DPI/layout、windowDip、bitmapPx、候选/页码/状态、fonts、elapsedMs 与 out；字段顺序与重构前逐项一致。
std::string BuildRenderReport(const ThemeDoc& theme, const Context& context, const PreviewLayout& layout,
                              UINT pixelWidth, UINT pixelHeight, int dpi, long long elapsedMs,
                              const std::wstring& outPath) {
    const Style& style = theme.style;
    std::ostringstream rep;
    rep << "{\"schema\":\"themepack-preview-render/v0.1\","
        << "\"renderer\":\"ThemePack.InputPreview (Direct2D 1.0 + DirectWrite + WIC)\","
        << "\"themeId\":\"" << WideToUtf8(theme.themeId) << "\","
        << "\"themeName\":\"" << WideToUtf8(theme.name) << "\","
        << "\"preset\":\"" << WideToUtf8(theme.preset) << "\","
        << "\"context\":\"" << WideToUtf8(context.name) << "\","
        << "\"dpi\":" << dpi << ","
        << "\"layout\":\"" << WideToUtf8(style.layout) << "\","
        << "\"windowDip\":{\"width\":" << layout.windowW << ",\"height\":" << layout.windowH << "},"
        << "\"bitmapPx\":{\"width\":" << pixelWidth << ",\"height\":" << pixelHeight << "},"
        << "\"candidateCount\":" << context.candidates.size() << ","
        << "\"highlighted\":" << context.highlighted << ","
        << "\"page\":{\"current\":" << context.pageCurrent << ",\"total\":" << context.pageTotal << "},"
        << "\"status\":{\"asciiMode\":" << (context.asciiMode ? "true" : "false")
        << ",\"fullShape\":" << (context.fullShape ? "true" : "false") << "},"
        << "\"fonts\":{\"text\":\"" << WideToUtf8(style.fontFace) << "\",\"label\":\""
        << WideToUtf8(style.labelFontFace) << "\",\"comment\":\"" << WideToUtf8(style.commentFontFace) << "\"},"
        << "\"elapsedMs\":" << elapsedMs << ","
        << "\"out\":\"" << EscapeJsonString(WideToUtf8(outPath)) << "\"}";
    return rep.str();
}
