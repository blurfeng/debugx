using DebugxLog;
using UnityEditor;

namespace DebugxLog.Editor
{
    public static class DebugxTools
    {
        [MenuItem("Tools/Debugx/Create DebugxProjectSettings Asset")]
        public static void CreateDebugxProjectSettingsAsset()
        {
            if (DebugxProjectSettingsAsset.Instance == null)
            {
                DebugxProjectSettingsAssetEditor.CreateDebugxProjectSettingsAsset();
            }
            else if (EditorUtility.DisplayDialog(EditorText.CreateAssetTitle, EditorText.CreateAssetOverwrite,
                         EditorText.Yes, EditorText.Cancel))
            {
                DebugxProjectSettingsAssetEditor.CreateDebugxProjectSettingsAsset();
            }
        }
    }
}