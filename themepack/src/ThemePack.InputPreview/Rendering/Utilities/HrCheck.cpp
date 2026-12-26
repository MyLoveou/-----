#include "HrCheck.h"
#include "../../Utilities/Diagnostics.h"
#include "../../Utilities/HexFormat.h"
#include <string>

/// 失败时把 HRESULT 格式化为 8 位十六进制并拼入错误消息；成功直接返回。
void CheckHr(HRESULT result, const char* what) {
    if (FAILED(result)) Fail(std::string(what) + " failed (HRESULT " + FormatHex((unsigned long)result) + ")");
}
