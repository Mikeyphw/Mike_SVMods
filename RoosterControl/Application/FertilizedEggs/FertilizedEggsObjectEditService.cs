using System;
using System.Collections.Generic;
using RoosterControl.Enums;
using StardewValley.GameData.Objects;

namespace RoosterControl.Application.FertilizedEggs;

/// <summary>
/// Creates fertilized egg object variants and ensures <see cref="RoosterControl.Helpers.RoosterHelper.FemaleEggs"/>
/// has a fertilized mapping for each known female.
/// </summary>
internal sealed class FertilizedEggsObjectEditService
{
    public static string GetSynthesizedFertilizedId(string baseEggId)
        => FertilizedEggMappingPolicy.GetSynthesizedFertilizedId(baseEggId);

    public void Apply(
        Dictionary<string, ObjectData> objects,
        IDictionary<string, Dictionary<EggTypeEntries, string>> femaleEggs,
        Func<string> getFertilizedNameSuffix,
        Func<string> getFertilizedDescription,
        bool enableSynthesis
    )
    {
        if (objects is null)
            throw new ArgumentNullException(nameof(objects));
        if (femaleEggs is null)
            throw new ArgumentNullException(nameof(femaleEggs));
        if (getFertilizedNameSuffix is null)
            throw new ArgumentNullException(nameof(getFertilizedNameSuffix));
        if (getFertilizedDescription is null)
            throw new ArgumentNullException(nameof(getFertilizedDescription));

        if (!enableSynthesis)
            return;

        foreach (var (femaleKey, eggsByType) in femaleEggs)
        {
            if (eggsByType is null)
                continue;

            eggsByType.TryGetValue(EggTypeEntries.Fertilized, out var existingFert);
            eggsByType.TryGetValue(EggTypeEntries.Large, out var large);
            eggsByType.TryGetValue(EggTypeEntries.Normal, out var normal);
            var mapping = FertilizedEggMappingPolicy.Resolve(existingFert, large, normal, objects.ContainsKey);
            if (mapping is null)
            {
                eggsByType.Remove(EggTypeEntries.Fertilized);
                continue;
            }

            var (fertId, baseEggId) = mapping.Value;

            if (!objects.ContainsKey(fertId) && baseEggId is not null && objects.TryGetValue(baseEggId, out var baseEgg))
            {
                objects[fertId] = CreateFertilizedEgg(
                    baseEgg,
                    nameSuffix: getFertilizedNameSuffix(),
                    description: getFertilizedDescription()
                );
            }

            if (objects.ContainsKey(fertId))
                eggsByType[EggTypeEntries.Fertilized] = fertId;
        }
    }

    private static ObjectData CreateFertilizedEgg(ObjectData baseEgg, string nameSuffix, string description)
    {
        if (baseEgg is null)
            throw new ArgumentNullException(nameof(baseEgg));

        var clone = new ObjectData();
        var type = typeof(ObjectData);

        foreach (var prop in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite)
                continue;

            try
            {
                prop.SetValue(clone, prop.GetValue(baseEgg));
            }
            catch
            {
                // Some properties may throw due to runtime-only backing data; ignore.
            }
        }

        foreach (var field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            try
            {
                field.SetValue(clone, field.GetValue(baseEgg));
            }
            catch
            {
                // Some runtime fields may be immutable or incompatible in some contexts; ignore.
            }
        }

        if (!string.IsNullOrWhiteSpace(clone.DisplayName))
            clone.DisplayName = $"{clone.DisplayName} ({nameSuffix})";
        else if (!string.IsNullOrWhiteSpace(baseEgg.DisplayName))
            clone.DisplayName = $"{baseEgg.DisplayName} ({nameSuffix})";

        if (!string.IsNullOrWhiteSpace(description))
            clone.Description = description;

        clone.ContextTags = clone.ContextTags is null ? new() : new(clone.ContextTags);
        if (!clone.ContextTags.Contains("roostercontrol_fertilized_egg"))
            clone.ContextTags.Add("roostercontrol_fertilized_egg");

        return clone;
    }
}
