#region AuthorInfo

////////////////////////////////////////////////////////////////////////////////////////////////////
// Author: Blur Feng
// Time: 20230109
// Version: 2.5.0.0
// Description:
// The debug log is managed according to its members.use macro "DEBUG_X" open the functional.
// 此插件用于以成员的方式管理调试日志。使用宏"DEBUG_X"来开启功能。
// ** 为了 Unity 使用 Debugx 类的 Log 方法时堆栈能在 Debugx.Log 为止阻断，必须构建封装的 DebugxLog.dll **
////////////////////////////////////////////////////////////////////////////////////////////////////
// 版本号使用规范：大版本前后不兼容.新功能.小功能或功能更新.bug修复
////////////////////////////////////////////////////////////////////////////////////////////////////
// **** Update log ****
////////////////////
// Version: 1.0.0.0 20220829
// 1.创建插件。成员数据的配置功能，打印Log功能。
////////////////////
// Version: 1.1.0.0 20220830
// 1.新增类LogOutput，用于到处Log数据到本地txt文件。
// 2.新增AdminInfo成员用于管理者打印，此成员不受开关影响。
// 3.默认成员配置文件中增加 Blur 成员。
// 4.修复在Window中移除一个成员时，移除的对应FadeArea不正确的问题。
// 5.创建新成员时，设置默认signature且设置logSignature=true。
// 6.通过 Tools/Debugx/CreateDebugxManager 创建Manager时，配置当前debugxMemberConfig为DebugxEditorLibrary.DebugxMemberConfigDefault。
// 7.增加logThisKeyMemberOnly参数，用于设置仅打印某个Key的成员Log。LogAdm不受影响，LogMasterOnly为设置logThisKeyMemberOnly为MasterKey的快速开关。
// 8.DebugxManager的Inspector界面更新。
// 9.新增ActionHandler类，用于创建Action事件。
// 10.新增DebugxTools类，提供一些可用的工具方法。
// 11.修复一些Bug。
////////////////////
// Version: 1.1.1.0 20220903
// 1.新增功能，在Editor编辑器启动时，初始化调试成员配置到Debux，保证在编辑器非游玩时也能使用Debux.Log()。
// 2.DebugxMemberWindow改名为DebugxSettingWindow，调整窗口内容，优化代码。
// 3.Debugx.dll中修改Dictionary为List。为了DOTS等某些情况下，不支持Dictionary的情况。
// 4.LogOutput类，新增绘制Log到屏幕功能，在DebugxManager上设置是否绘制。
////////////////////
// Version: 2.0.0.0 20220911
// 1.DebugxMemberConfig类改名为DebugxProjectSettings，增加更多成员字段；创建对应配置用类DebugxProjectSettingsAsset，用于生成.asset文件在编辑器中配置。
// 2.设置界面从EditorWindow改为SettingsProvider，在Editor->ProjectSetting->Debugx中设置。设置内容调整。
// 3.新增界面 PreferencesDebugx 在 Editor->Preferences->Debugx 目录下。可以让不同用户配置本地化的内容，比如一些成员在自己设备的项目中仅想看到自己打印的Log。
// 4.DebugxManager成员打印开关相关功能转移到新窗口DebugxConsole；DebugxManager在游戏运行时自动创建，不需要再默认创建并保存到场景中。
// 5.新增ColorDispenser类，用于在Member创建时分配一个颜色。
// 6.增加配置辅助功能，重置配置，快速设置全部成员开关，颜色重置和自动分配等。
// 7.编辑器配置界面，适应Dark和Light编辑器皮肤。
// 8.文件夹整理，类重命名，代码整理优化。
////////////////////
// Version: 2.0.1.0 20220920
// 1.GUI界面更新，颜色调整。
// 2.移除DebugxEditorConfig类。
// FixBug
// 1.修复在安卓平台时Application.consoleLogPath获取为空导致无法输出Log文件的问题。
// 2.用户手册名称更新，去除中文。防止一些因中文路径导致打包失败。
// 3.替换掉 new() 的语法，防止低版本的C#报错。
// 4.修复DebugxProjectSettings自动创建流程相关的Bug。
// 5.修复ProjectSettings界面中数组越界Bug。
////////////////////
// Version: 2.0.2.0 20221031
// 1.未注册成员进行打印功能，新增allowUnregisteredMember字段，用于配置是否允许没有注册者打印内容。
// FixBug
// 1.修复某些情况下DebugxProjectSettings初始化时无法通过Resources.Load加载，导致的各类问题。
// 2.DebugxProjectSettingsAsset配置资源加载和创建流程更新，尝试修复配置被重置为空的问题。
////////////////////
// Version: 2.1.0.0 20230103
// 1.菜单栏新增CreateDebugxProjectSettingsAsset方法用于创建配置资源文件。
// 2.DebugxProjectSettingsProvider项目设置界面优化。
// 3.Log方法扩展，可以输入Signature签名来代替Key作为成员参数。
// 4.DebugxBurst更新，移除会导致DOTS项目编译报错的方法。
// FixBug
// 1.在没有DebugxProjectSettings.asset文件时，如果编辑器启动或代码重编译，会导致Resources.Load方法报错堆栈溢出的问题修复。
//   复现流程为在Editor启动方法中或代码编译时，新创建了DebugxProjectSettings.asset资源并保存后，直接调用Resources.Load方法加载此资源。
// 2.修复每次代码重编译时DebugxProjectSettingsAsset资源都被重新创建的默认资源覆盖的bug。
////////////////////
// Version: 2.1.1.0 20250528
// 1.注释添加英文，README更新。界面根据系统语言切换中英文。
// 2.默认关闭测试打印和输出Log文件。修复两处单词拼写错误。
// 3.代码整理。
////////////////////
// Version: 2.2.0.0 20260131
// 1.Debugx 改名为 DebugxBase，在 Unity 中根据当前成员自动生成子类 Debugx 和每个成员的快速调用方法。
// 2.ActionHandler 和 DebugxTools 类转移到 Unity 中，因为和 dll 无关。
// 3.整体代码整理，规范化。命名空间整理。
////////////////////
// Version: 2.2.1.0 20260202
// 1.整理项目代码，拆分类到不同脚本。
////////////////////
// Version: 2.3.3.0
// 1.修复应用配置后运行时成员开关失效、Preferences 批量开关不生效等编辑器交互问题。
// 2.成员遍历补充空元素判空；SetMemberEnable 未初始化时补充告警。
// 3.日志文件输出改为按需刷盘；正则由 DebugxTag 常量动态构造，避免不同步。
// 4.代码整理，版本号同步。
////////////////////
// Version: 2.4.0.0 20260704
// 1.新增结构化日志事件 Debugx.OnRawLog，在唯一日志收口点 LogCreator 携带成员 key/签名/颜色/header/网络标签/LogType/原始 message/最终显示串，供 Debugx Console 等工具以完整成员元数据消费日志。无订阅者时不构造负载，开销近似为零。
// 2.新增 Debugx.IsDebugxTagged 方法，将 [Debugx] 标签判定收敛一处，供外部（如 Console 双通道去重）复用，与 DebugxTag 常量保持同步。
// 3.LogCreator 调整为锁内拼串、锁外派发事件并在 unityLogger.Log 之前触发，保证「事件→同线程紧邻的 logMessageReceived 回调」顺序；网络标签只求值一次。
// 4.退役旧的屏幕 IMGUI 日志覆盖层（LogOutput.DrawGUI），由运行时 UIToolkit 版 Debugx Console 取代；LogOutput 移除整段 Draw Logs（含 message 路径里的 HandleDrawLogs 调用）。
// 5.移除项目设置 drawLogToScreen / restrictDrawLogCount / maxDrawLogs 三字段（Unity 侧同步移除镜像/设置UI/Prefs/序列化键）。
// 6.审查修复：LogCreator 日志文本内嵌时间戳与 OnRawLog.Timestamp 改为单次取值，避免跨秒边界不一致；运行时成员开关表 _memberEnables 的所有读写（OnAwake/ResetToDefault/SetMemberEnable/MemberIsEnable）加锁，防止后台线程产生日志读表时与主线程改开关并发访问 Dictionary。
////////////////////
// Version: 2.4.0.1
// 审查修复（DLL）：
// 1.LogCreator 在加锁前先对 message.ToString() 求值，避免被打印对象的 ToString() 再打日志时同线程重入 Monitor 破坏共享 _logSb，导致外层日志文本被截断/错乱。
// 2.LogOutput 的 _writer/_savePath 读写纳入 _locker，修复关闭/重启录制与（可能来自后台线程的）LogCallBack 写文件的竞态；_savePath 仅在写入流就绪后发布，维持 "_savePath 非空 ⇒ _writer 有效" 不变式。
// 3.LogOutput 裁剪颜色标签的正则改为匹配任意 <color=...> 标签（含 8 位 RGBA 与命名颜色），不再只认 6 位十六进制。
// 4.性能：日志拼串改为链式 Append 去插值临时串；tag 存在性判定由正则改为 Ordinal IndexOf；文件名/时间戳用 InvariantCulture；DateTime.Now 仅在需要时取值。
// 5.整理：DebugxBurst 改为 static class；ContainsMemberKey 简化；LogCallBack 移除不可达的 File.AppendText 回退分支；_regexMessageCut 加 RegexOptions.Compiled。
////////////////////
// Version: 2.4.0.2
// 1.DLL 工程定义 DEBUG_X 宏。此前 DLL 构建未定义该宏，DLL 内部对 [Conditional("DEBUG_X")] 方法的调用全被编译剔除：DebugxBurst 的 Log/LogWarning/LogError 为空方法，"找不到成员 key/签名"等内部警告从不出现。
// 2.未注册 key/签名与成员配置缺失的警告改为同一条消息只警告一次（OnAwake 时清空），避免缺失的成员让它的每条日志都多一条警告。
// 3.LogOutput 录制结束的 "logOutput over" 提示由 Warning 改为普通 Log。
// 4.LogOutput.RecordStart 先存档上次会话遗留的非空 DebugxLog.log（崩溃、进程被杀时 RecordOver 未执行），以其最后写入时间命名，不再被 FileMode.Create 清空；无法存档时改为追加写入。存档逻辑与 RecordOver 共用 ArchiveLogFile。
// 5.LogOutput 改订阅 Application.logMessageReceivedThreaded：logMessageReceived 只在主线程触发，子线程打的日志此前进不了文件。子线程的行帧号写 "-"（Time.frameCount 只能在主线程读）。
// 6.LogOutput.RecordStart 只保留最近 20 个存档日志（DebugxLog-*.log），更早的删除，避免日志文件无限累积。
////////////////////
// Version: 2.4.0.3
// 1.SetServerCheck 设置的判断方法抛异常时不再从 Debugx.Log 抛进调用方：该条日志按无网络标记打印，并经 Unity 原生日志只警告一次。
// 2.SetServerCheck(null) 改为清除判断方法；Debugx.OnDestroy（运行结束）时也会清除，关闭域重载时不再带进下一次运行。
// 3.LogOutput 写入 Exception / Assert 时也按 Error 的设置附带堆栈；堆栈另起一行，不再接在消息末尾，堆栈后照旧只空一行；堆栈为空时不再多写空行。
// 4.LogOutput 写文件失败（如磁盘已满）时每次录制只报告一次，且在锁外报告：此前每写一条日志都多一条报错，而这条报错本身带 [Debugx] 标签，又会回到同一个回调。RecordOver 刷盘失败时也会关闭文件并报告，不再把异常抛进 DebugxManager.OnDestroy。
// 5.新增 LogOutput.Flush()，立即把缓冲中的日志行写入文件；DebugxManager 在应用暂停（如移动端切到后台）时调用，避免后台被杀时丢失最后一段普通日志。
// 6.DebugxRawLog 新增 MessageText（LogCreator 已算好的 message.ToString()，null 消息为空串），并新增带该参数的构造函数，原构造函数保留。Console 采集器改用它，不再对 message 二次调用 ToString()。
// 7.LogOutput 录制结束的 "logOutput over" 提示在 Debugx.enableLog 关闭时不再打印。
// 8.注释改正（不影响代码）：DebugxBurst 写清调用处被 Burst 编译时不输出，去掉已过时的 Entities.ForEach 说法；DebugxProjectSettings.DebugxTag 写明 LogOutput 用 Regex.Escape 构造匹配，改标签无需同步改 LogOutput。
// 9.LogOutput 无论 recordAllNonDebugxLogs 是否开启，都写入非 Debugx 的 Error、Exception、Assert；该开关只决定是否另外写入非 Debugx 的普通日志和警告。
////////////////////
// Version: 2.5.0.0
// 1.LogOutput 在日志回调里写文件失败时，报告改为经主线程的 SynchronizationContext（RecordStart 时取得）推迟到下一帧、在回调之外打出：Unity 不会把回调里打的日志再传给托管订阅者，两个 Debugx Console 此前都看不到这条报告。RecordOver 与 Flush 会立即补发还没打出的报告；每次录制仍只报告一次。
// 2.LogOutput 的日志文件开头写入 App 版本、Unity 版本、设备型号、系统、内存与分辨率，与第一条日志一起写入，没有日志的运行仍不留下文件。
// 3.LogOutput 单个日志文件达到 20 MB 时存档并换新文件，换文件时同样清理旧存档；换文件失败时继续写现有的文件，每次录制只尝试并报告一次。
// 4.新增 LogOutput.IsRecording：当前是否正在写日志文件。
// 5.修复上一次录制没有正常结束且写入流已损坏时，RecordStart 无法开始新的录制。
// 6.Log / LogWarning / LogError（key 与 signature 两族）各新增一个带 UnityEngine.Object context 的重载，参数顺序同 Debug.Log(message, context)，透传给 unityLogger。此前 Debugx.Log(1, msg, obj) 也能编译，但 obj 被隐式转成 bool 当作 showTime；现在会选中新重载。已销毁的物体视为没有 context，在后台线程打日志也不会因此抛异常。
// 7.DebugxRawLog 新增 Context（该日志的 context 物体引用，没有时为 null）与带该参数的构造函数，原有两个构造函数保留。
// 8.修复两个游戏实例共用日志目录时，后启动的实例追加写入同一个 DebugxLog.log，日志被先启动的实例覆盖。现在 DebugxLog.log 无法存档或新建时，另写一个带时间戳的文件，并打一条 Warning 写明文件名。几个实例同时启动或退出、抢同一个带时间戳的文件名时，换下一个名字，不再报错。
// 9.修复在 MonoBehaviour 的构造函数或字段初始化器里打的日志进不了日志文件，还会在下一行前留下残缺文字、使之后的日志订阅者收不到这条：此时不能读取 Time.frameCount，帧号改写 "-"。
// 10.新增成员的最低日志级别：枚举 DebugxLogLevel、DebugxMemberInfo.minLevelDefault、Debugx.SetMemberMinLevel 与 Debugx.MemberMinLevel。低于该级别的成员日志不打印；先看成员开关，再看级别。LogAdm 与未注册成员不受影响。
////////////////////////////////////////////////////////////////////////////////////////////////////

