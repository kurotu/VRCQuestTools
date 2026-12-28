// <copyright file="StandardLiteConvertSettingsDrawer.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using KRT.VRCQuestTools.Models;
using UnityEditor;
using UnityEngine;

namespace KRT.VRCQuestTools.Inspector
{
    /// <summary>
    /// PropertyDrawer for StandardLiteConvertSettings.
    /// </summary>
    [CustomPropertyDrawer(typeof(StandardLiteConvertSettings))]
    internal class StandardLiteConvertSettingsDrawer : MaterialConvertSettingsDrawerBase
    {
        private static readonly string[] FeaturePropertyNames =
        {
            nameof(StandardLiteConvertSettings.useNormalMap),
            nameof(StandardLiteConvertSettings.useEmission),
            nameof(StandardLiteConvertSettings.useOcclusion),
            nameof(StandardLiteConvertSettings.useSpecular),
        };

        /// <inheritdoc />
        protected override System.Type MaterialConvertSettingsType => typeof(StandardLiteConvertSettings);

        /// <inheritdoc />
        protected override Rect DrawPropertyFields(Rect fieldRect, SerializedProperty property)
        {
            var i18n = VRCQuestToolsSettings.I18nResource;

            EditorGUI.indentLevel++;

            var generateQuestTextures = property.FindPropertyRelative("generateQuestTextures");
            fieldRect = DrawField(fieldRect, generateQuestTextures, new GUIContent(i18n.GenerateMobileTexturesLabel, i18n.GenerateMobileTexturesTooltip));

            using (new EditorGUI.DisabledScope(!generateQuestTextures.boolValue))
            {
                fieldRect = DrawGroupHeader(fieldRect, new GUIContent(i18n.IMaterialConvertSettingsMainTextureSettingsLabel));
                using (new EditorGUI.IndentLevelScope())
                {
                    fieldRect = DrawField(fieldRect, property.FindPropertyRelative("maxTextureSize"), new GUIContent(i18n.IMaterialConvertSettingsTexturesSizeLimitLabel));
                    fieldRect = DrawField(fieldRect, property.FindPropertyRelative("mobileTextureFormat"), new GUIContent(i18n.IMaterialConvertSettingsMobileTextureFormatLabel));
                }

                fieldRect = DrawGroupHeader(fieldRect, new GUIContent(i18n.IMaterialConvertSettingsMaskTextureSettingsLabel));
                using (new EditorGUI.IndentLevelScope())
                {
                    fieldRect = DrawField(fieldRect, property.FindPropertyRelative("maskMaxTextureSize"), new GUIContent(i18n.IMaterialConvertSettingsTexturesSizeLimitLabel));
                    fieldRect = DrawField(fieldRect, property.FindPropertyRelative("maskMobileTextureFormat"), new GUIContent(i18n.IMaterialConvertSettingsMobileTextureFormatLabel));
                }
            }

            EditorGUI.LabelField(fieldRect, new GUIContent(i18n.ToonStandardConvertSettingsFeaturesLabel));
            fieldRect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (var propName in FeaturePropertyNames)
                {
                    fieldRect = DrawField(fieldRect, property.FindPropertyRelative(propName), new GUIContent(i18n.GetText(GetFeatureLabelKey(propName))));
                }
            }

            EditorGUI.indentLevel--;

            return fieldRect;
        }

        /// <inheritdoc />
        protected override float GetPropertyFieldsHeight(SerializedProperty property)
        {
            var lineHeight = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            var height = 0.0f;
            height += lineHeight; // generateQuestTextures
            height += GetGroupHeaderHeight();
            height += lineHeight * 2; // maxTextureSize, mobileTextureFormat
            height += GetGroupHeaderHeight();
            height += lineHeight * 2; // maskMaxTextureSize, maskMobileTextureFormat

            height += lineHeight; // Features label
            height += lineHeight * FeaturePropertyNames.Length;
            height += EditorGUIUtility.standardVerticalSpacing;
            return height;
        }

        private static string GetFeatureLabelKey(string fieldName)
        {
            // Share the labels with Toon Standard: "useNormalMap" -> "ToonStandardConvertSettingsFeaturesNormalMapLabel"
            var featureName = fieldName.Substring("use".Length);
            return "ToonStandardConvertSettingsFeatures" + featureName + "Label";
        }

        private static Rect DrawField(Rect fieldRect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.PropertyField(fieldRect, property, label);
            fieldRect.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            return fieldRect;
        }
    }
}
