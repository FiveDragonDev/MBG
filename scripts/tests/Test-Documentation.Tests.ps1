#requires -Version 5.1
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$runner = (Resolve-Path (Join-Path $PSScriptRoot '../Test-Documentation.ps1')).Path
$shell = (Get-Process -Id $PID).Path
$fixture = Join-Path ([System.IO.Path]::GetTempPath()) ('documentation-tests-' + [guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($fixture)
$checks = 0

function Write-Fixture([string] $Name, [string] $Text) {
    [System.IO.File]::WriteAllText((Join-Path $fixture $Name), $Text, $utf8)
}

function Invoke-Check([string] $Name, [string[]] $Arguments, [int] $ExitCode, [string] $Expected) {
    $output = (& $shell -NoProfile -File $runner @Arguments 2>&1 | Out-String)
    if ($LASTEXITCODE -ne $ExitCode -or -not $output.Contains($Expected)) {
        throw "${Name}: expected exit $ExitCode and '$Expected'; got:`n$output"
    }
    $script:checks++
    Write-Host "  [PASS] $Name"
    return $output
}

try {
    Write-Fixture 'README.md' @'
# First
[inline](target%20page.md#repeat-1)
[reference][target]
[shortcut]
![image](image.txt)
[target]: target%20page.md#custom
[shortcut]: target%20page.md#underlined
`[ignored](missing-inline.md)`
```text
[ignored](missing-fenced.md)
```
'@
    Write-Fixture 'target page.md' @'
# Repeat
# Repeat
<a id="custom"></a>
Underlined
----------
'@
    Write-Fixture 'image.txt' 'fixture'
    $manifest = @{
        version = 1
        root = '.'
        markdownPaths = @('README.md', 'target page.md')
        examples = @(@{
            name = 'PowerShell fixture'
            files = @(@{
                path = 'example.ps1'
                text = "param()`n{{snippet}}"
                snippets = @(@{ path = 'example.md'; heading = 'Execute'; language = 'powershell'; token = '{{snippet}}' })
            })
            steps = @(@{
                command = $shell
                arguments = @('-NoProfile', '-File', 'example.ps1', 'argument with spaces', 'trailing\', 'embedded"quote')
                outputContains = 'argument with spaces|trailing\|embedded"quote'
            })
        })
    }
    Write-Fixture 'example.md' @'
# Other
```powershell
throw 'Wrong block selected'
```
# Execute
```powershell
Write-Output ($args -join '|')
```
'@
    Write-Fixture 'checks.json' ($manifest | ConvertTo-Json -Depth 12)
    $common = @('-Manifest', (Join-Path $fixture 'checks.json'), '-ArtifactsDirectory', $fixture, '-Color', 'Never')
    $output = Invoke-Check 'Links, selectors, templates and argument quoting' $common 0 '2 passed, 0 failed'
    if ($output.Contains([string][char]27)) { throw 'Never color emitted ANSI escapes.' }
    if (@(Get-ChildItem -LiteralPath $fixture -Directory -Filter 'doc-check-*').Count) { throw 'Successful artifacts were not removed.' }

    Write-Fixture 'README.md' '[broken](target%20page.md#absent)'
    $null = Invoke-Check 'Broken anchor with source line' ($common + @('-LinksOnly')) 1 'README.md:1: missing anchor'
    $null = Invoke-Check 'Filter with no matches' ($common + @('-ExamplesOnly', '-Filter', 'absent*')) 1 'No examples matched'

    $manifest.examples[0].steps[0].outputContains = 'not printed'
    Write-Fixture 'checks.json' ($manifest | ConvertTo-Json -Depth 12)
    $null = Invoke-Check 'Output assertion failure' ($common + @('-ExamplesOnly')) 1 '0 passed, 1 failed'
    if (-not @(Get-ChildItem -LiteralPath $fixture -Directory -Filter 'doc-check-*').Count) { throw 'Failed artifacts were not retained.' }

    $manifest.examples[0].steps[0].outputContains = ''
    $manifest.examples[0].timeoutSeconds = 1
    Write-Fixture 'example.md' "# Execute`n``````powershell`nStart-Sleep -Seconds 30`n```````n"
    Write-Fixture 'checks.json' ($manifest | ConvertTo-Json -Depth 12)
    $null = Invoke-Check 'Process timeout' ($common + @('-ExamplesOnly')) 1 'Timed out after 1s'

    $manifest.examples[0].files[0].path = '../escape.ps1'
    Write-Fixture 'checks.json' ($manifest | ConvertTo-Json -Depth 12)
    $null = Invoke-Check 'Generated path boundary' ($common + @('-ExamplesOnly')) 1 'must stay inside'

    $output = Invoke-Check 'Forced ANSI output' @('-Root', $fixture, '-LinksOnly', '-Color', 'Always') 1 ([string][char]27)
    Write-Host "  $checks integration checks passed."
} finally {
    Remove-Item -LiteralPath $fixture -Recurse -Force
}
