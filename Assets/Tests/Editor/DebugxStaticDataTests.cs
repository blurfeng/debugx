using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Tests
{
    // In the editor the per-user settings (the runtime Console's toolbar state among them) live in this project's
    // EditorPrefs, so a game calling PlayerPrefs.DeleteAll() can't wipe them; a value an older version kept in PlayerPrefs
    // is still read. Unique keys, removed afterwards.
    // 编辑器中按用户存储的设置（含运行时 Console 的工具栏状态）存在本项目的 EditorPrefs 里，游戏调用 PlayerPrefs.DeleteAll()
    // 清不掉它们；旧版本存在 PlayerPrefs 里的值仍会读取。使用唯一的键，结束后删除。
    public class DebugxStaticDataTests
    {
        private static string EditorKey(string key)
        {
            MethodInfo m = typeof(DebugxStaticData).GetMethod("EditorKey", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(m, "DebugxStaticData.EditorKey not found; update this test after renaming it.");
            return (string)m.Invoke(null, new object[] { key });
        }

        private static string Key() => "DebugxStaticDataTests." + Guid.NewGuid().ToString("N");

        [Test]
        public void PrefsSetInt_GoesToProjectEditorPrefs_NotPlayerPrefs()
        {
            string key = Key();
            try
            {
                DebugxStaticData.PrefsSetInt(key, 7);
                Assert.AreEqual(7, EditorPrefs.GetInt(EditorKey(key), 0));
                Assert.IsFalse(PlayerPrefs.HasKey(key));
                Assert.AreEqual(7, DebugxStaticData.PrefsGetInt(key, 0));
            }
            finally
            {
                EditorPrefs.DeleteKey(EditorKey(key));
            }
        }

        [Test]
        public void PrefsGetInt_ReadsAnOlderPlayerPrefsValue()
        {
            string key = Key();
            try
            {
                PlayerPrefs.SetInt(key, 5);
                Assert.AreEqual(5, DebugxStaticData.PrefsGetInt(key, 0));
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
            }
        }
    }
}
