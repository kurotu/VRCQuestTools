// <copyright file="ReplacementMaterialNullError.cs" company="kurotu">
// Copyright (c) kurotu.
// Licensed under the MIT license. See LICENSE.txt file in the project root for full license information.
// </copyright>

using System.Collections.Generic;
using nadena.dev.ndmf;
using nadena.dev.ndmf.localization;
using UnityEngine;

namespace KRT.VRCQuestTools.Ndmf
{
    /// <summary>
    /// Error for null replacement material in additional material convert settings.
    /// </summary>
    internal class ReplacementMaterialNullError : SimpleError
    {
        private readonly string[] detailsSubst;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReplacementMaterialNullError"/> class.
        /// </summary>
        /// <param name="component">Component which has the error.</param>
        /// <param name="targetMaterial">Target material whose replacement is not set.</param>
        internal ReplacementMaterialNullError(Component component, Material targetMaterial)
        {
            _references = new List<ObjectReference>
            {
                NdmfObjectRegistry.GetReference(component),
                NdmfObjectRegistry.GetReference(targetMaterial),
            };
            detailsSubst = new string[] { component.GetType().Name, targetMaterial.name };
        }

        /// <inheritdoc/>
        public override ErrorSeverity Severity => ErrorSeverity.Error;

        /// <inheritdoc/>
        public override Localizer Localizer => NdmfLocalizer.Instance;

        /// <inheritdoc/>
        public override string TitleKey => NdmfLocalizer.ReplacementMaterialNullErrorTitle;

        /// <inheritdoc/>
        public override string[] DetailsSubst => detailsSubst;
    }
}
