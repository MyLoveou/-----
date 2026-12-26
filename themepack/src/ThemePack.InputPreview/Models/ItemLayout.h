#pragma once

/// 单个候选条目的测量结果；所有长度单位为 DIP。
struct ItemLayout {
    /// 标签文本测得宽度，DIP；不显示标签时为 0。
    float labelW = 0;
    /// 标签文本测得高度，DIP；不显示标签时为 0。
    float labelH = 0;
    /// 主文本测得宽度，DIP。
    float textW = 0;
    /// 主文本测得高度，DIP。
    float textH = 0;
    /// 注释文本测得宽度，DIP；不显示注释时为 0。
    float commentW = 0;
    /// 注释文本测得高度，DIP；不显示注释时为 0。
    float commentH = 0;
    /// 标签、主文本、注释连同各自 5 DIP 内部间隙的总宽度，DIP。
    float contentW = 0;
    /// 高亮背景/条目宽度 = contentW + 2 * hilitePaddingX，DIP。
    float itemW = 0;
    /// 高亮背景/条目高度 = max(labelH, textH, commentH, 1.2*主字号DIP) + 2 * hilitePaddingY，DIP。
    float itemH = 0;
};
