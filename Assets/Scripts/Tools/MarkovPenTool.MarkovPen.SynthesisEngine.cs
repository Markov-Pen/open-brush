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
    partial class MarkovPen
    {
        /// <summary>
        /// Represents the synthesis engine of a Markov Pen 
        /// that generates associations of the target mapping
        /// </summary>
        private class SynthesisEngine
        {
            /// <summary>
            /// Reconstruct an example mapping one-to-one
            /// </summary>
            /// 
            /// <remarks>
            /// Exactly reproduces the example mapping along a target base path
            /// by iteratively applying offsets to the target mapping
            /// </remarks>
            /// 
            /// <param name="exampleMapping">
            /// The original mapping to reproduce
            /// </param>
            /// 
            /// <param name="targetMapping">
            /// The target mapping to populate
            /// </param>
            /// 
            /// <returns>
            /// A list of control points on the target style curve
            /// and the associated rotations of the controller
            /// </returns>
            public List<Tuple<Vector3, Quaternion>> Reconstruct(ExampleMapping exampleMapping, TargetMapping targetMapping)
            {

                int index = targetMapping.LastIndex;

                List<Tuple<Vector3, Quaternion>> generatedPoints = new List<Tuple<Vector3, Quaternion>>();

                while (true)
                {
                    index = (index + 1) % exampleMapping.Size();

                    Vector2 offsets = exampleMapping.GetOffsets(index);

                    if (!targetMapping.Apply(offsets, index))
                    {
                        break;
                    }

                    Vector2 association = targetMapping.Last();
                    Tuple<Vector3, Vector3> endPoints = targetMapping.Inflate(association);
                    generatedPoints.Add(Tuple.Create(endPoints.Item2, Quaternion.identity));
                }

                return generatedPoints;
            }

            /// @brief Synthesize stylization using a Markov chain
            /// 
            /// Generates new control points along a target base path using
            /// random associations retrieved from the Markov chain. 
            /// 
            /// @param markovChain A stochastic Markov chain model 
            /// @param targetMapping The target mapping to populate 
            /// @return A list of control points on the target style curve 
            /// and the associated rotations of the controller

            public List<Tuple<Vector3, Quaternion>> Synthesize(MarkovChain markovChain, TargetMapping targetMapping)
            {

                ExampleMapping exampleMapping = markovChain.Mapping;

                int index = targetMapping.LastIndex;

                List<Tuple<Vector3, Quaternion>> generatedPoints = new List<Tuple<Vector3, Quaternion>>();

                while (true)
                {
                    // Generate a random next successor state
                    index = markovChain.Jump(index);

                    Vector2 offsets = exampleMapping.GetOffsets(index);
                    if (index == 0)
                    {
                        offsets.x = Randomize(offsets.x);
                        ///Debug.Log("Randomize offset.x is " + offsets.x);
                    }

                    if (!targetMapping.Apply(offsets, index))
                    {
                        break;
                    }

                    Vector2 association = targetMapping.Last();
                    Tuple<Vector3, Vector3> endPoints = targetMapping.Inflate(association);
                    generatedPoints.Add(Tuple.Create(endPoints.Item2, Quaternion.identity));
                }

                return generatedPoints;
            }

            ///<summary>
            ///Generate a pair of variates independently drawn from the standard normal distribution
            ///</summary>
            ///
            ///<returns>
            ///A pair of variates independently drawn from the standard normal distribution
            ///</returns>
            public (float x, float y) GenerateStandardNormalVariates()
            {
                System.Random randomNumberGenerator = new();
                // Variate from the uniform distribution on the interval [0...1)   
                float u = (float)randomNumberGenerator.NextDouble();

                // Angle of random vector given in polar coordinates
                float angle = 2.0f * (float)Math.PI * u;

                // Another variate from the uniform distribution on the interval (0...1)
                //Must not be zero
                do
                {
                    u = (float)randomNumberGenerator.NextDouble();
                } while (u == 0.0f);

                // Magnitude of random vector given in polar coordinates
                float magnitude = (float)Math.Sqrt(-2.0f * Math.Log(u));

                // x any y coordinate of random vector are standard normal variates
                float x = (float)Math.Cos(angle) * magnitude;
                float y = (float)Math.Sin(angle) * magnitude;

                return (x, y);
            }

            /// <summary>
            /// Producs a pair of random values by introducing random 
            /// variation around the provided mean values
            /// </summary>
            ///
            /// <returns>
            /// A pair of randomly adjusted values
            /// </returns>
            public (float ending1, float ending2) Randomize((float mean1, float mean2) meanValue)
            {
                // Standard deviations are asumed to be half of the mean values
                (float std1, float std2) standardDeviations;
                standardDeviations.std1 = meanValue.mean1 / 2.0f;
                standardDeviations.std2 = meanValue.mean2 / 2.0f;

                // Retrieve standard normal variates
                (float variate1, float variate2) variates = GenerateStandardNormalVariates();
                (float ending1, float ending2) endings;

                //Apply mean values and standard deviations
                endings.ending1 = standardDeviations.std1 * variates.variate1 + meanValue.mean1;
                endings.ending2 = standardDeviations.std2 * variates.variate2 + meanValue.mean2;

                return endings;
            }

            /// <summary>
            /// Generate random variation of a value
            /// Wrapper around the two-value randomization method.
            /// Applies the same variation logic used for paired values 
            /// and returns one randomized result.
            /// </summary>
            ///
            /// <returns>
            /// A randomly adjusted value.
            /// </returns>
            public float Randomize(float meanValue)
            {
                return Randomize((meanValue, meanValue)).ending1;
            }
        }
    }
}
