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
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using UnityEngine;
using Vector3 = UnityEngine.Vector3;

namespace TiltBrush
{
    partial class MarkovPen
    {
        /// <summary> 
        /// Represents the mapping between a style curve and a base path
        /// </summary>
        public abstract class Mapping
        {
            /// <summary>
            /// The base path
            /// </summary>
            protected BasePath m_BasePath;
            /// <summary> 
            /// The style curve
            /// <summary>
            protected Curve m_StyleCurve;

            /// <summary>
            /// The actual mapping containing associations between style curve and base path
            /// </summary>
            protected List<Vector3> m_Mapping = new();

            /// <summary>
            /// Request the size of a mapping
            /// </summary>
            /// 
            /// <returns>
            /// The number of associations in the mapping
            /// </returns>
            public int Size()
            {
                return m_Mapping.Count;
            }

            /// <summary>
            /// Retrieve the last association in the mapping
            /// </summary>
            /// 
            /// <returns>
            /// The last association in the Mapping
            /// </returns>
            public Vector3 Last()
            {
                return m_Mapping.Last();
            }

            /// <summary>
            /// Check if the mapping is empty
            /// </summary>
            /// 
            /// <returns>
            /// True if the mapping is empty; false otherwise
            /// </returns>
            public bool IsEmpty()
            {
                return m_Mapping.Count == 0;
            }

            /// <summary>
            /// Get the association at the specified index
            /// </summary>
            /// 
            /// <param name="index">
            /// The index of the association to retrieve
            /// </param>
            /// 
            /// <returns>
            /// A Vector3 representing the association (x = arc length position, y = offset along normal, z= offset along binormal)
            /// </returns>
            public Vector3 GetAssociation(int index)
            {
                return m_Mapping[index];
            }

            /// <summary>
            /// Inflate an association to create a point on the style curve 
            /// and a projected point on the base path
            /// </summary>
            /// 
            /// <remarks>
            /// /// Converts an association (arc length position and normal offset pair)
            /// into a pair of points: The projected point on the base path 
            /// and knot point on the style curve. The latter is obtained
            /// by walking from the base path along the smoothed normal vector.
            /// </remarks>
            /// 
            /// <param name="association">
            /// Point with x = arc length position, y = offset along smooth normal
            /// </param>
            /// 
            /// <returns>
            /// Pair of points: first = base point, second = style curve point
            /// </returns>
            public Tuple<Vector3, Vector3> Inflate(Vector3 association)
            {
                Vector3 basePoint =
                    m_BasePath.PositionAt(association.x);

                Vector3 normal =
                    m_BasePath.SmoothNormalAt(association.x);
                Vector3 tangent =
                    m_BasePath.SmoothTangentVectorAt(association.x);
                Vector3 binormal = Vector3.Cross(normal, tangent);

                Vector3 toPoint =
                    Vector3.Scale(
                        normal.normalized,
                        new Vector3(
                            association.y,
                            association.y,
                            association.y))
                            +
                    Vector3.Scale(
                        binormal.normalized,
                        new Vector3(
                            association.z,
                            association.z,
                            association.z));

                return new Tuple<Vector3, Vector3>(
                    basePoint,
                    basePoint + toPoint);
            }
        }

        /// <summary>
        /// Represents an example mapping to train a Markov model with
        /// </summary>
        /// 
        /// <remarks>
        /// Handles the projection of samples on the style curve
        /// onto the base path and computes the offsets
        /// needed to train the probabilistic model.
        /// </remarks>
        public class ExampleMapping : Mapping
        {
            /// @brief Default sampling interval
            private const float k_SamplingInterval = 0.025f;

            /// <summary>
            /// The actual sampling interval on the style curve
            /// </summary>
            public float SamplingInterval { get; private set; }

            /// <summary>
            /// Report if the mapping is repetitive
            /// </summary>
            /// 
            /// <remarks>
            /// If the beginning of the mapping fits its end, the mapping can be repeated cyclically.
            /// </remarks>
            public bool IsRepetitive { get; private set; }

            public bool Is2D { get; private set; }

            /// <summary>
            /// Define the threshold below which the mapping is considered repetitive
            /// </summary>
            private readonly float m_RepetitivityThreshold = 0.1f;

            /// @brief Offsets between each projection point on the base path
            /// and its predecessor
            private List<float> m_OffsetsAlongBasePath;