#endregion

using System;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using System.Collections.Generic;

namespace DebugxLog
{
    /// <summary>
    /// Debugx Core Utility Class.
    /// Debugx核心工具类。
    /// Unity 中会继承此类自动创建 Debugx 类，根据当前成员配置生成快速调用方法，比如 LogJack()。
    /// </summary>
    public static class Debugx
    {
        // Debugx, debug extension utility class.
        // Debugx，调试扩展工具类。

        // Add the macro "DEBUG_X" in U3D project to enable the feature methods.
        // 在U3D项目中添加宏“DEBUG_X”开启功能方法。

        private static DebugxProjectSettings Settings => DebugxProjectSettings.Instance;
        private static DebugxMemberInfo AdminInfo => Settings != null ? Settings.AdminInfo : _adminInfoDefault;
        private static readonly DebugxMemberInfo _adminInfoDefault = new DebugxMemberInfo(0, "Admin");

        private static Func<bool> _serverCheckDelegate;
        private static readonly StringBuilder _logSb = new StringBuilder();
        // Protect shared StringBuilder in logging path.
        // 保护日志路径中的共享 StringBuilder，避免并发污染。
        private static readonly object _logSbLocker = new object();

        private static readonly Dictionary<int, bool> _memberEnables = new Dictionary<int, bool>();
        private static readonly Dictionary<int, DebugxLogLevel> _memberMinLevels = new Dictionary<int, DebugxLogLevel>();
        // Guards _memberEnables and _memberMinLevels: logs can be produced (and MemberIsEnable read) on background threads
        // while the main thread mutates the maps via OnAwake / SetMemberEnable / ResetToDefault. Dictionary is not
        // thread-safe, so a concurrent read during a resize/clear could throw or read a torn value.
        // 保护 _memberEnables 与 _memberMinLevels：后台线程可能在产生日志（读 MemberIsEnable）的同时，主线程经 OnAwake /
        // SetMemberEnable / ResetToDefault 修改这两张表。Dictionary 非线程安全，并发读遇到扩容/清空可能抛异常或读到撕裂值。
        private static readonly object _memberEnablesLocker = new object();

