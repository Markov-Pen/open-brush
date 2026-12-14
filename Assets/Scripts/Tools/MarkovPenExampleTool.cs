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
        private readonly List<(Vector3 Position, Quaternion Rotation)>
            m_PathPoints = new();

        protected abstract Color CurveColor { get; }
        private bool m_IsWaitingForFirstTriggerRelease;
        private bool m_IsDrawing;
        private readonly MarkovPenSketchMemoryScript
            m_MarkovPenSketchMemoryScript = new();
        /// <summary>
        /// Determines whether straight edge drawing is enabled.
        /// </summary>
        protected abstract bool UseStraightEdge { get; }

        /// <summary>
        /// Contains the recorded positions and rotations of the path.
        /// </summary>
        public IReadOnlyList<(Vector3 Position, Quaternion Rotation)>
            PathPoints => m_PathPoints;

        private static bool s_HasSavedPointerColor;
        /// <summary>
        /// Enables or disables the path tool.
        /// </summary>
        public override void EnableTool(bool isEnabled)
        {
            PointerManager pointerManager = PointerManager.m_Instance;

            if (!isEnabled && pointerManager != null)
            {
                SetDrawingActive(false);
                pointerManager.StraightEdgeModeEnabled = false;
            }

            base.EnableTool(isEnabled);

            m_IsDrawing = false;
            m_IsWaitingForFirstTriggerRelease = isEnabled;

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
                m_IsDrawing = false;

                if (!PointerManager.m_Instance.IsMainPointerCreatingStroke())
                {
                    m_MarkovPenSketchMemoryScript.EndMarkovStrokeCapture();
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
                // Apply the tool-specific filter to the raw panel coordinates.
                // The base path remains unchanged, while the style curve
                // uses Elasticurve smoothing.
                Vector2 filteredPoint = FilterPanelPoint(panelPoint);

                // Convert the difference between the filtered and original
                // panel positions into a world-space offset.
                // This preserves the original hit depth on the drawing panel.
                drawingWorldPoint += drawingPanel.transform.rotation *
                    (Vector3)(filteredPoint - panelPoint);

                // Record the same filtered position that the brush displays.
                panelPoint = filteredPoint;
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

            if (shouldDraw)
            {
                BeginStrokeIfNeeded();

                Vector3 localPoint = new Vector3(
                    panelPoint.x,
                    panelPoint.y,
                    0.0f);

                m_PathPoints.Add(
                    (localPoint, Quaternion.identity));
            }

            SetDrawingActive(shouldDraw);
        }

        /// <summary>
        /// Filters the drawing position in panel coordinates.
        /// By default, the original point is returned unchanged.
        /// Subclasses can override this method to apply smoothing.
        /// </summary>
        protected virtual Vector2 FilterPanelPoint(Vector2 point)
        {
            return point;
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

            BeginStrokeIfNeeded();

            PointerManager.m_Instance.StraightEdgeModeEnabled =
                UseStraightEdge;

            m_PathPoints.Add(GetPointerPosition());

            SetDrawingActive(true);
        }

        /// <summary>
        /// Clears the previous path when a new stroke begins.
        /// </summary>
        private void BeginStrokeIfNeeded()
        {
            if (m_IsDrawing)
            {
                return;
            }

            m_MarkovPenSketchMemoryScript.EndMarkovStrokeCapture();
            m_MarkovPenSketchMemoryScript.DeleteCapturedStrokes();
            m_MarkovPenSketchMemoryScript.BeginMarkovStrokeCapture();

            m_PathPoints.Clear();

            m_IsDrawing = true;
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

        /// <summary>
        /// Clears all recorded points of this path.
        /// </summary>
        public void ClearPathPoints()
        {
            m_PathPoints.Clear();
        }
        /// @brief Copy the active point lists into the backup point lists
        private static void CopyPoints(List<(Vector3 Position, Quaternion Rotation)> source, List<(Vector3 Position, Quaternion Rotation)> destination)
        {
            destination.Clear();
            destination.AddRange(source);
        }
        /// <summary>
        /// Determines whether the path has been drawn and completed.
        /// </summary>
        public bool IsPathFinished =>
            !m_IsDrawing &&
            m_PathPoints.Count >= 2;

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
