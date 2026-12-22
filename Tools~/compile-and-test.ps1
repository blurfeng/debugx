# Compiles Debugx with and without DEBUG_X and runs the EditMode / PlayMode tests on each Unity version,
# in throwaway projects outside the repository. Only starts Unity.exe on those projects, never touches an open editor.
# 在仓库外的临时工程里，对每个 Unity 版本做定义 / 不定义 DEBUG_X 的编译，并跑 EditMode / PlayMode 测试。
# 只用 Unity.exe 命令行打开临时工程，不碰已经开着的编辑器。
#
#   powershell -ExecutionPolicy Bypass -File Tools~\compile-and-test.ps1 [-Version 6000.3.28f1] [-WorkDir F:\dbxv]
#
# Exit code 0 = every step passed; 1 = anything else. 退出码 0 = 每一步都通过；其余情况都是 1。
# It uses the committed DebugxLog.dll: after changing DebugxDll~/, rebuild and copy the DLL first.
# 用的是 Runtime 目录里现有的 DebugxLog.dll：改了 DebugxDll~/ 要先重建并拷回。
# shortcut: no lock on the work dir, so never run two copies against the same -WorkDir.
# shortcut: 工作目录没有加锁，同一个 -WorkDir 不能同时跑两份。
param(
    # Editor versions to run, in parallel. 要跑的编辑器版本，并行执行。
    [string[]]$Version = @('2022.3.62f3', '6000.3.28f1'),
    # Keep it short: Unity's Library paths are deep. Default: <repo drive>\dbxv. 要短，Library 路径很深。
    [string]$WorkDir,
    # Folder that holds the Hub editor installs. Hub 安装编辑器的目录。
    [string]$EditorRoot,
    # Per step. 每一步的超时。
    [double]$TimeoutMinutes = 20
)

$ErrorActionPreference = 'Stop'
trap { Write-Host "脚本出错：$_`n$($_.ScriptStackTrace)"; exit 1 }
if ([Console]::IsOutputRedirected) { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false }

