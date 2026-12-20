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
using System.Linq;
using UnityEngine;
using Vector3 = UnityEngine.Vector3;

namespace TiltBrush
{
    public partial class MarkovPen

    {
        /// <summary>
        /// Represents the base path of a Markov Pen
        /// </summary>
        /// 
        /// <remarks>
        /// Extends the functionality of the Curve class and provides
        /// additional features such as projection and smoothing functionalities.
        /// </remarks>
        public class BasePath : Curve
        {
            /// <summary>
            /// The tap (half-window size) used for normal smoothing
            /// </summary>
            public float HalfWidth { get; private set; }

            /// <summary> 
            /// The list of up vectors for each knot
            /// </summary>
            private readonly List<Vector3> m_UpVectors = new();

            /// <summary> 
            /// The list of smooth tangent vectors for each knot
            /// <summary>
            private readonly List<Vector3> m_SmoothTangentVectors = new();


            /// <summary> 
            /// The list of smooth normals for each knot
            /// <summary>
            private readonly List<Vector3> m_SmoothNormals = new();

            /// <summary> 
            /// Construct an empty BasePath instance
            /// </summary>
            /// 
            /// <remarks>
            /// Creates a new target base path with initially no knots and zero arc length.
            /// </remarks>
            /// 
            /// <param name="halfWidth">  
            /// The half window size for normal smoothing
            /// </param>
            /// <param name="responsiveness">
            /// Responsiveness parameter controlling Elasticurve smoothing 
            /// (default: 0.75).
            /// </param>
            public BasePath(float halfWidth, float responsiveness = 0.75f) : base(responsiveness)
            {
                HalfWidth = halfWidth;
            }

            /// <summary>
            /// Creates a straight example base path from its endpoints.
            /// </summary>
            public BasePath(Vector3 startPoint, Vector3 endPoint)
            {
                // Calculate an up vector perpendicular to the base path.
                Vector3 upVector =
                    Orthogonal(endPoint - startPoint).normalized;

                AddControlPoint(startPoint, upVector);
                AddControlPoint(endPoint, upVector);

                // Calculate the remaining arc lengths, tangents and normals.
                Finish();
            }

            /// <summary>
            /// Creates a straight base path using the first and last
            /// control points of an existing point list.
            /// </summary>
            public BasePath(List<Vector3> controlPoints)
                : this(controlPoints.First(), controlPoints.Last())
            {
            }

            /// <summary>
            /// Add a control point to a target base path 
            /// and perform all necessary updates
            /// </summary>
            ///
            /// <remarks>
            /// Extends the base class method to incorporate smoothing of up vector and normals.
            /// </remarks>
            ///
            /// <param name="controlPoint">
            /// The new control point to be added
            /// </param>
            /// <param name="upVector">
            /// The up vector associated with the control point
            /// </param>
            public void AddControlPoint(Vector3 controlPoint, Vector3 upVector)
            {
                base.AddControlPoint(controlPoint);

                m_UpVectors.Add(
                    m_UpVectors.Count > 0
                        ? (0.25f * upVector + 0.75f * m_UpVectors.Last()).normalized
                        : upVector);

                // Need at least 4 control points to form a segment
                if (m_ControlPoints.Count < 4)
                {
                    return;
                }

                while (HalfWidth <= m_ArcLengthPositions.Last() - m_ArcLengthPositions[m_SmoothNormals.Count])
                {
                    int index = m_SmoothNormals.Count;

                    m_SmoothTangentVectors.Add(ComputeSmoothTangentVector(index));
                    m_SmoothNormals.Add(ComputeSmoothNormal(index));

                    if (m_SmoothNormals.Count > 1 &&
                        Vector3.Dot(m_SmoothNormals[^1], m_SmoothNormals[^2]) < 0)
                    {
                        m_SmoothNormals[^1] *= -1;
                    }
                }
            }

            /// <summary> 
            /// Request the total arc length of the base path
            /// </summary>
            /// 
            /// <remarks>
            /// Returns the last arc length position
            /// for which smooth normals have already been computed.
            /// </remarks>
            /// 
            /// <returns>
            /// The total arc length of the base path
            /// </returns>
            public override float ArcLength()
            {
                if (HalfWidth == 0)
                {
                    return base.ArcLength();
                }

                return m_ArcLengthPositions[Math.Max(m_SmoothNormals.Count - 1, 0)];
            }

            /// <summary>
            /// Set the tap (half-window size) used for normal smoothing
            /// </summary>
            /// 
            /// <param name="halfWidth">
            /// The half-width of the smoothing filter
            /// </param>
            public void Smooth(float halfWidth)
            {
                HalfWidth = halfWidth;
            }

