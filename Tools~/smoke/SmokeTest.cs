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
    }

    private IEnumerator Start()
    {
        yield return null;
#if DEBUG_X
        DebugxRuntimeConsole.SetVisible(true);
        yield return new WaitForSecondsRealtime(0.5f);
        try { CheckConsole("awake", "log", "warning", "error", "context", "thread", "bare"); }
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
