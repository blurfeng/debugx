using System.Diagnostics;
using Unity.Burst;

namespace DebugxLog
{
    /// <summary>
    /// Member logging that can be called from code Burst compiles (a job, a system's OnUpdate). Where Burst compiled the
    /// calling code the calls are skipped ([BurstDiscard]) and print nothing; they print only when that code runs as plain
    /// C#, e.g. with Burst switched off (Jobs > Burst > Enable Compilation). To see a message from Burst-compiled code, use
    /// UnityEngine.Debug.Log, which Burst supports (with limited argument types).
    /// 可在 Burst 编译的代码（Job、System 的 OnUpdate 等）里调用的成员日志。调用处被 Burst 编译时，这些调用会被跳过
    /// （[BurstDiscard]），不输出任何内容；只有那段代码以普通 C# 运行时才会输出，例如关闭 Burst（Jobs > Burst > Enable Compilation）时。
    /// 要在 Burst 编译的代码里看到输出，请用 Burst 支持的 UnityEngine.Debug.Log（参数类型有限制）。
    /// </summary>
    public static class DebugxBurst
    {
        // Why [BurstDiscard]: Burst rejects managed code (reference types such as object and string, Debug.unityLogger), so
        // calling Debugx directly would not compile under Burst. [BurstDiscard] drops the call from the Burst-compiled code
        // instead, which is also why it prints nothing there.
        // 为什么用 [BurstDiscard]：Burst 不接受托管代码（object、string 等引用类型，Debug.unityLogger），直接调用 Debugx 在 Burst 下
        // 编译不过。[BurstDiscard] 让 Burst 编译的代码去掉这次调用，这也是它在那里不输出的原因。

        /// <summary>
        /// Member Log. Prints nothing where Burst compiled the calling code; see <see cref="DebugxBurst"/>.
        /// 成员打印 Log。调用处被 Burst 编译时不输出，见 <see cref="DebugxBurst"/>。
        /// </summary>
        /// <param name="key">The member key configured in DebugxMemberInfo. DebugxMemberInfo 中配置的 key。</param>
        /// <param name="message">The content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show the time. 显示时间。</param>
        /// <param name="showNetTag">Whether to show the network tag (Server or Client); needs Debugx.SetServerCheck. 显示网络标记（Server 或 Client），需先用 Debugx.SetServerCheck 设置判断方法。</param>
        [Conditional("DEBUG_X"), BurstDiscard]
        public static void Log(int key, object message, bool showTime = false, bool showNetTag = true)
        {
            Debugx.Log(key, message, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogWarning. Prints nothing where Burst compiled the calling code; see <see cref="DebugxBurst"/>.
        /// 成员打印 LogWarning。调用处被 Burst 编译时不输出，见 <see cref="DebugxBurst"/>。
        /// </summary>
        /// <param name="key">The member key configured in DebugxMemberInfo. DebugxMemberInfo 中配置的 key。</param>
        /// <param name="message">The content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show the time. 显示时间。</param>
        /// <param name="showNetTag">Whether to show the network tag (Server or Client); needs Debugx.SetServerCheck. 显示网络标记（Server 或 Client），需先用 Debugx.SetServerCheck 设置判断方法。</param>
        [Conditional("DEBUG_X"), BurstDiscard]
        public static void LogWarning(int key, object message, bool showTime = false, bool showNetTag = true)
        {
            Debugx.LogWarning(key, message, showTime, showNetTag);
        }

        /// <summary>
        /// Member LogError. Prints nothing where Burst compiled the calling code; see <see cref="DebugxBurst"/>.
        /// 成员打印 LogError。调用处被 Burst 编译时不输出，见 <see cref="DebugxBurst"/>。
        /// </summary>
        /// <param name="key">The member key configured in DebugxMemberInfo. DebugxMemberInfo 中配置的 key。</param>
        /// <param name="message">The content to log. 打印内容。</param>
        /// <param name="showTime">Whether to show the time. 显示时间。</param>
        /// <param name="showNetTag">Whether to show the network tag (Server or Client); needs Debugx.SetServerCheck. 显示网络标记（Server 或 Client），需先用 Debugx.SetServerCheck 设置判断方法。</param>
        [Conditional("DEBUG_X"), BurstDiscard]
        public static void LogError(int key, object message, bool showTime = false, bool showNetTag = true)
        {
            Debugx.LogError(key, message, showTime, showNetTag);
        }
    }
}