            /// <summary>
            /// Evaluate smoothed normal vector at given arc length position
            /// </summary>
            /// 
            /// <param name="arcLengthPosition"> 
            /// Arc length position (may be negative or beyond the arc length of the base path)
            /// </param>
            /// 
            /// <returns>
            /// Smoothed normal vector
            /// </returns>
            public Vector3 SmoothTangentVectorAt(float arcLengthPosition)
            {
                if (arcLengthPosition <= 0)
                {
                    return m_SmoothTangentVectors[0];
                }

                if (arcLengthPosition >= m_ArcLengthPositions.Last())
                {
                    return m_SmoothTangentVectors.Last();
                }

                float time = TimeAt(arcLengthPosition);
                int index = SegmentIndex(time);

                Vector3[] smoothTangentVectors =
                {
                    index == 0 ?
                        m_SmoothTangentVectors[0] :
                        m_SmoothTangentVectors[index - 1].normalized,
                    m_SmoothTangentVectors[index].normalized,
                    m_SmoothTangentVectors[index + 1].normalized,
                    index == m_SmoothTangentVectors.Count - 2 ?
                        m_SmoothTangentVectors[index + 1].normalized :
                        m_SmoothTangentVectors[index + 2].normalized,
                };

                return Interpolate(smoothTangentVectors, SegmentTime(time));
            }

            /// <summary>
            /// Evaluate smoothed normal vector at given arc length position
            /// </summary>
            /// 
            /// <param name="arcLengthPosition"> 
            /// Arc length position (may be negative or beyond the arc length of the base path)
            /// </param>
            /// 
            /// <returns>
            /// Smoothed normal vector
            /// </returns>
            public Vector3 SmoothNormalAt(float arcLengthPosition)
            {
                if (arcLengthPosition <= 0)
                {
                    return m_SmoothNormals[0];
                }

                if (arcLengthPosition >= m_ArcLengthPositions.Last())
                {
                    return m_SmoothNormals.Last();
                }

                float time = TimeAt(arcLengthPosition);
                int index = SegmentIndex(time);

                Vector3[] smoothNormals =
                {
                    index == 0 ?
                        m_SmoothNormals[0] :
                        m_SmoothNormals[index - 1].normalized,
                    m_SmoothNormals[index].normalized,
                    m_SmoothNormals[index + 1].normalized,
                    index == m_SmoothNormals.Count - 2 ?
                        m_SmoothNormals[index + 1].normalized :
                        m_SmoothNormals[index + 2].normalized,
                };

                return Interpolate(smoothNormals, SegmentTime(time));
            }

            /// <summary>
            /// Compute smoothed tangent vector at given index
            /// </summary>
            /// 
            /// <param name="l">
            /// The knot index starting from 0
            /// </param>
            /// 
            /// <returns> 
            /// Smoothed tangent vector
            /// </returns>
            private Vector3 ComputeSmoothTangentVector(int index)
            {
                float center = m_ArcLengthPositions[index];
                float windowSize = 2 * HalfWidth + 1;

                Vector3 smoothTangentVector = Vector3.zero;
                // Add up tangent vectors
                for (float l = center - HalfWidth; l <= center + HalfWidth; l += (1.0f / windowSize))
                {
                    smoothTangentVector += FirstDerivativeAt(l).normalized;
                }

                return smoothTangentVector / windowSize;
            }

            /// <summary>
            /// Compute smoothed normal vector at given index
            /// </summary>
            /// 
            /// <param name="index"> 
            /// The knot index starting from 0
            /// </param>
            /// 
            /// <returns>
            /// Smoothed normal vector
            /// </returns>
            private Vector3 ComputeSmoothNormal(int index)
            {
                Vector3 upVector = m_UpVectors[index].normalized * 100;
                Vector3 smoothTangentDirection = m_SmoothTangentVectors[index].normalized;

                // Project prologenged up vector onto smooth tangent
                float projection = Vector3.Dot(upVector, smoothTangentDirection);

                // make up vector perpendicular to smoot tangent
                return (upVector - smoothTangentDirection * projection).normalized;
            }

