using System;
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
            private const int k_WindowRadius = 2;

            /// <summary>
            /// Defines the total number of associations in a window.
            /// </summary>
            private const int k_WindowSize = 2 * k_WindowRadius + 1;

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
            /// <param name="exampleMapping">The example mapping used to learn transition probabilities.</param>
            /// <param name="randomness">The non-negative factor controlling the jump probability scale.</param>
            /// <exception cref="ArgumentNullException">
            /// The example mapping is null.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// The mapping is empty or has an invalid sampling interval.
            /// </exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The randomness factor is negative or not finite.
            /// </exception>
            public MarkovChain(ExampleMapping exampleMapping, double randomness = 1.0)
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

                if (!(randomness >= 0) || double.IsInfinity(randomness))
                {
                    throw new ArgumentOutOfRangeException(nameof(randomness));
                }

                double samplingInterval = exampleMapping.ComputeSamplingInterval();
                if (!(samplingInterval > 0) || double.IsInfinity(samplingInterval))
                {
                    throw new ArgumentException(
                        "The example mapping must have a positive sampling interval.",
                        nameof(exampleMapping));
                }

                var windows = new Vector2[count][];

                for (int state = 0; state < count; state++)
                {
                    windows[state] = BuildWindow(exampleMapping, state, count);
                }

                m_JumpTable = new double[count][];
                double meanDistanceCap = samplingInterval * k_MaxMeanDistanceFactor;

                for (int reference = 0; reference < count; reference++)
                {
                    m_JumpTable[reference] = BuildJumpRow(
                        windows, reference, meanDistanceCap, randomness);
                }
            }

            /// <summary>
            /// Finalizes the Markov chain.
            /// </summary>
            /// <remarks>
            /// Releases nothing, because the class holds no unmanaged resources.
            /// The finalizer mirrors the destructor of the Inkscape plugin.
            /// </remarks>
            ~MarkovChain()
            {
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
            /// Returns the normalized probability after pruning unlikely jumps.
            /// </summary>
            /// <param name="currentState">The index of the current state.</param>
            /// <param name="nextState">The index of the candidate next state.</param>
            /// <returns>The probability of transitioning to the candidate state.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// Either state index is outside the valid range.
            /// </exception>
            public double GetTransitionProbability(int currentState, int nextState)
            {
                if (nextState < 0 || nextState >= StateCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(nextState));
                }

                var row = GetTransitionRow(currentState);
                double previous = nextState == 0 ? 0 : row[nextState - 1];

                return row[nextState] - previous;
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

                window[k_WindowRadius] = new Vector2(
                    0, mapping.GetAssociation(center).y);

                // GetOffsets(0).x contains the seam step. Accumulating the signed steps
                // keeps the arc length continuous when a window crosses from end to start.
                int left = center;
                int right = center;
                float leftArc = 0;
                float rightArc = 0;

                for (int distance = 1; distance <= k_WindowRadius; distance++)
                {
                    leftArc -= mapping.GetOffsets(left).x;
                    left = left == 0 ? count - 1 : left - 1;

                    window[k_WindowRadius - distance] = new Vector2(
                        leftArc, mapping.GetAssociation(left).y);

                    right = (right + 1) % count;
                    rightArc += mapping.GetOffsets(right).x;

                    window[k_WindowRadius + distance] = new Vector2(
                        rightArc, mapping.GetAssociation(right).y);
                }

                return window;
            }

            /// <summary>
            /// Builds a cumulative probability distribution for a reference window.
            /// </summary>
            /// <param name="windows">The association windows in the example mapping.</param>
            /// <param name="reference">The index of the reference window.</param>
            /// <param name="meanDistanceCap">The maximum allowed mean distance.</param>
            /// <param name="randomness">The factor controlling the jump probability scale.</param>
            /// <returns>The normalized cumulative jump probabilities.</returns>
            private static double[] BuildJumpRow(
                Vector2[][] windows,
                int reference,
                double meanDistanceCap,
                double randomness)
            {
                var row = new double[windows.Length];
                double nearestPositiveDistance = double.PositiveInfinity;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    double distance = ComputeDistance(
                        windows[reference], windows[candidate]);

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

                double minimumWeight = totalWeight * k_MinimumJumpProbability;
                double retainedWeight = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    if (row[candidate] < minimumWeight)
                    {
                        row[candidate] = 0;
                    }

                    retainedWeight += row[candidate];
                }

                // If all jumps are below the threshold, use the original successor.
                if (retainedWeight == 0)
                {
                    row[reference] = 1;
                    retainedWeight = 1;
                }

                double cumulativeWeight = 0;

                for (int candidate = 0; candidate < row.Length; candidate++)
                {
                    cumulativeWeight += row[candidate];
                    row[candidate] = cumulativeWeight / retainedWeight;
                }

                return row;
            }

            /// <summary>
            /// Computes the mean distance between two association windows.
            /// </summary>
            /// <param name="firstWindow">The first association window.</param>
            /// <param name="secondWindow">The second association window.</param>
            /// <returns>The average Euclidean distance between corresponding associations.</returns>
            /// <remarks>
            /// Sums the Euclidean distances of corresponding associations
            /// and divides the sum by the window size.
            /// </remarks>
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

                if (firstWindow.Length == 0 || firstWindow.Length != secondWindow.Length)
                {
                    throw new ArgumentException(
                        "The windows must be non-empty and of equal size.",
                        nameof(secondWindow));
                }

                double sum = 0;

                for (int i = 0; i < firstWindow.Length; ++i)
                {
                    sum += (firstWindow[i] - secondWindow[i]).magnitude;
                }

                return sum / firstWindow.Length;
            }

            /// <summary>
            /// Shifts a copy of a window along the arc length axis to the position of another window.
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