        // "Not found" warnings already printed this run. Each distinct message is reported once, so a missing member
        // doesn't add a warning to every one of its logs. Cleared in OnAwake; also used as its own lock.
        // 本次运行已打印过的"找不到"类警告。同一条消息只报一次，避免缺失的成员让它的每条日志都多一条警告。在 OnAwake 时清空，同时用作自身的锁。
        private static readonly HashSet<string> _warnedOnce = new HashSet<string>();
        // _warnedOnce entry for "the server check threw" (one warning per run, see WarnServerCheckThrew).
        // _warnedOnce 中代表“服务器判断方法抛了异常”的条目（每次运行只警告一次，见 WarnServerCheckThrew）。
        private const string ServerCheckThrewKey = "Debugx.SetServerCheck threw";

        /// <summary>
        /// Master switch for logging.
        /// Log总开关。
        /// </summary>
        public static bool enableLog = true;

        /// <summary>
        /// Master switch for member logs.
        /// 成员Log总开关。
        /// </summary>
        public static bool enableLogMember = true;

        /// <summary>
        /// Allow unregistered members to print logs.
        /// 允许没有注册成员进行打印。
        /// </summary>
        public static bool allowUnregisteredMember = true;

        /// <summary>
        /// Only print logs for this key.
        /// 0 means off; when set to another key, only logs for this key will be printed if the corresponding member info exists.
        /// This value can only be set after turning off logMasterOnly.
        /// 仅打印此Key的Log。
        /// 0为关闭，设置其他Key时，只有此Key对应的成员信息确实存在，才会只打印此Key的成员Log。
        /// 必须关闭logMasterOnly后才能设置此值
        /// </summary>
        public static int logThisKeyMemberOnly;

        /// <summary>
        /// Structured raw log event. Fired once at the single logging funnel (LogCreator), on the same thread and
        /// immediately before UnityEngine.Debug.unityLogger.Log, carrying member metadata + the original message +
        /// the final composed string + the context object. Intended for tooling such as the Debugx Console to consume
        /// logs with full member metadata (instead of re-parsing the formatted text). Only meaningful while DEBUG_X is
        /// defined (the whole logging path compiles out otherwise). When there is no subscriber the payload is not even
        /// constructed, so the cost is near zero.
        /// 结构化原始日志事件。在唯一日志收口点（LogCreator）中、于同一线程且紧邻 UnityEngine.Debug.unityLogger.Log
        /// 之前触发一次，携带成员元数据 + 原始 message + 拼好的最终显示串 + context 物体。供 Debugx Console 等工具以完整成员元数据消费日志
        /// （而非对格式化文本做正则反解）。仅在定义了 DEBUG_X 时有意义（否则整条日志路径被编译掉）。
        /// 无订阅者时连负载都不会构造，开销近似为零。
        /// </summary>
        public static event Action<DebugxRawLog> OnRawLog;

