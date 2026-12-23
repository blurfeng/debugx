# Takes pictures of the Debugx windows for development and the README: builds a throwaway project per Unity version, starts
# the editor on it WITH its window (not -batchmode), and Tools~\ui-shots\UiShots.cs saves each view in both skins and both
# languages, then quits. Never touches an open editor. Not part of the package.
# 给开发与 README 截 Debugx 界面的图：每个 Unity 版本建一个临时工程，带界面启动编辑器（不加 -batchmode），
# 由 Tools~\ui-shots\UiShots.cs 把各个画面按两种皮肤、两种语言存下来后退出。不碰已经开着的编辑器。不随包发布。
#
#   powershell -ExecutionPolicy Bypass -File Tools~\ui-shots.ps1 [-Version 6000.3.28f1] [-Out <dir>]
#       [-Only console,preferences] [-NoDefine]
#
# -NoDefine uses projects of their own without DEBUG_X; those files are named <language>-nodefine.
# -NoDefine 另用一组不定义 DEBUG_X 的工程，文件名在语言后面加 -nodefine。
#
# "game" is the in-game Console, taken while playing in the throwaway project; it has one look, so its files are named
# <version>-game-<screen>-<state>.
# “game” 是游戏内 Console，在临时工程里进 Play 截；它只有一种外观，文件名是 版本-game-屏幕-状态。
#
# "-Only settings-input -Version <one>" checks real clicks, drags and typing in the member table instead; leave the editor in
# front while it runs. It fails with what went wrong.
# “-Only settings-input -Version <一个版本>”检查在成员表里真的点击、拖动、打字，跑的时候让那个编辑器留在前台；出错时写明哪里不对。
#
# Files are named <version>-<view>-<skin>-<language>-<width>x<height>.png. Screens scaled above 100% are not supported:
# the editor's scale is a preference every Unity on the machine shares.
# 文件名是 版本-画面-皮肤-语言-宽x高.png。不支持缩放大于 100%：编辑器的缩放是本机所有 Unity 共用的偏好。
# Only one run at a time, compile-and-test.ps1 included: a second one waits for the first.
# 和 compile-and-test.ps1 合起来，同一时间只跑一份：后开的等前一个跑完。
param(
    [string[]]$Version = @('2022.3.62f3', '6000.3.28f1'),
    # Default: <WorkDir>\shots. 默认 <WorkDir>\shots。
    [string]$Out,
    # Views to take; all by default (see Views in UiShots.cs). 要截哪几个画面，默认全部（见 UiShots.cs 的 Views）。
    [string[]]$Only,
    # Without DEBUG_X. 不定义 DEBUG_X。
    [switch]$NoDefine,
    # As in compile-and-test.ps1. 同 compile-and-test.ps1。
    [string]$WorkDir,
    [string]$EditorRoot,
    [double]$TimeoutMinutes = 10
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
if (-not $Out) { $Out = "$WorkDir\shots" }
$Out = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out))
New-Item -ItemType Directory -Force -Path $Out | Out-Null

# "-File ... -Version a,b" arrives as one string. -File 方式传 a,b 时收到的是一个字符串。
function Split-List($values) { @($values | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ } | Select-Object -Unique) }
$Version = Split-List $Version
$Only = Split-List $Only
$roots = if ($EditorRoot) { @($EditorRoot) } else { @('F:\Program Files\Unity\Hub\Editor', "$env:ProgramFiles\Unity\Hub\Editor") }
$marker = '.debugx-verify'

