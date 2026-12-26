#pragma once
#include "../Models/Color.h"
#include "JsonValue.h"
#include <string>

/// 读取字符串字段；缺失或类型不符时返回 fallback（不做其他类型转换）。
std::wstring GetJsonString(const JsonValue& root, const char* key, const std::wstring& fallback = L"");
/// 读取数字字段；缺失或类型不符时返回 fallback（数值截断为 float，与重构前一致）。
float GetJsonNumber(const JsonValue& root, const char* key, float fallback);
/// 读取布尔字段；缺失或类型不符时返回 fallback。
bool GetJsonBool(const JsonValue& root, const char* key, bool fallback);
/// 读取颜色字符串字段并解析；缺失或非字符串时返回 fallback，颜色格式非法时抛出异常。
Color GetJsonColor(const JsonValue& root, const char* key, const Color& fallback);
