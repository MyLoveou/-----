#pragma once
#include <cstdint>
#include <string>

/// 把 UTF-8 字节串转为 UTF-16 宽字符串；空串返回空串。
std::wstring Utf8ToWide(const std::string& utf8);
/// 把 UTF-16 宽字符串转为 UTF-8 字节串；空串返回空串。
std::string WideToUtf8(const std::wstring& wide);
/// 把单个 Unicode 码点按 UTF-8 编码追加到 out（JSON \u 转义解码使用）。
void AppendUtf8(std::string& out, uint32_t codePoint);
