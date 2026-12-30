// <copyright file="ModularAvatarUtilityTests.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using KRT.VRCQuestTools.Models;
using NUnit.Framework;
using UnityEditor.PackageManager;

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Tests for <see cref="ModularAvatarUtility"/>.
    /// </summary>
    public class ModularAvatarUtilityTests
    {
        /// <summary>
        /// MA Sync Parameter Sequence should be suggested only when Modular Avatar has the component and
        /// the VRCSDK doesn't sync parameters by name (before 3.11.0, including its betas).
        /// </summary>
        [Test]
        public void IsSyncParameterSequenceRecommended_DependsOnPackageVersions()
        {
            var sdk = GetPackageVersion("com.vrchat.avatars");
            var modularAvatar = GetPackageVersion("nadena.dev.modular-avatar");
            Assert.NotNull(sdk);

            var expected = modularAvatar != null
                && modularAvatar >= new SemVer("1.16.0")
                && modularAvatar < new SemVer(ModularAvatarUtility.BreakingVersion)
                && sdk < new SemVer("3.11.0-beta.1");

            Assert.AreEqual(expected, ModularAvatarUtility.IsSyncParameterSequenceRecommended(), $"VRCSDK {sdk}, Modular Avatar {modularAvatar}");
        }

        private static SemVer GetPackageVersion(string packageName)
        {
            var package = PackageInfo.FindForAssetPath($"Packages/{packageName}");
            return package == null ? null : new SemVer(package.version);
        }
    }
}
