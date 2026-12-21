
// Copyright 2026 Georgy Libov und Kemal-Emirkan Akkas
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

namespace TiltBrush
{
    /// <summary>
    /// Handles the creation of a straight example base path
    /// for the Markov Pen in both 2D and 3D drawing modes.
    /// </summary>
    public class MarkovPenExampleBasePathTool : MarkovPenExampleTool
    {
        /// <summary>
        /// Enables straight-edge drawing for the example base path.
        /// </summary>
        protected override bool UseStraightEdge => true;

        /// <summary>
        /// Gets the display color of the example base path.
        /// </summary>
        protected override Color CurveColor =>
            ParseHexColor("#ffffff");

        /// <summary>
        /// The starting position of the base path.
        /// </summary>
        private Vector3 m_StartPoint;

        /// <summary>
        /// The most recent endpoint of the base path.
        /// </summary>
        private Vector3 m_EndPoint;

        /// <summary>
        /// Indicates whether the starting position has been recorded.
        /// </summary>
        private bool m_HasStartPoint;

        /// <summary>
        /// Gets the completed base path that is passed
        /// directly to the Markov Pen.
        /// </summary>
        public MarkovPen.BasePath BasePath { get; private set; }

        /// <summary>
        /// Indicates whether a valid base path with a positive
        /// arc length has been completed.
        /// </summary>
        public override bool IsPathFinished =>
            BasePath != null &&
            BasePath.IsFinished() &&
            BasePath.ArcLength() > 0f;

        /// <summary>
        /// Clears the current base path and resets
        /// the recorded starting position.
        /// </summary>
        public override void ClearPath()
        {
            BasePath = null;
            m_HasStartPoint = false;
        }

        /// <summary>
        /// Initializes a new base path when drawing begins.
        /// </summary>
        protected override void BeginPath()
        {
            ClearPath();
        }

        /// <summary>
        /// Records the first and most recent positions of the
        /// stroke to define a straight base path.
        /// </summary>
        /// <param name="point">
        /// The current drawing position in panel or world coordinates.
        /// </param>
        /// <returns>
        /// The original drawing position without smoothing.
        /// </returns>
        protected override Vector3 AddPathPoint(Vector3 point)
        {
            // Remember the first position of the straight line.
            if (!m_HasStartPoint)
            {
                m_StartPoint = point;
                m_HasStartPoint = true;
            }

            // Only the latest endpoint is needed while drawing.
            m_EndPoint = point;

            return point;
        }

        /// <summary>
        /// Creates the completed base path from the recorded
        /// start and end positions.
        /// </summary>
        /// <remarks>
        /// Empty strokes and strokes without length are ignored.
        /// The BasePath constructor finalizes the curve internally.
        /// </remarks>
        protected override void FinishPath()
        {
            if (!m_HasStartPoint || m_StartPoint == m_EndPoint)
            {
                return;
            }

            BasePath = new MarkovPen.BasePath(
                m_StartPoint,
                m_EndPoint);
        }
    }
}