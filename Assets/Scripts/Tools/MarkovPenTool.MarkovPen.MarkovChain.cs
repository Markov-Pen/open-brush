using System;
using System.Collections.Generic;
using UnityEngine;

namespace TiltBrush
{
    public partial class MarkovPen
    {
        /// <summary>
        /// Learns transition probabilities from a repetitive example mapping.
        /// </summary>
        public sealed class MarkovChain
        {
            /// <summary>
            /// Defines the number of associations on each side of a window center.
            /// </summary>
            private const int k_WindowHalfWidth = 2;

            /// <summary>
            /// Defines the total number of associations in a window.
            /// </summary>
            private const int k_WindowSize = 2 * k_WindowHalfWidth + 1;

            /// <summary>
            /// Limits the mean distance relative to the sampling interval.
            /// </summary>
            private const double k_MaxMeanDistanceFactor = 0.25;

            /// <summary>
            /// Defines the minimum probability retained for a jump.
            /// </summary>
            private const double k_MinimumJumpProbability = 0.01;

            /// <summary>
            /// Stores the cumulative jump probabilities for each reference window.
            /// </summary>
            private readonly double[][] m_JumpTable;

            /// <summary>
            /// Initializes the Markov chain and builds its jump table.
            /// </summary>
            /// <param name="exampleMapping">The example mapping to learn transition probabilities from.</param>
            /// <param name="randomness">
            /// Controls the randomness of the synthesized curve; the default is 0.5.
            /// Values below 0.5 reproduce the example more accurately, while values
            /// above 0.5 produce more random-looking curves but may add noise.
            /// Must be finite and non-negative.
            /// </param>
            /// <remarks>
            /// Requires the association window distance calculation from MPPFO-287.
            /// Until that dependency is integrated, constructing a valid chain throws
            /// a NotImplementedException when building the jump table.
            /// </remarks>
            /// <exception cref="ArgumentNullException">
            /// The example mapping is null.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// The mapping is empty or has an invalid sampling interval.
            /// </exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The randomness factor is negative or not finite.
            /// </exception>
            /// <exception cref="NotImplementedException">
            /// The distance calculation from MPPFO-287 is not yet integrated.
            /// </exception>
            public MarkovChain(ExampleMapping exampleMapping, double randomness = 0.5)
            {
                if (exampleMapping == null)
                {
                    throw new ArgumentNullException(nameof(exampleMapping));
                }

                int count = exampleMapping.Size();
                if (count == 0)
                {
                    throw new ArgumentException(
                        "The example mapping must contain an association.",
                        nameof(exampleMapping));
                }

                if (randomness < 0 || double.IsNaN(randomness) || double.IsInfinity(randomness))
                {
                    throw new ArgumentOutOfRangeException(nameof(randomness));
                }

                double samplingInterval = exampleMapping.ComputeSamplingInterval();
                if (samplingInterval <= 0 || double.IsNaN(samplingInterval) ||
                    double.IsInfinity(samplingInterval))
                {
                    throw new ArgumentException(
                        "The example mapping must have a positive sampling interval.",
                        nameof(exampleMapping));
                }

                var associationWindows = new Vector2[count][];

                for (int state = 0; state < count; state++)
                {
                    associationWindows[state] = BuildWindow(exampleMapping, state, count);
                }

                m_JumpTable = new double[count][];
                double meanDistanceCap = samplingInterval * k_MaxMeanDistanceFactor;

                for (int reference = 0; reference < count; reference++)
                {
                    m_JumpTable[reference] = BuildJumpRow(
                        associationWindows, reference, meanDistanceCap, randomness);
                }
            }

            /// <summary>
            /// Gets the number of states in the Markov chain.
            /// </summary>
            public int StateCount => m_JumpTable.Length;

            /// <summary>
            /// Samples a state similar to the first window in the example.
            /// </summary>
            /// <param name="draw">A uniform random value greater than or equal to zero and less than one.</param>
            /// <returns>The index of the sampled state.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The draw is outside the valid range.
            /// </exception>
            public int SampleInitialState(double draw)
            {
                return Sample(m_JumpTable[0], draw);
            }

            /// <summary>
            /// Samples a state similar to the current state's successor in the example.
            /// </summary>
            /// <param name="currentState">The index of the current association in the example.</param>
            /// <param name="draw">A uniform random value greater than or equal to zero and less than one.</param>
            /// <returns>The index of the sampled next state.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The current state or draw is outside the valid range.
            /// </exception>
            public int SampleNextState(int currentState, double draw)
            {
                return Sample(GetTransitionRow(currentState), draw);
            }

