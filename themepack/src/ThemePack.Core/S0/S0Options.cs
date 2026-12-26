using System.Text.Json;

namespace ThemePack.Core;

/// <summary>S0 假主题的选项目录，提供选项规格查找、默认值读取与取值校验/转换。</summary>
public static class S0Options
{
    /// <summary>壁纸播放速率选项标识（number 类型，in-place 应用）。</summary>
    public const string WallpaperPlaybackRate = "wallpaper.playback-rate";

    /// <summary>小组件时钟格式选项标识（string 类型，in-place 应用）。</summary>
    public const string WidgetsClockFormat = "widgets.clock-format";

    /// <summary>小组件字号选项标识（number 类型，rebuild 应用）。</summary>
    public const string WidgetsFontSize = "widgets.theme-font-size";

    /// <summary>全部 S0 选项规格，顺序为播放速率、时钟格式、字号。</summary>
    public static readonly IReadOnlyList<S0OptionSpec> All =
    [
        new S0OptionSpec { OptionId = WallpaperPlaybackRate, Surface = Surfaces.Wallpaper, Pointer = "/options/playbackRate", ApplyMode = ApplyModes.InPlace, ValueKind = "number", DefaultValue = JsonSerializer.SerializeToElement(1.0) },
        new S0OptionSpec { OptionId = WidgetsClockFormat, Surface = Surfaces.Widgets, Pointer = "/options/clockFormat", ApplyMode = ApplyModes.InPlace, ValueKind = "string", DefaultValue = JsonSerializer.SerializeToElement("24h") },
        new S0OptionSpec { OptionId = WidgetsFontSize, Surface = Surfaces.Widgets, Pointer = "/typography/fontSize", ApplyMode = ApplyModes.Rebuild, ValueKind = "number", DefaultValue = JsonSerializer.SerializeToElement(14) },
    ];

    /// <summary>按选项标识查找选项规格。</summary>
    /// <param name="optionId">要查找的选项标识。</param>
    /// <returns>匹配的选项规格；找不到时为 null。</returns>
    public static S0OptionSpec? Find(string optionId) => All.FirstOrDefault(o => o.OptionId == optionId);

    /// <summary>返回指定选项的默认值；未知选项抛出 E_PROFILE_OPTION_UNKNOWN。</summary>
    /// <param name="optionId">选项标识。</param>
    /// <returns>按选项值类型转换后的默认值；未知值类型时返回原始 JsonElement。</returns>
    public static object DefaultValue(string optionId)
    {
        var spec = RequireSpec(optionId);
        return spec.ValueKind switch
        {
            "number" => spec.DefaultValue.GetDouble(),
            "string" => spec.DefaultValue.GetString() ?? "",
            "bool" => spec.DefaultValue.GetBoolean(),
            _ => spec.DefaultValue,
        };
    }

    /// <summary>校验 JSON 值是否符合选项的值类型并转换为对应 CLR 值；未知选项或类型不符时抛出 ThemePackException。</summary>
    /// <param name="optionId">选项标识。</param>
    /// <param name="value">待校验的选项值。</param>
    /// <returns>转换后的选项值（number 为 double、string 为 string、bool 为 bool，未知类型保留 JsonElement）。</returns>
    public static object? CoerceValue(string optionId, JsonElement value)
    {
        var spec = RequireSpec(optionId);
        try
        {
            return ConvertValue(spec, value);
        }
        catch (Exception ex)
        {
            throw InvalidValue(optionId, ex);
        }
    }

    /// <summary>查找选项规格，未知选项时抛出 E_PROFILE_OPTION_UNKNOWN 业务异常。</summary>
    /// <param name="optionId">选项标识。</param>
    /// <returns>匹配的选项规格。</returns>
    private static S0OptionSpec RequireSpec(string optionId)
        => Find(optionId) ?? throw UnknownOption(optionId);

    /// <summary>按选项声明的值类型校验并转换 JSON 值，不匹配时抛出 FormatException。</summary>
    /// <param name="spec">选项规格，提供期望的值类型。</param>
    /// <param name="value">待校验的 JSON 值。</param>
    /// <returns>转换后的选项值。</returns>
    private static object ConvertValue(S0OptionSpec spec, JsonElement value)
    {
        return spec.ValueKind switch
        {
            "number" => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : throw new FormatException("number required"),
            "string" => value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : throw new FormatException("string required"),
            "bool" => value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : throw new FormatException("boolean required"),
            _ => value,
        };
    }

    /// <summary>构造未知选项的业务异常（E_PROFILE_OPTION_UNKNOWN，阶段 apply）。</summary>
    /// <param name="optionId">未知的选项标识。</param>
    /// <returns>对应的业务异常。</returns>
    private static ThemePackException UnknownOption(string optionId)
        => new(ErrorCodes.ProfileOptionUnknown, $"unknown option: {optionId}", "apply");

    /// <summary>构造选项值非法的业务异常（E_PROFILE_VALUE_INVALID，阶段 apply）。</summary>
    /// <param name="optionId">值非法的选项标识。</param>
    /// <param name="ex">导致校验失败的原始异常，其消息会拼入错误说明。</param>
    /// <returns>对应的业务异常。</returns>
    private static ThemePackException InvalidValue(string optionId, Exception ex)
        => new(ErrorCodes.ProfileValueInvalid, $"invalid value for {optionId}: {ex.Message}", "apply");
}
