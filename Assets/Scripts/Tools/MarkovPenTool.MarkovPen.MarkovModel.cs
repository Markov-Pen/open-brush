using System.Collections;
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

        /// @class MarkovChain
        /// @brief Represents a specific kind of Markov model, a Markov chain
        public class MarkovChain : MarkovModel
        {
            /// @brief Construct a MarkovChain instance
            /// 
            /// Trains a Markov Chain on an example mapping
            /// 
            /// @param exampleMapping The example mapping to train the Markov chain on.  
            public MarkovChain(MarkovPen.ExampleMapping exampleMapping) : base(exampleMapping) // Konstruktor-Aufruf der Elternklasse
            {
                // Initialization is handled by the base class (MarkovModel), so no further setup is required here.
            }

            /// @brief Generate a random successor state of the given one
            /// @param index Index of the current state
            /// @return Index of the random succesor state
            public int Jump(int index)
            {
                // Deterministic fallback reconstruction logic taken from MarkovPenTool.MarkovPen.SynthesisEngine.cs. 
                // The example style curve drawn by the user has a fixed number of sample points (e.g., Size() = 50), 
                // while the target path drawn in VR can be arbitrarily long.
                // Solution: Circular buffer (modulo arithmetic) that wraps around to index 0 after reaching the end. 
                // Prevents IndexOutOfRangeException (e.g., (49 + 1) % 50 = 0).
                return (index + 1) % Mapping.Size();
            }
        }
    }
}

