#pragma once

/// 1 pt = 96/72 DIP；把样式中的 pt 字号换算为 DirectWrite 的 DIP 字号。
inline constexpr float kDipPerPoint = 96.0f / 72.0f;
