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
    /// Provides the drawing panel used by the Markov pen drawing tool
    /// </summary>
    /// <remarks>
    /// Handles panel lifetime state, drawing collider raycasts,
    /// button raycasts, and panel button actions.
    /// </remarks>
    public class MarkovPenDrawingPanel : BasePanel
    {
        private const float k_RaycastMaxDistance = 100.0f;
        private const float k_MinDirectionIndicatorLength = 0.001f;
        private const float k_MinDirectionIndicatorLengthSquared =
            k_MinDirectionIndicatorLength * k_MinDirectionIndicatorLength;

        private static MarkovPenDrawingPanel s_Instance;
        private static bool s_IsOpen;

        [SerializeField] private LineRenderer m_DirectionIndicator;
        [SerializeField, Min(0.0f)] private float m_DirectionIndicatorPanelOffset = 0.03f;
        [SerializeField, Min(0.0f)] private float m_DirectionIndicatorControllerOffset = 0.02f;
        [Header("Markov Panel Colliders")]
        [SerializeField]
        private Collider m_DrawingCollider;

        [Header("Panel Scale")]
        [SerializeField]
        private float m_SizeMultiplier = 0.85f;

        private Vector3 m_InitialLocalScale;

        /// @brief Get the active Markov drawing panel instance
        public static MarkovPenDrawingPanel Instance => s_Instance;

        /// @brief Get whether the Markov drawing panel is currently open
        public static bool IsOpen => s_IsOpen;

        /// @brief Get the collider used for drawing input
        public Collider DrawingCollider => m_DrawingCollider;

        /// <summary>
        /// Initialize the panel instance and stores the initial visual state
        /// </summary>
        protected override void Awake()
        {
            base.Awake();

            s_Instance = this;
            m_InitialLocalScale = transform.localScale;
        }

        /// <summary>
        /// Activate the panel and prepares the Markov drawing tool
        /// </summary>
        protected override void OnEnablePanel()
        {
            base.OnEnablePanel();

            s_IsOpen = true;

            ApplyPanelScale();
        }
        public void UpdateDirectionIndicator(Ray ray)
        {
            if (m_DirectionIndicator == null)
            {
                return;
            }

            if (ray.direction.sqrMagnitude < k_MinDirectionIndicatorLengthSquared ||
                !TryGetClosestPanelPoint(ray, out Vector3 panelHitPoint))
            {
                SetDirectionIndicatorActive(false);
                return;
            }

            float controllerOffset = Mathf.Max(0.0f, m_DirectionIndicatorControllerOffset);
            float panelOffset = Mathf.Max(0.0f, m_DirectionIndicatorPanelOffset);

            float hitDistance = Vector3.Distance(ray.origin, panelHitPoint);
            float lineLength = hitDistance - controllerOffset - panelOffset;

            if (lineLength <= k_MinDirectionIndicatorLength)
            {
                SetDirectionIndicatorActive(false);
                return;
            }

            Vector3 normalizedDirection = ray.direction.normalized;
            Vector3 startPoint = ray.origin + normalizedDirection * controllerOffset;
            Vector3 endPoint = startPoint + normalizedDirection * lineLength;

            m_DirectionIndicator.positionCount = 2;
            m_DirectionIndicator.useWorldSpace = true;
            m_DirectionIndicator.SetPosition(0, startPoint);
            m_DirectionIndicator.SetPosition(1, endPoint);

            SetDirectionIndicatorActive(true);
        }

        private void SetDirectionIndicatorActive(bool isActive)
        {
            if (m_DirectionIndicator != null)
            {
                m_DirectionIndicator.enabled = isActive;
            }
        }
        /// @brief Deactivate the panel and resets the Markov drawing tool state
        /// Creates a new Markov pen from the active point lists if both curves contain points.
        protected override void OnDisablePanel()
        {
            base.OnDisablePanel();

            s_IsOpen = false;
        }

        /// @brief Stop the panel painting override before the panel is hidden
        public void PrepareForClose()
        {
            s_IsOpen = false;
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

        /// @brief Apply the configured panel size without accumulating scale changes
        private void ApplyPanelScale()
        {
            transform.localScale = m_InitialLocalScale * m_SizeMultiplier;
        }
    }
}
