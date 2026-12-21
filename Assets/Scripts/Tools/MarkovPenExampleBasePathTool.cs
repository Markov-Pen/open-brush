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
