using System.Linq;
using System.Threading.Tasks;
using EFT.InventoryLogic;

namespace WeaponCustomizer;

public static class Extensions
{
    public static Item GetRootItemNotEquipment(this Item item)
    {
        return item.GetAllParentItemsAndSelf(true).LastOrDefault(i => i is not InventoryEquipment) ?? item;
    }

    public static Item GetRootItemNotEquipment(this ItemAddress itemAddress)
    {
        if (itemAddress.Container == null || itemAddress.Container.ParentItem == null)
        {
            return null;
        }

        return itemAddress.Container.ParentItem.GetRootItemNotEquipment();
    }

    public static void HandleExceptions(this Task task)
    {
        task.ContinueWith(task =>
        {
            if (task.IsFaulted)
            {
                Plugin.Instance.Log.LogDebug(task.Exception);
            }
        });
    }
}