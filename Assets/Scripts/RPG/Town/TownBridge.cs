using System;
using System.Collections.Generic;
using ProjectDungeons.RPG;
using ProjectDungeons.Town;
using UnityEngine;

namespace ProjectDungeons.UI
{
    // ----- Town snapshot DTOs -----

    [Serializable]
    public class TownSnapshot
    {
        public int gold;
        public bool showMainMenu = true;
        public List<string> buffs = new List<string>();
        public string lastResult = "";
        public bool lastVictory;
        public List<MemberInfo> party = new List<MemberInfo>();
        public List<ItemInfo> inventory = new List<ItemInfo>();
        public List<ItemInfo> stock = new List<ItemInfo>();
        public List<ItemInfo> armoryStock = new List<ItemInfo>();
        public List<ItemInfo> apothecaryStock = new List<ItemInfo>();
        public List<QuestInfo> quests = new List<QuestInfo>();
    }

    [Serializable]
    public class QuestInfo
    {
        public string id;
        public string title;
        public string description;
        public int progress;
        public int targetCount;
        public int goldReward;
        public string rewardQuality;
        public string rewardColor;
        public bool accepted;
        public bool completed;
        public bool claimed;
    }

    [Serializable]
    public class MemberInfo
    {
        public int memberIndex;
        public string name;
        public string characterClass;
        public int level;
        public int xp;
        public int xpToNext;
        public int hp;
        public int maxHp;
        public int physArmor;
        public int magicArmor;
        public int attackPower;
        public int critPct;
        public int attributePoints;
        public int skillPoints;
        public int maxEquippedSkills;
        public int[] attributes = new int[6];
        public string portraitKey;
        public List<ItemInfo> equipment = new List<ItemInfo>(); // 5 entries (MainHand..Feet), null-safe
        public List<SkillInfo> learnedSkills = new List<SkillInfo>();
        public List<SkillInfo> equippedSkills = new List<SkillInfo>();
        public List<SkillTreeNodeInfo> skillTree = new List<SkillTreeNodeInfo>();
    }

    [Serializable]
    public class SkillTreeNodeInfo
    {
        public string nodeId;
        public string title;
        public string description;
        public string branch;
        public int tier;
        public string prerequisiteId;
        public bool isPassive;
        public string skillId;
        public string iconKey;
        public bool unlocked;
        public bool canUnlock;
    }

    [Serializable]
    public class ItemInfo
    {
        public string name;
        public string quality;
        public string qualityColor;
        public string iconKey;
        public int value;
        public int sellValue;
        public int upgradeLevel;
        public int forgeCost;
        public int reforgeCost;
        public string slotName;
        public string baseStats;
        public string kind;         // weapon/armor/consumable/scroll
        public string modifiers;    // human-readable modifier summary
    }

    [Serializable]
    public class SkillInfo
    {
        public string id;
        public string name;
        public string iconKey;
        public int apCost;
        public int range;
        public string description;
    }

    /// <summary>
    /// OneJS bridge for the town UI. Reads town state as JSON (pushed on
    /// change, pollable) and forwards player actions to TownManager.
    /// </summary>
    public class TownBridge : MonoBehaviour
    {
        private static TownBridge instance;
        private static bool applicationQuitting;

        public static TownBridge Instance
        {
            get
            {
                if (applicationQuitting) return null;
                if (instance == null && Application.isPlaying)
                {
                    var go = new GameObject("TownBridge");
                    instance = go.AddComponent<TownBridge>();
                }
                return instance;
            }
        }

        public event Action<string> OnStateChanged;

        private bool dirty = true;
        private float lastPushTime;
        private const float PushInterval = 0.1f;
        private static readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            applicationQuitting = false;
            instance = this;

            if (GameState.Instance != null)
                GameState.Instance.OnStateChanged += OnGameStateChanged;
        }

        private void OnApplicationQuit()
        {
            applicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (GameState.Instance != null)
                GameState.Instance.OnStateChanged -= OnGameStateChanged;
        }

        private void OnGameStateChanged() => dirty = true;

        private void Update()
        {
            if (!dirty) return;
            if (Time.time - lastPushTime < PushInterval) return;

            lastPushTime = Time.time;
            dirty = false;
            OnStateChanged?.Invoke(GetTownStateJson());
        }

        #region Snapshot

