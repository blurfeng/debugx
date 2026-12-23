using System;
using UnityEngine;

namespace DebugxLog
{
    /// <summary>
    /// What a <see cref="DebugxMemberRuleAsset"/> compares its text with. The values are saved in the settings asset and
    /// match the Console's LogMemberRuleType: only add new ones at the end.
    /// <see cref="DebugxMemberRuleAsset"/> 拿什么来比较。数值存在设置资源里，并与 Console 的 LogMemberRuleType 一一对应：只能在末尾新增。
    /// </summary>
    public enum DebugxMemberRuleType
    {
        /// <summary>The start of the log's text. 日志文本的开头。</summary>
        TextStart,
        /// <summary>The namespace of the code that logged, child namespaces included. 打印日志的代码的命名空间，含子命名空间。</summary>
        Namespace,
        /// <summary>The assembly of the code that logged. 打印日志的代码所在的程序集。</summary>
        Assembly,
    }

    /// <summary>
    /// A rule that puts logs not printed by Debugx under a member in the Debugx Console. Used for configuring data.
    /// 把非 Debugx 日志在 Debugx Console 里归入某个成员的规则。用于配置的数据。
    /// </summary>
    [Serializable]
    public struct DebugxMemberRuleAsset
    {
        [Tooltip("匹配方式")]
        public DebugxMemberRuleType type;

        [Tooltip("匹配内容，区分大小写")]
        public string match;

        [Tooltip("归入的成员的密钥")]
        public int memberKey;
    }
}
