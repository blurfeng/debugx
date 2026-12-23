# Compiles Debugx with and without DEBUG_X and runs the EditMode / PlayMode tests on each Unity version,
# in throwaway projects outside the repository. Only starts Unity.exe on those projects, never touches an open editor.
# 在仓库外的临时工程里，对每个 Unity 版本做定义 / 不定义 DEBUG_X 的编译，并跑 EditMode / PlayMode 测试。
# 只用 Unity.exe 命令行打开临时工程，不碰已经开着的编辑器。
#
#   powershell -ExecutionPolicy Bypass -File Tools~\compile-and-test.ps1 [-Version 6000.3.28f1] [-WorkDir F:\dbxv]
#       [-Build [-Backend IL2CPP]]
#
# -Build also builds a Windows 64-bit player from every throwaway project and runs it once (Tools~\smoke\), which is the
# only check of #if !UNITY_EDITOR code. Mono unless -Backend IL2CPP (slower). The player writes its PlayerPrefs and
# persistentDataPath under the company "SmokeVerify"; both are removed afterwards.
# -Build 另外给每个临时工程打一个 Windows 64 位包并运行一次（Tools~\smoke\），#if !UNITY_EDITOR 的代码只有这样才查得到。
# 默认 Mono，-Backend IL2CPP 较慢。包的 PlayerPrefs 与 persistentDataPath 记在公司名 SmokeVerify 下，跑完删掉。
#
# Exit code 0 = every step passed; 1 = anything else. 退出码 0 = 每一步都通过；其余情况都是 1。
# It uses the committed DebugxLog.dll: after changing DebugxDll~/, rebuild and copy the DLL first.
# 用的是 Runtime 目录里现有的 DebugxLog.dll：改了 DebugxDll~/ 要先重建并拷回。
# Only one run at a time, ui-shots.ps1 included: a second one waits for the first.
# 和 ui-shots.ps1 合起来，同一时间只跑一份：后开的等前一个跑完。
param(
    # Editor versions to run. 要跑的编辑器版本。
    [string[]]$Version = @('2022.3.62f3', '6000.3.28f1'),
    # Keep it short: Unity's Library paths are deep. Default: <repo drive>\dbxv. 要短，Library 路径很深。
    [string]$WorkDir,
    # Folder that holds the Hub editor installs. Hub 安装编辑器的目录。
    [string]$EditorRoot,
    # Per step. 每一步的超时。
    [double]$TimeoutMinutes = 20,
    [switch]$Build,
    [ValidateSet('Mono', 'IL2CPP')][string]$Backend = 'Mono'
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
if ($PSBoundParameters.ContainsKey('Backend') -and -not $Build) { throw '-Backend 只和 -Build 一起用' }
# Player.log contains the player's path, and the build without DEBUG_X must not mention the plugin.
# Player.log 里有包的路径，而不定义 DEBUG_X 的包不能出现插件名。
if ($Build -and $WorkDir -match 'debugx') { throw "-Build 时工作目录的路径里不能含 debugx：$WorkDir" }
$company = 'SmokeVerify'

# "-File ... -Version a,b" arrives as one string. -File 方式传 a,b 时收到的是一个字符串。
$Version = @($Version | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ } | Select-Object -Unique)
if ($Version.Count -eq 0) { throw '没有指定 Unity 版本' }

$roots = if ($EditorRoot) { @($EditorRoot) } else { @('F:\Program Files\Unity\Hub\Editor', "$env:ProgramFiles\Unity\Hub\Editor") }

$marker = '.debugx-verify'
# Assemblies that must exist after a compile; the last two only with DEBUG_X.
# 编译后必须存在的程序集；后两个只在定义了 DEBUG_X 时存在。
$alwaysAssemblies = 'Debugx', 'Debugx.Editor', 'DebugxLog.Console', 'Debugx.Tests.Editor'
$debugxAssemblies = 'DebugxLog.Console.Runtime.UI', 'Debugx.Tests.PlayMode'

