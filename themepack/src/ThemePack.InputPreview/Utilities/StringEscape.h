#pragma once
#include <string>

/// 仅转义反斜杠与双引号，生成可嵌入报告 JSON 字符串字面量的文本；与重构前 out 字段的转义规则一致。
std::string EscapeJsonString(const std::string& text);
