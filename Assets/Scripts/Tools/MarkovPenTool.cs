// Copyright 2020 The Open Brush Authors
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

namespace TiltBrush
{
    /// <summary>
    /// Drawing tool that synthesizes free-hand curve styles
    /// along arbitrary base paths.
    /// </summary>
    public class MarkovPenTool : FreePaintTool
    {
        /// <summary>
        /// The internal MarkovPen instance that handles
        /// training and synthesis.
        /// </summary>
        private static MarkovPen m_MarkovPen;

        /// <summary>
        /// The last pointer position and rotation to be
        /// returned when there is no more input.
        /// </summary>
        private Tuple<Vector3, Quaternion> m_LastPointer =
            new(Vector3.zero, Quaternion.identity);

        /// <summary>
        /// Activates or deactivates the Markov Pen tool.
        /// </summary>
        public override void EnableTool(bool isEnabled)
        {
            Debug.Log(
                $"[MarkovPenTool][EnableTool][Before] " +
                $"Enabled: {isEnabled}, " +
                $"Frame: {Time.frameCount}");

            base.EnableTool(isEnabled);

            Debug.Log(
                $"[MarkovPenTool][EnableTool][After] " +
                $"Enabled: {isEnabled}, " +
                $"ToolHidden: {m_ToolHidden}, " +
                $"EatInput: {m_EatInput}, " +
                $"MarkovPenExists: {m_MarkovPen != null}, " +
                $"Frame: {Time.frameCount}");
        }

        /// <summary>
        /// Shows or hides the tool's visual indicators.
        /// </summary>
        public override void HideTool(bool isHidden)
        {
            Debug.Log(
                $"[MarkovPenTool][HideTool] " +
                $"Hidden: {isHidden}, " +
                $"Frame: {Time.frameCount}");

            base.HideTool(isHidden);
            if (!isHidden)
            {
                PointerManager pointerManager =
                    PointerManager.m_Instance;

                if (pointerManager == null)
                {
                    return;
                }

                pointerManager.RequestPointerRendering(true);
                pointerManager.AllowPointerPreviewLine(true);
            }
        }

        /// <summary>
        /// Reads controller input and drives synthesis.
        /// </summary>
        public override void UpdateTool()
        {
            LogDrawingState("Before base.UpdateTool");

            if (m_MarkovPen == null)
            {
                Debug.LogWarning(
                    "[MarkovPenTool] MarkovPen instance is null.");

                base.UpdateTool();

                LogDrawingState("After base.UpdateTool - Fallback");

                return;
            }

            bool triggerDown = InputManager.Brush.GetCommandDown(
                InputManager.SketchCommands.Activate);

            Debug.Log(
                $"[MarkovPenTool][TriggerDown] " +
                $"TriggerDown: {triggerDown}, " +
                $"Frame: {Time.frameCount}");

            if (triggerDown)
            {
                Debug.Log(
                    $"[MarkovPenTool][NewLine] " +
                    $"Initializing new Markov line. " +
                    $"Frame: {Time.frameCount}");

                m_MarkovPen.NewLine();

                (Vector3, Quaternion) start =
                    base.GetPointerPosition();

                m_LastPointer = Tuple.Create(
                    start.Item1,
                    start.Item2);

                Debug.Log(
                    $"[MarkovPenTool][NewLine] " +
                    $"StartPosition: {start.Item1}, " +
                    $"StartRotation: {start.Item2}");
            }

            List<Tuple<Vector3, Quaternion>> pointers =
                m_MarkovPen.Stylize(base.GetPointerPosition());

            Debug.Log(
                $"[MarkovPenTool][Stylize] " +
                $"GeneratedPointers: {pointers.Count}, " +
                $"Frame: {Time.frameCount}");

            if (pointers.Count > 0)
            {
                m_LastPointer = pointers[0];
                pointers.RemoveAt(0);

                Debug.Log(
                    $"[MarkovPenTool][Stylize] " +
                    $"LastPointerPosition: {m_LastPointer.Item1}");
            }

            base.UpdateTool();

            LogDrawingState("After base.UpdateTool");

            PointerScript pointer =
                PointerManager.m_Instance.MainPointer;

            if (pointer == null)
            {
                Debug.LogWarning(
                    "[MarkovPenTool] MainPointer is null.");
            }

            Debug.Log(
                $"[MarkovPenTool][Pointer] " +
                $"RemainingPointers: {pointers.Count}, " +
                $"IsCreatingStroke: " +
                $"{(pointer != null && pointer.IsCreatingStroke())}, " +
                $"Frame: {Time.frameCount}");

            while (pointers.Count > 0)
            {
                m_LastPointer = pointers[0];

                PointerManager.m_Instance.SetPointerTransform(
                    InputManager.ControllerName.Brush,
                    m_LastPointer.Item1,
                    m_LastPointer.Item2);

                if (pointer != null && pointer.IsCreatingStroke())
                {
                    Debug.Log(
                        $"[MarkovPenTool][UpdateLine] " +
                        $"Updating stroke geometry. " +
                        $"Position: {m_LastPointer.Item1}, " +
                        $"Frame: {Time.frameCount}");

                    pointer.UpdateLineFromObject();
                }

                pointers.RemoveAt(0);
            }

            LogDrawingState("End of UpdateTool");
        }

        /// <summary>
        /// Retrieves the world-space position and rotation
        /// for the brush pointer.
        /// </summary>
        protected override (Vector3, Quaternion) GetPointerPosition()
        {
            if (m_MarkovPen == null)
            {
                return base.GetPointerPosition();
            }

            return (
                m_LastPointer.Item1,
                m_LastPointer.Item2);
        }

        /// <summary>
        /// Creates a new Markov Pen.
        /// </summary>
        public static void CreateMarkovPen(
            List<Vector3> basePath,
            List<Vector3> styleCurve)
        {
            Debug.Log(
                $"[MarkovPenTool][CreateMarkovPen][Before] " +
                $"BasePathPoints: {basePath?.Count}, " +
                $"StyleCurvePoints: {styleCurve?.Count}, " +
                $"Frame: {Time.frameCount}");

            m_MarkovPen = new MarkovPen(basePath, styleCurve);

            Debug.Log(
                $"[MarkovPenTool][CreateMarkovPen][After] " +
                $"MarkovPenExists: {m_MarkovPen != null}, " +
                $"Frame: {Time.frameCount}");
        }

        /// <summary>
        /// Logs the current drawing and pointer state.
        /// Used for debugging only.
        /// </summary>
        private void LogDrawingState(string context)
        {
            PointerManager pointerManager =
                PointerManager.m_Instance;

            Debug.Log(
                $"[MarkovPenTool][{context}] " +
                $"Trigger: {m_brushTrigger}, " +
                $"TriggerRatio: {m_brushTriggerRatio}, " +
                $"EatInput: {m_EatInput}, " +
                $"ToolHidden: {m_ToolHidden}, " +
                $"CreatingStroke: " +
                $"{pointerManager?.IsMainPointerCreatingStroke()}, " +
                $"StraightEdge: {pointerManager?.StraightEdgeModeEnabled}, " +
                $"MarkovPenExists: {m_MarkovPen != null}, " +
                $"CurrentTool: " +
                $"{SketchSurfacePanel.m_Instance?.GetCurrentToolType()}, " +
                $"Frame: {Time.frameCount}");
        }
    }
}
