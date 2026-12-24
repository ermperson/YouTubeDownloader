# Build YouTube Downloader from source.
# Requires Windows and .NET Framework 4.8 (its C# compiler ships with Windows 10/11).

$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path $compiler)) {
        throw "C# compiler not found: $compiler. Install .NET Framework 4.8."
    }
    if (-not (Test-Path "assets\app.ico")) {
        throw "assets\app.ico not found."
    }

    $sources = @(
        "src\Program.cs",
        "src\AssemblyInfo.cs",
        "src\Localization.cs",
        "src\Models.cs",
        "src\ProcessRunner.cs",
        "src\BrowserCookies.cs",
        "src\YtDlpService.cs",
        "src\History.cs",
        "src\Controls.cs",
        "src\AboutDialog.cs",
        "src\MainForm.cs"
    )

    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /langversion:5 /codepage:65001 `
        /out:"YouTubeDownloader.exe" `
        /win32icon:"assets\app.ico" `
        /win32manifest:"src\app.manifest" `
        /reference:System.dll `
        /reference:System.Core.dll `
        /reference:System.Windows.Forms.dll `
        /reference:System.Drawing.dll `
        /reference:System.Web.Extensions.dll `
        $sources

    if ($LASTEXITCODE -ne 0) {
        throw "Compilation failed (exit code $LASTEXITCODE)."
    }
    Write-Host "Built: YouTubeDownloader.exe" -ForegroundColor Green
}
finally {
    Pop-Location
}
