#include "ReportWriter.h"
#include "../Utilities/Diagnostics.h"
#include "../Utilities/TextEncoding.h"
#include <cstdio>
#include <filesystem>
#include <fstream>

/// 先 fwrite 报告正文与换行到 stdout，再在 reportPath 非空时写入文件；文件打不开报 "cannot write report: ..."。
void PublishReport(const std::string& report, const std::wstring& reportPath) {
    std::fwrite(report.data(), 1, report.size(), stdout);
    std::fputc('\n', stdout);
    if (!reportPath.empty()) {
        std::ofstream file(std::filesystem::path(reportPath), std::ios::binary);
        if (!file) Fail("cannot write report: " + WideToUtf8(reportPath));
        file << report << "\n";
    }
}
