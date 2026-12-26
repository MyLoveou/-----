#include "StringEscape.h"

/// 在反斜杠与双引号前补一个反斜杠；其余字符原样输出。
std::string EscapeJsonString(const std::string& text) {
    std::string escaped;
    for (char c : text) {
        if (c == '\\' || c == '"') escaped.push_back('\\');
        escaped.push_back(c);
    }
    return escaped;
}
