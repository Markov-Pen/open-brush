// Copyright 2026 Georgy Libov
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.


using UnityEngine;


namespace TiltBrush
{
    /// <summary>
    /// Manages the 2D Markov Pen popup and drawing panel.
    /// </summary>
    public class MarkovPen2DPopUpWindow : MarkovPenPopUpWindow
    {


        private const float k_MinDirectionSqrMagnitude = 0.001f;

        [Header("2D Tool and Panel")]
        [SerializeField] private BasePanel.PanelType m_2DPanelType;

        [Header("2D Panel Spawn")]
        [SerializeField] private float m_PanelRightOffsetFromLeftController = 0.35f;
        [SerializeField] private float m_PanelForwardOffsetFromLeftController = 0.15f;
        [SerializeField] private float m_PanelUpOffsetFromLeftController = 0.05f;
        [SerializeField] private bool m_UseHeadRotationForPanel = true;
        [SerializeField] private Vector3 m_PanelRotationOffsetEulers = Vector3.zero;

        /// <summary>
        /// Initializes the popup and activates the 2D Markov Pen mode.
        /// </summary>
        /// <param name="rParent">
        /// The parent GameObject of the popup.
        /// </param>
        /// <param name="sText">
        /// The text passed to the popup.
        /// </param>
        public override void Init(GameObject rParent, string sText)
        {
            base.Init(rParent, sText);

            if (!PanelManager.m_Instance.IsPanelOpen(m_2DPanelType))
            {
                SketchControlsScript.m_Instance.OpenPanelOfType(
                    m_2DPanelType,
                    GetLongPressPanelSpawnTransform());
            }
        }







        /// <summary>
        /// Builds a spawn transform to the right of the
        /// left-controller button.
        /// </summary>
        /// <remarks>
        /// The panel rotation follows the user's head direction,
        /// including looking up and down.
        /// </remarks>
        /// <returns>
        /// The transform used to spawn the 2D panel.
        /// </returns>
        private TrTransform GetLongPressPanelSpawnTransform()
        {
            Transform headTransform = ViewpointScript.Head;

            if (headTransform == null)
            {
                return TrTransform.FromTransform(transform);
            }

            Vector3 userRight = GetNormalizedDirection(
                headTransform.right, transform.right);

            Vector3 userForward = GetNormalizedDirection(
                headTransform.forward, transform.forward);

            Vector3 panelPosition =
                transform.position +
                userRight * m_PanelRightOffsetFromLeftController +
                userForward * m_PanelForwardOffsetFromLeftController +
                Vector3.up * m_PanelUpOffsetFromLeftController;

            Quaternion panelRotation = m_UseHeadRotationForPanel
                ? Quaternion.LookRotation(userForward, headTransform.up)
                : transform.rotation;

            panelRotation *= Quaternion.Euler(m_PanelRotationOffsetEulers);

            return TrTransform.TRS(
                panelPosition, panelRotation, 1.0f);
        }

        /// <summary>
        /// Normalizes a direction vector using a fallback
        /// direction if its magnitude is too small.
        /// </summary>
        /// <param name="direction">
        /// The preferred direction.
        /// </param>
        /// <param name="fallbackDirection">
        /// The fallback direction.
        /// </param>
        /// <returns>
        /// The normalized direction vector.
        /// </returns>
        private static Vector3 GetNormalizedDirection(
            Vector3 direction, Vector3 fallbackDirection)
        {
            return direction.sqrMagnitude < k_MinDirectionSqrMagnitude
                ? fallbackDirection.normalized
                : direction.normalized;
        }



    }

}