            /// <summary>
            /// Construct an example mapping between a style curve and a base path
            /// </summary>
            /// 
            /// <remarks>
            /// Associates sample points on the style curve with their projections on the base path.
            /// </remarks>
            /// 
            /// <param name="basePath">
            /// The base path for the mapping
            /// </param>
            /// <param name="styleCurve">
            /// The style curve for the mapping
            /// </param>

            public ExampleMapping(BasePath basePath, Curve styleCurve)
            {

                m_BasePath = basePath;
                m_StyleCurve = styleCurve;

                // Compute sampling interval
                SamplingInterval = ComputeSamplingInterval();

                // Sample style curve
                List<Vector3> samples = SampleStyleCurve(SamplingInterval);

                // Project samples onto base path
                List<float> projections = Project(samples);

                // Compute mapping
                ComputeMapping(samples, projections);

                Is2D= true;
                foreach(Vector3 association in m_Mapping)
                {
                    Is2D &= association.z == 0;
                }

                // Compute maximum offset
                float maxOffsetAlongNormals = ComputeMaxOffsetInNormalDirection();

                basePath.Smooth(maxOffsetAlongNormals);

                // Check whether the mapping is repetitive
                CheckForRepetitivity();

                // Compute offsets along base path
                ComputeOffsetsAlongBasePath();
            }

            /// <summary>
            /// Get the offsets along base path and normal at a specific index
            /// </summary>
            /// 
            /// <remarks>
            /// Returns the offsets for joining a new association to the last one.
            /// </remarks>
            /// 
            /// <param name="index">
            /// Index in the mapping
            /// </param>
            /// 
            /// <returns>
            /// Point with x = arc length distance to predecessor, y = offset along smooth normal
            /// </returns>
            public Vector3 GetOffsets(int index)
            {
                return new Vector3(
                    m_OffsetsAlongBasePath[index],
                    m_Mapping[index].y,
                    m_Mapping[index].z);
            }

            /// <summary>
            /// Get the maximum offset along smooth normal vectors in the mapping
            /// </summary>
            /// 
            /// <returns>
            /// Maximum offset
            /// </returns>
            public float GetMaxOffsetAlongNormals()
            {
                return m_BasePath.HalfWidth;
            }

            /// <summary>
            /// Compute optimal sampling interval
            /// </summary>
            /// 
            /// <remarks>
            /// Adjusts the sampling interval to evenly distribute samples
            /// along the curve.
            /// </remarks>
            /// 
            /// <returns>
            /// The adjusted sampling interval
            /// </returns>
            private float ComputeSamplingInterval()
            {
                int numSamples =
                    Mathf.RoundToInt(m_StyleCurve.ArcLength() / k_SamplingInterval);

                numSamples = Math.Max(numSamples, 6);

                return m_StyleCurve.ArcLength() / numSamples;
            }

            /// <summary>
            /// Sample the style curve based on the given sampling interval
            /// </summary>
            /// 
            /// <param name="samplingInterval">
            /// The arc length interval separating the samples
            /// </param>
            /// 
            /// <returns>
            /// A list of sample points on the style curve
            /// </returns>
            public List<Vector3> SampleStyleCurve(float samplingInterval)
            {
                List<Vector3> samples = new();

                int numSamples =
                    Mathf.RoundToInt(m_StyleCurve.ArcLength() / samplingInterval) + 1;

                for (int i = 0; i < numSamples; i++)
                {
                    samples.Add(m_StyleCurve.PositionAt(i * samplingInterval));
                }

                return samples;
            }

            /// <summary>
            /// Project a number of points onto the base path
            /// </summary>
            /// 
            /// <param name="samples">
            /// A list of 3D points to be projected
            /// </param>
            /// 
            /// <returns>
            /// Arc length positions of the projected locations
            /// </returns>
            public List<float> Project(List<Vector3> samples)
            {
                List<float> projections = new();

                foreach (var sample in samples)
                {
                    float projection = m_BasePath.Project(sample)[0];
                    projections.Add(projection);
                }

                return projections;
            }

