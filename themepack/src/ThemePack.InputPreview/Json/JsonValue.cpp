#include "JsonValue.h"

/// 仅在当前值为对象时于 object 表中查找键，找不到或类型不符返回 nullptr。
const JsonValue* JsonValue::Find(const std::string& key) const {
    if (type != JsonType::Object) return nullptr;
    const auto it = object.find(key);
    return it == object.end() ? nullptr : &it->second;
}

/// 返回 type 是否为 String。
bool JsonValue::IsString() const {
    return type == JsonType::String;
}

/// 返回 type 是否为 Object。
bool JsonValue::IsObject() const {
    return type == JsonType::Object;
}

/// 返回 type 是否为 Array。
bool JsonValue::IsArray() const {
    return type == JsonType::Array;
}
