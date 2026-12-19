#requires -Version 5.0
<#
.SYNOPSIS
    “归位” 1.10.1 可重现构建脚本。
.DESCRIPTION
    使用 Windows 自带的 .NET Framework 4.x x64 C# 编译器（C# 5）构建主程序与安装包。
    兼容 Windows PowerShell 5.1 与 PowerShell 7+（pwsh），本文件以 UTF-8 BOM 保存。
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptRoot = $PSScriptRoot
if ([string]::IsNullOrEmpty($scriptRoot)) {
    $scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Definition
}

$frameworkDir = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpfDir = Join-Path $frameworkDir 'WPF'
$cscPath = Join-Path $frameworkDir 'csc.exe'
$scratchDir = Join-Path $scriptRoot 'scratch-build'
$binDir = Join-Path $scriptRoot 'bin'

$mainSources = @(
    'App.cs', 'RestoreCommand.cs', 'CommandAlias.cs',
    'Model.cs',
    'Monitors.cs',
    'Shell.cs',
    'Engine.cs',
    'State.cs',
    'Visuals.cs',
    'Flight.cs', 'DesktopMotion.cs', 'MotionGuard.cs',
    'MainWindow.cs',
    'LayoutView.cs', 'PreviewIcons.cs',
    'Version.cs'
)

$installerSources = @(
    'Visuals.cs',
    'Installer.cs', 'CommandAlias.cs',
    'InstallPath.cs',
    'Version.cs'
)

$supportFiles = @(
    'CommandLauncher.cs',
    'app.manifest',
    'Guiwei.ico'
)

$referencePaths = @(
    (Join-Path $frameworkDir 'System.dll'),
    (Join-Path $frameworkDir 'System.Core.dll'),
    (Join-Path $frameworkDir 'System.Xml.dll'),
    (Join-Path $frameworkDir 'System.Runtime.Serialization.dll'),
    (Join-Path $frameworkDir 'Microsoft.CSharp.dll'),
    (Join-Path $frameworkDir 'System.Drawing.dll'),
    (Join-Path $frameworkDir 'System.Windows.Forms.dll'),
    (Join-Path $frameworkDir 'System.Xaml.dll'),
    (Join-Path $wpfDir 'PresentationCore.dll'),
    (Join-Path $wpfDir 'PresentationFramework.dll'),
    (Join-Path $wpfDir 'WindowsBase.dll'),
    (Join-Path $wpfDir 'UIAutomationProvider.dll'),
    (Join-Path $wpfDir 'UIAutomationTypes.dll'),
    (Join-Path $wpfDir 'System.Printing.dll'),
    (Join-Path $wpfDir 'ReachFramework.dll')
)

function Invoke-Csc {
    param(
        [Parameter(Mandatory = $true)][string]$Description,
        [Parameter(Mandatory = $true)][string[]]$CscArguments
    )
    Write-Host ("  csc: " + $Description)
    $global:LASTEXITCODE = 0
    & $cscPath @CscArguments
    if ($LASTEXITCODE -ne 0) {
        throw ("csc 编译失败（" + $Description + "），退出码: " + $LASTEXITCODE)
    }
}

$exitCode = 0
try {
    if (-not (Test-Path -LiteralPath $cscPath -PathType Leaf)) {
        throw ("未找到系统自带的 .NET Framework 4.x x64 C# 编译器: " + $cscPath)
    }

    Push-Location -LiteralPath $scriptRoot
    try {
        $required = @()
        foreach ($name in ($mainSources + $installerSources + $supportFiles)) {
            if ($required -notcontains $name) {
                $required += $name
            }
        }

        $missing = @()
        foreach ($name in $required) {
            if (-not (Test-Path -LiteralPath (Join-Path $scriptRoot $name) -PathType Leaf)) {
                $missing += $name
            }
        }
        if ($missing.Count -gt 0) {
            throw ("缺少构建所需源文件: " + ($missing -join ', '))
        }

        $missingRefs = @()
        foreach ($refPath in $referencePaths) {
            if (-not (Test-Path -LiteralPath $refPath -PathType Leaf)) {
                $missingRefs += $refPath
            }
        }
        if ($missingRefs.Count -gt 0) {
            throw ("缺少 .NET Framework 依赖程序集: " + ($missingRefs -join ', '))
        }

        if (-not (Test-Path -LiteralPath $scratchDir -PathType Container)) {
            New-Item -ItemType Directory -Path $scratchDir | Out-Null
        }
        if (-not (Test-Path -LiteralPath $binDir -PathType Container)) {
            New-Item -ItemType Directory -Path $binDir | Out-Null
        }

        $commonArgs = @(
            '/nologo',
            '/codepage:65001',
            '/platform:x64',
            '/target:winexe',
            '/optimize+',
            '/win32icon:Guiwei.ico',
            '/win32manifest:app.manifest'
        )

        $referenceArgs = @()
        foreach ($refPath in $referencePaths) {
            $referenceArgs += ('/reference:' + $refPath)
        }

        $mainTempRelative = 'scratch-build\Guiwei.exe'
        $mainTempPath = Join-Path $scriptRoot $mainTempRelative
        $mainFinalPath = Join-Path $binDir 'Guiwei.exe'
        Invoke-Csc '命令行入口' @('/nologo','/codepage:65001','/optimize+','/target:exe','/platform:x64','/out:scratch-build\Command.exe','CommandLauncher.cs','Version.cs')
        $mainArgs = @('/resource:scratch-build\Command.exe,Guiwei.Launcher')
        $mainArgs += $commonArgs
        $mainArgs += ('/out:' + $mainTempRelative)
        $mainArgs += $referenceArgs
        $mainArgs += $mainSources

        Write-Host '[1/2] 编译主程序 Guiwei.exe ...'
        Invoke-Csc '主程序 Guiwei.exe' $mainArgs
        Copy-Item -LiteralPath $mainTempPath -Destination $mainFinalPath -Force
        Write-Host ("      输出: " + $mainFinalPath)

        $setupTempRelative = 'scratch-build\Guiwei-Setup-1.10.1.exe'
        $setupTempPath = Join-Path $scriptRoot $setupTempRelative
        $setupFinalRoot = Join-Path $scriptRoot 'Guiwei-Setup-1.10.1.exe'
        $setupFinalBin = Join-Path $binDir 'Guiwei-Setup-1.10.1.exe'
        $setupArgs = @()
        $setupArgs += $commonArgs
        $setupArgs += ('/out:' + $setupTempRelative)
        $setupArgs += '/resource:bin\Guiwei.exe,Guiwei.Payload'
        $setupArgs += '/resource:scratch-build\Command.exe,Guiwei.Launcher'
        $setupArgs += '/resource:Guiwei.ico,Guiwei.Brand'
        $setupArgs += $referenceArgs
        $setupArgs += $installerSources

        Write-Host '[2/2] 编译安装包 Guiwei-Setup-1.10.1.exe ...'
        Invoke-Csc '安装包 Guiwei-Setup-1.10.1.exe' $setupArgs
        Copy-Item -LiteralPath $setupTempPath -Destination $setupFinalRoot -Force
        Copy-Item -LiteralPath $setupTempPath -Destination $setupFinalBin -Force
        Write-Host ("      输出: " + $setupFinalRoot)
        Write-Host ("      输出: " + $setupFinalBin)
        Write-Host '构建完成。'
    }
    finally {
        Pop-Location
    }
}
catch {
    Write-Host ("构建失败: " + $_.Exception.Message) -ForegroundColor Red
    $exitCode = 1
}
exit $exitCode
