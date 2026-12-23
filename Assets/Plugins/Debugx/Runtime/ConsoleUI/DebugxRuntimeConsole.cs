using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
// ENABLE_INPUT_SYSTEM only reflects the Player setting "Active Input Handling"; DEBUGX_INPUT_SYSTEM (asmdef versionDefines)
// says the Input System package is actually installed. Both are required, or a project set to New/Both without the
// package would fail to compile here.
// ENABLE_INPUT_SYSTEM 只反映 Player 设置 "Active Input Handling"；DEBUGX_INPUT_SYSTEM（asmdef versionDefines）表示确实安装了
// Input System 包。两者都需满足，否则设为 New/Both 却没装包的项目会在这里编译失败。
#if ENABLE_INPUT_SYSTEM && DEBUGX_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DebugxLog.Console.Runtime
{
    /// <summary>
    /// The runtime, on-device Debugx Console: a Runtime-UIToolkit log viewer that drives the SAME shared
    /// <see cref="DebugxLogStore"/> as the Editor Console (<c>DebugxConsoleWindow</c>). This class is display-only —
    /// all capture / buffering / filtering / collapsing / search / statistics live in the shared model layer
    /// (<c>DebugxLog.Console</c>) and are reused unchanged. Editor-only powers (source navigation, Error Pause,
    /// Clear-on-Recompile) are absent by design; the runtime degrades to text-only stack frames.
    ///
    /// It self-mounts at play start, or when the game calls <see cref="SetVisible"/> (DEBUG_X only), onto a
    /// DontDestroyOnLoad GameObject carrying a <see cref="UIDocument"/> whose <see cref="PanelSettings"/> is loaded from
    /// <c>Resources/Console</c>. The panel starts hidden behind a small floating button; the backquote key toggles it on desktop.
    ///
    /// 运行时、设备端的 Debugx Console：一个 Runtime-UIToolkit 日志查看器，驱动与 Editor 版 Console
    /// （<c>DebugxConsoleWindow</c>）相同的共享 <see cref="DebugxLogStore"/>。本类只有显示层——采集/缓冲/过滤/折叠/搜索/统计
    /// 都在共享模型层（<c>DebugxLog.Console</c>）里原样复用。Editor 专属能力（源码跳转、错误暂停、重编译清空）按设计缺省；
    /// 运行时降级为仅文本堆栈。游戏启动时或游戏调用 <see cref="SetVisible"/> 时自挂载（仅 DEBUG_X），挂到带 <see cref="UIDocument"/> 的 DontDestroyOnLoad
    /// GameObject 上，其 <see cref="PanelSettings"/> 从 <c>Resources/Console</c> 加载。面板初始隐藏在一个小悬浮按钮后，
    /// 桌面端反引号键开合。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")] // created by Bootstrap; see OnEnable for a copy added by hand. 由 Bootstrap 创建；手动添加的副本见 OnEnable。
    public partial class DebugxRuntimeConsole : MonoBehaviour
    {
        // The PanelSettings asset, loaded from Resources. The package ships it under a "Debugx" subfolder so a game's own
        // Resources asset called "Console" can't be picked instead; a plain "Console" (what older docs told users to create
        // when it was missing) is still accepted as a fallback.
        // PanelSettings 资源，从 Resources 加载。随包的那份放在 "Debugx" 子目录，避免游戏自己名为 "Console" 的 Resources 资源被误用；
        // 仍兼容旧文档让用户在缺失时自建的同名 "Console"。
        // Not const: tests point them at nothing. 非 const：测试会让它们指向不存在的资源。
        private static string PanelSettingsResource = "Debugx/Console";
        private static string LegacyPanelSettingsResource = "Console";

        // The bundled fallback ThemeStyleSheet (package-internal: Resources/Debugx/DebugxRuntimeTheme.tss). Assigned to
        // the PanelSettings when it has no theme set — e.g. a user-created PanelSettings. Loaded by name, so no
        // cross-package GUID reference is involved.
        // 包内自带的回退主题（包内部：Resources/Debugx/DebugxRuntimeTheme.tss）。当 PanelSettings 未设置主题时赋给它——例如用户
        // 自建的 PanelSettings。按名加载，不涉及任何跨包 GUID 引用。
        private const string ThemeResource = "Debugx/DebugxRuntimeTheme";

        private static DebugxRuntimeConsole _instance;

        // Early-capture store, created at BeforeSceneLoad — i.e. BEFORE DebugxManager's AfterSceneLoad Awake — so logs
        // emitted before this console's GameObject even exists (e.g. DebugxManager.Awake) are still captured. Only the
        // collector subscription runs that early; entries queue in the collector until OnEnable hands this store to the
        // instance and the first Update pumps them into the buffer. See EarlyCapture. Without this, the runtime console
        // (unlike the Editor Console, whose collector is already subscribed / whose logs persist across domain reloads)
        // would miss everything logged before AfterSceneLoad, because the Unity log channels have no history.
        // 提前采集 store，在 BeforeSceneLoad 创建——即早于 DebugxManager 的 AfterSceneLoad Awake——使本 Console 的 GameObject
        // 尚未存在时发出的日志（如 DebugxManager.Awake）也能被采集。此时只做采集器订阅；条目在采集器里排队，直到 OnEnable 把该
        // store 交接给实例、首帧 Update 将其排入缓冲。见 EarlyCapture。没有它，运行时 Console（不同于 Editor 版——其采集器早已
        // 订阅、日志还能跨域重载留存）会漏掉 AfterSceneLoad 之前的一切，因为 Unity 日志通道没有历史。
        private static DebugxLogStore _earlyStore;

#if DEBUG_X
        // Subscribe to the log channels as early as possible (before scenes load, hence before DebugxManager.Awake's
        // AfterSceneLoad callback), so early logs land in the collector's queue and are drained by the console's first
        // Pump. Only the subscription happens here; the panel UI is still built later in Bootstrap. Gated by the same
        // opt-out as Bootstrap so a disabled runtime console captures nothing.
        // 尽早订阅日志通道（在场景加载前，故早于 DebugxManager.Awake 的 AfterSceneLoad 回调），使早期日志进入采集器队列，由
        // Console 首帧 Pump 排空。此处仅订阅；面板 UI 仍在 Bootstrap 里稍后构建。与 Bootstrap 同一开关门控，关闭时不采集。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EarlyCapture()
        {
            if (_earlyStore != null || _instance != null || !Application.isPlaying) return;
            if (_openRequested)
            {
                // Opened even earlier: a 2022.3 player destroys what was created back then when it loads the first scene.
                // 更早就打开过：2022.3 的打包版加载首个场景时，会销毁那时创建的物体。
                SetVisible(true);
                return;
            }
            if (!DebugxStaticData.RuntimeConsoleEnabled) return;

            _earlyStore = new DebugxLogStore(DebugxStaticData.RuntimeConsoleBufferCapacity);
            _earlyStore.Start();
        }

        // Auto-created after the first scene loads, only in Play. Mirrors DebugxManager's [RuntimeInitializeOnLoadMethod]
        // bootstrap; no scene setup or prefab is required.
        // 首个场景加载后自动创建，仅 Play 期。对齐 DebugxManager 的 [RuntimeInitializeOnLoadMethod] 引导；无需场景配置或预制体。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null || !Application.isPlaying) return;

            // User opt-out (Editor Console > Runtime > "Enable in-game runtime Console"): skip self-creation when off.
            // Read once here, so toggling it applies on the next entry to Play. 用户可在 Editor Console > Runtime >
            // “启用游戏内运行时 Console” 关闭：关闭时不自建。此处读取一次，故改动在下次进入 Play 生效。
            if (!DebugxStaticData.RuntimeConsoleEnabled)
            {
                // Turned off after EarlyCapture ran (e.g. by game code in the first scene's Awake): release its
                // subscription, which would otherwise keep collecting all run with nobody to pump it.
                // 在 EarlyCapture 之后被关掉（如首个场景 Awake 里的游戏代码）：释放其订阅，否则它会整局采集却无人 Pump。
                _earlyStore?.Stop();
                _earlyStore = null;
                return;
            }

            Create();
        }
#endif

        // Leaves _instance null when it can't create one. 无法创建时 _instance 仍为 null。
        private static void Create()
        {
            PanelSettings panelSettings = Resources.Load<PanelSettings>(PanelSettingsResource)
                                          ?? Resources.Load<PanelSettings>(LegacyPanelSettingsResource);
            if (panelSettings == null)
            {
                // No console will be created, so release the early-capture subscription (see EarlyCapture) — otherwise it
                // would keep collecting with no consumer to pump it. 不会创建 Console，故释放提前采集订阅（见 EarlyCapture）——
                // 否则它会一直采集却无人 Pump。
                _earlyStore?.Stop();
                _earlyStore = null;
                if (_missingWarned) return; // the game may call SetVisible(true) again and again. 游戏可能反复调用 SetVisible(true)。
                _missingWarned = true;
                Debug.LogWarning(
                    $"[Debugx] 运行时 Console 未启用：未找到 PanelSettings 'Resources/{PanelSettingsResource}'。" +
                    " 请在任意 Resources 目录的 Debugx 子目录下创建 UI Toolkit > Panel Settings Asset 并命名为 Console。" +
                    $" Runtime Console disabled: PanelSettings 'Resources/{PanelSettingsResource}' not found; create a UI Toolkit Panel Settings Asset named Console in a Resources/Debugx folder.");
                return;
            }

            // When installed as a UPM package, the PanelSettings' theme (themeUss) may point at a Theme Style Sheet
            // that lived in the dev project (Assets/UI Toolkit/UnityThemes/...) and is NOT shipped inside the package,
            // so it resolves to null in the consumer project. A runtime panel with no theme refuses to render
            // ("No Theme Style Sheet set to PanelSettings ..."). Fall back to the package-bundled default theme,
            // loaded by name so no cross-package GUID is involved. Only fill in when unset, so a theme the user
            // deliberately assigned is respected. Assigned BEFORE UIDocument.panelSettings so no warning is emitted.
            // 作为 UPM 包安装时，PanelSettings 的主题（themeUss）可能指向开发工程里（Assets/UI Toolkit/UnityThemes/...）、
            // 未随包发布的主题样式表，在消费者项目里解析为 null。缺少主题的运行时面板拒绝渲染
            // （"No Theme Style Sheet set to PanelSettings ..."）。回退到包内自带的默认主题，按名加载、不涉及跨包 GUID。
            // 仅在未设置时填入，以尊重用户特意指定的主题。在赋值 UIDocument.panelSettings 之前完成，故不会触发警告。
            if (panelSettings.themeStyleSheet == null)
            {
                ThemeStyleSheet theme = Resources.Load<ThemeStyleSheet>(ThemeResource);
                if (theme != null)
                {
                    panelSettings.themeStyleSheet = theme;
                }
                else
                {
                    Debug.LogWarning(
                        $"[Debugx] 运行时 Console 主题缺失：PanelSettings '{PanelSettingsResource}' 未设置 Theme Style" +
                        $" Sheet，且未找到包内回退主题 'Resources/{ThemeResource}'。面板可能无法正常渲染。");
                }
            }

            // Create inactive first so PanelSettings is assigned BEFORE UIDocument.OnEnable builds the panel.
            // 先建为未激活，使 PanelSettings 在 UIDocument.OnEnable 建面板之前就已赋值。
            var go = new GameObject("DebugxRuntimeConsole");
            go.SetActive(false);
            DontDestroyOnLoad(go);

            var doc = go.AddComponent<UIDocument>();
            // Draw order against the game's own UI Toolkit panels comes from PanelSettings.sortingOrder (30000 on the shipped
            // Console.asset); UIDocument.sortingOrder only orders documents within one panel.
            // 相对游戏自身 UI Toolkit 面板的绘制顺序取决于 PanelSettings.sortingOrder（随包的 Console.asset 为 30000）；
            // UIDocument.sortingOrder 只在同一个面板内部排序。
            doc.panelSettings = panelSettings;

            _instance = go.AddComponent<DebugxRuntimeConsole>();
            _instance._document = doc;

            go.SetActive(true);
        }

        private UIDocument _document;
        private DebugxLogStore _store;
        private readonly LogFilterCriteria _criteria = new LogFilterCriteria();
        private readonly List<CollapsedRow> _rows = new List<CollapsedRow>();

        private bool _uiBuilt;
        private bool _visible; // kept while the console is disabled, so enabling it again brings the panel back. 停用期间保留，重新启用后面板照旧。
        private bool _running; // between OnEnable and OnDisable. 处于 OnEnable 与 OnDisable 之间。

        // Each rebuild walks the whole buffer, so new logs refresh the view at most this often (seconds, unscaled).
        // 每次重建都要遍历整个缓冲，故新日志触发的刷新最短间隔为此值（秒，不受 timeScale 影响）。
        private const float RebuildInterval = 0.1f;
        private float _lastRebuildTime;
        private int _countedVersion; // of the buffer, when the counts were last updated. 上次更新计数时缓冲的版本。

#if (ENABLE_INPUT_SYSTEM && DEBUGX_INPUT_SYSTEM) || ENABLE_LEGACY_INPUT_MANAGER
        // Multi-finger tap debounce: fires once when the finger count first reaches the threshold, re-armed only after
        // every finger lifts (so holding fingers down or adjusting them doesn't retoggle). Shared by both input backends;
        // guarded so it isn't an unused field (CS0414) when neither input backend is compiled in.
        // 多指点击防抖：手指数首次达到阈值时触发一次，仅在全部手指抬起后重新武装（故按住或调整手指不会反复开合）。新旧输入系统共用；
        // 加守卫避免在两套输入都未编译进来时成为未使用字段（CS0414）。
        private bool _multiTouchArmed = true;
#endif

        private void OnEnable()
        {
            // Only Bootstrap supplies the UIDocument. A copy added by hand (Add Component, a prefab) could never show a panel
            // and would only collect every log a second time, so it switches itself off.
            // 只有 Bootstrap 会配好 UIDocument。手动挂上的副本（Add Component、预制体）永远显示不了面板，只会把每条日志再采集一遍，故自行禁用。
            if (_document == null)
            {
                Debug.LogWarning($"[Debugx] DebugxRuntimeConsole is created automatically; remove the one added to '{name}'. 游戏内 Console 会自动创建，请移除手动添加在 '{name}' 上的这个组件。");
                enabled = false;
                return;
            }

            // Reuse the early-capture store (subscribed at BeforeSceneLoad) so logs from before this GameObject existed —
            // e.g. DebugxManager.Awake — are not lost. Fall back to a fresh store if early capture didn't run (e.g. the
            // console was enabled after BeforeSceneLoad). Start() is idempotent, so reusing an already-started store is safe.
            // 复用提前采集的 store（在 BeforeSceneLoad 订阅），使本 GameObject 存在之前的日志——如 DebugxManager.Awake——不丢失。
            // 若提前采集未运行（如在 BeforeSceneLoad 之后才启用 Console）则退回新建。Start() 幂等，复用已启动的 store 也安全。
            // On a re-enable (the GameObject was deactivated and activated again) keep the existing store and its logs.
            // 重新启用时（GameObject 被停用后再激活）沿用已有的 store 及其日志。
            if (_store == null) _store = _earlyStore ?? new DebugxLogStore(DebugxStaticData.RuntimeConsoleBufferCapacity);
            _earlyStore = null;
            _store.Start();
            DebugxProjectSettingsAsset.OnApplyTo += ApplyMemberRules;
            ApplyMemberRules();
            // Before the first Pump, so logs from before the panel existed are counted too.
            // 在第一次 Pump 之前订阅，面板建好之前的日志也能数到。
            _store.Collector.EntryProduced += CountNewEntry;

            // Load persisted toolbar state here — before the toolbar is built — so each control syncs its initial value
            // and the filter applies from the first frame. 在此加载持久化的工具栏状态——早于工具栏构建——使各控件同步初始值、
            // 过滤从首帧即生效。
            LoadViewPrefs();

            _running = true;
            ReportVisibility();
        }

        private void OnDisable()
        {
            if (_store == null) return; // never started: a copy added by hand (see OnEnable). 从未启动：手动添加的副本（见 OnEnable）。

            SaveViewPrefs(); // persist toolbar state on teardown (play exit / GameObject destroy). 拆卸时（退出 Play/销毁）持久化工具栏状态。
            _store?.Stop();
            _store.Collector.EntryProduced -= CountNewEntry;
            DebugxProjectSettingsAsset.OnApplyTo -= ApplyMemberRules;
            _lastScrollValue = 0f;

            // UIDocument drops its root when disabled and creates a fresh, empty one when enabled again, so the panel must
            // be rebuilt on that new root (and its scroll view hooked again) — otherwise the overlay stays invisible.
            // UIDocument 停用时丢弃根元素，再次启用时新建一个空的根元素，因此必须在新根上重建面板（并重新挂接滚动视图）——否则叠层一直不可见。
            // When only this component is disabled the root stays, so the panel is taken off it here.
            // 只停用本组件时根元素还在，所以在这里把面板从上面摘掉。
            _uiRoot?.RemoveFromHierarchy();
            _uiBuilt = false;
            _listScroll = null;
            _panelWidth = _panelHeight = 0f;
            _selectedRows.Clear();
            _selectedIndex = -1; // the rebuilt list starts with nothing selected. 重建的列表起始无选中。
            _stickToBottom = true; // and at the bottom, following new logs. 并且在底部、追随新日志。

            _running = false;
            ReportVisibility();
        }

        private void ApplyMemberRules()
        {
            DebugxProjectSettingsAsset asset = DebugxProjectSettingsAsset.Instance;
            _store.Collector.SetMemberRules(asset != null
                ? asset.memberRules?.Select(r => new LogMemberRule((LogMemberRuleType)r.type, r.match, r.memberKey))
                : null);
        }

        // Also persist when the app is paused, so a backgrounded-then-killed mobile app keeps its toolbar state (OnDisable
        // may not run in that case). 应用暂停时也持久化，使移动端“后台后被杀”仍保留工具栏状态（此时 OnDisable 可能不执行）。
        private void OnApplicationPause(bool pause)
        {
            // Not for a copy added by hand: it never loaded the prefs, so it would write the defaults over them (see OnEnable).
            // 手动添加的副本除外：它从未加载偏好，会用默认值覆盖（见 OnEnable）。
            if (pause && _store != null) SaveViewPrefs();
        }

        private void Update()
        {
            if (_store == null) return;

            _store.Pump(); // keep capturing even while the panel is hidden. 即使面板隐藏也持续采集。

            // UIDocument.rootVisualElement can take a frame to become available; retry until it does.
            // rootVisualElement 可能延后一帧才可用；重试直到可用。
            if (!_uiBuilt) TryBuildUI();

            HandleToggleInput();
            if (_uiBuilt)
            {
                UpdateSafeArea();
                if (_visible) FollowNewest();
                UpdateBadges();
            }

            // Not while the list is scrolled up: once the buffer is full every new log evicts the oldest and shifts every
            // row, so the history being read would keep sliding away. It catches up when scrolled back to the bottom;
            // user actions still refresh at once (ForceRefresh).
            // 列表往上翻时不刷新：缓冲满后每条新日志都会挤掉最旧的一条、让所有行前移，正在看的历史会一直滑走。回到底部后补刷；
            // 用户操作仍立即刷新（ForceRefresh）。
            // Except when highlighting gave the search regex up: the rows still follow it. 高亮时放弃了搜索正则则除外：列表还是按正则过滤的。
            if (!_uiBuilt || !_visible || Time.unscaledTime - _lastRebuildTime < RebuildInterval) return;
            if (_stickToBottom || !ListCanScroll() || _store.Filter.SearchError != _shownSearchError)
            {
                if (!_store.TryRebuildView()) return;
                _lastRebuildTime = Time.unscaledTime;
                RefreshView();
            }
            else if (_store.Buffer.Version != _countedVersion)
            {
                _lastRebuildTime = Time.unscaledTime;
                _countedVersion = _store.Buffer.Version;
                _store.Recount(); // the counts go on. 计数照常更新。
                UpdateCounts();
            }
        }

        private void TryBuildUI()
        {
            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null) return;

            BuildUI(root);
            ApplyCriteria();
            UpdateSearchState();
            ApplyVisible();
            _uiBuilt = true;
        }

        private void HandleToggleInput()
        {
            // Backquote toggles the console on desktop; a multi-finger tap toggles it on touch devices (plus the floating
            // button). The new Input System path takes priority via #if/#elif, so a project with Both input backends
            // enabled compiles only the new path and never toggles twice in one frame (open→close); a project with only
            // the legacy Input Manager falls back to it. 反引号键在桌面端开合 Console；触屏端多指点击开合（外加悬浮按钮）。
            // 用 #if/#elif 让新输入系统优先：同时启用两套输入（Both）的工程只编译新输入分支，不会同一帧开→关抵消；仅旧输入的工程回退到旧输入。
#if ENABLE_INPUT_SYSTEM && DEBUGX_INPUT_SYSTEM
            if (ReadToggleInputSystem())
                SetPanelVisible(!_visible);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (ReadToggleLegacy())
                SetPanelVisible(!_visible);
#endif
        }