        /// <summary>
        /// Whether a log message string was produced by Debugx (i.e. it contains the DebugxTag).
        /// Lets consumers de-duplicate: a message captured from Application.logMessageReceived that is Debugx-tagged
        /// has already been delivered via OnRawLog and should not be counted a second time. Centralizing the check
        /// here keeps it in sync with DebugxTag (mirrors the tag regex in LogOutput).
        /// 判断一条日志字符串是否由 Debugx 产生（即包含 DebugxTag）。
        /// 供消费方去重：从 Application.logMessageReceived 捕获到、且带 Debugx 标签的消息，已经通过 OnRawLog 投递过，
        /// 不应重复计入。判定收敛在此处，与 DebugxTag 保持同步（对应 LogOutput 中的标签正则）。
        /// </summary>
        /// <param name="message">The log message string to test. 待检测的日志字符串。</param>
        /// <returns>True if the message carries the DebugxTag. 若消息带有 DebugxTag 则为 true。</returns>
        public static bool IsDebugxTagged(string message)
        {
            return !string.IsNullOrEmpty(message) && message.Contains(DebugxProjectSettings.DebugxTag);
        }

        /// <summary>
        /// OnAwake lifecycle method.
        /// Awake 生命周期方法。
        /// </summary>
        public static void OnAwake()
        {
            ResetToDefault();

            lock (_warnedOnce)
            {
                _warnedOnce.Clear();
            }

            if (Settings != null && Settings.members != null)
            {
                lock (_memberEnablesLocker)
                {
                    foreach (var info in Settings.members)
                    {
                        if (info == null) continue;

                        // 配置数据异常出现重复 key 时，后值覆盖前值，避免抛出重复 key 异常。
                        _memberEnables[info.key] = info.enableDefault;
                        _memberMinLevels[info.key] = info.minLevelDefault;
                    }
                }
            }
        }

        /// <summary>
        /// OnDestroy lifecycle method.
        /// OnDestroy 生命周期方法。
        /// </summary>
        public static void OnDestroy()
        {
            ResetToDefault();

            // The check belongs to the run that just ended; with domain reload off it would otherwise reach into the next one.
            // 判断方法属于刚结束的这次运行；关闭域重载时，否则它会被带进下一次运行。
            _serverCheckDelegate = null;
        }

        /// <summary>
        /// Reset data to defaults in Settings.
        /// 重置数据到Settings中Default。
        /// </summary>
        public static void ResetToDefault()
        {
            if (Settings != null)
            {
                enableLog = Settings.enableLogDefault;
                enableLogMember = Settings.enableLogMemberDefault;
                allowUnregisteredMember = Settings.allowUnregisteredMember;
                logThisKeyMemberOnly = Settings.logThisKeyMemberOnlyDefault;
            }

            lock (_memberEnablesLocker)
            {
                _memberEnables.Clear();
                _memberMinLevels.Clear();
            }
        }

        /// <summary>
        /// Set member switch during game runtime.
        /// 在游戏运行时设置成员开关。
        /// </summary>
        /// <param name="key">The key of the member to set. 成员的Key。</param>
        /// <param name="enable">Whether to enable or disable the member log. 是否启用该成员的日志。</param>
        [Conditional("DEBUG_X")]
        public static void SetMemberEnable(int key, bool enable)
        {
            // _memberEnables 仅在 OnAwake（游戏运行时）填充。未初始化时给出告警而非静默失败。
            // _memberEnables is populated only in OnAwake (at runtime). Warn instead of failing silently when uninitialized.
            bool uninitialized;
            bool missingKey = false;
            lock (_memberEnablesLocker)
            {
                uninitialized = _memberEnables.Count == 0;
                if (!uninitialized)
                {
                    if (_memberEnables.ContainsKey(key))
                    {
                        _memberEnables[key] = enable;
                        return;
                    }
                    missingKey = true;
                }
            }

            // Report outside the lock (logging must not run while holding the member lock).
            // 在锁外告警（持有成员锁时不应再走日志路径）。
            if (uninitialized)
                LogAdmWarning("Debugx.SetMemberEnable: 运行时成员开关尚未初始化，设置被忽略。请在游戏运行时（OnAwake 之后）调用。 Member switches are not initialized yet; call at runtime after OnAwake.");
            else if (missingKey)
                Debugx.LogAdmWarning($"Debugx.SetMemberEnable: cant find memberInfo by key:{key}. 无法找到Key为{key}的成员信息。");
        }

