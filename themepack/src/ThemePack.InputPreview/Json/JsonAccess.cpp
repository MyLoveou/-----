#include "JsonAccess.h"
#include "../Utilities/ColorParser.h"
#include "../Utilities/TextEncoding.h"

/// 仅在字段存在且为 String 时转成宽字符串，否则返回 fallback。
std::wstring GetJsonString(const JsonValue& root, const char* key, const std::wstring& fallback) {
    const JsonValue* value = root.Find(key);
    if (!value || !value->IsString()) return fallback;
    return Utf8ToWide(value->stringValue);
}

/// 仅在字段存在且为 Number 时转成 float，否则返回 fallback。
float GetJsonNumber(const JsonValue& root, const char* key, float fallback) {
    const JsonValue* value = root.Find(key);
    if (!value || value->type != JsonType::Number) return fallback;
    return (float)value->numberValue;
}

/// 仅在字段存在且为 Bool 时返回其值，否则返回 fallback。
bool GetJsonBool(const JsonValue& root, const char* key, bool fallback) {
    const JsonValue* value = root.Find(key);
    if (!value || value->type != JsonType::Bool) return fallback;
    return value->boolValue;
}

/// 仅在字段存在且为 String 时调用 ParseColor，否则返回 fallback；ParseColor 失败会抛出带键名的错误。
Color GetJsonColor(const JsonValue& root, const char* key, const Color& fallback) {
    const JsonValue* value = root.Find(key);
    if (!value || !value->IsString()) return fallback;
    return ParseColor(value->stringValue, key);
}
