#include "FileIo.h"
#include "../Json/JsonParser.h"
#include "../Utilities/Diagnostics.h"
#include "../Utilities/TextEncoding.h"
#include <filesystem>
#include <fstream>
#include <sstream>

/// 以 std::ios::binary 打开并读取整个文件到字符串；打开失败抛出带 UTF-8 路径的错误。
std::string ReadUtf8File(const std::wstring& path) {
    std::ifstream input(std::filesystem::path(path), std::ios::binary);
    if (!input) Fail("cannot open input file: " + WideToUtf8(path));
    std::ostringstream buffer;
    buffer << input.rdbuf();
    return buffer.str();
}

/// 读取文件内容后交给 JsonParser；解析失败时异常消息来自 JsonParser（含字节偏移）。
JsonValue ReadJsonFile(const std::wstring& path) {
    const std::string text = ReadUtf8File(path);
    return JsonParser(text).Parse();
}
