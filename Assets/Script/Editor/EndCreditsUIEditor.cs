using MenakSopal.UI;
using UnityEditor;
using UnityEngine;

namespace MenakSopal.Editor
{
    [CustomEditor(typeof(EndCreditsUI))]
    public class EndCreditsUIEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EndCreditsUI credits = (EndCreditsUI)target;

            // Draw default Inspector properties
            DrawDefaultInspector();

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("Quick Actions & Utilities", EditorStyles.boldLabel);

            // Preview button
            if (!Application.isPlaying)
            {
                if (GUILayout.Button("Preview / Rebuild UI in Editor", GUILayout.Height(30)))
                {
                    Undo.RecordObject(credits, "Preview End Credits");
                    credits.PreviewBuildInEditor();
                    EditorUtility.SetDirty(credits);
                }
            }

            // Import button
            if (GUILayout.Button("Import Raw Text to Lines", GUILayout.Height(30)))
            {
                Undo.RecordObject(credits, "Import Raw Text to Credit Lines");
                credits.ImportRawTextToCreditLines();
                EditorUtility.SetDirty(credits);
            }

            // Play mode testing button
            if (Application.isPlaying)
            {
                EditorGUILayout.Space(6);
                GUI.backgroundColor = new Color(0.3f, 0.8f, 0.4f);
                if (GUILayout.Button("Skip to End (Trigger Finish & Kembali)", GUILayout.Height(28)))
                {
                    credits.SkipToEnd();
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                EditorGUILayout.HelpBox("Enter Play Mode to test the rolling animation, fast-forwarding (Space/Hold Click), and the Kembali button appearance.", MessageType.Info);
            }
        }
    }
}