            /// <summary>
            /// Gets the cumulative probability row for the successor of the current state.
            /// </summary>
            /// <param name="currentState">The index of the current state.</param>
            /// <returns>The cumulative probability distribution for the successor window.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The current state is outside the valid range.
            /// </exception>
            private double[] GetTransitionRow(int currentState)
            {
                if (currentState < 0 || currentState >= StateCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(currentState));
                }

                return m_JumpTable[(currentState + 1) % StateCount];
            }

            /// <summary>
            /// Builds an association window relative to its center.
            /// </summary>
            /// <param name="mapping">The example mapping containing the associations.</param>
            /// <param name="center">The index of the central association.</param>
            /// <param name="count">The number of associations in the example mapping.</param>
            /// <returns>The window of relative arc lengths and offsets.</returns>
            private static Vector2[] BuildWindow(
                ExampleMapping mapping, int center, int count)
            {
                var window = new Vector2[k_WindowSize];

                window[k_WindowHalfWidth] = new Vector2(
                    0, mapping.GetAssociation(center).y);

                // GetOffsets(0).x contains the seam step. Accumulating the signed steps
                // keeps the arc length continuous when a window crosses from end to start.
                int left = center;
                int right = center;
                float leftArc = 0;
                float rightArc = 0;

                for (int distance = 1; distance <= k_WindowHalfWidth; distance++)
                {
                    leftArc -= mapping.GetOffsets(left).x;
                    left = left == 0 ? count - 1 : left - 1;

                    window[k_WindowHalfWidth - distance] = new Vector2(
                        leftArc, mapping.GetAssociation(left).y);

                    right = (right + 1) % count;
                    rightArc += mapping.GetOffsets(right).x;

                    window[k_WindowHalfWidth + distance] = new Vector2(
                        rightArc, mapping.GetAssociation(right).y);
                }

                return window;
            }

            /// <summary>
            /// Builds a cumulative probability distribution for a reference window.
            /// </summary>
            /// <param name="associationWindows">The association windows in the example mapping.</param>
            /// <param name="reference">The index of the reference window.</param>
            /// <param name="meanDistanceCap">The maximum allowed mean distance.</param>
            /// <param name="randomness">The factor controlling the jump probability scale.</param>
            /// <returns>The normalized cumulative jump probabilities.</returns>
            /// <remarks>
            /// Requires the distance calculation from MPPFO-287 to compare windows.
            /// </remarks>
            /// <exception cref="NotImplementedException">
            /// The distance calculation from MPPFO-287 is not yet integrated.
            /// </exception>
            private static double[] BuildJumpRow(
                Vector2[][] associationWindows,
                int reference,
                double meanDistanceCap,
                double randomness)
            {
                var row = new double[associationWindows.Length];
                double nearestPositiveDistance = double.PositiveInfinity;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    // TODO (MPPFO-287): Call the shared distance method once it is available.
                    double distance = ComputeWindowDistancePlaceholder(
                        associationWindows[reference], associationWindows[candidate]);

                    row[candidate] = distance;

                    if (distance > 0 && distance < nearestPositiveDistance)
                    {
                        nearestPositiveDistance = distance;
                    }
                }

                double meanDistance = double.IsPositiveInfinity(nearestPositiveDistance)
                    ? 0
                    : Math.Min(nearestPositiveDistance / 2, meanDistanceCap);

                double scale = randomness * meanDistance;

                double totalWeight = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    double distance = row[candidate];

                    double weight = distance == 0
                        ? 1
                        : (scale == 0 ? 0 : Math.Exp(-distance / scale));

                    row[candidate] = weight;
                    totalWeight += weight;
                }

                // Pending constructor integration: this is equivalent to comparing
                // normalized probabilities with 0.01. CreateJumpTable below follows
                // the separate normalization and pruning stages of MPPFO-266.
                double minimumWeight = totalWeight * k_MinimumJumpProbability;
                double sum = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    if (row[candidate] < minimumWeight)
                    {
                        row[candidate] = 0;
                    }

