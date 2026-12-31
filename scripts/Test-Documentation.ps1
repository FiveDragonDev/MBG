#requires -Version 5.1
<#
.SYNOPSIS
Checks local Markdown links and builds/runs explicitly selected documentation examples.
.EXAMPLE
./Test-Documentation.ps1 -Manifest ./documentation-checks.json
.EXAMPLE
./Test-Documentation.ps1 -Root . -LinksOnly -Color Never
#>

[CmdletBinding()]
param(
    [string] $Manifest,
    [string] $Root,
    [switch] $LinksOnly,
    [switch] $ExamplesOnly,
    [string] $Filter = '*',
    [ValidateSet('Auto', 'Always', 'Never')][string] $Color = 'Auto',
    [switch] $KeepArtifacts,
    [string] $ArtifactsDirectory = [System.IO.Path]::GetTempPath()
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$timer = [System.Diagnostics.Stopwatch]::StartNew()
$failed = 0
$passed = 0
$work = $null
$ansi = $Color -eq 'Always' -or ($Color -eq 'Auto' -and -not [Console]::IsOutputRedirected -and
    -not $env:NO_COLOR -and $env:TERM -ne 'dumb' -and $Host.UI.SupportsVirtualTerminal)
$escape = [char]27

function Write-Status([string] $Label, [string] $Message, [string] $Code = '36') {
    $badge = '[{0,-4}]' -f $Label
    if ($ansi) { $badge = "$escape[${Code}m$badge$escape[0m" }
    Write-Host "  $badge $Message"
}

function Get-Setting($Object, [string] $Name, $Default = $null) {
    if ($null -ne $Object -and $null -ne $Object.PSObject.Properties[$Name]) { return $Object.$Name }
    return $Default
}

function Resolve-From([string] $Base, [string] $Path) {
    if ([System.IO.Path]::IsPathRooted($Path)) { return [System.IO.Path]::GetFullPath($Path) }
    return [System.IO.Path]::GetFullPath((Join-Path $Base $Path))
}

function Read-Markdown([string] $Path) {
    # Keep line positions while excluding fenced code from link/heading detection.
    $lines = [System.IO.File]::ReadAllLines($Path)
    $marker = ''
    $length = 0
    foreach ($line in $lines) {
        if ($marker) {
            if ($line -match ('^ {0,3}' + [regex]::Escape($marker) + '{' + $length + ',}\s*$')) { $marker = '' }
            ''
        } elseif ($line -match '^ {0,3}(`{3,}|~{3,})') {
            $marker = $Matches[1].Substring(0, 1)
            $length = $Matches[1].Length
            ''
        } else { $line }
    }
}

function Get-Anchors([string] $Path) {
    $seen = @{}
    $lines = @(Read-Markdown $Path)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $heading = $null
        if ($lines[$i] -match '^ {0,3}#{1,6}\s+(.+?)\s*#*\s*$') { $heading = $Matches[1] }
        elseif ($i + 1 -lt $lines.Count -and $lines[$i].Trim() -and $lines[$i + 1] -match '^ {0,3}(=+|-+)\s*$') { $heading = $lines[$i] }
        if ($null -ne $heading) {
            $heading = [regex]::Replace($heading, '\[([^\]]+)\]\([^)]*\)', '$1')
            $heading = [System.Net.WebUtility]::HtmlDecode([regex]::Replace($heading, '<[^>]+>', ''))
            $slug = [regex]::Replace($heading.ToLowerInvariant(), '[^\p{L}\p{M}\p{N}\p{Pc}\- ]', '').Replace(' ', '-')
            $candidate = $slug
            $suffix = 0
            while ($seen.ContainsKey($candidate)) { $suffix++; $candidate = "$slug-$suffix" }
            $seen[$candidate] = $true
            $candidate
        }
        foreach ($match in [regex]::Matches($lines[$i], '(?i)<[^>]+\b(?:id|name)=["'']([^"'']+)["'']')) { $match.Groups[1].Value }
    }
}

