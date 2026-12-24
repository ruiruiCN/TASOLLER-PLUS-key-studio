# Build an offline Windows release and verify its extracted contents.
param([string]$Tag)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$utf8 = [Text.UTF8Encoding]::new($true)
$checksumText = [Text.UTF8Encoding]::new($false)
$versionText = [IO.File]::ReadAllText("$PSScriptRoot\VERSION").Trim()
if ($Tag -and $Tag -cne "v$versionText") { throw "Tag mismatch. Expected v$versionText" }
function Write-TslpDocument([string]$FilePath,[string]$Value) {
    $crlf = [Environment]::NewLine
    if ($FilePath.EndsWith('.html')) {
        $Value = $Value.Replace('<!--release-version-->'," v$versionText")
    } else {
        $Value = $Value -creplace '^TASOLLER PLUS key studio ',"TASOLLER PLUS key studio v$versionText "
    }
    if (!$Value.Contains("v$versionText")) { throw "Version missing from $FilePath" }
    $body = ($Value -replace '\r?\n',$crlf).TrimEnd() + $crlf
    if ($body.Contains('@@') -or $body -match '[a-z]:\\Users\\') { throw "Invalid placeholder or local user path in $FilePath" }
    [IO.File]::WriteAllText($FilePath,$body,$utf8)
}

Push-Location -LiteralPath $PSScriptRoot
try {
    & "$PSScriptRoot\build.ps1" -Test | Out-Host
    $name = "TASOLLER-PLUS-key-studio-v$versionText-windows-x86"
    $dist = Join-Path $PSScriptRoot 'dist'
    $stage = Join-Path $PSScriptRoot ('build\release-' + [guid]::NewGuid().ToString('N').Substring(0,10))
    $folder = Join-Path $stage $name
    [void][IO.Directory]::CreateDirectory($folder)
    [void][IO.Directory]::CreateDirectory($dist)
    $program = Join-Path $PSScriptRoot 'build\standalone\TslpStudio.exe'
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($program)
    if ($info.ProductVersion -cne $versionText -or $info.ProductName -cne 'TASOLLER PLUS key studio') { throw 'Wrong executable or version' }
    $bytes = [IO.File]::ReadAllBytes($program)
    if (![Text.Encoding]::ASCII.GetString($bytes).Contains('WinUsb_ReadPipe')) { throw 'WinUSB implementation missing' }
    foreach ($enc in @([Text.Encoding]::ASCII,[Text.Encoding]::Unicode)) {
        if ($enc.GetString($bytes) -match 'tasoller_plus\.dll|chuni_io_|[a-z]:\\Users\\') { throw 'Unexpected DLL dependency or local user path' }
    }
    [IO.File]::Copy($program,(Join-Path $folder 'TslpStudio.exe'))
    $manual = [IO.File]::ReadAllText("$PSScriptRoot\docs\guide.html")
    $images = [regex]::Matches($manual,'src="(images/[a-z0-9_]+\.png)"')
    foreach ($token in $images) {
        $image = $token.Groups[1].Value
        $bytes = [IO.File]::ReadAllBytes((Join-Path "$PSScriptRoot\docs" $image))
        if ($bytes.Length -lt 8 -or [BitConverter]::ToString($bytes,0,8) -ne '89-50-4E-47-0D-0A-1A-0A') { throw "Invalid PNG $image" }
        $manual = $manual.Replace($token.Value,'src="data:image/png;base64,' + [Convert]::ToBase64String($bytes) + '"')
    }
    if (!$images.Count -or $manual -match '(?:src|href)="(?!data:image/png;base64,|#)') { throw 'Expected a complete offline HTML manual' }
    Write-TslpDocument (Join-Path $folder '使用说明.html') $manual
    foreach ($file in @('先读我.txt','测试反馈.txt')) {
        Write-TslpDocument (Join-Path $folder $file) ([IO.File]::ReadAllText("$PSScriptRoot\docs\$file"))
    }
    [IO.File]::Copy("$PSScriptRoot\LICENSE",(Join-Path $folder 'LICENSE.txt'))
    $files = @('TslpStudio.exe','先读我.txt','使用说明.html','测试反馈.txt','LICENSE.txt')
    $staged = Join-Path $stage "$name.zip"
    # .NET Framework sets the ZIP UTF-8 flag for Encoding.UTF8, but not a custom no-BOM instance.
    $archive = [IO.Compression.ZipFile]::Open($staged,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
    try {
        foreach ($file in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $folder $file),"$name/$file",[IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $archive.Dispose() }
    $unpack = Join-Path $stage 'unpack'
    # Read unmarked paths as ASCII so a missing UTF-8 flag makes verification fail, even on a Chinese PC.
    [IO.Compression.ZipFile]::ExtractToDirectory($staged,$unpack,[Text.Encoding]::ASCII)
    if (@(Get-ChildItem -LiteralPath $unpack -File -Recurse -Force).Count -ne $files.Count) { throw 'Unexpected ZIP file count' }
    foreach ($file in $files) {
        $original = (Get-FileHash -LiteralPath (Join-Path $folder $file) -Algorithm SHA256).Hash
        $extracted = (Get-FileHash -LiteralPath (Join-Path "$unpack\$name" $file) -Algorithm SHA256).Hash
        if ($original -ne $extracted) { throw "ZIP file mismatch in $file" }
    }
    $outFile = Join-Path $dist "$name.zip"
    [IO.File]::Copy($staged,$outFile,$true)
    $hash = (Get-FileHash -LiteralPath $outFile -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne (Get-FileHash -LiteralPath $staged -Algorithm SHA256).Hash) { throw 'ZIP copy mismatch' }
    [IO.File]::WriteAllText("$dist\SHA256SUMS.txt","$hash  $name.zip"+[Environment]::NewLine,$checksumText)
    Write-Host "Verified $outFile ($($files.Count) files, $($images.Count) offline screenshots)"
    Write-Host "SHA256 $hash"
} finally { Pop-Location }
