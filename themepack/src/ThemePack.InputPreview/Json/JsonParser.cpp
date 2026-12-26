#include "JsonParser.h"
#include "../Utilities/TextEncoding.h"
#include <cstdlib>
#include <stdexcept>

/// 绑定待解析文本；不复制文本，解析期间只读。
JsonParser::JsonParser(const std::string& text) : text_(text) {
}

/// 解析整个输入：跳过首尾空白与 BOM，要求消费完全部字节，否则报 "trailing data"。
JsonValue JsonParser::Parse() {
    SkipWhitespace();
    JsonValue value = ParseValue();
    SkipWhitespace();
    if (position_ != text_.size()) Fail("trailing data");
    return value;
}

/// 以 "JSON parse error at byte <position>: <message>" 格式抛出 std::runtime_error。
[[noreturn]] void JsonParser::Fail(const char* message) const {
    throw std::runtime_error(std::string("JSON parse error at byte ") + std::to_string(position_) + ": " + message);
}

/// 跳过 JSON 空白（空格/制表/回车/换行）与 UTF-8 BOM（EF BB BF，任意位置均跳过）。
void JsonParser::SkipWhitespace() {
    while (position_ < text_.size()) {
        const char c = text_[position_];
        if (c == ' ' || c == '\t' || c == '\r' || c == '\n') {
            position_++;
        } else if (position_ + 3 <= text_.size() && (unsigned char)text_[position_] == 0xEF
                   && (unsigned char)text_[position_ + 1] == 0xBB && (unsigned char)text_[position_ + 2] == 0xBF) {
            position_ += 3;
        } else {
            break;
        }
    }
}

/// 按首字符分派 JSON 值类型；布尔/null 必须完整匹配字面量，否则报 "unexpected character"。
JsonValue JsonParser::ParseValue() {
    SkipWhitespace();
    if (position_ >= text_.size()) Fail("unexpected end");
    const char c = text_[position_];
    switch (c) {
        case '{': return ParseObject();
        case '[': return ParseArray();
        case '"': { JsonValue value; value.type = JsonType::String; value.stringValue = ParseString(); return value; }
        case 't': if (text_.compare(position_, 4, "true") == 0) { position_ += 4; JsonValue value; value.type = JsonType::Bool; value.boolValue = true; return value; } break;
        case 'f': if (text_.compare(position_, 5, "false") == 0) { position_ += 5; JsonValue value; value.type = JsonType::Bool; value.boolValue = false; return value; } break;
        case 'n': if (text_.compare(position_, 4, "null") == 0) { position_ += 4; return JsonValue(); } break;
        default: break;
    }
    if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
    Fail("unexpected character");
}

/// 扫描并解析一个 JSON 数字（可选负号、整数、小数、指数），交给 std::strtod 转为 double。
JsonValue JsonParser::ParseNumber() {
    const std::size_t start = position_;
    if (text_[position_] == '-') position_++;
    while (position_ < text_.size() && text_[position_] >= '0' && text_[position_] <= '9') position_++;
    if (position_ < text_.size() && text_[position_] == '.') {
        position_++;
        while (position_ < text_.size() && text_[position_] >= '0' && text_[position_] <= '9') position_++;
    }
    if (position_ < text_.size() && (text_[position_] == 'e' || text_[position_] == 'E')) {
        position_++;
        if (position_ < text_.size() && (text_[position_] == '+' || text_[position_] == '-')) position_++;
        while (position_ < text_.size() && text_[position_] >= '0' && text_[position_] <= '9') position_++;
    }
    const std::string number = text_.substr(start, position_ - start);
    JsonValue value;
    value.type = JsonType::Number;
    value.numberValue = std::strtod(number.c_str(), nullptr);
    return value;
}

/// 读取 4 位十六进制数字并返回其数值；不足 4 位或遇到非十六进制字符时报错。
uint32_t JsonParser::ParseHex4() {
    if (position_ + 4 > text_.size()) Fail("bad \\u escape");
    uint32_t value = 0;
    for (int i = 0; i < 4; i++) {
        const char c = text_[position_++];
        value <<= 4;
        if (c >= '0' && c <= '9') value |= (uint32_t)(c - '0');
        else if (c >= 'a' && c <= 'f') value |= (uint32_t)(c - 'a' + 10);
        else if (c >= 'A' && c <= 'F') value |= (uint32_t)(c - 'A' + 10);
        else Fail("bad hex digit");
    }
    return value;
}

