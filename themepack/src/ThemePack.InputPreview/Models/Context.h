#pragma once
#include "../Models/Candidate.h"
#include <string>
#include <vector>

/// 一次预览的候选上下文；字段来自 Context JSON，渲染后也会写入报告。
struct Context {
    /// 场景名称，写入报告 context 字段（默认 "unnamed"）。
    std::wstring name;
    /// 预编辑文本，可为空；非空时在候选上方绘制一行。
    std::wstring preedit;
    /// 当前高亮候选的 0 基索引；加载时夹取到 [0, candidates.size()-1]。
    int highlighted = 0;
    /// 当前页码（page.current，默认 1）。
    int pageCurrent = 1;
    /// 总页数（page.total，默认 1，且加载后不小于 1）。
    int pageTotal = 1;
    /// 是否处于 ASCII 模式（status.ascii_mode，默认 false），仅写入报告。
    bool asciiMode = false;
    /// 是否处于全角模式（status.full_shape，默认 false），仅写入报告。
    bool fullShape = false;
    /// 候选列表，至少一项；顺序即绘制顺序。
    std::vector<Candidate> candidates;
};
