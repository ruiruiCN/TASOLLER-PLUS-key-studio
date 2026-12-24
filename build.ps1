param(
    [switch]$Screenshots,
    [switch]$Test,
    [switch]$HardwareTest
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$refs = @('System.Xaml.dll',"$framework\WPF\PresentationCore.dll","$framework\WPF\PresentationFramework.dll","$framework\WPF\WindowsBase.dll") -join ','
$versionText = [IO.File]::ReadAllText("$PSScriptRoot\VERSION").Trim()
# Public tags use vMAJOR.MINOR.PATCH[-beta.N|-rc.N]. File versions are numeric.
if ($versionText -cnotmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})(?:-(beta|rc)\.([1-9][0-9]{0,3}))?$') {
    throw 'Invalid VERSION. Use e.g. 2.0.0-beta.1, 2.0.0-rc.1 or 2.0.0.'
}
$parts = @([int]$Matches[1],[int]$Matches[2],[int]$Matches[3])
if (($parts | Measure-Object -Maximum).Maximum -gt 65534) { throw 'Version component exceeds the Windows limit.' }
$release = $parts -join '.'
$revision = if ($Matches[4] -eq 'beta') { [int]$Matches[5] } elseif ($Matches[4] -eq 'rc') { 10000 + [int]$Matches[5] } else { 20000 }
$versionSource = @"
// Generated from VERSION by build.ps1
namespace Tslp {
    internal static partial class Product {
        internal const string Version = "$versionText";
        internal const string Assembly = "$release.0";
        internal const string File = "$release.$revision";
    }
}
"@
function Write-TslpVersion {
    [IO.File]::WriteAllText("$PSScriptRoot\build\Version.g.cs",$versionSource)
    $manifest = [IO.File]::ReadAllText("$PSScriptRoot\src\app.manifest").Replace('@VERSION@',"$release.$revision")
    [IO.File]::WriteAllText("$PSScriptRoot\build\app.manifest",$manifest)
}
function Invoke-TslpCompiler {
    & $csc /nologo /utf8output /optimize+ @args
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
}
function New-TslpIcon {
    Add-Type -AssemblyName System.Drawing
    $sizes = @(16,24,32,48,64,128,256)
    $parts = @()
    foreach ($size in $sizes) {
        $bitmap = [Drawing.Bitmap]::new($size,$size)
        $paint = [Drawing.Graphics]::FromImage($bitmap)
        $paint.SmoothingMode = 'AntiAlias'
        $paint.ScaleTransform($size/128.0,$size/128.0)
        $rect = [Drawing.Drawing2D.GraphicsPath]::new()
        $rect.AddArc(0,0,48,48,180,90)
        $rect.AddArc(80,0,48,48,270,90)
        $rect.AddArc(80,80,48,48,0,90)
        $rect.AddArc(0,80,48,48,90,90)
        $rect.CloseFigure()
        $bg = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(16,20,29))
        $paint.FillPath($bg,$rect)
        $fg = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(103,232,249))
        for ($z=0;$z -lt 5;$z++){
            $h = @(34,62,88,62,34)[$z]
            $paint.FillRectangle($fg,18+20*$z,(128-$h)/2,12,$h)
        }
        $stream = [IO.MemoryStream]::new()
        $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        $parts += ,$stream.ToArray()
        $stream.Dispose()
        $rect.Dispose()
        $paint.Dispose()
        $bitmap.Dispose()
        $bg.Dispose()
        $fg.Dispose()
    }
    $writer = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\build\app.ico"))
    try {
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]$sizes.Length)
        $offset=6+16*$sizes.Length
        for($i=0;$i -lt $sizes.Length;$i++){
            $sz=[byte]($sizes[$i] % 256)
            $writer.Write($sz)
            $writer.Write($sz)
            $writer.Write([uint16]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([int]$parts[$i].Length)
            $writer.Write([int]$offset)
            $offset+=$parts[$i].Length
        }
        foreach($bytes in $parts){$writer.Write([byte[]]$bytes)}
    } finally {$writer.Dispose()}
}
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path 'build','build\standalone' -Force | Out-Null
    New-TslpIcon
    Write-TslpVersion
    Invoke-TslpCompiler /platform:x86 /target:winexe /win32icon:build\app.ico /win32manifest:build\app.manifest /out:build\standalone\TslpStudio.exe '/resource:src\Main.xaml,Main.xaml' /reference:$refs build\Version.g.cs src\*.cs
    if ($Screenshots) {
        Invoke-TslpCompiler /platform:x86 /target:exe /define:UITEST /main:Tslp.Preview /out:build\Preview.exe '/resource:src\Main.xaml,Main.xaml' /reference:$refs build\Version.g.cs src\*.cs tests\Preview.cs
        & .\build\Preview.exe
        if ($LASTEXITCODE -ne 0) {throw 'Preview generation failed'}
    }
    if ($Test -or $HardwareTest) {
        Invoke-TslpCompiler /platform:x86 /target:exe /out:build\Tests.exe tests\Tests.cs src\Library.cs src\Panel.cs src\Keyboard.cs src\Engine.cs src\Device.cs src\DirectUsb.cs
        if($HardwareTest) {
            & .\build\Tests.exe .\build\standalone\TslpStudio.exe
        } else { & .\build\Tests.exe }
        if($LASTEXITCODE -ne 0){throw 'Test failure'}
        Invoke-TslpCompiler /platform:x86 /target:exe /out:build\LampPipe.exe tests\LampPipe.cs src\Panel.cs src\Keyboard.cs src\Engine.cs src\Device.cs src\DirectUsb.cs
        & .\build\LampPipe.exe
        if($LASTEXITCODE -ne 0){throw 'Lamp frame regression'}
    }
    if($HardwareTest) {
        Invoke-TslpCompiler /target:winexe /platform:x64 /out:build\Receiver64.exe '/reference:System.Drawing.dll,System.Windows.Forms.dll' tests\Receiver64.cs src\Panel.cs
        Invoke-TslpCompiler /platform:x86 /target:exe /out:build\CrossBit.exe src\Keyboard.cs src\Panel.cs tests\CrossBit.cs
        & .\build\CrossBit.exe .\build\Receiver64.exe
        if($LASTEXITCODE -ne 0){throw 'Foreground receiver test failed'}
        & .\build\CrossBit.exe .\build\Receiver64.exe global
        if($LASTEXITCODE -ne 0){throw 'Global receiver test failed'}
        Invoke-TslpCompiler /platform:x86 /target:exe /define:UITEST /main:Tslp.UIEntry /out:build\UITest.exe '/resource:src\Main.xaml,Main.xaml' /reference:$refs build\Version.g.cs src\*.cs tests\UITest.cs
        Push-Location build
        try {
            & .\UITest.exe
            if($LASTEXITCODE -ne 0){throw 'UI test failed'}
        }finally {Pop-Location}
    }

} finally {Pop-Location}
