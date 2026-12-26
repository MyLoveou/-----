#pragma once
#include <string>

/// 一个候选词条目；字段来自 Context JSON 的 candidates[] 元素。
struct Candidate {
    /// 候选序号标签（如 "1."），为空表示不显示标签。
    std::wstring label;
    /// 候选主文本，按当前高亮状态以常规/半粗体绘制。
    std::wstring text;
    /// 候选注释/辅助说明，可为空。
    std::wstring comment;
};
