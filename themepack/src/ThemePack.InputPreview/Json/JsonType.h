#pragma once

/// JSON 值类型；用于 JsonValue::type。
enum class JsonType {
    /// JSON null。
    Null,
    /// JSON true/false。
    Bool,
    /// JSON 数字（统一以 double 保存）。
    Number,
    /// JSON 字符串（保存解码后的 UTF-8 字节）。
    String,
    /// JSON 数组。
    Array,
    /// JSON 对象（键按字典序存储）。
    Object,
};
