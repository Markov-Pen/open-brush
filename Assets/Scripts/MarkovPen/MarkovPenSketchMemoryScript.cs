using System.Collections.Generic;

namespace TiltBrush
{
    /// <summary>
    /// Captures and manages strokes created during Markov drawing.
    /// </summary>
    public class MarkovPenSketchMemoryScript
    {
        private readonly HashSet<Stroke>
            m_StrokesBeforeCapture = new();

        private readonly HashSet<Stroke>
            m_CapturedStrokes = new();

        private bool m_IsCaptureActive;

        /// <summary>
        /// Captures the current state of the sketch memory.
        /// </summary>
        public void BeginMarkovStrokeCapture()
        {
            if (m_IsCaptureActive)
            {
                return;
            }

            LinkedList<Stroke> memoryList = GetMemoryList();

            if (memoryList == null)
            {
                return;
            }

            m_StrokesBeforeCapture.Clear();

            foreach (Stroke stroke in memoryList)
            {
                if (stroke != null)
                {
                    m_StrokesBeforeCapture.Add(stroke);
                }
            }

            m_IsCaptureActive = true;
        }

        /// <summary>
        /// Stores newly created strokes without deleting them.
        /// </summary>
        public void EndMarkovStrokeCapture()
        {
            if (!m_IsCaptureActive)
            {
                return;
            }

            LinkedList<Stroke> memoryList = GetMemoryList();

            if (memoryList != null)
            {
                foreach (Stroke stroke in memoryList)
                {
                    if (stroke == null ||
                        m_StrokesBeforeCapture.Contains(stroke))
                    {
                        continue;
                    }

                    m_CapturedStrokes.Add(stroke);
                }
            }

            m_StrokesBeforeCapture.Clear();
            m_IsCaptureActive = false;
        }

        /// <summary>
        /// Deletes only the previously captured strokes.
        /// </summary>
        public void DeleteCapturedStrokes()
        {
            SketchMemoryScript sketchMemory =
                SketchMemoryScript.m_Instance;

            if (sketchMemory == null)
            {
                return;
            }

            foreach (Stroke stroke in m_CapturedStrokes)
            {
                if (stroke == null ||
                    !stroke.IsGeometryEnabled ||
                    stroke.m_NodeByTime.List != sketchMemory.GetMemoryList)
                {
                    continue;
                }

                sketchMemory.MemorizeDeleteSelection(stroke);
            }

            m_CapturedStrokes.Clear();
        }

        private LinkedList<Stroke> GetMemoryList()
        {
            return SketchMemoryScript.m_Instance != null
                ? SketchMemoryScript.m_Instance.GetMemoryList
                : null;
        }
    }
}
