using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DebugxLog.Tests
{
    // In the editor the per-user settings (the runtime Console's toolbar state among them) live in this project's
    // EditorPrefs, so a game calling PlayerPrefs.DeleteAll() can't wipe them; a value an older version kept in PlayerPrefs
    // is copied into EditorPrefs when first read. Unique keys, removed afterwards.
    // 编辑器中按用户存储的设置（含运行时 Console 的工具栏状态）存在本项目的 EditorPrefs 里，游戏调用 PlayerPrefs.DeleteAll()
    // 清不掉它们；旧版本存在 PlayerPrefs 里的值在第一次读取时复制进 EditorPrefs。使用唯一的键，结束后删除。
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

        // The older value is read and moved into EditorPrefs, so the game deleting its PlayerPrefs afterwards loses nothing.
        // 旧值被读取并迁进 EditorPrefs，之后游戏删掉自己的 PlayerPrefs 也不会丢。
        [Test]
        public void PrefsGetInt_MigratesAnOlderPlayerPrefsValue()
        {
            string key = Key();
            try
            {
                PlayerPrefs.SetInt(key, 5);
                Assert.AreEqual(5, DebugxStaticData.PrefsGetInt(key, 0));
                Assert.AreEqual(5, EditorPrefs.GetInt(EditorKey(key), 0));
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                EditorPrefs.DeleteKey(EditorKey(key));
            }
        }

        [Test]
        public void PrefsGetString_MigratesAnOlderPlayerPrefsValue()
        {
            MethodInfo get = typeof(DebugxStaticData).GetMethod("PrefsGetString", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(get, "DebugxStaticData.PrefsGetString not found; update this test after renaming it.");
            string key = Key();
            try
            {
                Assert.AreEqual(string.Empty, get.Invoke(null, new object[] { key }));
                Assert.IsFalse(EditorPrefs.HasKey(EditorKey(key)), "a missing key must not be written");

                PlayerPrefs.SetString(key, "a|b");
                Assert.AreEqual("a|b", get.Invoke(null, new object[] { key }));
                PlayerPrefs.DeleteKey(key);
                Assert.AreEqual("a|b", get.Invoke(null, new object[] { key }));
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                EditorPrefs.DeleteKey(EditorKey(key));
            }
        }

        // Resetting a setting removes the older copy as well, so it isn't migrated back on the next read.
        // 重置设置时连旧副本一起删掉，下次读取不会再被迁回来。
        [Test]
        public void PlayerPrefsDeleteKey_AlsoRemovesTheOlderCopy()
        {
            string key = Key();
            try
            {
                PlayerPrefs.SetInt(key, 1);
                Assert.IsTrue(DebugxStaticData.PlayerPrefsGetBool(key, false));
                DebugxStaticData.PlayerPrefsDeleteKey(key);
                Assert.IsFalse(DebugxStaticData.PlayerPrefsGetBool(key, false));
            }
            finally
            {
                PlayerPrefs.DeleteKey(key);
                EditorPrefs.DeleteKey(EditorKey(key));
            }
        }
    }
}