/// 解析带引号字符串；遇到反斜杠时交给 ParseEscape，未闭合引号报 "unterminated string"。
std::string JsonParser::ParseString() {
    if (text_[position_] != '"') Fail("expected quote");
    position_++;
    std::string out;
    while (position_ < text_.size()) {
        const unsigned char c = (unsigned char)text_[position_++];
        if (c == '"') return out;
        if (c == '\\') {
            ParseEscape(out);
            continue;
        }
        out.push_back((char)c);
    }
    Fail("unterminated string");
}

/// 解码单个转义字符（\" \\ \/ \b \f \n \r \t \uXXXX）；未知转义报 "unknown escape"。
void JsonParser::ParseEscape(std::string& out) {
    if (position_ >= text_.size()) Fail("bad escape");
    const char escape = text_[position_++];
    switch (escape) {
        case '"': out.push_back('"'); return;
        case '\\': out.push_back('\\'); return;
        case '/': out.push_back('/'); return;
        case 'b': out.push_back('\b'); return;
        case 'f': out.push_back('\f'); return;
        case 'n': out.push_back('\n'); return;
        case 'r': out.push_back('\r'); return;
        case 't': out.push_back('\t'); return;
        case 'u': ParseUnicodeEscape(out); return;
        default: Fail("unknown escape");
    }
}

/// 解码 \uXXXX：仅当高代理项（D800-DBFF）后紧跟 \u 低代理项（DC00-DFFF）时合并为单码点；
/// 其他情况按原始码元输出 UTF-8（保留重构前对孤立/非法代理项的行为）。
void JsonParser::ParseUnicodeEscape(std::string& out) {
    uint32_t codePoint = ParseHex4();
    const bool highSurrogate = codePoint >= 0xD800 && codePoint <= 0xDBFF;
    const bool hasSecondEscape = position_ + 6 <= text_.size() && text_[position_] == '\\' && text_[position_ + 1] == 'u';
    if (!highSurrogate || !hasSecondEscape) {
        AppendUtf8(out, codePoint);
        return;
    }
    position_ += 2;
    const uint32_t low = ParseHex4();
    if (low >= 0xDC00 && low <= 0xDFFF) {
        codePoint = 0x10000 + ((codePoint - 0xD800) << 10) + (low - 0xDC00);
    }
    AppendUtf8(out, codePoint);
}

/// 解析数组：消费 '['、可选的空数组、逗号分隔元素与 ']'；缺逗号或未闭合时报错。
JsonValue JsonParser::ParseArray() {
    position_++;
    JsonValue value;
    value.type = JsonType::Array;
    SkipWhitespace();
    if (position_ < text_.size() && text_[position_] == ']') {
        position_++;
        return value;
    }
    while (true) {
        value.array.push_back(ParseValue());
        SkipWhitespace();
        if (position_ >= text_.size()) Fail("unterminated array");
        if (text_[position_] == ']') {
            position_++;
            return value;
        }
        if (text_[position_] != ',') Fail("expected comma in array");
        position_++;
    }
}

/// 解析对象：消费 '{'、可选的空对象、逗号分隔的 "key": value 与 '}'；后出现的重复键覆盖先前的值。
JsonValue JsonParser::ParseObject() {
    position_++;
    JsonValue value;
    value.type = JsonType::Object;
    SkipWhitespace();
    if (position_ < text_.size() && text_[position_] == '}') {
        position_++;
        return value;
    }
    while (true) {
        SkipWhitespace();
        if (position_ >= text_.size() || text_[position_] != '"') Fail("expected object key");
        const std::string key = ParseString();
        SkipWhitespace();
        if (position_ >= text_.size() || text_[position_] != ':') Fail("expected colon");
        position_++;
        value.object[key] = ParseValue();
        SkipWhitespace();
        if (position_ >= text_.size()) Fail("unterminated object");
        if (text_[position_] == '}') {
            position_++;
            return value;
        }
        if (text_[position_] != ',') Fail("expected comma in object");
        position_++;
    }
}
