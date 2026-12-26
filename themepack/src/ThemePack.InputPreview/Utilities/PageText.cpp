#include "PageText.h"

/// 用 std::to_wstring 拼接 "current / total"，保持与原始页码文本完全一致。
std::wstring FormatPageText(int current, int total) {
    return std::to_wstring(current) + L" / " + std::to_wstring(total);
}
