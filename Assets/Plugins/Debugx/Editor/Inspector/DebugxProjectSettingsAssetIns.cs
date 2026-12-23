using UnityEditor;

namespace DebugxLog.Editor
{
    [CanEditMultipleObjects, CustomEditor(typeof(DebugxProjectSettingsAsset))]
    public class DebugxProjectSettingsAssetIns : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            // Do not modify the .asset file directly, as this may cause unnecessary issues.
            // 禁止直接修改.asset，这会导致不必要的问题。
            EditorGUILayout.HelpBox(EditorText.InspectorNote, MessageType.Info);
            EditorGUI.BeginDisabledGroup(true);
            base.OnInspectorGUI();
            EditorGUI.EndDisabledGroup();
        }
    }
}