            /// <summary>
            /// Project a point onto the base path
            /// </summary>
            /// 
            /// <remarks>
            /// Determines the arc length positions 
            /// where the prolonged smooth normal 
            /// (approximately) runs through the given 2D point.<br>
            /// Note that there may be multiple approximate projection points.
            /// </remarks>
            ///
            /// <param name="toProject">  
            /// Point to project
            /// </param>
            /// 
            /// <returns> 
            /// List of arc length positions the point projects to
            /// </returns>
            public List<float> Project(Vector3 toProject)
            {
                List<float> projections = new();

                // If the curve is a straight line, just project on that
                if (m_ControlPoints.Count == 2)
                {
                    Vector3 tangentDirection =
                        Vector3.Normalize(m_ControlPoints.Last() - m_ControlPoints.First());

                    Vector3 toPoint = toProject - m_ControlPoints[0];

                    projections.Add(Vector3.Dot(toPoint, tangentDirection));

                    return projections;
                }

                // Try to project on each segment
                for (int index = 1; index < m_ArcLengthPositions.Count; ++index)
                {

                    Project(
                        toProject,
                        m_ArcLengthPositions[index - 1],
                        m_ArcLengthPositions[index],
                        projections);
                }

                // If no projection has been found, project on tangent of first or last point
                if (projections.Count == 0)
                {
                    if (Vector3.Distance(toProject, m_ControlPoints[0]) <
                        Vector3.Distance(toProject, m_ControlPoints[^1]))
                    {
                        Vector3 toPoint = toProject - m_ControlPoints[0];

                        Vector3[] firstSegment = GetSegmentPositions(0);
                        Vector3 tangent = ComputeTangentsAtEndpoints(firstSegment).Item1;

                        float l = Vector3.Dot(toPoint, tangent.normalized);

                        projections.Add(l);
                    }
                    else
                    {
                        Vector3 toPoint = toProject - m_ControlPoints[^1];

                        Vector3[] lastSegment = GetSegmentPositions(m_ControlPoints.Count - 2);
                        Vector3 tangent = ComputeTangentsAtEndpoints(lastSegment).Item2;

                        float l = Vector3.Dot(toPoint, tangent.normalized);

                        projections.Add(m_ArcLengthPositions.Last() + l);
                    }
                }

                return projections;
            }

            /// <summary>
            /// Project a point onto a portion of the base path
            /// </summary>
            /// 
            /// <remarks>
            /// Determines the arc length positions within a specified interval 
            /// where the prolonged smooth normal 
            /// (approximately) runs through the given 2D point.<br>
            /// Note that there may be multiple approximate projection points.
            /// </remarks>
            /// 
            /// <param name="point">
            /// Point to project
            /// </param>
            /// <param name="l1">
            /// Beginning of arc length interval
            /// </param>
            /// <param name="l2">
            /// End of arc length interval
            /// </param>
            /// <param name="projections">  
            /// List of arc length positions the point projects to
            /// </param>
            private void Project(
                Vector3 point,
                float l1,
                float l2,
                List<float> projections)
            {
                double d1 = Shoot(point, l1);
                double d2 = Shoot(point, l2);

                if ((d1 < 0.0 && d2 < 0.0) ||  (d1 > 0.0 && d2 > 0.0))
                {
                    return;
                }

                float middle = l1 + (l2 - l1) / 2.0f;

                if (Math.Abs(d1) < 0.001 && Math.Abs(d2) < 0.001)
                {
                    projections.Add(middle);
                    return;
                }

                Project(point, l1, middle, projections);
                Project(point, middle, l2, projections);
            }

            /// <summary>
            /// Compute the distance of a 2D point 
            /// to the prolonged smooth normal 
            /// at the given arc length position
            /// </summary>
            /// 
            /// <remarks>
            /// Projects a point onto the smoothed normal vector 
            /// at the specified arc length position
            /// and computes the signed distance of the point to the projected point.
            /// </remarks>
            /// 
            /// <param name="point"> 
            /// The point to project
            /// </param>
            /// <param name="arcLengthPosition">
            /// Arc length position at which the smooth normal is to be evaluated
            /// </param>
            /// 
            /// <returns> 
            /// Signed distance to the normal line at l
            /// </returns>
            private float Shoot(Vector3 point, float arcLengthPosition)
            {
                Vector3 toPoint = point - PositionAt(arcLengthPosition);
                Vector3 tangentDirection = SmoothTangentVectorAt(arcLengthPosition).normalized;

                // Compute signed distance to plane spanned by smooth normal and smooth binormal
                return Vector3.Dot(tangentDirection, toPoint);
            }

            /// <summary>
            /// Finalize the base path
            /// </summary>
            /// 
            /// <remarks>
            /// Computes remaining smooth normals.
            /// </remarks>
            public override void Finish()
            {
                base.Finish();

                for (int index = m_SmoothNormals.Count;
                     index < m_ControlPoints.Count;
                     index++)
                {
                    m_SmoothTangentVectors.Add(ComputeSmoothTangentVector(index));
                    m_SmoothNormals.Add(ComputeSmoothNormal(index));
                }
            }
        }
    }
}