        public string GetTownStateJson()
        {
            var snapshot = new TownSnapshot();
            var state = GameState.Instance;
            if (state == null) return JsonUtility.ToJson(snapshot);

            snapshot.gold = state.inventory.gold;
            snapshot.showMainMenu = state.showMainMenu;
            snapshot.buffs = new List<string>(state.journeyBuffs);
            snapshot.lastResult = state.lastJourneyResult;
            snapshot.lastVictory = state.lastJourneyVictory;

            for (int i = 0; i < state.party.Count; i++)
            {
                var member = state.party[i];
                if (member == null || member.data == null) continue;

                var info = new MemberInfo
                {
                    memberIndex = i,
                    name = member.data.characterName,
                    characterClass = member.data.characterType.ToString(),
                    level = member.level,
                    xp = member.xp,
                    xpToNext = CharacterStats.XpRequiredForLevel(member.level),
                    attributePoints = member.attributePoints,
                    skillPoints = member.skillPoints,
                    maxEquippedSkills = member.GetEffectiveMaxEquippedSkills(),
                    portraitKey = "portrait." + member.data.characterName.ToLowerInvariant(),
                };

                member.EnsureRootTreeNode();
                var treeNodes = SkillTreeLibrary.GetTree(member.data.characterType);
                foreach (var node in treeNodes)
                {
                    bool unlocked = member.unlockedTreeNodes.Contains(node.nodeId);
                    bool prereqMet = string.IsNullOrEmpty(node.prerequisiteId) || member.unlockedTreeNodes.Contains(node.prerequisiteId);
                    info.skillTree.Add(new SkillTreeNodeInfo
                    {
                        nodeId = node.nodeId,
                        title = node.title,
                        description = node.description,
                        branch = node.branch,
                        tier = node.tier,
                        prerequisiteId = node.prerequisiteId ?? "",
                        isPassive = node.isPassive,
                        skillId = node.skillId ?? "",
                        iconKey = node.iconKey ?? "",
                        unlocked = unlocked,
                        canUnlock = !unlocked && prereqMet && member.skillPoints > 0
                    });
                }

                for (int a = 0; a < 6; a++)
                    info.attributes[a] = member.data.GetBaseAttributeValue((AttributeType)a) + member.attributeBonuses[a];

                var equipment = member.BuildEquipment();
                var previewStats = member.data.CreateStats();
                previewStats.SetLevel(member.level);
                for (int a = 0; a < 6; a++)
                    previewStats.SetBaseAttribute((AttributeType)a, info.attributes[a]);
                foreach (var mod in equipment.GetAllModifiers()) previewStats.AddModifier(mod);
                info.maxHp = previewStats.MaxVitality;
                info.hp = member.currentHealth >= 0 ? Mathf.Min(member.currentHealth, info.maxHp) : info.maxHp;
                info.physArmor = member.data.maxPhysicalArmor + previewStats.TotalPhysicalArmor;
                info.magicArmor = member.data.maxMagicArmor + previewStats.TotalMagicArmor;
                var wpn = equipment.GetPrimaryWeapon();
                int wpnBase = wpn != null ? wpn.baseDamage + (equipment.mainHand != null ? equipment.mainHand.upgradeLevel * 3 : 0) : member.data.attackDamage;
                var scaling = wpn != null ? wpn.scalingAttribute : AttributeType.Strength;
                info.attackPower = Mathf.Max(1, Mathf.RoundToInt(wpnBase * previewStats.GetDamageMultiplier(scaling)));
                info.critPct = Mathf.RoundToInt(previewStats.CritChance * 100f);

                for (int slot = 0; slot < 5; slot++)
                {
                    var item = equipment.GetItem((ItemSlot)slot);
                    info.equipment.Add(item != null ? BuildItemInfo(item, includeValues: true) : null);
                }

                foreach (var skill in member.learnedSkills)
                {
                    if (skill == null) continue;
                    info.learnedSkills.Add(new SkillInfo
                    {
                        id = skill.skillId,
                        name = skill.skillName,
                        iconKey = "skill." + skill.skillId,
                        apCost = skill.apCost,
                        range = skill.range,
                        description = skill.description
                    });
                }
                foreach (var skill in member.equippedSkills)
                {
                    if (skill == null) continue;
                    info.equippedSkills.Add(new SkillInfo
                    {
                        id = skill.skillId,
                        name = skill.skillName,
                        iconKey = "skill." + skill.skillId,
                        apCost = skill.apCost,
                        range = skill.range,
                        description = skill.description
                    });
                }

                snapshot.party.Add(info);
            }

            foreach (var item in state.inventory.Items)
            {
                if (item != null) snapshot.inventory.Add(BuildItemInfo(item, includeValues: true));
            }
            foreach (var item in state.marketStock)
            {
                if (item != null) snapshot.stock.Add(BuildItemInfo(item, includeValues: true));
            }
            foreach (var item in state.armoryStock)
            {
                if (item != null) snapshot.armoryStock.Add(BuildItemInfo(item, includeValues: true));
            }
            foreach (var item in state.apothecaryStock)
            {
                if (item != null) snapshot.apothecaryStock.Add(BuildItemInfo(item, includeValues: true));
            }
            state.EnsureStarterFundsAndQuests();
            foreach (var q in state.quests)
            {
                if (q == null) continue;
                snapshot.quests.Add(new QuestInfo
                {
                    id = q.id,
                    title = q.title,
                    description = q.description,
                    progress = q.progress,
                    targetCount = q.targetCount,
                    goldReward = q.goldReward,
                    rewardQuality = ItemQualityInfo.GetDisplayName(q.rewardQuality),
                    rewardColor = "#" + ColorUtility.ToHtmlStringRGB(ItemQualityInfo.GetColor(q.rewardQuality)),
                    accepted = q.accepted,
                    completed = q.IsCompleted,
                    claimed = q.claimed
                });
            }

            return JsonUtility.ToJson(snapshot);
        }

