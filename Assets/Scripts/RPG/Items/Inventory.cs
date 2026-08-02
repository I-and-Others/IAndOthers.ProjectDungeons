using System;
using System.Collections.Generic;

namespace ProjectDungeons.RPG
{
    /// <summary>
    /// Party inventory: gold plus a list of item instances. Lives on the
    /// persistent GameState so it survives scene changes (town ↔ journey).
    /// </summary>
    [Serializable]
    public class Inventory
    {
        public int gold;

        private List<ItemInstance> items = new List<ItemInstance>();

        public IReadOnlyList<ItemInstance> Items => items;

        public event Action OnInventoryChanged;

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            gold += amount;
            OnInventoryChanged?.Invoke();
        }

        public bool TrySpendGold(int amount)
        {
            if (amount < 0 || gold < amount) return false;
            gold -= amount;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void AddItem(ItemInstance item)
        {
            if (item == null) return;
            items.Add(item);
            OnInventoryChanged?.Invoke();
        }

        public bool RemoveItem(ItemInstance item)
        {
            if (items.Remove(item))
            {
                OnInventoryChanged?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>Total sell value of every item in the inventory.</summary>
        public int GetTotalSellValue()
        {
            int total = 0;
            foreach (var item in items) total += item.GetSellValue();
            return total;
        }

        /// <summary>Drops every item (defeat penalty). Equipped gear lives on characters, not here.</summary>
        public void ClearItems()
        {
            if (items.Count == 0) return;
            items.Clear();
            OnInventoryChanged?.Invoke();
        }
    }
}
