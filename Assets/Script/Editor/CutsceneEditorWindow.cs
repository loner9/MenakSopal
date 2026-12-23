using System.Collections.Generic;
using MenakSopal.Cutscenes;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Custom editor window for creating and editing cutscenes.
/// Provides a visual interface for building cutscene sequences.
/// </summary>
public class CutsceneEditorWindow : EditorWindow
{
    // Data
    private List<CutsceneData> allCutscenes = new List<CutsceneData>();
    private CutsceneData selectedCutscene;
    private int selectedStepIndex = -1;

    // UI State
    private Vector2 listScroll;
    private Vector2 stepsScroll;
    private Vector2 detailsScroll;
    private string searchFilter = "";
    private bool isDirty = false;

    // Drag-and-drop & layout cache
    private bool isPointerDownOnCard;
    private bool isDraggingStep;
    private int dragSourceIndex = -1;
    private int dragTargetGap = -1;
    private int activeDragControlID;
    private Vector2 pointerDownPos;
    private readonly List<Rect> stepCardRects = new List<Rect>();
    private float stepsScrollViewHeight = 300f;

    // Styles
    private GUIStyle headerStyle;
    private GUIStyle stepStyle;
    private GUIStyle selectedStepStyle;
    private GUIStyle stepTitleStyle;
    private GUIStyle insertPillStyle;
    private Texture2D selectedBgTex;
    private bool stylesInitialized = false;

    // Step type colors for visual distinction
    private static readonly Dictionary<string, Color> stepTypeColors = new Dictionary<string, Color>
    {
        { "Dialogue", new Color(0.3f, 0.6f, 0.9f, 0.3f) },     // Blue
        { "Player", new Color(0.3f, 0.9f, 0.3f, 0.3f) },       // Green
        { "NPC", new Color(0.9f, 0.6f, 0.3f, 0.3f) },          // Orange
        { "Camera", new Color(0.9f, 0.3f, 0.6f, 0.3f) },       // Pink
        { "GameState", new Color(0.6f, 0.3f, 0.9f, 0.3f) },    // Purple
        { "Time", new Color(0.9f, 0.9f, 0.3f, 0.3f) },         // Yellow
        { "Audio", new Color(0.3f, 0.9f, 0.9f, 0.3f) },        // Cyan
        { "Scene", new Color(0.6f, 0.6f, 0.6f, 0.3f) },        // Gray
        { "Flow", new Color(0.9f, 0.9f, 0.9f, 0.3f) },         // White
        { "GameObject", new Color(0.5f, 0.8f, 0.6f, 0.3f) },   // Teal-green
        { "Custom", new Color(0.9f, 0.5f, 0.8f, 0.3f) },       // Magenta
        { "Default", new Color(0.5f, 0.5f, 0.5f, 0.3f) }       // Default
    };

    [MenuItem("Window/Story Tools/Cutscene Editor")]
    public static void ShowWindow()
    {
        var window = GetWindow<CutsceneEditorWindow>("Cutscene Editor");
        window.minSize = new Vector2(1000, 600);
        window.Show();
    }

    private void OnEnable()
    {
        wantsMouseMove = true;
        Undo.undoRedoPerformed += OnUndoRedo;
        RefreshCutsceneList();
    }