            /// <summary>
            /// Record the offsets between samples and their projections
            /// </summary>
            /// 
            /// <remarks>
            /// Compute the actual mapping between style curve and base path.
            /// </remarks>
            /// 
            /// <param name="samples">
            /// The samples to be projected
            /// </param>
            /// <param name="projections">
            /// The arc length positions of the projected locations
            /// </param>
            private void ComputeMapping(List<Vector3> samples, List<float> projections)
            {
                m_Mapping = new List<Vector3>();

                for (int i = 0; i < samples.Count; ++i)
                {
                    Vector3 basePoint = m_BasePath.PositionAt(projections[i]);

                    Vector3 tangentVector =
                        m_BasePath.SmoothTangentVectorAt(projections[i]);
                    Vector3 normal =
                        m_BasePath.SmoothNormalAt(projections[i]);
                    Vector3 binormal = Vector3.Cross(normal, tangentVector);

                    Vector3 toSample = samples[i] - basePoint;

                    float offsetAlongNormal =
                        Vector3.Dot(normal.normalized, toSample);
                    float offsetAlongBinormal =
                        Vector3.Dot(binormal.normalized, toSample);

                    m_Mapping.Add(
                        new Vector3(projections[i], offsetAlongNormal, offsetAlongBinormal));
                }
            }

            /// <summary>
            /// Compute the maximum offset in normal direction of all associations in the mapping
            /// </summary>
            /// 
            /// <returns>
            /// The maximum offset
            /// </returns>
            private float ComputeMaxOffsetInNormalDirection()
            {
                float maxOffset = 0;

                foreach (var association in m_Mapping)
                {
                    maxOffset =
                        Math.Max(maxOffset, Math.Abs(association.y));
                }

                return maxOffset;
            }

            /// <summary>
            /// Check if the mapping is repetitive
            /// </summary>
            /// 
            /// <remarks>
            /// If the beginning of the mapping fits its end, the mapping can be repeated cyclically.
            /// </remarks>
            /// 
            private void CheckForRepetitivity()
            {
                // Avoid endless or very tight synthesis loop
                if (Math.Abs(m_Mapping[^1].x - m_Mapping[0].x) < 5 * SamplingInterval)
                {
                    IsRepetitive = false;
                    Debug.Log("Mapping is set to be non-repetitive in order to avoid an endless or very tight synthesis loop");
                    return;
                }

                float threshold = (Is2D? 5 : 10) * SamplingInterval;
                //IsRepetitive = Math.Min(MatchBeginningAndEnd(m_BasePath), MatchBeginningAndEnd(m_StyleCurve)) < threshold;

                Vector3[] beginning =
                {
                    m_Mapping[2],
                    m_Mapping[1],
                    m_Mapping[0],
                    m_Mapping[1],
                    m_Mapping[2],
                };

                // Make arc length positions relative
                beginning[0].x = m_Mapping[0].x - m_Mapping[2].x;
                beginning[1].x = m_Mapping[0].x - m_Mapping[1].x;
                beginning[2].x = 0;
                beginning[3].x -= m_Mapping[0].x;
                beginning[4].x -= m_Mapping[0].x;


                Vector3[] ending =
                {
                    m_Mapping[^3],
                    m_Mapping[^2],
                    m_Mapping[^1],
                    m_Mapping[^2],
                    m_Mapping[^3],
                };

                ending[0].x -= m_Mapping[^1].x;
                ending[1].x -= m_Mapping[^1].x;
                ending[2].x = 0;
                ending[3].x = m_Mapping[^1].x - m_Mapping[^2].x;
                ending[4].x = m_Mapping[^1].x - m_Mapping[^3].x;

                // Compute mean distance
                float distance = 0;
                for (int i = 0; i < beginning.Length; ++i)
                {
                    distance += Vector3.Distance(beginning[i], ending[i]);
                }
                distance /= beginning.Length;

                IsRepetitive = distance < threshold;

                if (IsRepetitive) return;

                beginning[0].y = m_Mapping[0].y + (m_Mapping[0].y - m_Mapping[2].y);
                beginning[0].z = m_Mapping[0].z + (m_Mapping[0].z - m_Mapping[2].z);
                beginning[1].y = m_Mapping[0].y + (m_Mapping[0].y - m_Mapping[1].y);
                beginning[1].z = m_Mapping[0].z + (m_Mapping[0].z - m_Mapping[1].z);

                ending[3].y = m_Mapping[^1].y + (m_Mapping[^1].y - m_Mapping[^2].y);
                ending[3].z = m_Mapping[^1].z + (m_Mapping[^1].z - m_Mapping[^2].z);
                ending[4].y = m_Mapping[^1].y + (m_Mapping[^1].y - m_Mapping[^3].y);
                ending[4].z = m_Mapping[^1].z + (m_Mapping[^1].z - m_Mapping[^3].z);

                // Compute mean distance
                distance = 0;
                for (int i = 0; i < beginning.Length; ++i)
                {
                    distance += Vector3.Distance(beginning[i], ending[i]);
                }
                distance /= beginning.Length;

                IsRepetitive = distance < threshold;
            }

