using System.Collections.Generic;
using ProjectDungeons.RPG;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectDungeons.Town
{
    /// <summary>
    /// Town hub logic: bootstraps the persistent party, generates market stock,
    /// and handles market / inn / camp operations on GameState. The OneJS town
    /// UI talks to it through TownBridge.
    /// </summary>
    public class TownManager : MonoBehaviour
    {
        public static TownManager Instance { get; private set; }

        [Header("Party")]
        [Tooltip("The four hero data assets used to seed the party on a new game.")]
        public CharacterData[] heroRoster;

        public const string BattleSceneName = "Battle";
        public const string TownSceneName = "Town";

        // Inn services
        public const int InnHealCost = 25;
        public const int BuffWellRestedCost = 50;
        public const int BuffIronSkinCost = 40;

        private static readonly System.Random stockRng = new System.Random();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            GameState.EnsureExists();
            SeedPartyIfNeeded();
            RegenerateMarketStock();
            GameState.Instance.NotifyChanged();
        }

        #region Bootstrap

        private void SeedPartyIfNeeded()
        {
            var state = GameState.Instance;
            if (state.party.Count > 0) return;

            if (heroRoster != null)
            {
                foreach (var hero in heroRoster)
                {
                    if (hero != null) state.CreateMember(hero);
                }
            }

            if (state.party.Count == 0)
                Debug.LogError("[Town] No heroRoster assigned — party could not be seeded!");
        }

        /// <summary>Refreshes the market stock with a fresh quality-rolled assortment.</summary>
        public void RegenerateMarketStock()
        {
            var state = GameState.Instance;
            state.marketStock.Clear();

            var weapons = ItemLibrary.GetWeapons();
            var armors = ItemLibrary.GetArmors();
            var consumables = ItemLibrary.GetConsumables();
            var scrolls = ItemLibrary.GetScrolls();

            AddStock(weapons, 4);
            AddStock(armors, 3);
            AddStock(consumables, 3);
            if (scrolls.Count > 0)
            {
                state.marketStock.Add(ItemGenerator.Generate(scrolls[stockRng.Next(scrolls.Count)], stockRng));
            }
        }

        private void AddStock(System.Collections.Generic.IEnumerable<ItemDefinition> pool, int count)
        {
            var state = GameState.Instance;
            var list = new List<ItemDefinition>(pool);
            for (int i = 0; i < count && list.Count > 0; i++)
            {
                var definition = list[stockRng.Next(list.Count)];
                state.marketStock.Add(ItemGenerator.Generate(definition, stockRng));
            }
        }

        #endregion

        #region Market

        public bool BuyItem(int stockIndex)
        {
            var state = GameState.Instance;
            if (stockIndex < 0 || stockIndex >= state.marketStock.Count) return false;

            var item = state.marketStock[stockIndex];
            if (item == null) return false;

            int price = item.GetValue();
            if (!state.TrySpendGold(price)) return false;

            state.marketStock.RemoveAt(stockIndex);
            state.AddItem(item);
            state.NotifyChanged();
            return true;
        }

        public bool SellItem(int inventoryIndex)
        {
            var state = GameState.Instance;
            if (inventoryIndex < 0 || inventoryIndex >= state.inventory.Items.Count) return false;

            var item = state.inventory.Items[inventoryIndex];
            if (item == null) return false;

            state.AddGold(item.GetSellValue());
            state.inventory.RemoveItem(item);
            state.NotifyChanged();
            return true;
        }

        #endregion

        #region Inn

        /// <summary>Full heal for the whole party.</summary>
        public bool HealAtInn()
        {
            var state = GameState.Instance;
            if (!state.TrySpendGold(InnHealCost)) return false;

            foreach (var member in state.party)
            {
                if (member == null) continue;
                member.currentHealth = -1;
                member.currentPhysicalArmor = -1;
                member.currentMagicArmor = -1;
            }
            SoundEffectsManager.Instance?.PlayPotion();
            state.NotifyChanged();
            return true;
        }

        /// <summary>Buys a buff for the next journey ("well_rested" = +2 AP, "iron_skin" = +15 armor).</summary>
        public bool BuyBuff(string buffId)
        {
            int cost = buffId == "well_rested" ? BuffWellRestedCost : buffId == "iron_skin" ? BuffIronSkinCost : 0;
            if (cost <= 0) return false;

            var state = GameState.Instance;
            if (!state.TrySpendGold(cost)) return false;

            if (!state.journeyBuffs.Contains(buffId))
                state.journeyBuffs.Add(buffId);
            SoundEffectsManager.Instance?.PlayCoin();
            state.NotifyChanged();
            return true;
        }

        #endregion

        #region Camp

        public bool UseScroll(int memberIndex, int inventoryIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || inventoryIndex < 0 || inventoryIndex >= state.inventory.Items.Count) return false;

            var item = state.inventory.Items[inventoryIndex];
            if (!(item.definition is ScrollData scroll) || scroll.skillToTeach == null) return false;

            if (!member.learnedSkills.Contains(scroll.skillToTeach))
                member.learnedSkills.Add(scroll.skillToTeach);

            state.inventory.RemoveItem(item);
            state.NotifyChanged();
            return true;
        }

        public bool EquipItem(int memberIndex, int inventoryIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || inventoryIndex < 0 || inventoryIndex >= state.inventory.Items.Count) return false;

            var item = state.inventory.Items[inventoryIndex];
            if (item == null || !item.IsEquipment) return false;

            var equipment = member.BuildEquipment();
            equipment.Equip(item, state.inventory);
            member.mainHand = equipment.mainHand;
            member.offHand = equipment.offHand;
            member.head = equipment.head;
            member.chest = equipment.chest;
            member.feet = equipment.feet;

            state.NotifyChanged();
            return true;
        }

        public bool UnequipItem(int memberIndex, int slotIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null) return false;

            var equipment = member.BuildEquipment();
            equipment.Unequip((ItemSlot)slotIndex, state.inventory);
            member.mainHand = equipment.mainHand;
            member.offHand = equipment.offHand;
            member.head = equipment.head;
            member.chest = equipment.chest;
            member.feet = equipment.feet;

            state.NotifyChanged();
            return true;
        }

        public bool EquipSkill(int memberIndex, int learnedIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || learnedIndex < 0 || learnedIndex >= member.learnedSkills.Count) return false;

            var skill = member.learnedSkills[learnedIndex];
            if (member.equippedSkills.Contains(skill)) return false;

            int cap = member.GetEffectiveMaxEquippedSkills();
            if (member.equippedSkills.Count >= cap) return false;

            member.equippedSkills.Add(skill);
            state.NotifyChanged();
            return true;
        }

        public bool UnequipSkill(int memberIndex, int equippedIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || equippedIndex < 0 || equippedIndex >= member.equippedSkills.Count) return false;

            member.equippedSkills.RemoveAt(equippedIndex);
            state.NotifyChanged();
            return true;
        }

        public bool SpendAttributePoint(int memberIndex, int attributeIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || member.attributePoints <= 0) return false;
            if (attributeIndex < 0 || attributeIndex >= 6) return false;

            member.attributePoints--;
            member.attributeBonuses[attributeIndex]++;
            state.NotifyChanged();
            return true;
        }

        public bool UnlockSkillNode(int memberIndex, string nodeId)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || member.data == null || string.IsNullOrEmpty(nodeId)) return false;

            member.EnsureRootTreeNode();
            if (member.unlockedTreeNodes.Contains(nodeId)) return false;

            var node = SkillTreeLibrary.FindNode(member.data.characterType, nodeId);
            if (node == null) return false;
            if (!string.IsNullOrEmpty(node.prerequisiteId) && !member.unlockedTreeNodes.Contains(node.prerequisiteId))
                return false;
            if (member.skillPoints <= 0) return false;

            member.skillPoints--;
            member.unlockedTreeNodes.Add(nodeId);
            SoundEffectsManager.Instance?.PlayLevelUp();

            if (!string.IsNullOrEmpty(node.skillId))
            {
                bool alreadyKnown = false;
                foreach (var s in member.learnedSkills)
                {
                    if (s != null && s.skillId == node.skillId) { alreadyKnown = true; break; }
                }

                if (!alreadyKnown)
                {
                    var skill = SkillLibrary.Find(node.skillId);
                    if (skill != null)
                    {
                        member.learnedSkills.Add(skill);
                        if (member.equippedSkills.Count < member.GetEffectiveMaxEquippedSkills())
                            member.equippedSkills.Add(skill);
                    }
                }
            }

            state.NotifyChanged();
            return true;
        }

        public bool ResetSkillTree(int memberIndex)
        {
            var state = GameState.Instance;
            var member = state.GetMember(memberIndex);
            if (member == null || member.data == null) return false;

            member.EnsureRootTreeNode();
            string rootId = SkillTreeLibrary.GetRootNodeId(member.data.characterType);
            int refunded = 0;

            for (int i = member.unlockedTreeNodes.Count - 1; i >= 0; i--)
            {
                string id = member.unlockedTreeNodes[i];
                if (id == rootId) continue;

                var node = SkillTreeLibrary.FindNode(member.data.characterType, id);
                member.unlockedTreeNodes.RemoveAt(i);
                refunded++;

                if (node != null && !string.IsNullOrEmpty(node.skillId))
                {
                    bool isStarting = false;
                    foreach (var s in member.data.startingSkills)
                    {
                        if (s != null && s.skillId == node.skillId) { isStarting = true; break; }
                    }
                    if (!isStarting)
                    {
                        member.learnedSkills.RemoveAll(s => s != null && s.skillId == node.skillId);
                        member.equippedSkills.RemoveAll(s => s != null && s.skillId == node.skillId);
                    }
                }
            }

            if (refunded <= 0) return false;
            member.skillPoints += refunded;
            // Re-clamp equipped skills in case MaxEquippedSkills passive was removed
            int cap = member.GetEffectiveMaxEquippedSkills();
            while (member.equippedSkills.Count > cap)
                member.equippedSkills.RemoveAt(member.equippedSkills.Count - 1);

            state.NotifyChanged();
            return true;
        }

        private static int GetMemory(PartyMemberState member)
        {
            return member != null && member.data != null ? member.data.memory : 10;
        }

        #endregion

        #region Journey

        /// <summary>Starts an expedition: clears buffs/result and loads the battle scene.</summary>
        public void StartJourney()
        {
            var state = GameState.Instance;
            state.lastJourneyResult = "";
            state.NotifyChanged();
            SceneManager.LoadScene(BattleSceneName);
        }

        #endregion
    }
}
