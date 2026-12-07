param()

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$issues = [Collections.Generic.List[string]]::new()
$placeholderPattern = '(?<!\{)\{\d+(?:,[^{}]+)?(?::[^{}]+)?\}(?!\})'

function Read-ResourceMap([string]$Path) {
    if (-not [IO.File]::Exists($Path)) {
        throw "Missing language resource: $Path"
    }

    [xml]$document = [IO.File]::ReadAllText($Path)
    $map = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $document.SelectNodes('/root/data')) {
        $name = $entry.GetAttribute('name')
        $valueNode = $entry.SelectSingleNode('value')
        $value = if ($null -ne $valueNode) { $valueNode.InnerText } else { '' }
        if ($map.ContainsKey($name)) {
            $issues.Add("${Path}: duplicate key $name")
        }
        else {
            $map.Add($name, $value)
        }
    }

    return ,$map
}

function Get-PlaceholderSignature([string]$Value) {
    $tokens = @([regex]::Matches($Value, $placeholderPattern) | ForEach-Object { $_.Value } | Sort-Object)
    return $tokens -join '|'
}

$catalog = [IO.File]::ReadAllText((Join-Path $repository 'src\LoopbackManager.Shell\Platform\AppLanguages.cs'))
$declarationMatch = [regex]::Match($catalog, 'Array\.AsReadOnly<string>\(\s*\[([^\]]+)\]\)')
if (-not $declarationMatch.Success) {
    throw 'Could not parse AppLanguages.Supported declaration.'
}

$languages = @([regex]::Matches($declarationMatch.Groups[1].Value, '"([^"]+)"') | ForEach-Object { $_.Groups[1].Value })
if ($languages.Count -ne 15) {
    throw "Expected 15 supported languages matching RMCL, found $($languages.Count)."
}

$stringsRoot = Join-Path $repository 'src\LoopbackManager.Shell\Strings'
$baselineLocale = 'en-US'
$targetLocales = @($languages | Where-Object { $_ -cne $baselineLocale })

$diskLocales = @(Get-ChildItem -LiteralPath $stringsRoot -Directory | ForEach-Object { $_.Name })
foreach ($dir in $diskLocales) {
    if ($languages -notcontains $dir) {
        $issues.Add("${stringsRoot}: undeclared locale directory $dir")
    }
}

$baselinePath = Join-Path $stringsRoot "$baselineLocale\Resources.resw"
$baseline = Read-ResourceMap $baselinePath
foreach ($key in $baseline.Keys) {
    if ([string]::IsNullOrWhiteSpace($baseline[$key])) {
        $issues.Add("${baselinePath}: empty value for $key")
    }
}

foreach ($locale in $targetLocales) {
    $localePath = Join-Path $stringsRoot "$locale\Resources.resw"
    $map = Read-ResourceMap $localePath

    foreach ($key in $baseline.Keys) {
        if (-not $map.ContainsKey($key) -or [string]::IsNullOrWhiteSpace($map[$key])) {
            $issues.Add("${localePath}: missing or empty $key")
            continue
        }

        $expected = Get-PlaceholderSignature $baseline[$key]
        $actual = Get-PlaceholderSignature $map[$key]
        if ($expected -cne $actual) {
            $issues.Add("${localePath}: placeholder mismatch in $key (expected '$expected', actual '$actual')")
        }
    }

    foreach ($key in $map.Keys) {
        if (-not $baseline.ContainsKey($key)) {
            $issues.Add("${localePath}: unknown extra key $key")
        }
    }
}

if ($issues.Count -gt 0) {
    throw ($issues -join [Environment]::NewLine)
}

Write-Host "All $($languages.Count) locales ($($languages -join ', ')) match with $($baseline.Count) keys and valid format placeholders."
