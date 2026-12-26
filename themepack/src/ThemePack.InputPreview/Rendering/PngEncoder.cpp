#include "PngEncoder.h"
#include "Utilities/HrCheck.h"
#include <filesystem>
#include <wrl/client.h>

/// 创建父目录与 WIC 文件流，依次创建 PNG 编码器/帧、设置尺寸与像素格式、写入位图并提交；步骤名与重构前一致。
void EncodePng(IWICImagingFactory* wic, IWICBitmap* bitmap, UINT width, UINT height, const std::wstring& outPath) {
    const std::filesystem::path outputPath(outPath);
    if (outputPath.has_parent_path()) std::filesystem::create_directories(outputPath.parent_path());
    Microsoft::WRL::ComPtr<IWICStream> stream;
    CheckHr(wic->CreateStream(stream.GetAddressOf()), "WIC CreateStream");
    CheckHr(stream->InitializeFromFilename(outPath.c_str(), GENERIC_WRITE), "WIC stream init");
    Microsoft::WRL::ComPtr<IWICBitmapEncoder> encoder;
    CheckHr(wic->CreateEncoder(GUID_ContainerFormatPng, nullptr, encoder.GetAddressOf()), "WIC CreateEncoder");
    CheckHr(encoder->Initialize(stream.Get(), WICBitmapEncoderNoCache), "WIC encoder init");
    Microsoft::WRL::ComPtr<IWICBitmapFrameEncode> frame;
    CheckHr(encoder->CreateNewFrame(frame.GetAddressOf(), nullptr), "WIC CreateNewFrame");
    CheckHr(frame->Initialize(nullptr), "WIC frame init");
    CheckHr(frame->SetSize(width, height), "WIC SetSize");
    WICPixelFormatGUID pixelFormat = GUID_WICPixelFormat32bppBGRA;
    CheckHr(frame->SetPixelFormat(&pixelFormat), "WIC SetPixelFormat");
    CheckHr(frame->WriteSource(bitmap, nullptr), "WIC WriteSource");
    CheckHr(frame->Commit(), "WIC frame commit");
    CheckHr(encoder->Commit(), "WIC encoder commit");
}
