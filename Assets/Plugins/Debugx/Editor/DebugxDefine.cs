using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;

namespace DebugxLog.Editor
{
    internal enum DefineState
    {
        Defined,
        Missing,
        /// <summary>In the settings, but not compiled in yet: compiling, or stopped by a compile error. 设置里已经有了，但还没编译进来：正在编译，或被编译错误挡住。</summary>
        Pending,
    }

    /// <summary>
    /// Whether DEBUG_X is defined, and adding it for the active platform. The Console and both settings pages draw this
    /// each in their own way.
    /// 是否定义了 DEBUG_X，以及为当前平台添加它。Console 与两个设置页各自画出来。
    /// </summary>
    internal static class DebugxDefine
    {
        internal const string Symbol = "DEBUG_X";
        private const string SettingsFile = "ProjectSettings/ProjectSettings.asset";

        // What this assembly was really compiled with, wherever the symbol is written (Player settings, csc.rsp, a Build
        // Profile). Not readonly: the tests swap it.
        // 本程序集编译时到底有没有这个宏，不管它写在哪里（Player 设置、csc.rsp、Build Profile）。不用 readonly：测试会换掉它。
        private static bool _compiled =
#if DEBUG_X
            true;
#else
            false;
#endif

        internal static DefineState State => _compiled ? DefineState.Defined : StateOf(false, Declared());

        internal static DefineState StateOf(bool compiled, IEnumerable<string> declared) =>
            compiled ? DefineState.Defined : Has(declared) ? DefineState.Pending : DefineState.Missing;

        /// <summary>The symbols with DEBUG_X at the end; the same array when it is already there. 末尾加上 DEBUG_X 的宏列表；已经有时原样返回。</summary>
        internal static string[] WithSymbol(string[] symbols) =>
            Has(symbols) ? symbols : symbols.Append(Symbol).ToArray();

        private static bool Has(IEnumerable<string> symbols) => symbols.Any(s => s.Trim() == Symbol);

        /// <summary>The notice for a state, null when there is nothing to say. 某个状态下的提示，没有要说的时为 null。</summary>
        internal static string Notice(DefineState state)
        {
            switch (state)
            {
                case DefineState.Missing: return EditorText.DefineMissing.Format(Platform);
                case DefineState.Pending: return EditorText.DefinePending;
                default: return null;
            }
        }

        /// <summary>The text of the notice's button, null for no button. 提示上按钮的文字，不要按钮时为 null。</summary>
        internal static string NoticeButton(DefineState state) =>
            state == DefineState.Missing ? EditorText.AddDefine.Format(Platform) : null;

        internal static void AskToAdd()
        {
            if (EditorUtility.DisplayDialog(EditorText.AddDefineTitle, ConfirmText(), EditorText.Add, EditorText.Cancel) && !Add())
                EditorUtility.DisplayDialog(EditorText.AddDefineTitle, EditorText.AddDefineFailed, EditorText.Ok);
        }

        private static string ConfirmText()
        {
            string profile = null, file = SettingsFile;
            bool ownSymbols = false;
#if UNITY_6000_0_OR_NEWER
            var active = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
            if (active)
            {
                profile = active.name;
                ownSymbols = active.scriptingDefines?.Length > 0;
                // A profile can also replace the Player settings as a whole; PlayerSettings then reads and writes that copy.
                // There is no public way to ask in every Unity 6 version.
                // 配置还可以整份替换 Player 设置，这时 PlayerSettings 读写的就是那一份。没有在各个 Unity 6 版本里都能用的公开查法。
                if (new SerializedObject(active).FindProperty("m_PlayerSettingsYaml.m_Settings")?.arraySize > 0)
                    file = AssetDatabase.GetAssetPath(active);
            }
#endif
            string text = EditorText.AddDefineConfirm.Format(Platform, file);
            if (file != SettingsFile) return text + "\n\n" + EditorText.AddDefineProfileSettings.Format(profile);
            if (Target == NamedBuildTarget.Standalone) text += "\n\n" + EditorText.AddDefineStandalone;
            if (ownSymbols) text += "\n\n" + EditorText.AddDefineProfileSymbols.Format(profile);
            return text;
        }

        // Reads the symbols again: they may have changed while the dialog was open. 重新读一遍宏：对话框开着时可能变过。
        private static bool Add()
        {
            PlayerSettings.GetScriptingDefineSymbols(Target, out string[] symbols);
            if (Has(symbols)) return true;
            PlayerSettings.SetScriptingDefineSymbols(Target, WithSymbol(symbols));
            // Unity doesn't recompile by itself when this changed the Player settings of a Build Profile.
            // 改的是 Build Profile 自带的 Player 设置时，Unity 不会自己重新编译。
            CompilationPipeline.RequestScriptCompilation();
            // Unity writes the file when the project is saved (the dialog says so). Not forced here: SaveAssets would also save
            // every other asset the user has changed, and SaveAssetIfDirty doesn't write project settings.
            // 保存项目时 Unity 才写文件（对话框里写明了）。这里不强制保存：SaveAssets 会把用户改过的其他资源也一起存掉，
            // SaveAssetIfDirty 又不写项目设置。
            PlayerSettings.GetScriptingDefineSymbols(Target, out symbols);
            return Has(symbols);
        }

        private static IEnumerable<string> Declared()
        {
            PlayerSettings.GetScriptingDefineSymbols(Target, out string[] symbols);
#if UNITY_6000_0_OR_NEWER
            var active = UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();
            if (active && active.scriptingDefines != null) return symbols.Concat(active.scriptingDefines);
#endif
            return symbols;
        }

        // The Dedicated Server has a list of its own. 专用服务器有自己的一份。
        private static NamedBuildTarget Target
        {
            get
            {
                BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
                return group == BuildTargetGroup.Standalone
                       && EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server
                    ? NamedBuildTarget.Server
                    : NamedBuildTarget.FromBuildTargetGroup(group);
            }
        }

        private static string Platform
        {
            get
            {
                if (Target == NamedBuildTarget.Server) return "Dedicated Server";
                BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
                switch (target)
                {
                    case BuildTarget.StandaloneWindows:
                    case BuildTarget.StandaloneWindows64: return "Windows";
                    case BuildTarget.StandaloneOSX: return "macOS";
                    case BuildTarget.StandaloneLinux64: return "Linux";
                    case BuildTarget.WSAPlayer: return "UWP";
                    default: return target.ToString();
                }
            }
        }
    }
}
