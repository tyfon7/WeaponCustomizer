using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Builds;
using SPTushonka.Common.Http;

namespace WeaponCustomizer;

public static class Customizations
{
    public static readonly Dictionary<string, Dictionary<string, Customization>> Database = [];

    private static readonly List<CustomizedObject> SaveList = [];

    public static void Save(Weapon weapon, Dictionary<string, Customization> slots)
    {
        Save(weapon.Id, CustomizationType.Weapon, weapon.ShortName.Localized(), slots);
    }

    public static void Save(WeaponBuild preset, Dictionary<string, Customization> slots)
    {
        Save(preset.Id, CustomizationType.Preset, preset.HandbookName, slots);
    }

    private static void Save(string id, CustomizationType type, string name, Dictionary<string, Customization> slots)
    {
        CustomizedObject customizedObject = new()
        {
            Id = id,
            Type = type,
            Name = name,
            Slots = []
        };

        if (slots != null)
        {
            foreach (var (slotId, customization) in slots)
            {
                customizedObject.Slots[slotId] = customization;
            }
        }

        SaveList.Add(customizedObject);
        QueueSave();
    }

    private static bool PendingSave = false;

    private static void QueueSave()
    {
        if (!PendingSave)
        {
            PendingSave = true;
            ItemUiContext.Instance.WaitForEndOfFrame((Action)Save);
        }
    }

    private static async void Save()
    {
        PendingSave = false;
        if (SaveList.Count > 0)
        {
            try
            {
                string json = JsonSerializer.Serialize(
                    new SaveRequestData() { Data = [.. SaveList] },
                    new JsonSerializerOptions
                    {
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                        Converters = { new JsonStringEnumConverter() },
                        IncludeFields = true,
                    }
                );

                var response = await RequestHandler.PutJsonAsync("/weaponcustomizer/save", json);
                if (response != "Success")
                {
                    Plugin.Instance.Log.LogError("Failed to save. Request: " + json);
                    NotificationManager.DisplayWarningNotification("Failed to save weapon customization - check the server");
                    return;
                }

                SaveList.Clear();
            }
            catch (Exception ex)
            {
                Plugin.Instance.Log.LogError("Failed to save: " + ex.ToString());
            }
        }
    }

    public static async Task Load()
    {
        string jsonPayload = "(no response)";
        try
        {
            jsonPayload = await RequestHandler.GetJsonAsync("/weaponcustomizer/load");
            var allCustomizations = JsonSerializer.Deserialize<Dictionary<string, CustomizedObject>>(
                jsonPayload,
                new JsonSerializerOptions
                {
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                    Converters = { new JsonStringEnumConverter() },
                    IncludeFields = true,
                }
            );

            foreach (var (id, customizedObject) in allCustomizations)
            {
                var customizations = Database[id] = [];
                foreach (var (slotId, customization) in customizedObject.Slots)
                {
                    customizations[slotId] = customization;
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Instance.Log.LogError("Failed to load: " + ex.ToString());
            Plugin.Instance.Log.LogError($"JSON payload was:\n{jsonPayload}");
            NotificationManager.DisplayWarningNotification("Failed to load Weapon Customizations - check the server");
        }
    }

    private struct SaveRequestData
    {
        [JsonPropertyName("data")]
        public CustomizedObject[] Data;
    }

    private struct CustomizedObject
    {
        [JsonPropertyName("id")]
        public string Id;

        [JsonPropertyName("type"), JsonConverter(typeof(JsonStringEnumConverter))]
        public CustomizationType Type;

        [JsonPropertyName("name")]
        public string Name;

        [JsonPropertyName("slots")]
        public Dictionary<string, CustomizationJson> Slots;
    }

    private enum CustomizationType
    {
        [JsonStringEnumMemberName("unknown")]
        Unknown,
        [JsonStringEnumMemberName("weapon")]
        Weapon,
        [JsonStringEnumMemberName("preset")]
        Preset,
    }
}