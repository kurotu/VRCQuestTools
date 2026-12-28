// <copyright file="PlatformComponentEnablerEditor.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using KRT.VRCQuestTools.Components;
using KRT.VRCQuestTools.Models;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Inspector
{
    /// <summary>
    /// Editor for PlatformComponentEnabler.
    /// </summary>
    [CustomEditor(typeof(PlatformComponentEnabler))]
    internal class PlatformComponentEnablerEditor : VRCQuestToolsEditorOnlyEditorBase<PlatformComponentEnabler>
    {
        private const float MobileCheckboxWidth = 50f;

        /// <inheritdoc/>
        protected override string Description => VRCQuestToolsSettings.I18nResource.PlatformComponentEnablerEditorDescription;
        
        /// <inheritdoc />
        public override void OnInspectorGUIInternal()
        {
            var i18n = VRCQuestToolsSettings.I18nResource;

            TargetComponent.UpdateComponentSettings();

            var so = new SerializedObject(target);
            so.Update();

            var componentSettings = so.FindProperty("componentSettings");
            var componentSettingsLabelRect = EditorGUILayout.GetControlRect();
            var componentSettingsLabel = new GUIContent(i18n.PlatformComponentEnablerEditorComponentSettingsLabel, i18n.PlatformComponentEnablerEditorComponentSettingsTooltip);
            using (var property = new EditorGUI.PropertyScope(componentSettingsLabelRect, componentSettingsLabel, componentSettings))
            {
                EditorGUI.LabelField(componentSettingsLabelRect, property.content);
            }

            using (new EditorGUI.IndentLevelScope())
            {
                using (var horizontal = new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(i18n.ComponentLabel, GUILayout.MinWidth(30));
                    using (new EditorGUI.IndentLevelScope(-1))
                    {
                        EditorGUILayout.LabelField(new GUIContent("Mobile", i18n.PlatformComponentEnablerEditorCheckboxMobileTooltip), GUILayout.Width(MobileCheckboxWidth));
                    }
                }
                var count = componentSettings.arraySize;
                for (var i = 0; i < count; i++)
                {
                    var element = componentSettings.GetArrayElementAtIndex(i);
                    using (var horizontal = new EditorGUILayout.HorizontalScope())
                    {
                        var component = element.FindPropertyRelative("component");
                        using (new EditorGUI.DisabledGroupScope(true))
                        {
                            EditorGUILayout.PropertyField(component, GUIContent.none);
                        }

                        using (new EditorGUI.IndentLevelScope(-1))
                        {
                            var enableOnAndroid = element.FindPropertyRelative("enableOnAndroid");
                            EditorGUILayout.PropertyField(enableOnAndroid, GUIContent.none, GUILayout.Width(MobileCheckboxWidth));
                        }
                    }
                }
            }

            so.ApplyModifiedProperties();
        }
    }
}
