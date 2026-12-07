// Copyright (c) Richasy. All rights reserved.

using System.Globalization;
using LoopbackManager.Shell.Platform;
using Sprout.Graphics;
using Sprout.Localization;

namespace LoopbackManager.Shell.Tests;

/// <summary>
/// Verifies 15-language tag resolution, RTL direction mapping, CLI language override parsing, and compiled resource
/// availability across all shipped locales.
/// </summary>
[TestClass]
public sealed class AppLanguagesTests
{
    // OS and saved locale tags must preserve Simplified vs. Traditional Chinese scripts, normalize Portuguese and
    // Arabic regions, and fall back to en-US for unsupported locales while marking only Arabic as right-to-left.
    [TestMethod]
    public void Resolve_PreservesChineseScriptsAndDeterminesRtlDirection()
    {
        Assert.HasCount(15, AppLanguages.Supported);
        Assert.AreEqual("zh-CN", AppLanguages.Resolve("zh-Hans-CN"));
        Assert.AreEqual("zh-CN", AppLanguages.Resolve("zh_SG"));
        Assert.AreEqual("zh-Hant", AppLanguages.Resolve("zh-TW"));
        Assert.AreEqual("zh-Hant", AppLanguages.Resolve("zh-HK"));
        Assert.AreEqual("zh-Hant", AppLanguages.Resolve("zh-Hant-MO"));
        Assert.AreEqual("pt-BR", AppLanguages.Resolve("pt-PT"));
        Assert.AreEqual("en-US", AppLanguages.Resolve("en-GB"));
        Assert.AreEqual("ja", AppLanguages.Resolve("ja-JP"));
        Assert.AreEqual("ar", AppLanguages.Resolve("ar-SA"));
        Assert.AreEqual("en-US", AppLanguages.Resolve("sv-SE"));
        Assert.AreEqual("en-US", AppLanguages.Resolve(string.Empty));

        Assert.AreEqual(FlowDirection.RightToLeft, AppLanguages.GetFlowDirection("ar-EG"));
        Assert.AreEqual(FlowDirection.LeftToRight, AppLanguages.GetFlowDirection("en-US"));
        Assert.AreEqual(FlowDirection.LeftToRight, AppLanguages.GetFlowDirection("zh-CN"));
    }

    // Both --language=<code> and --language <code> forms must parse cleanly, while missing values return null.
    [TestMethod]
    public void TryParseLanguageArgument_ParsesSupportedForms()
    {
        Assert.AreEqual("ar", AppLanguages.TryParseLanguageArgument(["--language=ar"]));
        Assert.AreEqual("ja", AppLanguages.TryParseLanguageArgument(["--other", "--language", "ja"]));
        Assert.IsNull(AppLanguages.TryParseLanguageArgument(["--language"]));
        Assert.IsNull(AppLanguages.TryParseLanguageArgument(["--language="]));
        Assert.IsNull(AppLanguages.TryParseLanguageArgument([]));
    }

    // Every declared language must compile into Sprout's generated resource catalog and switch live without falling
    // back to empty text, with Arabic resolving distinct localized strings.
    [TestMethod]
    public void Apply_SwitchesAcrossAllFifteenCompiledLocales()
    {
        var previousLanguage = Localizer.CurrentLanguage;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        var previousDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            _ = AppLanguages.Apply("en-US");
            var englishName = Resources.AppName;
            Assert.IsFalse(string.IsNullOrWhiteSpace(englishName));

            foreach (var locale in AppLanguages.Supported)
            {
                Assert.AreEqual(locale, AppLanguages.Apply(locale));
                Assert.AreEqual(locale, Localizer.CurrentLanguage);
                Assert.IsFalse(string.IsNullOrWhiteSpace(Resources.AppName), $"Missing AppName for {locale}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(Resources.Save), $"Missing Save for {locale}");
            }

            _ = AppLanguages.Apply("ar");
            Assert.AreNotEqual(englishName, Resources.AppName);
            Assert.AreNotEqual("Save", Resources.Save);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousUiCulture;
            CultureInfo.DefaultThreadCurrentUICulture = previousDefaultUiCulture;
            Localizer.CurrentLanguage = previousLanguage;
        }
    }
}