function Get-MarkdownFiles([string] $Path, [string[]] $Exclude) {
    $item = Get-Item -LiteralPath $Path
    if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) { return }
    if (-not $item.PSIsContainer) {
        if ($item.Extension -ieq '.md') { $item.FullName }
        return
    }
    foreach ($child in Get-ChildItem -LiteralPath $Path) {
        if ($Exclude -notcontains $child.Name) { Get-MarkdownFiles $child.FullName $Exclude }
    }
}

function Test-Links($Config) {
    $exclude = @(Get-Setting $Config 'excludeDirectories' @('.git', '.vs', 'bin', 'obj', 'node_modules', 'artifacts'))
    $paths = @(Get-Setting $Config 'markdownPaths' @('README.md', 'docs'))
    $files = @($paths | ForEach-Object { Get-MarkdownFiles (Resolve-From $Root $_) $exclude } | Sort-Object -Unique)
    $anchors = @{}
    $count = 0
    $errors = [System.Collections.Generic.List[string]]::new()
    foreach ($file in $files) {
        $lines = @(Read-Markdown $file)
        $definitions = @{}
        foreach ($line in $lines) {
            if ($line -match '^ {0,3}\[([^\]]+)\]:\s*<?([^\s>]+)>?') {
                $definitions[([regex]::Replace($Matches[1].Trim(), '\s+', ' '))] = $Matches[2]
            }
        }
        for ($i = 0; $i -lt $lines.Count; $i++) {
            $line = [regex]::Replace($lines[$i], '(`+).*?\1', '')
            if ($line -match '^ {0,3}\[[^\]]+\]:') { continue }
            $targets = [System.Collections.Generic.List[string]]::new()
            foreach ($m in [regex]::Matches($line, '\[[^\]]*\]\(\s*(?:<([^>]+)>|((?:[^\s()\\]|\\.|\([^()]*\))+))(?:\s+[^)]*)?\s*\)')) {
                $targets.Add(($m.Groups[1].Value + $m.Groups[2].Value))
            }
            foreach ($m in [regex]::Matches($line, '\[([^\]]+)\](?:\[([^\]]*)\])?(?![\[(])')) {
                $key = $m.Groups[1].Value
                if ($m.Groups[2].Value) { $key = $m.Groups[2].Value }
                $key = [regex]::Replace($key.Trim(), '\s+', ' ')
                if ($definitions.ContainsKey($key)) { $targets.Add($definitions[$key]) }
            }
            foreach ($target in $targets) {
                if ($target -match '^(?:[a-zA-Z][a-zA-Z0-9+.-]*:|//)') { continue }
                $count++
                try {
                    $parts = $target -split '#', 2
                    $local = [Uri]::UnescapeDataString(($parts[0] -split '\?', 2)[0])
                    $local = [regex]::Replace($local, '\\([() ])', '$1')
                    if (-not $local) { $destination = $file }
                    elseif ($local.StartsWith('/')) { $destination = Resolve-From $Root $local.TrimStart('/') }
                    else { $destination = Resolve-From (Split-Path $file) $local }
                    if (-not (Test-Path -LiteralPath $destination)) { throw "missing path: $target" }
                    if ($parts.Count -eq 2 -and $parts[1] -and [System.IO.Path]::GetExtension($destination) -ieq '.md') {
                        if (-not $anchors.ContainsKey($destination)) { $anchors[$destination] = @(Get-Anchors $destination) }
                        if ($anchors[$destination] -cnotcontains [Uri]::UnescapeDataString($parts[1])) { throw "missing anchor: $target" }
                    }
                } catch { $errors.Add("${file}:$($i + 1): $($_.Exception.Message)") }
            }
        }
    }
    if ($errors.Count) {
        foreach ($errorText in $errors) { Write-Status 'FAIL' $errorText '31' }
        throw "$($errors.Count) broken local link(s)"
    }
    Write-Status 'PASS' "$count local links in $($files.Count) Markdown files" '32'
}

