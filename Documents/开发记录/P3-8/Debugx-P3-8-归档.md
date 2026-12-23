# Debugx P3-8 在 CI 上编译并跑测试 · 开发项归档

- 所属计划书：[Debugx开发计划书](../../Debugx开发计划书.md)（P3 功能扩展）
- 需求单号：无
- 档位：〔Medium〕
- 分支 / 提交：`dev`；“【Tools】 P3-8 GitHub Actions 编译与跑测”
- 完成日期：2026-12-23
- 上线状态：不随包发布，没有记进 CHANGELOG；未改 DLL

> **工作流还没有在 GitHub 上跑过。** 只做了静态检查和本机检查脚本。要用户存好密钥并推送后才能跑通。

## 计划（原文）

审查第 15 条留下的。用 GameCI 在 2022.3 与 Unity 6 上各编译一次、跑 EditMode ／ PlayMode、打一次包。

- 沿用 `Tools~/compile-and-test.ps1` 的精简工程与 manifest，不直接用仓库的 `Packages/manifest.json`：那里有跟着 `main` 走的 unity-mcp 和固定的 test-framework 1.1.33。脚本本身只能在 Windows 上跑，而 GameCI 默认用 Linux 容器。
- 有几条测试依赖 Windows 的文件锁（日志文件改不了名、被另一个实例占用的那几条），要标明平台，在 Linux 上跳过。
- **已定**：没有配置密钥时自动跳过，不报失败。
- **要用户做**：把 Unity 许可证与账号存进 GitHub Secrets，再推送。AI 不能代填，也不推送，所以这一项只能写好并做静态检查，真正跑通要等用户。

> 文中的“已定”是 AI 按推荐定的。

## 实际做法

新增 `.github/workflows/unity.yml`，只能手动触发（`workflow_dispatch`）。注释里写了怎么改成推送或 PR 时触发。

三个作业：

1. **检查密钥**：缺邮箱、密码、许可证（或序列号）时，写一条说明，后面的作业跳过，不算失败。
2. **Unity**：2022.3.62f3、6000.3.28f1 各两份（定义与不定义 `DEBUG_X`），共 4 个。
   - 建精简工程（内容与本机脚本相同）。
   - 定义了 `DEBUG_X` 的那份先跑 EditMode、PlayMode，再核对两份结果 xml。
   - 打一个 Linux Mono 包，核对程序集，运行包，按本机脚本的规则查日志。
   - 结果与日志传成产物 `unity-<版本>-debugx-<true|false>`。
3. **保存作业日志**：打包时编辑器日志只打到步骤输出，没有文件。这个作业把跑完的作业日志下载下来，存成产物 `job-logs`。

其他改动：

- `Tools~/manifest.json`（新增）：精简工程的依赖清单，本机脚本和工作流共用。
- `Tools~/compile-and-test.ps1`：改为读这份清单。
- `Tools~/smoke/SmokeBuilder.cs`：打包目标改为当前目标平台。本机仍是 Windows，CI 上是 Linux。
- `LogOutputTests.cs`：3 条依赖 Windows 文件锁的测试加 `[UnityPlatform(RuntimePlatform.WindowsEditor)]`：
  - `RollFailure_CannotRename_KeepsWritingTheSameFile_ReportedOnce`
  - `RollFailure_ThenWriteFailure_EachReportedOnce`
  - `FileHeldByAnotherInstance_IsLeftAlone_AndALogOfItsOwnIsWritten`

与计划的出入：

- 打的是 Linux 包，不是 Windows 包。Linux 容器里打出的 Windows 包没法在 runner 上运行。Windows 包仍由本机脚本查。
- CI 上不查编译器警告，也不查“插件自己的警告”。builder 的日志在工作流里读不到。警告仍由本机脚本查。
- Unity 版本按“一个版本一个精简工程、分定义与否两份”分组，不照搬本机的三个工程。

自己定的事项（按推荐）：

- 镜像固定用第 4 代（`containerRegistryImageVersion: 4`）。Docker Hub 上两个版本的 `-4` 标签都在，`-3` 没有逐条确认。
- 测试加 `-nographics`，与本机一致。
- 关掉覆盖率（`coverageEnabled: false`）：精简工程没装覆盖率包。
- 不缓存 `Library`。跑得慢再加。
- 用 action 的大版本标签，不固定提交哈希。

## 查过的版本与来源（2026-12-23）

