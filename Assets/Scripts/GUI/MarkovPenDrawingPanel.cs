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
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.PlayerLoop;

namespace TiltBrush
{
    /// <summary>
    /// Provides the drawing panel used by the Markov pen drawing tool
    /// </summary>
    /// <remarks>
    /// Handles panel lifetime state, drawing collider raycasts,
    /// button raycasts, and panel button actions.
    /// </remarks>
    public class MarkovPenDrawingPanel : BasePanel
    {
        private const float k_RaycastMaxDistance = 100.0f;

        private static MarkovPenDrawingPanel s_Instance;
        private static bool s_IsOpen;

        [Header("Markov Panel Colliders")]
        [SerializeField]
        private Collider m_DrawingCollider;

        [SerializeField]
        private Collider m_SaveButtonCollider;

        [SerializeField]
        private Collider m_CloseButtonCollider;

        [Header("Button Hover")]
        [SerializeField]
        private Transform m_SaveButtonHoverTarget;

        [SerializeField]
        private Transform m_CloseButtonHoverTarget;

        [SerializeField]
        private float m_HoverScale = 1.1f;

        [Header("Panel Scale")]
        [SerializeField]
        private float m_SizeMultiplier = 0.85f;

        private Vector3 m_InitialLocalScale;
        private Collider m_HoveredButton;
        private Vector3 m_SaveButtonBaseScale;
        private Vector3 m_CloseButtonBaseScale;

        /// @brief Get the active Markov drawing panel instance
        public static MarkovPenDrawingPanel Instance => s_Instance;

        /// @brief Get whether the Markov drawing panel is currently open
        public static bool IsOpen => s_IsOpen;

        /// @brief Get the collider used for drawing input
        public Collider DrawingCollider => m_DrawingCollider;

        /// @brief Get the collider used for the save button
        public Collider SaveButtonCollider => m_SaveButtonCollider;

        /// @brief Get the collider used for the close button
        public Collider CloseButtonCollider => m_CloseButtonCollider;

        /// <summary>
        /// Initialize the panel instance and stores the initial visual state
        /// </summary>
        protected override void Awake()
        {
            base.Awake();

            s_Instance = this;
            m_InitialLocalScale = transform.localScale;

            if (m_SaveButtonHoverTarget == null && m_SaveButtonCollider != null)
            {
                m_SaveButtonHoverTarget = m_SaveButtonCollider.transform;
            }

            if (m_CloseButtonHoverTarget == null && m_CloseButtonCollider != null)
            {
                m_CloseButtonHoverTarget = m_CloseButtonCollider.transform;
            }

            if (m_SaveButtonHoverTarget != null)
            {
                m_SaveButtonBaseScale = m_SaveButtonHoverTarget.localScale;
            }

            if (m_CloseButtonHoverTarget != null)
            {
                m_CloseButtonBaseScale = m_CloseButtonHoverTarget.localScale;
            }
        }

        /// <summary>
        /// Activate the panel and prepares the Markov drawing tool
        /// </summary>
        protected override void OnEnablePanel()
        {
            base.OnEnablePanel();

            s_IsOpen = true;

            MarkovPenSketchMemoryScript.BeginMarkovStrokeCapture();
            ApplyPanelScale();
            MarkovPenDrawingFreepaint.OnPanelOpened();
        }


        /// @brief Deactivate the panel and resets the Markov drawing tool state
        /// Creates a new Markov pen from the active point lists if both curves contain points.
        protected override void OnDisablePanel()
        {
            base.OnDisablePanel();

            SetHoveredButton(null);
            s_IsOpen = false;

            MarkovPenDrawingFreepaint.OnPanelClosed();

            List<Vector3> baseCurvePoints = MarkovPenDrawingFreepaint.BaseCurvePoints;
            List<Vector3> styleCurvePoints = MarkovPenDrawingFreepaint.StyleCurvePoints;

            if (baseCurvePoints.Count == 0 || styleCurvePoints.Count == 0)
            {
                return;
            }

            MarkovPenTool.CreateMarkovPen(baseCurvePoints, styleCurvePoints);

            if (SketchSurfacePanel.m_Instance != null)
            {
                SketchSurfacePanel.m_Instance.EnableSpecificTool(BaseTool.ToolType.MarkovPenTool);
            }
        }

        /// <summary>
        /// Set the currently hovered panel button and updates its visual state
        /// </summary>
        /// <param name="buttonCollider">The collider of the button that is currently hovered.</param>
        public void SetHoveredButton(Collider buttonCollider)
        {
            if (m_HoveredButton == buttonCollider)
            {
                return;
            }

            SetButtonHoverVisual(m_HoveredButton, false);
            m_HoveredButton = buttonCollider;
            SetButtonHoverVisual(m_HoveredButton, true);
        }

        /// <summary>
        /// Try to get the closest point on the drawing collider using a ray
        /// </summary>
        /// <param name="ray">The ray used to test the drawing collider.</param>
        /// <param name="worldPoint">The resulting world-space point on the drawing collider.</param>
        /// <returns>True if the ray hit the drawing collider.</returns>
        public bool TryGetClosestPanelPoint(Ray ray, out Vector3 worldPoint)
        {
            if (!TryRaycast(m_DrawingCollider, ray, out RaycastHit raycastHit))
            {
                worldPoint = Vector3.zero;
                return false;
            }

            worldPoint = raycastHit.point;
            return true;
        }

