using System;
using System.Collections.Generic;
using DebugxLog.Console;
using NUnit.Framework;
using UnityEngine;

namespace DebugxLog.Tests
{
    public class LogRingBufferTests
    {
        private static DebugxLogEntry Entry(long id) => new DebugxLogEntry(
            LogType.Log, "m" + id, "m" + id, "", DebugxLogEntry.UncategorizedKey, null, null, null, false,
            NetTag.None, false, LogEntryCategory.Uncategorized, DateTime.Now, 0, id);

        private static LogRingBuffer Filled(int capacity, int from, int to)
        {
            var buffer = new LogRingBuffer(capacity);
            for (int i = from; i <= to; i++) buffer.Add(Entry(i));
            return buffer;
        }

        // Ids from oldest to newest. 从旧到新的 id。
        private static long[] Ids(LogRingBuffer buffer)
        {
            var ids = new List<long>();
            for (int i = 0; i < buffer.Count; i++) ids.Add(buffer[i].SequenceId);
            return ids.ToArray();
        }

        [Test]
        public void AtCapacity_EvictsOldestInOrder()
        {
            var buffer = Filled(3, 1, 5);

            CollectionAssert.AreEqual(new long[] { 3, 4, 5 }, Ids(buffer));
            Assert.AreEqual(2, buffer.DroppedCount);
        }

        // Grows past the initial 64-slot storage, then shrinking the cap keeps the newest entries.
        // 增长超过初始 64 槽存储；之后缩小上限保留最新的条目。
        [Test]
        public void GrowsLazilyAndShrinkKeepsNewest()
        {
            var buffer = Filled(100, 1, 150);
            Assert.AreEqual(100, buffer.Count);
            Assert.AreEqual(51, buffer[0].SequenceId);
            Assert.AreEqual(150, buffer[99].SequenceId);

            buffer.Capacity = 10;
            CollectionAssert.AreEqual(new long[] { 141, 142, 143, 144, 145, 146, 147, 148, 149, 150 }, Ids(buffer));
            Assert.AreEqual(50 + 90, buffer.DroppedCount);
        }

        // RemoveWhere on a wrapped ring keeps order, and later Adds still wrap correctly.
        // 在已回绕的环上 RemoveWhere 保持顺序，之后的 Add 仍能正确回绕。
        [Test]
        public void RemoveWhere_OnWrappedRing_CompactsAndKeepsWorking()
        {
            var buffer = Filled(4, 1, 6); // [3,4,5,6], start pointer moved. 起始指针已前移。
            int version = buffer.Version;

            int removed = buffer.RemoveWhere(e => e.SequenceId % 2 == 1);

            Assert.AreEqual(2, removed);
            CollectionAssert.AreEqual(new long[] { 4, 6 }, Ids(buffer));
            Assert.AreEqual(2, buffer.DroppedCount, "explicit removal must not count as dropped");
            Assert.Greater(buffer.Version, version);

            for (int i = 7; i <= 9; i++) buffer.Add(Entry(i));
            CollectionAssert.AreEqual(new long[] { 6, 7, 8, 9 }, Ids(buffer));
            Assert.AreEqual(3, buffer.DroppedCount);
        }

        [Test]
        public void RemoveWhere_NoMatch_ReturnsZeroAndKeepsVersion()
        {
            var buffer = Filled(4, 1, 3);
            int version = buffer.Version;

            Assert.AreEqual(0, buffer.RemoveWhere(e => false));
            Assert.AreEqual(version, buffer.Version);
            CollectionAssert.AreEqual(new long[] { 1, 2, 3 }, Ids(buffer));
        }

        [Test]
        public void RemoveWhere_All_ThenAddStartsFresh()
        {
            var buffer = Filled(3, 1, 5);

            Assert.AreEqual(3, buffer.RemoveWhere(e => true));
            Assert.AreEqual(0, buffer.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => { var _ = buffer[0]; });

            buffer.Add(Entry(10));
            CollectionAssert.AreEqual(new long[] { 10 }, Ids(buffer));
        }

        [Test]
        public void AddNull_IsIgnored()
        {
            var buffer = new LogRingBuffer(4);
            buffer.Add(null);
            Assert.AreEqual(0, buffer.Count);
        }
    }
}