                    sum += row[candidate];
                }

                // If all jumps are below the threshold, use the original successor.
                if (sum == 0)
                {
                    row[reference] = 1;
                    sum = 1;
                }

                double cumulativeWeight = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    cumulativeWeight += row[candidate];
                    row[candidate] = cumulativeWeight / sum;
                }

                return row;
            }

            /// <summary>
            /// Computes half the smallest strictly positive distance.
            /// </summary>
            /// <param name="distances">The distances of one state to all other states.</param>
            /// <returns>
            /// Half the smallest positive distance, or half of double.MaxValue
            /// if there is no positive distance, as in the C++ reference.
            /// </returns>
            /// <remarks>
            /// Distances must be finite and non-negative. The self-distance is zero.
            /// The constructor caps the result at one quarter of the sampling interval.
            /// </remarks>
            private static double ComputeMeanDistance(double[] distances)
            {
                double meanDistance = double.MaxValue;

                foreach (double distance in distances)
                {
                    if (distance > 0.0 && distance < meanDistance)
                    {
                        meanDistance = distance;
                    }
                }

                return meanDistance / 2.0;
            }

            /// <summary>
            /// Normalizes a probability distribution in place so its entries sum to one.
            /// </summary>
            /// <param name="row">The non-negative, finite probabilities to normalize.</param>
            /// <remarks>
            /// The row must have a positive, finite sum. Like the C++ reference,
            /// this helper assumes that the caller supplies a valid distribution.
            /// </remarks>
            private static void Normalize(double[] row)
            {
                double sum = 0.0;

                foreach (double entry in row)
                {
                    sum += entry;
                }

                for (int i = 0; i < row.Length; ++i)
                {
                    row[i] /= sum;
                }
            }

            /// <summary>
            /// Constructs cumulative jump probabilities paired with their state indices.
            /// </summary>
            /// <param name="transitionTable">The normalized transition probability rows.</param>
            /// <returns>The jump table, with each retained row renormalized.</returns>
            /// <remarks>
            /// Entries below 0.01 are omitted. A row with no retained entries remains
            /// empty, matching the C++ reference; a consumer must handle that case.
            /// The input rows are not modified. Probabilities use ordinary doubles
            /// pending coordination of the shared model's Probability representation.
            /// </remarks>
            private static List<(double Probability, int Index)>[] CreateJumpTable(
                double[][] transitionTable)
            {
                var jumpTable =
                    new List<(double Probability, int Index)>[transitionTable.Length];

                for (int i = 0; i < transitionTable.Length; ++i)
                {
                    jumpTable[i] = new List<(double Probability, int Index)>();
                    double cumulativeProbability = 0.0;

                    for (int j = 0; j < transitionTable[i].Length; ++j)
                    {
                        if (transitionTable[i][j] < k_MinimumJumpProbability)
                        {
                            continue;
                        }

                        cumulativeProbability += transitionTable[i][j];
                        jumpTable[i].Add((cumulativeProbability, j));
                    }

                    for (int j = 0; j < jumpTable[i].Count; ++j)
                    {
                        var entry = jumpTable[i][j];
                        jumpTable[i][j] =
                            (entry.Probability / cumulativeProbability, entry.Index);
                    }
                }

                return jumpTable;
            }

            /// <summary>
            /// Marks the pending distance calculation between two association windows.
            /// </summary>
            /// <param name="reference">The first association window.</param>
            /// <param name="candidate">The second association window.</param>
            /// <returns>The average Euclidean distance between corresponding associations once implemented.</returns>
            /// <remarks>
            /// TODO (MPPFO-287): Replace calls to this placeholder with the shared
            /// distance method and remove this placeholder after integration.
            /// The distance calculation is intentionally not implemented in MPPFO-266.
            /// </remarks>
            /// <exception cref="NotImplementedException">
            /// The shared distance method is not yet integrated.
            /// </exception>
            private static double ComputeWindowDistancePlaceholder(
                Vector2[] reference, Vector2[] candidate)
            {
                throw new NotImplementedException(
                    "Requires the association window distance calculation from MPPFO-287.");
            }

            /// <summary>
            /// Samples a state from a cumulative probability distribution using binary search.
            /// </summary>
            /// <param name="row">The cumulative probability distribution.</param>
            /// <param name="draw">A uniform random value greater than or equal to zero and less than one.</param>
            /// <returns>The index of the sampled state.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The draw is outside the valid range.
            /// </exception>
            private static int Sample(double[] row, double draw)
            {
                if (!(draw >= 0 && draw < 1))
                {
                    throw new ArgumentOutOfRangeException(nameof(draw));
                }

                int first = 0;
                int last = row.Length - 1;

                while (first < last)
                {
                    int middle = first + (last - first) / 2;

                    if (draw < row[middle])
                    {
                        last = middle;
                    }
                    else
                    {
                        first = middle + 1;
                    }
                }

                return first;
            }
        }
    }
}
