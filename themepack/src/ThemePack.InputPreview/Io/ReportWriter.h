#pragma once
#include <string>

/// 把单行报告写到 stdout；reportPath 非空时再以二进制写入 "<report>\n" 到该文件（失败时抛出异常）。
void PublishReport(const std::string& report, const std::wstring& reportPath);
