// Runs inside the throwaway project of Tools~/ui-shots.ps1: opens the Debugx windows with made-up logs, saves them as PNG
// in both languages and skins, and quits. To add a picture, add an entry to Views.
// 在 Tools~/ui-shots.ps1 的临时工程里运行：打开 Debugx 的窗口、放假日志、按两种语言和两种皮肤存成 PNG，然后退出。
// 要加画面，在 Views 里加一项。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DebugxLog;
using DebugxLog.Console;
using DebugxLog.Console.Editor;
#if DEBUG_X
using DebugxLog.Console.Runtime;
#endif
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public static class UiShots
{
    private const BindingFlags Any =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    // Name (matched by -Only) and the pictures it takes, in the current skin and language. "game" is taken apart from these: see Game.
    // 名字（-Only 按它筛选）与它在当前皮肤、语言下截的图。“game” 不在这里面，见 Game。
    private static readonly (string Name, Func<IEnumerable> Take)[] Views =
    {
        ("console", () => Console("console")),
        ("console-empty", () => Console("console-empty", logs: false)),
        ("console-rows", () => Rows()),
        ("console-detail", () => Detail()),
        ("console-widths", () => Widths()),
        ("console-notices", () => Notices()),
        ("console-popups", () => Popups()),
        ("projectsettings", () => ProjectSettings()),
        ("preferences", () => Preferences()),
        ("tooltip", () => Tooltip()),
        (InputCheck, () => CheckInput(DebugxProjectSettingsAsset.Instance)),
    };

    // Only when named with -Only, and one Unity version at a time: typing needs the editor in front.
    // 只有用 -Only 点名才跑，而且一次只跑一个 Unity 版本：打字要求编辑器在前台。
    private const string InputCheck = "settings-input";

    // The page the settings windows open on, which every project on the machine shares. 设置窗口打开时停在哪一页，本机所有工程共用。
    private static readonly string[] LastPages = { "SettingsWindow_Preferences_current_provider", "SettingsWindow_Project Settings_current_provider" };

    // A pass takes one skin. Between them the scripts are reloaded, so progress is kept in the SessionState.
    // 一遍截一种皮肤；两遍之间重载脚本，进度存在 SessionState 里。
    private const string Pass = "UiShots.Pass", OutKey = "UiShots.Out", OnlyKey = "UiShots.Only";

    private static string _tag;
    private static Stack<IEnumerator> _steps;
    private static double _resume;
    private static string _prefs; // the script's own preference prefix. 脚本自己的偏好前缀。

    public static void Run()
    {
        string[] args = Environment.GetCommandLineArgs();
        string Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
        Debug.Log("UISHOTS-START");
        SessionState.SetString(OutKey, Arg("-shotsOut"));
        SessionState.SetString(OnlyKey, Arg("-shotsOnly") ?? "");
        SessionState.SetInt(Pass, 0);
        foreach (string key in LastPages) SessionState.SetString(key, EditorPrefs.GetString(key));
        Start();
    }

    // The second pass starts here, after the reload. 第二遍在重载之后从这里开始。
    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (SessionState.GetInt(Pass, 0) == 1) Start();
    }

    private static void Start()
    {
        _steps = new Stack<IEnumerator>();
        _steps.Push(TakeViews().GetEnumerator());
        // The plugin regenerates DebugxLogger in a delayed call when the members differ; it may come after the made-up
        // members are in (the editor runs it late without focus), and a reload would drop the run.
        // 成员不同时插件会在延迟回调里重新生成 DebugxLogger；没有焦点时它来得晚，可能排在假成员之后，重载会丢掉进度。
        EditorApplication.LockReloadAssemblies();
        EditorApplication.update += Tick;
    }

    // A yielded number is a wait in seconds; a yielded enumerable runs before its parent goes on.
    // yield 出数字表示等几秒；yield 出可枚举对象则先把它跑完。
    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup < _resume) return;
        try
        {
            if (_steps.Count == 0) { NextPass(); return; }
            IEnumerator step = _steps.Peek();
            if (!step.MoveNext()) _steps.Pop();
            else if (step.Current is IEnumerable inner) _steps.Push(inner.GetEnumerator());
            else _resume = EditorApplication.timeSinceStartup + Convert.ToDouble(step.Current);
        }
        catch (Exception e)
        {
            Debug.LogError("UISHOTS-FAIL " + e);
            Finish(1);
        }
    }

    private static IEnumerable TakeViews()
    {
        Isolate();
        string version = Application.unityVersion.Substring(0, Application.unityVersion.LastIndexOf('.'));
        string skin = EditorGUIUtility.isProSkin ? "dark" : "light";
        string only = SessionState.GetString(OnlyKey, "");
#if DEBUG_X
        _tag = version + "-{0}";
        if (SessionState.GetInt(Pass, 0) == 0 && (only == "" || only.Split(',').Contains("game"))) yield return Game();
#endif
        PrepareMembers();
        yield return 1;
        foreach (string language in new[] { "zh", "en" })
        {
            SetLanguage(language == "zh");
            _tag = $"{version}-{{0}}-{skin}-{language}";
#if !DEBUG_X
            _tag += "-nodefine";
#endif
            foreach (var view in Views)
                if (only == "" ? view.Name != InputCheck : only.Split(',').Contains(view.Name))
                    yield return view.Take();
        }
    }

    // IMGUI and the window backgrounds only follow the skin the styles were loaded with: switch it, then reload the
    // scripts. Setting skinIndex also writes the editor theme preference; ui-shots.ps1 puts that back.
    // IMGUI 与窗口底色只跟样式加载时的皮肤走：换皮肤后要重载脚本。设 skinIndex 还会写编辑器主题偏好，由 ui-shots.ps1 还原。
    private static void NextPass()
    {
        if (SessionState.GetInt(Pass, 0) > 0) { Finish(0); return; }
        EditorApplication.update -= Tick;
        SessionState.SetInt(Pass, 1);
        typeof(EditorGUIUtility).GetProperty("skinIndex", Any).SetValue(null, EditorGUIUtility.isProSkin ? 0 : 1);
        EditorApplication.UnlockReloadAssemblies();
        EditorUtility.RequestScriptReload();
    }

    // ---------- Views 画面 ----------

    private static DebugxConsoleWindow _console;

    // Opens a Console with the made-up logs into _console. 打开一个放着假日志的 Console，存进 _console。
    private static IEnumerable Open(int width = 796, bool logs = true)
    {
        var window = _console = ScriptableObject.CreateInstance<DebugxConsoleWindow>();
        window.titleContent = new GUIContent("Debugx Console");
        window.ShowPopup();
        window.position = new Rect(40, 40, width, 498); // 796 is docked, as the user has it. 796 是用户停靠时的大小。
        yield return 0.5;

        // No more capturing or mirroring: only the made-up logs below. 不再采集与镜像：只有下面的假日志。
        var update = (EditorApplication.CallbackFunction)Delegate.CreateDelegate(
            typeof(EditorApplication.CallbackFunction), window, "OnEditorUpdate");
        EditorApplication.update -= update;
        var store = Get<DebugxLogStore>(window, "_store");
        store.Stop();
        store.Pump();
        Call(window, "ClearConsole"); // also forgets the dropped count kept from the last view. 连上一个画面留下的丢弃数一起清掉。
        if (logs) FillLogs(store);
        Call(window, "ForceRefresh");
        yield return 0.5;
        if (logs) Get<ListView>(window, "_listView").SetSelection(3);
        yield return 0.5;
    }

    private static IEnumerable Shut()
    {
        _console.Close();
        yield return 0.2;
    }

    private static IEnumerable Console(string name, bool logs = true)
    {
        yield return Open(796, logs);
        Save(_console, name);
        yield return Shut();
    }

    private static IEnumerable Widths()
    {
        foreach (int width in new[] { 280, 400, 600, 1000 })
        {
            yield return Open(width);
            Save(_console, "console-" + width);
            yield return Shut();
        }
    }

    // Every kind of row, then the same rows with several lines, search hits and the original text.
    // 每一种行，再加上多行、搜索命中与显示原文。
    private static IEnumerable Rows()
    {
        yield return Open(796, false);
        var store = Get<DebugxLogStore>(_console, "_store");
        FillRowKinds(store);
        SetField("_showFrame", true);
        Call(_console, "ForceRefresh");
        var list = Get<ListView>(_console, "_listView");
        list.SetSelection(2);
        yield return 0.5;
        Save(_console, "console-rows");

        var search = Get<UnityEditor.UIElements.ToolbarSearchField>(_console, "_searchField");
        var stack = Get<UnityEditor.UIElements.ToolbarToggle>(_console, "_stackToggle");
        stack.value = true;
        foreach ((string text, string name) in new[] { ("scene", "hits"), ("Blur", "tag-hits"), ("Loader", "stack-hits") })
        {
            search.value = text;
            yield return 0.5;
            Save(_console, "console-rows-" + name);
        }
        stack.value = false;
        search.value = "";

        _console.GetType().GetMethod("SetRowLines", Any).Invoke(_console, new object[] { 3 });
        search.value = "line";
        yield return 0.5;
        Save(_console, "console-rows-lines");
        _console.GetType().GetMethod("SetRowLines", Any).Invoke(_console, new object[] { 1 });
        search.value = "";

        SetField("_memberTags", false);
        Call(_console, "ForceRefresh");
        Call(_console, "RefreshSelectedDetail");
        yield return 0.5;
        Save(_console, "console-rows-original");
        SetField("_memberTags", true);

        // Collapsed, scrolled up, with new logs below. 折叠、上翻、下方有新日志。
        store.CollapseMode = LogCollapser.Mode.ByMemberAndMessage;
        FillRowKinds(store);
        FillRowKinds(store);
        FillLogs(store);
        Call(_console, "ForceRefresh");
        yield return 0.5;
        list.Q<ScrollView>().scrollOffset = Vector2.zero;
        yield return 0.3;
        FillLogs(store, 5000);
        Call(_console, "ForceRefresh");
        yield return 0.5;
        Save(_console, "console-rows-new");
        store.CollapseMode = LogCollapser.Mode.Off;
        SetField("_showFrame", false); // saved when the window closes. 关窗时会保存。
        yield return Shut();
    }

    // The detail pane: nothing selected, the internal calls opened, no source at all, and a narrow window.
    // 详情：没有选中、展开内部调用、完全没有源文件、窗口窄。
    private static IEnumerable Detail()
    {
        foreach (int width in new[] { 796, 400 })
        {
            yield return Open(width, false);
            FillRowKinds(Get<DebugxLogStore>(_console, "_store"));
            Call(_console, "ForceRefresh");
            var list = Get<ListView>(_console, "_listView");
            yield return 0.3;
            if (width == 796) Save(_console, "console-detail-none");
            list.SetSelection(1);
            Call(_console, "ToggleInternalCalls");
            yield return 0.3;
            Save(_console, "console-detail-open-" + width);
            list.SetSelection(8);
            yield return 0.3;
            if (width == 796) Save(_console, "console-detail-nosource");
            yield return Shut();
        }
    }

    private static void SetField(string name, object value) => _console.GetType().GetField(name, Any).SetValue(_console, value);

    // The five notices at once. 五种提示条一起。
    private static IEnumerable Notices()
    {
        foreach (int width in new[] { 796, 340 })
        {
            yield return Open(width);
            FieldInfo compiled = EditorType("DebugxLog.Editor.DebugxDefine").GetField("_compiled", Any);
            compiled.SetValue(null, false);
            Call(_console, "UpdateDefineNotice");
            var store = Get<DebugxLogStore>(_console, "_store");
            store.Capacity = 7;
            var criteria = Get<LogFilterCriteria>(_console, "_criteria");
            criteria.HiddenMemberKeys = new HashSet<int> { 1 };
            criteria.OnlyDebugx = true;
            Call(_console, "OnCriteriaChanged");
            Get<UnityEditor.UIElements.ToolbarToggle>(_console, "_regexToggle").value = true;
            Get<UnityEditor.UIElements.ToolbarSearchField>(_console, "_searchField").value = "(";
            yield return 0.3;
            // Only shown while playing, so filled in by hand. 只在 Play 时出现，所以手动填上。
            var print = Get<VisualElement>(_console, "_printNotice");
            // Or the scheduled refresh hides it again before the picture. 否则定时刷新会在截图前又把它藏起来。
            _console.GetType().GetField("_printNotice", Any).SetValue(_console, null);
            var text = (string)_console.GetType().GetMethod("PrintOffText", Any)
                .Invoke(null, new object[] { true, false, true, "Blur" });
            print.GetType().GetMethod("Show", Any).Invoke(print, new object[] { text, "OK" });
            print.Q<Button>().text = EditorType("DebugxLog.Editor.EditorText").GetField("TurnBackOn", Any)
                .GetValue(null).ToString();
            yield return 0.3; // Unity 6 draws it on a later frame. Unity 6 要到之后的帧才画出来。
            Save(_console, "console-notices-" + width);
            compiled.SetValue(null, true);
            // The window saves these: the next view starts without them. 窗口会保存它们：下一个画面从没有过滤开始。
            Get<UnityEditor.UIElements.ToolbarToggle>(_console, "_regexToggle").value = false;
            Get<UnityEditor.UIElements.ToolbarSearchField>(_console, "_searchField").value = "";
            Call(_console, "ClearFilters");
            yield return Shut();
        }
    }

    // What the drop-down windows hold, in a plain window of the same width: a real popup closes as soon as the editor isn't
    // in front, which a script can't prevent.
    // 下拉窗里的内容，放进同样宽度的普通窗口来截：真的弹窗只要编辑器不在前台就会关掉，脚本拦不住。
    private static IEnumerable Popups()
    {
        foreach ((int width, string build, int popupWidth, string name) in new[]
                 {
                     (796, "BuildMembersContent", 320, "popup-members"), (796, "BuildViewContent", 280, "popup-view"),
                     (796, "BuildSettingsContent", 340, "popup-settings"), (280, "BuildSettingsContent", 340, "popup-settings-280"),
                     (796, "AddRuntimeSwitches", 340, "popup-runtime-switches"), // only shows while playing. 只在 Play 时出现。
                 })
        {
            yield return Open(width);
            MethodInfo method = _console.GetType().GetMethod(build, Any);
            var content = new VisualElement();
            if (method.ReturnType == typeof(void)) method.Invoke(_console, new object[] { content });
            else content = (VisualElement)method.Invoke(_console, null);
            content.Query("print-only-list").ForEach(list => list.style.display = DisplayStyle.Flex);

            yield return InWindow(content, popupWidth, name);
            yield return Shut();
        }
    }

    private static IEnumerable InWindow(VisualElement content, int width, string name)
    {
        var frame = ScriptableObject.CreateInstance<EditorWindow>();
        frame.ShowPopup();
        frame.position = new Rect(60, 60, width, 600);
        content.style.flexShrink = 0;
        frame.rootVisualElement.Add(content);
        yield return 0.5;
        frame.position = new Rect(60, 60, width, Mathf.Ceil(content.layout.height) + 2);
        yield return 0.5;
        Save(frame, name);
        frame.Close();
    }

