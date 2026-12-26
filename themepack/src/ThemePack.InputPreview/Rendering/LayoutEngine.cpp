#include "LayoutEngine.h"
#include "../Models/FontDips.h"
#include "../Constants/RenderConstants.h"
#include "../Utilities/PageText.h"
#include <algorithm>
#include <cmath>

namespace {

/// 把样式中的三类 pt 字号统一换算为 DIP，顺序与重构前一致（主文本、标签、注释）。
FontDips ResolveFontDips(const Style& style) {
    return FontDips{ style.fontPoint * render_constants::kDipPerPoint, style.labelFontPoint * render_constants::kDipPerPoint,
                     style.commentFontPoint * render_constants::kDipPerPoint };
}

/// 测量预编辑文本并确定预编辑行高；即使没有预编辑，行高也保留为 1.2 倍主字号 DIP。
void MeasurePreedit(TextMeasurer& measurer, const Style& style, const Context& context, float fontDip,
                    PreviewLayout& layout) {
    if (!context.preedit.empty()) {
        measurer.Measure(context.preedit, style.fontFace, fontDip, DWRITE_FONT_WEIGHT_NORMAL, layout.preeditW,
                         layout.preeditH);
    }
    layout.preeditH = std::max(layout.preeditH, fontDip * 1.2f);
}

/// 测量单个候选的标签/主文本/注释并计算条目宽高；高亮项主文本按半粗体测量。
void MeasureCandidate(TextMeasurer& measurer, const Style& style, const FontDips& dips, bool highlighted,
                      const Candidate& candidate, ItemLayout& item) {
    if (style.showLabels && !candidate.label.empty()) {
        measurer.Measure(candidate.label, style.labelFontFace, dips.label, DWRITE_FONT_WEIGHT_SEMI_BOLD, item.labelW,
                         item.labelH);
    }
    measurer.Measure(candidate.text, style.fontFace, dips.font,
                     highlighted ? DWRITE_FONT_WEIGHT_SEMI_BOLD : DWRITE_FONT_WEIGHT_NORMAL, item.textW, item.textH);
    if (style.showComments && !candidate.comment.empty()) {
        measurer.Measure(candidate.comment, style.commentFontFace, dips.comment, DWRITE_FONT_WEIGHT_NORMAL,
                         item.commentW, item.commentH);
    }
    const float innerGap = render_constants::kItemInnerGap;
    item.contentW = item.labelW + (item.labelW > 0 ? innerGap : 0) + item.textW
                  + (item.commentW > 0 ? innerGap : 0) + item.commentW;
    item.itemW = item.contentW + 2 * style.hilitePaddingX;
    item.itemH = std::max({ item.labelH, item.textH, item.commentH, dips.font * 1.2f }) + 2 * style.hilitePaddingY;
}

/// 为每个候选预分配条目布局并逐个测量，顺序与 Context::candidates 一致。
void MeasureCandidates(TextMeasurer& measurer, const Style& style, const Context& context, const FontDips& dips,
                       PreviewLayout& layout) {
    layout.items.resize(context.candidates.size());
    for (std::size_t i = 0; i < context.candidates.size(); i++) {
        MeasureCandidate(measurer, style, dips, i == (std::size_t)context.highlighted, context.candidates[i],
                         layout.items[i]);
    }
}

/// 垂直布局：内容宽取最宽条目，内容高为条目高与候选间距之和，末尾不补间距。
void ComputeVerticalExtent(PreviewLayout& layout, float candidateSpacing) {
    for (const ItemLayout& item : layout.items) {
        layout.contentW = std::max(layout.contentW, item.itemW);
        layout.contentH += item.itemH + (item.itemH > 0 ? candidateSpacing : 0);
    }
    if (!layout.items.empty()) layout.contentH -= candidateSpacing;
}

/// 水平布局：内容宽为条目宽与间距之和，内容高取最高条目。
void ComputeHorizontalExtent(PreviewLayout& layout, float candidateSpacing) {
    for (std::size_t i = 0; i < layout.items.size(); i++) {
        layout.contentW += layout.items[i].itemW + (i ? candidateSpacing : 0);
        layout.contentH = std::max(layout.contentH, layout.items[i].itemH);
    }
}

/// 需要时测量页码文本；页码行高取文本高与 1.25 倍注释字号 DIP 的较大值再加 4 DIP 间距。
void MeasurePageIndicator(TextMeasurer& measurer, const Style& style, const Context& context, float commentDip,
                          PreviewLayout& layout) {
    layout.pageShown = style.showPageIndicator && context.pageTotal > 1;
    if (!layout.pageShown) return;
    const std::wstring page = FormatPageText(context.pageCurrent, context.pageTotal);
    measurer.Measure(page, style.commentFontFace, commentDip, DWRITE_FONT_WEIGHT_NORMAL, layout.pageW, layout.pageH);
    layout.pageH = std::max(layout.pageH, commentDip * 1.25f) + render_constants::kPageHeightExtra;
}

/// 按内容与页码测量结果计算窗口宽高及阴影留白，保留原有夹取、最小高度与留白公式。
void FinishWindowGeometry(const Style& style, float fontDip, PreviewLayout& layout) {
    const float contentW = std::max(layout.contentW, layout.pageW);
    const float top = style.marginY + layout.preeditH + ((layout.preeditH > 0 && !layout.items.empty()) ? style.spacing : 0);
    const float height = top + layout.contentH + layout.pageH + style.marginY;
    layout.windowW = std::max(style.minWidth, contentW + 2 * style.marginX);
    if (layout.windowW > style.maxWidth) layout.windowW = style.maxWidth;
    layout.windowH = std::max(height, style.marginY * 2 + fontDip * 2.2f);
    layout.shadowPad = std::ceil(std::max(8.0f, style.shadowRadius
        + std::max(std::fabs(style.shadowOffsetX), std::fabs(style.shadowOffsetY)) + render_constants::kShadowCanvasMargin)) + render_constants::kShadowCanvasMargin;
}

} // namespace

/// 编排布局计算：字号换算 → 预编辑 → 候选条目 → 内容尺寸 → 页码 → 窗口几何与阴影留白。
PreviewLayout ComputePreviewLayout(TextMeasurer& measurer, const Style& style, const Context& context) {
    PreviewLayout layout;
    const FontDips dips = ResolveFontDips(style);
    MeasurePreedit(measurer, style, context, dips.font, layout);
    MeasureCandidates(measurer, style, context, dips, layout);
    if (style.layout == L"vertical") {
        ComputeVerticalExtent(layout, style.candidateSpacing);
    } else {
        ComputeHorizontalExtent(layout, style.candidateSpacing);
    }
    MeasurePageIndicator(measurer, style, context, dips.comment, layout);
    FinishWindowGeometry(style, dips.font, layout);
    return layout;
}