        private static ItemInfo BuildItemInfo(ItemInstance item, bool includeValues)
        {
            var slot = item.GetEquipmentSlot();
            var info = new ItemInfo
            {
                name = item.DisplayName,
                quality = ItemQualityInfo.GetDisplayName(item.quality),
                qualityColor = "#" + ColorUtility.ToHtmlStringRGB(ItemQualityInfo.GetColor(item.quality)),
                iconKey = item.definition != null ? "item." + item.definition.itemId : "",
                upgradeLevel = item.upgradeLevel,
                forgeCost = item.IsEquipment ? item.GetForgeUpgradeCost() : 0,
                reforgeCost = item.IsEquipment ? item.GetReforgeCost() : 0,
                slotName = slot.HasValue ? slot.Value.ToString() : "",
                baseStats = item.GetBaseStatSummary(),
                kind = item.definition is WeaponData ? "weapon" :
                       item.definition is ArmorData ? "armor" :
                       item.definition is ConsumableData ? "consumable" :
                       item.definition is ScrollData ? "scroll" : "misc",
                modifiers = BuildModifierSummary(item)
            };

            if (item.definition != null)
                RegisterItemIcon("item." + item.definition.itemId, item.definition.icon);

            if (includeValues)
            {
                info.value = item.GetValue();
                info.sellValue = item.GetSellValue();
            }
            return info;
        }

        private static string BuildModifierSummary(ItemInstance item)
        {
            if (item == null || item.modifiers == null || item.modifiers.Count == 0) return "";
            var parts = new List<string>();
            foreach (var modifier in item.modifiers)
                parts.Add(modifier.ToString());
            return string.Join(", ", parts);
        }

        #endregion

        #region Actions

        public void BuyItem(int stockIndex) => TownManager.Instance?.BuyItem(stockIndex);
        public void BuyArmoryItem(int stockIndex) => TownManager.Instance?.BuyArmoryItem(stockIndex);
        public void BuyApothecaryItem(int stockIndex) => TownManager.Instance?.BuyApothecaryItem(stockIndex);
        public void RefreshShop(string shopId) => TownManager.Instance?.RefreshShop(shopId);
        public void SellItem(int inventoryIndex) => TownManager.Instance?.SellItem(inventoryIndex);
        public void ForgeUpgradeEquipped(int memberIndex, int slotIndex) => TownManager.Instance?.ForgeUpgradeEquipped(memberIndex, slotIndex);
        public void ForgeReforgeEquipped(int memberIndex, int slotIndex) => TownManager.Instance?.ForgeReforgeEquipped(memberIndex, slotIndex);
        public void AcceptQuest(string questId) => TownManager.Instance?.AcceptQuest(questId);
        public void ClaimQuest(string questId) => TownManager.Instance?.ClaimQuest(questId);
        public void HealAtInn() => TownManager.Instance?.HealAtInn();
        public void BuyBuff(string buffId) => TownManager.Instance?.BuyBuff(buffId);
        public void UseScroll(int memberIndex, int inventoryIndex) => TownManager.Instance?.UseScroll(memberIndex, inventoryIndex);
        public void EquipItem(int memberIndex, int inventoryIndex) => TownManager.Instance?.EquipItem(memberIndex, inventoryIndex);
        public void UnequipItem(int memberIndex, int slotIndex) => TownManager.Instance?.UnequipItem(memberIndex, slotIndex);
        public void EquipSkill(int memberIndex, int learnedIndex) => TownManager.Instance?.EquipSkill(memberIndex, learnedIndex);
        public void UnequipSkill(int memberIndex, int equippedIndex) => TownManager.Instance?.UnequipSkill(memberIndex, equippedIndex);
        public void SpendAttributePoint(int memberIndex, int attributeIndex) => TownManager.Instance?.SpendAttributePoint(memberIndex, attributeIndex);
        public void UnlockSkillNode(int memberIndex, string nodeId) => TownManager.Instance?.UnlockSkillNode(memberIndex, nodeId);
        public void ResetSkillTree(int memberIndex) => TownManager.Instance?.ResetSkillTree(memberIndex);
        public void StartJourney()
        {
            if (GameState.Instance != null) GameState.Instance.showMainMenu = false;
            TownManager.Instance?.StartJourney();
        }
        public void EnterSanctuary()
        {
            SoundEffectsManager.Instance?.PlayUiClick();
            if (GameState.Instance != null)
            {
                GameState.Instance.showMainMenu = false;
                GameState.Instance.NotifyChanged();
            }
        }
        public void OpenMainMenu()
        {
            SoundEffectsManager.Instance?.PlayUiClick();
            if (GameState.Instance != null)
            {
                GameState.Instance.showMainMenu = true;
                GameState.Instance.NotifyChanged();
            }
        }
        public string GetSettingsJson() => GameSettingsHelper.GetSettingsJson();
        public void ApplySettings(float sfxVol, float musicVol, bool muted, int qualityIdx, int resIdx)
        {
            GameSettingsHelper.ApplySettings(sfxVol, musicVol, muted, qualityIdx, resIdx);
            GameState.Instance?.NotifyChanged();
        }
        public void ApplyFullSettings(float sfxVol, float musicVol, bool muted, int qualityIdx, int resIdx, int displayMode, int msaaLevel, float renderScale, bool vsync)
        {
            GameSettingsHelper.ApplyFullSettings(sfxVol, musicVol, muted, qualityIdx, resIdx, displayMode, msaaLevel, renderScale, vsync);
            GameState.Instance?.NotifyChanged();
        }
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        #endregion