            /// <summary>
            /// Compute distance between beginning and end of Mapping
            /// </summary>
            /// 
            /// <remarks>
            /// Mirrors beginning and ending at the normal/binormal plane of the base path or style curve
            /// </remarks>
            /// 
            /// <param name="curve">
            /// The curve at whose normal/binormal plane to mirror at
            /// </param>
            /// 
            /// <returns>
            /// The distance between beginning and end of Mapping
            /// </returns>
            private float MatchBeginningAndEnd(Curve curve)
            {
                Vector3[] beginning =
                {
                    mirrorPointAtPlane(Inflate(m_Mapping[2]).Item2, curve.PositionAt(0), curve.FirstDerivativeAt(0).normalized),
                    mirrorPointAtPlane(Inflate(m_Mapping[1]).Item2, curve.PositionAt(0), curve.FirstDerivativeAt(0).normalized),
                    Inflate(m_Mapping[0]).Item2,
                    Inflate(m_Mapping[1]).Item2,
                    Inflate(m_Mapping[2]).Item2
                };

                Vector3[] ending =
                {
                    Inflate(m_Mapping[^3]).Item2,
                    Inflate(m_Mapping[^2]).Item2,
                    Inflate(m_Mapping[^1]).Item2,
                    mirrorPointAtPlane(Inflate(m_Mapping[^2]).Item2, curve.PositionAt(curve.ArcLength()), curve.FirstDerivativeAt(curve.ArcLength()).normalized),
                    mirrorPointAtPlane(Inflate(m_Mapping[^3]).Item2, curve.PositionAt(curve.ArcLength()), curve.FirstDerivativeAt(curve.ArcLength()).normalized),
                };

                // Shift end window so both windows' midpoints align
                Vector3 offset = (m_Mapping[^1].x - m_Mapping[0].x) * m_BasePath.FirstDerivativeAt(0).normalized;
                for (int i = 0; i < ending.Length; ++i)
                {
                    ending[i] -= offset;
                }

                // Compute mean distance
                float distance = 0;
                for (int i = 0; i < beginning.Length; ++i)
                {
                    distance += Vector3.Distance(beginning[i], ending[i]);
                }
                distance /= beginning.Length;

                return distance;
            }

            /// <summary>
            /// Mirror a point at a 3D plane given by a point on and the normal to the plane
            /// </summary>
            /// 
            /// <param name="toMirror">
            /// The point to mirror
            /// </param>
            /// <param name="pointOnPlane">
            /// A point on the plane
            /// </param>
            /// <param name="normal">
            /// The normal of the plane
            /// </param>
            /// <returns></returns>
            static Vector3 mirrorPointAtPlane(Vector3 toMirror, Vector3 pointOnPlane, Vector3 normal)
            {
                Vector3 toPoint = toMirror - pointOnPlane;
                float offsetFromPlane = Vector3.Dot(toPoint, normal);
                Vector3 offsetVector = offsetFromPlane * normal;
                return toMirror - 2 * offsetVector;
            }

            /// <summary>
            /// Compute offsets between each projection point on the base path and its predecessor
            /// </summary>
            /// 
            /// <remarks>
            /// Records the arc length differences between consecutive associations
            /// (arc length position and normal offset pairs)
            /// </remarks>
            private void ComputeOffsetsAlongBasePath()
            {
                m_OffsetsAlongBasePath = new List<float>(m_Mapping.Count);

                for (int i = 1; i < m_Mapping.Count; ++i)
                {
                    m_OffsetsAlongBasePath.Add(
                        m_Mapping[i].x - m_Mapping[i - 1].x);
                }

                // Start and end point in mapping match
                if (IsRepetitive)
                {

                    // Offset of last point becomes that of first
                    m_OffsetsAlongBasePath.Insert(
                        0,
                        m_OffsetsAlongBasePath.Last());

                    // Remove last point and offset
                    m_OffsetsAlongBasePath.RemoveAt(
                        m_OffsetsAlongBasePath.Count - 1);
                    m_Mapping.RemoveAt(m_Mapping.Count - 1);
                }
                else
                {
                    m_OffsetsAlongBasePath.Insert(
                        0,
                        m_Mapping[0].x + (m_BasePath.ArcLength() - m_Mapping.Last().x));
                }
            }

