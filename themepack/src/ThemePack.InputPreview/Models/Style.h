#pragma once
#include "../Models/Color.h"
#include <string>

/// 候选窗样式；字段与 Weasel 风格 JSON 的 style 对象一一对应，默认值即缺省回退值。
struct Style {
    /// 面板背景色，对应 style.back_color。
    Color back;
    /// 主文本颜色，对应 style.text_color；也是预编辑和候选文本的缺省回退色。
    Color text;
    /// 预编辑（preedit）文本颜色，对应 style.preedit_text_color。
    Color preeditText;
    /// 面板描边颜色，对应 style.border_color。
    Color border;
    /// 面板外阴影颜色，其 alpha 决定阴影强度，对应 style.shadow_color。
    Color shadow;
    /// 非高亮候选主文本颜色，对应 style.candidate_text_color。
    Color candidateText;
    /// 高亮候选背景色，对应 style.hilited_candidate_back_color。
    Color hiliteCandidateBack;
    /// 高亮候选主文本颜色，对应 style.hilited_candidate_text_color。
    Color hiliteCandidateText;
    /// 高亮候选描边颜色，对应 style.hilited_candidate_border_color。
    Color hiliteCandidateBorder;
    /// 高亮候选下方投影颜色，对应 style.hilited_candidate_shadow_color。
    Color hiliteCandidateShadow;
    /// 普通候选标签颜色，对应 style.label_color。
    Color label;
    /// 高亮候选标签颜色，对应 style.hilited_label_color。
    Color hiliteLabel;
    /// 普通候选注释颜色，对应 style.comment_text_color。
    Color comment;
    /// 高亮候选注释颜色，对应 style.hilited_comment_text_color。
    Color hiliteComment;
    /// 普通候选底层矩形颜色，对应 style.candidate_border_color；当前绘制路径保留但未使用。
    Color candidateBorder;
    /// 普通候选投影颜色，对应 style.candidate_shadow_color；当前绘制路径保留但未使用。
    Color candidateShadow;
    /// 面板描边宽度，DIP；0 表示不描边（border_width，默认 1）。
    float borderWidth = 1.0f;
    /// 面板圆角半径，DIP（corner_radius，默认 12）。
    float cornerRadius = 12.0f;
    /// 阴影扩散半径，DIP，仅参与计算画布留白（shadow_radius，默认 14）。
    float shadowRadius = 14.0f;
    /// 阴影相对面板的 X 偏移，DIP（shadow_offset_x，默认 0）。
    float shadowOffsetX = 0.0f;
    /// 阴影相对面板的 Y 偏移，DIP（shadow_offset_y，默认 5）。
    float shadowOffsetY = 5.0f;
    /// 主文本字号，pt（font_point，默认 15）。
    float fontPoint = 15.0f;
    /// 候选标签字号，pt（label_font_point，默认 10.5）。
    float labelFontPoint = 10.5f;
    /// 候选注释字号，pt（comment_font_point，默认 9.5）。
    float commentFontPoint = 9.5f;
    /// 面板左右内边距，DIP（margin_x，默认 14）。
    float marginX = 14.0f;
    /// 面板上下内边距，DIP（margin_y，默认 10）。
    float marginY = 10.0f;
    /// 预编辑行与候选区域之间的垂直间距，DIP（spacing，默认 8）。
    float spacing = 8.0f;
    /// 相邻候选条目之间的间距，DIP（candidate_spacing，默认 4）。
    float candidateSpacing = 4.0f;
    /// 高亮候选背景的左右内边距，DIP（hilite_padding_x，默认 10）。
    float hilitePaddingX = 10.0f;
    /// 高亮候选背景的上下内边距，DIP（hilite_padding_y，默认 6）。
    float hilitePaddingY = 6.0f;
    /// 面板最小宽度，DIP（min_width，默认 300，下限 80）。
    float minWidth = 300.0f;
    /// 面板最大宽度，DIP（max_width，默认 900，且不小于 minWidth）。
    float maxWidth = 900.0f;
    /// 主文本/预编辑字体族（font_face，默认 "Microsoft YaHei UI"）。
    std::wstring fontFace = L"Microsoft YaHei UI";
    /// 候选标签字体族（label_font_face，默认 "Segoe UI Semibold"）。
    std::wstring labelFontFace = L"Segoe UI Semibold";
    /// 候选注释/页码字体族（comment_font_face，默认 "Segoe UI"）。
    std::wstring commentFontFace = L"Segoe UI";
    /// 候选排列方向："horizontal" 或 "vertical"（layout，默认 "horizontal"）。
    std::wstring layout = L"horizontal";
    /// 是否显示候选标签（show_labels，默认 true）。
    bool showLabels = true;
    /// 是否显示候选注释（show_comments，默认 true）。
    bool showComments = true;
    /// 是否在 pageTotal>1 时显示页码（show_page_indicator，默认 true）。
    bool showPageIndicator = true;
};
