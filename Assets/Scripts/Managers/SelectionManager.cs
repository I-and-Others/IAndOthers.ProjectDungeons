using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using ProjectDungeons.RPG;
using ProjectDungeons.UI;

public enum SelectionMode
{
    Move,
    TargetSelect
}

public class SelectionManager : MonoBehaviour
{
    public static SelectionManager Instance { get; private set; }

    [SerializeField] private Color selectedCharacterColor = Color.green;
    [SerializeField] private Color unselectedCharacterColor = Color.yellow;
    [SerializeField] private Color validMoveColor = Color.green;
    [SerializeField] private Color invalidMoveColor = Color.red;

    [SerializeField] private LayerMask characterLayer; // Set this to the layer your characters are on
    [SerializeField] private LayerMask hexLayer;       // Set this to the layer your hex tiles are on

    private Character selectedCharacter;
    private List<HexCell> highlightedCells = new List<HexCell>();
    private Camera mainCamera;

    private SelectionMode currentMode = SelectionMode.Move;
    private int currentRange;
    [SerializeField] private SkillBarUI skillBarUI;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        mainCamera = Camera.main;
    }

    private void Start()
    {
        // Initialize clean CharacterVisualRig ground auras (disable legacy harsh Outline)
        foreach (var character in Object.FindObjectsByType<Character>(FindObjectsSortMode.None))
        {
            UpdateCharacterOutline(character, false);
        }
    }

    private void Update()
    {
        UpdateHoverMarker();

        if (Input.GetMouseButtonDown(0))
        {
            // Check if the pointer is over a UI element
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                HandleSelection();
            }
        }
    }

    public HexCell HoveredCell { get; private set; }

    /// <summary>Pointer marker that follows the mouse over hexes (move + targeting).</summary>
    private void UpdateHoverMarker()
    {
        if (selectedCharacter == null || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            HoveredCell = null;
            if (HexMarkerManager.Instance != null) HexMarkerManager.Instance.ClearHover();
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, hexLayer))
        {
            var cell = hit.collider.GetComponent<HexCell>();
            if (cell != null)
            {
                HoveredCell = cell;
                HexMarkerManager.Instance.ShowHover(cell);

                if (currentMode == SelectionMode.TargetSelect && UIBridge.Instance != null)
                {
                    int idx = UIBridge.Instance.GetSelectedSkillIndex();
                    var skill = idx > 0 ? selectedCharacter.GetEquippedSkill(idx - 1) : null;
                    if (skill != null && Character.HexDistance(selectedCharacter.CurrentTile, cell) <= skill.range)
                    {
                        var previewCells = skill.aoeRadius > 0
                            ? CombatSystem.GetCellsInRadius(cell, skill.aoeRadius)
                            : new List<HexCell> { cell };
                        if (skill.aoeRadius > 0 || HexMarkerManager.WillTriggerReaction(cell, skill))
                            HexMarkerManager.Instance.ShowAoePreview(previewCells, skill);
                        else
                            HexMarkerManager.Instance.ClearAoePreview();
                    }
                    else
                    {
                        HexMarkerManager.Instance.ClearAoePreview();
                    }
                }
                else
                {
                    HexMarkerManager.Instance.ClearAoePreview();
                }
                return;
            }
        }
        HoveredCell = null;
        HexMarkerManager.Instance.ClearHover();
    }

    private void HandleSelection()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        RaycastHit hit;

        // First try to hit characters
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, characterLayer))
        {
            Character hitCharacter = hit.collider.GetComponent<Character>();
            if (hitCharacter != null)
            {
                SelectCharacter(hitCharacter);
            }
        }
        // Then try to hit hex cells
        else if (Physics.Raycast(ray, out hit, Mathf.Infinity, hexLayer))
        {
            HexCell hitCell = hit.collider.GetComponent<HexCell>();
            if (hitCell != null && selectedCharacter != null)
            {
                OnHexClicked(hitCell);
            }
        }
    }

    public void SelectCharacter(Character character)
    {
        // Only allow selection of the active character
        if (!GameManager.Instance.IsCharacterTurn(character))
        {
            return;
        }

        // Deselect previous character
        if (selectedCharacter != null)
        {
            UpdateCharacterOutline(selectedCharacter, false);
            ClearHexHighlights();
        }

        selectedCharacter = character;
        UpdateCharacterOutline(selectedCharacter, true);
        HighlightReachableCells();
    }

    private void UpdateCharacterOutline(Character character, bool isSelected)
    {
        if (character == null) return;
        var rig = character.GetComponent<CharacterVisualRig>();
        if (rig == null) rig = character.gameObject.AddComponent<CharacterVisualRig>();
        rig.SetSelected(isSelected);

        Outline outline = character.GetComponent<Outline>();
        if (outline != null)
            outline.enabled = false;
    }

    private void HighlightReachableCells()
    {
        HexMarkerManager.Instance.Clear();

        if (selectedCharacter == null) return;

        CharacterMovement movement = selectedCharacter.GetComponent<CharacterMovement>();
        var reachableCells = currentMode == SelectionMode.Move 
            ? movement.FindReachableCells() 
            : movement.FindCellsInRange(currentRange);

        // Pooled marker VFX instead of outline components on every hex.
        // Move mode: every reachable hex. Attack mode: only hexes with enemies.
        if (currentMode == SelectionMode.Move)
        {
            HexMarkerManager.Instance.ShowMove(reachableCells);
        }
        else
        {
            int idx = UIBridge.Instance != null ? UIBridge.Instance.GetSelectedSkillIndex() : -1;
            var skill = idx > 0 ? selectedCharacter.GetEquippedSkill(idx - 1) : null;
            bool allowGround = skill != null && (skill.targetRule == SkillTargetRule.Ground || skill.aoeRadius > 0);
            var targetCells = new List<HexCell>();
            foreach (var cell in reachableCells)
            {
                if (allowGround && !cell.isImpassable)
                    targetCells.Add(cell);
                else if (CombatSystem.FindCharactersOn(cell).Count > 0)
                    targetCells.Add(cell);
            }
            HexMarkerManager.Instance.ShowAttack(targetCells);
        }
    }

    private void ClearHexHighlights()
    {
        HexMarkerManager.Instance.Clear();
    }

    private void TryMoveCharacter(HexCell targetCell)
    {
        if (selectedCharacter == null) return;

        CharacterMovement movement = selectedCharacter.GetComponent<CharacterMovement>();
        if (movement != null)
        {
            // Debug.Log($"Attempting to move to hex at: {targetCell.q}, {targetCell.r}");
            movement.MoveTo(targetCell);
        }
    }

    public Character GetSelectedCharacter()
    {
        return selectedCharacter;
    }

    // Add this method to update highlights after movement
    public void UpdateHighlights()
    {
        if (selectedCharacter != null)
        {
            HighlightReachableCells();
        }
    }

    public void SetSelectionMode(SelectionMode mode, int range = 0)
    {
        // If trying to enter TargetSelect mode, first check if the skill is usable
        if (mode == SelectionMode.TargetSelect)
        {
            Character activeCharacter = GameManager.Instance.GetActiveCharacter();
            // The OneJS HUD owns selection state when present; fall back to the legacy bar
            int selectedIndex = UIBridge.Instance != null
                ? UIBridge.Instance.GetSelectedSkillIndex()
                : skillBarUI != null ? skillBarUI.GetSelectedSkillIndex() : -1;
            if (activeCharacter != null && !activeCharacter.CanUseSkill(selectedIndex))
            {
                // If skill can't be used (on cooldown), don't change mode
                return;
            }
        }

        currentMode = mode;
        currentRange = range;
        // Update highlights based on new mode
        UpdateHighlights();
    }

    private void OnHexClicked(HexCell cell)
    {
        if (currentMode == SelectionMode.Move)
        {
            TryMoveCharacter(cell);
        }
        else if (currentMode == SelectionMode.TargetSelect)
        {
            // The OneJS HUD owns skill selection when present; fall back to the
            // legacy UGUI skill bar otherwise.
            if (UIBridge.Instance != null)
                UIBridge.Instance.TryUseSkillOnCell(cell);
            else if (skillBarUI != null)
                skillBarUI.TryUseSkillOnCell(cell);
        }
    }
} 