function Get-Snippet($Source) {
    $path = Resolve-From $Root $Source.path
    $language = Get-Setting $Source 'language' 'csharp'
    $section = Get-Setting $Source 'heading' ''
    $text = [System.IO.File]::ReadAllText($path)
    if ($section) {
        $heading = [regex]::Match($text, '(?m)^ {0,3}(#{1,6})\s+' + [regex]::Escape($section) + '\s*#*\r?$')
        if (-not $heading.Success) { throw "Heading '$section' not found in $path" }
        $text = $text.Substring($heading.Index + $heading.Length)
        $end = [regex]::Match($text, '(?m)^ {0,3}#{1,' + $heading.Groups[1].Length + '}\s+')
        if ($end.Success) { $text = $text.Substring(0, $end.Index) }
    }
    $blocks = @([regex]::Matches($text, '(?m)^ {0,3}(?<fence>`{3,}|~{3,})' + [regex]::Escape($language) + '(?=\s|$)[^\r\n]*\r?\n(?<code>[\s\S]*?)^ {0,3}\k<fence>\s*\r?$'))
    $index = [int](Get-Setting $Source 'block' 0)
    if ($index -lt 0 -or $index -ge $blocks.Count) { throw "Block $index ($language) not found in $path / $section" }
    return $blocks[$index].Groups['code'].Value
}

function Expand-Tokens([string] $Value, [string] $Directory) {
    return $Value.Replace('{root}', $Root).Replace('{work}', $Directory)
}

function Invoke-Step($Step, [string] $Directory, [int] $TimeoutSeconds) {
    $command = Expand-Tokens $Step.command $Directory
    $arguments = @(Get-Setting $Step 'arguments' @() | ForEach-Object { Expand-Tokens $_ $Directory })
    $info = [System.Diagnostics.ProcessStartInfo]::new()
    $info.FileName = $command
    # Quote argv for native processes, including Windows PowerShell 5.1 (.NET Framework).
    $quoted = foreach ($arg in $arguments) {
        '"' + [regex]::Replace([regex]::Replace($arg, '(\\*)"', '$1$1\"'), '(\\+)$', '$1$1') + '"'
    }
    $info.Arguments = $quoted -join ' '
    $info.WorkingDirectory = $Directory
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.CreateNoWindow = $true
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $info
    try {
        [void]$process.Start()
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
            if ($PSVersionTable.PSVersion.Major -ge 7) { $process.Kill($true) }
            elseif ($env:OS -eq 'Windows_NT') { & taskkill.exe /PID $process.Id /T /F | Out-Null }
            else { $process.Kill() }
            throw "Timed out after ${TimeoutSeconds}s: $command"
        }
        $output = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
        $expectedExit = [int](Get-Setting $Step 'exitCode' 0)
        $expectedOutput = Get-Setting $Step 'outputContains' ''
        if ($process.ExitCode -ne $expectedExit -or ($expectedOutput -and -not $output.Contains($expectedOutput))) {
            $assertion = ''
            if ($expectedOutput -and -not $output.Contains($expectedOutput)) { $assertion = "`nMissing expected output: $expectedOutput" }
            throw "$command $($arguments -join ' ')`nExit: $($process.ExitCode) (expected $expectedExit)$assertion`n$output"
        }
        Write-Verbose $output
    } finally { $process.Dispose() }
}