#if ENABLE_INPUT_SYSTEM && DEBUGX_INPUT_SYSTEM
        // New Input System reader: backquote key + multi-finger tap. Keyboard/Touchscreen can be null when the matching
        // device is absent, so both are null-checked. Active fingers are those whose press is held this frame.
        // 新输入系统读取：反引号键 + 多指点击。无对应设备时 Keyboard/Touchscreen 可能为 null，故判空。活跃手指即本帧处于按下状态的触点。
        private bool ReadToggleInputSystem()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.backquoteKey.wasPressedThisFrame)
                return true;

            int activeTouchCount = 0;
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                var touches = touchscreen.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (touches[i].press.isPressed)
                        activeTouchCount++;
                }
            }

            return UpdateMultiTouchArm(activeTouchCount);
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER && !(ENABLE_INPUT_SYSTEM && DEBUGX_INPUT_SYSTEM)
        // Legacy Input Manager reader: backquote key + multi-finger tap. Compiled only when the new Input System is not
        // active (Both routes through the new path above). 旧 Input Manager 读取：反引号键 + 多指点击。仅在未启用新输入系统时编译
        // （Both 走上面的新输入分支）。
        private bool ReadToggleLegacy()
        {
            if (Input.GetKeyDown(KeyCode.BackQuote))
                return true;

            return UpdateMultiTouchArm(Input.touchCount);
        }
