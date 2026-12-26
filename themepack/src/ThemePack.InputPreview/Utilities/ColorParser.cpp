#include "ColorParser.h"
#include "Diagnostics.h"
#include <sstream>
#include <vector>

namespace {

/// 统一构造颜色解析错误消息："bad color for <key>: <raw><detail>"。
[[noreturn]] void FailColor(const char* key, const std::string& raw, const std::string& detail = std::string()) {
    Fail(std::string("bad color for ") + key + ": " + raw + detail);
}

/// 解析 rgb(...)/rgba(...) 函数式颜色；通道用逗号分隔，3 或 4 个 0..255 整数，alpha 缺省 1。
Color ParseFunctionalColor(const std::string& raw, const char* key) {
    const auto left = raw.find('(');
    const auto right = raw.find(')');
    if (left == std::string::npos || right == std::string::npos) FailColor(key, raw);
    const std::string inner = raw.substr(left + 1, right - left - 1);
    std::vector<int> channels;
    std::stringstream stream(inner);
    std::string token;
    while (std::getline(stream, token, ',')) {
        try {
            channels.push_back(std::stoi(token));
        } catch (...) {
            FailColor(key, raw);
        }
    }
    if (channels.size() != 3 && channels.size() != 4) FailColor(key, raw);
    return Color{ (float)channels[0] / 255.0f, (float)channels[1] / 255.0f, (float)channels[2] / 255.0f,
                  channels.size() == 4 ? (float)channels[3] / 255.0f : 1.0f };
}

} // namespace

/// 解析 hex（#RRGGBB / #AARRGGBB / 0x...）或 rgb()/rgba() 颜色；无法识别时抛出带 key 的错误。
Color ParseColor(const std::string& raw, const char* key) {
    if (raw.rfind("rgba(", 0) == 0 || raw.rfind("rgb(", 0) == 0) return ParseFunctionalColor(raw, key);
    std::string hex = raw;
    if (hex.rfind("#", 0) == 0) hex = hex.substr(1);
    else if (hex.rfind("0x", 0) == 0 || hex.rfind("0X", 0) == 0) hex = hex.substr(2);
    else FailColor(key, raw);
    if (hex.size() == 6) hex = "FF" + hex; // RRGGBB -> AARRGGBB
    if (hex.size() != 8) FailColor(key, raw, " (expect #RRGGBB or #AARRGGBB)");
    unsigned long value = 0;
    try {
        value = std::stoul(hex, nullptr, 16);
    } catch (...) {
        FailColor(key, raw);
    }
    return Color{ (float)((value >> 16) & 0xFF) / 255.0f, (float)((value >> 8) & 0xFF) / 255.0f,
                  (float)(value & 0xFF) / 255.0f, (float)((value >> 24) & 0xFF) / 255.0f };
}
