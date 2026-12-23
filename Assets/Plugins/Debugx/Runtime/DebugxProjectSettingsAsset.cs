using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebugxLog
{
    /// <summary>
    /// Debugx调试配置
    /// 推荐使用编辑器工具编辑，也可以直接编辑.asset文件
    /// </summary>
    public class DebugxProjectSettingsAsset : ScriptableObject, IDebugxProjectSettingsAsset
    {
        private static DebugxProjectSettingsAsset _instance;
        public static DebugxProjectSettingsAsset Instance
        {
            get
            {
                if (_instance == null)
                {
                    try
                    {
                        _instance = Resources.Load<DebugxProjectSettingsAsset>(DebugxProjectSettings.FileName);
                    }
                    catch
                    {
                        // ignored
                    }

                    //通过CheckDebugxProjectSettingsAsset方法来确认并自动创建配置资源
                    //在启动项目和打开ProjectSettings或Preferences时会确认
                }

                return _instance;
            }
            set => _instance = value;
        }

        #region Action

        //用于为创建的成员分配一个颜色
        public static Func<Color> GetRandomColorForMember;

        public static Func<Color> GetNormalMemberColor;

        public static Func<Color> GetMasterMemberColor;

        #endregion

        /// <summary>
        /// Raised after <see cref="ApplyTo"/> has copied this asset's settings into the runtime settings.
        /// <see cref="ApplyTo"/> 把本资源的设置拷入运行时设置之后触发。
        /// </summary>
        public static event Action OnApplyTo;

        [Tooltip(DebugxStaticData.ToolTipEnableLogDefault)]
        public bool enableLogDefault = true;

        [Tooltip(DebugxStaticData.ToolTipEnableLogMemberDefault)]
        public bool enableLogMemberDefault = true;

        [Tooltip(DebugxStaticData.ToolTipAllowUnregisteredMember)]
        public bool allowUnregisteredMember = true;

        [Tooltip(DebugxStaticData.ToolTipLogThisKeyMemberOnlyDefault)]
        public int logThisKeyMemberOnlyDefault;

        [Tooltip(DebugxStaticData.ToolTipDefaultDebugxMemberAssets)]
        public DebugxMemberInfoAsset[] defaultMemberAssets;
        public int DefaultMemberAssetsLength => defaultMemberAssets == null ? 0 : defaultMemberAssets.Length;

        [Tooltip(DebugxStaticData.ToolTipCustomDebugxMemberAssets)]
        public DebugxMemberInfoAsset[] customMemberAssets;
        public int CustomMemberAssetsLength => customMemberAssets == null ? 0 : customMemberAssets.Length;

        // Highest member key ever issued. New members get the next one, so a deleted member's key is never handed out again.
        // 已发放过的最大成员 key。新成员取下一个，因此已删除成员的 key 不会再被发放。
        [HideInInspector] public int lastIssuedMemberKey;

        /// <summary>
        /// Rules that put logs not printed by Debugx under a member in the Debugx Console; the first match wins.
        /// 把非 Debugx 日志在 Debugx Console 里归入成员的规则；取第一条匹配的。
        /// </summary>
        [Tooltip("把非 Debugx 日志在 Debugx Console 里归入成员的规则，从上往下第一条匹配的生效")]
        public DebugxMemberRuleAsset[] memberRules;

        public void ResetMembers(bool resetDefault = true, bool resetCustom = true)
        {
            if (resetDefault)
            {
                defaultMemberAssets = new DebugxMemberInfoAsset[2];

                //普通Log成员信息
                DebugxMemberInfoAsset normalMember = new DebugxMemberInfoAsset()
                {
                    signature = DebugxProjectSettings.NormalInfoSignature,
                    logSignature = true,
                    key = DebugxProjectSettings.NormalInfoKey,
                    color = GetNormalMemberColor != null ? GetNormalMemberColor.Invoke() : Color.white,
                    enableDefault = true,
                };
                defaultMemberAssets[0] = normalMember;

                //高级Log成员信息
                DebugxMemberInfoAsset masterMember = new DebugxMemberInfoAsset()
                {
                    signature = DebugxProjectSettings.MasterInfoSignature,
                    logSignature = true,
                    key = DebugxProjectSettings.MasterInfoKey,
                    color = GetMasterMemberColor != null ? GetMasterMemberColor.Invoke() : new Color(1f, 0.627f, 0.627f, 1f),
                    enableDefault = true,
                };
                defaultMemberAssets[1] = masterMember;
            }

            if (resetCustom)
            {
                customMemberAssets = new[]
                {
                    new DebugxMemberInfoAsset()
                    {
                        signature = "Blur",
                        logSignature = true,
                        key = 1,
                        color = new Color(0.7843f, 0.941f, 1f, 1f),
                        enableDefault = true, 
                    }
                };
            }
        }

        #region Log Output

        [Tooltip("普通Log配置")]
        public bool logOutput = DebugxStaticData.LogOutputSet;

        [Tooltip("输出Log类型的堆栈跟踪")]
        public bool enableLogStackTrace = DebugxStaticData.EnableLogStackTraceSet;

        [Tooltip("输出Warning类型的堆栈跟踪")]
        public bool enableWarningStackTrace = DebugxStaticData.EnableWarningStackTraceSet;

        [Tooltip("输出Error类型的堆栈跟踪")]
        public bool enableErrorStackTrace = DebugxStaticData.EnableErrorStackTraceSet;

        [Tooltip("记录所有非Debugx打印的Log。关闭时也会记录非Debugx的Error、Exception和Assert")]
        public bool recordAllNonDebugxLogs = DebugxStaticData.RecordAllNonDebugxLogsSet;

        #endregion

        //保存配置数据资源到dll中的DebugxProjectSettings，这是实际使用的配置数据
        public void ApplyTo(DebugxProjectSettings settings)
        {
            if (settings == null) return;

            // Re-applying during Play (an edit on the settings / preferences page) must keep the runtime switches set from
            // the Console panel or with SetMemberEnable / SetMemberMinLevel; they are captured here and restored after OnAwake
            // below. A first load has no members yet, so it starts from the defaults as before.
            // Play 期间重新应用设置（在设置页/偏好页修改）时，必须保留通过 Console 面板或 SetMemberEnable / SetMemberMinLevel 设置的
            // 运行时开关与级别；在此记下，并在下方 OnAwake 之后恢复。首次加载时尚无成员，照旧从默认值开始。
            bool keepRuntimeSwitches = Application.isPlaying && settings.members != null;
            bool runtimeEnableLog = Debugx.enableLog;
            bool runtimeEnableLogMember = Debugx.enableLogMember;
            int runtimeOnlyKey = Debugx.logThisKeyMemberOnly;
            var runtimeMembers = new Dictionary<int, (bool Enable, DebugxLogLevel MinLevel)>();
            if (keepRuntimeSwitches)
            {
                foreach (DebugxMemberInfo member in settings.members)
                    if (member != null) runtimeMembers[member.key] = (Debugx.MemberIsEnable(member.key), Debugx.MemberMinLevel(member.key));
            }

            if (Application.isEditor)
            {
                settings.enableLogDefault = DebugxStaticData.EnableLogDefaultPrefs;
                settings.enableLogMemberDefault = DebugxStaticData.EnableLogMemberDefaultPrefs;
                settings.allowUnregisteredMember = DebugxStaticData.AllowUnregisteredMember;
                settings.logThisKeyMemberOnlyDefault = DebugxStaticData.LogThisKeyMemberOnlyDefaultPrefs;
            }
            else
            {
                settings.enableLogDefault = enableLogDefault;
                settings.enableLogMemberDefault = enableLogMemberDefault;
                settings.allowUnregisteredMember = allowUnregisteredMember;
                settings.logThisKeyMemberOnlyDefault = logThisKeyMemberOnlyDefault;
            }

            settings.members = new DebugxMemberInfo[DefaultMemberAssetsLength + (customMemberAssets != null ? customMemberAssets.Length : 0)];

            //添加默认成员信息
            if (defaultMemberAssets != null && defaultMemberAssets.Length > 0)
            {
                for (int i = 0; i < defaultMemberAssets.Length; i++)
                {
                    settings.members[i] = defaultMemberAssets[i].CreateDebugxMemberInfo();
                }
            }

            //添加自定义成员信息
            if (customMemberAssets != null && customMemberAssets.Length > 0)
            {
                for (int i = 0; i < customMemberAssets.Length; i++)
                {
                    settings.members[i + DefaultMemberAssetsLength] = customMemberAssets[i].CreateDebugxMemberInfo();
                }
            }

            if (Application.isEditor)
            {
                //Log输出设置
                settings.logOutput = DebugxStaticData.LogOutputPrefs;
                settings.enableLogStackTrace = DebugxStaticData.EnableLogStackTracePrefs;
                settings.enableWarningStackTrace = DebugxStaticData.EnableWarningStackTracePrefs;
                settings.enableErrorStackTrace = DebugxStaticData.EnableErrorStackTracePrefs;
                settings.recordAllNonDebugxLogs = DebugxStaticData.RecordAllNonDebugxLogsPrefs;
            }
            else
            {
                //Log输出设置
                settings.logOutput = logOutput;
                settings.enableLogStackTrace = enableLogStackTrace;
                settings.enableWarningStackTrace = enableWarningStackTrace;
                settings.enableErrorStackTrace = enableErrorStackTrace;
                settings.recordAllNonDebugxLogs = recordAllNonDebugxLogs;
            }

            // 用 OnAwake 而非 ResetToDefault：后者只清空 _memberEnables 不重建，会导致应用配置后运行时成员开关静默失效、
            // 且 SetMemberEnable 因字典为空而无法再设置。OnAwake 会依据新的 members 重建开关字典。
            // Use OnAwake instead of ResetToDefault: the latter only clears _memberEnables without rebuilding, which makes
            // runtime member switches silently break after applying settings. OnAwake rebuilds the switch dictionary from members.
            Debugx.OnAwake();

            if (keepRuntimeSwitches)
            {
                Debugx.enableLog = runtimeEnableLog;
                Debugx.enableLogMember = runtimeEnableLogMember;
                Debugx.logThisKeyMemberOnly = runtimeOnlyKey;
                // Members added meanwhile keep their defaults; members that were removed are skipped.
                // 期间新增的成员保持其默认值；已移除的成员跳过。
                foreach (KeyValuePair<int, (bool Enable, DebugxLogLevel MinLevel)> pair in runtimeMembers)
                {
                    if (!Debugx.ContainsMemberKey(pair.Key)) continue;
                    Debugx.SetMemberEnable(pair.Key, pair.Value.Enable);
                    Debugx.SetMemberMinLevel(pair.Key, pair.Value.MinLevel);
                }
            }

            OnApplyTo?.Invoke();
        }
    }
}