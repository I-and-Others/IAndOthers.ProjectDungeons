using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using System.Linq;
using ProjectDungeons.RPG;

public class SkillBarUI : MonoBehaviour
{
    [System.Serializable]
    public class SkillButton
    {
        public Button button;
        public Image skillIcon;
        public Image cooldownOverlay;
        public Image selectionOverlay;
        public TextMeshProUGUI cooldownText;
    }

    [SerializeField] private List<SkillButton> skillButtons;
    private Character currentCharacter;
    private int selectedSkillIndex = -1;

    private int GetSelectedSkillRange()
    {
        if (currentCharacter == null) return 0;
        if (selectedSkillIndex == 0) return 1; // basic attack
        var skill = currentCharacter.GetEquippedSkill(selectedSkillIndex - 1);
        return skill != null ? skill.range : 0;
    }

    private void Start()
    {
        // Setup button listeners
        for (int i = 0; i < skillButtons.Count; i++)
        {
            int index = i; // Capture the index for the lambda
            skillButtons[i].button.onClick.AddListener(() => OnSkillButtonClicked(index));
        }

        GameManager.Instance.onTurnStart.AddListener(OnTurnStart);
        GameManager.Instance.onTurnEnd.AddListener(OnTurnEnd);

        // Add listener for the Cancel action
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            playerInput.actions["Cancel"].performed += ctx => CancelSkillSelection();
        }
    }

    private void OnTurnStart()
    {
        UpdateSkillBar(GameManager.Instance.GetActiveCharacter());
    }

    private void OnTurnEnd()
    {
        selectedSkillIndex = -1; // Reset selected skill
    }

    public void UpdateSkillBar(Character character)
    {
        // First disable all selection overlays
        foreach (var skillButton in skillButtons)
        {
            skillButton.selectionOverlay.enabled = false;
        }
        
        currentCharacter = character;
        if (character == null) return;

        // Basic Attack (Skill 0)
        skillButtons[0].skillIcon.sprite = character.data.attackIcon;

        // Skills 1+ come from the equipped loadout
        for (int i = 1; i < skillButtons.Count; i++)
        {
            var skill = character.GetEquippedSkill(i - 1);
            skillButtons[i].skillIcon.sprite = skill != null ? skill.icon : null;
            skillButtons[i].button.interactable = skill != null;
        }

        UpdateCooldowns();
    }

    private void UpdateCooldowns()
    {
        if (currentCharacter == null) return;

        for (int i = 0; i < skillButtons.Count; i++)
        {
            bool isOnCooldown = currentCharacter.GetSkillCooldown(i) > 0;
            skillButtons[i].cooldownOverlay.gameObject.SetActive(isOnCooldown);
            
            if (isOnCooldown)
            {
                skillButtons[i].cooldownText.text = currentCharacter.GetSkillCooldown(i).ToString();
            }
            
            skillButtons[i].button.interactable = currentCharacter.CanUseSkill(i) && 
                                                GameManager.Instance.IsCharacterTurn(currentCharacter);
        }
    }

    private void OnSkillButtonClicked(int skillIndex)
    {
        // First check if the skill can be used
        if (currentCharacter == null || !currentCharacter.CanUseSkill(skillIndex))
        {
            return; // Do nothing if skill is on cooldown
        }

        // First disable all selection overlays
        foreach (var skillButton in skillButtons)
        {
            skillButton.selectionOverlay.enabled = false;
        }

        if (selectedSkillIndex == skillIndex)
        {
            // Deselect the skill if it's already selected
            CancelSkillSelection();
        }
        else
        {
            selectedSkillIndex = skillIndex;
            Debug.Log($"Selected skill {skillIndex}");
            
            // Show selection overlay for the selected skill
            skillButtons[skillIndex].selectionOverlay.enabled = true;
            
            // Update selection manager to show skill range
            SelectionManager.Instance.SetSelectionMode(SelectionMode.TargetSelect, GetSelectedSkillRange());
        }
    }

    public void CancelSkillSelection()
    {
        if (selectedSkillIndex != -1)
        {
            Debug.Log("Skill selection canceled");
            // Hide selection overlay when canceling
            if (selectedSkillIndex >= 0 && selectedSkillIndex < skillButtons.Count)
            {
                skillButtons[selectedSkillIndex].selectionOverlay.enabled = false;
            }
            selectedSkillIndex = -1;
            SelectionManager.Instance.SetSelectionMode(SelectionMode.Move);
        }
    }

    public void TryUseSkillOnCell(HexCell targetCell)
    {
        Debug.Log($"Attempting to use skill {selectedSkillIndex} on cell {targetCell.q}, {targetCell.r}");
        if (selectedSkillIndex == -1 || currentCharacter == null) return;

        // Check if target is in range
        int range = GetSelectedSkillRange();
        int distance = HexDistance(currentCharacter.CurrentTile, targetCell);
        if (distance > range)
        {
            Debug.Log($"Target is too far! Distance: {distance}, Max Range: {range}");
            return;
        }

        // Let the combat system resolve targeting (enemy/ally/self rules, AoE, surfaces)
        currentCharacter.UseSkillOnCell(selectedSkillIndex, targetCell);

        // Update cooldown and UI
        UpdateCooldowns();
        
        // Reset selection
        selectedSkillIndex = -1;
        SelectionManager.Instance.SetSelectionMode(SelectionMode.Move);

        // Reset selection overlays
        foreach (var skillButton in skillButtons)
        {
            skillButton.selectionOverlay.enabled = false;
        }
    }

    private Character FindCharacterInCell(HexCell cell)
    {
        // Find all characters in the scene
        Character[] characters = FindObjectsOfType<Character>();
        
        // Return the first character that occupies the target cell
        return characters.FirstOrDefault(c => c.CurrentTile == cell && c.gameObject.activeInHierarchy);
    }

    private int HexDistance(HexCell a, HexCell b)
    {
        return (Mathf.Abs(a.q - b.q) 
                + Mathf.Abs(a.q + a.r - b.q - b.r)
                + Mathf.Abs(a.r - b.r)) / 2;
    }

    public void SelectSkill(int skillIndex)
    {
        // The legacy bar has a fixed number of buttons; ignore anything beyond it
        if (skillIndex < 0 || skillIndex >= skillButtons.Count) return;

        // First check if the skill can be used
        if (currentCharacter == null || !currentCharacter.CanUseSkill(skillIndex))
        {
            return; // Do nothing if skill is on cooldown
        }

        // First disable all selection overlays
        foreach (var skillButton in skillButtons)
        {
            skillButton.selectionOverlay.enabled = false;
        }

        if (selectedSkillIndex == skillIndex)
        {
            CancelSkillSelection();
        }
        else
        {
            selectedSkillIndex = skillIndex;
            Debug.Log($"Selected skill {skillIndex}");
            // Show selection overlay for the selected skill
            skillButtons[skillIndex].selectionOverlay.enabled = true;
            SelectionManager.Instance.SetSelectionMode(SelectionMode.TargetSelect, GetSelectedSkillRange());
        }
    }

    public int GetSelectedSkillIndex()
    {
        return selectedSkillIndex;
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.onTurnStart.RemoveListener(OnTurnStart);
            GameManager.Instance.onTurnEnd.RemoveListener(OnTurnEnd);
        }
    }
} 