using System.Collections.Generic;
using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Handles drawing the example style curve for the Markov pen
    /// in both 2D and 3D mode.
    /// Applies Elasticurve smoothing to the recorded drawing positions.
    /// </summary>
    public class MarkovPenExampleStyleCurveTool : MarkovPenExampleTool
    {
        /// <summary>
        /// Controls the responsiveness of Elasticurve smoothing.
        /// Lower values produce stronger smoothing.
        /// </summary>
        private const float k_StyleResponsiveness = 0.5f;

        /// <summary>
        /// Stores the smoothing history of the current style stroke.
        /// </summary>
        private MarkovPen.Curve m_StyleSmoothingCurve;

        /// <summary>
        /// The last frame in which a control point was processed.
        /// Prevents duplicate input samples within the same frame.
        /// </summary>
        private int m_LastSmoothingFrame = -1;

        /// <summary>
        /// Indicates whether the current smoothing curve uses
        /// 2D panel coordinates or 3D world coordinates.
        /// </summary>
        private bool m_IsPanelCurve;

        /// <summary>
        /// Disables straight edge drawing for the style curve.
        /// </summary>
        protected override bool UseStraightEdge => false;

        /// <summary>
        /// Contains the recorded positions and rotations of the style curve.
        /// </summary>
        public IReadOnlyList<(Vector3 Position, Quaternion Rotation)>
            StyleCurvePoints => PathPoints;

        protected override Color CurveColor => ParseHexColor("#0090da");

        /// <summary>
        /// Resets the smoothing history when the tool is enabled
        /// or disabled.
        /// </summary>
        public override void EnableTool(bool isEnabled)
        {
            m_StyleSmoothingCurve = null;

            base.EnableTool(isEnabled);
        }

        /// <summary>
        /// Updates the drawing tool and resets the smoothing history
        /// when no valid drawing input was processed.
        /// </summary>
        public override void UpdateTool()
        {
            base.UpdateTool();

            // If no point was processed during this frame, the trigger
            // was released, the panel was missed or drawing was blocked.
            // Start the next stroke with a fresh smoothing history.
            if (m_LastSmoothingFrame != Time.frameCount)
            {
                m_StyleSmoothingCurve = null;
            }
        }

        /// <summary>
        /// Applies Elasticurve smoothing to a 2D style curve
        /// drawn on the Markov drawing panel.
        /// </summary>
        /// <param name="point">The raw panel position.</param>
        /// <returns>The latest smoothed panel position.</returns>
        protected override Vector2 FilterPanelPoint(Vector2 point)
        {
            // Represent the 2D point as a Vector3 with zero depth
            // so that both drawing modes can use the same algorithm.
            return SmoothPoint(new Vector3(point.x, point.y, 0f), true);
        }

        /// <summary>
        /// Retrieves the brush pointer position and rotation.
        /// During 3D style drawing, returns the latest control point
        /// of the smoothed curve while preserving the original rotation.
        /// </summary>
        /// <returns>
        /// The pointer position and rotation in world coordinates.
        /// </returns>
        protected override (Vector3, Quaternion) GetPointerPosition()
        {
            var (position, rotation) = base.GetPointerPosition();

            // Panel drawing is smoothed separately in FilterPanelPoint().
            // Keep normal pointer movement unchanged when not drawing.
            if (MarkovPenDrawingPanel.IsOpen || !CanDraw())
            {
                return (position, rotation);
            }

            return (SmoothPoint(position, false), rotation);
        }

        /// <summary>
        /// Applies Elasticurve smoothing to a control point using
        /// the existing MarkovPen.Curve implementation.
        /// Shared by both 2D and 3D style drawing.
        /// </summary>
        /// <param name="point">The raw drawing position.</param>
        /// <param name="onPanel">
        /// True for 2D panel drawing, false for free 3D drawing.
        /// </param>
        /// <returns>The latest accepted smoothed control point.</returns>
        private Vector3 SmoothPoint(Vector3 point, bool onPanel)
        {
            // Initialize a new curve at the beginning of a stroke
            // or when switching between coordinate systems.
            if (m_StyleSmoothingCurve == null || m_IsPanelCurve != onPanel)
            {
                m_StyleSmoothingCurve =
                    new MarkovPen.Curve(k_StyleResponsiveness);

                m_IsPanelCurve = onPanel;
                m_LastSmoothingFrame = -1;
            }

            // GetPointerPosition() can be called multiple times per frame,
            // both for positioning the brush and recording the stroke.
            // Feed each input sample into Elasticurve only once.
            if (m_LastSmoothingFrame != Time.frameCount)
            {
                m_StyleSmoothingCurve.AddControlPoint(point);
                m_LastSmoothingFrame = Time.frameCount;
            }

            // Return the latest point accepted by the smoothing algorithm.
            return m_StyleSmoothingCurve.LatestControlPoint;
        }
    }
}