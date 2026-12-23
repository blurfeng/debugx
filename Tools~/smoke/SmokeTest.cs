// Copied by compile-and-test.ps1 -Build into its throwaway projects; never part of the package. A player built without
// DEBUG_X must not have the plugin's name in Player.log, so nothing this script prints may contain it.
// 由 compile-and-test.ps1 -Build 拷进临时工程，不随包发布。不定义 DEBUG_X 的包 Player.log 里不能出现插件名，本脚本打的内容要避开它。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using DebugxLog;
using UnityEngine;
#if DEBUG_X
using System.Linq;
using DebugxLog.Console;
using DebugxLog.Console.Runtime;
using UnityEngine.UIElements;
#endif

namespace SmokeNamespace
{
    public static class Lib
    {
        // IL2CPP drops the frame of an inlined method, and of one that ends with the call.
        // 方法被内联，或以这个调用结尾时，IL2CPP 的堆栈里没有这一帧。
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static int Print(int x)
        {
            Debug.Log("SMOKE-namespace");
            return x + Time.frameCount;
        }
    }
}

public class SmokeTest : MonoBehaviour
{
    private static readonly List<string> s_problems = new List<string>();

    private static void Problem(string text)
    {
        lock (s_problems) s_problems.Add(text);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        // Errors the plugin reports without an exception would not show up as one in Player.log.
        // 插件不带异常地报错时，Player.log 里看不出来，这里收。
        Application.logMessageReceivedThreaded += (message, stack, type) =>
        {
            if (type != LogType.Log && type != LogType.Warning && !message.Contains("SMOKE-"))
                Problem("unexpected " + type + ": " + message);
            if (message.Contains("SMOKE-below-level")) Problem("a log below its member's minimum level was printed");
        };
#if DEBUG_X
        DebugxStaticData.RuntimeConsoleEnabled = true;
#endif
    }

    // The preset members (-1, -2) exist whatever the project's own members are. 预设成员（-1、-2）总是存在。
    private void Awake()
    {
        Debugx.Log(-1, "SMOKE-awake");
        Debugx.Log(-1, "SMOKE-log");
        Debugx.Log(-2, "SMOKE-below-level"); // -2 starts at Warning, see SmokeBuilder. -2 的初始级别是 Warning，见 SmokeBuilder。
        Debugx.LogWarning(-2, "SMOKE-warning");
        Debugx.SetMemberMinLevel(-2, DebugxLogLevel.Log); // for SMOKE-thread. 供 SMOKE-thread 使用。
        Debugx.LogError(-1, "SMOKE-error");
        Debugx.Log(-1, "SMOKE-context", this);
        var thread = new Thread(() => { Debugx.Log(-2, "SMOKE-thread"); });
        thread.Start();
        thread.Join();
        Debug.Log("SMOKE-bare");
        Debug.Log("SMOKE-assembly");
        if (SmokeNamespace.Lib.Print(1) < 0) Problem("negative frame count");
    }

    private IEnumerator Start()
    {
        Debug.Log("SMOKE-coroutine");
        yield return null;
#if DEBUG_X
        DebugxRuntimeConsole.SetVisible(true);
        yield return new WaitForSecondsRealtime(0.5f);
        try { CheckConsole("awake", "log", "warning", "error", "context", "thread", "bare"); CheckRules(); }
        catch (Exception e) { Problem("console check threw " + e); }

        // Off, as in a new build: SetVisible creates the console itself. 关着（新打的包就是这样）：SetVisible 自己创建。
        DebugxStaticData.RuntimeConsoleEnabled = false;
        DestroyImmediate(GameObject.Find("DebugxRuntimeConsole"));
        DebugxRuntimeConsole.SetVisible(true);
        if (!DebugxRuntimeConsole.IsVisible) Problem("SetVisible(true) did not open the console");
        Debugx.Log(-1, "SMOKE-late");
        yield return new WaitForSecondsRealtime(0.5f);
        try { CheckConsole("late"); }
        catch (Exception e) { Problem("console check after SetVisible threw " + e); }
#endif
        lock (s_problems)
        {
            foreach (string problem in s_problems) Debug.Log("SMOKE-FAIL " + problem);
            Debug.Log("SMOKE-done");
            Application.Quit(s_problems.Count == 0 ? 0 : 3);
        }
    }

#if DEBUG_X
    // The member rules SmokeBuilder set. Only IL2CPP release players print the stack trace the last two need.
    // SmokeBuilder 设的归类规则。后两条要看堆栈，非开发版的包里只有 IL2CPP 会给。
    private static void CheckRules()
    {
        CheckRule("bare", -1);
        // IL2CPP leaves this class out of its coroutine's name, which must not make it the engine's log.
        // IL2CPP 给协程的名字里没有这个类，不能因此算成引擎的日志。
        CheckRule("coroutine", DebugxLogEntry.UncategorizedKey);
#if ENABLE_IL2CPP
        CheckRule("namespace", -1);
        CheckRule("assembly", -2);
#endif
    }

    private static void CheckRule(string mark, int member)
    {
        var list = GameObject.Find("DebugxRuntimeConsole").GetComponent<UIDocument>().rootVisualElement.Q<ListView>();
        DebugxLogEntry entry = list.itemsSource.Cast<CollapsedRow>().Select(row => row.Entry).First(e => e.PlainText == "SMOKE-" + mark);
        if (entry.MemberKey != member) Problem($"the rule for SMOKE-{mark} gave member {entry.MemberKey}, stack trace: {entry.StackTrace}");
    }

    private static void CheckConsole(params string[] marks)
    {
        GameObject console = GameObject.Find("DebugxRuntimeConsole");
        if (console == null) { Problem("the in-game console was not created"); return; }

        ListView list = console.GetComponent<UIDocument>().rootVisualElement?.Q<ListView>();
        if (list == null) { Problem("the in-game console has no UI"); return; }
        if (!(list.worldBound.height > 0)) Problem("the console list is not displayed: " + list.worldBound);

        List<string> rows = list.itemsSource.Cast<CollapsedRow>().Select(row => row.Entry.PlainText).ToList();
        foreach (string mark in marks)
            if (!rows.Any(text => text.Contains("SMOKE-" + mark))) Problem("the console did not receive SMOKE-" + mark);
    }
#endif
}
