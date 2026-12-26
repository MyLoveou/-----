#include "PreviewRenderer.h"
#include "../Constants/RenderConstants.h"
#include "../Utilities/PageText.h"
#include "PreviewCanvas.h"
#include "TextMeasurer.h"
#include "Utilities/ShapeDrawing.h"
#include "Utilities/TextDrawing.h"
#include <algorithm>

/// 保存五类对象的引用；构造函数不触发任何绘制或资源创建。
PreviewRenderer::PreviewRenderer(TextMeasurer& measurer, PreviewCanvas& canvas, const Style& style,
                                 const Context& context, const PreviewLayout& layout)
    : measurer_(measurer), canvas_(canvas), style_(style), context_(context), layout_(layout) {
}

/// 绘制顺序与重构前一致：阴影 → 面板 → 预编辑 → 候选 → 页码；坐标原点为画布左上角，面板位于 shadowPad 处。
void PreviewRenderer::Draw() {
    const float windowX = layout_.shadowPad;
    const float windowY = layout_.shadowPad;
    DrawShadow(windowX, windowY);
    DrawPanel(windowX, windowY);
    const float innerX = windowX + style_.marginX;
    const float candidateTop = DrawPreedit(innerX, windowY + style_.marginY);
    DrawCandidates(innerX, candidateTop);
    DrawPageIndicator(windowX, windowY);
}

/// 当 shadow.a > 0 时从第 4 层到第 1 层叠画 4 个逐渐收紧、透明度不同的圆角矩形；第 1 层 alpha 权重 0.34，其余 0.10。
void PreviewRenderer::DrawShadow(float windowX, float windowY) {
    const Color& shadow = style_.shadow;
    const float radius = style_.cornerRadius;
    if (shadow.a > 0) {
        for (int layer = render_constants::kShadowLayerCount; layer >= 1; layer--) {
            const float inflate = layer * render_constants::kShadowInflatePerLayer;
            const float alpha = shadow.a * (layer == 1 ? render_constants::kShadowBaseAlpha : render_constants::kShadowOuterAlpha);
            FillRound(canvas_.Target(), canvas_.Brush(), windowX + style_.shadowOffsetX - inflate,
                      windowY + style_.shadowOffsetY - inflate + render_constants::kShadowLayerDownOffset, layout_.windowW + inflate * 2,
                      layout_.windowH + inflate * 2, radius + inflate * render_constants::kShadowCornerInflateFactor,
                      Color{ shadow.r, shadow.g, shadow.b, alpha });
        }
    }
}

/// 先填充整个面板圆角矩形；borderWidth > 0 时再沿内缩半个线宽的位置描边，与重构前参数一致。
void PreviewRenderer::DrawPanel(float windowX, float windowY) {
    const float width = layout_.windowW;
    const float height = layout_.windowH;
    const float radius = style_.cornerRadius;
    FillRound(canvas_.Target(), canvas_.Brush(), windowX, windowY, width, height, radius, style_.back);
    const float borderWidth = style_.borderWidth;
    if (borderWidth > 0) {
        StrokeRound(canvas_.Target(), canvas_.Brush(), windowX + borderWidth / 2, windowY + borderWidth / 2,
                    width - borderWidth, height - borderWidth, std::max(0.0f, radius - borderWidth / 2),
                    style_.border, borderWidth);
    }
}

/// 预编辑非空时以主字体常规字重绘制在 (innerX, startY)；随后把游标下移 preeditH + spacing。
float PreviewRenderer::DrawPreedit(float innerX, float startY) {
    float y = startY;
    if (!context_.preedit.empty()) {
        DrawTextAt(measurer_, canvas_.Target(), canvas_.Brush(), context_.preedit, style_.fontFace,
                   style_.fontPoint * render_constants::kDipPerPoint, DWRITE_FONT_WEIGHT_NORMAL, innerX, y, style_.preeditText);
        y += layout_.preeditH + style_.spacing;
    }
    return y;
}

/// 布局名为 "vertical" 时走垂直绘制，其余（加载时已校验只能为 horizontal）走水平绘制。
void PreviewRenderer::DrawCandidates(float innerX, float startY) {
    if (style_.layout == L"vertical") {
        DrawVertical(innerX, startY);
    } else {
        DrawHorizontal(innerX, startY);
    }
}

/// 逐行绘制候选：高亮项先画三层高亮，非高亮项画透明底层矩形，然后画内容并推进 y。
void PreviewRenderer::DrawVertical(float innerX, float startY) {
    float y = startY;
    for (std::size_t i = 0; i < context_.candidates.size(); i++) {
        const Candidate& candidate = context_.candidates[i];
        const ItemLayout& item = layout_.items[i];
        const bool highlighted = i == (std::size_t)context_.highlighted;
        if (highlighted) {
            DrawHighlight(innerX, y, item);
        } else {
            FillRound(canvas_.Target(), canvas_.Brush(), innerX, y, item.itemW, item.itemH,
                      std::max(render_constants::kCandidateRadiusMin, style_.cornerRadius * render_constants::kCandidateRadiusScale), Color{ 1, 1, 1, 0 });
        }
        DrawItemContent(candidate, item, innerX, y, highlighted);
        y += item.itemH + style_.candidateSpacing;
    }
}

