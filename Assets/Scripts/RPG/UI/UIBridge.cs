using System;
using System.Collections.Generic;
using ProjectDungeons.RPG;
using Scripts.Entities.Class;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ProjectDungeons.UI
{
    // ----- Snapshot DTOs (serialized with JsonUtility) -----

    [Serializable]
    public class BattleSnapshot
    {
        public string phase = "idle";        // idle | battle | gameover
        public string message = "";
        public float countdown;
        public int gold;
        public List<CharacterSnapshot> party = new List<CharacterSnapshot>();
        public List<CharacterSnapshot> enemies = new List<CharacterSnapshot>();
        public List<TurnEntry> turnOrder = new List<TurnEntry>();
        public List<string> log = new List<string>();
    }

    [Serializable]
    public class CharacterSnapshot
    {
        public string name;
        public string characterClass;
        public int level;
        public int hp;
        public int maxHp;
        public int physArmor;
        public int maxPhysArmor;
        public int magicArmor;
        public int maxMagicArmor;
        public int ap;
        public int maxAp;
        public int mp;
        public int maxMp;
        public bool isActive;
        public bool isDead;
        public bool isEnemy;
        public string portraitKey;
        public List<string> statuses = new List<string>();
        public List<SkillSlotSnapshot> skills = new List<SkillSlotSnapshot>();
    }

    [Serializable]
    public class SkillSlotSnapshot
    {
        public int index;                    // 0 = basic attack
        public string id;
        public string name;
        public string iconKey;
        public int apCost;
        public int cooldown;
        public int range;
        public bool canUse;
        public string description;
    }

    [Serializable]
    public class TurnEntry
    {
        public string name;
        public bool isActive;
        public bool isEnemy;
        public string portraitKey;
    }

    /// <summary>
    /// The C# side of the OneJS battle HUD. Exposes a JSON battle snapshot
    /// (pushed via OnStateChanged when anything changes, and pollable), icon
    /// lookups for the 6000FantasyIcons/GUI_Parts catalog, and player actions
    /// that drive the existing game logic (SkillBarUI selection flow,
    /// GameManager.EndTurn). Lives in its own namespace so OneJS can reach it
    /// as CS.ProjectDungeons.UI.UIBridge.
    /// </summary>
    public class UIBridge : MonoBehaviour
    {
        private static UIBridge instance;

        public static UIBridge Instance
        {
            get
            {
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("UIBridge");
                    instance = go.AddComponent<UIBridge>();
                }
                return instance;
            }
        }

        /// <summary>Pushed with the latest JSON snapshot whenever battle state changes.</summary>
        public event Action<string> OnStateChanged;

        /// <summary>Combat log feed (latest first, capped).</summary>
        public event Action<string> OnLogChanged;

        private const int MaxLogEntries = 12;
        private readonly List<string> combatLog = new List<string>();
        private bool dirty = true;
        private float lastPushTime;
        private const float PushInterval = 0.1f;
        private SkillBarUI cachedSkillBar;
        private readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
        private UnityAction<string, float> gameOverHandler;

        // OneJS HUD owns the skill-selection state (the legacy UGUI skill bar
        // only has 3 buttons and can't represent the full loadout).
        private int selectedSkillIndex = -1;

        #region Unity lifecycle

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            // The OneJS HUD replaces the legacy UGUI canvas: disable its
            // rendering + raycasting so it neither draws over the new UI nor
            // eats pointer events. Keep the GameObject ACTIVE — the SkillBarUI
            // logic lives under the canvas and must keep running.
            var legacyCanvas = FindAnyObjectByType<Canvas>();
            if (legacyCanvas != null)
            {
                legacyCanvas.enabled = false;
                var raycaster = legacyCanvas.GetComponent<GraphicRaycaster>();
                if (raycaster != null) raycaster.enabled = false;
            }

            // Mark dirty on every meaningful battle event
            if (GameManager.Instance != null)
            {
                GameManager.Instance.onTurnStart.AddListener(MarkDirty);
                GameManager.Instance.onTurnEnd.AddListener(MarkDirty);
                gameOverHandler = (msg, cd) => MarkDirty();
                GameManager.Instance.onGameOver.AddListener(gameOverHandler);
            }
            EventManager.Instance.AddListener(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, OnStatChanged);
            EventManager.Instance.AddListener<OnAIAttackEventArgs>(GameEvents.ON_AI_ATTACK, OnAiAttack);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.onTurnStart.RemoveListener(MarkDirty);
                GameManager.Instance.onTurnEnd.RemoveListener(MarkDirty);
                if (gameOverHandler != null)
                    GameManager.Instance.onGameOver.RemoveListener(gameOverHandler);
            }
            EventManager.Instance.RemoveListener(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, OnStatChanged);
            EventManager.Instance.RemoveListener<OnAIAttackEventArgs>(GameEvents.ON_AI_ATTACK, OnAiAttack);
        }

        private void OnStatChanged(object sender, EventArgs args) => MarkDirty();

        private void OnAiAttack(object sender, OnAIAttackEventArgs args) => MarkDirty();

        private void MarkDirty() => dirty = true;

        private void Update()
        {
            if (!dirty) return;
            if (Time.time - lastPushTime < PushInterval) return;

            lastPushTime = Time.time;
            dirty = false;
            OnStateChanged?.Invoke(GetBattleStateJson());
        }

        #endregion

        #region Snapshot

        /// <summary>JSON snapshot of the whole battle (polled by JS as a fallback).</summary>
        public string GetBattleStateJson()
        {
            var snapshot = new BattleSnapshot();

            if (GameManager.Instance == null)
            {
                snapshot.phase = "idle";
                return JsonUtility.ToJson(snapshot);
            }

            snapshot.phase = GameManager.Instance.IsGameOver ? "gameover" : "battle";
            snapshot.message = GameManager.Instance.GameOverMessage;
            snapshot.countdown = GameManager.Instance.GameOverCountdown;
            snapshot.gold = GameState.Instance != null ? GameState.Instance.inventory.gold : 0;
            snapshot.log = new List<string>(combatLog);

            var turnOrder = GameManager.Instance.TurnOrder;
            for (int i = 0; i < turnOrder.Count; i++)
            {
                snapshot.turnOrder.Add(new TurnEntry
                {
                    name = turnOrder[i].data != null ? turnOrder[i].data.characterName : turnOrder[i].name,
                    isActive = i == GameManager.Instance.CurrentTurnIndex,
                    isEnemy = turnOrder[i] is Enemy,
                    portraitKey = turnOrder[i].data != null ? "portrait." + turnOrder[i].data.characterName.ToLowerInvariant() : ""
                });
            }

            foreach (var character in GameManager.Instance.AllCharacters)
            {
                if (character == null) continue;
                var snap = BuildCharacterSnapshot(character);
                if (character is Enemy) snapshot.enemies.Add(snap);
                else snapshot.party.Add(snap);
            }

            return JsonUtility.ToJson(snapshot);
        }

        private CharacterSnapshot BuildCharacterSnapshot(Character character)
        {
            var snap = new CharacterSnapshot
            {
                name = character.data != null ? character.data.characterName : character.name,
                characterClass = character.data != null ? character.data.characterType.ToString() : "",
                level = character.Level,
                hp = character.CurrentHealth,
                maxHp = character.MaxHealth,
                physArmor = character.CurrentPhysicalArmor,
                maxPhysArmor = character.MaxPhysicalArmor,
                magicArmor = character.CurrentMagicArmor,
                maxMagicArmor = character.MaxMagicArmor,
                ap = character.ActionPoints,
                maxAp = character.MaxActionPoints,
                mp = character.MovementPoints,
                maxMp = character.MaxMovementPoints,
                isActive = GameManager.Instance.IsCharacterTurn(character),
                isDead = character.IsDead,
                isEnemy = character is Enemy,
                portraitKey = character.data != null ? "portrait." + character.data.characterName.ToLowerInvariant() : ""
            };

            // Register the assigned portrait sprite (if any) for the icon cache
            RegisterIcon(snap.portraitKey, character.data != null ? character.data.characterIcon : null);

            foreach (var status in character.Statuses)
                snap.statuses.Add(status.effect.ToString());

            // Loadout: 0 = basic attack, then equipped skills
            snap.skills.Add(new SkillSlotSnapshot
            {
                index = 0,
                id = "basic",
                name = character.data != null ? character.data.attackName : "Attack",
                iconKey = "skill.basic",
                apCost = 2,
                cooldown = character.GetSkillCooldown(0),
                range = 1,
                canUse = character.CanUseSkill(0),
                description = "Basic attack with your equipped weapon."
            });

            for (int i = 1; i <= character.MaxEquippedSkills; i++)
            {
                var skill = character.GetEquippedSkill(i - 1);
                if (skill == null) continue;
                snap.skills.Add(new SkillSlotSnapshot
                {
                    index = i,
                    id = skill.skillId,
                    name = skill.skillName,
                    iconKey = "skill." + skill.skillId,
                    apCost = skill.apCost,
                    cooldown = character.GetSkillCooldown(i),
                    range = skill.range,
                    canUse = character.CanUseSkill(i),
                    description = skill.description
                });
                RegisterIcon("skill." + skill.skillId, skill.icon);
            }

            return snap;
        }

        #endregion

        #region Actions (called from JS)

        /// <summary>Selects a skill slot on the active character (0 = basic attack).</summary>
        public void SelectSkill(int index)
        {
            var character = GameManager.Instance != null ? GameManager.Instance.GetActiveCharacter() : null;
            if (character == null || character.IsDead || !character.CanUseSkill(index)) return;

            if (selectedSkillIndex == index)
            {
                CancelSkill();
                return;
            }

            selectedSkillIndex = index;
            int range = index == 0 ? character.BasicAttackRange : character.GetEquippedSkill(index - 1) != null ? character.GetEquippedSkill(index - 1).range : 0;
            SelectionManager.Instance.SetSelectionMode(SelectionMode.TargetSelect, range);
        }

        /// <summary>Cancels the current skill selection / targeting mode.</summary>
        public void CancelSkill()
        {
            selectedSkillIndex = -1;
            if (SelectionManager.Instance != null)
                SelectionManager.Instance.SetSelectionMode(SelectionMode.Move);
        }

        /// <summary>The currently selected skill slot (-1 = none). Used by SelectionManager.</summary>
        public int GetSelectedSkillIndex() => selectedSkillIndex;

        /// <summary>Resolves a click on a hex while a skill is selected (called by SelectionManager).</summary>
        public void TryUseSkillOnCell(HexCell targetCell)
        {
            var character = GameManager.Instance != null ? GameManager.Instance.GetActiveCharacter() : null;
            if (character == null || targetCell == null || selectedSkillIndex == -1) return;

            int range = selectedSkillIndex == 0 ? character.BasicAttackRange : character.GetEquippedSkill(selectedSkillIndex - 1) != null ? character.GetEquippedSkill(selectedSkillIndex - 1).range : 0;
            if (Character.HexDistance(character.CurrentTile, targetCell) > range) return;

            if (character.UseSkillOnCell(selectedSkillIndex, targetCell))
            {
                selectedSkillIndex = -1;
                if (SelectionManager.Instance != null)
                    SelectionManager.Instance.SetSelectionMode(SelectionMode.Move);
            }
        }

        /// <summary>Ends the active character's turn.</summary>
        public void EndTurn()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameOver)
                GameManager.Instance.EndTurn();
        }

        /// <summary>Returns to the town hub after a battle (victory button).</summary>
        public void ReturnToTown()
        {
            if (Application.CanStreamedLevelBeLoaded("Town"))
                UnityEngine.SceneManagement.SceneManager.LoadScene("Town");
        }

        /// <summary>Retreats to town: no rewards, no penalty — the party just leaves.</summary>
        public void RetreatToTown()
        {
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;

            var state = GameState.Instance;
            if (state != null)
            {
                state.lastJourneyVictory = false;
                state.lastJourneyResult = "The party retreated from the journey — no rewards earned.";
                state.NotifyChanged();
            }

            if (Application.CanStreamedLevelBeLoaded("Town"))
                UnityEngine.SceneManagement.SceneManager.LoadScene("Town");
        }

        /// <summary>Combat log entry (called from the combat system).</summary>
        public static void PushLog(string message)
        {
            if (instance == null) return;
            instance.combatLog.Insert(0, message);
            if (instance.combatLog.Count > MaxLogEntries)
                instance.combatLog.RemoveRange(MaxLogEntries, instance.combatLog.Count - MaxLogEntries);
            instance.OnLogChanged?.Invoke(instance.GetLogJson());
            instance.MarkDirty();
        }

        public string GetLogJson()
        {
            return JsonUtility.ToJson(new LogPayload { entries = combatLog });
        }

        [Serializable]
        public class LogPayload
        {
            public List<string> entries = new List<string>();
        }

        #endregion

        #region Icons

        /// <summary>Resolves a Sprite by catalog key ("skill.fireball", "gui.button", ...).</summary>
        public Sprite GetIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            if (iconCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var catalog = IconCatalog.Instance;
            var sprite = catalog != null ? catalog.Get(key) : null;

            // Portraits: no exact catalog key exists ("portrait.rogue"), so resolve
            // by name-matching against the avatar/character icon folders.
            if (sprite == null && key.StartsWith("portrait."))
                sprite = ResolvePortraitFromCatalog(key.Substring("portrait.".Length));

            if (sprite == null) return null;

            iconCache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// Finds a portrait by fuzzy name matching: tries the full name, then
        /// each word, scoring avatar/character/no-background keys above armor,
        /// weapon and other icon categories.
        /// </summary>
        private static Sprite ResolvePortraitFromCatalog(string name)
        {
            var catalog = IconCatalog.Instance;
            if (catalog == null) return null;

            var tokens = new List<string> { name };
            foreach (var word in name.Split(new[] { ' ', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.Length >= 3 && !tokens.Contains(word)) tokens.Add(word);
            }

            foreach (var token in tokens)
            {
                var keys = catalog.FindKeys(token, 60);
                string best = null;
                int bestScore = -1;
                foreach (var key in keys)
                {
                    int score = 0;
                    if (key.Contains("avatar")) score += 4;
                    if (key.Contains("character")) score += 3;
                    if (key.Contains("nobg")) score += 2;
                    if (key.Contains("withbackground") || key.Contains("standart")) score -= 2;
                    if (key.Contains("armoricons") || key.Contains("weaponicons") || key.Contains("skillsicons") ||
                        key.Contains("medievalicons") || key.Contains("professionicons") || key.Contains("buildingicons"))
                        score -= 4;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = key;
                    }
                }
                if (best != null) return catalog.Get(best);
            }
            return null;
        }

        private void RegisterIcon(string key, Sprite sprite)
        {
            if (sprite != null && !iconCache.ContainsKey(key))
                iconCache[key] = sprite;
        }

        #endregion

        private SkillBarUI FindSkillBar()
        {
            if (cachedSkillBar == null)
                cachedSkillBar = FindAnyObjectByType<SkillBarUI>(FindObjectsInactive.Include);
            return cachedSkillBar;
        }
    }
}
