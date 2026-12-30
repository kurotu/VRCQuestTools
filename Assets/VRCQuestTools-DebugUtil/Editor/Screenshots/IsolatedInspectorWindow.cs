using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Debug.Screenshots
{
    /// <summary>
    /// Minimal EditorWindow that hosts a single component's default Editor in isolation,
    /// for capturing "just the component" documentation screenshots without Transform,
    /// other components, or the surrounding Inspector chrome.
    /// </summary>
    internal sealed class IsolatedInspectorWindow : EditorWindow
    {
        private Editor hostedEditor;
        private Vector2 scrollPosition;

        /// <summary>
        /// Gets or sets the height to lay out the inspector with. The window can be shorter than this
        /// because the OS limits its size to the display.
        /// </summary>
        internal float ContentHeight { get; set; }

        /// <summary>
        /// Gets or sets the top position of the part to show when the window is shorter than <see cref="ContentHeight"/>.
        /// </summary>
        internal float ContentOffset { get; set; }

        /// <summary>
        /// Creates and shows a fresh floating instance hosting <paramref name="target"/>'s default editor.
        /// </summary>
        /// <param name="target">Component to draw the inspector for.</param>
        /// <returns>The newly created window.</returns>
        internal static IsolatedInspectorWindow Create(Object target)
        {
            var window = CreateInstance<IsolatedInspectorWindow>();
            window.hostedEditor = Editor.CreateEditor(target);
            window.titleContent = new GUIContent(target.GetType().Name);
            window.ShowUtility();
            return window;
        }

        private void OnGUI()
        {
            if (hostedEditor == null || hostedEditor.target == null)
            {
                return;
            }

            var showsPart = ContentHeight > position.height;
            if (showsPart)
            {
                GUILayout.BeginArea(new Rect(0, -ContentOffset, position.width, ContentHeight));
            }

            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            hostedEditor.OnInspectorGUI();
            EditorGUILayout.EndScrollView();

            if (showsPart)
            {
                GUILayout.EndArea();
            }
        }

        private void OnDestroy()
        {
            if (hostedEditor != null)
            {
                DestroyImmediate(hostedEditor);
                hostedEditor = null;
            }
        }
    }
}
