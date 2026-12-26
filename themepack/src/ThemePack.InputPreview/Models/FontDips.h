#pragma once

/// 三类文本字号由 pt 换算得到的 DIP 值，供布局测量与绘制统一取用。
struct FontDips {
    /// 主文本/预编辑字号，DIP。
    float font = 0;
    /// 候选标签字号，DIP。
    float label = 0;
    /// 候选注释/页码字号，DIP。
    float comment = 0;
};