# Three projects per version (key = folder suffix), so switching DEBUG_X or adding the smoke scripts doesn't recompile what
# the other steps use. PlayMode goes before the build, which adds the smoke scripts to its project.
# 每个版本三个工程（键是目录后缀）：切换 DEBUG_X、加冒烟脚本时，不用重编译别的步骤要用的东西。PlayMode 排在打包之前：打包会往那个工程里加冒烟脚本。
$groups = [ordered]@{
    '-nodefine' = @(
        @{ Id = 'compile-nodefine'; Name = '编译（无 DEBUG_X）'; Define = $false }
    )
    '-build' = @(
        @{ Id = 'compile-debugx'; Name = '编译（DEBUG_X）'; Define = $true }
        @{ Id = 'playmode'; Name = 'PlayMode'; Platform = 'PlayMode' }
    )
    '' = @(
        @{ Id = 'editmode'; Name = 'EditMode'; Platform = 'EditMode'; Define = $true }
    )
}
if ($Build) {
    foreach ($suffix in '-nodefine', '-build') {
        $define = $suffix -eq '-build'
        $label = if ($define) { 'DEBUG_X' } else { '无 DEBUG_X' }
        $groups[$suffix] += @{ Id = 'build'; Name = "打包（$Backend，$label）"; Kind = 'build'; Define = $define }
        # The player runs for seconds; a hung one should not take the whole step timeout.
        # 包只跑几秒，卡住时不必等满整个超时。
        $groups[$suffix] += @{ Id = 'run'; Name = "运行（$Backend，$label）"; Kind = 'run'; Define = $define; Minutes = 2 }
    }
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
    # A -Build run leaves its player settings here. -Build 会在这里留下打包设置。
    if (Test-Path -LiteralPath "$proj\ProjectSettings\ProjectSettings.asset") {
        Remove-Item -LiteralPath "$proj\ProjectSettings\ProjectSettings.asset" -Force
    }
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
    # Shared with .github/workflows/unity.yml. 与 CI 工作流共用。
    $manifest = [IO.File]::ReadAllText("$PSScriptRoot\manifest.json").Replace('TEST_FRAMEWORK_VERSION', $testFramework)
    [IO.File]::WriteAllText("$proj\Packages\manifest.json", $manifest)
}

function Get-PersistentPath($run) { "$env:USERPROFILE\AppData\LocalLow\$company\$($run.Product)" }

# Everything the player (and the editor that built it) stored outside the work dir.
# 包（以及打它的编辑器）存在工作目录之外的东西。
function Clear-PlayerData($run) {
    foreach ($path in (Get-PersistentPath $run), "$env:TEMP\$company\$($run.Product)",
        "HKCU:\Software\$company\$($run.Product)", "HKCU:\Software\Unity\UnityEditor\$company\$($run.Product)") {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
    }
}