    private void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndoRedo;
        if (selectedBgTex != null)
        {
            DestroyImmediate(selectedBgTex);
            selectedBgTex = null;
        }
        stylesInitialized = false;
    }

    private void OnFocus()
    {
        RefreshCutsceneList();
    }

    private void OnUndoRedo()
    {
        CancelDrag();
        int count = selectedCutscene?.steps?.Count ?? 0;
        if (count == 0)
            selectedStepIndex = -1;
        else if (selectedStepIndex >= count)
            selectedStepIndex = count - 1;
        Repaint();
    }

    private void InitStyles()
    {
        if (stylesInitialized && selectedBgTex != null) return;

        if (selectedBgTex != null)
            DestroyImmediate(selectedBgTex);

        selectedBgTex = MakeTex(2, 2, new Color(0.3f, 0.5f, 0.8f, 0.4f));

        headerStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 14,
            margin = new RectOffset(5, 5, 10, 5)
        };

        stepStyle = new GUIStyle(EditorStyles.helpBox)
        {
            padding = new RectOffset(8, 8, 6, 6),
            margin = new RectOffset(0, 0, 0, 0)
        };

        selectedStepStyle = new GUIStyle(stepStyle)
        {
            normal = { background = selectedBgTex }
        };

        stepTitleStyle = new GUIStyle(EditorStyles.boldLabel)
        {
            clipping = TextClipping.Clip
        };

        insertPillStyle = new GUIStyle(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white },
            padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };

        stylesInitialized = true;
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        Color[] pix = new Color[width * height];
        for (int i = 0; i < pix.Length; i++)
            pix[i] = col;
        Texture2D result = new Texture2D(width, height)
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        result.SetPixels(pix);
        result.Apply();
        return result;
    }

    private void OnGUI()
    {
        InitStyles();

        // Toolbar
        DrawToolbar();

        EditorGUILayout.BeginHorizontal();

        // Left panel - Cutscene list
        EditorGUILayout.BeginVertical(GUILayout.Width(200));
        DrawCutsceneListPanel();
        EditorGUILayout.EndVertical();

        // Divider
        GUILayout.Box("", GUILayout.ExpandHeight(true), GUILayout.Width(2));

        // Middle panel - Steps list
        EditorGUILayout.BeginVertical(GUILayout.Width(385));
        DrawStepsPanel();
        EditorGUILayout.EndVertical();

        // Divider
        GUILayout.Box("", GUILayout.ExpandHeight(true), GUILayout.Width(2));

        // Right panel - Step details
        EditorGUILayout.BeginVertical();
        DrawStepDetailsPanel();
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();

        if (Event.current.type == EventType.MouseMove)
        {
            Repaint();
        }
    }

    #region Toolbar

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        // Search
        GUILayout.Label("Search:", GUILayout.Width(50));
        searchFilter = EditorGUILayout.TextField(searchFilter, EditorStyles.toolbarSearchField, GUILayout.Width(150));

        GUILayout.FlexibleSpace();

        // Stats
        GUILayout.Label($"Cutscenes: {allCutscenes.Count}", GUILayout.Width(100));

        if (GUILayout.Button("+ New Cutscene", EditorStyles.toolbarButton, GUILayout.Width(100)))
        {
            CreateNewCutscene();
        }

        if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
        {
            RefreshCutsceneList();
        }

        GUI.enabled = isDirty;
        if (GUILayout.Button("Save All", EditorStyles.toolbarButton, GUILayout.Width(60)))
        {
            SaveAllChanges();
        }
        GUI.enabled = true;

        EditorGUILayout.EndHorizontal();
    }

    #endregion

    #region Cutscene List Panel

    private void DrawCutsceneListPanel()
    {
        EditorGUILayout.LabelField("Cutscenes", headerStyle);

        listScroll = EditorGUILayout.BeginScrollView(listScroll);

        foreach (var cutscene in allCutscenes)
        {
            if (cutscene == null) continue;

            if (!string.IsNullOrEmpty(searchFilter) &&
                !cutscene.cutsceneID.ToLower().Contains(searchFilter.ToLower()))
                continue;

            bool isSelected = selectedCutscene == cutscene;

            EditorGUILayout.BeginHorizontal(isSelected ? selectedStepStyle : GUIStyle.none);

            int stepCount = cutscene.steps?.Count ?? 0;
            string label = $"{cutscene.cutsceneID} ({stepCount})";

            if (GUILayout.Button(label, EditorStyles.label))
            {
                SelectCutscene(cutscene);
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
    }

    #endregion

    #region Steps Panel

    private void DrawStepsPanel()
    {
        if (selectedCutscene == null)
        {
            EditorGUILayout.HelpBox("Select a cutscene to view steps", MessageType.Info);
            return;
        }

        int dragControlID = GUIUtility.GetControlID(FocusType.Passive);
        activeDragControlID = dragControlID;

        HandleStepsKeyboardShortcuts();

        EditorGUILayout.LabelField($"{selectedCutscene.cutsceneID} - Steps", headerStyle);

        // Cutscene settings
        if (Event.current.type != EventType.Repaint &&
            Event.current.type != EventType.Layout &&
            Event.current.type != EventType.MouseMove)
        {
            Undo.RecordObject(selectedCutscene, "Edit Cutscene Settings");
        }

        EditorGUI.BeginChangeCheck();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        selectedCutscene.cutsceneID = EditorGUILayout.TextField("ID", selectedCutscene.cutsceneID);
        selectedCutscene.description = EditorGUILayout.TextField("Description", selectedCutscene.description);
        selectedCutscene.triggerFlag = EditorGUILayout.TextField("Trigger Flag", selectedCutscene.triggerFlag);

        EditorGUILayout.BeginHorizontal();
        selectedCutscene.canSkip = EditorGUILayout.Toggle("Can Skip", selectedCutscene.canSkip);
        selectedCutscene.pauseGameTime = EditorGUILayout.Toggle("Pause Time", selectedCutscene.pauseGameTime);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();

        if (EditorGUI.EndChangeCheck())
        {
            isDirty = true;
            EditorUtility.SetDirty(selectedCutscene);
        }

        EditorGUILayout.Space(5);

        int stepCount = selectedCutscene.steps?.Count ?? 0;

        // Steps header row
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Steps ({stepCount})", EditorStyles.boldLabel, GUILayout.Width(100));
        GUILayout.FlexibleSpace();
        GUILayout.Label("Drag to reorder • Click gaps to insert", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();

        // Deferred action state so steps are never mutated inside the GUILayout loop
        int pendingInsertMenuIndex = -1;
        int pendingDuplicateIndex = -1;
        int pendingDeleteIndex = -1;
        int pendingContextMenuIndex = -1;
        int pendingMoveFrom = -1;
        int pendingMoveToGap = -1;

        stepsScroll = EditorGUILayout.BeginScrollView(stepsScroll);

        if (Event.current.type == EventType.Repaint)
        {
            stepCardRects.Clear();
        }

        if (selectedCutscene.steps == null || selectedCutscene.steps.Count == 0)
        {
            EditorGUILayout.HelpBox("No steps yet. Use '+ Add at End' below to begin.", MessageType.Info);
        }
        else
        {
            DrawInsertGap(0, ref pendingInsertMenuIndex);
            for (int i = 0; i < selectedCutscene.steps.Count; i++)
            {
                DrawStepCard(
                    i,
                    dragControlID,
                    ref pendingInsertMenuIndex,
                    ref pendingDuplicateIndex,
                    ref pendingDeleteIndex,
                    ref pendingContextMenuIndex
                );
                DrawInsertGap(i + 1, ref pendingInsertMenuIndex);
            }
        }

        HandleStepDragAndDrop(dragControlID, ref pendingMoveFrom, ref pendingMoveToGap);

        EditorGUILayout.EndScrollView();

        if (Event.current.type == EventType.Repaint)
        {
            stepsScrollViewHeight = GUILayoutUtility.GetLastRect().height;
        }

        // Process deferred actions after EndScrollView()
        if (pendingMoveFrom != -1) ReorderStepToGap(pendingMoveFrom, pendingMoveToGap);
        if (pendingDuplicateIndex != -1) DuplicateStep(pendingDuplicateIndex);
        if (pendingDeleteIndex != -1) DeleteStep(pendingDeleteIndex);
        if (pendingInsertMenuIndex != -1) ShowInsertStepMenu(pendingInsertMenuIndex);
        if (pendingContextMenuIndex != -1) ShowStepContextMenu(pendingContextMenuIndex);

        // Bottom add/insert bar
        int currentCount = selectedCutscene.steps?.Count ?? 0;
        EditorGUILayout.BeginHorizontal();

        if (selectedStepIndex >= 0 && selectedStepIndex < currentCount)
        {
            if (GUILayout.Button($"+ Insert After #{selectedStepIndex + 1} ▾"))
            {
                ShowInsertStepMenu(selectedStepIndex + 1);
            }
        }

        if (GUILayout.Button("+ Add at End ▾"))
        {
            ShowInsertStepMenu(currentCount);
        }

        EditorGUILayout.EndHorizontal();
    }

    private void HandleStepsKeyboardShortcuts()
    {
        if (selectedCutscene == null || selectedCutscene.steps == null || EditorGUIUtility.editingTextField)
            return;

        Event evt = Event.current;
        if (evt.type != EventType.KeyDown)
            return;

        int count = selectedCutscene.steps.Count;

        if (evt.keyCode == KeyCode.Escape && isDraggingStep)
        {
            CancelDrag();
            evt.Use();
            Repaint();
            return;
        }

        if (count == 0)
            return;

        if (evt.keyCode == KeyCode.UpArrow)
        {
            if (evt.alt)
            {
                if (selectedStepIndex >= 0 && selectedStepIndex < count)
                    MoveStep(selectedStepIndex, -1);
            }
            else
            {
                int next = selectedStepIndex < 0 ? count - 1 : Mathf.Clamp(selectedStepIndex - 1, 0, count - 1);
                SelectStep(next);
            }
            evt.Use();
            Repaint();
        }
        else if (evt.keyCode == KeyCode.DownArrow)
        {
            if (evt.alt)
            {
                if (selectedStepIndex >= 0 && selectedStepIndex < count)
                    MoveStep(selectedStepIndex, 1);
            }
            else
            {
                int next = selectedStepIndex < 0 ? 0 : Mathf.Clamp(selectedStepIndex + 1, 0, count - 1);
                SelectStep(next);
            }
            evt.Use();
            Repaint();
        }
        else if (evt.keyCode == KeyCode.D && (evt.control || evt.command))
        {
            if (selectedStepIndex >= 0 && selectedStepIndex < count)
            {
                DuplicateStep(selectedStepIndex);
                evt.Use();
            }
        }
        else if (evt.keyCode == KeyCode.Delete || evt.keyCode == KeyCode.Backspace)
        {
            if (selectedStepIndex >= 0 && selectedStepIndex < count)
            {
                DeleteStep(selectedStepIndex);
                evt.Use();
            }
        }
    }

    private void DrawInsertGap(int insertIndex, ref int pendingInsertMenuIndex)
    {
        Rect slotRect = GUILayoutUtility.GetRect(0f, 12f, GUILayout.ExpandWidth(true));

        if (isDraggingStep)
            return;

        Event evt = Event.current;
        if (!slotRect.Contains(evt.mousePosition))
            return;

        EditorGUIUtility.AddCursorRect(slotRect, MouseCursor.Link);

        if (evt.type == EventType.Repaint)
        {
            Color lineColor = new Color(0.28f, 0.78f, 0.45f, 0.95f);
            float midY = slotRect.y + slotRect.height * 0.5f;
            EditorGUI.DrawRect(new Rect(slotRect.x + 4f, midY - 1f, slotRect.width - 8f, 2f), lineColor);

            float pillWidth = 86f;
            float pillHeight = 14f;
            Rect pillRect = new Rect(
                slotRect.x + (slotRect.width - pillWidth) * 0.5f,
                midY - pillHeight * 0.5f,
                pillWidth,
                pillHeight
            );
            EditorGUI.DrawRect(pillRect, new Color(0.20f, 0.62f, 0.35f, 1f));
            GUI.Label(pillRect, "+ Insert Here", insertPillStyle);
        }
        else if (evt.type == EventType.MouseDown && evt.button == 0)
        {
            pendingInsertMenuIndex = insertIndex;
            evt.Use();
        }
    }

    private void DrawStepCard(
        int index,
        int dragControlID,
        ref int pendingInsertMenuIndex,
        ref int pendingDuplicateIndex,
        ref int pendingDeleteIndex,
        ref int pendingContextMenuIndex)
    {
        var step = selectedCutscene.steps[index];
        bool isSelected = selectedStepIndex == index;

        EditorGUILayout.BeginVertical(isSelected ? selectedStepStyle : stepStyle);

        // Top row
        EditorGUILayout.BeginHorizontal();

        // Clearance for the 4px left category accent bar
        GUILayout.Space(5);

        // Drag grip handle
        Rect handleRect = GUILayoutUtility.GetRect(14f, 18f, GUILayout.Width(14f), GUILayout.Height(18f));
        if (Event.current.type == EventType.Repaint)
        {
            Color gripColor = new Color(0.65f, 0.65f, 0.65f, 0.9f);
            EditorGUI.DrawRect(new Rect(handleRect.x + 2f, handleRect.y + 5f, 10f, 1f), gripColor);
            EditorGUI.DrawRect(new Rect(handleRect.x + 2f, handleRect.y + 9f, 10f, 1f), gripColor);
            EditorGUI.DrawRect(new Rect(handleRect.x + 2f, handleRect.y + 13f, 10f, 1f), gripColor);
        }
        EditorGUIUtility.AddCursorRect(handleRect, MouseCursor.Pan);

        // Step number & icon
        GUILayout.Label($"{index + 1}.", EditorStyles.miniBoldLabel, GUILayout.Width(24));
        GUILayout.Label(GetStepTypeIcon(step.type), GUILayout.Width(20));

        // Title
        string title = !string.IsNullOrEmpty(step.stepName)
            ? $"{step.stepName} ({step.type})"
            : step.type.ToString();
        GUILayout.Label(title, stepTitleStyle, GUILayout.ExpandWidth(true), GUILayout.MinWidth(60));

        // Compact right-side action buttons (drawn before card-click detection so buttons consume clicks first)
        if (GUILayout.Button(new GUIContent("+", "Insert step below"), EditorStyles.miniButtonLeft, GUILayout.Width(22)))
        {
            pendingInsertMenuIndex = index + 1;
        }
        if (GUILayout.Button(new GUIContent("D", "Duplicate step (Ctrl+D)"), EditorStyles.miniButtonMid, GUILayout.Width(22)))
        {
            pendingDuplicateIndex = index;
        }
        if (GUILayout.Button(new GUIContent("×", "Delete step (Del)"), EditorStyles.miniButtonRight, GUILayout.Width(22)))
        {
            pendingDeleteIndex = index;
        }

        EditorGUILayout.EndHorizontal();

        // Preview / metadata second row
        string summary = BuildStepSummaryText(step);
        if (!string.IsNullOrEmpty(summary))
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(22);
            EditorGUILayout.LabelField(summary, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndVertical();

        Rect finalRect = GUILayoutUtility.GetLastRect();
        Event evt = Event.current;

        if (evt.type == EventType.Repaint)
        {
            stepCardRects.Add(finalRect);

            Color barColor = GetStepTypeColor(step.type);
            barColor.a = 0.95f;
            EditorGUI.DrawRect(new Rect(finalRect.x + 1f, finalRect.y + 1f, 4f, finalRect.height - 2f), barColor);

            if (!isSelected && !isDraggingStep && finalRect.Contains(evt.mousePosition))
            {
                EditorGUI.DrawRect(finalRect, new Color(1f, 1f, 1f, 0.05f));
            }
        }

        // Card click & context menu handling after EndVertical so action buttons win first
        if (evt.type == EventType.MouseDown && evt.button == 0 && finalRect.Contains(evt.mousePosition))
        {
            SelectStep(index);
            isPointerDownOnCard = true;
            dragSourceIndex = index;
            dragTargetGap = index;
            pointerDownPos = evt.mousePosition;

            if (handleRect.Contains(evt.mousePosition))
            {
                isDraggingStep = true;
                GUIUtility.hotControl = dragControlID;
            }

            evt.Use();
            Repaint();
        }
        else if ((evt.type == EventType.ContextClick || (evt.type == EventType.MouseDown && evt.button == 1))
                 && finalRect.Contains(evt.mousePosition))
        {
            SelectStep(index);
            pendingContextMenuIndex = index;
            evt.Use();
            Repaint();
        }
    }

    private void HandleStepDragAndDrop(int dragControlID, ref int pendingMoveFrom, ref int pendingMoveToGap)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null)
            return;

        Event evt = Event.current;
        int stepCount = selectedCutscene.steps.Count;
        bool hasValidRects = stepCardRects.Count == stepCount;

        if (evt.type == EventType.MouseDrag && isPointerDownOnCard)
        {
            if (!isDraggingStep && Vector2.Distance(evt.mousePosition, pointerDownPos) > 6f)
            {
                isDraggingStep = true;
                GUIUtility.hotControl = dragControlID;
            }

            if (isDraggingStep && hasValidRects)
            {
                int gap = stepCount;
                for (int i = 0; i < stepCount; i++)
                {
                    if (evt.mousePosition.y < stepCardRects[i].center.y)
                    {
                        gap = i;
                        break;
                    }
                }
                dragTargetGap = gap;

                // Auto-scroll when dragging near top or bottom of scroll viewport
                float localY = evt.mousePosition.y - stepsScroll.y;
                if (localY < 26f)
                {
                    stepsScroll.y = Mathf.Max(0f, stepsScroll.y - 8f);
                }
                else if (localY > stepsScrollViewHeight - 26f)
                {
                    stepsScroll.y += 8f;
                }

                evt.Use();
                Repaint();
            }
        }
        else if (evt.rawType == EventType.MouseUp)
        {
            if (isDraggingStep)
            {
                pendingMoveFrom = dragSourceIndex;
                pendingMoveToGap = dragTargetGap;
                CancelDrag();
                evt.Use();
                Repaint();
            }
            else if (isPointerDownOnCard)
            {
                CancelDrag();
            }
        }
        else if (evt.type == EventType.Repaint && isDraggingStep && hasValidRects &&
                 dragSourceIndex >= 0 && dragSourceIndex < stepCardRects.Count)
        {
            // Dim the source card
            EditorGUI.DrawRect(stepCardRects[dragSourceIndex], new Color(0f, 0f, 0f, 0.35f));

            // Draw drop target indicator line
            float lineY;
            if (dragTargetGap <= 0)
            {
                lineY = stepCardRects[0].yMin - 5f;
            }
            else if (dragTargetGap >= stepCount)
            {
                lineY = stepCardRects[stepCount - 1].yMax + 5f;
            }
            else
            {
                lineY = (stepCardRects[dragTargetGap - 1].yMax + stepCardRects[dragTargetGap].yMin) * 0.5f;
            }

            bool isSamePosition = dragTargetGap == dragSourceIndex || dragTargetGap == dragSourceIndex + 1;
            Color indicatorColor = isSamePosition
                ? new Color(0.7f, 0.7f, 0.7f, 0.5f)
                : new Color(0.25f, 0.78f, 1f, 1f);

            Rect refRect = stepCardRects[0];
            EditorGUI.DrawRect(new Rect(refRect.x, lineY - 1.5f, refRect.width, 3f), indicatorColor);
            EditorGUI.DrawRect(new Rect(refRect.x - 2f, lineY - 3.5f, 7f, 7f), indicatorColor);
            EditorGUI.DrawRect(new Rect(refRect.xMax - 5f, lineY - 3.5f, 7f, 7f), indicatorColor);
        }
    }

    private void CancelDrag()
    {
        if (GUIUtility.hotControl == activeDragControlID && activeDragControlID != 0)
        {
            GUIUtility.hotControl = 0;
        }
        else if (isDraggingStep && GUIUtility.hotControl != 0)
        {
            GUIUtility.hotControl = 0;
        }

        isPointerDownOnCard = false;
        isDraggingStep = false;
        dragSourceIndex = -1;
        dragTargetGap = -1;
    }

    private string GetStepTypeIcon(CutsceneStep.StepType type)
    {
        switch (type)
        {
            case CutsceneStep.StepType.ShowDialogue:
            case CutsceneStep.StepType.ShowMonologue:
            case CutsceneStep.StepType.ShowMessage:
                return "💬";
            case CutsceneStep.StepType.DisablePlayerMovement:
            case CutsceneStep.StepType.EnablePlayerMovement:
            case CutsceneStep.StepType.TeleportPlayer:
            case CutsceneStep.StepType.MovePlayerTo:
            case CutsceneStep.StepType.MovePlayerWalk:
                return "🚶";
            case CutsceneStep.StepType.SpawnNPC:
            case CutsceneStep.StepType.DespawnNPC:
            case CutsceneStep.StepType.MoveNPCTo:
            case CutsceneStep.StepType.FaceNPCTowards:
                return "👤";
            case CutsceneStep.StepType.CameraShake:
            case CutsceneStep.StepType.CameraFocusOn:
            case CutsceneStep.StepType.CameraFollowPlayer:
                return "🎥";
            case CutsceneStep.StepType.SetFlag:
            case CutsceneStep.StepType.RemoveFlag:
                return "🚩";
            case CutsceneStep.StepType.StartQuest:
            case CutsceneStep.StepType.CompleteQuest:
            case CutsceneStep.StepType.CompleteObjective:
                return "📜";
            case CutsceneStep.StepType.SetTimeOfDay:
            case CutsceneStep.StepType.PauseGameTime:
            case CutsceneStep.StepType.ResumeGameTime:
                return "🕐";
            case CutsceneStep.StepType.PlaySound:
            case CutsceneStep.StepType.PlayMusic:
            case CutsceneStep.StepType.StopMusic:
                return "🔊";
            case CutsceneStep.StepType.EnterSubArea:
            case CutsceneStep.StepType.ExitSubArea:
                return "🚪";
            case CutsceneStep.StepType.FadeToBlack:
            case CutsceneStep.StepType.FadeFromBlack:
                return "🌑";
            case CutsceneStep.StepType.WaitSeconds:
            case CutsceneStep.StepType.WaitForDialogueEnd:
            case CutsceneStep.StepType.WaitForInput:
                return "⏳";
            case CutsceneStep.StepType.EnableGameObject:
            case CutsceneStep.StepType.DisableGameObject:
                return "📦";
            case CutsceneStep.StepType.TriggerEvent:
                return "⚡";
            default:
                return "▪";
        }
    }

    private Color GetStepTypeColor(CutsceneStep.StepType type)
    {
        string category = GetStepCategory(type);
        if (stepTypeColors.TryGetValue(category, out Color color))
            return color;
        return stepTypeColors["Default"];
    }

    private string GetStepCategory(CutsceneStep.StepType type)
    {
        switch (type)
        {
            case CutsceneStep.StepType.ShowDialogue:
            case CutsceneStep.StepType.ShowMonologue:
            case CutsceneStep.StepType.ShowMessage:
                return "Dialogue";
            case CutsceneStep.StepType.DisablePlayerMovement:
            case CutsceneStep.StepType.EnablePlayerMovement:
            case CutsceneStep.StepType.TeleportPlayer:
            case CutsceneStep.StepType.MovePlayerTo:
            case CutsceneStep.StepType.MovePlayerWalk:
                return "Player";
            case CutsceneStep.StepType.SpawnNPC:
            case CutsceneStep.StepType.DespawnNPC:
            case CutsceneStep.StepType.MoveNPCTo:
            case CutsceneStep.StepType.FaceNPCTowards:
                return "NPC";
            case CutsceneStep.StepType.CameraShake:
            case CutsceneStep.StepType.CameraFocusOn:
            case CutsceneStep.StepType.CameraFollowPlayer:
                return "Camera";
            case CutsceneStep.StepType.SetFlag:
            case CutsceneStep.StepType.RemoveFlag:
            case CutsceneStep.StepType.StartQuest:
            case CutsceneStep.StepType.CompleteQuest:
            case CutsceneStep.StepType.CompleteObjective:
                return "GameState";
            case CutsceneStep.StepType.SetTimeOfDay:
            case CutsceneStep.StepType.PauseGameTime:
            case CutsceneStep.StepType.ResumeGameTime:
                return "Time";
            case CutsceneStep.StepType.PlaySound:
            case CutsceneStep.StepType.PlayMusic:
            case CutsceneStep.StepType.StopMusic:
                return "Audio";
            case CutsceneStep.StepType.EnterSubArea:
            case CutsceneStep.StepType.ExitSubArea:
            case CutsceneStep.StepType.FadeToBlack:
            case CutsceneStep.StepType.FadeFromBlack:
                return "Scene";
            case CutsceneStep.StepType.WaitSeconds:
            case CutsceneStep.StepType.WaitForDialogueEnd:
            case CutsceneStep.StepType.WaitForInput:
                return "Flow";
            case CutsceneStep.StepType.EnableGameObject:
            case CutsceneStep.StepType.DisableGameObject:
                return "GameObject";
            case CutsceneStep.StepType.TriggerEvent:
                return "Custom";
            default:
                return "Default";
        }
    }

    private string BuildStepSummaryText(CutsceneStep step)
    {
        List<string> parts = new List<string>();

        string preview = GetStepPreviewText(step);
        if (!string.IsNullOrEmpty(preview))
            parts.Add(preview);

        if (step.delayBefore > 0f)
            parts.Add($"+{step.delayBefore}s");
        if (step.requiredFlags != null && step.requiredFlags.Length > 0)
            parts.Add($"if:{step.requiredFlags.Length}");
        if (step.flagsToSet != null && step.flagsToSet.Length > 0)
            parts.Add($"+flag:{step.flagsToSet.Length}");
        if (!step.waitForCompletion)
            parts.Add("async");

        return parts.Count > 0 ? string.Join("  •  ", parts) : "";
    }

    private string GetStepPreviewText(CutsceneStep step)
    {
        switch (step.type)
        {
            case CutsceneStep.StepType.ShowDialogue:
                if (!string.IsNullOrEmpty(step.targetID) && !string.IsNullOrEmpty(step.secondaryTargetID))
                    return $"{step.targetID} (facing {step.secondaryTargetID})";
                return !string.IsNullOrEmpty(step.targetID) ? $"→ {step.targetID}" : "";
            case CutsceneStep.StepType.SpawnNPC:
            case CutsceneStep.StepType.DespawnNPC:
            case CutsceneStep.StepType.TeleportPlayer:
            case CutsceneStep.StepType.MovePlayerTo:
            case CutsceneStep.StepType.MovePlayerWalk:
            case CutsceneStep.StepType.StartQuest:
            case CutsceneStep.StepType.CompleteQuest:
            case CutsceneStep.StepType.SetFlag:
            case CutsceneStep.StepType.RemoveFlag:
            case CutsceneStep.StepType.EnterSubArea:
            case CutsceneStep.StepType.CameraFocusOn:
            case CutsceneStep.StepType.EnableGameObject:
            case CutsceneStep.StepType.DisableGameObject:
            case CutsceneStep.StepType.TriggerEvent:
                return !string.IsNullOrEmpty(step.targetID) ? $"→ {step.targetID}" : "";
            case CutsceneStep.StepType.MoveNPCTo:
            case CutsceneStep.StepType.FaceNPCTowards:
            case CutsceneStep.StepType.CompleteObjective:
                if (!string.IsNullOrEmpty(step.targetID) && !string.IsNullOrEmpty(step.secondaryTargetID))
                    return $"{step.targetID} → {step.secondaryTargetID}";
                return !string.IsNullOrEmpty(step.targetID) ? $"→ {step.targetID}" : "";
            case CutsceneStep.StepType.ShowMonologue:
            case CutsceneStep.StepType.ShowMessage:
                return !string.IsNullOrEmpty(step.textContent)
                    ? (step.textContent.Length > 40 ? step.textContent.Substring(0, 40) + "..." : step.textContent)
                    : "";
            case CutsceneStep.StepType.PlaySound:
            case CutsceneStep.StepType.PlayMusic:
                return step.audioClip != null ? $"♪ {step.audioClip.name}" : "";
            case CutsceneStep.StepType.WaitSeconds:
                return $"{step.duration}s";
            case CutsceneStep.StepType.SetTimeOfDay:
                return step.timeOfDay.ToString();
            default:
                return "";
        }
    }

    #endregion

    #region Step Details Panel

    private void DrawStepDetailsPanel()
    {
        if (selectedCutscene == null || selectedStepIndex < 0 ||
            selectedCutscene.steps == null || selectedStepIndex >= selectedCutscene.steps.Count)
        {
            EditorGUILayout.HelpBox("Select a step to edit details", MessageType.Info);
            DrawQuickReferencePanel();
            return;
        }

        var step = selectedCutscene.steps[selectedStepIndex];

        // Header bar with quick insert-before / insert-after buttons
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"Step #{selectedStepIndex + 1} of {selectedCutscene.steps.Count}", headerStyle);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("+ Before", EditorStyles.miniButtonLeft, GUILayout.Width(65)))
        {
            ShowInsertStepMenu(selectedStepIndex);
        }
        if (GUILayout.Button("+ After", EditorStyles.miniButtonRight, GUILayout.Width(60)))
        {
            ShowInsertStepMenu(selectedStepIndex + 1);
        }
        EditorGUILayout.EndHorizontal();

        if (Event.current.type != EventType.Repaint &&
            Event.current.type != EventType.Layout &&
            Event.current.type != EventType.MouseMove)
        {
            Undo.RecordObject(selectedCutscene, "Edit Cutscene Step");
        }

        EditorGUI.BeginChangeCheck();

        detailsScroll = EditorGUILayout.BeginScrollView(detailsScroll);

        // Basic info
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Step Type", EditorStyles.boldLabel);
        step.type = (CutsceneStep.StepType)EditorGUILayout.EnumPopup("Type", step.type);
        step.stepName = EditorGUILayout.TextField("Name (Optional)", step.stepName);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Type-specific fields
        DrawTypeSpecificFields(step);

        EditorGUILayout.Space(5);

        // Timing
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Timing", EditorStyles.boldLabel);
        step.delayBefore = EditorGUILayout.FloatField("Delay Before", step.delayBefore);
        step.duration = EditorGUILayout.FloatField("Duration", step.duration);
        step.waitForCompletion = EditorGUILayout.Toggle("Wait for Completion", step.waitForCompletion);
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(5);

        // Flags
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Flags", EditorStyles.boldLabel);
        DrawStringArrayField("Set Flags", ref step.flagsToSet);
        DrawStringArrayField("Remove Flags", ref step.flagsToRemove);
        DrawStringArrayField("Required Flags", ref step.requiredFlags);
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndScrollView();

        if (EditorGUI.EndChangeCheck())
        {
            isDirty = true;
            EditorUtility.SetDirty(selectedCutscene);
        }
    }

    private void DrawTypeSpecificFields(CutsceneStep step)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Step Parameters", EditorStyles.boldLabel);

        switch (step.type)
        {
            case CutsceneStep.StepType.ShowDialogue:
                step.targetID = EditorGUILayout.TextField("NPC ID", step.targetID);
                step.secondaryTargetID = EditorGUILayout.TextField("Face Target (Optional)", step.secondaryTargetID);
                step.dialogueOverride = (DialogueData)EditorGUILayout.ObjectField("Dialogue Override", step.dialogueOverride, typeof(DialogueData), false);
                EditorGUILayout.HelpBox("Leave empty to face Player. Set an NPC ID, scene target name, direction (up/down/left/right), or 'none' to keep current facing.", MessageType.Info);
                break;

            case CutsceneStep.StepType.ShowMonologue:
            case CutsceneStep.StepType.ShowMessage:
                EditorGUILayout.LabelField("Text Content:");
                step.textContent = EditorGUILayout.TextArea(step.textContent, GUILayout.Height(60));
                break;

            case CutsceneStep.StepType.TeleportPlayer:
            case CutsceneStep.StepType.MovePlayerTo:
            case CutsceneStep.StepType.MovePlayerWalk:
                step.targetID = EditorGUILayout.TextField("Destination Name", step.targetID);
                EditorGUILayout.HelpBox("Use the name of a destination GameObject in the scene", MessageType.Info);
                break;

            case CutsceneStep.StepType.SpawnNPC:
            case CutsceneStep.StepType.DespawnNPC:
                step.targetID = EditorGUILayout.TextField("NPC ID", step.targetID);
                break;

            case CutsceneStep.StepType.MoveNPCTo:
                step.targetID = EditorGUILayout.TextField("NPC ID", step.targetID);
                step.secondaryTargetID = EditorGUILayout.TextField("Destination ID", step.secondaryTargetID);
                break;

            case CutsceneStep.StepType.FaceNPCTowards:
                step.targetID = EditorGUILayout.TextField("NPC ID", step.targetID);
                step.secondaryTargetID = EditorGUILayout.TextField("Face Target / Direction", step.secondaryTargetID);
                EditorGUILayout.HelpBox("Enter another NPC ID, GameObject name, direction (up/down/left/right), 'player', or 'none'.", MessageType.Info);
                break;

            case CutsceneStep.StepType.CameraShake:
                step.shakeIntensity = EditorGUILayout.Slider("Intensity", step.shakeIntensity, 0.1f, 3f);
                EditorGUILayout.HelpBox("0-0.5 = Light, 0.5-1.5 = Medium, 1.5+ = Explosion", MessageType.Info);
                break;

            case CutsceneStep.StepType.CameraFocusOn:
                step.targetID = EditorGUILayout.TextField("Focus Target ID", step.targetID);
                step.duration = EditorGUILayout.FloatField("Pan Duration", step.duration);
                break;

            case CutsceneStep.StepType.CameraFollowPlayer:
                step.duration = EditorGUILayout.FloatField("Pan back Duration", step.duration);
                break;

            case CutsceneStep.StepType.SetFlag:
            case CutsceneStep.StepType.RemoveFlag:
                step.targetID = EditorGUILayout.TextField("Flag Name", step.targetID);
                break;

            case CutsceneStep.StepType.StartQuest:
            case CutsceneStep.StepType.CompleteQuest:
                step.targetID = EditorGUILayout.TextField("Quest ID", step.targetID);
                break;

            case CutsceneStep.StepType.CompleteObjective:
                step.targetID = EditorGUILayout.TextField("Quest ID", step.targetID);
                step.secondaryTargetID = EditorGUILayout.TextField("Objective ID", step.secondaryTargetID);
                break;

            case CutsceneStep.StepType.SetTimeOfDay:
                step.timeOfDay = (TimeOfDay)EditorGUILayout.EnumPopup("Time of Day", step.timeOfDay);
                break;

            case CutsceneStep.StepType.PlaySound:
            case CutsceneStep.StepType.PlayMusic:
                step.audioClip = (AudioClip)EditorGUILayout.ObjectField("Audio Clip", step.audioClip, typeof(AudioClip), false);
                break;

            case CutsceneStep.StepType.EnterSubArea:
                step.targetID = EditorGUILayout.TextField("Scene Name", step.targetID);
                break;

            case CutsceneStep.StepType.WaitSeconds:
                step.duration = EditorGUILayout.FloatField("Wait Duration", step.duration);
                break;

            case CutsceneStep.StepType.EnableGameObject:
            case CutsceneStep.StepType.DisableGameObject:
                step.targetID = EditorGUILayout.TextField("GameObject (Tag or Name)", step.targetID);
                break;

            case CutsceneStep.StepType.TriggerEvent:
                step.targetID = EditorGUILayout.TextField("Event Name", step.targetID);
                break;

            default:
                EditorGUILayout.LabelField("No additional parameters needed");
                break;
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawStringArrayField(string label, ref string[] array)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(100));

        if (array == null) array = new string[0];

        string text = string.Join(", ", array);
        string newText = EditorGUILayout.TextField(text);

        if (newText != text)
        {
            array = newText.Split(new[] { ',', ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawQuickReferencePanel()
    {
        EditorGUILayout.Space(20);
        EditorGUILayout.LabelField("Quick Reference", headerStyle);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField("Tips:", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("• Drag any step card (or its ≡ handle) to reorder");
        EditorGUILayout.LabelField("• Hover between steps and click '+ Insert Here' to insert inline");
        EditorGUILayout.LabelField("• Right-click a step for Insert Above/Below, Duplicate, Move");
        EditorGUILayout.LabelField("• Keys: ↑/↓ select • Alt+↑/↓ move • Ctrl+D duplicate • Del delete");

        EditorGUILayout.Space(6);

        EditorGUILayout.LabelField("Step Categories:", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("💬 Dialogue - ShowDialogue, ShowMonologue, ShowMessage");
        EditorGUILayout.LabelField("🚶 Player - Disable/Enable Movement, Teleport, Move, Walk");
        EditorGUILayout.LabelField("👤 NPC - Spawn, Despawn, Move, Face Direction");
        EditorGUILayout.LabelField("🎥 Camera - Shake, Focus, Follow");
        EditorGUILayout.LabelField("🚩 Flags - SetFlag, RemoveFlag");
        EditorGUILayout.LabelField("📜 Quests - StartQuest, CompleteQuest, CompleteObjective");
        EditorGUILayout.LabelField("🕐 Time - SetTimeOfDay, Pause/Resume");
        EditorGUILayout.LabelField("🔊 Audio - PlaySound, PlayMusic, StopMusic");
        EditorGUILayout.LabelField("🚪 Scene - EnterSubArea, ExitSubArea, Fade To/From Black");
        EditorGUILayout.LabelField("⏳ Flow - WaitSeconds, WaitForDialogueEnd, WaitForInput");
        EditorGUILayout.LabelField("📦 Game Objects - Enable/Disable GameObject");
        EditorGUILayout.LabelField("⚡ Custom - TriggerEvent");

        EditorGUILayout.EndVertical();
    }

    #endregion

    #region Menus

    private void ShowInsertStepMenu(int insertIndex)
    {
        GenericMenu menu = new GenericMenu();
        menu.AddItem(new GUIContent("Quick Wait (1s)"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.WaitSeconds));
        menu.AddSeparator("");
        AddStepTypesToMenu(menu, "", insertIndex);
        menu.ShowAsContext();
    }

    private void ShowStepContextMenu(int index)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null || index < 0 || index >= selectedCutscene.steps.Count)
            return;

        int count = selectedCutscene.steps.Count;
        GenericMenu menu = new GenericMenu();

        AddStepTypesToMenu(menu, "Insert Above/", index);
        AddStepTypesToMenu(menu, "Insert Below/", index + 1);

        menu.AddSeparator("");
        menu.AddItem(new GUIContent("Duplicate Step"), false, () => DuplicateStep(index));
        menu.AddSeparator("");

        if (index > 0)
            menu.AddItem(new GUIContent("Move Up"), false, () => MoveStep(index, -1));
        else
            menu.AddDisabledItem(new GUIContent("Move Up"));

        if (index < count - 1)
            menu.AddItem(new GUIContent("Move Down"), false, () => MoveStep(index, 1));
        else
            menu.AddDisabledItem(new GUIContent("Move Down"));

        if (index > 0)
            menu.AddItem(new GUIContent("Move to Top"), false, () => MoveStepToIndex(index, 0));
        else
            menu.AddDisabledItem(new GUIContent("Move to Top"));

        if (index < count - 1)
            menu.AddItem(new GUIContent("Move to Bottom"), false, () => MoveStepToIndex(index, count - 1));
        else
            menu.AddDisabledItem(new GUIContent("Move to Bottom"));

        menu.AddSeparator("");
        menu.AddItem(new GUIContent("Delete Step"), false, () => DeleteStep(index));

        menu.ShowAsContext();
    }

    private void AddStepTypesToMenu(GenericMenu menu, string prefix, int insertIndex)
    {
        // Dialogue
        menu.AddItem(new GUIContent(prefix + "Dialogue/Show Dialogue"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.ShowDialogue));
        menu.AddItem(new GUIContent(prefix + "Dialogue/Show Monologue"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.ShowMonologue));
        menu.AddItem(new GUIContent(prefix + "Dialogue/Show Message"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.ShowMessage));

        // Player
        menu.AddItem(new GUIContent(prefix + "Player/Disable Movement"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.DisablePlayerMovement));
        menu.AddItem(new GUIContent(prefix + "Player/Enable Movement"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.EnablePlayerMovement));
        menu.AddItem(new GUIContent(prefix + "Player/Teleport"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.TeleportPlayer));
        menu.AddItem(new GUIContent(prefix + "Player/Move to Location (Fade)"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.MovePlayerTo));
        menu.AddItem(new GUIContent(prefix + "Player/Walk to Location"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.MovePlayerWalk));

        // NPC
        menu.AddItem(new GUIContent(prefix + "NPC/Spawn"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.SpawnNPC));
        menu.AddItem(new GUIContent(prefix + "NPC/Despawn"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.DespawnNPC));
        menu.AddItem(new GUIContent(prefix + "NPC/Move to Location"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.MoveNPCTo));
        menu.AddItem(new GUIContent(prefix + "NPC/Face Towards"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.FaceNPCTowards));

        // Camera
        menu.AddItem(new GUIContent(prefix + "Camera/Shake"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.CameraShake));
        menu.AddItem(new GUIContent(prefix + "Camera/Focus on Target"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.CameraFocusOn));
        menu.AddItem(new GUIContent(prefix + "Camera/Follow Player"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.CameraFollowPlayer));

        // Game State
        menu.AddItem(new GUIContent(prefix + "Game State/Set Flag"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.SetFlag));
        menu.AddItem(new GUIContent(prefix + "Game State/Remove Flag"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.RemoveFlag));
        menu.AddItem(new GUIContent(prefix + "Game State/Start Quest"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.StartQuest));
        menu.AddItem(new GUIContent(prefix + "Game State/Complete Quest"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.CompleteQuest));
        menu.AddItem(new GUIContent(prefix + "Game State/Complete Objective"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.CompleteObjective));

        // Time
        menu.AddItem(new GUIContent(prefix + "Time/Set Time of Day"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.SetTimeOfDay));
        menu.AddItem(new GUIContent(prefix + "Time/Pause Game Time"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.PauseGameTime));
        menu.AddItem(new GUIContent(prefix + "Time/Resume Game Time"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.ResumeGameTime));

        // Audio
        menu.AddItem(new GUIContent(prefix + "Audio/Play Sound"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.PlaySound));
        menu.AddItem(new GUIContent(prefix + "Audio/Play Music"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.PlayMusic));
        menu.AddItem(new GUIContent(prefix + "Audio/Stop Music"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.StopMusic));

        // Scene & Area
        menu.AddItem(new GUIContent(prefix + "Scene & Area/Enter Sub-Area"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.EnterSubArea));
        menu.AddItem(new GUIContent(prefix + "Scene & Area/Exit Sub-Area"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.ExitSubArea));
        menu.AddItem(new GUIContent(prefix + "Scene & Area/Fade to Black"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.FadeToBlack));
        menu.AddItem(new GUIContent(prefix + "Scene & Area/Fade from Black"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.FadeFromBlack));

        // Flow
        menu.AddItem(new GUIContent(prefix + "Flow/Wait Seconds"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.WaitSeconds));
        menu.AddItem(new GUIContent(prefix + "Flow/Wait for Dialogue End"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.WaitForDialogueEnd));
        menu.AddItem(new GUIContent(prefix + "Flow/Wait for Input"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.WaitForInput));

        // Game Objects
        menu.AddItem(new GUIContent(prefix + "Game Objects/Enable GameObject"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.EnableGameObject));
        menu.AddItem(new GUIContent(prefix + "Game Objects/Disable GameObject"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.DisableGameObject));

        // Custom
        menu.AddItem(new GUIContent(prefix + "Custom/Trigger Event"), false, () => InsertStep(insertIndex, CutsceneStep.StepType.TriggerEvent));
    }

    #endregion

    #region Actions

    private void SelectCutscene(CutsceneData cutscene)
    {
        CancelDrag();
        selectedCutscene = cutscene;
        selectedStepIndex = -1;
        GUI.FocusControl(null);
    }

    private void SelectStep(int index)
    {
        selectedStepIndex = index;
        GUI.FocusControl(null);
    }

    private void CreateNewCutscene()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "Create New Cutscene",
            "NewCutscene",
            "asset",
            "Choose a location for the new cutscene",
            "Assets/Resources/Cutscenes"
        );

        if (string.IsNullOrEmpty(path)) return;

        CutsceneData newCutscene = CreateInstance<CutsceneData>();
        newCutscene.cutsceneID = System.IO.Path.GetFileNameWithoutExtension(path);
        newCutscene.steps = new List<CutsceneStep>();

        AssetDatabase.CreateAsset(newCutscene, path);
        AssetDatabase.SaveAssets();

        RefreshCutsceneList();
        SelectCutscene(newCutscene);
    }

    private void InsertStep(int index, CutsceneStep.StepType type)
    {
        if (selectedCutscene == null) return;

        Undo.RecordObject(selectedCutscene, "Insert Cutscene Step");

        if (selectedCutscene.steps == null)
            selectedCutscene.steps = new List<CutsceneStep>();

        index = Mathf.Clamp(index, 0, selectedCutscene.steps.Count);

        selectedCutscene.steps.Insert(index, new CutsceneStep
        {
            type = type,
            duration = 1f,
            waitForCompletion = true
        });

        SelectStep(index);
        isDirty = true;
        EditorUtility.SetDirty(selectedCutscene);
        Repaint();
    }

    private void DuplicateStep(int index)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null ||
            index < 0 || index >= selectedCutscene.steps.Count)
            return;

        Undo.RecordObject(selectedCutscene, "Duplicate Cutscene Step");

        CutsceneStep copy = CloneStep(selectedCutscene.steps[index]);
        int insertIndex = index + 1;
        selectedCutscene.steps.Insert(insertIndex, copy);

        SelectStep(insertIndex);
        isDirty = true;
        EditorUtility.SetDirty(selectedCutscene);
        Repaint();
    }

    private CutsceneStep CloneStep(CutsceneStep source)
    {
        return new CutsceneStep
        {
            type = source.type,
            stepName = source.stepName,
            targetID = source.targetID,
            secondaryTargetID = source.secondaryTargetID,
            textContent = source.textContent,
            duration = source.duration,
            delayBefore = source.delayBefore,
            flagsToSet = source.flagsToSet != null ? (string[])source.flagsToSet.Clone() : null,
            flagsToRemove = source.flagsToRemove != null ? (string[])source.flagsToRemove.Clone() : null,
            requiredFlags = source.requiredFlags != null ? (string[])source.requiredFlags.Clone() : null,
            audioClip = source.audioClip,
            waitForCompletion = source.waitForCompletion,
            timeOfDay = source.timeOfDay,
            shakeIntensity = source.shakeIntensity,
            dialogueOverride = source.dialogueOverride
        };
    }

    private void DeleteStep(int index)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null ||
            index < 0 || index >= selectedCutscene.steps.Count)
            return;

        Undo.RecordObject(selectedCutscene, "Delete Cutscene Step");

        selectedCutscene.steps.RemoveAt(index);

        int count = selectedCutscene.steps.Count;
        if (count == 0)
            selectedStepIndex = -1;
        else if (selectedStepIndex == index)
            selectedStepIndex = Mathf.Min(index, count - 1);
        else if (selectedStepIndex > index)
            selectedStepIndex--;

        GUI.FocusControl(null);
        isDirty = true;
        EditorUtility.SetDirty(selectedCutscene);
        Repaint();
    }

    private void ReorderStepToGap(int fromIndex, int targetGap)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null) return;

        int count = selectedCutscene.steps.Count;
        if (fromIndex < 0 || fromIndex >= count) return;

        targetGap = Mathf.Clamp(targetGap, 0, count);
        if (targetGap == fromIndex || targetGap == fromIndex + 1) return;

        Undo.RecordObject(selectedCutscene, "Reorder Cutscene Step");

        CutsceneStep moved = selectedCutscene.steps[fromIndex];
        selectedCutscene.steps.RemoveAt(fromIndex);

        int toIndex = targetGap > fromIndex ? targetGap - 1 : targetGap;
        selectedCutscene.steps.Insert(toIndex, moved);

        if (selectedStepIndex == fromIndex)
        {
            selectedStepIndex = toIndex;
        }
        else if (fromIndex < selectedStepIndex && toIndex >= selectedStepIndex)
        {
            selectedStepIndex--;
        }
        else if (fromIndex > selectedStepIndex && toIndex <= selectedStepIndex)
        {
            selectedStepIndex++;
        }

        GUI.FocusControl(null);
        isDirty = true;
        EditorUtility.SetDirty(selectedCutscene);
        Repaint();
    }

    private void MoveStepToIndex(int fromIndex, int toIndex)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null) return;

        int count = selectedCutscene.steps.Count;
        if (fromIndex < 0 || fromIndex >= count || toIndex < 0 || toIndex >= count || fromIndex == toIndex)
            return;

        int targetGap = toIndex > fromIndex ? toIndex + 1 : toIndex;
        ReorderStepToGap(fromIndex, targetGap);
    }

    private void MoveStep(int index, int direction)
    {
        if (selectedCutscene == null || selectedCutscene.steps == null) return;

        int newIndex = index + direction;
        if (newIndex < 0 || newIndex >= selectedCutscene.steps.Count) return;

        MoveStepToIndex(index, newIndex);
    }

    private void SaveAllChanges()
    {
        foreach (var cutscene in allCutscenes)
        {
            if (cutscene != null)
                EditorUtility.SetDirty(cutscene);
        }
        AssetDatabase.SaveAssets();
        isDirty = false;
        Debug.Log("Cutscene Editor: All changes saved");
    }

    private void RefreshCutsceneList()
    {
        allCutscenes.Clear();

        // Load from Resources
        CutsceneData[] assets = Resources.LoadAll<CutsceneData>("Cutscenes");
        allCutscenes.AddRange(assets);

        // Also find any outside Resources
        string[] guids = AssetDatabase.FindAssets("t:CutsceneData");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            CutsceneData cutscene = AssetDatabase.LoadAssetAtPath<CutsceneData>(path);
            if (cutscene != null && !allCutscenes.Contains(cutscene))
                allCutscenes.Add(cutscene);
        }
    }

    #endregion
}
