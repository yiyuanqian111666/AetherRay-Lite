param (
    [string]$PublishPath = '.\bin\v2rayN',
    [string]$OutputZip = '.\v2rayN.zip'
)

$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot

$publish = [System.IO.Path]::GetFullPath(
    (Join-Path $root $PublishPath)
)

$binRoot = [System.IO.Path]::GetFullPath(
    (Join-Path $root 'bin')
)

$binPrefix = $binRoot.TrimEnd('\') + '\'

if (!$publish.StartsWith(
    $binPrefix,
    [System.StringComparison]::OrdinalIgnoreCase
)) {
    throw "拒绝读取 bin 目录以外的发布路径：$publish"
}

$finalZip = [System.IO.Path]::GetFullPath(
    (Join-Path $root $OutputZip)
)

$tempZip = Join-Path $root (
    'AetherRay-' + [guid]::NewGuid().ToString('N') + '.tmp.zip'
)

try {
    Write-Host "`n========== 1. 检查发布目录 ==========" -ForegroundColor Cyan

    if (!(Test-Path -LiteralPath $publish -PathType Container)) {
        throw "发布目录不存在：$publish"
    }

    $required = @(
        'AetherRayLite.exe',
        'v2rayUpgrade.exe',
        'e_sqlite3.dll'
    )

    $files = @(Get-ChildItem -LiteralPath $publish -File)
    $directories = @(Get-ChildItem -LiteralPath $publish -Directory)

    if ($directories.Count -ne 0) {
        throw '发布目录存在未审核的子目录。'
    }

    if ($files.Count -ne $required.Count) {
        throw "发布文件数量异常。预期 $($required.Count)，实际 $($files.Count)。"
    }

    foreach ($name in $required) {
        $matches = @($files | Where-Object { $_.Name -ceq $name })

        if ($matches.Count -ne 1 -or $matches[0].Length -le 0) {
            throw "缺少文件或文件大小异常：$name"
        }

        Write-Host "$name : $($matches[0].Length) bytes" -ForegroundColor Green
    }

    Write-Host "`n========== 2. 创建 ZIP ==========" -ForegroundColor Cyan

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    $zipDirectory = Split-Path -Parent $finalZip

    if (!(Test-Path -LiteralPath $zipDirectory)) {
        New-Item -ItemType Directory -Path $zipDirectory -Force | Out-Null
    }

    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $publish,
        $tempZip,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )

    if (!(Test-Path -LiteralPath $tempZip -PathType Leaf)) {
        throw '临时 ZIP 创建失败。'
    }

    Write-Host "`n========== 3. 验证 ZIP 和 SHA256 ==========" -ForegroundColor Cyan

    $archive = [System.IO.Compression.ZipFile]::OpenRead($tempZip)

    try {
        $entries = @($archive.Entries)

        if ($entries.Count -ne $required.Count) {
            throw "ZIP 文件数量异常：$($entries.Count)"
        }

        foreach ($name in $required) {
            $entryMatches = @(
                $entries | Where-Object { $_.FullName -ceq $name }
            )

            if ($entryMatches.Count -ne 1) {
                throw "ZIP 缺少文件或存在重复文件：$name"
            }

            $sourceFile = Join-Path $publish $name
            $entry = $entryMatches[0]

            if ($entry.Length -ne (Get-Item -LiteralPath $sourceFile).Length) {
                throw "ZIP 文件长度不匹配：$name"
            }

            $sourceHash = (
                Get-FileHash -LiteralPath $sourceFile -Algorithm SHA256
            ).Hash

            $stream = $entry.Open()
            $sha = [System.Security.Cryptography.SHA256]::Create()

            try {
                $entryHash = [BitConverter]::ToString(
                    $sha.ComputeHash($stream)
                ).Replace('-', '')
            }
            finally {
                $stream.Dispose()
                $sha.Dispose()
            }

            if ($sourceHash -ne $entryHash) {
                throw "ZIP 内 SHA256 不匹配：$name"
            }

            Write-Host "$name : SHA256 一致" -ForegroundColor Green
        }
    }
    finally {
        $archive.Dispose()
    }

    Write-Host "`n========== 4. 替换正式 ZIP ==========" -ForegroundColor Cyan

    Move-Item -LiteralPath $tempZip -Destination $finalZip -Force

    Write-Host "`n========== 5. 最终结果 ==========" -ForegroundColor Cyan

    Get-Item -LiteralPath $finalZip |
        Select-Object FullName, Length, LastWriteTime

    Get-FileHash -LiteralPath $finalZip -Algorithm SHA256 |
        Select-Object Path, Hash

    Write-Host "`nAetherRay ZIP 打包及校验通过。" -ForegroundColor Green
}
catch {
    Write-Host "`n打包失败：$($_.Exception.Message)" -ForegroundColor Red
    throw
}
finally {
    if (Test-Path -LiteralPath $tempZip) {
        Remove-Item -LiteralPath $tempZip -Force
    }
}
