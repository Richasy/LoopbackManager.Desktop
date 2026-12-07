// Copyright (c) Richasy. All rights reserved.

using System.Globalization;
using Sprout;
using Sprout.Graphics;
using Sprout.Localization;

namespace LoopbackManager.Shell.Platform;

/// <summary>
/// Resolves and applies the application's 15 supported UI languages (aligned with Rodel.MinecraftLauncher), including
/// right-to-left window direction for Arabic.
/// </summary>
public static class AppLanguages
{
    /// <summary>The default fallback language tag.</summary>
    public const string DefaultLanguage = "en-US";

    /// <summary>The fifteen canonical language tags shipped under <c>Strings/&lt;lang&gt;/Resources.resw</c>.</summary>
    public static IReadOnlyList<string> Supported { get; } = Array.AsReadOnly<string>(
        ["zh-CN", "zh-Hant", "en-US", "ja", "ko", "de", "fr", "es", "pt-BR", "ru", "it", "pl", "tr", "id", "ar"]);

    /// <summary>
    /// Resolves an OS culture or explicit language tag to one of <see cref="Supported"/>, preserving Simplified vs.
    /// Traditional Chinese scripts and falling back to <see cref="DefaultLanguage"/> for unsupported tags.
    /// </summary>
    /// <param name="language">A BCP-47 or underscore-delimited culture tag.</param>
    /// <returns>The canonical tag from <see cref="Supported"/>.</returns>
    public static string Resolve(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return DefaultLanguage;
        }

        var parts = language.Trim().Replace('_', '-').ToLowerInvariant().Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return DefaultLanguage;
        }

        if (parts[0] == "zh")
        {
            if (parts.Contains("hans"))
            {
                return "zh-CN";
            }

            return parts.Contains("hant") || parts.Contains("tw") || parts.Contains("hk") || parts.Contains("mo")
                ? "zh-Hant"
                : "zh-CN";
        }

        if (parts[0] == "en")
        {
            return DefaultLanguage;
        }

        if (parts[0] == "pt")
        {
            return "pt-BR";
        }

        return Supported.FirstOrDefault(value => string.Equals(value, parts[0], StringComparison.Ordinal))
            ?? DefaultLanguage;
    }

    /// <summary>Gets whether the resolved language uses right-to-left layout.</summary>
    /// <param name="language">A supported or OS language tag.</param>
    /// <returns><see langword="true"/> for Arabic; otherwise <see langword="false"/>.</returns>
    public static bool IsRightToLeft(string? language)
        => string.Equals(Resolve(language), "ar", StringComparison.Ordinal);

    /// <summary>Gets the Sprout window <see cref="FlowDirection"/> for <paramref name="language"/>.</summary>
    /// <param name="language">A supported or OS language tag.</param>
    /// <returns><see cref="FlowDirection.RightToLeft"/> for RTL locales; otherwise <see cref="FlowDirection.LeftToRight"/>.</returns>
    public static FlowDirection GetFlowDirection(string? language)
        => IsRightToLeft(language) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>Extracts an explicit <c>--language &lt;tag&gt;</c> or <c>--language=&lt;tag&gt;</c> override from launch arguments.</summary>
    /// <param name="arguments">Raw command-line arguments.</param>
    /// <returns>The requested language tag, or <see langword="null"/> when omitted.</returns>
    public static string? TryParseLanguageArgument(IReadOnlyList<string> arguments)
    {
        for (var i = 0; i < arguments.Count; i++)
        {
            var arg = arguments[i];
            if (arg.StartsWith("--language=", StringComparison.OrdinalIgnoreCase))
            {
                var value = arg["--language=".Length..].Trim();
                return value.Length > 0 ? value : null;
            }

            if (string.Equals(arg, "--language", StringComparison.OrdinalIgnoreCase) && (i + 1) < arguments.Count)
            {
                var value = arguments[i + 1].Trim();
                return value.Length > 0 ? value : null;
            }
        }

        return null;
    }

    /// <summary>
    /// Applies the resolved language to thread UI culture, <see cref="Localizer.CurrentLanguage"/>, and (when provided)
    /// the window's flow direction, shaping locale, and localized title.
    /// </summary>
    /// <param name="language">A requested or OS language tag; empty falls back to the current UI culture.</param>
    /// <param name="window">Optional window whose direction, language, and title should update immediately.</param>
    /// <returns>The canonical resolved language tag.</returns>
    public static string Apply(string? language, Window? window = null)
    {
        var resolved = Resolve(string.IsNullOrWhiteSpace(language) ? CultureInfo.CurrentUICulture.Name : language);
        var uiCulture = CultureInfo.GetCultureInfo(resolved);
        CultureInfo.CurrentUICulture = uiCulture;
        CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
        Localizer.CurrentLanguage = resolved;

        if (window is not null)
        {
            window.FlowDirection = GetFlowDirection(resolved);
            window.Language = resolved;
            window.Title = Resources.AppName;
        }

        return resolved;
    }
}
