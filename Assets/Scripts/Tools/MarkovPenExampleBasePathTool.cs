using System.Collections.Generic;
using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Handles drawing the example base path for the Markov pen
    /// in both 2D and 3D mode.
    /// </summary>
    public class MarkovPenExampleBasePathTool : MarkovPenExampleTool
    {
        /// <summary>
        /// Enables straight edge drawing for the base path.
        /// </summary>
        protected override bool UseStraightEdge => true;

        /// <summary>
        /// Contains the recorded positions and rotations of the base path.
        /// </summary>
        public IReadOnlyList<(Vector3 Position, Quaternion Rotation)>
            BasePathPoints => PathPoints;


        protected override Color CurveColor => ParseHexColor("#ffffff");

    }

}