#endif

#if (ENABLE_INPUT_SYSTEM && DEBUGX_INPUT_SYSTEM) || ENABLE_LEGACY_INPUT_MANAGER
        // Multi-finger tap debounce: returns true once when the active-finger count first reaches the threshold, re-armed
        // only after every finger lifts. Shared by both input backends. 多指点击防抖：活跃手指数首次达到阈值时返回一次 true，
        // 仅在全部手指抬起后重新武装。新旧输入系统共用。
        private bool UpdateMultiTouchArm(int activeTouchCount)
        {
            if (activeTouchCount >= DebugxRuntimeConsoleStyle.SummonTouchCount)
            {
                if (_multiTouchArmed)
                {
                    _multiTouchArmed = false;
                    return true;
                }
            }
            else if (activeTouchCount == 0)
            {
                _multiTouchArmed = true; // re-arm only once every finger has lifted. 仅在全部手指抬起后重新武装。
            }

            return false;
        }
#endif

        /// <summary>
        /// Show or hide the in-game console panel, e.g. from your own gesture / hotkey (shake-to-open). Main thread only.
        /// <c>SetVisible(true)</c> creates the console first when there is none, whatever
        /// <see cref="DebugxStaticData.RuntimeConsoleEnabled"/> says, and doesn't change that setting. Logs from before the
        /// console was created are not in it. <c>SetVisible(false)</c> without a console does nothing. While the console's
        /// GameObject is inactive the call is only remembered, and takes effect once it is active again. This assembly only
        /// compiles with DEBUG_X defined, so wrap calls in <c>#if DEBUG_X</c>.
        /// 显示或隐藏游戏内 Console 面板，例如绑定到自己的手势/热键（摇一摇唤出）。只能在主线程调用。没有 Console 时，
        /// <c>SetVisible(true)</c> 会先创建，不管 <see cref="DebugxStaticData.RuntimeConsoleEnabled"/> 是什么值，也不改它；
        /// 创建之前的日志不在其中。没有 Console 时 <c>SetVisible(false)</c> 不做任何事。Console 的 GameObject 被停用期间，
        /// 调用只会记下来，重新激活后才生效。
        /// 本程序集只在定义了 DEBUG_X 时编译，调用处请包在 <c>#if DEBUG_X</c> 里。
        /// </summary>
        public static void SetVisible(bool visible)
        {
            // Not while quitting: called from some OnDestroy after the console is gone, it would leave a new object behind.
            // 退出时不创建：Console 已销毁后，若某个 OnDestroy 里调用到这里，会留下一个新物体。
            if (_instance == null && visible && Application.isPlaying && !Application.exitCancellationToken.IsCancellationRequested)
                Create();
            _openRequested = visible;
            if (_instance != null) _instance.SetPanelVisible(visible);
        }

        /// <summary>
        /// Whether the in-game console panel is open. False when there is no console or it is disabled.
        /// 游戏内 Console 面板是否开着。没有 Console 或它被停用时为 false。
        /// </summary>
        public static bool IsVisible => _instance != null && _instance._running && _instance._visible;

        /// <summary>
        /// Raised on the main thread with the new <see cref="IsVisible"/> each time it changes, however the panel was opened or
        /// closed; disabling or destroying the console while it is open counts as closing. An exception in a subscriber is
        /// logged and doesn't affect the others. A subscriber may call <see cref="SetVisible"/>: that change is raised after
        /// every subscriber has received the current one. If subscribers keep undoing each other, their calls are ignored after
        /// a few rounds. Subscribe from <see cref="RuntimeInitializeLoadType.BeforeSceneLoad"/> on, and unsubscribe when the
        /// subscriber is destroyed; subscriptions don't carry over to the next Play.
        /// <see cref="IsVisible"/> 每次变化时在主线程触发，参数为新值，不论面板是怎么开关的；开着时停用或销毁 Console 也算关上。
        /// 某个订阅者抛出的异常会打印出来，不影响其他订阅者。订阅者里可以调用 <see cref="SetVisible"/>：等所有订阅者都收到当前这次之后，
        /// 再触发新的变化。几个订阅者一直互相改回时，几轮之后不再理会它们的调用。最早从
        /// <see cref="RuntimeInitializeLoadType.BeforeSceneLoad"/> 起订阅，订阅者销毁时要退订；订阅不会带到下一次 Play。
        /// </summary>
        public static event Action<bool> VisibilityChanged;

        // Odd, so subscribers that keep undoing each other end on the state asked for first.
        // 取奇数：订阅者一直互相改回时，最后停在最初要求的状态。
        private const int MaxReportRounds = 5;

        private static bool _reportedVisible; // what the subscribers were last told. 上次告诉订阅者的状态。
        private static bool _reporting, _lastReportRound;
        private static bool _openRequested; // the last SetVisible, see EarlyCapture. 最近一次 SetVisible 的要求，见 EarlyCapture。
        private static bool _missingWarned;

