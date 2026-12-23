#if DEBUG_X // Debugx.Log calls compile away without DEBUG_X. 没有 DEBUG_X 时 Debugx.Log 调用会被编译移除。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DebugxLog.Tests
{
    // P3-6: a member's minimum log level. Keeping it when settings are re-applied during Play is tested in DebugxManagerTests,
    // the in-game popup in DebugxRuntimeConsoleMobileTests.
    // P3-6：成员的最低日志级别。Play 中重新应用设置后保留在 DebugxManagerTests 里测，游戏内弹层在 DebugxRuntimeConsoleMobileTests 里测。
    public class MemberMinLevelTests
    {
        private const int Key = 987657, OtherKey = 987658, UnregisteredKey = 987659;
        private const string Signature = "LevelProbe";
        private const string Msg = "min-level-probe";

        // Records what Unity's logger is given and prints nothing, so LogError doesn't fail the test.
        // 记录 Unity 的 logger 收到的内容、但不打印，使 LogError 不会让测试失败。
        private sealed class CaptureHandler : ILogHandler
        {
            private readonly List<LogType> _types = new List<LogType>();
            public void LogFormat(LogType logType, Object context, string format, params object[] args)
            {
                if (args.Length > 0 && args[0].ToString().Contains(Msg)) lock (_types) _types.Add(logType);
            }
            public void LogException(Exception exception, Object context) { }

            public LogType[] Take()
            {
                lock (_types)
                {
                    LogType[] types = _types.ToArray();
                    _types.Clear();
                    return types;
                }
            }
        }

        private readonly CaptureHandler _printed = new CaptureHandler();
        private ILogHandler _handler;
        private DebugxMemberInfo[] _members;
        private bool _enableLog, _enableLogMember, _allowUnregistered;
        private int _onlyKey;
        private Dictionary<int, bool> _enablePrefs;
        private Dictionary<int, DebugxLogLevel> _levelPrefs;

        [SetUp]
        public void SetUp()
        {
            _members = DebugxProjectSettings.Instance.members;
            _enableLog = Debugx.enableLog;
            _enableLogMember = Debugx.enableLogMember;
            _allowUnregistered = Debugx.allowUnregisteredMember;
            _onlyKey = Debugx.logThisKeyMemberOnly;
            _enablePrefs = new Dictionary<int, bool>(DebugxStaticData.MemberEnableDefaultDicPrefs);
            _levelPrefs = new Dictionary<int, DebugxLogLevel>(DebugxStaticData.MemberMinLevelDefaultDicPrefs);
            _handler = Debug.unityLogger.logHandler;

            UseMembers(new DebugxMemberInfo(Key, Signature), new DebugxMemberInfo(OtherKey, "LevelOther"));
            Debug.unityLogger.logHandler = _printed;
            _printed.Take();
        }

        [TearDown]
        public void TearDown()
        {
            Debug.unityLogger.logHandler = _handler;
            DebugxStaticData.ResetPreferencesMembers();
            foreach (KeyValuePair<int, bool> pair in _enablePrefs) DebugxStaticData.MemberEnableDefaultDicPrefs[pair.Key] = pair.Value;
            foreach (KeyValuePair<int, DebugxLogLevel> pair in _levelPrefs) DebugxStaticData.MemberMinLevelDefaultDicPrefs[pair.Key] = pair.Value;
            if (_enablePrefs.Count > 0) DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
            if (_levelPrefs.Count > 0) DebugxStaticData.SaveMemberMinLevelDefaultDicPrefs();

            UseMembers(_members);
            Debugx.enableLog = _enableLog;
            Debugx.enableLogMember = _enableLogMember;
            Debugx.allowUnregisteredMember = _allowUnregistered;
            Debugx.logThisKeyMemberOnly = _onlyKey;
        }

        private static void UseMembers(params DebugxMemberInfo[] members)
        {
            DebugxProjectSettings.Instance.members = members;
            Debugx.OnAwake();
            Debugx.enableLog = Debugx.enableLogMember = Debugx.allowUnregisteredMember = true;
            Debugx.logThisKeyMemberOnly = 0;
        }

        private static readonly Dictionary<string, Action> Overloads = new Dictionary<string, Action>
        {
            ["key"] = () => { Debugx.Log(Key, Msg); Debugx.LogWarning(Key, Msg); Debugx.LogError(Key, Msg); },
            ["key, context"] = () => { Debugx.Log(Key, Msg, (Object)null); Debugx.LogWarning(Key, Msg, (Object)null); Debugx.LogError(Key, Msg, (Object)null); },
            ["signature"] = () => { Debugx.Log(Signature, Msg); Debugx.LogWarning(Signature, Msg); Debugx.LogError(Signature, Msg); },
            ["signature, context"] = () => { Debugx.Log(Signature, Msg, (Object)null); Debugx.LogWarning(Signature, Msg, (Object)null); Debugx.LogError(Signature, Msg, (Object)null); },
            ["Burst"] = () => { DebugxBurst.Log(Key, Msg); DebugxBurst.LogWarning(Key, Msg); DebugxBurst.LogError(Key, Msg); },
        };

        private static IEnumerable<string> OverloadNames => Overloads.Keys;

        [Test]
        public void EveryOverload_PrintsTheLevelAndAbove([ValueSource(nameof(OverloadNames))] string overload)
        {
            var all = new[] { LogType.Log, LogType.Warning, LogType.Error };
            foreach (DebugxLogLevel level in Enum.GetValues(typeof(DebugxLogLevel)))
            {
                Debugx.SetMemberMinLevel(Key, level);
                Assert.AreEqual(level, Debugx.MemberMinLevel(Key));
                Overloads[overload]();
                CollectionAssert.AreEqual(all.Skip((int)level), _printed.Take(), level.ToString());
            }
            Assert.AreEqual(DebugxLogLevel.Log, Debugx.MemberMinLevel(OtherKey), "the other member keeps its own level");
        }

        [Test]
        public void DefaultLevel_AppliesFromTheStart()
        {
            UseMembers(new DebugxMemberInfo(Key, Signature) { minLevelDefault = DebugxLogLevel.Warning });
            Overloads["key"]();
            CollectionAssert.AreEqual(new[] { LogType.Warning, LogType.Error }, _printed.Take());

            // After the run the switches are cleared, and the configured level counts. 运行结束后开关已清空，按配置的级别算。
            Debugx.SetMemberMinLevel(Key, DebugxLogLevel.Error);
            Debugx.OnDestroy();
            Assert.AreEqual(DebugxLogLevel.Warning, Debugx.MemberMinLevel(Key));
        }

        [Test]
        public void SwitchedOff_PrintsNothing_AndKeepsTheLevel()
        {
            Debugx.SetMemberMinLevel(Key, DebugxLogLevel.Warning);
            Debugx.SetMemberEnable(Key, false);
            Overloads["key"]();
            CollectionAssert.IsEmpty(_printed.Take());

            Debugx.SetMemberEnable(Key, true);
            Overloads["key"]();
            CollectionAssert.AreEqual(new[] { LogType.Warning, LogType.Error }, _printed.Take());
        }

        [Test]
        public void LogAdmAndUnregisteredMembers_AreNotAffected()
        {
            Debugx.SetMemberMinLevel(Key, DebugxLogLevel.Error);
            Debugx.SetMemberMinLevel(OtherKey, DebugxLogLevel.Error);
            Debugx.SetMemberMinLevel(UnregisteredKey, DebugxLogLevel.Error); // only warns. 只会告警。
            Assert.AreEqual(DebugxLogLevel.Log, Debugx.MemberMinLevel(UnregisteredKey));

            Debugx.LogAdm(Msg);
            Debugx.Log(UnregisteredKey, Msg);
            Debugx.Log("no-such-member", Msg);
            Assert.AreEqual(3, _printed.Take().Length);
        }

        [Test]
        public void ValueOutsideTheEnum_CountsAsTheNearest()
        {
            Debugx.SetMemberMinLevel(Key, (DebugxLogLevel)9);
            Assert.AreEqual(DebugxLogLevel.Error, Debugx.MemberMinLevel(Key));
            Overloads["key"]();
            CollectionAssert.AreEqual(new[] { LogType.Error }, _printed.Take());

            // From a hand-edited asset. 来自手改的资源。
            UseMembers(new DebugxMemberInfo(Key, Signature) { minLevelDefault = (DebugxLogLevel)(-3) });
            Assert.AreEqual(DebugxLogLevel.Log, Debugx.MemberMinLevel(Key));
        }

        // The project's own asset as an older version saved it: without the field. 旧版本存下的项目资源：没有这个字段。
        [Test]
        public void AssetWithoutTheField_PrintsEverything()
        {
            string yaml = File.ReadAllText(AssetDatabase.GetAssetPath(DebugxProjectSettingsAsset.Instance));
            string path = Path.Combine("Temp", "MemberMinLevelTests.asset");
            File.WriteAllText(path, Regex.Replace(yaml, @"^\s*minLevelDefault:.*\r?\n", "", RegexOptions.Multiline));
            Object[] loaded = InternalEditorUtility.LoadSerializedFileAndForget(path);
            try
            {
                var asset = (DebugxProjectSettingsAsset)loaded.Single();
                Assert.AreEqual(DebugxProjectSettings.NormalInfoKey, asset.defaultMemberAssets[0].key);
                DebugxStaticData.MemberMinLevelDefaultDicPrefs.Clear();
                foreach (DebugxMemberInfoAsset member in asset.defaultMemberAssets.Concat(asset.customMemberAssets))
                    Assert.AreEqual(DebugxLogLevel.Log, member.CreateDebugxMemberInfo().minLevelDefault);
            }
            finally
            {
                foreach (Object o in loaded) Object.DestroyImmediate(o);
                File.Delete(path);
            }
        }

        [Test]
        public void NewAndResetMembers_PrintEverything()
        {
            var member = new DebugxMemberInfoAsset(Key);
            Assert.AreEqual(DebugxLogLevel.Log, member.minLevelDefault);
            member.minLevelDefault = DebugxLogLevel.Error;
            Assert.AreEqual(DebugxLogLevel.Error, member.CreateDebugxMemberInfo().minLevelDefault);
            member.ResetToDefaultPart();
            Assert.AreEqual(DebugxLogLevel.Log, member.minLevelDefault);
        }

        [Test]
        public void PersonalLevel_ReplacesTheProjects_SurvivesAReload_AndIsReset()
        {
            var member = new DebugxMemberInfoAsset(Key) { minLevelDefault = DebugxLogLevel.Warning };
            DebugxStaticData.MemberMinLevelDefaultDicPrefs[Key] = DebugxLogLevel.Error;
            DebugxStaticData.MemberMinLevelDefaultDicPrefs[OtherKey] = DebugxLogLevel.Log;
            DebugxStaticData.MemberEnableDefaultDicPrefs[Key] = false;
            DebugxStaticData.SaveMemberMinLevelDefaultDicPrefs();
            DebugxStaticData.SaveMemberEnableDefaultDicPrefs();
            Assert.AreEqual(DebugxLogLevel.Error, member.CreateDebugxMemberInfo().minLevelDefault);

            // What a domain reload does. 相当于一次域重载。
            foreach (string cache in new[] { "_memberMinLevelDefaultDicPrefs", "_memberEnableDefaultDicPrefs" })
            {
                FieldInfo field = typeof(DebugxStaticData).GetField(cache, BindingFlags.NonPublic | BindingFlags.Static);
                Assert.IsNotNull(field, $"DebugxStaticData.{cache} not found; update this test after renaming it.");
                field.SetValue(null, null);
            }
            Assert.AreEqual(DebugxLogLevel.Error, member.CreateDebugxMemberInfo().minLevelDefault);
            Assert.AreEqual(DebugxLogLevel.Log, DebugxStaticData.MemberMinLevelDefaultDicPrefs[OtherKey]);
            Assert.IsFalse(member.CreateDebugxMemberInfo().enableDefault);

            DebugxStaticData.ResetPreferencesMembers();
            Assert.AreEqual(DebugxLogLevel.Warning, member.CreateDebugxMemberInfo().minLevelDefault, "back to the project's level");
            Assert.IsTrue(member.CreateDebugxMemberInfo().enableDefault);
        }

        [Test]
        public void LoggingOnThreads_WhileLevelsChange_DoesNotThrow()
        {
            Exception failure = null;
            bool stop = false;
            Thread[] threads = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
            {
                try
                {
                    while (!Volatile.Read(ref stop))
                    {
                        Debugx.Log(Key, Msg);
                        Debugx.LogError(Signature, Msg);
                        Debugx.MemberMinLevel(OtherKey);
                    }
                }
                catch (Exception e) { failure = e; }
            })).ToArray();
            foreach (Thread thread in threads) thread.Start();
            for (int i = 0; i < 2000; i++)
            {
                Debugx.OnAwake(); // clears and refills the tables. 清空并重建两张表。
                Debugx.SetMemberMinLevel(Key, (DebugxLogLevel)(i % 3));
            }
            Volatile.Write(ref stop, true);
            foreach (Thread thread in threads) thread.Join();

            Assert.IsNull(failure);
            CollectionAssert.Contains(_printed.Take(), LogType.Error);
        }
    }
}
#endif