        /// <summary>
        /// Try to get a drawing point from the drawing collider using a ray
        /// </summary>
        /// <param name="ray">The ray used to test the drawing collider.</param>
        /// <param name="point2D">The resulting local two-dimensional point on the drawing panel.</param>
        /// <param name="worldPoint">The resulting world-space point on the drawing panel.</param>
        /// <returns>True if the ray hit the drawing collider.</returns>
        public bool TryGetDrawingPoint(
            Ray ray,
            out Vector2 point2D,
            out Vector3 worldPoint)
        {
            if (!TryGetClosestPanelPoint(ray, out worldPoint))
            {
                point2D = Vector2.zero;
                return false;
            }

            Vector3 panelSpacePoint =
                Quaternion.Inverse(transform.rotation) * (worldPoint - transform.position);
            point2D = new Vector2(panelSpacePoint.x, panelSpacePoint.y);

            return true;
        }

        /// <summary>
        /// Try to get the closest button collider hit by a ray
        /// </summary>
        /// <param name="ray">The ray used to test the button colliders.</param>
        /// <param name="worldPoint">The resulting world-space point on the button collider.</param>
        /// <returns>The closest hit button collider, or null if no button was hit.</returns>
        public Collider TryGetButtonPoint(Ray ray, out Vector3 worldPoint)
        {
            worldPoint = Vector3.zero;

            Collider closestButtonCollider = null;
            float closestDistance = float.MaxValue;

            if (TryUpdateClosestColliderHit(
                m_SaveButtonCollider,
                ray,
                ref closestDistance,
                ref worldPoint))
            {
                closestButtonCollider = m_SaveButtonCollider;
            }

            if (TryUpdateClosestColliderHit(
                m_CloseButtonCollider,
                ray,
                ref closestDistance,
                ref worldPoint))
            {
                closestButtonCollider = m_CloseButtonCollider;
            }

            return closestButtonCollider;
        }

        /// @brief Handle a press on a Markov drawing panel button
        /// The save button backs up the active point lists, the close button restores them.
        /// @param buttonCollider The collider of the pressed button.
        public void OnButtonPressed(Collider buttonCollider)
        {
            if (buttonCollider == null)
            {
                return;
            }

            if (buttonCollider == m_SaveButtonCollider)
            {
                MarkovPenDrawingFreepaint.BackupPaintPointLists();
            }
            else if (buttonCollider == m_CloseButtonCollider)
            {
                MarkovPenDrawingFreepaint.RestorePaintPointListsFromBackup();
            }
            else
            {
                return;
            }

            // Stop the panel painting override immediately, before the panel is hidden.
            s_IsOpen = false;

            MarkovPenDrawingFreepaint.ResetPointer();
            MarkovPenSketchMemoryScript.DeleteNewMarkovStrokes();

            if (PanelManager.m_Instance != null)
            {
                PanelManager.m_Instance.HidePanel(Type);
            }
        }

        /// @brief Raycast a single collider within the maximum raycast distance
        /// @param collider The collider to test.
        /// @param ray The ray used for the collider test.
        /// @param raycastHit The resulting raycast hit.
        /// @return True if the collider was hit.
        private static bool TryRaycast(Collider collider, Ray ray, out RaycastHit raycastHit)
        {
            if (collider == null)
            {
                raycastHit = default;
                return false;
            }

            return collider.Raycast(ray, out raycastHit, k_RaycastMaxDistance);
        }

        /// @brief Try to update the closest raycast hit for a collider
        /// @param collider The collider to test.
        /// @param ray The ray used for the collider test.
        /// @param closestDistance The current closest hit distance.
        /// @param worldPoint The current closest world-space hit point.
        /// @return True if the collider produced a closer hit.
        private static bool TryUpdateClosestColliderHit(
            Collider collider,
            Ray ray,
            ref float closestDistance,
            ref Vector3 worldPoint)
        {
            if (!TryRaycast(collider, ray, out RaycastHit raycastHit) ||
                raycastHit.distance >= closestDistance)
            {
                return false;
            }

            closestDistance = raycastHit.distance;
            worldPoint = raycastHit.point;

            return true;
        }

        /// <summary>
        /// Update the hover scale for a panel button
        /// </summary>
        /// <param name="buttonCollider">The collider of the button to update.</param>
        /// <param name="isHovered">True when the button is hovered.</param>
        private void SetButtonHoverVisual(Collider buttonCollider, bool isHovered)
        {
            if (buttonCollider == null)
            {
                return;
            }

            if (buttonCollider == m_SaveButtonCollider)
            {
                ApplyHoverScale(m_SaveButtonHoverTarget, m_SaveButtonBaseScale, isHovered);
            }
            else if (buttonCollider == m_CloseButtonCollider)
            {
                ApplyHoverScale(m_CloseButtonHoverTarget, m_CloseButtonBaseScale, isHovered);
            }
        }

        /// @brief Apply the hovered or base scale to a button hover target
        /// @param hoverTarget The transform to scale.
        /// @param baseScale The unhovered local scale of the transform.
        /// @param isHovered True when the button is hovered.
        private void ApplyHoverScale(Transform hoverTarget, Vector3 baseScale, bool isHovered)
        {
            if (hoverTarget == null)
            {
                return;
            }

            hoverTarget.localScale = isHovered ? baseScale * m_HoverScale : baseScale;
        }

        /// @brief Apply the configured panel size without accumulating scale changes
        private void ApplyPanelScale()
        {
            transform.localScale = m_InitialLocalScale * m_SizeMultiplier;
        }
    }
}
