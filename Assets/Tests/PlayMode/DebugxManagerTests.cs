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

        [UnityTest]
        public IEnumerator SubclassInScene_GetsCreateCalled()
        {
            // Remove the manager auto-created at Play start, so the probe plays the one placed in the first scene.
            // 移除 Play 开始时自动创建的管理器，让探针扮演放在首个场景里的那一个。
            var existing = Object.FindObjectOfType<DebugxManager>();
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
    }
}