/// 逐项水平绘制：条目在内容高度内垂直居中，仅高亮项画高亮三层，然后画内容并推进 x。
void PreviewRenderer::DrawHorizontal(float innerX, float startY) {
    const float contentHeight = layout_.contentH;
    float x = innerX;
    for (std::size_t i = 0; i < context_.candidates.size(); i++) {
        const Candidate& candidate = context_.candidates[i];
        const ItemLayout& item = layout_.items[i];
        const float itemY = startY + (contentHeight - item.itemH) / 2.0f;
        const bool highlighted = i == (std::size_t)context_.highlighted;
        if (highlighted) DrawHighlight(x, itemY, item);
        DrawItemContent(candidate, item, x, itemY, highlighted);
        x += item.itemW + style_.candidateSpacing;
    }
}

/// 高亮三层：先画向下偏移 3、向右偏移 1 的投影，再画背景，最后沿内缩 0.75 的路径以 1.5 线宽描边。
void PreviewRenderer::DrawHighlight(float x, float y, const ItemLayout& item) {
    const float radius = style_.cornerRadius;
    const float itemRadius = std::max(render_constants::kCandidateRadiusMin, radius * render_constants::kCandidateRadiusScale);
    FillRound(canvas_.Target(), canvas_.Brush(), x + render_constants::kHighlightShadowOffsetX, y + render_constants::kHighlightShadowOffsetY, item.itemW, item.itemH, itemRadius,
              style_.hiliteCandidateShadow);
    FillRound(canvas_.Target(), canvas_.Brush(), x, y, item.itemW, item.itemH, itemRadius, style_.hiliteCandidateBack);
    StrokeRound(canvas_.Target(), canvas_.Brush(), x + render_constants::kHighlightBorderInset, y + render_constants::kHighlightBorderInset, item.itemW - render_constants::kHighlightBorderWidth, item.itemH - render_constants::kHighlightBorderWidth,
                std::max(render_constants::kCandidateRadiusMin, radius * render_constants::kCandidateRadiusScale - render_constants::kHighlightBorderRadiusInset), style_.hiliteCandidateBorder, render_constants::kHighlightBorderWidth);
}

/// 条目内文字从 x + hilitePaddingX 起排：标签（存在时 +5 DIP 间隙）→ 主文本（+5 DIP 间隙）→ 注释，
/// 三者各自在条目高度内垂直居中；高亮时用高亮配色，主文本加半粗体。
void PreviewRenderer::DrawItemContent(const Candidate& candidate, const ItemLayout& item, float x, float y,
                                      bool highlighted) {
    const float fontDip = style_.fontPoint * render_constants::kDipPerPoint;
    float cx = x + style_.hilitePaddingX;
    const float textY = y + (item.itemH - item.textH) / 2.0f;
    const float labelY = y + (item.itemH - item.labelH) / 2.0f;
    const float commentY = y + (item.itemH - item.commentH) / 2.0f;
    if (item.labelW > 0) {
        DrawTextAt(measurer_, canvas_.Target(), canvas_.Brush(), candidate.label, style_.labelFontFace,
                   style_.labelFontPoint * render_constants::kDipPerPoint, DWRITE_FONT_WEIGHT_SEMI_BOLD, cx, labelY,
                   highlighted ? style_.hiliteLabel : style_.label);
        cx += item.labelW + render_constants::kItemInnerGap;
    }
    DrawTextAt(measurer_, canvas_.Target(), canvas_.Brush(), candidate.text, style_.fontFace, fontDip,
               highlighted ? DWRITE_FONT_WEIGHT_SEMI_BOLD : DWRITE_FONT_WEIGHT_NORMAL, cx, textY,
               highlighted ? style_.hiliteCandidateText : style_.candidateText);
    cx += item.textW;
    if (item.commentW > 0) {
        cx += render_constants::kItemInnerGap;
        DrawTextAt(measurer_, canvas_.Target(), canvas_.Brush(), candidate.comment, style_.commentFontFace,
                   style_.commentFontPoint * render_constants::kDipPerPoint, DWRITE_FONT_WEIGHT_NORMAL, cx, commentY,
                   highlighted ? style_.hiliteComment : style_.comment);
    }
}

/// 页码右对齐到面板右内边距，底边对齐到面板下内边距再上移 pageH 并加 2 DIP 微调；未显示页码时直接返回。
void PreviewRenderer::DrawPageIndicator(float windowX, float windowY) {
    if (!layout_.pageShown) return;
    const std::wstring page = FormatPageText(context_.pageCurrent, context_.pageTotal);
    DrawTextAt(measurer_, canvas_.Target(), canvas_.Brush(), page, style_.commentFontFace,
               style_.commentFontPoint * render_constants::kDipPerPoint, DWRITE_FONT_WEIGHT_NORMAL,
               windowX + layout_.windowW - style_.marginX - layout_.pageW,
               windowY + layout_.windowH - style_.marginY - layout_.pageH + render_constants::kPageTextOffsetY, style_.comment);
}
