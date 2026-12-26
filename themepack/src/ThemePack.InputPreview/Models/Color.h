#pragma once

/// 以 sRGB 0..1 浮点通道表示的颜色（不带预乘）；a=1 为不透明。
struct Color {
    /// 红色通道，sRGB，范围 0..1。
    float r = 0;
    /// 绿色通道，sRGB，范围 0..1。
    float g = 0;
    /// 蓝色通道，sRGB，范围 0..1。
    float b = 0;
    /// 透明度通道，0 为全透明、1 为不透明。
    float a = 1;
};
