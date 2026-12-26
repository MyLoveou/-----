#pragma once
#include <string>

/// 生成页码文本 "current / total"（如 "1 / 2"）；布局测量与绘制共用同一格式。
std::wstring FormatPageText(int current, int total);
