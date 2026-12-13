using System.Collections.Generic;
using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Handles drawing the example style curve for the Markov pen
    /// in both 2D and 3D mode.
    /// </summary>
    public class MarkovPenExampleStyleCurveTool : MarkovPenExampleTool
    {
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

    }
}
