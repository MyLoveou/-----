#pragma once
#include "../Models/Context.h"
#include "../Models/PreviewLayout.h"
#include "../Models/Style.h"
#include "TextMeasurer.h"

/// 测量预编辑、候选与页码文本并计算面板/阴影留白布局；不修改样式与上下文。
PreviewLayout ComputePreviewLayout(TextMeasurer& measurer, const Style& style, const Context& context);
