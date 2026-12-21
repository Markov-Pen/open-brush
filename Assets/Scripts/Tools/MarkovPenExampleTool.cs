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
using OpenBrush.Multiplayer;
using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Provides common drawing functionality for Markov pen example path tools
    /// in both 2D and 3D mode.
    /// </summary>
    public abstract class MarkovPenExampleTool : FreePaintTool
    {

        // Prevent processing the same pointer position multiple times
        // during a single Unity frame.
        private int m_LastProcessedFrame = -1;

        private Vector3 m_LastProcessedPoint;
        private bool m_IsPanelStroke;

        /// <summary>
        /// Indicates whether the example tool has produced a valid,
        /// completed curve.
        /// </summary>
        public abstract bool IsPathFinished { get; }

        /// <summary>
        /// Clears the current example without modifying previously
        /// submitted curve objects.
        /// </summary>
        public abstract void ClearPath();

        /// <summary>
        /// Initializes the data required for a new example stroke.
        /// </summary>
        protected abstract void BeginPath();

        /// <summary>
        /// Processes a new drawing position and returns the position
        /// that should be displayed by the pointer.
        /// </summary>
        protected abstract Vector3 AddPathPoint(Vector3 point);

        /// <summary>
        /// Finalizes the example once drawing has ended.
        /// </summary>
        protected abstract void FinishPath();
        protected abstract Color CurveColor { get; }
        private bool m_IsWaitingForFirstTriggerRelease;
        private bool m_IsDrawing;
        private readonly MarkovPenSketchMemoryScript
            m_MarkovPenSketchMemoryScript = new();
        /// <summary>
        /// Determines whether straight edge drawing is enabled.
        /// </summary>
        protected abstract bool UseStraightEdge { get; }

        private static bool s_HasSavedPointerColor;
        /// <summary>
        /// Enables or disables the path tool.
        /// </summary>
        public override void EnableTool(bool isEnabled)
        {
            PointerManager pointerManager = PointerManager.m_Instance;

            if (!isEnabled)
            {
                // Preserve the completed curve when switching tools.
                FinishStrokeIfNeeded();

                if (pointerManager != null)
                {
                    SetDrawingActive(false);
                    pointerManager.StraightEdgeModeEnabled = false;
                }
            }

            base.EnableTool(isEnabled);

            m_IsDrawing = false;
            m_IsWaitingForFirstTriggerRelease = isEnabled;
            m_LastProcessedFrame = -1;

            if (pointerManager == null)
            {
                return;
            }

            if (isEnabled)
            {
                SetPointerColor(pointerManager, CurveColor);
                pointerManager.StraightEdgeModeEnabled = UseStraightEdge;
            }
        }

        /// <summary>
        /// Updates the tool and selects the appropriate drawing mode.
        /// </summary>
        public override void UpdateTool()
        {
            base.UpdateTool();

            if (PointerManager.m_Instance == null)
            {
                return;
            }

            if (m_IsWaitingForFirstTriggerRelease && !m_brushTrigger)
            {
                m_IsWaitingForFirstTriggerRelease = false;
            }

            if (!m_brushTrigger)
            {
                // Finalize the curve once when the trigger is released.
                FinishStrokeIfNeeded();

                if (!PointerManager.m_Instance.IsMainPointerCreatingStroke())
                {
                    m_MarkovPenSketchMemoryScript
                        .EndMarkovStrokeCapture();
                }
            }

            if (MarkovPenDrawingPanel.IsOpen)
            {
                UpdatePanelDrawing();
            }
            else
            {
                UpdateFreeDrawing();
            }
        }

        /// <summary>
        /// Returns the processed pointer position during freehand
        /// drawing while preserving the original controller rotation.
        /// </summary>
        protected override (Vector3, Quaternion) GetPointerPosition()
        {
            var (position, rotation) = base.GetPointerPosition();

            // Panel drawing is processed separately in UpdatePanelDrawing.
            if (MarkovPenDrawingPanel.IsOpen || !CanDraw())
            {
                return (position, rotation);
            }

            Vector3 processedPoint = ProcessPathPoint(position, false);

            return (processedPoint, rotation);
        }

        /// <summary>
        /// Handles drawing on the 2D Markov drawing panel.
        /// </summary>
        private void UpdatePanelDrawing()
        {
            MarkovPenDrawingPanel drawingPanel =
                MarkovPenDrawingPanel.Instance;

            PointerManager pointerManager =
                PointerManager.m_Instance;

            InputManager inputManager =
                InputManager.m_Instance;

            Transform attachTransform = inputManager != null
                ? inputManager.GetBrushControllerAttachPoint()
                : null;

            if (drawingPanel == null ||
                pointerManager == null ||
                attachTransform == null)
            {
                SetDrawingActive(false);
                return;
            }

            Ray ray = new Ray(
                attachTransform.position,
                attachTransform.forward);

            drawingPanel.UpdateDirectionIndicator(ray);

            if (!drawingPanel.TryGetDrawingPoint(
                ray,
                out Vector2 panelPoint,
                out Vector3 drawingWorldPoint))
            {
                SetDrawingActive(false);
                return;
            }

            bool shouldDraw = CanDraw();

            if (shouldDraw)
            {
                // Store panel coordinates independently of the panel's
                // position and rotation in the Unity scene.
                Vector3 localPoint = new Vector3(
                    panelPoint.x,
                    panelPoint.y,
                    0f);

                Vector3 processedPoint = ProcessPathPoint(localPoint, true);

                // Apply the smoothing offset to the visible pointer while
                // preserving its original distance from the panel.
                drawingWorldPoint += drawingPanel.transform.rotation *
                    (processedPoint - localPoint);
            }

            pointerManager.SetPointerTransform(
                InputManager.ControllerName.Brush,
                drawingWorldPoint,
                drawingPanel.transform.rotation);

            // Restore pointer visibility after UI interaction.
            pointerManager.RequestPointerRendering(!m_ToolHidden);

            pointerManager.AllowPointerPreviewLine(
                !m_ToolHidden &&
                !shouldDraw &&
                !pointerManager.IsMainPointerCreatingStroke());

            pointerManager.StraightEdgeModeEnabled = UseStraightEdge;

            SetDrawingActive(shouldDraw);
        }

        /// <summary>
        /// Handles drawing freely in 3D space.
        /// </summary>
        private void UpdateFreeDrawing()
        {
            bool shouldDraw = CanDraw();

            if (!shouldDraw)
            {
                SetDrawingActive(false);
                return;
            }

            PointerManager.m_Instance.StraightEdgeModeEnabled =
                UseStraightEdge;

            // GetPointerPosition processes the point and updates
            // the current example if necessary.
            GetPointerPosition();

            SetDrawingActive(true);
        }

        /// <summary>
        /// Clears the previous path when a new stroke begins.
        /// </summary>
        private void BeginStrokeIfNeeded(bool onPanel)
        {
            // Panel coordinates and world coordinates must never
            // be mixed within the same curve.
            if (m_IsDrawing && m_IsPanelStroke != onPanel)
            {
                FinishStrokeIfNeeded();
            }

            if (m_IsDrawing)
            {
                return;
            }

            m_MarkovPenSketchMemoryScript.EndMarkovStrokeCapture();
            m_MarkovPenSketchMemoryScript.DeleteCapturedStrokes();
            m_MarkovPenSketchMemoryScript.BeginMarkovStrokeCapture();

            // Start a new example without modifying the old curve.
            BeginPath();

            m_IsPanelStroke = onPanel;
            m_LastProcessedFrame = -1;
            m_IsDrawing = true;
        }

        /// <summary>
        /// Finalizes the current example exactly once.
        /// </summary>
        private void FinishStrokeIfNeeded()
        {
            if (!m_IsDrawing)
            {
                return;
            }

            FinishPath();

            m_IsDrawing = false;
            m_LastProcessedFrame = -1;
        }

        /// <summary>
        /// Processes a drawing position once per frame.
        /// Both 2D and 3D drawing use the same path handling.
        /// </summary>
        private Vector3 ProcessPathPoint(Vector3 point, bool onPanel)
        {
            BeginStrokeIfNeeded(onPanel);

            if (m_LastProcessedFrame != Time.frameCount)
            {
                m_LastProcessedPoint = AddPathPoint(point);
                m_LastProcessedFrame = Time.frameCount;
            }

            return m_LastProcessedPoint;
        }

        /// <summary>
        /// Enables or disables pointer drawing.
        /// </summary>
        private void SetDrawingActive(bool isActive)
        {
            PointerManager pointerManager = PointerManager.m_Instance;

            if (pointerManager == null)
            {
                return;
            }

            pointerManager.EnableLine(isActive);

            pointerManager.PointerPressure = isActive
                ? Mathf.Clamp01(m_brushTriggerRatio)
                : 0.0f;
        }

        /// <summary>
        /// Determines whether the current input allows drawing.
        /// </summary>
        protected bool CanDraw()
        {
            return m_brushTrigger &&
                !m_ToolHidden &&
                !m_EatInput &&
                !m_IsWaitingForFirstTriggerRelease &&
                IsPaintingAllowed();
        }

        /// <summary>
        /// Checks whether the application currently allows painting.
        /// </summary>
        private static bool IsPaintingAllowed()
        {
            App application = App.Instance;

            MultiplayerManager multiplayerManager =
                MultiplayerManager.m_Instance;

            return application != null &&
                application.IsInStateThatAllowsPainting() &&
                (multiplayerManager == null ||
                !multiplayerManager.IsViewOnly);
        }

        protected static Color ParseHexColor(string hexColorString)
        {
            return ColorUtility.TryParseHtmlString(hexColorString, out Color parsedColor)
                ? parsedColor
                : Color.white;
        }
        private static void SetPointerColor(PointerManager pointerManager, Color color)
        {

            if (pointerManager.PointerColor != color)
            {
                pointerManager.PointerColor = color;
            }
        }
        /// <summary>
        /// Finalizes the current stroke capture.
        /// </summary>
        public void FinishStrokeCapture()
        {
            FinishStrokeIfNeeded();

            m_MarkovPenSketchMemoryScript.EndMarkovStrokeCapture();
        }

        /// <summary>
        /// Removes all captured strokes without clearing the path points.
        /// </summary>
        public void DeleteCapturedStrokes()
        {
            m_MarkovPenSketchMemoryScript.DeleteCapturedStrokes();
        }


    }


}
