// Copyright 2026 Georgy Libov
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


using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TiltBrush
{
    /// <summary>
    /// Manages the 2D Markov Pen popup and drawing panel.
    /// </summary>
    public abstract class MarkovPenPopUpWindow : OptionsPopUpWindow
    {

        [Header("Drawing Tools")]
        [SerializeField] private RadioButton m_BasePathButton;
        [SerializeField] private RadioButton m_StyleCurveButton;
        [SerializeField] private BaseTool.ToolType m_BasePathTool;
        [SerializeField] private BaseTool.ToolType m_StyleCurveTool;




        private MarkovPenExampleBasePathTool m_BasePathToolInstance;
        private MarkovPenExampleStyleCurveTool m_StyleCurveToolInstance;
        private Color m_PointerColorBeforeMarkovDrawing = Color.white;
        private bool m_DrawingCleanupCompleted;

        /// <summary>
        /// Initializes the popup and activates the 2D Markov Pen mode.
        /// </summary>
        /// <param name="rParent">
        /// The parent GameObject of the popup.
        /// </param>
        /// <param name="sText">
        /// The text passed to the popup.
        /// </param>
        public override void Init(GameObject rParent, string sText)
        {
            base.Init(rParent, sText);

            m_BasePathToolInstance =
                SketchSurfacePanel.m_Instance
                    .GetComponentInChildren<MarkovPenExampleBasePathTool>(true);

            m_StyleCurveToolInstance =
                SketchSurfacePanel.m_Instance
                    .GetComponentInChildren<MarkovPenExampleStyleCurveTool>(true);


            if (PanelManager.m_Instance == null ||
                SketchControlsScript.m_Instance == null)
            {
                return;
            }


            m_BasePathButton.IsToggledOn = true;
            m_StyleCurveButton.IsToggledOn = false;
            m_PointerColorBeforeMarkovDrawing = PointerManager.m_Instance.PointerColor;

            m_BasePathToolInstance.ClearPathPoints();
            m_StyleCurveToolInstance.ClearPathPoints();

            ActivateTool(m_BasePathTool);
        }





        /// <summary>
        /// Activates the Markov pen base path tool.
        /// </summary>
        public void BasePathButton()
        {
            ActivateTool(m_BasePathTool);
        }

        /// <summary>
        /// Activates the Markov pen style curve tool.
        /// </summary>
        public void StyleCurveButton()
        {
            ActivateTool(m_StyleCurveTool);
        }

        /// <summary>
        /// Activates the specified Markov pen path tool.
        /// </summary>
        private void ActivateTool(BaseTool.ToolType toolType)
        {
            SketchSurfacePanel sketchSurfacePanel =
                SketchSurfacePanel.m_Instance;

            if (sketchSurfacePanel == null)
            {
                return;
            }


            m_BasePathToolInstance.FinishStrokeCapture();
            m_StyleCurveToolInstance.FinishStrokeCapture();

            sketchSurfacePanel.EnableSpecificTool(toolType);
        }






        /// <summary>
        /// Saves the current Markov Pen drawing and closes
        /// the drawing panel.
        /// </summary>
        /// <remarks>
        /// Backs up the current control point lists before
        /// finalizing the drawing.
        /// </remarks>
        public void SaveDrawing()
        {

            if (!IsDrawingFinished())
            {
                return;
            }

            CompleteDrawing(true);
        }

        /// <summary>
        /// Discards the current Markov Pen drawing and closes
        /// the drawing panel.
        /// </summary>
        /// <remarks>
        /// Restores the previously backed-up control point lists
        /// before closing the panel.
        /// </remarks>
        public void CloseDrawing()
        {
            CompleteDrawing(false);
        }


        private void OnDestroy()
        {
            CleanupDrawing();
        }
        private void CleanupDrawing()
        {
            if (m_DrawingCleanupCompleted)
            {
                return;
            }

            m_DrawingCleanupCompleted = true;

            m_BasePathToolInstance?.FinishStrokeCapture();
            m_StyleCurveToolInstance?.FinishStrokeCapture();

            m_BasePathToolInstance?.DeleteCapturedStrokes();
            m_StyleCurveToolInstance?.DeleteCapturedStrokes();

            if (PointerManager.m_Instance != null)
            {
                PointerManager.m_Instance.PointerColor =
                    m_PointerColorBeforeMarkovDrawing;
            }
        }
        /// <summary>
        /// Completes the current drawing operation and closes
        /// the Markov Pen drawing panel.
        /// </summary>
        /// <param name="save">
        /// True to save the current drawing, false to restore
        /// the previously backed-up control point lists.
        /// </param>
        private void CompleteDrawing(bool save)
        {
            MarkovPenDrawingPanel drawingPanel =
                MarkovPenDrawingPanel.Instance;


            drawingPanel.PrepareForClose();

            List<Vector3> baseCurvePoints =
                m_BasePathToolInstance.BasePathPoints
                    .Select(item => item.Position)
                    .ToList();

            List<Vector3> styleCurvePoints =
                m_StyleCurveToolInstance.StyleCurvePoints
                    .Select(item => item.Position)
                    .ToList();

            PanelManager.m_Instance.HidePanel(drawingPanel.Type);
            RequestClose(true);

            if (baseCurvePoints.Count == 0 ||
                styleCurvePoints.Count == 0)
            {
                return;
            }

            if (save)
            {
                MarkovPenTool.CreateMarkovPen(
                    baseCurvePoints,
                    styleCurvePoints);
            }
            SketchSurfacePanel.m_Instance?.EnableSpecificTool(
                BaseTool.ToolType.MarkovPenTool);
        }

        /// <summary>
        /// Checks whether both Markov pen paths are completed.
        /// </summary>
        private bool IsDrawingFinished()
        {
            bool basePathFinished =
                m_BasePathToolInstance != null &&
                m_BasePathToolInstance.IsPathFinished;

            bool styleCurveFinished =
                m_StyleCurveToolInstance != null &&
                m_StyleCurveToolInstance.IsPathFinished;
            Debug.Log($"basePathFinished: {basePathFinished}, styleCurveFinished: {styleCurveFinished}");
            Debug.Log($"BasePathPoints: {m_BasePathToolInstance?.BasePathPoints.Count}, StyleCurvePoints: {m_StyleCurveToolInstance?.StyleCurvePoints.Count}");
            if (!basePathFinished && !styleCurveFinished)
            {
                ShowError("Complete both the base path and the style curve.");
                return false;
            }

            if (!basePathFinished)
            {
                ShowError("The base path is not complete.");
                return false;
            }

            if (!styleCurveFinished)
            {
                ShowError("The style curve is not complete.");
                return false;
            }

            return true;
        }
        private void ShowError(string message)
        {
            Debug.LogWarning($"MarkovPen: {message}");

            OutputWindowScript.m_Instance?.CreateInfoCardAtController(
                InputManager.ControllerName.Brush,
                $"MarkovPen: {message}");
        }

    }
}
