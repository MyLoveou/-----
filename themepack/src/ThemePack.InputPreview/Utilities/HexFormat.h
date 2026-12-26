#pragma once
#include <string>

/// 把 HRESULT 等 32 位无符号值格式化为 "0x" + 8 位大写十六进制（如 0x80070005）。
std::string FormatHex(unsigned long value);