try {
    if ($LinksOnly -and $ExamplesOnly) { throw 'LinksOnly and ExamplesOnly cannot be combined.' }
    $config = $null
    if ($Manifest) {
        $manifestPath = (Resolve-Path -LiteralPath $Manifest).Path
        $config = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ((Get-Setting $config 'version' 0) -ne 1) { throw 'Manifest version must be 1.' }
        if (-not $Root) { $Root = Resolve-From (Split-Path $manifestPath) (Get-Setting $config 'root' '.') }
    }
    if (-not $Root) { $Root = (Get-Location).Path }
    $Root = (Resolve-Path -LiteralPath $Root).Path
    Write-Host ''
    Write-Host '  DOCUMENTATION CHECK'
    Write-Status 'ROOT' $Root '90'
    if (-not $ExamplesOnly) {
        try { Test-Links $config; $passed++ }
        catch { $failed++; Write-Status 'FAIL' $_.Exception.Message '31' }
    }
    if (-not $LinksOnly) {
        if (-not $config) { throw 'Supply -Manifest for examples, or -LinksOnly for standalone link checking.' }
        $examples = @(Get-Setting $config 'examples' @() | Where-Object { $_.name -like $Filter })
        if (-not $examples.Count) { throw "No examples matched '$Filter'." }
        $work = Join-Path (Resolve-From (Get-Location).Path $ArtifactsDirectory) ('doc-check-' + [guid]::NewGuid().ToString('N'))
        [void][System.IO.Directory]::CreateDirectory($work)
        $ordinal = 0
        foreach ($example in $examples) {
            $ordinal++
            $elapsed = [System.Diagnostics.Stopwatch]::StartNew()
            $directory = Join-Path $work "$ordinal"
            [void][System.IO.Directory]::CreateDirectory($directory)
            try {
                $steps = @(Get-Setting $example 'steps' @())
                if (-not $steps.Count) { throw 'Example must contain at least one step.' }
                foreach ($file in @((Get-Setting $config 'files' @())) + @((Get-Setting $example 'files' @()))) {
                    $destination = Resolve-From $directory $file.path
                    if (-not $destination.StartsWith($directory + [System.IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Generated files must stay inside the example directory.' }
                    $content = [string](Get-Setting $file 'text' '')
                    if (Get-Setting $file 'template') { $content = [System.IO.File]::ReadAllText((Resolve-From $Root $file.template)) }
                    $content = Expand-Tokens $content $directory
                    foreach ($snippet in @(Get-Setting $file 'snippets' @())) {
                        $code = Get-Snippet $snippet
                        $token = Get-Setting $snippet 'token' ''
                        if ($token) {
                            if (-not $content.Contains($token)) { throw "Template token '$token' not found." }
                            $content = $content.Replace($token, $code)
                        } else { $content += $code }
                    }
                    [void][System.IO.Directory]::CreateDirectory((Split-Path $destination))
                    [System.IO.File]::WriteAllText($destination, $content, $utf8)
                }
                $timeout = [int](Get-Setting $example 'timeoutSeconds' (Get-Setting $config 'timeoutSeconds' 120))
                if ($timeout -le 0 -or $timeout -gt 2147483) { throw 'timeoutSeconds must be between 1 and 2147483.' }
                foreach ($step in $steps) { Invoke-Step $step $directory $timeout }
                $passed++
                Write-Status 'PASS' ('{0}  ({1:n1}s)' -f $example.name, $elapsed.Elapsed.TotalSeconds) '32'
            } catch {
                $failed++
                Write-Status 'FAIL' $example.name '31'
                foreach ($line in ($_.Exception.Message -split '\r?\n')) { Write-Host "         $line" }
            }
        }
    }
} catch { $failed++; Write-Status 'FAIL' $_.Exception.Message '31' }
finally {
    if ($work) {
        if ($KeepArtifacts -or $failed) { Write-Status 'KEEP' $work '33' }
        else { Remove-Item -LiteralPath $work -Recurse -Force }
    }
    Write-Host ''
    Write-Status 'DONE' ("$passed passed, $failed failed  |  {0:n1}s" -f $timer.Elapsed.TotalSeconds) $(if ($failed) { '31' } else { '32' })
}
if ($failed) { exit 1 }
exit 0
