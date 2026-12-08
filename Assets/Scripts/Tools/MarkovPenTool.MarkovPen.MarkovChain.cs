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
            /// Mapping does not yet guarantee five stored associations: its sample
            /// count uses the unadjusted interval and it removes the final cyclic
            /// association.
            /// </remarks>
            /// <exception cref="ArgumentNullException">
            /// The example mapping is null.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// The mapping contains fewer than five associations or has a non-positive
            /// or non-finite sampling interval.
            /// </exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The randomness factor is negative or not finite.
            /// </exception>
            public MarkovChain(ExampleMapping exampleMapping, double randomness = 0.5)
            {
                if (exampleMapping == null)
                {
                    throw new ArgumentNullException(nameof(exampleMapping));
                }

                if (randomness < 0 || double.IsNaN(randomness) || double.IsInfinity(randomness))
                {
                    throw new ArgumentOutOfRangeException(nameof(randomness));
                }

                // Temporary guard until ExampleMapping guarantees five stored associations.
                if (exampleMapping.Size() < k_WindowSize)
                {
                    throw new ArgumentException(
                        "The example mapping must contain at least five associations.",
                        nameof(exampleMapping));
                }

                double samplingInterval = exampleMapping.ComputeSamplingInterval();
                if (samplingInterval <= 0 || double.IsNaN(samplingInterval) ||
                    double.IsInfinity(samplingInterval))
                {
                    throw new ArgumentException(
                        "The example mapping must have a positive, finite sampling interval.",
                        nameof(exampleMapping));
                }

                var associationWindows = new Vector2[exampleMapping.Size()][];

                for (int state = 0; state < exampleMapping.Size(); state++)
                {
                    associationWindows[state] = BuildWindow(exampleMapping, state);
                }

                m_JumpTable = new double[exampleMapping.Size()][];
                double meanDistanceCap = samplingInterval * k_MaxMeanDistanceFactor;

                for (int reference = 0; reference < exampleMapping.Size(); reference++)
                {
                    m_JumpTable[reference] = BuildJumpRow(
                        associationWindows, reference, meanDistanceCap, randomness);
                }
            }

            /// <summary>
            /// Finalizes the Markov chain.
            /// </summary>
            ~MarkovChain()
            {
                // Nothing to release, because the class holds no unmanaged resources.
                // Mirrors the destructor of the Inkscape plugin.
            }

            /// <summary>
            /// Gets the number of states in the Markov chain.
            /// </summary>
            public int StateCount => m_JumpTable.Length;

            /// <summary>
            /// Samples an initial state from the first example window.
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
            /// Samples the next state from the current state.
            /// </summary>
            /// <param name="currentState">The index of the current association in the example.</param>
            /// <param name="draw">A uniform random value greater than or equal to zero and less than one.</param>
            /// <returns>The index of the sampled next state.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The current state or draw is outside the valid range.
            /// </exception>
            public int Jump(int currentState, double draw)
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
            /// <returns>The window of relative arc lengths and offsets.</returns>
            private static Vector2[] BuildWindow(
                ExampleMapping mapping, int center)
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
                    left = left == 0 ? mapping.Size() - 1 : left - 1;

                    window[k_WindowHalfWidth - distance] = new Vector2(
                        leftArc, mapping.GetAssociation(left).y);

                    right = (right + 1) % mapping.Size();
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
            /// <param name="randomness">The factor controlling how closely the result follows the example.</param>
            /// <returns>The normalized cumulative jump probabilities.</returns>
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
                    double distance = ComputeDistance(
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

                double similaritySum = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    double distance = row[candidate];

                    double similarity = distance == 0
                        ? 1
                        : (randomness == 0 || meanDistance == 0
                            ? 0
                            : Math.Exp(-distance / (randomness * meanDistance)));

                    row[candidate] = similarity;
                    similaritySum += similarity;
                }

                // Pending constructor integration: this is equivalent to comparing
                // normalized probabilities with 0.01. CreateJumpTable below follows
                // the separate normalization and pruning stages of MPPFO-266.
                double minimumSimilarity = similaritySum * k_MinimumJumpProbability;
                double sum = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    if (row[candidate] < minimumSimilarity)
                    {
                        row[candidate] = 0;
                    }

                    sum += row[candidate];
                }

                // If pruning removes every probability, retain the original state.
                if (sum == 0)
                {
                    row[reference] = 1;
                    sum = 1;
                }

                double cumulativeProbability = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    cumulativeProbability += row[candidate];
                    row[candidate] = cumulativeProbability / sum;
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
            /// <returns>Rows sorted by descending probability with cumulative values.</returns>
            /// <remarks>
            /// Entries below 0.01 are omitted. A row with no retained entries remains
            /// empty, matching the C++ reference; a consumer must handle that case.
            /// Equal probabilities retain ascending state-index order. Input rows are
            /// not modified. Ordinary doubles are provisional until the shared
            /// Probability representation is agreed.
            /// </remarks>
            private static List<(double Probability, int Index)>[] CreateJumpTable(
                double[][] transitionTable)
            {
                var jumpTable =
                    new List<(double Probability, int Index)>[transitionTable.Length];

                for (int i = 0; i < transitionTable.Length; ++i)
                {
                    jumpTable[i] = new List<(double Probability, int Index)>();
                    for (int j = 0; j < transitionTable[i].Length; ++j)
                    {
                        if (transitionTable[i][j] >= k_MinimumJumpProbability)
                        {
                            jumpTable[i].Add((transitionTable[i][j], j));
                        }
                    }

                    // Sort probabilities before accumulating them; preserve original indices.
                    jumpTable[i].Sort((left, right) =>
                    {
                        int order = right.Probability.CompareTo(left.Probability);
                        return order != 0 ? order : left.Index.CompareTo(right.Index);
                    });

                    double sum = 0.0;
                    foreach (var entry in jumpTable[i])
                    {
                        sum += entry.Probability;
                    }

                    double cumulativeProbability = 0.0;
                    for (int j = 0; j < jumpTable[i].Count; ++j)
                    {
                        var entry = jumpTable[i][j];
                        cumulativeProbability += entry.Probability;
                        jumpTable[i][j] = (cumulativeProbability / sum, entry.Index);
                    }
                }

                return jumpTable;
            }

            /// <summary>
            /// Samples a state from a sparse cumulative jump row by linear search.
            /// </summary>
            /// <param name="row">The sorted cumulative probabilities and original state indices.</param>
            /// <param name="draw">A uniform random value in the range [0, 1).</param>
            /// <returns>The selected original state index.</returns>
            /// <exception cref="ArgumentOutOfRangeException">The draw is outside [0, 1).</exception>
            private static int Sample(List<(double Probability, int Index)> row, double draw)
            {
                if (draw < 0 || draw >= 1 || double.IsNaN(draw))
                {
                    throw new ArgumentOutOfRangeException(nameof(draw));
                }

                foreach (var entry in row)
                {
                    if (draw < entry.Probability)
                    {
                        return entry.Index;
                    }
                }

                return row[row.Count - 1].Index;
            }

            /// <summary>
            /// Computes the mean distance between two association windows.
            /// </summary>
            /// <param name="firstWindow">The first association window.</param>
            /// <param name="secondWindow">The second association window.</param>
            /// <returns>The mean distance between corresponding associations.</returns>
            /// <exception cref="ArgumentNullException">
            /// A window is null.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// The windows are empty or differ in size.
            /// </exception>
            private static double ComputeDistance(Vector2[] firstWindow, Vector2[] secondWindow)
            {
                if (firstWindow == null)
                {
                    throw new ArgumentNullException(nameof(firstWindow));
                }

                if (secondWindow == null)
                {
                    throw new ArgumentNullException(nameof(secondWindow));
                }

                if (firstWindow.Length == 0)
                {
                    throw new ArgumentException("The windows must not be empty.", nameof(firstWindow));
                }

                if (firstWindow.Length != secondWindow.Length)
                {
                    throw new ArgumentException(
                        "The windows must be of equal size.", nameof(secondWindow));
                }

                double sum = 0;

                for (int i = 0; i < firstWindow.Length; ++i)
                {
                    sum += Vector2.Distance(firstWindow[i], secondWindow[i]);
                }

                return sum / firstWindow.Length;
            }

            /// <summary>
            /// Shifts a copy of a window in arc length so that it aligns with another window.
            /// </summary>
            /// <param name="sourceWindow">The window to be shifted.</param>
            /// <param name="targetWindow">The window whose center arc length is matched.</param>
            /// <returns>The shifted copy of the source window.</returns>
            /// <remarks>
            /// Moves the copy so that its center has the same arc length
            /// as the center of the target window. Only the arc length changes,
            /// the source window stays unchanged.
            /// </remarks>
            /// <exception cref="ArgumentNullException">
            /// A window is null.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// A window is empty.
            /// </exception>
            public static Vector2[] Shift(Vector2[] sourceWindow, Vector2[] targetWindow)
            {
                if (sourceWindow == null)
                {
                    throw new ArgumentNullException(nameof(sourceWindow));
                }

                if (targetWindow == null)
                {
                    throw new ArgumentNullException(nameof(targetWindow));
                }

                if (sourceWindow.Length == 0 || targetWindow.Length == 0)
                {
                    throw new ArgumentException("The windows must not be empty.");
                }

                float offset =
                    targetWindow[targetWindow.Length / 2].x -
                    sourceWindow[sourceWindow.Length / 2].x;

                var shiftedWindow = new Vector2[sourceWindow.Length];

                for (int i = 0; i < sourceWindow.Length; ++i)
                {
                    Vector2 association = sourceWindow[i];
                    association.x += offset;
                    shiftedWindow[i] = association;
                }

                return shiftedWindow;
            }

            /// <summary>
            /// Samples a state by linearly searching a cumulative probability distribution.
            /// </summary>
            /// <param name="row">The cumulative probability distribution.</param>
            /// <param name="draw">A uniform random value greater than or equal to zero and less than one.</param>
            /// <returns>The index of the sampled state.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The draw is outside the valid range.
            /// </exception>
            private static int Sample(double[] row, double draw)
            {
                if (draw < 0 || draw >= 1 || double.IsNaN(draw))
                {
                    throw new ArgumentOutOfRangeException(nameof(draw));
                }

                for (int i = 0; i < row.Length; ++i)
                {
                    if (draw < row[i])
                    {
                        return i;
                    }
                }

                return row.Length - 1;
            }
        }
    }
}