        #region Icons

        /// <summary>Resolves a Sprite by catalog key (shared cache with UIBridge).</summary>
        public static Sprite ResolveIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (iconCache.TryGetValue(key, out var cached) && cached != null) return cached;

            if (key == "brand.logo")
            {
                var logo = Resources.Load<Sprite>("Branding/HexHeroesGameLogo");
                if (logo != null) { iconCache[key] = logo; return logo; }
            }

            var catalog = IconCatalog.Instance;
            var sprite = catalog != null ? catalog.Get(key) : null;

            // Portraits: fuzzy name-match against avatar/character folders
            if (sprite == null && key.StartsWith("portrait."))
                sprite = ResolvePortraitFromCatalog(key.Substring("portrait.".Length));

            // Item fallback icons from 6000FantasyIcons when ItemDefinition.icon is unassigned
            if (sprite == null && key.StartsWith("item."))
                sprite = ResolveItemIconFromCatalog(key.Substring("item.".Length));

            if (sprite != null) iconCache[key] = sprite;
            return sprite;
        }

        private static Sprite ResolveItemIconFromCatalog(string itemId)
        {
            var catalog = IconCatalog.Instance;
            if (catalog == null || string.IsNullOrEmpty(itemId)) return null;
            string low = itemId.ToLowerInvariant();
            string[] candidates;
            if (low.Contains("potion") || low.Contains("elixir") || low.Contains("antidote") || low.Contains("heal"))
                candidates = new[] { "potion", "flask", "elixir", "bottle" };
            else if (low.Contains("scroll"))
                candidates = new[] { "scroll", "book", "parchment", "tome" };
            else if (low.Contains("shield") || low.Contains("buckler"))
                candidates = new[] { "shield", "buckler" };
            else if (low.Contains("vest") || low.Contains("robe") || low.Contains("chest") || low.Contains("plate") || low.Contains("armor"))
                candidates = new[] { "armor", "robe", "chest", "tunic" };
            else if (low.Contains("helm") || low.Contains("hood") || low.Contains("hat") || low.Contains("cap"))
                candidates = new[] { "helm", "hood", "hat" };
            else if (low.Contains("boot") || low.Contains("greave"))
                candidates = new[] { "boot", "shoe" };
            else if (low.Contains("staff") || low.Contains("wand") || low.Contains("rod"))
                candidates = new[] { "staff", "wand" };
            else if (low.Contains("dagger") || low.Contains("knife") || low.Contains("blade"))
                candidates = new[] { "dagger", "sword", "knife" };
            else
                candidates = new[] { "sword", "weapon", "armor", "potion" };

            foreach (var token in candidates)
            {
                var keys = catalog.FindKeys(token, 40);
                foreach (var k in keys)
                {
                    if (k.Contains("avatar") || k.Contains("character")) continue;
                    var sp = catalog.Get(k);
                    if (sp != null) return sp;
                }
            }
            return null;
        }

        /// <summary>Fuzzy portrait lookup (same scoring as UIBridge).</summary>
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

        private static void RegisterItemIcon(string key, Sprite sprite)
        {
            if (sprite != null && !iconCache.ContainsKey(key))
                iconCache[key] = sprite;
        }

        public Sprite GetIcon(string key) => ResolveIcon(key);

        #endregion
    }
}
