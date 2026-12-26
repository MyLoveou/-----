#pragma once

/// 渲染与布局共用的固定标量常量；所有影响像素输出的魔法数字集中在此，模型字段默认值仍留在 Style。
/// 单位：DIP（96 DPI 逻辑像素）或 pt，注释逐项标明；修改常量必须重跑 S1 预览像素回归。
namespace render_constants {

/// 1 pt = 96/72 DIP；字号从 pt 转 DIP 的统一系数。
inline constexpr float kDipPerPoint = 96.0f / 72.0f;

/// 候选条目内标签/主文本/注释之间的水平间隙（DIP）。
inline constexpr float kItemInnerGap = 5.0f;

/// 候选高亮/底层圆角相对面板圆角的最小下限（DIP）。
inline constexpr float kCandidateRadiusMin = 4.0f;

/// 候选条目圆角相对面板圆角的缩放系数。
inline constexpr float kCandidateRadiusScale = 0.55f;

/// 高亮投影相对条目的右偏移（DIP）。
inline constexpr float kHighlightShadowOffsetX = 1.0f;

/// 高亮投影相对条目的下偏移（DIP）。
inline constexpr float kHighlightShadowOffsetY = 3.0f;

/// 高亮描边内缩量（DIP）。
inline constexpr float kHighlightBorderInset = 0.75f;

/// 高亮描边线宽（DIP）。
inline constexpr float kHighlightBorderWidth = 1.5f;

/// 高亮描边路径圆角相对面板圆角缩小时额外减去的半径（DIP）。
inline constexpr float kHighlightBorderRadiusInset = 1.0f;

/// 面板外阴影从最外层到最内层的层数。
inline constexpr int kShadowLayerCount = 4;

/// 每一层阴影向外扩散的步长（DIP）。
inline constexpr float kShadowInflatePerLayer = 2.4f;

/// 最内层（layer==1）阴影的 alpha 权重。
inline constexpr float kShadowBaseAlpha = 0.34f;

/// 其余外层阴影的 alpha 权重。
inline constexpr float kShadowOuterAlpha = 0.10f;

/// 每层阴影框相对面板圆角的放大系数。
inline constexpr float kShadowCornerInflateFactor = 0.6f;

/// 阴影各层相对 style.shadowOffsetY 额外下移的微调（DIP）。
inline constexpr float kShadowLayerDownOffset = 1.0f;

/// shadowPad 计算时在阴影外扩量之外额外保留的画布边距（DIP），左右上下各一份。
inline constexpr float kShadowCanvasMargin = 2.0f;

/// 页码行测量高度的基础补偿（DIP）。
inline constexpr float kPageHeightExtra = 4.0f;

/// 页码文本 y 坐标相对布局位置的微调（DIP）。
inline constexpr float kPageTextOffsetY = 2.0f;

}  // namespace render_constants
