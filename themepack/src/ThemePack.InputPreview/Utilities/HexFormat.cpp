#include "HexFormat.h"
#include <cstdio>

/// 把 32 位无符号值格式化为 "0x%08lX"，供 HRESULT 错误消息使用。
std::string FormatHex(unsigned long value) {
    char buffer[16];
    std::snprintf(buffer, sizeof(buffer), "0x%08lX", value);
    return buffer;
}
