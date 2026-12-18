[CmdletBinding()]
param(
    [string] $Root = (Join-Path $PSScriptRoot '..')
)

$ErrorActionPreference = 'Stop'
$rootDirectory = Get-Item -LiteralPath $Root -Force
if (-not $rootDirectory.PSIsContainer -or $rootDirectory.PSProvider.Name -ne 'FileSystem') {
    throw "Root must be a filesystem directory: $Root"
}
$Root = $rootDirectory.FullName
$rootPrefix = $Root.TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar

$ignoredDirectories = @('.git', '.vs', 'bin', 'obj', 'TestResults', 'artifacts', 'packages', 'node_modules')
$textExtensions = @('.cs', '.csproj', '.sln', '.slnx', '.props', '.targets', '.config', '.xml', '.json', '.md', '.ps1', '.txt', '.yaml', '.yml')
$rootTextFiles = @('.editorconfig', '.gitattributes', '.gitignore', 'LICENSE')
$utf8 = [System.Text.UTF8Encoding]::new($false, $true)
$changed = 0

function Get-SourceFiles([string] $Directory) {
    foreach ($entry in Get-ChildItem -LiteralPath $Directory -Force) {
        if ($entry.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
            continue
        }

        if ($entry.PSIsContainer) {
            if ($ignoredDirectories -notcontains $entry.Name) {
                Get-SourceFiles -Directory $entry.FullName
            }
        } else {
            $entry
        }
    }
}

Get-SourceFiles -Directory $Root | ForEach-Object {
    $file = $_
    $relativePath = $file.FullName.Substring($rootPrefix.Length)
    $pathParts = $relativePath -split '[\\/]'

    $isRootTextFile = $pathParts.Count -eq 1 -and $rootTextFiles -contains $file.Name
    $isKnownTextExtension = $textExtensions -contains $file.Extension.ToLowerInvariant()
    if (-not ($isRootTextFile -or $isKnownTextExtension)) {
        return
    }

    $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
    if ($bytes -contains 0) {
        return
    }

    try {
        $text = $utf8.GetString($bytes)
    } catch [System.Text.DecoderFallbackException] {
        Write-Warning "Skipping non-UTF-8 file: $relativePath"
        return
    }
    $normalized = [System.Text.RegularExpressions.Regex]::Replace($text, "`r`n|`r|`n", "`r`n")
    if ($normalized -cne $text) {
        $output = $utf8.GetBytes($normalized)
        [System.IO.File]::WriteAllBytes($file.FullName, $output)
        $changed++
        Write-Host "CRLF  $relativePath"
    }
}

Write-Host "Normalized $changed text file(s) to CRLF under $Root"
