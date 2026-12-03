param (
    [Parameter()]
    [ValidateNotNullOrEmpty()]
    [string]$OutputPath = '.\bin\v2rayN'
)

$ErrorActionPreference = 'Stop'

$projectRoot = $PSScriptRoot
$binRoot = [System.IO.Path]::GetFullPath(
    (Join-Path $projectRoot 'bin')
)
$outputFullPath = [System.IO.Path]::GetFullPath(
    (Join-Path $projectRoot $OutputPath)
)

$binPrefix = $binRoot.TrimEnd('\') + '\'

if (!$outputFullPath.StartsWith(
    $binPrefix,
    [System.StringComparison]::OrdinalIgnoreCase
)) {
    throw "拒绝清理 bin 目录以外的路径：$outputFullPath"
}

Write-Host '========== AetherRay Lite Build ==========' -ForegroundColor Cyan
Write-Host "输出目录：$outputFullPath"

if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '未找到 dotnet，请安装 .NET 8 SDK。'
}

# 仅清理本次指定的构建输出目录
if (Test-Path -LiteralPath $outputFullPath) {
    Remove-Item -LiteralPath $outputFullPath -Recurse -Force
}

New-Item -ItemType Directory -Path $outputFullPath -Force | Out-Null

$mainProject = Join-Path $projectRoot 'v2rayN\v2rayN.csproj'
$updaterProject = Join-Path $projectRoot 'v2rayUpgrade\v2rayUpgrade.csproj'

if (!(Test-Path -LiteralPath $mainProject)) {
    throw "主程序项目不存在：$mainProject"
}

if (!(Test-Path -LiteralPath $updaterProject)) {
    throw "更新器项目不存在：$updaterProject"
}

Push-Location $projectRoot

try {
    Write-Host "`n========== 1. 编译主程序 ==========" -ForegroundColor Cyan

    dotnet publish $mainProject `
        -c Release `
        -r win-x64 `
        --self-contained false `
        -p:PublishReadyToRun=true `
        -p:PublishSingleFile=true `
        -o $outputFullPath

    $mainExitCode = $LASTEXITCODE

    if ($mainExitCode -ne 0) {
        throw "主程序编译失败，退出代码：$mainExitCode"
    }

    Write-Host "`n========== 2. 编译更新器 ==========" -ForegroundColor Cyan

    dotnet publish $updaterProject `
        -c Release `
        -r win-x64 `
        --self-contained false `
        -p:PublishReadyToRun=true `
        -p:PublishSingleFile=true `
        -o $outputFullPath

    $updaterExitCode = $LASTEXITCODE

    if ($updaterExitCode -ne 0) {
        throw "更新器编译失败，退出代码：$updaterExitCode"
    }

    Write-Host "`n========== 3. 清理调试文件 ==========" -ForegroundColor Cyan

    Get-ChildItem -LiteralPath $outputFullPath -File |
        Where-Object {
            $_.Extension -in @('.pdb', '.xml')
        } |
        Remove-Item -Force

    Write-Host "`n========== 4. 构建输出 ==========" -ForegroundColor Cyan

    Get-ChildItem -LiteralPath $outputFullPath -File |
        Select-Object Name, Length

    Write-Host "`n构建成功。" -ForegroundColor Green
}
finally {
    Pop-Location
}