$repo = Split-Path -Parent $PSScriptRoot
if (-not $WorkDir) { $WorkDir = Join-Path (Split-Path -Qualifier $repo) 'dbxv' }
$WorkDir = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($WorkDir))
if (($WorkDir.TrimEnd('\') + '\').StartsWith($repo.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw "工作目录必须在仓库外：$WorkDir"
}

# "-File ... -Version a,b" arrives as one string. -File 方式传 a,b 时收到的是一个字符串。
$Version = @($Version | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ } | Select-Object -Unique)
if ($Version.Count -eq 0) { throw '没有指定 Unity 版本' }

$roots = if ($EditorRoot) { @($EditorRoot) } else { @('F:\Program Files\Unity\Hub\Editor', "$env:ProgramFiles\Unity\Hub\Editor") }

$marker = '.debugx-verify'
# Assemblies that must exist after a compile; the last two only with DEBUG_X.
# 编译后必须存在的程序集；后两个只在定义了 DEBUG_X 时存在。
$alwaysAssemblies = 'Debugx', 'Debugx.Editor', 'DebugxLog.Console', 'Debugx.Tests.Editor'
$debugxAssemblies = 'DebugxLog.Console.Runtime.UI', 'Debugx.Tests.PlayMode'

# Two projects per version (key = folder suffix), so the compile without DEBUG_X runs alongside the DEBUG_X steps instead
# of ahead of them. The tests stay in the DEBUG_X project: they need its compile first.
# 每个版本两个工程（键是目录后缀）：不定义 DEBUG_X 的编译与 DEBUG_X 的几步并行，不用排在前面。测试依赖 DEBUG_X 的编译，留在同一个工程。
$groups = [ordered]@{
    '-nodefine' = @(
        @{ Id = 'compile-nodefine'; Name = '编译（无 DEBUG_X）'; Define = $false }
    )
    '' = @(
        @{ Id = 'compile-debugx'; Name = '编译（DEBUG_X）'; Define = $true }
        @{ Id = 'editmode'; Name = 'EditMode'; Platform = 'EditMode' }
        @{ Id = 'playmode'; Name = 'PlayMode'; Platform = 'PlayMode' }
    )
}

function Initialize-Project($proj, $ver) {
    # Assets is deleted below, so refuse any folder this script did not create.
    # 下面会删 Assets，所以不是本脚本建的目录一律不碰。
    if ((Test-Path -LiteralPath $proj) -and -not (Test-Path -LiteralPath "$proj\$marker") -and (Get-ChildItem -LiteralPath $proj -Force)) {
        throw "目录非空且不是本脚本建的临时工程：$proj"
    }
    New-Item -ItemType Directory -Force -Path "$proj\logs", "$proj\ProjectSettings", "$proj\Packages" | Out-Null
    Set-Content -LiteralPath "$proj\$marker" -Value 'created by Tools~/compile-and-test.ps1'

    # Re-copy from scratch so files deleted in the repository disappear here too. Library is kept, and unchanged files
    # keep their timestamps, so Unity does not reimport them.
    # 整个重拷，仓库里删掉的文件这里也会消失。Library 保留，没改过的文件时间戳不变，Unity 不会重新导入。
    if (Test-Path -LiteralPath "$proj\Assets") { Remove-Item -LiteralPath "$proj\Assets" -Recurse -Force }
    New-Item -ItemType Directory -Force -Path "$proj\Assets\Plugins" | Out-Null
    foreach ($dir in 'Plugins\Debugx', 'DebugxSettings', 'Tests') {
        Copy-Item -LiteralPath "$repo\Assets\$dir" -Destination "$proj\Assets\$dir" -Recurse -Force
    }
    foreach ($meta in 'Plugins.meta', 'Plugins\Debugx.meta', 'DebugxSettings.meta', 'Tests.meta') {
        Copy-Item -LiteralPath "$repo\Assets\$meta" -Destination "$proj\Assets\$meta" -Force
    }

    # Without ProjectVersion.txt Unity treats this as a new project and rewrites the manifest.
    # 没有 ProjectVersion.txt 时 Unity 会当成新工程，改写 manifest。
    Set-Content -LiteralPath "$proj\ProjectSettings\ProjectVersion.txt" -Value "m_EditorVersion: $ver" -Encoding ASCII
    # Unity 6 ships test-framework 1.6.0 and has no textrendering module. Unity 6 内置 1.6.0，且没有 textrendering 模块。
    $testFramework = if ($ver -like '6000.*') { '1.6.0' } else { '1.1.33' }
    Set-Content -LiteralPath "$proj\Packages\manifest.json" -Encoding ASCII -Value @"
{
  "dependencies": {
    "com.unity.test-framework": "$testFramework",
    "com.unity.modules.imgui": "1.0.0",
    "com.unity.modules.jsonserialize": "1.0.0",
    "com.unity.modules.ui": "1.0.0",
    "com.unity.modules.uielements": "1.0.0"
  }
}
"@
}

function Start-Step($run) {
    $step = $run.Queue.Dequeue()
    $proj = $run.Proj
    $run.Step = $step
    $run.Log = "$proj\logs\$($step.Id).log"
    $run.Xml = if ($step.Platform) { "$proj\logs\$($step.Id).xml" } else { $null }
    # A leftover log or result from the last run must never count. 上次留下的日志和结果绝不能算数。
    foreach ($old in $run.Log, $run.Xml) {
        if ($old -and (Test-Path -LiteralPath $old)) { Remove-Item -LiteralPath $old -Force }
    }

    $unityArgs = @('-batchmode', '-nographics', '-projectPath', "`"$proj`"", '-logFile', "`"$($run.Log)`"")
    if ($step.Platform) {
        # No -quit with -runTests. 跑测不能加 -quit。
        $unityArgs += '-runTests', '-testPlatform', $step.Platform, '-testResults', "`"$($run.Xml)`""
    } else {
        $unityArgs += '-quit'
        if ($step.Define) {
            Set-Content -LiteralPath "$proj\Assets\csc.rsp" -Value '-define:DEBUG_X' -Encoding ASCII
        } else {
            Remove-Item -LiteralPath "$proj\Assets\csc.rsp", "$proj\Assets\csc.rsp.meta" -Force -ErrorAction SilentlyContinue
        }
        # Force a full recompile; otherwise a reused project compiles nothing and reports no warnings.
        # 强制全量重编译；否则复用的工程什么都不编，警告也不会再打印。
        foreach ($cache in "$proj\Library\Bee", "$proj\Library\ScriptAssemblies") {
            if (Test-Path -LiteralPath $cache) { Remove-Item -LiteralPath $cache -Recurse -Force }
        }
    }

    Write-Host "[$($run.Version)] 开始：$($step.Name)"
    $run.Started = Get-Date
    $run.Proc = Start-Process -FilePath $run.Exe -ArgumentList $unityArgs -PassThru
    $null = $run.Proc.Handle # Without this PowerShell 5.1 loses ExitCode. 否则 5.1 拿不到 ExitCode。
}

function Stop-Tree($proc) {
    # Only the process this script started, plus its children. 只结束本脚本启动的进程及其子进程。
    if (-not $proc.HasExited) {
        & taskkill.exe /PID $proc.Id /T /F | Out-Null
        $null = $proc.WaitForExit(10000)
    }
}

function Complete-Step($run, $timedOut) {
    $step = $run.Step
    $result = @{
        Name = $step.Name; Log = $run.Log; Xml = $run.Xml; Seconds = [int]((Get-Date) - $run.Started).TotalSeconds
        Problems = @(); Errors = @(); Warnings = @(); Counts = $null
    }
    $lines = @()
    if (Test-Path -LiteralPath $run.Log) { $lines = @(Get-Content -LiteralPath $run.Log -Encoding UTF8) }
    else { $result.Problems += '没有日志（Unity 没启动起来）' }
    $result.Errors = @($lines -match '\berror CS\d+' | Sort-Object -Unique)
    $result.Warnings = @($lines -match '\bwarning CS\d+' | Sort-Object -Unique)

    if ($timedOut) { $result.Problems += "超时（$TimeoutMinutes 分钟），已结束进程" }
    elseif ($run.Proc.ExitCode -ne 0) { $result.Problems += "Unity 退出码 $($run.Proc.ExitCode)" }
    if ($result.Errors.Count) { $result.Problems += "编译错误 $($result.Errors.Count) 条" }

    if ($step.Platform) {
        if (-not (Test-Path -LiteralPath $run.Xml)) {
            $result.Problems += '没有结果 xml'
        } else {
            $xml = New-Object Xml.XmlDocument
            $xml.Load($run.Xml)
            $root = $xml.'test-run'
            $result.Counts = "通过 $($root.passed) / 失败 $($root.failed) / 跳过 $($root.skipped) / 无结论 $($root.inconclusive)"
            if ([int]$root.passed -eq 0) { $result.Problems += '没有任何用例通过（测试没跑起来？）' }
            if ([int]$root.failed -gt 0 -or "$($root.result)" -like 'Failed*') { $result.Problems += "测试结果 $($root.result)" }
            foreach ($case in $xml.SelectNodes("//test-case[starts-with(@result,'Failed')]")) {
                $message = "$($case.failure.message.InnerText)".Trim() -replace '\s*\r?\n\s*', ' | '
                $result.Problems += "失败用例：$($case.fullname) —— $message"
            }
        }
    } else {
        $expected = $alwaysAssemblies
        if ($step.Define) { $expected += $debugxAssemblies }
        foreach ($name in $alwaysAssemblies + $debugxAssemblies) {
            $exists = Test-Path -LiteralPath "$($run.Proj)\Library\ScriptAssemblies\$name.dll"
            if (($expected -contains $name) -and -not $exists) { $result.Problems += "没有编出程序集 $name" }
            if (($expected -notcontains $name) -and $exists) { $result.Problems += "不该编出的程序集 $name（DEBUG_X 没切换成功）" }
        }
    }

    # No compiler error to explain the failure: show the end of the log. 失败了却没有编译错误时，附上日志末尾。
    if ($result.Problems.Count -and -not $result.Errors.Count -and -not $result.Counts -and $lines.Count) {
        $result.Problems += @('日志末尾：') + @($lines | Where-Object { $_.Trim() } | Select-Object -Last 15)
    }

    $run.Results += , $result
    $run.Proc = $null
    $state = if ($result.Problems.Count) { '失败' } else { '通过' }
    Write-Host "[$($run.Version)] $state：$($step.Name)（$($result.Seconds) 秒）"

    # Tests cannot run if the DEBUG_X compile failed; report them as failed instead of starting Unity.
    # DEBUG_X 编译没过就跑不了测试，直接记失败。
    if ($step.Define -and $result.Problems.Count) {
        while ($run.Queue.Count) {
            $skipped = $run.Queue.Dequeue()
            $run.Results += , @{ Name = $skipped.Name; Problems = @('未运行：DEBUG_X 编译失败'); Errors = @(); Warnings = @(); Seconds = 0 }
        }
    }
}

$total = Get-Date
$runs = @(foreach ($ver in $Version) {
    $exe = $roots | ForEach-Object { "$_\$ver\Editor\Unity.exe" } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw "找不到 Unity $ver 的编辑器，查过：$($roots -join '；')。用 -EditorRoot 指定。" }
    foreach ($suffix in $groups.Keys) {
        $run = @{ Version = $ver; Exe = $exe; Proj = "$WorkDir\$ver$suffix"; Queue = New-Object Collections.Queue; Results = @(); Proc = $null }
        Initialize-Project $run.Proj $ver
        foreach ($step in $groups[$suffix]) { $run.Queue.Enqueue($step) }
        $run
    }
})

try {
    while (@($runs | Where-Object { $_.Proc -or $_.Queue.Count }).Count) {
        foreach ($run in $runs) {
            if (-not $run.Proc) {
                if ($run.Queue.Count) { Start-Step $run }
                continue
            }
            $timedOut = -not $run.Proc.HasExited -and ((Get-Date) - $run.Started).TotalMinutes -gt $TimeoutMinutes
            if ($timedOut) { Stop-Tree $run.Proc }
            if ($timedOut -or $run.Proc.HasExited) { Complete-Step $run $timedOut }
        }
        Start-Sleep -Seconds 1
    }
} finally {
    # Ctrl+C or a script error must not leave our Unity running. 中断或脚本出错时不能留下自己启动的 Unity。
    foreach ($run in $runs) { if ($run.Proc) { Stop-Tree $run.Proc } }
}

$failed = 0
Write-Host "`n==================== 汇总 ===================="
foreach ($run in $runs) {
    Write-Host "`nUnity $($run.Version)  （工程：$($run.Proj)）"
    foreach ($result in $run.Results) {
        if ($result.Problems.Count) { $failed++; $state = '[失败]' } else { $state = '[通过]' }
        $detail = if ($result.Counts) { $result.Counts } elseif ($result.Log) { "错误 $($result.Errors.Count) / 警告 $($result.Warnings.Count)" } else { '' }
        Write-Host "  $state $($result.Name)  $detail  （$($result.Seconds) 秒）"
        foreach ($line in $result.Problems) { Write-Host "         $line" }
        foreach ($line in $result.Errors) { Write-Host "         $line" }
        foreach ($line in $result.Warnings) { Write-Host "         $line" }
        if ($result.Log) { Write-Host "         日志：$($result.Log)" }
    }
}
$verdict = if ($failed) { "失败：$failed 步没过" } else { '全部通过' }
Write-Host "`n结果：$verdict（总用时 $([int]((Get-Date) - $total).TotalSeconds) 秒）"
if ($failed) { exit 1 }
exit 0
