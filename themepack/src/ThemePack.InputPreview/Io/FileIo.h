#pragma once
#include "../Json/JsonValue.h"
#include <string>

/// 以二进制方式读取整个 UTF-8 文件；打不开时抛出 "cannot open input file: <path>"。
std::string ReadUtf8File(const std::wstring& path);
/// 读取 UTF-8 文件并解析为 JsonValue；文件错误或 JSON 语法错误均抛出 std::runtime_error。
JsonValue ReadJsonFile(const std::wstring& path);
