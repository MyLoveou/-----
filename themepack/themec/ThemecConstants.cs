namespace ThemePack.Themec;

internal static class ThemecConstants
{
    public const string CompilerVersion = "0.1.0";
    public const string SourceSchemaVersion = "0.1";
    public const string ManifestVersion = "1";
    public const string PlanVersion = "1";
    public const string IrVersion = "0.1";
    public const string CatalogId = "win-x64-26300/catalog-1";
    public const string GenerationPrefix = "themepack-generation/v1\n";
    public const string ZipTimestamp = "1980-01-01T00:00:00Z";
    public const string SourceSchemaBase = "https://themepack.invalid/schema/source/";
    public const string PackSchemaBase = "https://themepack.invalid/schema/pack/";
    public const string DefaultPresetMode = "dark";
    public const string ThemeIdRegex = "^[a-z][a-z0-9]*(\\.[a-z0-9][a-z0-9-]*){1,5}$";
    public const string SemVerRegex = "^(0|[1-9]\\d*)\\.(0|[1-9]\\d*)\\.(0|[1-9]\\d*)(?:-[0-9A-Za-z.-]+)?(?:\\+[0-9A-Za-z.-]+)?$";
    public const string OptionIdRegex = "^[a-z][a-z0-9-]*(\\.[a-z0-9][a-z0-9-]*){1,3}$";
    public const string ComponentIdRegex = "^[a-z][a-z0-9-]{1,31}$";
    public const string PresetIdRegex = "^[a-z][a-z0-9-]{1,31}$";
    public const string AssetAliasRegex = "^[a-z][a-z0-9_-]{0,47}$";
    public const string CapabilityRegex = "^[a-z][a-z0-9]*(\\.[a-z0-9][a-z0-9-]*){1,4}$";

    public static readonly string[] Surfaces = { "wallpaper", "widgets", "pet", "input" };
    public static readonly string[] NeedValues = { "required", "preferred", "optional" };
    public static readonly string[] ApplyModes = { "in-place", "rebuild" };
    public static readonly string[] OptionTypes =
    {
        "boolean", "enum", "number", "integer", "string", "color", "assetRef", "geometry",
    };
    public static readonly string[] WidgetKinds =
    {
        "clock", "date", "system.cpu", "system.memory", "text.static",
    };
    public static readonly string[] AllowedMediaExtensions = { ".png", ".jpg", ".jpeg", ".webp" };
    public static readonly string[] AllowedPreviewExtensions = { ".png", ".jpg", ".jpeg", ".webp" };
    public static readonly string[] ForbiddenPackExtensions =
    {
        ".exe", ".dll", ".com", ".scr", ".msi", ".ps1", ".bat", ".cmd", ".vbs", ".js", ".lnk", ".sys", ".ocx", ".jar", ".sh",
    };

    public static readonly string[] KnownCapabilities =
    {
        "wallpaper.image", "wallpaper.video", "wallpaper.gif", "wallpaper.pause.fullscreen",
        "widgets.clock", "widgets.date", "widgets.system.cpu", "widgets.system.memory", "widgets.text.static", "widgets.animation",
        "pet.idle", "pet.click", "pet.touch", "pet.drag", "pet.sleep", "pet.asset.png-sequence", "pet.asset.apng", "pet.hide-on-fullscreen",
        "input.candidate.color", "input.candidate.font", "input.candidate.geometry", "input.candidate.layout", "input.candidate.icon",
    };

    public static readonly string[] ProviderIds = { "wallpaper.native", "widgets.native", "pet.native", "input.weasel" };
}
