#pragma once
#include "../Utilities/Win32Headers.h"
#include <wincodec.h>
#include <string>

/// 通过 WIC 把 32bppBGRA 位图编码为 PNG 文件；自动创建输出父目录，出错时抛出带步骤名的 HRESULT 错误。
void EncodePng(IWICImagingFactory* wic, IWICBitmap* bitmap, UINT width, UINT height, const std::wstring& outPath);