        /// <summary>
        /// Confirm whether the member is enabled.
        /// 确认成员是否打开。
        /// </summary>
        /// <param name="key">The key of the member. 成员的Key。</param>
        /// <returns>True if enabled, otherwise false. 是否启用。</returns>
        public static bool MemberIsEnable(int key)
        {
            lock (_memberEnablesLocker)
            {
                if (_memberEnables.Count > 0)
                {
                    if (!_memberEnables.TryGetValue(key, out var enable)) return false;
                    return enable;
                }
            }

            if (Settings != null && Settings.members != null && Settings.members.Length > 0)
            {
                foreach (var info in Settings.members)
                {
                    if (info == null) continue;
                    if (info.key == key)
                    {
                        return info.enableDefault;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Set a member's minimum log level during game runtime: its logs below this level are not printed, so they are not in
        /// the log file either. It only matters while the member is enabled. LogAdm and unregistered members are not affected.
        /// 在游戏运行时设置成员的最低日志级别：低于此级别的日志不打印，日志文件里也不会有。成员开关打开时才有意义。
        /// LogAdm 与未注册成员不受影响。
        /// </summary>
        /// <param name="key">The key of the member to set. 成员的Key。</param>
        /// <param name="level">The lowest level to print. A value outside the enum counts as the nearest one, so errors always
        /// print. 要打印的最低级别。超出枚举范围的值按最近的一级算，因此错误总会打印。</param>
        [Conditional("DEBUG_X")]
        public static void SetMemberMinLevel(int key, DebugxLogLevel level)
        {
            bool uninitialized;
            lock (_memberEnablesLocker)
            {
                if (_memberMinLevels.ContainsKey(key))
                {
                    _memberMinLevels[key] = level;
                    return;
                }
                uninitialized = _memberMinLevels.Count == 0;
            }

            // Outside the lock, as in SetMemberEnable. 与 SetMemberEnable 一样在锁外告警。
            if (uninitialized)
                LogAdmWarning("Debugx.SetMemberMinLevel: 运行时成员级别尚未初始化，设置被忽略。请在游戏运行时（OnAwake 之后）调用。 Member levels are not initialized yet; call at runtime after OnAwake.");
            else
                LogAdmWarning($"Debugx.SetMemberMinLevel: cant find memberInfo by key:{key}. 无法找到Key为{key}的成员信息。");
        }

        /// <summary>
        /// Get a member's minimum log level; see <see cref="SetMemberMinLevel"/>.
        /// 获取成员的最低日志级别，见 <see cref="SetMemberMinLevel"/>。
        /// </summary>
        /// <param name="key">The key of the member. 成员的Key。</param>
        /// <returns>The minimum level; Log when there is no such member. 最低级别；没有这个成员时为 Log。</returns>
        public static DebugxLogLevel MemberMinLevel(int key)
        {
            DebugxLogLevel level;
            bool initialized;
            lock (_memberEnablesLocker)
            {
                initialized = _memberMinLevels.Count > 0;
                _memberMinLevels.TryGetValue(key, out level);
            }

            if (!initialized && GetMemberInfo(key, out DebugxMemberInfo info)) level = info.minLevelDefault;

            // Any int can get in here, from a cast or a hand-edited settings asset. Clamped where it is read, once for all
            // sources; unclamped, a value above Error would silently drop errors too.
            // 强制转换或手改设置资源都可能带来任意整数。在读取处统一收进范围；不收的话，大于 Error 的值会把错误也悄悄丢掉。
            if (level < DebugxLogLevel.Log) return DebugxLogLevel.Log;
            return level > DebugxLogLevel.Error ? DebugxLogLevel.Error : level;
        }

        // The switch first, then the level. 先看开关，再看级别。
        private static bool MemberPrints(int key, LogType type)
        {
            if (!MemberIsEnable(key)) return false;

            DebugxLogLevel level = type == LogType.Log ? DebugxLogLevel.Log
                : type == LogType.Warning ? DebugxLogLevel.Warning
                : DebugxLogLevel.Error;
            return level >= MemberMinLevel(key);
        }

        /// <summary>
        /// Sets the method to determine whether the current context is a server.
        /// 设置确认是否是服务器的方法。
        /// This should be called by the project. Only after this is set,
        /// can the Logx series methods print network tags when showNetTag is true.
        /// 由项目调用设置，那么Logx系列方法的showNetTag参数设置为true后，才能打印网络标记。
        /// Pass null to clear it. It is also cleared when the run ends (OnDestroy), so set it again in every run.
        /// If it throws, the log is printed without the network tag and a warning is shown once.
        /// 传 null 清除。运行结束（OnDestroy）时也会清除，故每次运行都需重新设置。
        /// 若它抛出异常，该条日志不带网络标记打印，并只警告一次。
        /// </summary>
        /// <param name="serverCheckFunc">The function used to check if the current context is a server; null clears it.
        /// 用于判断当前是否服务器的方法；传 null 清除。</param>
        [Conditional("DEBUG_X")]
        public static void SetServerCheck(Func<bool> serverCheckFunc)
        {
            _serverCheckDelegate = serverCheckFunc;
        }

        /// <summary>
        /// Checks if a member key exists.
        /// 确认成员Key是否包含。
        /// This method can be used both during runtime and outside of runtime.
        /// 在程序运行时和非运行时都可用。
        /// </summary>
        /// <param name="key">The member key to check. 成员的Key。</param>
        /// <returns>Returns true if the member key exists; otherwise, false.
        /// 如果存在该成员Key则返回true，否则返回false。</returns>
        public static bool ContainsMemberKey(int key)
        {
            return GetMemberInfo(key, out _);
        }

        private static bool GetMemberInfo(int key, out DebugxMemberInfo memberInfo)
        {
            memberInfo = null;
            if (Settings == null || Settings.members == null || Settings.members.Length == 0) return false;

            foreach (var t in Settings.members)
            {
                if (t == null) continue;
                if (t.key == key)
                {
                    memberInfo = t;
                    return true;
                }
            }

            return false;
        }

        private static bool GetMemberInfo(string signature, out DebugxMemberInfo memberInfo)
        {
            memberInfo = null;

            if (Settings == null)
            {
                LogAdmWarningOnce(
                    $"Debugx.GetMemberInfo: The initial configuration is not performed.Settings is null. 未成功初始化配置，Settings为空。");
                return false;
            }

            if (Settings.members == null)
            {
                LogAdmWarningOnce(
                    $"Debugx.GetMemberInfo: The initial configuration is not performed.Settings.members is null. 未初始化配置，Settings.members为空。");
                return false;
            }

            if (Settings.members.Length == 0)
            {
                LogAdmWarningOnce(
                    $"Debugx.GetMemberInfo: There are no members available.Settings.members.Length is 0. 没有任何可用的成员，Settings.members.Length为0。");
                return false;
            }

            foreach (var t in Settings.members)
            {
                if (t == null) continue;
                if (t.signature == signature)
                {
                    memberInfo = t;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Member log printing.
        /// 成员打印Log。
        /// </summary>
        /// <remarks>
        /// Note: message is typed as object. Turning a member OFF (or the master switches off) still lets the caller's
        /// string interpolation / boxing execute before this method decides to drop the log. Disabling a member is NOT
        /// zero-cost while DEBUG_X is defined; for hot paths, guard with MemberIsEnable or compile out via DEBUG_X.
        /// 注意：message 为 object 类型。关闭某成员（或总开关关闭）时，调用方的字符串插值/装箱仍会在本方法丢弃日志前完成。
        /// 在定义了 DEBUG_X 的情况下，关闭成员并非零成本；高频路径请先用 MemberIsEnable 判断，或用 DEBUG_X 宏整体编译掉。
        /// </remarks>
        /// <param name="key">Member key, configured in DebugxMemberInfo. 成员密钥，DebugxMemberInfo中配置的key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void Log(int key, object message, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Log, key, message, null, showTime, showNetTag);
        }

        /// <summary>
        /// Member log printing, with a context object.
        /// 成员打印Log，带 context 物体。
        /// </summary>
        /// <param name="key">Member key, configured in DebugxMemberInfo. 成员密钥，DebugxMemberInfo中配置的key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">
        /// The object this log is about. Clicking the log in the Editor's Debugx Console or native Console highlights it.
        /// With null or a destroyed object the log prints as usual and highlights nothing.
        /// 这条日志对应的物体。在编辑器的 Debugx Console 或原生 Console 里单击这条日志会高亮它。
        /// 传 null 或已销毁的物体时照常打印，只是没有物体可高亮。
        /// </param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void Log(int key, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Log, key, message, context, showTime, showNetTag);
        }

        /// <summary>
        /// Member log printing.
        /// 成员打印Log。
        /// </summary>
        /// <param name="signature">Member signature, configured in DebugxMemberInfo. 成员签名，DebugxMemberInfo中配置的Signature。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void Log(string signature, object message, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Log, signature, message, null, showTime, showNetTag);
        }

        /// <summary>
        /// Member log printing, with a context object.
        /// 成员打印Log，带 context 物体。
        /// </summary>
        /// <param name="signature">Member signature, configured in DebugxMemberInfo. 成员签名，DebugxMemberInfo中配置的Signature。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">
        /// The object this log is about. Clicking the log in the Editor's Debugx Console or native Console highlights it.
        /// With null or a destroyed object the log prints as usual and highlights nothing.
        /// 这条日志对应的物体。在编辑器的 Debugx Console 或原生 Console 里单击这条日志会高亮它。
        /// 传 null 或已销毁的物体时照常打印，只是没有物体可高亮。
        /// </param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void Log(string signature, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Log, signature, message, context, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogWarning printing.
        /// 成员打印LogWarning。
        /// </summary>
        /// <param name="key">Member key, configured in DebugxMemberInfo. 成员密钥，DebugxMemberInfo中配置的key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogWarning(int key, object message, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Warning, key, message, null, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogWarning printing, with a context object.
        /// 成员打印LogWarning，带 context 物体。
        /// </summary>
        /// <param name="key">Member key, configured in DebugxMemberInfo. 成员密钥，DebugxMemberInfo中配置的key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">
        /// The object this log is about. Clicking the log in the Editor's Debugx Console or native Console highlights it.
        /// With null or a destroyed object the log prints as usual and highlights nothing.
        /// 这条日志对应的物体。在编辑器的 Debugx Console 或原生 Console 里单击这条日志会高亮它。
        /// 传 null 或已销毁的物体时照常打印，只是没有物体可高亮。
        /// </param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogWarning(int key, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Warning, key, message, context, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogWarning printing.
        /// 成员打印LogWarning。
        /// </summary>
        /// <param name="signature">Member signature, configured in DebugxMemberInfo. 成员签名，DebugxMemberInfo中配置的Signature。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogWarning(string signature, object message, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Warning, signature, message, null, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogWarning printing, with a context object.
        /// 成员打印LogWarning，带 context 物体。
        /// </summary>
        /// <param name="signature">Member signature, configured in DebugxMemberInfo. 成员签名，DebugxMemberInfo中配置的Signature。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">
        /// The object this log is about. Clicking the log in the Editor's Debugx Console or native Console highlights it.
        /// With null or a destroyed object the log prints as usual and highlights nothing.
        /// 这条日志对应的物体。在编辑器的 Debugx Console 或原生 Console 里单击这条日志会高亮它。
        /// 传 null 或已销毁的物体时照常打印，只是没有物体可高亮。
        /// </param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogWarning(string signature, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Warning, signature, message, context, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogError printing.
        /// 成员打印LogError。
        /// </summary>
        /// <param name="key">Member key, configured in DebugxMemberInfo. 成员密钥，DebugxMemberInfo中配置的key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogError(int key, object message, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Error, key, message, null, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogError printing, with a context object.
        /// 成员打印LogError，带 context 物体。
        /// </summary>
        /// <param name="key">Member key, configured in DebugxMemberInfo. 成员密钥，DebugxMemberInfo中配置的key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">
        /// The object this log is about. Clicking the log in the Editor's Debugx Console or native Console highlights it.
        /// With null or a destroyed object the log prints as usual and highlights nothing.
        /// 这条日志对应的物体。在编辑器的 Debugx Console 或原生 Console 里单击这条日志会高亮它。
        /// 传 null 或已销毁的物体时照常打印，只是没有物体可高亮。
        /// </param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogError(int key, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Error, key, message, context, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogError printing.
        /// 成员打印LogError。
        /// </summary>
        /// <param name="signature">Member signature, configured in DebugxMemberInfo. 成员签名，DebugxMemberInfo中配置的Signature。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogError(string signature, object message, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Error, signature, message, null, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogError printing, with a context object.
        /// 成员打印LogError，带 context 物体。
        /// </summary>
        /// <param name="signature">Member signature, configured in DebugxMemberInfo. 成员签名，DebugxMemberInfo中配置的Signature。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">
        /// The object this log is about. Clicking the log in the Editor's Debugx Console or native Console highlights it.
        /// With null or a destroyed object the log prints as usual and highlights nothing.
        /// 这条日志对应的物体。在编辑器的 Debugx Console 或原生 Console 里单击这条日志会高亮它。
        /// 传 null 或已销毁的物体时照常打印，只是没有物体可高亮。
        /// </param>
        /// <param name="showTime">Whether to show timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to show network tag (Server or Client).
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogError(string signature, object message, UnityEngine.Object context, bool showTime = false, bool showNetTag = true)
        {
            Log(LogType.Error, signature, message, context, showTime, showNetTag);
        }

        private static void Log(LogType type, int key, object message, UnityEngine.Object context, bool showTime,
            bool showNetTag)
        {
            if (!enableLog || !enableLogMember) return;
            LogCreator(type, key, message, context, showTime, showNetTag);
        }

        private static void Log(LogType type, string signature, object message, UnityEngine.Object context, bool showTime,
            bool showNetTag)
        {
            if (!enableLog || !enableLogMember) return;
            LogCreator(type, signature, message, context, showTime, showNetTag);
        }

        /// <summary>
        /// Checks whether displaying only members with a specific key is enabled.
        /// Returns true to allow filtering by key; false to disallow and prevent logging.
        /// 确认是否开启了仅显示某个Key的成员。
        /// true=允许通过 false=返回，不允许打印。
        /// </summary>
        private static bool CheckLogThisKeyMemberOnly(int key)
        {
            // 顺序敏感：先比对当前 key，命中即短路，避免开启过滤后每条日志都对 members 做一次线性扫描。
            // Order matters: test the current key first so the common path short-circuits before the O(n) ContainsMemberKey scan.
            return logThisKeyMemberOnly == 0 || logThisKeyMemberOnly == key || !ContainsMemberKey(logThisKeyMemberOnly);
        }

        /// <summary>
        /// Extended logging method.
        /// 扩展日志打印方法。
        /// </summary>
        /// <param name="type">Log type. 日志类型。</param>
        /// <param name="key">Member key configured in DebugxMemberInfo. DebugxMemberInfo 中配置的成员 Key。</param>
        /// <param name="message">Content to log. 打印内容。</param>
        /// <param name="context">Object the log is about, or null. 日志对应的物体，可为 null。</param>
        /// <param name="showTime">Whether to show the timestamp. 是否显示时间戳。</param>
        /// <param name="showNetTag">
        /// Whether to show the network tag (Server or Client). 
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 是否显示网络标记（Server 或 Client）。
        /// 此功能依赖项目侧实现，需要通过 SetServerCheck 方法设置。
        /// </param>
        private static void LogCreator(LogType type, int key, object message, UnityEngine.Object context, bool showTime,
            bool showNetTag)
        {
            if (GetMemberInfo(key, out DebugxMemberInfo memberInfo))
            {
                // This member is not enabled, or the log is below its minimum level.
                // 此成员未开启，或日志低于它的最低级别。
                if (!MemberPrints(key, type)) return;
            }
            else
            {
                LogAdmWarningOnce($"Debugx.LogCreator: cant find memberInfo by key:{key}. 无法找到Key为{key}的成员信息。");
                if (!allowUnregisteredMember) return;
            }

            // Set to print logs only for a specific member key.
            // 设置为仅打印某个 Key 成员的日志。
            if (!CheckLogThisKeyMemberOnly(key)) return;

            LogCreator(type, memberInfo, message, context, showTime, showNetTag);
        }

        private static void LogCreator(LogType type, string signature, object message, UnityEngine.Object context, bool showTime,
            bool showNetTag)
        {
            int key = 0;
            if (GetMemberInfo(signature, out DebugxMemberInfo memberInfo))
            {
                key = memberInfo.key;
                // This member is not enabled, or the log is below its minimum level.
                // 此成员未开启，或日志低于它的最低级别。
                if (!MemberPrints(key, type)) return;
            }
            else
            {
                LogAdmWarningOnce(
                    $"Debugx.LogCreator: cant find memberInfo by signature:{signature}. 无法找到Signature为{signature}的成员信息。");
                if (!allowUnregisteredMember) return;
            }

            // Logging is restricted to a specific member key only.
            // 日志仅允许指定的 Key 成员打印。
            if (!CheckLogThisKeyMemberOnly(key)) return;

            LogCreator(type, memberInfo, message, context, showTime, showNetTag);
        }

        private static void LogCreator(LogType type, DebugxMemberInfo info, object message, UnityEngine.Object context,
            bool showTime, bool showNetTag)
        {
            context = AliveOrNull(context);

            // Evaluate the net tag once, shared by string building and the structured event, so the project's
            // server-check delegate is invoked only a single time per log.
            // 网络标签只求值一次，供拼串与结构化事件共用，使项目的 server-check 委托每条日志只被调用一次。
            Func<bool> serverCheck = _serverCheckDelegate; // read once: another thread may clear it meanwhile. 只读一次：其他线程可能同时清除它。
            bool hasNetTag = showNetTag && serverCheck != null;
            bool isServer = false;
            if (hasNetTag)
            {
                // A throwing check (e.g. NetworkManager.Singleton.IsServer after the manager was destroyed) must not escape
                // into the caller's code: print this log without the net tag.
                // 抛异常的判断（如网络管理器销毁后的 NetworkManager.Singleton.IsServer）不能抛进调用方代码：本条日志按无网络标记打印。
                try
                {
                    isServer = serverCheck();
                }
                catch (Exception ex)
                {
                    hasNetTag = false;
                    WarnServerCheckThrew(ex);
                }
            }

            // Capture the wall clock ONCE, shared by the embedded "[HH:mm:ss]" string and the structured event's
            // Timestamp, so the displayed text and the event can never disagree across a second boundary. Only read it
            // when actually needed (shown in text or wanted by a subscriber).
            // 只取一次墙钟时间，供内嵌 "[HH:mm:ss]" 串与结构化事件的 Timestamp 共用，使显示文本与事件不会在秒边界处不一致。
            // 仅在确实需要时（显示或有订阅者）才取值。
            DateTime now = (showTime || OnRawLog != null) ? DateTime.Now : default(DateTime);

            // Resolve message.ToString() BEFORE taking the lock. If it ran inside the lock, a message whose ToString()
            // (or a property getter it touches) logs again would re-enter LogCreator on the same thread — Monitor is
            // reentrant — append into the shared _logSb and, in its finally, clear the whole buffer, truncating/garbling
            // the outer log's text. Converting up-front leaves only allocation-free, non-reentrant appends inside the lock.
            // 在加锁前先对 message.ToString() 求值。若在锁内触发，被打印对象的 ToString()（或其属性 getter）再打日志会在
            // 同线程重入 LogCreator（Monitor 可重入），向共享 _logSb 追加并在 finally 清空整个缓冲，导致外层日志文本被截断/错乱。
            // 提前转换后，锁内只剩无分配、无重入风险的追加操作。
            string messageText = message == null ? string.Empty : message.ToString();

            string finalText;
            lock (_logSbLocker)
            {
                try
                {
                    _logSb.Append(DebugxProjectSettings.DebugxTag);

                    if (hasNetTag)
                        _logSb.Append(isServer ? "Server: " : "Client: ");

                    if (showTime)
                        _logSb.Append(" [").Append(now.ToString("HH:mm:ss")).Append("] ");

                    if (info != null)
                    {
                        if (info.LogSignature)
                            _logSb.Append("[Sig: ").Append(info.signature).Append(']');

                        bool hasColor = !string.IsNullOrEmpty(info.color);
                        if (hasColor)
                            _logSb.Append(" <color=#").Append(info.color).Append('>');
                        else
                            _logSb.Append(' ');

                        if (info.haveHeader)
                            _logSb.Append(info.header).Append(" : ");

                        _logSb.Append(messageText);

                        if (hasColor)
                            _logSb.Append("</color>");
                    }
                    else
                    {
                        _logSb.Append(" UnregisteredMember : ").Append(messageText);
                    }

                    finalText = _logSb.ToString();
                }
                finally
                {
                    _logSb.Length = 0;
                }
            }

            // Dispatch the structured event first (outside the lock, so a subscriber that logs again cannot re-enter
            // and corrupt _logSb), then emit the Unity log. This preserves the "event -> the immediately-following
            // same-thread logMessageReceived callback" ordering that backs the Console's per-thread FIFO de-dup pairing.
            // 先派发结构化事件（在锁外，避免订阅者回调再打日志导致 _logSb 被重入破坏），再发 Unity 日志。
            // 由此保证「事件 → 同线程紧邻的 logMessageReceived 回调」顺序，支撑 Console 的线程内 FIFO 去重配对。
            if (OnRawLog != null)
                DispatchRawLog(type, info, message, messageText, finalText, showTime, hasNetTag, isServer, now, context);

            // The cast picks the (message, context) overload over (tag, message). 强制转换以选中 (message, context) 而不是 (tag, message) 重载。
            UnityEngine.Debug.unityLogger.Log(type, (object)finalText, context);
        }

        // A destroyed object counts as no context. Passed on from a background thread it would throw into the caller: Unity 6
        // looks it up by id, which is main thread only. Unity's own null check has the same limit in the editor, but only for
        // an object that is not alive, so a check that throws gives the answer too.
        // 已销毁的物体视为没有 context。在后台线程继续往下传会把异常抛进调用方：Unity 6 会按 ID 查找它，而这只能在主线程做。
        // 编辑器里 Unity 自己的判空也有同样的限制，但只在物体已不存活时才会碰到，故判空抛异常也就说明了结果。
        private static UnityEngine.Object AliveOrNull(UnityEngine.Object context)
        {
            try { return context != null ? context : null; }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Build and dispatch the structured raw log to <see cref="OnRawLog"/> subscribers. The payload struct is not
        /// even constructed when there is no subscriber. Subscriber exceptions are isolated so one bad subscriber
        /// cannot break the logging pipeline or the other subscribers.
        /// 构造并向 <see cref="OnRawLog"/> 订阅者派发结构化原始日志。无订阅者时连负载结构都不构造。
        /// 订阅者异常被隔离，避免单个坏订阅者破坏日志管线或其它订阅者。
        /// </summary>
        private static void DispatchRawLog(LogType type, DebugxMemberInfo info, object message, string messageText, string finalText,
            bool showTime, bool netTagShown, bool isServer, DateTime timestamp, UnityEngine.Object context)
        {
            // Local snapshot to avoid the race between the null check and the invocation if unsubscribed in between.
            // 本地快照，规避判空与调用之间被取消订阅置空的竞态。
            Action<DebugxRawLog> handler = OnRawLog;
            if (handler == null) return;

            int key;
            string signature, colorHex, header;
            bool logSignatureShown;
            DebugxLogCategory category;

            if (info == null)
            {
                key = DebugxRawLog.UnregisteredKey;
                signature = null;
                colorHex = null;
                header = null;
                logSignatureShown = false;
                category = DebugxLogCategory.Unregistered;
            }
            else
            {
                key = info.key;
                signature = info.signature;
                colorHex = string.IsNullOrEmpty(info.color) ? null : info.color;
                header = info.haveHeader ? info.header : null;
                logSignatureShown = info.LogSignature;
                // Admin channel (LogAdm) always uses AdminInfo whose key is 0; custom/preset members use their own key.
                // 管理通道（LogAdm）始终使用 key 为 0 的 AdminInfo；自定义/预设成员使用各自的 key。
                category = info.key == 0 ? DebugxLogCategory.Admin : DebugxLogCategory.Member;
            }

            DebugxRawLog rawLog = new DebugxRawLog(
                key, signature, colorHex, header, logSignatureShown, category,
                type, message, finalText, netTagShown, showTime, isServer, timestamp, messageText, context);

            try
            {
                handler.Invoke(rawLog);
            }
            catch (Exception ex)
            {
                // Must not route through Debugx logging here (would recurse); report via the raw Unity error log.
                // 此处不能再走 Debugx 日志（会递归）；直接用 Unity 原生错误日志上报订阅者异常。
                UnityEngine.Debug.LogError("[Debugx] OnRawLog subscriber threw: " + ex);
            }
        }

        #region LogAdm

        /// <summary>
        /// Administrative log printing.
        /// For plugin developers only; generally not intended for use by others.
        /// 管理打印Log。
        /// 插件开发者使用，所有人理论上都不可使用此方法。
        /// </summary>
        /// <param name="message">The content to log. 打印内容。</param>
        /// <param name="showTime">Whether to display the timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to display the network tag (Server or Client). 
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogAdm(object message, bool showTime = false, bool showNetTag = true)
        {
            LogAdm(LogType.Log, message, showTime, showNetTag);
        }

        /// <summary>
        /// Administrative log warning printing.
        /// For plugin developers only; generally not intended for use by others.
        /// 管理打印LogWarning。
        /// 插件开发者使用，所有人理论上都不可使用此方法。
        /// </summary>
        /// <param name="message">The content to log as a warning. 打印内容。</param>
        /// <param name="showTime">Whether to display the timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to display the network tag (Server or Client). 
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogAdmWarning(object message, bool showTime = false, bool showNetTag = true)
        {
            LogAdm(LogType.Warning, message, showTime, showNetTag);
        }

        /// <summary>
        /// Administrative log error printing.
        /// For plugin developers only; generally not intended for use by others.
        /// 管理打印LogError。
        /// 插件开发者使用，所有人理论上都不可使用此方法。
        /// </summary>
        /// <param name="message">The content to log as an error. 打印内容。</param>
        /// <param name="showTime">Whether to display the timestamp. 显示时间。</param>
        /// <param name="showNetTag">
        /// Whether to display the network tag (Server or Client). 
        /// This feature depends on the project and requires setting via the SetServerCheck method.
        /// 显示网络标记，Server或者Client。此功能依赖项目，需要项目通过SetServerCheck方法来设置。
        /// </param>
        [Conditional("DEBUG_X")]
        public static void LogAdmError(object message, bool showTime = false, bool showNetTag = true)
        {
            LogAdm(LogType.Error, message, showTime, showNetTag);
        }

        private static void LogAdm(LogType type, object message, bool showTime = false, bool showNetTag = true)
        {
            LogCreator(type, AdminInfo, message, null, showTime, showNetTag);
        }

        // Admin warning printed only the first time this exact message is seen. Thread-safe (logs can come from any
        // thread); the warning itself is emitted outside the lock.
        // 仅在首次遇到这条消息时打印的管理警告。线程安全（日志可能来自任意线程）；警告本身在锁外打印。
        private static void LogAdmWarningOnce(string message)
        {
            lock (_warnedOnce)
            {
                if (!_warnedOnce.Add(message)) return;
            }

            LogAdmWarning(message);
        }

        // Reported once per run through Unity's own log: a Debugx log would run the failing check again.
        // 每次运行只报告一次，且经 Unity 原生日志报告：走 Debugx 日志会再次执行出错的判断方法。
        private static void WarnServerCheckThrew(Exception ex)
        {
            lock (_warnedOnce)
            {
                if (!_warnedOnce.Add(ServerCheckThrewKey)) return;
            }

            UnityEngine.Debug.LogWarning(
                "[Debugx] SetServerCheck 设置的判断方法抛出了异常，相关日志改为不带网络标记打印（本次运行只提示一次）。 " +
                "The check set with SetServerCheck threw; those logs are printed without the network tag (reported once per run).\n" + ex);
        }
        #endregion
    }
}