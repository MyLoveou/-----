#pragma once
#include "../Models/ItemLayout.h"
#include <vector>

/// 一次预览的完整几何布局；所有长度单位为 DIP，画布外层再叠加 shadowPad。
struct PreviewLayout {
    /// 面板宽度，DIP（不含阴影留白），夹在 [minWidth, maxWidth]。
    float windowW = 0;
    /// 面板高度，DIP（不含阴影留白）。
    float windowH = 0;
    /// 四周阴影/抗锯齿留白，DIP，用于扩画布并把面板定位到 (shadowPad, shadowPad)。
    float shadowPad = 0;
    /// 预编辑文本测得宽度，DIP；无预编辑时为 0。
    float preeditW = 0;
    /// 预编辑行高度，DIP；至少 1.2 * 主字号 DIP。
    float preeditH = 0;
    /// 每个候选条目的布局，顺序与 Context::candidates 一致。
    std::vector<ItemLayout> items;
    /// 候选区域总宽，DIP：垂直布局取最宽条目，水平布局为条目宽加间距之和。
    float contentW = 0;
    /// 候选区域总高，DIP：垂直布局为条目高加间距之和，水平布局取最高条目。
    float contentH = 0;
    /// 页码文本测得宽度，DIP；不显示页码时为 0。
    float pageW = 0;
    /// 页码行占用高度（含 4 DIP 间距），DIP；不显示页码时为 0。
    float pageH = 0;
    /// 是否绘制右下角页码：showPageIndicator 为真且 pageTotal > 1。
    bool pageShown = false;
};
