#include "TextEncoding.h"
#include "Win32Headers.h"

/// 把 UTF-8 字节串转为 UTF-16 宽字符串；空串返回空串。
std::wstring Utf8ToWide(const std::string& utf8) {
    if (utf8.empty()) return L"";
    const int length = MultiByteToWideChar(CP_UTF8, 0, utf8.data(), (int)utf8.size(), nullptr, 0);
    std::wstring out(length, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, utf8.data(), (int)utf8.size(), &out[0], length);
    return out;
}

/// 把 UTF-16 宽字符串转为 UTF-8 字节串；空串返回空串。
std::string WideToUtf8(const std::wstring& wide) {
    if (wide.empty()) return "";
    const int length = WideCharToMultiByte(CP_UTF8, 0, wide.data(), (int)wide.size(), nullptr, 0, nullptr, nullptr);
    std::string out(length, '\0');
    WideCharToMultiByte(CP_UTF8, 0, wide.data(), (int)wide.size(), &out[0], length, nullptr, nullptr);
    return out;
}

/// 把单个 Unicode 码点按 UTF-8 编码追加到 out；支持 1..4 字节编码。
void AppendUtf8(std::string& out, uint32_t codePoint) {
    if (codePoint <= 0x7F) {
        out.push_back((char)codePoint);
    } else if (codePoint <= 0x7FF) {
        out.push_back((char)(0xC0 | (codePoint >> 6)));
        out.push_back((char)(0x80 | (codePoint & 0x3F)));
    } else if (codePoint <= 0xFFFF) {
        out.push_back((char)(0xE0 | (codePoint >> 12)));
        out.push_back((char)(0x80 | ((codePoint >> 6) & 0x3F)));
        out.push_back((char)(0x80 | (codePoint & 0x3F)));
    } else {
        out.push_back((char)(0xF0 | (codePoint >> 18)));
        out.push_back((char)(0x80 | ((codePoint >> 12) & 0x3F)));
        out.push_back((char)(0x80 | ((codePoint >> 6) & 0x3F)));
        out.push_back((char)(0x80 | (codePoint & 0x3F)));
    }
}
