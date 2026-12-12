$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcApp = Join-Path $root "src\PlayHub.cs"
$srcStores = Join-Path $root "src\PlayHub.Stores.cs"
$srcServices = Join-Path $root "src\PlayHub.Services.cs"
$srcSetup = Join-Path $root "src\PlayHubInstaller.cs"
$icon = Join-Path $root "assets\games.ico"
$releaseDir = Join-Path $root "release"

New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

$outExe = Join-Path $releaseDir "PlayHub.exe"
$outSetup = Join-Path $releaseDir "PlayHub_Setup.exe"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$pf   = "C:\Windows\Microsoft.NET\assembly\GAC_MSIL\PresentationFramework\v4.0_4.0.0.0__31bf3856ad364e35\PresentationFramework.dll"
$wb   = "C:\Windows\Microsoft.NET\assembly\GAC_MSIL\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll"
$pc   = "C:\Windows\Microsoft.NET\assembly\GAC_64\PresentationCore\v4.0_4.0.0.0__31bf3856ad364e35\PresentationCore.dll"
$xaml = "C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Xaml\v4.0_4.0.0.0__b77a5c561934e089\System.Xaml.dll"

Write-Output "[1/2] Compiling PlayHub.exe..."
& $csc /nologo /target:winexe /platform:x64 /optimize+ /win32icon:"$icon" /out:"$outExe" `
    /r:"$pf" /r:"$wb" /r:"$pc" /r:"$xaml" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll `
    "$srcApp" "$srcStores" "$srcServices"

if ($LASTEXITCODE -ne 0 -or -not (Test-Path $outExe)) {
    throw "PlayHub.exe compilation failed with exit code $LASTEXITCODE"
}

Write-Output "[2/2] Compiling standalone PlayHub_Setup.exe..."
& $csc /nologo /target:winexe /platform:x64 /optimize+ /win32icon:"$icon" /out:"$outSetup" `
    /resource:"$outExe",PlayHub.exe /resource:"$icon",games.ico `
    /r:"$pf" /r:"$wb" /r:"$pc" /r:"$xaml" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll `
    "$srcSetup"

if ($LASTEXITCODE -ne 0 -or -not (Test-Path $outSetup)) {
    throw "PlayHub_Setup.exe compilation failed with exit code $LASTEXITCODE"
}

$appSize = [Math]::Round((Get-Item $outExe).Length / 1KB, 1)
$setupSize = [Math]::Round((Get-Item $outSetup).Length / 1KB, 1)
Write-Output "Build succeeded!"
Write-Output "  App:   $outExe ($appSize KB)"
Write-Output "  Setup: $outSetup ($setupSize KB)"