| 项 | 用的值 | 来源 |
|---|---|---|
| game-ci/unity-test-runner | `v4`（最新 4.4.1） | [action.yml](https://github.com/game-ci/unity-test-runner/blob/main/action.yml)、[标签](https://github.com/game-ci/unity-test-runner/tags)、[文档](https://game.ci/docs/github/test-runner) |
| game-ci/unity-builder | `v6`（最新 6.0.1） | [action.yml](https://github.com/game-ci/unity-builder/blob/main/action.yml)、[标签](https://github.com/game-ci/unity-builder/tags)、[文档](https://game.ci/docs/github/builder) |
| 实际传给 Unity 的参数 | — | game-ci/cli 的 [build.sh](https://github.com/game-ci/cli/blob/main/dist/platforms/ubuntu/steps/build.sh)、[test.sh](https://github.com/game-ci/cli/blob/main/dist/platforms/ubuntu/steps/test.sh) |
| actions/checkout | `v7` | [标签](https://github.com/actions/checkout/tags) |
| actions/upload-artifact | `v7` | [标签](https://github.com/actions/upload-artifact/tags) |
| 镜像 2022.3.62f3 | `base-4`、`linux-il2cpp-4` 存在 | [Docker Hub](https://hub.docker.com/r/unityci/editor/tags?name=2022.3.62f3) |
| 镜像 6000.3.28f1 | `base-4`、`linux-il2cpp-4` 存在 | [Docker Hub](https://hub.docker.com/r/unityci/editor/tags?name=6000.3.28f1) |

用到的输入名都在对应的 `action.yml` 里：

- test-runner：`projectPath`、`testMode`、`artifactsPath`、`coverageEnabled`、`customParameters`、`containerRegistryImageVersion`、`checkName`。
- builder：`projectPath`、`targetPlatform`、`buildMethod`、`versioning`、`allowDirtyBuild`、`containerRegistryImageVersion`、`customParameters`。
- upload-artifact：`name`、`path`。

## 静态检查

- YAML 能解析，三个作业都在。
- 各 `run` 步骤的脚本过了 `bash -n`。
- 本机没有 `actionlint`，没有下载。表达式与输入名是人工核对的。

## 测试结果

2026-12-23，本机，`compile-and-test.ps1 -Build`。用例条数与基线相同（308 / 310 / 27），没有跳过。

```
Unity 2022.3.62f3
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个
  [通过] EditMode  通过 308 / 失败 0 / 跳过 0 / 无结论 0
  [通过] PlayMode  通过 27 / 失败 0 / 跳过 0 / 无结论 0

Unity 6000.3.28f1
  [通过] 编译（无 DEBUG_X）  错误 0 / 警告 0
  [通过] 打包（Mono，无 DEBUG_X）  错误 0 / 警告 0
  [通过] 运行（Mono，无 DEBUG_X）  退出码 0 / 日志文件 0 个
  [通过] 编译（DEBUG_X）  错误 0 / 警告 0
  [通过] 打包（Mono，DEBUG_X）  错误 0 / 警告 0
  [通过] 运行（Mono，DEBUG_X）  退出码 0 / 日志文件 1 个
  [通过] EditMode  通过 310 / 失败 0 / 跳过 0 / 无结论 0
  [通过] PlayMode  通过 27 / 失败 0 / 跳过 0 / 无结论 0

结果：全部通过（总用时 77 秒）
```

**验收**：用户 2026-12-23 确认通过。工作流还没有在 GitHub 上跑过，留在计划书的“遗留与新需求”里。

## 完成审查

| 核对项 | 结论 |
|---|---|
| 改法按计划完成 | 文件已写好；跑通要等用户 |
| 测试通过 | 本机通过；CI 上未跑 |
| 公开接口 | 没动 |
| 回滚可行 | 还原本项提交 |

## 已知限制

- 工作流没有实际跑过。第一次跑可能要调整。
- Linux 上没跑过这些测试和冒烟包。可能还有别的只在 Windows 上成立的地方：查代码只找到文件锁这一类。
- 打包用 `linux-il2cpp` 镜像打 Mono 包，是否顺利未实测。
- 来自 fork 的 PR 拿不到密钥，会跳过。

## 要用户做的步骤

1. **拿许可证文件（个人版）**：Unity Hub → Preferences → Licenses → Add → Get a free personal license。Windows 上文件在 `C:\ProgramData\Unity\Unity_lic.ulf`。专业版不用文件，用序列号。
2. **存 Secrets**：GitHub 仓库 → Settings → Secrets and variables → Actions → New repository secret。
   - `UNITY_EMAIL`、`UNITY_PASSWORD`
   - 个人版：`UNITY_LICENSE`（`.ulf` 文件的全部内容）
   - 专业版：`UNITY_SERIAL`
3. **推送**。手动触发要求工作流文件在默认分支（`main`）上。只推 `dev` 时页面上没有按钮。
4. **跑一次**：仓库 → Actions → Unity → Run workflow → 选 `dev`。
5. **失败时先看**：
   - 出错的步骤和页面顶部的红色提示。
   - 激活许可证失败：核对 Secrets。
   - 测试失败：产物 `unity-<版本>-debugx-true` 里的 `tests/*.log` 与 `*results.xml`。
   - 打包失败：产物 `job-logs`。
   - 运行包失败：同名产物里的 `player.log`。

说明见 [GameCI 的激活文档](https://game.ci/docs/github/activation)。
