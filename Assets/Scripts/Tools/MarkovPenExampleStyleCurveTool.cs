using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Handles the creation and smoothing of an example style
    /// curve for the Markov Pen in both 2D and 3D drawing modes.
    /// </summary>
    /// <remarks>
    /// The curve used for real-time smoothing is retained after
    /// drawing and passed directly to the Markov Pen.
    /// </remarks>
    public class MarkovPenExampleStyleCurveTool : MarkovPenExampleTool
    {
        /// <summary>
        /// Controls how closely the smoothed curve follows
        /// the incoming drawing positions.
        /// </summary>
        private const float k_StyleResponsiveness = 0.5f;

        /// <summary>
        /// Disables straight-edge drawing to allow freehand strokes.
        /// </summary>
        protected override bool UseStraightEdge => false;

        /// <summary>
        /// Gets the display color of the example style curve.
        /// </summary>
        protected override Color CurveColor =>
            ParseHexColor("#0090da");

        /// <summary>
        /// The curve currently being constructed and smoothed
        /// during drawing.
        /// </summary>
        private MarkovPen.Curve m_StyleSmoothingCurve;

        /// <summary>
        /// The number of input positions received during
        /// the current stroke.
        /// </summary>
        private int m_InputPointCount;

        /// <summary>
        /// The first input position of the current stroke.
        /// </summary>
        private Vector3 m_FirstPoint;

        /// <summary>
        /// Indicates whether the pointer has moved away from
        /// the initial drawing position.
        /// </summary>
        private bool m_HasMovement;

        /// <summary>
        /// Gets the completed and smoothed style curve
        /// that is passed directly to the Markov Pen.
        /// </summary>
        public MarkovPen.Curve StyleCurve { get; private set; }

        /// <summary>
        /// Indicates whether a valid style curve with a positive
        /// arc length has been completed.
        /// </summary>
        public override bool IsPathFinished =>
            StyleCurve != null &&
            StyleCurve.IsFinished() &&
            StyleCurve.ArcLength() > 0f;

        /// <summary>
        /// Clears the current style curve and resets
        /// the input tracking variables.
        /// </summary>
        public override void ClearPath()
        {
            m_StyleSmoothingCurve = null;
            StyleCurve = null;

            m_InputPointCount = 0;
            m_HasMovement = false;
        }

        /// <summary>
        /// Initializes a new smoothing curve when drawing begins.
        /// </summary>
        protected override void BeginPath()
        {
            ClearPath();

            m_StyleSmoothingCurve =
                new MarkovPen.Curve(k_StyleResponsiveness);
        }

        /// <summary>
        /// Adds a drawing position to the current style curve
        /// and applies real-time smoothing.
        /// </summary>
        /// <param name="point">
        /// The current drawing position in panel or world coordinates.
        /// </param>
        /// <returns>
        /// The latest control point of the smoothed curve,
        /// used to position the drawing pointer.
        /// </returns>
        protected override Vector3 AddPathPoint(Vector3 point)
        {
            if (m_InputPointCount == 0)
            {
                m_FirstPoint = point;
            }
            else if (point != m_FirstPoint)
            {
                m_HasMovement = true;
            }

            m_InputPointCount++;

            // Smooth the incoming position using Elasticurve.
            m_StyleSmoothingCurve.AddControlPoint(point);

            return m_StyleSmoothingCurve.LatestControlPoint;
        }

        /// <summary>
        /// Finalizes the smoothing curve and makes it available
        /// for Markov Pen creation.
        /// </summary>
        /// <remarks>
        /// The original smoothing curve is retained to avoid
        /// reconstructing it from individual control points.
        /// Strokes without sufficient input or movement are ignored.
        /// </remarks>
        protected override void FinishPath()
        {
            if (m_StyleSmoothingCurve == null ||
                m_InputPointCount < 2 ||
                !m_HasMovement)
            {
                m_StyleSmoothingCurve = null;
                return;
            }

            // Process the buffered endpoint and calculate
            // the remaining arc length positions.
            m_StyleSmoothingCurve.Finish();

            if (m_StyleSmoothingCurve.IsFinished() &&
                m_StyleSmoothingCurve.ArcLength() > 0f)
            {
                // Reuse the existing curve without reconstructing it.
                StyleCurve = m_StyleSmoothingCurve;
            }

            // The completed curve remains referenced by StyleCurve.
            m_StyleSmoothingCurve = null;
        }
    }
}