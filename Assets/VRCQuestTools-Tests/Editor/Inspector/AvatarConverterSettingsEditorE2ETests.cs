// <copyright file="AvatarConverterSettingsEditorE2ETests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections;
using EditorDriver;
using KRT.VRCQuestTools.Components;
using NUnit.Framework;
using UnityEngine.TestTools;
using VRC.SDK3.Avatars.Components;

namespace KRT.VRCQuestTools.Inspector
{
    /// <summary>
    /// E2E tests for drawing <see cref="AvatarConverterSettingsEditor"/>.
    /// </summary>
    public class AvatarConverterSettingsEditorE2ETests : KRT.VRCQuestTools.TestUtilities.IsolatedEditorSceneTest
    {
        private Driver driver;

        /// <summary>
        /// Creates a fresh Driver for each test.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            driver = new Driver();
        }

        /// <summary>
        /// Disposes the Driver, which closes the inspector and destroys its GameObject.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            driver?.Dispose();
        }

        /// <summary>
        /// The inspector must be drawn without exceptions whether or not the GameObject is an avatar.
        /// An exception in OnInspectorGUI is logged, which fails the test.
        /// </summary>
        /// <param name="isAvatar">Whether the GameObject has an avatar descriptor.</param>
        /// <returns>Enumerator for the test runner.</returns>
        [UnityTest]
        public IEnumerator OnInspectorGUI_DrawsWithoutException([Values(false, true)] bool isAvatar)
        {
            var handle = driver.OpenInspector<AvatarConverterSettings, AvatarConverterSettingsEditor>();
            if (isAvatar)
            {
                // The layers are null until the descriptor is serialized, which doesn't happen to users.
                var descriptor = handle.GameObject.AddComponent<VRCAvatarDescriptor>();
                descriptor.baseAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
                descriptor.specialAnimationLayers = new VRCAvatarDescriptor.CustomAnimLayer[0];
            }

            yield return null;
            handle.Repaint();
            yield return null;

            // Don't use Page.Scan here because it clicks the buttons of the inspector.
            LogAssert.NoUnexpectedReceived();
        }
    }
}
