using System;
using System.Collections.Generic;
using ProjectDungeons.RPG;
using Scripts.Entities.Class;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectDungeons.UI
{
    // ----- Snapshot DTOs (serialized with JsonUtility) -----

    [Serializable]
    public class BattleSnapshot
    {
        public string phase = "idle";        // idle | battle | gameover
        public int round = 1;
        public string message = "";
        public float countdown;
        public int gold;
        public int selectedSkillIndex = -1;
        public bool muted;
        public bool paused;
        public List<CharacterSnapshot> party = new List<CharacterSnapshot>();
        public List<CharacterSnapshot> enemies = new List<CharacterSnapshot>();
        public List<TurnEntry> turnOrder = new List<TurnEntry>();
        public List<ConsumableSlotSnapshot> consumables = new List<ConsumableSlotSnapshot>();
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
        public int elevation;
        public string surface;
        public string cloud;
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
        public int aoeRadius;
        public int power;
        public string element;
        public string targetRule;
        public string surfaceApplied;
        public bool canUse;
        public string description;
    }

    [Serializable]
    public class ConsumableSlotSnapshot
    {
        public int inventoryIndex;
        public string name;
        public string kind;
        public int power;
        public int quantity;
        public string iconKey;
    }

    [Serializable]
    public class TurnEntry
    {
        public string name;
        public bool isActive;
        public bool isEnemy;
        public string portraitKey;
    }

    [Serializable]
    public class HoveredHexPayload
    {
        public bool valid;
        public int q;
        public int r;
        public string terrain;
        public int elevation;
        public string surface;
        public string cloud;
        public string occupantName;
        public bool isEnemy;
        public string highGroundHint;
        public string comboHint;
        public string barrelType;
    }

    [Serializable]
    public class FloatingTextEntry
    {
        public int id;
        public string text;
        public string kind;
        public float xPct;
        public float yPct;
    }

    [Serializable]
    public class FloatingTextPayload
    {
        public List<FloatingTextEntry> items = new List<FloatingTextEntry>();
    }

    /// <summary>
    /// The C# side of the OneJS battle HUD. Exposes JSON battle snapshots,
    /// hovered hex/surface/elevation inspection, floating combat text,
    /// consumables, icon lookups, and player actions.
    /// </summary>
    public class UIBridge : MonoBehaviour
    {
        private static UIBridge instance;
        private static bool applicationQuitting;

        public static UIBridge Instance
        {
            get
            {
                if (applicationQuitting) return null;
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("UIBridge");
                    instance = go.AddComponent<UIBridge>();
                }
                return instance;
            }
        }

        public event Action<string> OnStateChanged;
        public event Action<string> OnLogChanged;
        public event Action<string> OnFloatingText;

        private const int MaxLogEntries = 14;
        private readonly List<string> combatLog = new List<string>();
        private readonly List<FloatingTextEntry> pendingFloatingTexts = new List<FloatingTextEntry>();
        private int nextFloatingId = 1;
        private bool dirty = true;
        private float lastPushTime;
        private const float PushInterval = 0.08f;
        private SkillBarUI cachedSkillBar;
        private readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();
        private UnityAction<string, float> gameOverHandler;

        private int selectedSkillIndex = -1;
        private bool isPaused;

        #region Unity lifecycle

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            applicationQuitting = false;
            instance = this;

            var legacyCanvas = FindAnyObjectByType<Canvas>();
            if (legacyCanvas != null)
            {
                legacyCanvas.enabled = false;
                var raycaster = legacyCanvas.GetComponent<GraphicRaycaster>();
                if (raycaster != null) raycaster.enabled = false;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.onTurnStart.AddListener(OnTurnStarted);
                GameManager.Instance.onTurnEnd.AddListener(MarkDirty);
                gameOverHandler = (msg, cd) => MarkDirty();
                GameManager.Instance.onGameOver.AddListener(gameOverHandler);
            }
            if (EventManager.Instance != null)
            {
                EventManager.Instance.AddListener(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, OnStatChanged);
                EventManager.Instance.AddListener<OnAIAttackEventArgs>(GameEvents.ON_AI_ATTACK, OnAiAttack);
            }
            CombatSystem.OnFloatingText += HandleFloatingText;
        }

        private void OnApplicationQuit()
        {
            applicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            CombatSystem.OnFloatingText -= HandleFloatingText;
            var ev = EventManager.HasInstance ? EventManager.Instance : null;
            if (ev != null)
            {
                ev.RemoveListener(GameEvents.ON_CHARACTER_STAT_INFO_CHANGED, OnStatChanged);
                ev.RemoveListener<OnAIAttackEventArgs>(GameEvents.ON_AI_ATTACK, OnAiAttack);
            }
            if (GameManager.Instance != null)
            {
                GameManager.Instance.onTurnStart.RemoveListener(OnTurnStarted);
                GameManager.Instance.onTurnEnd.RemoveListener(MarkDirty);
                if (gameOverHandler != null)
                    GameManager.Instance.onGameOver.RemoveListener(gameOverHandler);
            }
        }

        private void OnTurnStarted()
        {
            selectedSkillIndex = -1;
            MarkDirty();
        }

        private void OnStatChanged(object sender, EventArgs args) => MarkDirty();

        private void OnAiAttack(object sender, OnAIAttackEventArgs args) => MarkDirty();

        private void MarkDirty() => dirty = true;

        public void ForceRefresh()
        {
            dirty = false;
            lastPushTime = Time.time;
            OnStateChanged?.Invoke(GetBattleStateJson());
        }

        private void Update()
        {
            HandleHotkeys();

            if (pendingFloatingTexts.Count > 0 && OnFloatingText != null)
            {
                OnFloatingText.Invoke(PollFloatingTextsJson());
            }

            if (!dirty) return;
            if (Time.time - lastPushTime < PushInterval) return;

            lastPushTime = Time.time;
            dirty = false;
            OnStateChanged?.Invoke(GetBattleStateJson());
        }

        private void HandleHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null || GameManager.Instance == null || GameManager.Instance.IsGameOver) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (selectedSkillIndex != -1)
                {
                    CancelSkill();
                    return;
                }
                TogglePause();
                return;
            }
            if (isPaused) return;

            var active = GameManager.Instance.GetActiveCharacter();
            if (active == null || active is Enemy) return;
            if (kb.spaceKey.wasPressedThisFrame)
            {
                EndTurn();
                return;
            }
            if (kb.digit1Key.wasPressedThisFrame) SelectSkill(0);
            else if (kb.digit2Key.wasPressedThisFrame) SelectSkill(1);
            else if (kb.digit3Key.wasPressedThisFrame) SelectSkill(2);
            else if (kb.digit4Key.wasPressedThisFrame) SelectSkill(3);
            else if (kb.digit5Key.wasPressedThisFrame) SelectSkill(4);
            else if (kb.digit6Key.wasPressedThisFrame) SelectSkill(5);
        }

        private void HandleFloatingText(Vector3 worldPos, string text, string kind)
        {
            var cam = Camera.main;
            float xPct = 50f;
            float yPct = 45f;
            if (cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(worldPos);
                if (sp.z > 0f && Screen.width > 0 && Screen.height > 0)
                {
                    xPct = Mathf.Clamp((sp.x / Screen.width) * 100f, 8f, 92f);
                    yPct = Mathf.Clamp((1f - sp.y / Screen.height) * 100f, 10f, 82f);
                }
            }

            pendingFloatingTexts.Add(new FloatingTextEntry
            {
                id = nextFloatingId++,
                text = text,
                kind = string.IsNullOrEmpty(kind) ? "damage" : kind,
                xPct = xPct,
                yPct = yPct
            });
        }

        #endregion

        #region Snapshot

        public string GetBattleStateJson()
        {
            var snapshot = new BattleSnapshot();

            if (GameManager.Instance == null)
            {
                snapshot.phase = "idle";
                return JsonUtility.ToJson(snapshot);
            }

            snapshot.phase = GameManager.Instance.IsGameOver ? "gameover" : "battle";
            snapshot.round = GameManager.Instance.CurrentRound;
            snapshot.message = GameManager.Instance.GameOverMessage;
            snapshot.countdown = GameManager.Instance.GameOverCountdown;
            snapshot.gold = GameState.Instance != null ? GameState.Instance.inventory.gold : 0;
            snapshot.selectedSkillIndex = selectedSkillIndex;
            snapshot.muted = SoundEffectsManager.HasInstance && SoundEffectsManager.Instance.IsMuted;
            snapshot.paused = isPaused;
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

            // Consumables from party inventory usable in combat
            if (GameState.Instance != null)
            {
                var items = GameState.Instance.inventory.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    var inst = items[i];
                    if (inst == null || !(inst.definition is ConsumableData cons) || !cons.usableInCombat) continue;
                    string iconKey = cons.icon != null ? "item." + cons.itemId : "icon.heart";
                    if (cons.icon != null) RegisterIcon(iconKey, cons.icon);
                    snapshot.consumables.Add(new ConsumableSlotSnapshot
                    {
                        inventoryIndex = i,
                        name = inst.DisplayName,
                        kind = cons.kind.ToString(),
                        power = cons.power,
                        quantity = 1,
                        iconKey = iconKey
                    });
                }
            }

            return JsonUtility.ToJson(snapshot);
        }

        public string PollFloatingTextsJson()
        {
            var payload = new FloatingTextPayload { items = new List<FloatingTextEntry>(pendingFloatingTexts) };
            pendingFloatingTexts.Clear();
            return JsonUtility.ToJson(payload);
        }

        public string GetHoveredHexJson()
        {
            var payload = new HoveredHexPayload();
            var sm = SelectionManager.Instance;
            var cell = sm != null ? sm.HoveredCell : null;
            if (cell == null) return JsonUtility.ToJson(payload);

            payload.valid = true;
            payload.q = cell.q;
            payload.r = cell.r;
            payload.terrain = cell.terrain.ToString();
            payload.elevation = cell.elevation;
            payload.surface = cell.surface != SurfaceType.None ? SurfaceInfo.GetDisplayName(cell.surface) : "";
            payload.cloud = cell.cloud != CloudType.None ? SurfaceInfo.GetDisplayName(cell.cloud) : "";

            var occupant = CombatSystem.FindCharacterOn(cell);
            if (occupant != null)
            {
                payload.occupantName = occupant.data != null ? occupant.data.characterName : occupant.name;
                payload.isEnemy = occupant is Enemy;
            }
            if (cell.barrel != null && !cell.barrel.isDestroyed)
                payload.barrelType = $"{SurfaceInfo.GetDisplayName(cell.barrel.payloadSurface)} Barrel";

            // High Ground + combo hint against active character & selected skill
            var active = GameManager.Instance != null ? GameManager.Instance.GetActiveCharacter() : null;
            if (active != null && active.CurrentTile != null)
            {
                SkillDefinition selectedSkill = selectedSkillIndex > 0 ? active.GetEquippedSkill(selectedSkillIndex - 1) : null;
                int range = selectedSkillIndex == 0 ? active.BasicAttackRange : (selectedSkill != null ? selectedSkill.range : 1);
                if (range > 1 && selectedSkillIndex >= 0 && occupant != null && occupant is Enemy)
                {
                    int diff = active.CurrentTile.elevation - cell.elevation;
                    if (diff > 0) payload.highGroundHint = $"+{Mathf.Min(30, diff * 15)}% High Ground";
                    else if (diff < 0) payload.highGroundHint = "-10% Low Ground";
                }

                if (selectedSkill != null)
                {
                    if (selectedSkill.element == SkillElement.Fire && (cell.surface == SurfaceType.Oil || cell.surface == SurfaceType.Poison || cell.cloud == CloudType.PoisonCloud))
                        payload.comboHint = "COMBO: Chain Explosion!";
                    else if (selectedSkill.element == SkillElement.Air && (SurfaceInfo.IsConductive(cell.surface) || cell.cloud == CloudType.Steam))
                        payload.comboHint = "COMBO: 2x Electrify + Stun!";
                    else if (selectedSkill.element == SkillElement.Fire && cell.surface == SurfaceType.Water)
                        payload.comboHint = "COMBO: Steam Cloud";
                    else if (selectedSkill.element == SkillElement.Water && (cell.surface == SurfaceType.Water || cell.cloud == CloudType.Steam))
                        payload.comboHint = "COMBO: Freeze Surface";
                }
            }

            return JsonUtility.ToJson(payload);
        }

        private static string ResolveDisplayClass(Character character)
        {
            if (character == null || character.data == null) return "";
            if (character is Enemy)
            {
                string n = character.data.characterName ?? "";
                if (n.Contains("Bear")) return "Apex Beast";
                if (n.Contains("Warrior")) return "Undead Warrior";
                if (n.Contains("Rogue")) return "Undead Rogue";
                if (n.Contains("Archer")) return "Undead Archer";
                if (n.Contains("Mage")) return "Undead Mage";
                return "Hostile";
            }
            return character.data.characterType.ToString();
        }

        private CharacterSnapshot BuildCharacterSnapshot(Character character)
        {
            var snap = new CharacterSnapshot
            {
                name = character.data != null ? character.data.characterName : character.name,
                characterClass = ResolveDisplayClass(character),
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
                elevation = character.CurrentTile != null ? character.CurrentTile.elevation : 0,
                surface = character.CurrentTile != null && character.CurrentTile.surface != SurfaceType.None ? SurfaceInfo.GetDisplayName(character.CurrentTile.surface) : "",
                cloud = character.CurrentTile != null && character.CurrentTile.cloud != CloudType.None ? SurfaceInfo.GetDisplayName(character.CurrentTile.cloud) : "",
                isActive = GameManager.Instance.IsCharacterTurn(character),
                isDead = character.IsDead,
                isEnemy = character is Enemy,
                portraitKey = character.data != null ? "portrait." + character.data.characterName.ToLowerInvariant() : ""
            };

            RegisterIcon(snap.portraitKey, character.data != null ? character.data.characterIcon : null);

            foreach (var status in character.Statuses)
                snap.statuses.Add(status.effect.ToString());

            snap.skills.Add(new SkillSlotSnapshot
            {
                index = 0,
                id = "basic",
                name = character.data != null ? character.data.attackName : "Attack",
                iconKey = "skill.basic",
                apCost = 2,
                cooldown = character.GetSkillCooldown(0),
                range = character.BasicAttackRange,
                aoeRadius = 0,
                power = character.GetBasicAttackPower(),
                element = "Physical",
                targetRule = "Enemy",
                surfaceApplied = "",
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
                    aoeRadius = skill.aoeRadius,
                    power = character.GetSkillPower(skill),
                    element = skill.element.ToString(),
                    targetRule = skill.targetRule.ToString(),
                    surfaceApplied = skill.surfaceApplied != SurfaceType.None ? SurfaceInfo.GetDisplayName(skill.surfaceApplied) : "",
                    canUse = character.CanUseSkill(i),
                    description = skill.description
                });
                RegisterIcon("skill." + skill.skillId, skill.icon);
            }

            return snap;
        }

        #endregion

        #region Actions (called from JS)

        public void SelectSkill(int index)
        {
            var character = GameManager.Instance != null ? GameManager.Instance.GetActiveCharacter() : null;
            if (character == null || character.IsDead || !character.CanUseSkill(index)) return;

            SoundEffectsManager.Instance?.PlayUiClick();
            if (selectedSkillIndex == index)
            {
                CancelSkill();
                return;
            }

            selectedSkillIndex = index;
            int range = index == 0 ? character.BasicAttackRange : character.GetEquippedSkill(index - 1) != null ? character.GetEquippedSkill(index - 1).range : 0;
            SelectionManager.Instance.SetSelectionMode(SelectionMode.TargetSelect, range);
            MarkDirty();
        }

        public void CancelSkill()
        {
            selectedSkillIndex = -1;
            if (HexMarkerManager.Instance != null) HexMarkerManager.Instance.ClearAoePreview();
            if (SelectionManager.Instance != null)
                SelectionManager.Instance.SetSelectionMode(SelectionMode.Move);
            MarkDirty();
        }

        public int GetSelectedSkillIndex() => selectedSkillIndex;

        public void TryUseSkillOnCell(HexCell targetCell)
        {
            var character = GameManager.Instance != null ? GameManager.Instance.GetActiveCharacter() : null;
            if (character == null || targetCell == null || selectedSkillIndex == -1) return;

            int range = selectedSkillIndex == 0 ? character.BasicAttackRange : character.GetEquippedSkill(selectedSkillIndex - 1) != null ? character.GetEquippedSkill(selectedSkillIndex - 1).range : 0;
            if (Character.HexDistance(character.CurrentTile, targetCell) > range) return;

            if (character.UseSkillOnCell(selectedSkillIndex, targetCell))
            {
                selectedSkillIndex = -1;
                if (HexMarkerManager.Instance != null) HexMarkerManager.Instance.ClearAoePreview();
                if (SelectionManager.Instance != null)
                    SelectionManager.Instance.SetSelectionMode(SelectionMode.Move);
                MarkDirty();
            }
        }

        public void UseConsumable(int inventoryIndex)
        {
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
            var active = GameManager.Instance.GetActiveCharacter();
            var state = GameState.Instance;
            if (active == null || active is Enemy || active.IsDead || state == null) return;
            if (inventoryIndex < 0 || inventoryIndex >= state.inventory.Items.Count) return;

            var inst = state.inventory.Items[inventoryIndex];
            if (inst == null || !(inst.definition is ConsumableData cons) || !cons.usableInCombat) return;
            if (!active.TrySpendActionPoints(1)) return;

            Vector3 txtPos = active.transform.position + Vector3.up * 2f;
            switch (cons.kind)
            {
                case ConsumableKind.Health:
                    CombatSystem.Heal(active, cons.power);
                    break;
                case ConsumableKind.Armor:
                    active.RestoreVitals(active.CurrentHealth,
                        Mathf.Min(active.MaxPhysicalArmor, active.CurrentPhysicalArmor + cons.power),
                        Mathf.Min(active.MaxMagicArmor, active.CurrentMagicArmor + cons.power));
                    CombatSystem.EmitFloatingText(txtPos, $"+{cons.power} ARMOR", "heal");
                    break;
                case ConsumableKind.ActionPoint:
                    active.RestoreActionPoints(cons.power);
                    CombatSystem.EmitFloatingText(txtPos, $"+{cons.power} AP", "combo");
                    break;
                case ConsumableKind.CureStatuses:
                    active.Statuses.RemoveAll(s => cons.cures.Contains(s.effect));
                    CombatSystem.EmitFloatingText(txtPos, "CURED!", "heal");
                    break;
            }

            SoundEffectsManager.Instance?.PlayPotion();
            state.inventory.RemoveItem(inst);
            PushLog($"{active.data.characterName} used {inst.DisplayName}");
            MarkDirty();
        }

        public void ToggleMute()
        {
            SoundEffectsManager.Instance?.ToggleMute();
            MarkDirty();
        }

        public void TogglePause()
        {
            SoundEffectsManager.Instance?.PlayUiClick();
            isPaused = !isPaused;
            MarkDirty();
        }

        public string GetSettingsJson() => GameSettingsHelper.GetSettingsJson();

        public void ApplySettings(float sfxVol, float musicVol, bool muted, int qualityIdx, int resIdx)
        {
            GameSettingsHelper.ApplySettings(sfxVol, musicVol, muted, qualityIdx, resIdx);
            MarkDirty();
        }

        public void ApplyFullSettings(float sfxVol, float musicVol, bool muted, int qualityIdx, int resIdx, int displayMode, int msaaLevel, float renderScale, bool vsync)
        {
            GameSettingsHelper.ApplyFullSettings(sfxVol, musicVol, muted, qualityIdx, resIdx, displayMode, msaaLevel, renderScale, vsync);
            MarkDirty();
        }

        public void OpenMainMenu()
        {
            SoundEffectsManager.Instance?.PlayUiClick();
            if (GameState.Instance != null) GameState.Instance.showMainMenu = true;
            if (Application.CanStreamedLevelBeLoaded("Town"))
                UnityEngine.SceneManagement.SceneManager.LoadScene("Town");
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void EndTurn()
        {
            SoundEffectsManager.Instance?.PlayUiClick();
            selectedSkillIndex = -1;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameOver)
                GameManager.Instance.EndTurn();
        }

        public void OrbitCamera(float degrees)
        {
            CameraController.Instance?.OrbitBy(degrees);
        }

        public void ResetCamera()
        {
            CameraController.Instance?.ResetOrbit();
        }

        public void ReturnToTown()
        {
            SoundEffectsManager.Instance?.PlayUiClick();
            if (Application.CanStreamedLevelBeLoaded("Town"))
                UnityEngine.SceneManagement.SceneManager.LoadScene("Town");
        }

        public void RetreatToTown()
        {
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
            SoundEffectsManager.Instance?.PlayUiClick();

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

        public Sprite GetIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            if (iconCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            if (key == "brand.logo")
            {
                var logo = Resources.Load<Sprite>("Branding/HexHeroesGameLogo");
                if (logo != null) { iconCache[key] = logo; return logo; }
            }

            var catalog = IconCatalog.Instance;
            var sprite = catalog != null ? catalog.Get(key) : null;

            if (sprite == null && key.StartsWith("portrait."))
                sprite = ResolvePortraitFromCatalog(key.Substring("portrait.".Length));

            if (sprite == null) return null;

            iconCache[key] = sprite;
            return sprite;
        }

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
