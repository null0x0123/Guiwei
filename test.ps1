#requires -Version 5.0
<#
.SYNOPSIS
    “归位” 1.10.0 模拟测试脚本。
.DESCRIPTION
    先按 build.ps1 的同一套编译依赖构建 bin\Guiwei.exe，再在 scratch-tests 中编译并运行
    状态、引擎、流程与离屏界面测试。默认不读取真实桌面图标，只有显式传入 -ReadDesktop
    才会编译并运行只读桌面检查。本脚本不运行主程序，也不运行安装器。
    兼容 Windows PowerShell 5.1 与 PowerShell 7+，本文件以 UTF-8 BOM 保存。
#>
param(
    [switch]$ReadDesktop
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptRoot = $PSScriptRoot
if ([string]::IsNullOrEmpty($scriptRoot)) {
    $scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Definition
}

$frameworkDir = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpfDir = Join-Path $frameworkDir 'WPF'
$cscPath = Join-Path $frameworkDir 'csc.exe'
$scratchDir = Join-Path $scriptRoot 'scratch-tests'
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

$mainCommonArgs = @(
    '/nologo',
    '/codepage:65001',
    '/platform:x64',
    '/target:winexe',
    '/optimize+',
    '/win32icon:Guiwei.ico',
    '/win32manifest:app.manifest'
)

$testCommonArgs = @(
    '/nologo',
    '/codepage:65001',
    '/platform:x64',
    '/target:exe',
    '/optimize+'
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

function Invoke-TestExe {
    param(
        [Parameter(Mandatory = $true)][string]$Description,
        [Parameter(Mandatory = $true)][string]$ExePath,
        [string[]]$Arguments = @()
    )
    Write-Host ("  run: " + $Description)
    $global:LASTEXITCODE = 0
    if ($Arguments -and $Arguments.Count -gt 0) {
        & $ExePath @Arguments
    }
    else {
        & $ExePath
    }
    if ($LASTEXITCODE -ne 0) {
        throw ("测试失败（" + $Description + "），退出码: " + $LASTEXITCODE)
    }
}

$exitCode = 0
$pushed = $false
try {
    if (-not (Test-Path -LiteralPath $cscPath -PathType Leaf)) {
        throw ("未找到系统自带的 .NET Framework 4.x x64 C# 编译器: " + $cscPath)
    }

    Push-Location -LiteralPath $scriptRoot
    $pushed = $true

    $required = @()
    foreach ($name in ($mainSources + $supportFiles + @(
        'Installer.cs',
        'InstallPath.cs',
        'Tests\EngineTests.cs',
        'Tests\StateTests.cs',
        'Tests\MotionTests.cs',
        'Tests\TestRunner.cs',
        'Tests\PathTests.cs',
        'Tests\Preview.cs',
        'Tests\FlowTests.cs',
        'Tests\ReadCheck.cs'
    ))) {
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
        throw ("缺少测试所需源文件: " + ($missing -join ', '))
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

    foreach ($dir in @($scratchDir, $binDir)) {
        if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
            New-Item -ItemType Directory -Path $dir | Out-Null
        }
    }

    $referenceArgs = @()
    foreach ($refPath in $referencePaths) {
        $referenceArgs += ('/reference:' + $refPath)
    }

    Write-Host '[1/7] 构建 bin\Guiwei.exe ...'
    Invoke-Csc '命令行入口' @('/nologo','/codepage:65001','/optimize+','/target:exe','/platform:x64','/out:scratch-tests\Command.exe','CommandLauncher.cs','Version.cs')
    $mainArgs = @('/resource:scratch-tests\Command.exe,Guiwei.Launcher')
    $mainArgs += $mainCommonArgs
    $mainArgs += '/out:scratch-tests\Guiwei.build.exe'
    $mainArgs += $referenceArgs
    $mainArgs += $mainSources
    Invoke-Csc '主程序 Guiwei.exe' $mainArgs
    Copy-Item -LiteralPath 'scratch-tests\Guiwei.build.exe' -Destination 'bin\Guiwei.exe' -Force
    Write-Host ("      输出: " + (Join-Path $binDir 'Guiwei.exe'))

    Write-Host '[2/7] 状态与引擎测试 ...'
    $stateEngineArgs = @()
    $stateEngineArgs += $testCommonArgs
    $stateEngineArgs += '/out:scratch-tests\StateEngineTests.exe'
    $stateEngineArgs += $referenceArgs
    $stateEngineArgs += @(
        'Model.cs',
        'State.cs',
        'Engine.cs',
        'Tests\EngineTests.cs',
        'Tests\StateTests.cs',
        'Tests\TestRunner.cs'
    )
    Invoke-Csc 'StateEngineTests.exe' $stateEngineArgs
    Invoke-TestExe 'StateTests 与 EngineTests' 'scratch-tests\StateEngineTests.exe'

    $motionArgs = $testCommonArgs + $referenceArgs + @(
        '/main:Guiwei.MotionTests', '/out:scratch-tests\MotionTests.exe',
        'Model.cs', 'Monitors.cs', 'Shell.cs', 'Flight.cs', 'DesktopMotion.cs', 'MotionGuard.cs', 'Tests\MotionTests.cs'
    )
    Invoke-Csc 'MotionTests.exe' $motionArgs
    Invoke-TestExe 'MotionTests 复原动画曲线' 'scratch-tests\MotionTests.exe'

    Write-Host '[3/7] 额外引擎测试 ...'
    $extraTestsPath = Join-Path $scriptRoot 'Tests\ExtraTests.cs'
    if (Test-Path -LiteralPath $extraTestsPath -PathType Leaf) {
        $extraArgs = @()
        $extraArgs += $testCommonArgs
        $extraArgs += '/main:Guiwei.ExtraTests'
        $extraArgs += '/out:scratch-tests\ExtraTests.exe'
        $extraArgs += $referenceArgs
        $extraArgs += @(
            'Model.cs',
            'Engine.cs',
            'Tests\ExtraTests.cs'
        )
        Invoke-Csc 'ExtraTests.exe' $extraArgs
        Invoke-TestExe 'ExtraTests 额外引擎测试' 'scratch-tests\ExtraTests.exe'
    }
    else {
        Write-Host '      未发现 Tests\ExtraTests.cs，已跳过。'
    }

    Write-Host '[4/7] 安装路径独立验证 ...'
    $pathArgs = @()
    $pathArgs += $testCommonArgs
    $pathArgs += '/main:GuiweiSetup.PathTests'
    $pathArgs += '/out:scratch-tests\PathTests.exe'
    $pathArgs += $referenceArgs
    $pathArgs += @(
        'Installer.cs','CommandAlias.cs',
        'Visuals.cs',
        'InstallPath.cs',
        'Version.cs',
        'Tests\PathTests.cs'
    )
    Invoke-Csc 'PathTests.exe' $pathArgs
    Invoke-TestExe 'PathTests 安装路径验证' 'scratch-tests\PathTests.exe'

    Write-Host '[5/7] 流程与安装卸载窗口离屏渲染测试 ...'
    $flowArgs = @('/resource:scratch-tests\Command.exe,Guiwei.Launcher')
    $flowArgs += $testCommonArgs
    $flowArgs += '/main:Guiwei.FlowTests'
    $flowArgs += '/resource:bin\Guiwei.exe,Guiwei.Payload'
        $flowArgs += '/resource:Guiwei.ico,Guiwei.Brand'
    $flowArgs += '/out:scratch-tests\FlowTests.exe'
    $flowArgs += $referenceArgs
    $flowArgs += $mainSources
    $flowArgs += @(
        'Installer.cs',
        'InstallPath.cs',
        'Tests\Preview.cs',
        'Tests\FlowTests.cs'
    )
    Invoke-Csc 'FlowTests.exe' $flowArgs
    $flowRunArgs = @('scratch-tests\flow')
    Invoke-TestExe 'FlowTests 演示窗口流程' 'scratch-tests\FlowTests.exe' $flowRunArgs

    Write-Host '[6/7] 预览离屏渲染 ...'
    $previewArgs = @()
    $previewArgs += $testCommonArgs
    $previewArgs += '/main:Guiwei.Preview'
    $previewArgs += '/out:scratch-tests\Preview.exe'
    $previewArgs += $referenceArgs
    $previewArgs += $mainSources
    $previewArgs += 'Tests\Preview.cs'
    Invoke-Csc 'Preview.exe' $previewArgs
    $previewRunArgs = @('scratch-tests\ui')
    Invoke-TestExe 'Preview 预览离屏渲染' 'scratch-tests\Preview.exe' $previewRunArgs

    Write-Host '[7/7] 真实桌面只读检查 ...'
    if ($ReadDesktop) {
        $readArgs = @()
        $readArgs += $testCommonArgs
        $readArgs += '/win32manifest:app.manifest'
        $readArgs += '/main:Guiwei.ReadCheck'
        $readArgs += '/out:scratch-tests\ReadCheck.exe'
        $readArgs += $referenceArgs
        $readArgs += $mainSources
        $readArgs += 'Tests\ReadCheck.cs'
        Invoke-Csc 'ReadCheck.exe' $readArgs
        Invoke-TestExe 'ReadCheck 只读桌面检查' 'scratch-tests\ReadCheck.exe'
    }
    else {
        Write-Host '      未指定 -ReadDesktop，已跳过，未读取真实桌面图标。'
    }

    Write-Host '全部模拟测试通过。'
}
catch {
    Write-Host ("测试失败: " + $_.Exception.Message) -ForegroundColor Red
    $exitCode = 1
}
finally {
    if ($pushed) {
        Pop-Location
    }
}
exit $exitCode
