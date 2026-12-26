#include "PreviewApplication.h"
#include "../Io/ContextLoader.h"
#include "../Io/ReportBuilder.h"
#include "../Io/ReportWriter.h"
#include "../Io/ThemeLoader.h"
#include "../Rendering/LayoutEngine.h"
#include "../Rendering/PreviewImage.h"
#include "../Rendering/TextMeasurer.h"
#include "../Rendering/Utilities/ComGuard.h"
#include <chrono>

/// 计时起点在加载输入之前；依次完成输入加载、COM/工厂初始化、布局、PNG 渲染、计时、报告构建与输出。
/// 资源释放顺序为 TextMeasurer（在 ComGuard 之后声明）先于 COM 反初始化，与重构前一致。
int PreviewApplication::Run(const CliOptions& options) {
    const auto startedAt = std::chrono::steady_clock::now();
    const ThemeDoc theme = LoadTheme(options.themePath);
    const Context context = LoadContext(options.contextPath);
    const Style& style = theme.style;
    ComGuard comGuard;
    TextMeasurer measurer;
    measurer.Init();
    const PreviewLayout layout = ComputePreviewLayout(measurer, style, context);
    UINT pixelWidth = 0;
    UINT pixelHeight = 0;
    RenderPreviewToPng(measurer, style, context, layout, options.dpi, options.outPath, pixelWidth, pixelHeight);
    const long long elapsedMs =
        std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now() - startedAt).count();
    const std::string report =
        BuildRenderReport(theme, context, layout, pixelWidth, pixelHeight, options.dpi, elapsedMs, options.outPath);
    PublishReport(report, options.reportPath);
    return 0;
}
