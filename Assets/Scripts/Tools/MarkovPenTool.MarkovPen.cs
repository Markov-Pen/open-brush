// Copyright 2026 Marvin Link, Katrin Lang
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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Represents a Markov Pen, generating random sylization while drawing
    /// </summary>  
    /// 
    /// <remarks>
    /// Implementation of Lang K., Alexa M.: The Markov Pen: Online Synthesis of 
    /// Free-Hand Drawing Styles. In Non-Photorealistic Animation and Rendering (2015), 
    /// Eurographics Association.
    /// <br>
    /// Note: Currently supports only (approximately) straight example base paths.
    /// </remarks>
    public partial class MarkovPen
    {
        ///<summary>
        /// Flag that states whether to apply random synthesis or exact reproduction
        /// </summary>
        public static bool Randomize { get; set; } = true;
        ///<summary>
        /// The Markov model used for random synthesis
        /// </summary>
        private MarkovModel m_Model = null;
        /// <summary>
        /// The target mapping used for synthesis
        /// </summary>
        private TargetMapping m_TargetMapping;
        /// <summary>
        /// The synthesis engine creating new stylization
        /// </summary>
        private readonly SynthesisEngine m_SynthesisEngine = new();

        /// <summary>
        /// Constructs a Markov Pen from a completed example base path
        /// and a completed style curve.
        /// </summary>
        /// <param name="basePath">
        /// The finished example base path.
        /// </param>
        /// <param name="styleCurve">
        /// The finished and smoothed example style curve.
        /// </param>
        public MarkovPen(BasePath basePath, Curve styleCurve)
        {
            if (basePath == null || !basePath.IsFinished() ||
                basePath.ArcLength() <= 0f)
            {
                throw new ArgumentException(
                    "A completed base path is required.",
                    nameof(basePath));
            }

            if (styleCurve == null || !styleCurve.IsFinished() ||
                styleCurve.ArcLength() <= 0f)
            {
                throw new ArgumentException(
                    "A completed style curve is required.",
                    nameof(styleCurve));
            }

            Debug.Log("MarkovPen: Arclength of example base path: "
                + basePath.ArcLength());

            Debug.Log("MarkovPen: Arclength of example style curve: "
                + styleCurve.ArcLength());

            // Reuse the curves created by the example tools directly unless the curve needs to be reversed.
            if (IsReversed(basePath, styleCurve))
            {
                basePath = new BasePath(basePath.LatestControlPoint, basePath.StartPoint);
            }
            ExampleMapping exampleMapping =
                new ExampleMapping(basePath, styleCurve);

            Debug.Log("MarkovPen: Sampling interval on style curve: "
                + exampleMapping.SamplingInterval);

            Debug.Log("MarkovPen: Maximum offset along normals: "
                + exampleMapping.GetMaxOffsetAlongNormals());

            Debug.Log("MarkovPen: Mapping is "
                + (exampleMapping.IsRepetitive ? "" : "NOT")
                + " repetitive");

            Debug.Log("MarkovPen: Mapping size: "
                + exampleMapping.Size());

            // Initialize the Markov model with the example mapping.
            m_Model = new MarkovChain(exampleMapping);

            m_TargetMapping = new TargetMapping(
                m_Model.Mapping.GetMaxOffsetAlongNormals());
        }
        /// <summary>
        /// Check whether base path and style curve were drawn in opposite directions by
        /// comparing the distance between the base path and each end point of the style curve
        /// </summary>
        /// 
        /// <param name="basePath"></param>
        /// <param name="styleCurve"></param>
        /// 
        /// <returns>
        /// false if the distance between both start points is shorter than that of the 
        /// base's start point with the curve's end point
        /// </returns>
        private static bool IsReversed(BasePath basePath, Curve styleCurve)
        {
            float distToStart = Vector3.Distance(basePath.StartPoint, styleCurve.StartPoint);
            float distToEnd   = Vector3.Distance(basePath.StartPoint, styleCurve.LatestControlPoint);

            return distToEnd < distToStart;
        }

        /// <summary>
        /// Reconstruct an example mapping one-to-one, producing a new target mapping
        /// </summary>
        /// 
        /// <remarks>
        /// Exactly reproduces the example mapping along a target base path,
        /// repeating it as needed to cover the entire arc length.
        /// </remarks>
        /// 
        /// <param name="pointer">
        /// The position and rotation of the pointing device
        /// </param>
        /// 
        /// <returns>
        /// The generated knots for the target style curve
        /// </returns>
        public List<Tuple<Vector3, Quaternion>> Stylize((Vector3 position, Quaternion rotation) pointer)
        {
            m_TargetMapping.AddBasePoint(pointer.position, pointer.rotation * new Vector3(0.0f, 1.0f, 0.0f));

            if (Randomize)
            {
                return m_SynthesisEngine.Synthesize((MarkovChain)m_Model, m_TargetMapping);
            }
            else
            {
                return m_SynthesisEngine.Reconstruct(m_Model.Mapping, m_TargetMapping);
            }
        }

        /// <summary>
        /// Discard the current target mapping and start a fresh one
        /// </summary>
        /// 
        /// <remarks>
        /// Called on trigger-down.
        /// </remarks>
        public void NewLine()
        {
            m_TargetMapping = new TargetMapping(m_Model.Mapping.GetMaxOffsetAlongNormals());
        }

        /// <summary>
        /// Check if the model has been trained
        /// </summary>
        /// 
        /// <returns>
        /// true if the model is trained, false otherwise
        /// </returns>
        public bool IsTrained()
        {
            return m_Model != null;
        }
    }
}
