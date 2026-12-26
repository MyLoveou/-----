#pragma once
#include "JsonValue.h"
#include <cstddef>
#include <cstdint>
#include <string>

/// 递归下降 JSON 解析器；支持对象、数组、字符串（含 \uXXXX 与代理对）、数字、布尔、null 及 UTF-8 BOM。
class JsonParser {
public:
    /// 绑定待解析文本；解析期间不复制、不持有所有权，调用方保证文本生命周期覆盖 Parse。
    explicit JsonParser(const std::string& text);
    /// 解析整个文本为 JsonValue；存在尾随非空白数据或语法错误时抛出 std::runtime_error。
    JsonValue Parse();

private:
    /// 待解析的原始 JSON 文本（UTF-8 字节）。
    const std::string& text_;
    /// 当前扫描位置，字节偏移；出错时用于生成 "at byte N" 消息。
    std::size_t position_ = 0;

    /// 抛出带字节偏移的 "JSON parse error at byte N: ..." 异常。
    [[noreturn]] void Fail(const char* message) const;
    /// 跳过空格、制表、回车、换行以及任意位置出现的 UTF-8 BOM 字节序列。
    void SkipWhitespace();
    /// 解析任意 JSON 值：按首字符分派到对象/数组/字符串/布尔/null/数字。
    JsonValue ParseValue();
    /// 解析数字（整数、小数、指数），结果以 double 保存。
    JsonValue ParseNumber();
    /// 读取 4 位十六进制码元；不足 4 位或含非十六进制字符时报错。
    uint32_t ParseHex4();
    /// 解析带引号字符串并解码转义，返回 UTF-8 字节串。
    std::string ParseString();
    /// 处理反斜杠后的一个转义字符，把解码结果追加到 out。
    void ParseEscape(std::string& out);
    /// 处理 \uXXXX：高代理项紧跟 \u 低代理项时合并为单个码点，再把结果追加到 out。
    void ParseUnicodeEscape(std::string& out);
    /// 解析 [ ... ] 数组，元素保持输入顺序。
    JsonValue ParseArray();
    /// 解析 { ... } 对象；重复键以后出现的值为准（std::map 赋值语义）。
    JsonValue ParseObject();
};
