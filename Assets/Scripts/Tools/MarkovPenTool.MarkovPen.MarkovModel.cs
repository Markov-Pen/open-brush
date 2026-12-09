using System;
using System.Collections.Generic;
using UnityEngine;

namespace TiltBrush
{
    public partial class MarkovPen
    {
        /// @class MarkovModel
        /// @brief Abstract base class for machine learning models used in the Markov Pen
        public abstract class MarkovModel
        {
            /// @brief The example mapping the model is trained on
            public MarkovPen.ExampleMapping Mapping { get; private set; }

            /// @brief Construct a Markov model from an example mapping.
            /// @param exampleMapping The mapping between base path and style curve the model is to be trained on.
            public MarkovModel(MarkovPen.ExampleMapping exampleMapping)
            {
                Mapping = exampleMapping;
            }
        }

        /// <summary>
        /// Learns transition probabilities from a repetitive example mapping.
        /// </summary>
        public class MarkovChain : MarkovModel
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
            /// Stores the distances between aligned association windows.
            /// </summary>
            private readonly double[][] m_DistanceTable;

            /// <summary>
            /// Stores the similarities between association windows.
            /// </summary>
            private readonly double[][] m_SimilarityTable;

            /// <summary>
            /// Stores normalized successor probabilities for each current state.
            /// </summary>
            private readonly double[][] m_TransitionTable;

            /// <summary>
            /// Stores sparse cumulative successor probabilities and original state indices.
            /// </summary>
            private readonly List<(double Probability, int Index)>[] m_JumpTable;

            /// <summary>
            /// Generates uniform random draws for successor selection.
            /// </summary>
            private readonly System.Random m_Random = new System.Random();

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
                : base(exampleMapping)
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

                // Retrieve all cyclic association windows before comparing them.
                var associationWindows = new Vector2[Mapping.Size()][];
                for (int state = 0; state < Mapping.Size(); ++state)
                {
                    associationWindows[state] = new Vector2[k_WindowSize];
                    Mapping.RetrieveAssociationWindow(state, associationWindows[state]);
                }

                // Compare every pair after aligning the candidate with the reference.
                m_DistanceTable = new double[Mapping.Size()][];
                for (int i = 0; i < Mapping.Size(); ++i)
                {
                    m_DistanceTable[i] = new double[Mapping.Size()];
                    for (int j = 0; j < Mapping.Size(); ++j)
                    {
                        Vector2[] shiftedWindow = Shift(associationWindows[j], associationWindows[i]);
                        m_DistanceTable[i][j] = ComputeDistance(associationWindows[i], shiftedWindow);
                    }
                }

                // Convert distances into similarities using a local distance scale.
                m_SimilarityTable = new double[Mapping.Size()][];
                for (int i = 0; i < Mapping.Size(); ++i)
                {
                    // Avoid noise when there is no repetition, as in the Inkscape implementation.
                    double meanDistance = Math.Min(ComputeMeanDistance(m_DistanceTable[i]),
                        k_MaxMeanDistanceFactor * samplingInterval);
                    double scale = randomness * meanDistance;
                    m_SimilarityTable[i] = new double[Mapping.Size()];
                    for (int j = 0; j < Mapping.Size(); ++j)
                    {
                        double distance = m_DistanceTable[i][j];
                        // At zero randomness (or an underflowed scale), only exact matches remain.
                        m_SimilarityTable[i][j] = distance == 0 ? 1.0
                            : scale == 0 ? 0.0 : Math.Exp(-distance / scale);
                    }
                }

                // Each row describes alternatives to the expected successor, not the current state.
                m_TransitionTable = new double[Mapping.Size()][];
                for (int i = 0; i < Mapping.Size(); ++i)
                {
                    int successor = (i + 1) % Mapping.Size();
                    // Clone the row so normalization does not change the similarity table.
                    m_TransitionTable[i] = (double[])m_SimilarityTable[successor].Clone();
                    Normalize(m_TransitionTable[i]);
                }

                m_JumpTable = CreateJumpTable(m_TransitionTable);
            }

            /// <summary>
            /// Finalizes the Markov chain.
            /// </summary>
            ~MarkovChain()
            {
                // Nothing to release, because the class holds no unmanaged resources.
            }

            /// <summary>
            /// Samples a random successor of the current state.
            /// </summary>
            /// <param name="index">The current state, or -1 before the first state.</param>
            /// <returns>The index of the sampled successor.</returns>
            /// <exception cref="ArgumentOutOfRangeException">The state index is invalid.</exception>
            public int Jump(int index)
            {
                return Jump(index, m_Random.NextDouble());
            }

            /// <summary>
            /// Selects a successor using the supplied uniform random draw.
            /// </summary>
            /// <param name="index">The current state, or -1 before the first state.</param>
            /// <param name="draw">A uniform random value in the range [0, 1).</param>
            /// <returns>The original index of the selected association.</returns>
            /// <exception cref="ArgumentOutOfRangeException">The index or draw is invalid.</exception>
            private int Jump(int index, double draw)
            {
                if (index < -1 || index >= m_JumpTable.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                if (draw < 0 || draw >= 1 || double.IsNaN(draw))
                {
                    throw new ArgumentOutOfRangeException(nameof(draw));
                }

                // The last row represents the transition into the initial example state.
                int rowIndex = index == -1 ? m_JumpTable.Length - 1 : index;
                var row = m_JumpTable[rowIndex];

                // Provisional policy: preserve the old implementation's deterministic successor
                // when every probability falls below the threshold (pending team confirmation).
                if (row.Count == 0)
                {
                    return (rowIndex + 1) % m_JumpTable.Length;
                }

                return Sample(row, draw);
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

        }
    }
}
