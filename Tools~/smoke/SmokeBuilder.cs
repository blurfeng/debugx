// Copied into an Editor folder of the throwaway project by compile-and-test.ps1 -Build.
// 由 compile-and-test.ps1 -Build 拷进临时工程的 Editor 目录。
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SmokeBuilder
{
    public static void Build()
    {
        string[] args = Environment.GetCommandLineArgs();
        string Arg(string name) => args[Array.IndexOf(args, name) + 1];

        PlayerSettings.companyName = Arg("-smokeCompany");
        PlayerSettings.productName = Arg("-smokeProduct");
        bool il2cpp = string.Equals(Arg("-smokeBackend"), "IL2CPP", StringComparison.OrdinalIgnoreCase);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, il2cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);

        // SmokeTest checks that the player uses this level of Master (-2). SmokeTest 检查包里用的是 Master（-2）的这个级别。
        var settings = DebugxLog.DebugxProjectSettingsAsset.Instance;
        settings.defaultMemberAssets[Array.FindIndex(settings.defaultMemberAssets, m => m.key == -2)].minLevelDefault = DebugxLog.DebugxLogLevel.Warning;
        // One rule of each type, checked by SmokeTest. 每种类型一条规则，由 SmokeTest 检查。
        settings.memberRules = new[]
        {
            new DebugxLog.DebugxMemberRuleAsset { type = DebugxLog.DebugxMemberRuleType.TextStart, match = "SMOKE-bare", memberKey = -1 },
            new DebugxLog.DebugxMemberRuleAsset { type = DebugxLog.DebugxMemberRuleType.Namespace, match = "SmokeNamespace", memberKey = -1 },
            new DebugxLog.DebugxMemberRuleAsset { type = DebugxLog.DebugxMemberRuleType.Assembly, match = "Assembly-CSharp", memberKey = -2 },
            new DebugxLog.DebugxMemberRuleAsset { type = DebugxLog.DebugxMemberRuleType.Namespace, match = "UnityEngine", memberKey = -1 },
        };
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        new GameObject("Smoke").AddComponent<SmokeTest>();
#if !DEBUG_X
        // A manager placed in a scene must not write a log file either. 场景里放的管理器也不能写日志文件。
        new GameObject("Manager").AddComponent<DebugxLog.DebugxManager>();
#endif
        EditorSceneManager.SaveScene(scene, "Assets/Smoke/Smoke.unity");

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scene.path },
            locationPathName = Arg("-smokeOut"),
            target = EditorUserBuildSettings.activeBuildTarget, // Windows locally, Linux on CI. 本机是 Windows，CI 上是 Linux。
            options = BuildOptions.CleanBuildCache,
        });

        BuildSummary summary = report.summary;
        Debug.Log($"SMOKEBUILD result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
        foreach (BuildStep step in report.steps)
        foreach (BuildStepMessage message in step.messages)
            if (message.type != LogType.Log) Debug.Log($"SMOKEBUILD-MSG {message.type} [{step.name}] {message.content}");

        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 2);
    }
}