#if DEBUG_X
    // Counted in the game's frames: behind other windows the editor may hardly run any in a given time.
    // 按游戏的帧数等：编辑器在后台时，一段时间里可能几乎不走帧。
    private static IEnumerable PlayFrames()
    {
        yield return 0.2; // what the Console schedules by time. Console 按时间排的事。
        for (int end = Time.frameCount + 10; Time.frameCount < end;)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            yield return 0.02;
        }
    }

    // The in-game Console at a desktop's and a phone's logical sizes. It has one look, so it is taken once, and first: with the
    // made-up members the plugin has a new DebugxLogger waiting to compile, and entering Play would reload the scripts for it.
    // 游戏内 Console，按桌面与手机的逻辑尺寸。它只有一种外观，所以只截一次；而且最先截：放进假成员后，插件会有一份新的 DebugxLogger
    // 等着编译，进入 Play 时就会重载脚本。
    private static IEnumerable Game()
    {
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
        EditorApplication.UnlockReloadAssemblies(); // 2022.3 doesn't enter Play while they are locked. 锁着时 2022.3 不进 Play。
        EditorApplication.EnterPlaymode();
        while (!Application.isPlaying) yield return 0.1;
        EditorApplication.LockReloadAssemblies();
        Application.runInBackground = true;
        PrepareMembers();
        yield return 1; // entering Play still unloads unused objects. 进入 Play 时还会卸载没用到的对象。

        foreach ((int width, int height, bool full) in new[] { (1280, 720, false), (900, 600, true), (247, 549, true), (549, 247, true) })
        {
            DebugxRuntimeConsole.SetVisible(true);
            var console = (DebugxRuntimeConsole)Static(typeof(DebugxRuntimeConsole), "_instance");
            PanelSettings settings = Get<UIDocument>(console, "_document").panelSettings;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize; // logical pixels. 逻辑像素。
            settings.scale = 1f;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0.36f, 0.47f, 0.66f);
            var screen = settings.targetTexture = new RenderTexture(width, height, 24) { hideFlags = HideFlags.HideAndDontSave };
            void Do(string method, params object[] args) => typeof(DebugxRuntimeConsole).GetMethod(method, Any).Invoke(console, args);
            void Popup(string kind) => Do("OpenPopup", Enum.Parse(typeof(DebugxRuntimeConsole).GetNestedType("PopupKind", Any), kind));

            var store = Get<DebugxLogStore>(console, "_store");
            store.Stop();
            store.Pump();
            store.Buffer.Clear();
            FillLogs(store);
            FillRowKinds(store);
            FillLogs(store, 100);
            yield return PlayFrames();
            if (Get<bool>(console, "_maximized") != full) Do("ToggleMaximized");
            Do("ForceRefresh");
            var list = Get<ListView>(console, "_listView");
            var criteria = Get<LogFilterCriteria>(console, "_criteria");
            foreach ((string state, Action set) in new (string, Action)[]
                     {
                         ("list", () => { }),
                         ("selected", () => list.SetSelection(list.itemsSource.Count - 3)),
                         ("readme", () => // everyday logs only. 只有平常的日志。
                         {
                             FillLogs(store, 200);
                             Do("ForceRefresh");
                             list.SetSelection(list.itemsSource.Count - 3);
                         }),
                         ("members", () => { Do("ClearListSelection"); Popup("Members"); }),
                         ("more", () => { Do("ClosePopup"); Popup("More"); }),
                         ("settings", () => { Do("ClosePopup"); Popup("Settings"); }),
                         ("filtered", () => { Do("ClosePopup"); Do("ShowOnlyMember", 1); }),
                         ("regex", () =>
                         {
                             Do("ShowAllMembers");
                             criteria.Search.UseRegex = true;
                             Get<TextField>(console, "_searchField").value = "boss(";
                         }),
                         ("closed", () => { Do("SetPanelVisible", false); typeof(DebugxRuntimeConsole).GetField("_newErrors", Any).SetValue(console, 3); }),
                     })
            {
                set();
                yield return PlayFrames();
                Type runtime = typeof(UIDocument).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility", true);
                (runtime.GetMethod("RenderOffscreenPanels", Any) ?? runtime.GetMethod("RepaintOffscreenPanels", Any)).Invoke(null, null);
                Write(screen, $"game-{width}x{height}-{state}", false);
            }
            criteria.Search = default; // the options are saved. 搜索选项会保存下来。
            settings.targetTexture = null;
            UnityEngine.Object.Destroy(screen);
            UnityEngine.Object.Destroy(console.gameObject);
            yield return 0.2;
        }

        EditorApplication.ExitPlaymode();
        while (Application.isPlaying) yield return 0.1;
        yield return 0.5;
    }