function Start-Step($run) {
    $step = $run.Queue.Dequeue()
    $proj = $run.Proj
    $exe = $run.Exe
    $run.Step = $step
    $run.Log = "$proj\logs\$($step.Id).log"
    $run.Xml = if ($step.Platform) { "$proj\logs\$($step.Id).xml" } else { $null }
    # A leftover log or result from the last run must never count. 上次留下的日志和结果绝不能算数。
    foreach ($old in $run.Log, $run.Xml) {
        if ($old -and (Test-Path -LiteralPath $old)) { Remove-Item -LiteralPath $old -Force }
    }

    if (-not $run.Results.Count) {
        # The project's first step: set the macro. A compile step also forces a full recompile; otherwise a reused project
        # compiles nothing and reports no warnings. The test project may compile just what changed: the others check warnings.
        # 工程的第一步：设好宏。编译步骤还要强制全量重编译，否则复用的工程什么都不编，警告也不会再打印。跑测的工程只编改过的就行，
        # 警告由另外两个工程查。
        if ($step.Define) { Set-Content -LiteralPath "$proj\Assets\csc.rsp" -Value '-define:DEBUG_X' -Encoding ASCII }
        foreach ($cache in "$proj\Library\Bee", "$proj\Library\ScriptAssemblies") {
            if (-not $step.Platform -and (Test-Path -LiteralPath $cache)) { Remove-Item -LiteralPath $cache -Recurse -Force }
        }
    }

    $unityArgs = @('-batchmode', '-nographics', '-projectPath', "`"$proj`"", '-logFile', "`"$($run.Log)`"")
    if ($step.Kind -eq 'run') {
        Clear-PlayerData $run
        $exe = "$proj\build\Smoke.exe"
        $unityArgs = @('-batchmode', '-nographics', '-logFile', "`"$($run.Log)`"")
    } elseif ($step.Kind -eq 'build') {
        # Added only now, so the compile step never sees them. 到这一步才放进去，编译那一步看不到它们。
        New-Item -ItemType Directory -Force -Path "$proj\Assets\Smoke\Editor" | Out-Null
        Copy-Item -LiteralPath "$PSScriptRoot\smoke\SmokeTest.cs" -Destination "$proj\Assets\Smoke"
        Copy-Item -LiteralPath "$PSScriptRoot\smoke\SmokeBuilder.cs" -Destination "$proj\Assets\Smoke\Editor"
        $asset = "$proj\Assets\DebugxSettings\Resources\DebugxProjectSettings.asset"
        [IO.File]::WriteAllText($asset, ([IO.File]::ReadAllText($asset) -replace 'logOutput: 0', 'logOutput: 1'))
        # An old player must never be the one that runs. 绝不能跑到上次的旧包。
        if (Test-Path -LiteralPath "$proj\build") { Remove-Item -LiteralPath "$proj\build" -Recurse -Force }
        $unityArgs += '-quit', '-executeMethod', 'SmokeBuilder.Build', '-smokeOut', "`"$proj\build\Smoke.exe`"",
            '-smokeBackend', $Backend, '-smokeCompany', $company, '-smokeProduct', $run.Product
    } elseif ($step.Platform) {
        # No -quit with -runTests. 跑测不能加 -quit。
        $unityArgs += '-runTests', '-testPlatform', $step.Platform, '-testResults', "`"$($run.Xml)`""
    } else {
        $unityArgs += '-quit'
    }

    Write-Host "[$($run.Version)] 开始：$($step.Name)"
    $run.Started = Get-Date
    $run.Proc = Start-Process -FilePath $exe -ArgumentList $unityArgs -PassThru
    $null = $run.Proc.Handle # Without this PowerShell 5.1 loses ExitCode. 否则 5.1 拿不到 ExitCode。
}

function Get-StepMinutes($step) {
    if ($step.Minutes) { [Math]::Min($step.Minutes, $TimeoutMinutes) } else { $TimeoutMinutes }
}

function Stop-Tree($proc) {
    # Only the process this script started, plus its children. 只结束本脚本启动的进程及其子进程。
    if (-not $proc.HasExited) {
        & taskkill.exe /PID $proc.Id /T /F | Out-Null
        $null = $proc.WaitForExit(10000)
    }
}

function Test-Build($run, $result, $lines) {
    if (-not ($lines -cmatch '^SMOKEBUILD result=Succeeded errors=0 ')) {
        $result.Problems += @('打包没有成功（日志里没有 result=Succeeded errors=0）') + @($lines -cmatch '^SMOKEBUILD result=' )
    }
    # The build report repeats compiler messages with a prefix: strip it so each one counts once.
    # 打包报告会带前缀重复编译器的消息：去掉前缀，一条只算一次。
    $own = '(Plugins[\\/]Debugx|DebugxSettings)[\\/]'
    $pluginWarnings = @($lines -match "$own.*\bwarning\b|\bwarning\b.*$own" -replace '^SMOKEBUILD-MSG \w+ \[[^\]]*\] ', '' | Sort-Object -Unique)
    if ($pluginWarnings.Count) {
        # Compiler warnings are listed with the step already. 编译器警告在这一步下面本来就会列出。
        $result.Problems += @("插件自己的警告 $($pluginWarnings.Count) 条") + @($pluginWarnings | Where-Object { $result.Warnings -notcontains $_ })
    }
    if (-not (Test-Path -LiteralPath "$($run.Proj)\build\Smoke.exe")) { $result.Problems += '没有打出 exe' }
    elseif ((Test-Path -LiteralPath "$($run.Proj)\build\GameAssembly.dll") -ne ($Backend -eq 'IL2CPP')) {
        $result.Problems += "打出来的包不是 $Backend 后端"
    }
}

function Test-Player($run, $result, $lines) {
    $exceptions = @(@($lines -cnotmatch '^SMOKE-FAIL') -cmatch 'Exception\b' | Select-Object -First 10)
    if ($exceptions.Count) { $result.Problems += @('Player.log 里有异常：') + $exceptions }
    $result.Problems += @($lines -cmatch 'SMOKE-FAIL')
    if (-not ($lines -cmatch 'SMOKE-done')) { $result.Problems += '冒烟脚本没有跑完' }

    # The build folder is new and the persistent data was removed before the run, so every file here is from this run.
    # 包目录是新打的、持久化目录运行前删过，这里的文件都是本次运行写的。
    $files = @(Get-ChildItem -LiteralPath @("$($run.Proj)\build", (Get-PersistentPath $run) | Where-Object { Test-Path -LiteralPath $_ }) -Recurse -File -Filter 'DebugxLog*.log')
    $result.Counts = "退出码 $($run.Proc.ExitCode) / 日志文件 $($files.Count) 个"

    if (-not $run.Step.Define) {
        if ($files.Count) { $result.Problems += @('不定义 DEBUG_X 却写了日志文件：') + @($files.FullName) }
        $hits = @($lines -match 'debugx' | Select-Object -First 5)
        if ($hits.Count) { $result.Problems += @('Player.log 里出现了 debugx：') + $hits }
        return
    }
    if (-not $files.Count) { $result.Problems += '没有写出日志文件'; return }
    $text = ''
    foreach ($file in $files) {
        $content = [IO.File]::ReadAllText($file.FullName)
        if (-not $content.StartsWith('==== Debugx Log ====')) { $result.Problems += "日志文件没有文件头：$($file.FullName)" }
        $text += $content
    }
    foreach ($mark in 'awake', 'log', 'warning', 'error', 'context', 'thread') {
        if ($text -notmatch "SMOKE-$mark\b") { $result.Problems += "日志文件里缺少 SMOKE-$mark" }
    }
    if ($text -match 'SMOKE-below-level') { $result.Problems += '低于最低级别的日志写进了日志文件' }
}

function Complete-Step($run, $timedOut) {
    $step = $run.Step
    $result = @{
        Name = $step.Name; Log = $run.Log; Xml = $run.Xml; Seconds = [int]((Get-Date) - $run.Started).TotalSeconds
        Problems = @(); Errors = @(); Warnings = @(); Counts = $null
    }
    $lines = @()
    if (Test-Path -LiteralPath $run.Log) { $lines = @(Get-Content -LiteralPath $run.Log -Encoding UTF8) }
    else { $result.Problems += '没有日志（程序没启动起来）' }
    $compiler = @($lines -cnotmatch '^SMOKEBUILD')
    $result.Errors = @($compiler -match '\berror CS\d+' | Sort-Object -Unique)
    $result.Warnings = @($compiler -match '\bwarning CS\d+' | Sort-Object -Unique)

    if ($timedOut) { $result.Problems += "超时（$(Get-StepMinutes $step) 分钟），已结束进程" }
    elseif ($run.Proc.ExitCode -ne 0) { $result.Problems += "$(if ($step.Kind -eq 'run') { '包' } else { 'Unity' }) 退出码 $($run.Proc.ExitCode)" }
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
    } elseif ($step.Kind -eq 'build') {
        Test-Build $run $result $lines
    } elseif ($step.Kind -eq 'run') {
        Test-Player $run $result $lines
        Clear-PlayerData $run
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

    # Nothing after a failed compile or build can run; report it as failed instead of starting it.
    # 编译或打包没过，后面的步骤跑不了，直接记失败。
    if (-not $step.Platform -and $result.Problems.Count) {
        while ($run.Queue.Count) {
            $skipped = $run.Queue.Dequeue()
            $run.Results += , @{ Name = $skipped.Name; Problems = @("未运行：$($step.Name)失败"); Errors = @(); Warnings = @(); Seconds = 0 }
        }
    }
}

# One Unity at a time, across both scripts. Unitys that start together rewrite the machine's license file together; when
# that breaks a read, every open editor, the user's own included, is told its license is gone and stops on a prompt.
# 两个脚本合起来，同时只开一个 Unity。几个一起启动会同时改写本机的许可证文件，只要有一次没读到，所有开着的编辑器（包括用户
# 自己的）都会收到“许可证没了”，停在提示窗上。
$lock = New-Object Threading.Mutex $false, 'DebugxUnityScripts'
try {
    if (-not $lock.WaitOne(0)) {
        Write-Host '另一个脚本正在用 Unity，等它跑完…'
        while (-not $lock.WaitOne(1000)) { } # Short waits keep Ctrl+C working. 每次只等一秒，Ctrl+C 才停得下来。
    }
} catch [Threading.AbandonedMutexException] { } # The other run was killed; the lock is ours. 前一个被强行结束，锁已经归我们。

$total = Get-Date
$runs = @(foreach ($ver in $Version) {
    $exe = $roots | ForEach-Object { "$_\$ver\Editor\Unity.exe" } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw "找不到 Unity $ver 的编辑器，查过：$($roots -join '；')。用 -EditorRoot 指定。" }
    foreach ($suffix in $groups.Keys) {
        # No dots: Unity turns them into underscores in persistentDataPath. 不能有点：Unity 在 persistentDataPath 里会把它换成下划线。
        $product = "Smoke-$ver$suffix".Replace('.', '_')
        $run = @{ Version = $ver; Exe = $exe; Proj = "$WorkDir\$ver$suffix"; Product = $product; Queue = New-Object Collections.Queue; Results = @(); Proc = $null }
        Initialize-Project $run.Proj $ver
        foreach ($step in $groups[$suffix]) { $run.Queue.Enqueue($step) }
        $run
    }
})

try {
    while (@($runs | Where-Object { $_.Proc -or $_.Queue.Count }).Count) {
        foreach ($run in $runs) {
            if (-not $run.Proc) {
                # Not before our last Unity has ended, see $lock. 上一个 Unity 结束了才开下一个，原因见 $lock。
                if ($run.Queue.Count -and -not ($runs | Where-Object { $_.Proc })) { Start-Step $run }
                continue
            }
            $timedOut = -not $run.Proc.HasExited -and ((Get-Date) - $run.Started).TotalMinutes -gt (Get-StepMinutes $run.Step)
            if ($timedOut) { Stop-Tree $run.Proc }
            if ($timedOut -or $run.Proc.HasExited) { Complete-Step $run $timedOut }
        }
        Start-Sleep -Seconds 1
    }
} finally {
    # Ctrl+C or a script error must not leave our Unity running. 中断或脚本出错时不能留下自己启动的 Unity。
    foreach ($run in $runs) { if ($run.Proc) { Stop-Tree $run.Proc } }
    if ($Build) {
        foreach ($run in $runs) { Clear-PlayerData $run }
        foreach ($path in "$env:USERPROFILE\AppData\LocalLow\$company", "$env:TEMP\$company", "HKCU:\Software\$company", "HKCU:\Software\Unity\UnityEditor\$company") {
            if ((Test-Path -LiteralPath $path) -and -not (Get-ChildItem -LiteralPath $path -Force)) { Remove-Item -LiteralPath $path -Force }
        }
    }
    $lock.ReleaseMutex()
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
