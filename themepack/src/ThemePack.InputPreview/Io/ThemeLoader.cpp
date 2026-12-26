#include "ThemeLoader.h"
#include "../Json/JsonAccess.h"
#include "../Utilities/Diagnostics.h"
#include "FileIo.h"

namespace {

/// 读取 style 中的 16 个颜色字段，保持与重构前相同的字段顺序、缺省值与回退关系。
void LoadStyleColors(const JsonValue& style, Style& target) {
    target.back = GetJsonColor(style, "back_color", Color{ 0.10f, 0.13f, 0.20f, 0.95f });
    target.text = GetJsonColor(style, "text_color", Color{ 0.90f, 0.93f, 1.0f, 1.0f });
    target.preeditText = GetJsonColor(style, "preedit_text_color", target.text);
    target.border = GetJsonColor(style, "border_color", Color{ 0.35f, 0.42f, 0.58f, 0.9f });
    target.shadow = GetJsonColor(style, "shadow_color", Color{ 0.02f, 0.03f, 0.06f, 0.55f });
    target.candidateText = GetJsonColor(style, "candidate_text_color", target.text);
    target.hiliteCandidateBack = GetJsonColor(style, "hilited_candidate_back_color", Color{ 0.36f, 0.49f, 0.98f, 1.0f });
    target.hiliteCandidateText = GetJsonColor(style, "hilited_candidate_text_color", Color{ 1, 1, 1, 1 });
    target.hiliteCandidateBorder = GetJsonColor(style, "hilited_candidate_border_color", target.hiliteCandidateBack);
    target.hiliteCandidateShadow = GetJsonColor(style, "hilited_candidate_shadow_color", Color{ 0.36f, 0.49f, 0.98f, 0.35f });
    target.label = GetJsonColor(style, "label_color", Color{ 0.58f, 0.66f, 0.84f, 1.0f });
    target.hiliteLabel = GetJsonColor(style, "hilited_label_color", Color{ 1.0f, 0.96f, 0.84f, 1.0f });
    target.comment = GetJsonColor(style, "comment_text_color", Color{ 0.61f, 0.69f, 0.85f, 1.0f });
    target.hiliteComment = GetJsonColor(style, "hilited_comment_text_color", Color{ 0.92f, 0.94f, 1.0f, 1.0f });
    target.candidateBorder = GetJsonColor(style, "candidate_border_color", Color{ 0.25f, 0.32f, 0.48f, 0.3f });
    target.candidateShadow = GetJsonColor(style, "candidate_shadow_color", Color{ 0.02f, 0.03f, 0.06f, 0.15f });
}

/// 读取并夹取 16 个尺寸/间距/字号字段；顺序与重构前一致，maxWidth 依赖已验证的 minWidth。
void LoadStyleMetrics(const JsonValue& style, Style& target) {
    target.borderWidth = std::max(0.0f, GetJsonNumber(style, "border_width", 1.0f));
    target.cornerRadius = std::max(0.0f, GetJsonNumber(style, "corner_radius", 12.0f));
    target.shadowRadius = std::max(0.0f, GetJsonNumber(style, "shadow_radius", 14.0f));
    target.shadowOffsetX = GetJsonNumber(style, "shadow_offset_x", 0.0f);
    target.shadowOffsetY = GetJsonNumber(style, "shadow_offset_y", 5.0f);
    target.fontPoint = std::max(6.0f, GetJsonNumber(style, "font_point", 15.0f));
    target.labelFontPoint = std::max(6.0f, GetJsonNumber(style, "label_font_point", 10.5f));
    target.commentFontPoint = std::max(6.0f, GetJsonNumber(style, "comment_font_point", 9.5f));
    target.marginX = std::max(0.0f, GetJsonNumber(style, "margin_x", 14.0f));
    target.marginY = std::max(0.0f, GetJsonNumber(style, "margin_y", 10.0f));
    target.spacing = std::max(0.0f, GetJsonNumber(style, "spacing", 8.0f));
    target.candidateSpacing = std::max(0.0f, GetJsonNumber(style, "candidate_spacing", 4.0f));
    target.hilitePaddingX = std::max(0.0f, GetJsonNumber(style, "hilite_padding_x", 10.0f));
    target.hilitePaddingY = std::max(0.0f, GetJsonNumber(style, "hilite_padding_y", 6.0f));
    target.minWidth = std::max(80.0f, GetJsonNumber(style, "min_width", 300.0f));
    target.maxWidth = std::max(target.minWidth, GetJsonNumber(style, "max_width", 900.0f));
}

/// 读取三类字体族字段，缺省回退到与原实现相同的字体名。
void LoadStyleTypography(const JsonValue& style, Style& target) {
    target.fontFace = GetJsonString(style, "font_face", L"Microsoft YaHei UI");
    target.labelFontFace = GetJsonString(style, "label_font_face", L"Segoe UI Semibold");
    target.commentFontFace = GetJsonString(style, "comment_font_face", L"Segoe UI");
}

/// 读取 style 全部字段：颜色 → 数值 → 字体 → layout（并校验）→ 显示开关，保持原有校验顺序。
void LoadStyle(const JsonValue& style, Style& target) {
    LoadStyleColors(style, target);
    LoadStyleMetrics(style, target);
    LoadStyleTypography(style, target);
    target.layout = GetJsonString(style, "layout", L"horizontal");
    if (target.layout != L"horizontal" && target.layout != L"vertical") {
        Fail("style.layout must be horizontal or vertical");
    }
    target.showLabels = GetJsonBool(style, "show_labels", true);
    target.showComments = GetJsonBool(style, "show_comments", true);
    target.showPageIndicator = GetJsonBool(style, "show_page_indicator", true);
}

} // namespace

/// 读取主题文件：先校验根对象并取 themeId/name/preset，再要求 style 为对象并装载样式默认值与覆盖值。
ThemeDoc LoadTheme(const std::wstring& path) {
    const JsonValue root = ReadJsonFile(path);
    if (!root.IsObject()) Fail("theme: root must be an object");
    ThemeDoc theme;
    theme.themeId = GetJsonString(root, "themeId", L"dev.themepack.s1.unknown");
    theme.name = GetJsonString(root, "name", L"Unnamed");
    theme.preset = GetJsonString(root, "preset", L"dark");
    const JsonValue* styleValue = root.Find("style");
    if (!styleValue || !styleValue->IsObject()) Fail("theme: missing style object");
    LoadStyle(*styleValue, theme.style);
    return theme;
}