#endif

    private static Type Page(string name) => EditorType("DebugxLog.Editor.Debugx" + name + "Provider");
    private static object CallPage(string page, string method, params object[] args) =>
        Page(page).GetMethod(method, Any).Invoke(null, args);

    private static IEnumerable ProjectSettings()
    {
        DebugxProjectSettingsAsset asset = DebugxProjectSettingsAsset.Instance;
        yield return Settings("projectsettings", 1000, 860, () => CallPage("ProjectSettings", "Select", 2));
        yield return Settings("projectsettings-narrow", 560, 1100, () => CallPage("ProjectSettings", "Select", 2));

        // Many members, a key used twice, rules of every kind, DEBUG_X missing, unsaved. The arrays are put back below.
        // 成员很多、Key 重复、各种规则、缺 DEBUG_X、没保存。下面会把数组放回去。
        (DebugxMemberInfoAsset[] members, DebugxMemberRuleAsset[] rules) = (asset.customMemberAssets, asset.memberRules);
        FieldInfo compiled = EditorType("DebugxLog.Editor.DebugxDefine").GetField("_compiled", Any);
        FieldInfo dirty = Page("ProjectSettings").GetField("_assetIsDirty", Any);
        string[] names = { "Blur", "Network", "Audio", "AI", "Pathfinding.NavMesh.Builder", "UI", "Save", "Loader", "Shop", "Quest" };
        asset.customMemberAssets = names.Select((name, i) => new DebugxMemberInfoAsset(i + 1)
        {
            signature = name, color = Color.HSVToRGB(i / 10f, 0.15f, 0.95f), key = i == 1 ? 1 : i + 1,
            minLevelDefault = (DebugxLogLevel)(i % 3), enableDefault = i != 4,
        }).ToArray();
        asset.memberRules = new[]
        {
            new DebugxMemberRuleAsset { type = DebugxMemberRuleType.Namespace, match = "Vendor.Lib", memberKey = 3 },
            new DebugxMemberRuleAsset { type = DebugxMemberRuleType.Assembly, match = "Vendor.Sdk", memberKey = 70 },
            new DebugxMemberRuleAsset { type = DebugxMemberRuleType.TextStart, match = "", memberKey = 3 },
            new DebugxMemberRuleAsset { type = DebugxMemberRuleType.Namespace, match = "", memberKey = 3 },
        };
        asset.logThisKeyMemberOnlyDefault = 70;
        foreach ((string name, int width, int selected) in new[]
                     { ("projectsettings-many", 1000, 5), ("projectsettings-many-none", 1000, -1), ("projectsettings-many-narrow", 560, 6) })
            yield return Settings(name, width, 1150, () =>
            {
                compiled.SetValue(null, false);
                dirty.SetValue(null, true);
                CallPage("ProjectSettings", "Select", selected);
            }, () =>
            {
                dirty.SetValue(null, false); // or closing the page saves. 否则关页面时会保存。
                compiled.SetValue(null, true);
            });
        CallPage("ProjectSettings", "Select", -1);
        (asset.customMemberAssets, asset.memberRules, asset.logThisKeyMemberOnlyDefault) = (members, rules, 0);

        foreach ((string items, string name) in new[] { ("ResetItems", "menu-reset"), ("MoreItems", "menu-more") })
        {
            var menu = (VisualElement)EditorType("DebugxLog.Editor.DebugxSettingsMenu").GetMethod("Build", Any)
                .Invoke(null, new[] { CallPage("ProjectSettings", items), null });
            yield return InWindow(menu, 340, name);
        }
    }

    // Clicks, drags and typing in the member table, which the tests can't do without a graphics device.
    // 在成员表里点击、拖动、打字。测试没有图形设备，做不了。
    private static IEnumerable CheckInput(DebugxProjectSettingsAsset asset)
    {
        DebugxMemberInfoAsset[] members = asset.customMemberAssets;
        Type page = Page("ProjectSettings");
        PropertyInfo autoSave = EditorType("DebugxLog.Editor.DebugxStaticDataEditor").GetProperty("AutoSave", Any);
        autoSave.SetValue(null, false); // saving would write new code to compile. 保存会写出要编译的新代码。
        asset.customMemberAssets = new[] { "Ann", "Bob", "Cid" }.Select((name, i) => new DebugxMemberInfoAsset(i + 1) { signature = name }).ToArray();
        CallPage("ProjectSettings", "Select", 2);
        EditorWindow window = SettingsService.OpenProjectSettings("Project/Debugx");
        window.position = new Rect(40, 40, 1000, 800);
        yield return 0.6;

        // Where the page's own coordinates start in the window. 页面自己的坐标在窗口里从哪开始。
        var provider = (SettingsProvider)page.GetField("_settingsProvider", Any).GetValue(null);
        Action<string> draw = provider.guiHandler;
        object host = typeof(EditorWindow).GetField("m_Parent", Any).GetValue(window);
        Vector2 origin = Vector2.zero;
        provider.guiHandler = search =>
        {
            draw(search);
            if (Event.current.type == EventType.Repaint)
                origin = GUIUtility.GUIToScreenPoint(Vector2.zero) - ((Rect)host.GetType().GetProperty("screenPosition", Any).GetValue(host)).position;
        };
        window.Repaint();
        yield return 0.3;
        // Ask before clicking: after a click that was used, the page only has placeholder rects until its next pass.
        // 点击之前就要取：点击被用掉后，页面要到下一遍才有真正的位置。
        Vector2 At(float x, int row)
        {
            var header = (Rect)page.GetField("_tableRow", Any).GetValue(null);
            return origin + new Vector2(header.x + x, header.y + 20f * (row + 1) + 10f);
        }
        void Mouse(EventType type, Vector2 at) =>
            window.SendEvent(new Event { type = type, mousePosition = at, button = 0, clickCount = 1 });
        void Click(Vector2 at)
        {
            Mouse(EventType.MouseDown, at);
            Mouse(EventType.MouseUp, at);
        }
        string Names() => string.Join(",", asset.customMemberAssets.Select(m => m.signature));
        int Selected() => (int)page.GetField("_selected", Any).GetValue(null);
        void Expect(string what, object expected, object actual)
        {
            Debug.Log($"UISHOTS-INPUT {what}: {actual}");
            if (!Equals(expected, actual)) throw new Exception($"{what}: expected {expected}, got {actual}");
        }

        // The name field, below the last row; the first click into it selects the text. 最后一行下面的名称框；第一次点进去会选中全部文字。
        Click(At(200f, 4) + new Vector2(0f, 31f));
        yield return 0.3; // Unity 6 takes no keys before it has painted the field. Unity 6 画过输入框之后才收按键。
        foreach (char c in "Zoe") window.SendEvent(new Event { type = EventType.KeyDown, character = c });
        Expect("while typing", "Ann,Bob,Cid", Names());
        Click(At(120f, 4));
        yield return 0.3;
        Expect("a click on another row commits the name to its own member", "Zoe,Bob,Cid", Names());
        Expect("and selects that row", 4, Selected());

        Vector2 from = At(8f, 2), to = At(8f, 4) + new Vector2(0f, 6f);
        Mouse(EventType.MouseDown, from);
        for (int i = 1; i <= 5; i++) { Mouse(EventType.MouseDrag, Vector2.Lerp(from, to, i / 5f)); yield return 0.05; }
        Mouse(EventType.MouseUp, to);
        yield return 0.3;
        Expect("dragging the first row to the end", "Bob,Cid,Zoe", Names());
        Expect("keeps it selected", 4, Selected());

        // The Add button, above the right end of the table; then type a name straight away.
        // 表格右端上方的“新增成员”，点完直接打名字。
        float right = ((Rect)page.GetField("_tableRow", Any).GetValue(null)).width;
        Click(At(right - 80f, -2) - new Vector2(0f, 5f));
        yield return 0.5;
        foreach (char c in "New") window.SendEvent(new Event { type = EventType.KeyDown, character = c });
        window.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return, character = '\n' });
        yield return 0.3;
        Expect("a new member takes the name typed next", "Bob,Cid,Zoe,New", Names());
        Save(window, InputCheck);

        // Save in the title bar, with a name still being typed. 名称还在输入时点标题栏的“保存”。
        Click(At(200f, 5) + new Vector2(0f, 31f));
        yield return 0.3;
        window.SendEvent(new Event { type = EventType.KeyDown, character = 'X' });
        Click(new Vector2(930f, 55f));
        yield return 0.5;
        Expect("Save takes the name being typed along", true, Names().Contains("X"));
        Expect("and saves", false, page.GetProperty("HasUnsavedChanges", Any).GetValue(null));

        // The Reset menu, at the right end of the title bar. 标题栏最右边的“重置”菜单。
        try { Mouse(EventType.MouseDown, new Vector2(975f, 55f)); }
        catch (ExitGUIException) { } // opening a popup ends the event that way. 打开弹窗时就是这样结束事件的。
        yield return 0.05; // it closes by itself if the editor isn't in front. 编辑器不在前台时它会自己关掉。
        var menu = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(w => w.GetType().Name.Contains("PopupWindow"));
        Expect("the Reset menu opens with its items", 3, menu == null ? 0 : menu.rootVisualElement.Query<Button>().ToList().Count);
        menu.Close();

        provider.guiHandler = draw;
        page.GetField("_assetIsDirty", Any).SetValue(null, false);
        EditorUtility.ClearDirty(asset);
        window.Close();
        asset.customMemberAssets = members;
        CallPage("ProjectSettings", "Select", -1);
        autoSave.SetValue(null, true);
        page.GetField("_assetIsDirty", Any).SetValue(null, false);
        EditorUtility.ClearDirty(asset);
        yield return 0.2;
    }

    private static IEnumerable Preferences()
    {
        yield return Settings("preferences", 1000, 700);
        CallPage("Preferences", "SetPrint", -2, false);
        CallPage("Preferences", "SetPrint", 1, false);
        CallPage("Preferences", "SetLevel", 1, DebugxLogLevel.Warning);
        DebugxStaticData.EnableLogDefaultPrefs = false;
        DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs = 7;
        DebugxStaticData.LogOutputPrefs = true;
        DebugxStaticData.EnableWarningStackTracePrefs = true;
        yield return Settings("preferences-own", 1000, 700);
        yield return Settings("preferences-own-narrow", 560, 1000);
        CallPage("Preferences", "RevertAll");
    }

    // A tooltip as Unity draws it, on its own: it is a window that only shows under a resting mouse.
    // Unity 画出来的 tooltip，单独一张：它是一个窗口，平时只在鼠标停住时出现。
    private static IEnumerable Tooltip()
    {
        EditorWindow window = SettingsService.OpenProjectSettings("Project/Debugx");
        yield return 0.6;
        Type tooltip = typeof(EditorWindow).Assembly.GetType("UnityEditor.TooltipView", true);
        object host = typeof(EditorWindow).GetField("m_Parent", Any).GetValue(window);
        string text = EditorType("DebugxLog.Editor.EditorText").GetField("TipEnableLog", Any).GetValue(null).ToString();
        tooltip.GetMethod("Show", Any).Invoke(null, new[] { text, new Rect(100, 100, 100, 20), host });
        yield return 0.2;
        SaveHost(Resources.FindObjectsOfTypeAll(tooltip).Last(), "tooltip");
        tooltip.GetMethod("ForceClose", Any)?.Invoke(null, null);
        window.Close();
        yield return 0.2;
    }

    private static IEnumerable Settings(string name, int width, int height, Action before = null, Action after = null)
    {
        EditorWindow window = name.StartsWith("projectsettings")
            ? SettingsService.OpenProjectSettings("Project/Debugx")
            : SettingsService.OpenUserPreferences("Preferences/Debugx");
        window.position = new Rect(40, 40, width, height); // off-screen parts draw too. 超出屏幕的部分照样画。
        before?.Invoke();
        yield return 0.6;
        Save(window, name);
        after?.Invoke();
        window.Close();
        yield return 0.2;
    }

    // ---------- Data 数据 ----------

    // In memory only: the asset of the throwaway project. 只改内存里临时工程的设置资源。
    private static void PrepareMembers()
    {
        DebugxProjectSettingsAsset asset = DebugxProjectSettingsAsset.Instance;
        asset.customMemberAssets = asset.customMemberAssets.Take(1).Concat(new[]
        {
            new DebugxMemberInfoAsset(2) { signature = "Network", color = Color.HSVToRGB(0.33f, 0.15f, 0.95f) },
        }).ToArray();
        asset.memberRules = new[]
        {
            new DebugxMemberRuleAsset { type = DebugxMemberRuleType.Namespace, match = "Mirror", memberKey = 2 },
        };
        asset.ApplyTo(DebugxProjectSettings.Instance);
    }

    private const string Stack = "UnityEngine.Debug:Log (object,UnityEngine.Object)\n" +
                                 "DebugxLog.Debugx:Creator (DebugxLog.LogType,int,object,UnityEngine.Object,bool,bool)\n" +
                                 "Game.Loader:Finish () (at Assets/Game/Loader.cs:42)\n" +
                                 "Game.Loader:Update () (at Assets/Game/Loader.cs:18)";

    // A log as the DLL writes it. 一条日志，文本与 DLL 拼出来的一样。
    private static void AddLog(DebugxLogStore store, long id, LogType type, string signature, string color, int key, string message,
        string trace = Stack, NetTag tag = NetTag.None, bool writesName = true, string before = "",
        LogEntryCategory category = LogEntryCategory.Member)
    {
        string rich = before + "[Debugx]" + (tag == NetTag.None ? "" : tag + ": ")
            + (category == LogEntryCategory.Unregistered ? " UnregisteredMember : " + message
                : (writesName ? $"[Sig: {signature}]" : "") + (color != null ? $" <color=#{color}>{message}</color>" : " " + message));
        store.Buffer.Add(new DebugxLogEntry(type, rich, ConsoleTextUtil.StripRichText(message), trace, key, signature, color, null, tag,
            true, category, new DateTime(2026, 1, 1, 10, 24, 31).AddSeconds(id), id, 0, 1200 + (int)id * 17));
    }

    // Not printed by Debugx, or put under a member by a rule. 不是 Debugx 打的，或由规则归入成员。
    private static void AddPlain(DebugxLogStore store, long id, LogType type, string message, string trace = Stack, string signature = null, string color = null) =>
        store.Buffer.Add(new DebugxLogEntry(type, message, ConsoleTextUtil.StripRichText(message), trace,
            signature != null ? 2 : DebugxLogEntry.UncategorizedKey, signature, color, null, NetTag.None, false,
            signature != null ? LogEntryCategory.Member : LogEntryCategory.Uncategorized,
            new DateTime(2026, 1, 1, 10, 24, 31).AddSeconds(id), id, 0, -1));

    private static void FillRowKinds(DebugxLogStore store)
    {
        long id = store.Buffer.Count == 0 ? 0 : store.Buffer[store.Buffer.Count - 1].SequenceId;
        AddLog(store, ++id, LogType.Log, "Normal", "FFFFFF", -1, "Game started, white member");
        AddLog(store, ++id, LogType.Log, "Blur", "C8F0FF", 1, "Loading <b>scene \"Main\"</b> scene finished");
        AddLog(store, ++id, LogType.Warning, "Pathfinding.NavMesh.Builder", "FFD0A0", 3, "Long member name\nsecond line\nthird line\nfourth line", tag: NetTag.Server);
        AddLog(store, ++id, LogType.Log, "Gray", "9A9A9A", 4, "Gray member", tag: NetTag.Client);
        AddLog(store, ++id, LogType.Log, "Dark", "102040", 5, "A colour too dark for the dark skin");
        AddLog(store, ++id, LogType.Log, "NoColor", null, 6, "Member without a colour");
        AddLog(store, ++id, LogType.Log, "Silent", "C8FFC8", 7, "Member that doesn't write its name", writesName: false);
        AddLog(store, ++id, LogType.Log, null, null, DebugxRawLog.UnregisteredKey, "from key 99", tag: NetTag.Server, category: LogEntryCategory.Unregistered);
        AddLog(store, ++id, LogType.Error, "Blur", "C8F0FF", 1, "Log of a phone, no source files", "Game.Loader:Finish ()\nGame.Loader:Update ()",
            before: "<i>AndroidPlayer \"Phone\"</i> ");
        AddLog(store, ++id, LogType.Log, "Blur", "C8F0FF", 1, "The project's own text in front", before: "[1234] ");
        AddPlain(store, ++id, LogType.Log, "Put under a member by a rule", signature: "Network", color: "CFF2CF");
        AddPlain(store, ++id, LogType.Warning, "A plain Debug.Log\nline two");
    }

    private static void FillLogs(DebugxLogStore store, long id = 0)
    {
        void Add(LogType type, int key, string message, string trace = Stack, NetTag tag = NetTag.None)
        {
            DebugxMemberInfo member = DebugxProjectSettings.Instance.members.FirstOrDefault(m => m.key == key);
            if (member != null) AddLog(store, ++id, type, member.signature, member.color, key, message, trace, tag);
            else AddPlain(store, ++id, type, message, trace);
        }

        Add(LogType.Log, -1, "Game started");
        Add(LogType.Log, 1, "Loading scene \"Main\"");
        Add(LogType.Log, 2, "Connected to 127.0.0.1:7777", tag: NetTag.Server);
        Add(LogType.Log, 1, "Loading finished in <b>1.24 s</b>");
        Add(LogType.Warning, 2, "Ping is high: 320 ms", tag: NetTag.Client);
        Add(LogType.Log, -2, "Master switches to the next round");
        Add(LogType.Error, 1, "NullReferenceException: Object reference not set to an instance of an object");
        Add(LogType.Log, DebugxLogEntry.UncategorizedKey, "A plain Debug.Log from a plugin");
        Add(LogType.Log, -1, "Saved game");
    }

    // ---------- Capture 截图 ----------

    // Draws the window's view into a texture, so nothing else on the screen can get in and a covered window still works.
    // 把窗口的视图画进贴图：屏幕上别的东西进不来，窗口被盖住也能截。
    private static void Save(EditorWindow window, string view)
    {
        typeof(EditorWindow).GetMethod("RepaintImmediately", Any).Invoke(window, null);
        typeof(EditorWindow).GetMethod("RepaintImmediately", Any).Invoke(window, null);
        SaveHost(typeof(EditorWindow).GetField("m_Parent", Any).GetValue(window), view);
    }

    private static void SaveHost(object host, string view)
    {
        var area = (Rect)host.GetType().GetProperty("position", Any).GetValue(host);
        float scale = EditorGUIUtility.pixelsPerPoint;
        int width = Mathf.RoundToInt(area.width * scale), height = Mathf.RoundToInt(area.height * scale);

        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        MethodInfo grab = host.GetType().GetMethod("GrabPixels", Any, null, new[] { typeof(RenderTexture), typeof(Rect) }, null);
        grab.Invoke(host, new object[] { target, new Rect(0, 0, width, height) });
        Write(target, view, true);
        UnityEngine.Object.DestroyImmediate(target);
    }

    private static void Write(RenderTexture target, string view, bool upsideDown)
    {
        int width = target.width, height = target.height;
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = previous;

        if (upsideDown) // a window's view is read back that way. 窗口的视图读回来是上下颠倒的。
        {
            Color32[] pixels = texture.GetPixels32();
            var flipped = new Color32[pixels.Length];
            for (int row = 0; row < height; row++)
                Array.Copy(pixels, row * width, flipped, (height - 1 - row) * width, width);
            texture.SetPixels32(flipped);
        }

        string file = Path.Combine(SessionState.GetString(OutKey, ""), $"{string.Format(_tag, view)}-{width}x{height}.png");
        File.WriteAllBytes(file, texture.EncodeToPNG());
        Debug.Log("UISHOTS " + file);
        UnityEngine.Object.DestroyImmediate(texture);
    }

    // ---------- Preferences 偏好 ----------

    // EditorPrefs is shared by every Unity on the machine: everything the plugin would write goes under a prefix of the
    // script's own, removed at the end.
    // EditorPrefs 是本机所有 Unity 共用的：插件要写的东西都换到脚本自己的前缀下，结束时删掉。
    private static void Isolate()
    {
        _prefs = $"DebugxUiShots.{Application.unityVersion}.";
        SetStatic(typeof(DebugxStaticData), "_editorKeyPrefix", _prefs);
        ((IDictionary)Static(typeof(DebugxStaticData), "_editorIntCache")).Clear();
        SetStatic(EditorType("DebugxLog.Editor.DebugxEditorLanguage"), "PrefPrefix", _prefs);
        SetStatic(typeof(DebugxConsoleWindow), "PrefPrefix", _prefs + "Console.");
        SetStatic(EditorType("DebugxLog.Console.Editor.NativeConsoleRedirect"), "_enabled", false);
        foreach (DebugxConsoleWindow window in Resources.FindObjectsOfTypeAll<DebugxConsoleWindow>())
            window.Close(); // restored by the editor layout. 随编辑器布局恢复出来的。
    }

    private static void SetLanguage(bool chinese)
    {
        PropertyInfo setting = EditorType("DebugxLog.Editor.DebugxEditorLanguage").GetProperty("Setting", Any);
        setting.SetValue(null, Enum.ToObject(setting.PropertyType, chinese ? 1 : 2));
    }

    private static void Finish(int exitCode)
    {
        EditorApplication.update -= Tick;
        SessionState.EraseInt(Pass);
        try
        {
            foreach (string key in ((IDictionary)Static(typeof(DebugxStaticData), "_editorIntCache")).Keys.Cast<string>().ToList())
                DebugxStaticData.PlayerPrefsDeleteKey(key);
            foreach (string key in LastPages) EditorPrefs.SetString(key, SessionState.GetString(key, ""));
            // Text, or written in the first pass, so not among those. 是文本，或第一遍写的，不在上面那些里。
            foreach (string key in new[] { "ShowLog", "ShowWarning", "ShowError", "OnlyDebugx", "SearchRegex", "SearchMatchCase", "SearchStack", "ShowTimestamp",
                         "Maximized", "NetTagMode", "Collapse", "HiddenMembers", "DetailHeight", "PanelX", "PanelY", "PanelWidth", "PanelHeight" })
                DebugxStaticData.PlayerPrefsDeleteKey("Debugx.RuntimeConsole." + key);
            DebugxStaticData.PlayerPrefsDeleteKey("DebugxStaticData.MemberEnableDefaultDic");
            DebugxStaticData.PlayerPrefsDeleteKey("DebugxStaticData.MemberMinLevelDefaultDic");
            foreach (string key in new[]
                     {
                         "Language", "Console.LangChinese", "Console.ShowLog", "Console.ShowWarning", "Console.ShowError",
                         "Console.OnlyDebugx", "Console.NetTagMode", "Console.SearchRegex", "Console.SearchMatchCase",
                         "Console.SearchStack", "Console.ClearOnPlay", "Console.ClearOnRecompile", "Console.ClearOnBuild",
                         "Console.ShowTimestamp", "Console.MemberTags", "Console.InternalCalls", "Console.Collapse", "Console.BufferCapacity",
                         "Console.ShowFrame", "Console.RowLines", "Console.DetailHeight",
                     })
                EditorPrefs.DeleteKey(_prefs + key);
            EditorPrefs.DeleteKey(_prefs + "Console.HiddenMembers[" + Application.dataPath + "]");
        }
        finally
        {
            EditorApplication.Exit(exitCode);
        }
    }

    // ---------- Reflection 反射 ----------

    private static Type EditorType(string name) => typeof(DebugxConsoleWindow).Assembly.GetType(name, true);
    private static object Static(Type type, string name) => type.GetField(name, Any).GetValue(null);
    private static void SetStatic(Type type, string name, object value) => type.GetField(name, Any).SetValue(null, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Any).GetValue(target);
    private static void Call(object target, string name) => target.GetType().GetMethod(name, Any).Invoke(target, null);
}
