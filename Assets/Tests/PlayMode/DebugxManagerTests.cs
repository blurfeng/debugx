using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DebugxLog.Tests
{
    // Audit item 1: a DebugxManager subclass placed in the first scene must still get Create() called.
    // Unity runs the scene's Awake first and the AfterSceneLoad hook second; the test replays that order at runtime
    // (the test runner owns the first scene, so the hook is invoked by reflection).
    // 审查第 1 条：放在首个场景里的 DebugxManager 子类，其 Create() 仍须被调用。
    // Unity 先执行场景物体的 Awake，再执行 AfterSceneLoad 回调；本测试在运行时重放这一顺序
    //（首个场景归测试运行器所有，故经反射调用该回调）。
    public class DebugxManagerTests
    {
        private const string HookName = "CheckInstance";

        private static MethodInfo Hook()
        {
            MethodInfo hook = typeof(DebugxManager).GetMethod(HookName, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(hook, $"DebugxManager.{HookName} not found; update this test after renaming it.");
            return hook;
        }

        [Test]
        public void Hook_RunsAfterSceneLoad()
        {
            var attr = Hook().GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
            Assert.IsNotNull(attr);
            Assert.AreEqual(RuntimeInitializeLoadType.AfterSceneLoad, attr.loadType);
        }

        // P2-7: the Editor Console's "Open Log Folder" shows the folder the manager writes to.
        // P2-7：Editor Console 的“打开日志文件夹”打开的就是管理器写日志的目录。
        [Test]
        public void LogDirectory_IsTheOneTheEditorConsoleOpens()
        {
#if UNITY_EDITOR
            Assert.AreEqual(DebugxManager.EditorLogDirectory, DebugxLog.Tools.LogOutput.DirectoryPath);
#endif
        }

        // P3-6: an edit on a settings page during Play re-applies the settings; levels set at runtime stay, like the switches.
        // P3-6：Play 中在设置页改动会重新应用设置；运行时设过的级别与开关一样保留。
        [Test]
        public void ReapplyingSettings_KeepsRuntimeLevels()
        {
            const int kept = 987660, added = 987661;
            DebugxProjectSettings settings = DebugxProjectSettings.Instance;
            var asset = ScriptableObject.CreateInstance<DebugxProjectSettingsAsset>();
            try
            {
                asset.customMemberAssets = new[] { new DebugxMemberInfoAsset(kept) };
                asset.ApplyTo(settings);
                Assert.AreEqual(DebugxLogLevel.Log, Debugx.MemberMinLevel(kept));
                Debugx.SetMemberMinLevel(kept, DebugxLogLevel.Warning);
                Debugx.SetMemberEnable(kept, false);

                asset.customMemberAssets = new[]
                {
                    new DebugxMemberInfoAsset(kept) { minLevelDefault = DebugxLogLevel.Error },
                    new DebugxMemberInfoAsset(added) { minLevelDefault = DebugxLogLevel.Error },
                };
                asset.ApplyTo(settings);
                Assert.AreEqual(DebugxLogLevel.Warning, Debugx.MemberMinLevel(kept));
                Assert.IsFalse(Debugx.MemberIsEnable(kept));
                Assert.AreEqual(DebugxLogLevel.Error, Debugx.MemberMinLevel(added), "a new member starts from its default");
            }
            finally
            {
                Object.DestroyImmediate(asset);
                DebugxProjectSettingsAsset.Instance.ApplyTo(settings);
            }
        }

        [UnityTest]
        public IEnumerator SubclassInScene_GetsCreateCalled()
        {
            // Remove the manager auto-created at Play start, so the probe plays the one placed in the first scene.
            // 移除 Play 开始时自动创建的管理器，让探针扮演放在首个场景里的那一个。
            var existing = Object.FindAnyObjectByType<DebugxManager>();
            if (existing) Object.Destroy(existing.gameObject);
            yield return null;

            ProbeDebugxManager.CreateCalls = 0;
            var go = new GameObject(nameof(ProbeDebugxManager));
            var probe = go.AddComponent<ProbeDebugxManager>(); // Awake registers it as the instance. Awake 将其登记为实例。
            Assert.AreSame(probe, DebugxManager.Instance);

            Hook().Invoke(null, null);

            Assert.AreEqual(1, ProbeDebugxManager.CreateCalls, "Create() of the scene's manager subclass was not called");

            Object.Destroy(go);
            yield return null;
        }

        // A manager on a child GameObject is destroyed with its scene (DontDestroyOnLoad keeps roots only): Awake says so, instead
        // of Unity's own warning.
        // 挂在子物体上的管理器会随场景销毁（DontDestroyOnLoad 只对根物体生效）：由 Awake 给出警告，而不是 Unity 自己的那条。
        [UnityTest]
        public IEnumerator ManagerOnChild_Warns()
        {
            var existing = Object.FindAnyObjectByType<DebugxManager>();
            if (existing) Object.Destroy(existing.gameObject);
            yield return null;

            var root = new GameObject("ManagerParent");
            var child = new GameObject(nameof(ProbeDebugxManager));
            child.transform.SetParent(root.transform);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[Debugx\] DebugxManager is on a child GameObject"));
            int unityWarnings = 0;
            Application.LogCallback count = (message, stack, type) => { if (message.Contains("DontDestroyOnLoad only works")) unityWarnings++; };
            Application.logMessageReceived += count;
            var probe = child.AddComponent<ProbeDebugxManager>();
            Application.logMessageReceived -= count;
            Assert.AreSame(probe, DebugxManager.Instance);
            Assert.AreEqual(0, unityWarnings);

            Object.Destroy(root);
            yield return null;
        }
    }
}
