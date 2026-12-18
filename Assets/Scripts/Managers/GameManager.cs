using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;
using System.Linq;
using System.Collections;
using UnityEngine.SceneManagement;
using ProjectDungeons.RPG;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    
    public UnityEvent onTurnStart = new UnityEvent();
    public UnityEvent onTurnEnd = new UnityEvent();
    public UnityEvent<Character> onCharacterDeath = new UnityEvent<Character>();
    public UnityEvent<string, float> onGameOver = new UnityEvent<string, float>(); // Message and countdown duration
    
    private List<Character> characters = new List<Character>();
    private List<Character> turnOrder = new List<Character>();
    private int currentTurnIndex = 0;
    private Character activeCharacter;
    private bool isGameOver = false;

    // Rewards accumulated from defeated enemies, paid out on victory
    private int pendingXp;
    private int pendingGold;
    private static readonly System.Random lootRng = new System.Random();
    
    [SerializeField] public UIManager uiManager;
    [SerializeField] private float gameOverCountdown = 5f;

    public bool canEndTurn => characters.All(c => c.MovementPoints == 0);

    // Read-only accessors for the UI bridge / HUD
    public IReadOnlyList<Character> AllCharacters => characters;
    public IReadOnlyList<Character> TurnOrder => turnOrder;
    public int CurrentRound { get; private set; } = 1;
    public int CurrentTurnIndex => currentTurnIndex;
    public bool IsGameOver => isGameOver;
    public string GameOverMessage { get; private set; } = "";
    public float GameOverCountdown => gameOverCountdown;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void InitializeGame(List<Character> spawnedCharacters)
    {
        characters = spawnedCharacters;
        
        CurrentRound = 1;
        // Sort characters by initiative (DOS2-style: from stat block)
        characters.Sort((a, b) => b.Initiative.CompareTo(a.Initiative));
        turnOrder = new List<Character>(characters);
        
        // Ensure we have characters before proceeding
        if (characters.Count > 0)
        {
            activeCharacter = characters[0];
            uiManager.UpdateCharacterInfo(activeCharacter);
            ProjectDungeons.UI.UIBridge.Instance?.ForceRefresh();
            
            // Wait a frame to ensure all components are properly initialized
            StartCoroutine(StartGameDelayed());
        }
        else
        {
            Debug.LogError("No characters available to start the game!");
        }
    }

    private IEnumerator StartGameDelayed()
    {
        // Wait for next frame to ensure all components are initialized
        yield return null;
        StartGame();
    }

    private void StartGame()
    {
        if (characters.Count > 0)
        {
            StartTurn();
        }
    }

    public void StartTurn()
    {
        if (isGameOver) return;

        // Skip turns of dead characters
        while (currentTurnIndex < turnOrder.Count && turnOrder[currentTurnIndex].IsDead)
        {
            currentTurnIndex++;
        }

        // If we've reached the end of the turn order, start a new round
        if (currentTurnIndex >= turnOrder.Count)
        {
            currentTurnIndex = 0;
            StartNewRound();
            return;
        }

        activeCharacter = turnOrder[currentTurnIndex];
        activeCharacter.StartTurn();
            
        onTurnStart.Invoke();
        uiManager.UpdateCharacterInfo(activeCharacter);
        uiManager.UpdateTurnOrder(turnOrder, currentTurnIndex);

        // Check if it's an enemy's turn
        Enemy enemy = activeCharacter as Enemy;
        if (enemy != null && !enemy.IsDead)
        {
            // Execute enemy turn automatically
            enemy.ExecuteTurn();
        }
        else if (!activeCharacter.IsDead)
        {
            // Automatically select the active character if it's a player character
            SelectionManager.Instance.SelectCharacter(activeCharacter);
        }
        else
        {
            // If the character is dead, skip their turn
            EndTurn();
        }
    }

    public void EndTurn()
    {
        if (isGameOver) return;

        onTurnEnd.Invoke();
        
        currentTurnIndex++;
        StartTurn();
    }

    private void StartNewRound()
    {
        if (isGameOver) return;

        // Remove dead characters from turn order
        turnOrder.RemoveAll(character => character.IsDead);
        
        // Check if game should end
        CheckGameEndConditions();
        
        if (!isGameOver)
        {
            CurrentRound++;
            foreach (var cell in HexGrid.All())
            {
                if (cell != null) cell.TickDurations();
            }
            foreach (var character in turnOrder)
            {
                if (!character.IsDead)
                {
                    // Reset any round-based stats here if needed
                }
            }
            StartTurn();
        }
    }

    public Character GetActiveCharacter()
    {
        return activeCharacter;
    }

    // Add this method to check if it's a specific character's turn
    public bool IsCharacterTurn(Character character)
    {
        return character == activeCharacter;
    }

    public void HandleCharacterDeath(Character character)
    {
        // Trigger death event
        onCharacterDeath.Invoke(character);

        // Accumulate rewards from defeated enemies (paid on victory)
        if (character is Enemy enemy && enemy.data is EnemyData enemyData)
        {
            pendingXp += enemyData.xpReward;
            pendingGold += enemyData.goldReward;
        }

        // Remove from lists
        characters.Remove(character);
        turnOrder.Remove(character);

        // Adjust current turn index if necessary
        if (currentTurnIndex >= turnOrder.Count)
        {
            currentTurnIndex = 0;
        }

        // If it was the active character's turn, end their turn
        if (character == activeCharacter)
        {
            EndTurn();
        }

        // Update UI
        uiManager.UpdateTurnOrder(turnOrder, currentTurnIndex);

        // Check win/lose conditions
        CheckGameEndConditions();
    }

    private void CheckGameEndConditions()
    {
        if (isGameOver) return;

        // Count remaining heroes and enemies
        int heroCount = characters.Count(c => !(c is Enemy));
        int enemyCount = characters.Count(c => c is Enemy);

        if (heroCount == 0)
        {
            StartGameOver("Game Over - Heroes Defeated!");
        }
        else if (enemyCount == 0)
        {
            AwardVictoryRewards();
            StartGameOver("Victory - All Enemies Defeated!");
        }
    }

    /// <summary>
    /// Pays out XP/gold/loot to the party on victory. XP goes to every
    /// surviving hero; gold and a rolled item go into the persistent GameState
    /// so they survive the scene reload.
    /// </summary>
    private void AwardVictoryRewards()
    {
        if (pendingXp <= 0 && pendingGold <= 0) return;

        foreach (var character in characters)
        {
            if (character == null || character.IsDead || character is Enemy) continue;
            character.AddExperience(pendingXp);
        }

        var state = GameState.Instance;
        state.AddGold(pendingGold);

        // Roll 1-2 pieces of loot (equipment from the item library)
        var defs = new List<ItemDefinition>();
        foreach (var def in ItemLibrary.GetAllDefinitions())
        {
            if (def is WeaponData || def is ArmorData) defs.Add(def);
        }

        int lootCount = 0;
        if (defs.Count > 0)
        {
            int rolls = UnityEngine.Random.Range(1, 3);
            for (int i = 0; i < rolls; i++)
            {
                var definition = defs[UnityEngine.Random.Range(0, defs.Count)];
                var loot = ItemGenerator.Generate(definition, lootRng);
                if (loot != null)
                {
                    state.AddItem(loot);
                    lootCount++;
                    Debug.Log($"[Loot] {loot.DisplayName} ({loot.quality}) worth {loot.GetValue()} gold");
                }
            }
        }

        // 30% chance for a skill scroll (new skills for the camp)
        var scrolls = ItemLibrary.GetScrolls();
        if (scrolls.Count > 0 && UnityEngine.Random.value < 0.3f)
        {
            var scroll = ItemGenerator.Generate(scrolls[UnityEngine.Random.Range(0, scrolls.Count)], lootRng);
            if (scroll != null)
            {
                state.AddItem(scroll);
                lootCount++;
                Debug.Log($"[Loot] {scroll.DisplayName}");
            }
        }

        // Record the journey result & advance Guild Quest progress
        bool allSurvived = characters.Count(c => !(c is Enemy) && c != null && !c.IsDead) >= state.party.Count;
        state.RecordExpeditionVictory(allSurvived);
        state.lastJourneyVictory = true;
        state.lastJourneyResult = $"Victory! Earned {pendingXp} XP and {pendingGold} gold" +
                                  (lootCount > 0 ? $" plus {lootCount} item{(lootCount > 1 ? "s" : "")}" : "");
        state.NotifyChanged();

        pendingXp = 0;
        pendingGold = 0;
    }

    private void StartGameOver(string message)
    {
        isGameOver = true;
        GameOverMessage = message;

        // Defeat: pay the penalty and head back to town (victory rewards were
        // already recorded by AwardVictoryRewards).
        if (message.StartsWith("Game Over") && GameState.Instance != null)
        {
            GameState.Instance.ApplyDefeatPenalty();
            GameState.Instance.lastJourneyResult = "The party was defeated... half your gold and all carried loot were lost.";
            GameState.Instance.NotifyChanged();
        }
        
        // Disable all character controls
        foreach (var character in FindObjectsOfType<Character>())
        {
            var movement = character.GetComponent<CharacterMovement>();
            if (movement != null)
                movement.enabled = false;
        }

        // Trigger game over event with message and countdown duration
        onGameOver.Invoke(message, gameOverCountdown);
        
        // Start countdown to restart
        StartCoroutine(GameOverCountdownRoutine());
    }

    private IEnumerator GameOverCountdownRoutine()
    {
        yield return new WaitForSeconds(gameOverCountdown);
        
        // Return to the town hub when it exists, otherwise reload the current scene
        if (GameState.Instance != null && Application.CanStreamedLevelBeLoaded("Town"))
        {
            SceneManager.LoadScene("Town");
        }
        else
        {
            Scene currentScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(currentScene.name);
        }
    }
} 