            /// <summary>
            /// Retrieves the window of associations around a center association.
            /// </summary>
            ///
            /// <remarks>
            /// Fills the window symmetrically around the association at the
            /// center index. The mapping is cyclic: Positions before the first
            /// association continue at the end of the mapping, and positions
            /// behind the last association continue at its start. The arc length
            /// of such an association is shifted by the period length, which is
            /// the arc length from the first to the last association plus the
            /// offset across the seam.
            /// The mapping needs at least as many associations as the window
            /// size, so a position wraps around at most once.
            /// </remarks>
            ///
            /// <param name="center">
            /// The index of the association in the center of the window.
            /// </param>
            /// <param name="window">
            /// The window to be filled; its length defines the window size.
            /// </param>
            ///
            /// <exception cref="ArgumentNullException">
            /// The window is null.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// The window has an even size.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// The mapping has fewer associations than the window size.
            /// </exception>
            public void RetrieveAssociationWindow(int center, Vector3[] window)
            {
                if (window == null)
                {
                    throw new ArgumentNullException(nameof(window));
                }

                if (window.Length % 2 == 0)
                {
                    throw new ArgumentException("The window size must be odd.", nameof(window));
                }

                if (m_Mapping.Count < window.Length)
                {
                    throw new InvalidOperationException(
                        "The mapping needs at least as many associations as the window size.");
                }

                int halfWidth = window.Length / 2;

                // Arc length of one full revolution around the cyclic mapping.
                float period =
                    m_Mapping[m_Mapping.Count - 1].x - m_Mapping[0].x + m_OffsetsAlongBasePath[0];

                for (int i = 0; i < window.Length; ++i)
                {
                    // Position of the association in the mapping.
                    int position = center - halfWidth + i;

                    if (position < 0)
                    {
                        // Before the first association: Continue at the end, one period earlier.
                        window[i] = m_Mapping[position + m_Mapping.Count];
                        window[i].x -= period;
                    }
                    else if (position >= m_Mapping.Count)
                    {
                        // Behind the last association: Continue at the start, one period later.
                        window[i] = m_Mapping[position - m_Mapping.Count];
                        window[i].x += period;
                    }
                    else
                    {
                        window[i] = m_Mapping[position];
                    }
                }
            }
        }

        /// <summary>
        /// Represents a target mapping used to synthesize new style curves
        /// </summary>
        public class TargetMapping : Mapping
        {
            public int LastIndex { get; private set; }

            /// <summary>
            /// Construct an empty target mapping
            /// </summary>
            /// 
            /// <remarks>
            /// Creates a new mapping with initially no associations.
            /// </remarks>
            /// 
            /// <param name="maxOffsetAlongNormals">
            /// The maximum offset between samples and projections in the example mapping
            /// </param> 
            public TargetMapping(float maxOffsetAlongNormals)
            {
                LastIndex = -1;
                m_BasePath = new BasePath(maxOffsetAlongNormals);
                m_StyleCurve = new Curve();
            }

            /// <summary>
            /// Add a knot point to the internal base path
            /// </summary>
            /// 
            /// <param name="point">
            /// The 3D point to be added
            /// </param>
            /// <param name="upVector">
            /// The up vector corresponding to the knot
            /// </param>
            public void AddBasePoint(Vector3 point, Vector3 upVector)
            {
                m_BasePath.AddControlPoint(point, upVector);
            }

            /// <summary>
            /// Apply offsets to create a new mapping entry
            /// </summary>
            /// 
            /// <remarks>
            /// Adds a new association (arc length position and normal offset pair) 
            /// to the mapping by applying the provided offsets to the previous association.
            /// </remarks>
            /// 
            /// <param name="offsets">
            /// Point with x = arc length position, y = offset along smooth normal
            /// </param>
            /// <param name="index">
            /// The index of the association in the example mapping
            /// </param>
            /// 
            /// <returns>
            /// true if successful, false if the generated association is beyond the end of the base path
            /// </returns>
            public bool Apply(Vector3 offsets, int index)
            {
                // Compute new arcLength position
                float arcLengthPosition =
                    IsEmpty()
                        ? 0
                        : m_Mapping.Last().x + offsets.x;

                // Check if new arcLength position exceeds the arcLength of the base path
                if (arcLengthPosition >= m_BasePath.ArcLength())
                {
                    return false;
                }

                // Add new association to the mapping
                m_Mapping.Add(new Vector3(arcLengthPosition, offsets.y, offsets.z));

                m_StyleCurve.AddControlPoint(
                    Inflate(m_Mapping.Last()).Item2);

                LastIndex = index;

                return true;
            }
        }
    }
}