using UnityEngine;
using System.Collections.Generic;
using System.Linq;

[System.Serializable]
public class InventorySlot
{
    public Item item;
    public int quantity;
    public int price;

    public InventorySlot(Item item, int quantity, int price)
    {
        this.item = item;
        this.quantity = quantity;
        this.price = price;
    }

    public void AddQuantity(int amount)
    {
        quantity += amount;
    }
}

public class InventoryManager : MonoBehaviour
{
    public List<InventorySlot> inventorySlots = new List<InventorySlot>();
    public int maxSlots = 20;

    [SerializeField] private InventorySetSlot inventoryUI;

    private void Awake()
    {
        if (inventoryUI == null)
            inventoryUI = FindObjectOfType<InventorySetSlot>();
    }

    public bool AddItem(Item itemToAdd, int amount = 1, int price = 0)
    {
        if (itemToAdd == null) return false;

        if (price == 0) price = itemToAdd.priceItem;

        if (itemToAdd.stackable)
        {
            InventorySlot existingSlot = inventorySlots.FirstOrDefault(slot =>
                slot != null && slot.item == itemToAdd && slot.quantity < itemToAdd.maxStack);

            if (existingSlot != null)
            {
                int canAdd = itemToAdd.maxStack - existingSlot.quantity;
                int actualAdded = Mathf.Min(amount, canAdd);

                existingSlot.AddQuantity(actualAdded);
                amount -= actualAdded;

                if (amount <= 0)
                {
                    if (inventoryUI != null) inventoryUI.RefreshUI(inventorySlots);
                    return true;
                }
            }
        }

        while (amount > 0)
        {
            if (inventorySlots.Count >= maxSlots)
            {
                if (inventoryUI != null) inventoryUI.RefreshUI(inventorySlots);
                return false;
            }

            int qtyToAdd = itemToAdd.stackable ? Mathf.Min(amount, itemToAdd.maxStack) : 1;

            InventorySlot newSlot = new InventorySlot(itemToAdd, qtyToAdd, price);
            inventorySlots.Add(newSlot);

            amount -= qtyToAdd;
        }

        if (inventoryUI != null) inventoryUI.RefreshUI(inventorySlots);
        return true;
    }

    public bool RemoveItem(Item itemToRemove, int amount = 1)
    {
        if (itemToRemove == null) return false;

        InventorySlot slot = inventorySlots.FirstOrDefault(s => s != null && s.item == itemToRemove);

        if (slot == null)
        {
            return false;
        }

        if (slot.quantity > amount)
        {
            slot.quantity -= amount;
        }
        else
        {
            inventorySlots.Remove(slot);
        }

        if (inventoryUI != null) inventoryUI.RefreshUI(inventorySlots);
        return true;
    }

    public float GetTotalWeight()
    {
        float totalWeight = 0f;
        foreach (var slot in inventorySlots)
        {
            if (slot != null && slot.item != null)
                totalWeight += slot.item.itemWeight * slot.quantity;
        }
        return totalWeight;
    }

    public InventorySlot GetSlot(int index)
    {
        return inventorySlots[index];
    }
}