function Initialize-Project($proj, $ver) {
    # Assets is deleted below, so refuse any folder these scripts did not create. 下面会删 Assets，不是脚本建的目录一律不碰。
    if ((Test-Path -LiteralPath $proj) -and -not (Test-Path -LiteralPath "$proj\$marker") -and (Get-ChildItem -LiteralPath $proj -Force)) {
        throw "目录非空且不是本脚本建的临时工程：$proj"
    }
    New-Item -ItemType Directory -Force -Path "$proj\logs", "$proj\ProjectSettings", "$proj\Packages" | Out-Null
    Set-Content -LiteralPath "$proj\$marker" -Value 'created by Tools~/ui-shots.ps1'
    if (Test-Path -LiteralPath "$proj\Assets") { Remove-Item -LiteralPath "$proj\Assets" -Recurse -Force }
    New-Item -ItemType Directory -Force -Path "$proj\Assets\Plugins", "$proj\Assets\UiShots\Editor" | Out-Null
    foreach ($dir in 'Plugins\Debugx', 'DebugxSettings') {
        Copy-Item -LiteralPath "$repo\Assets\$dir" -Destination "$proj\Assets\$dir" -Recurse -Force
    }
    foreach ($meta in 'Plugins.meta', 'Plugins\Debugx.meta', 'DebugxSettings.meta') {
        Copy-Item -LiteralPath "$repo\Assets\$meta" -Destination "$proj\Assets\$meta" -Force
    }
    Copy-Item -LiteralPath "$PSScriptRoot\ui-shots\UiShots.cs" -Destination "$proj\Assets\UiShots\Editor"
    # Named like the test assembly, which the plugin lets see its internals. 与测试程序集同名，插件对它开放 internal。
    Set-Content -LiteralPath "$proj\Assets\UiShots\Editor\Debugx.Tests.Editor.asmdef" -Encoding ASCII -Value ('{ "name": "Debugx.Tests.Editor", ' +
        '"references": ["Debugx", "Debugx.Editor", "DebugxLog.Console", "DebugxLog.Console.Runtime.UI"], "includePlatforms": ["Editor"] }')
    if (-not $NoDefine) { Set-Content -LiteralPath "$proj\Assets\csc.rsp" -Value '-define:DEBUG_X' -Encoding ASCII }
    Set-Content -LiteralPath "$proj\ProjectSettings\ProjectVersion.txt" -Value "m_EditorVersion: $ver" -Encoding ASCII
    $modules = 'imageconversion', 'imgui', 'jsonserialize', 'ui', 'uielements' | ForEach-Object { "    `"com.unity.modules.$_`": `"1.0.0`"" }
    [IO.File]::WriteAllText("$proj\Packages\manifest.json", "{`n  `"dependencies`": {`n$($modules -join ",`n")`n  }`n}`n")
}

# The same lock as in compile-and-test.ps1, which says why. 与 compile-and-test.ps1 同一把锁，原因写在那里。
$lock = New-Object Threading.Mutex $false, 'DebugxUnityScripts'
try {
    if (-not $lock.WaitOne(0)) {
        Write-Host '另一个脚本正在用 Unity，等它跑完…'
        while (-not $lock.WaitOne(1000)) { } # Short waits keep Ctrl+C working. 每次只等一秒，Ctrl+C 才停得下来。
    }
} catch [Threading.AbandonedMutexException] { } # The other run was killed; the lock is ours. 前一个被强行结束，锁已经归我们。

$runs = @(foreach ($ver in $Version) {
    $exe = $roots | ForEach-Object { "$_\$ver\Editor\Unity.exe" } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $exe) { throw "找不到 Unity $ver 的编辑器，查过：$($roots -join '；')。用 -EditorRoot 指定。" }
    $proj = "$WorkDir\$ver-shots$(if ($NoDefine) { '-nodefine' })"
    Initialize-Project $proj $ver
    $log = "$proj\logs\shots.log"
    if (Test-Path -LiteralPath $log) { Remove-Item -LiteralPath $log -Force }
    $unityArgs = @('-projectPath', "`"$proj`"", '-logFile', "`"$log`"", '-ignorecompilererrors',
        '-executeMethod', 'UiShots.Run', '-shotsOut', "`"$Out`"")
    if ($Only) { $unityArgs += '-shotsOnly', ($Only -join ',') }
    @{ Version = $ver; Exe = $exe; Log = $log; Proc = $null; Args = $unityArgs }
})

# Only a process this script started, plus its children. 只结束本脚本启动的进程及其子进程。
function Stop-Run($run) {
    & taskkill.exe /PID $run.Proc.Id /T /F | Out-Null
    $null = $run.Proc.WaitForExit(10000)
    $run.Stopped = $true
}

# Switching the skin in an editor also writes the theme preference, which every Unity on the machine shares: note it now
# and put it back afterwards. The value is read by its name (EditorPrefs "UserSkin" plus Unity's hash of it): listing
# that key's thousands of values can take minutes.
# 在编辑器里换皮肤会顺带写主题偏好，本机所有 Unity 共用：先记下，跑完放回去。按值名直接读（EditorPrefs 的 UserSkin 加 Unity
# 算出的哈希）：列出那个键下的成千上万个值可能要几分钟。
$skinName = 'UserSkin_h307680651'
$prefsKey = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Unity Technologies\Unity Editor 5.x')
$skinBefore = $prefsKey.GetValue($skinName)

$started = Get-Date
$failed = 0
try {
    # One after another, never together, see $lock. 一个接一个，不能一起开，原因见 $lock。
    foreach ($run in $runs) {
        $begun = Get-Date
        $run.Proc = Start-Process -FilePath $run.Exe -ArgumentList $run.Args -PassThru
        $null = $run.Proc.Handle # Without this PowerShell 5.1 loses ExitCode. 否则 5.1 拿不到 ExitCode。
        Write-Host "[$($run.Version)] 开始"
        while (-not $run.Proc.HasExited -and ((Get-Date) - $begun).TotalMinutes -lt $TimeoutMinutes) {
            Start-Sleep -Seconds 2
            # With compile errors the method never runs and the editor just stays open. 有编译错误时方法不会执行，编辑器会一直开着。
            if ((Test-Path -LiteralPath $run.Log) -and
                (Select-String -LiteralPath $run.Log -Pattern '\berror CS\d+' -Quiet)) { break }
        }
        if (-not $run.Proc.HasExited) { Stop-Run $run }
    }
} finally {
    foreach ($run in $runs) { if ($run.Proc -and -not $run.Proc.HasExited) { Stop-Run $run } }
    if ($null -eq $skinBefore) { $prefsKey.DeleteValue($skinName, $false) }
    else { $prefsKey.SetValue($skinName, $skinBefore, [Microsoft.Win32.RegistryValueKind]::DWord) }
    $lock.ReleaseMutex()
}

foreach ($run in $runs) {
    $lines = @()
    if (Test-Path -LiteralPath $run.Log) { $lines = @(Get-Content -LiteralPath $run.Log -Encoding UTF8) }
    $count = @($lines -cmatch '^UISHOTS ').Count
    $problems = @($lines -cmatch '^UISHOTS-FAIL|\berror CS\d+' | Sort-Object -Unique)
    if ($run.Stopped) { $problems += "超时（$TimeoutMinutes 分钟）、编译失败或被中断，已结束进程" }
    elseif ($run.Proc.ExitCode -ne 0) { $problems += "Unity 退出码 $($run.Proc.ExitCode)" }
    if (-not $count) { $problems += '一张图都没有截出来' }
    if ($problems.Count) { $failed++ }
    Write-Host "[$($run.Version)] $(if ($problems.Count) { '失败' } else { '完成' })：$count 张（日志：$($run.Log)）"
    foreach ($line in $problems) { Write-Host "    $line" }
}
Write-Host "`n图片在 $Out（总用时 $([int]((Get-Date) - $started).TotalSeconds) 秒）"
if ($failed) { exit 1 }
exit 0
