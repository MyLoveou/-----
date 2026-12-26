#pragma once
#include "../Models/Color.h"
#include <string>

/// 解析颜色字符串为 sRGB 0..1 通道；支持 #RRGGBB、#AARRGGBB、0xRRGGBB、0xAARRGGBB、
/// rgb(r,g,b) 与 rgba(r,g,b,a)（通道为 0..255 整数）。解析失败抛出 std::runtime_error，
/// 消息包含 key 与原始值。
Color ParseColor(const std::string& raw, const char* key);
