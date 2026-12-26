#pragma once
#include "JsonType.h"
#include <map>
#include <string>
#include <vector>

/// 极简 JSON 值模型；只服务于本预览 harness 读取主题/上下文输入。
struct JsonValue {
    /// 当前值类型，默认 Null。
    JsonType type = JsonType::Null;
    /// type 为 Bool 时的布尔值。
    bool boolValue = false;
    /// type 为 Number 时的数值。
    double numberValue = 0.0;
    /// type 为 String 时的 UTF-8 文本。
    std::string stringValue;
    /// type 为 Array 时的元素列表（保持输入顺序）。
    std::vector<JsonValue> array;
    /// type 为 Object 时的键值表（std::map，按键字典序）。
    std::map<std::string, JsonValue> object;

    /// 在当前对象中按键查找；非对象或键不存在时返回 nullptr。
    const JsonValue* Find(const std::string& key) const;
    /// 当前值是否为字符串。
    bool IsString() const;
    /// 当前值是否为对象。
    bool IsObject() const;
    /// 当前值是否为数组。
    bool IsArray() const;
};
