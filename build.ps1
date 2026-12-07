# 编译 AutoClicker.exe（使用 Windows 自带的 C# 5 编译器，无需安装 .NET SDK）
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "找不到 C# 编译器：$csc"
}

$sources = Get-ChildItem -Path (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }
$output = Join-Path $root 'AutoClicker.exe'

& $csc /nologo /target:winexe /platform:anycpu /optimize+ /utf8output `
    /out:"$output" `
    /win32icon:"$root\app.ico" `
    /win32manifest:"$root\app.manifest" `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    $sources

if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码 $LASTEXITCODE"
}

Copy-Item -Path (Join-Path $root 'app.config') -Destination ($output + '.config') -Force

Write-Host "已生成 $output"
