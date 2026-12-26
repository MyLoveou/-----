#pragma once
#include "../Models/Context.h"
#include "../Models/PreviewLayout.h"
#include "../Models/Style.h"

class PreviewCanvas;
struct TextMeasurer;

/// 把已测量的布局绘制到 PreviewCanvas：阴影、面板、预编辑、候选（水平/垂直）与页码。
class PreviewRenderer {
public:
    /// 绑定本次渲染所需对象；不复制数据，调用方保证它们的生命周期覆盖 Draw。
    PreviewRenderer(TextMeasurer& measurer, PreviewCanvas& canvas, const Style& style, const Context& context,
                    const PreviewLayout& layout);
    /// 按固定顺序绘制阴影、面板、预编辑、候选与页码；不含 BeginDraw/EndDraw 与 PNG 编码。
    void Draw();

private:
    /// 在面板外缘叠加 4 层圆角矩形近似软阴影（D2D 1.0 无模糊，与重构前算法一致）。
    void DrawShadow(float windowX, float windowY);
    /// 绘制面板背景与可选描边。
    void DrawPanel(float windowX, float windowY);
    /// 绘制预编辑行；返回候选区域起始 Y（无预编辑时为 startY）。
    float DrawPreedit(float innerX, float startY);
    /// 按 style.layout 分派到垂直或水平候选绘制。
    void DrawCandidates(float innerX, float startY);
    /// 垂直布局：逐行绘制候选，高亮项带阴影/背景/描边，非高亮项保留透明底层矩形。
    void DrawVertical(float innerX, float startY);
    /// 水平布局：逐项绘制候选，仅高亮项带阴影/背景/描边。
    void DrawHorizontal(float innerX, float startY);
    /// 绘制高亮候选的投影、背景与描边三层圆角矩形。
    void DrawHighlight(float x, float y, const ItemLayout& item);
    /// 绘制单个候选的标签、主文本与注释，按高亮状态选择颜色与字重。
    void DrawItemContent(const Candidate& candidate, const ItemLayout& item, float x, float y, bool highlighted);
    /// 在面板右下角绘制页码 "current / total"（仅 layout.pageShown 为真时）。
    void DrawPageIndicator(float windowX, float windowY);

    /// 文本测量与文本格式工厂，用于创建格式/布局并测量文本。
    TextMeasurer& measurer_;
    /// 目标画布，提供渲染目标与画刷。
    PreviewCanvas& canvas_;
    /// 本次渲染的样式（颜色、字号、间距、圆角等）。
    const Style& style_;
    /// 本次渲染的上下文（预编辑、候选、高亮索引、页码）。
    const Context& context_;
    /// 已计算好的窗口、条目与页码布局。
    const PreviewLayout& layout_;
};
