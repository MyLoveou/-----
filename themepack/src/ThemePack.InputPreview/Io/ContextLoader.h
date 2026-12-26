#pragma once
#include "../Models/Context.h"
#include <string>

/// 读取上下文 JSON：解析名称、预编辑、页码、状态与候选列表，并夹取高亮索引、修正总页数。
Context LoadContext(const std::wstring& path);