#if DEBUG_X
        // Without a domain reload on entering Play, statics keep the last run's values. 进入 Play 不重载域时，静态字段会留着上一次运行的值。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetVisibilityState()
        {
            VisibilityChanged = null;
            _reportedVisible = _openRequested = IsVisible;
            _reporting = _lastReportRound = _missingWarned = false;
        }
#endif

        // Call after anything that may change IsVisible. 凡是可能改变 IsVisible 的地方，之后都要调用。
        private static void ReportVisibility()
        {
            if (_reporting) return; // called from a subscriber: the loop below picks the change up. 由订阅者触发：下面的循环会处理这次变化。
            _reporting = true;
            for (int round = 1; round <= MaxReportRounds && _reportedVisible != IsVisible; round++)
            {
                _lastReportRound = round == MaxReportRounds;
                bool visible = _reportedVisible = IsVisible;
                if (VisibilityChanged == null) continue;
                foreach (Delegate subscriber in VisibilityChanged.GetInvocationList())
                {
                    try { ((Action<bool>)subscriber)(visible); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            }
            _reporting = _lastReportRound = false;
        }

        // Every way to open or close the panel goes through here. 打开与关闭面板的所有途径都经过这里。
        private void SetPanelVisible(bool visible)
        {
            if (visible == _visible) return;
            if (_lastReportRound)
            {
                Debug.LogWarning("[Debugx] SetVisible ignored: VisibilityChanged subscribers keep opening and closing the runtime Console. 已忽略 SetVisible：VisibilityChanged 的订阅者一直在反复开关游戏内 Console。");
                return;
            }

            _visible = visible;
            if (visible) _newErrors = 0; // seen now. 已经看到了。
            ApplyVisible();
            if (visible && _uiBuilt)
            {
                _stickToBottom = true; // reopening shows the newest logs. 重新打开时显示最新日志。
                _store.MarkViewDirty();
                _store.TryRebuildView();
                RefreshView();
            }
            ReportVisibility();
        }

        private void ApplyVisible()
        {
            if (!_visible) ClosePopup();
            if (_panelRoot != null) _panelRoot.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (_openButton != null) _openButton.style.display = _visible ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
