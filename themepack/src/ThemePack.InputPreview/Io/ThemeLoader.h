#pragma once
#include "../Models/ThemeDoc.h"
#include <string>

/// 读取主题 JSON：解析元数据与 style 全部字段（含未参与绘制的保留字段），失败时抛出带上下文的错误。
ThemeDoc LoadTheme(const std::wstring& path);
