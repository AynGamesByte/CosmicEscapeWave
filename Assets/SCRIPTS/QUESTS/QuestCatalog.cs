using System;
using System.Collections.Generic;

public static class QuestCatalog
{
    private static readonly QuestDefinition[] AllDefinitions =
    {
        Create("quest_speed_1", "quests.title.speed_1", "Upgrade speed to level 1 (without pet bonus)", QuestRewardType.Money, 1_000_000L, QuestConditionType.MaxSpeedLevel, 1),
        Create("quest_speed_5", "quests.title.speed_5", "Upgrade speed to level 5 (without pet bonus)", QuestRewardType.Money, 2_000_000L, QuestConditionType.MaxSpeedLevel, 5),
        Create("quest_speed_10", "quests.title.speed_10", "Upgrade speed to level 10 (without pet bonus)", QuestRewardType.Money, 5_000_000L, QuestConditionType.MaxSpeedLevel, 10),
        Create("quest_speed_25", "quests.title.speed_25", "Upgrade speed to level 25 (without pet bonus)", QuestRewardType.Money, 25_000_000L, QuestConditionType.MaxSpeedLevel, 25),
        Create("quest_speed_50", "quests.title.speed_50", "Upgrade speed to level 50 (without pet bonus)", QuestRewardType.Money, 50_000_000L, QuestConditionType.MaxSpeedLevel, 50),

        Create("quest_carry_1", "quests.title.carry_1", "Upgrade carry capacity once", QuestRewardType.Money, 1_000_000L, QuestConditionType.MaxCarryLevel, 1),
        Create("quest_carry_3", "quests.title.carry_3", "Upgrade carry capacity to level 4", QuestRewardType.Money, 3_000_000L, QuestConditionType.MaxCarryLevel, 3),

        Create("quest_base_1", "quests.title.base_1", "Upgrade your base once", QuestRewardType.Money, 2_000_000L, QuestConditionType.MaxBaseLevel, 1),
        Create("quest_base_3", "quests.title.base_3", "Upgrade your base to level 3", QuestRewardType.Money, 5_000_000L, QuestConditionType.MaxBaseLevel, 3),

        Create("quest_pet_get_1", "quests.title.pet_get_1", "Get your first pet", QuestRewardType.Money, 2_000_000L, QuestConditionType.TotalPetsObtained, 1),
        Create("quest_pet_get_2", "quests.title.pet_get_2", "Get your second pet", QuestRewardType.Money, 5_000_000L, QuestConditionType.TotalPetsObtained, 2),
        Create("quest_pet_get_3", "quests.title.pet_get_3", "Get your third pet", QuestRewardType.Money, 10_000_000L, QuestConditionType.TotalPetsObtained, 3),
        Create("quest_pet_get_5", "quests.title.pet_get_5", "Get five pets", QuestRewardType.Money, 25_000_000L, QuestConditionType.TotalPetsObtained, 5),

        Create("quest_pet_equip_1", "quests.title.pet_equip_1", "Equip your first pet", QuestRewardType.Money, 1_000_000L, QuestConditionType.MaxEquippedPets, 1),
        Create("quest_pet_equip_3", "quests.title.pet_equip_3", "Equip three pets", QuestRewardType.Money, 10_000_000L, QuestConditionType.MaxEquippedPets, 3),

        Create("quest_pet_slot_2", "quests.title.pet_slot_2", "Unlock the second pet slot", QuestRewardType.Gems, 2L, QuestConditionType.MaxUnlockedPetSlots, 2),
        Create("quest_pet_slot_3", "quests.title.pet_slot_3", "Unlock the third pet slot", QuestRewardType.Gems, 3L, QuestConditionType.MaxUnlockedPetSlots, 3),

        Create("quest_pet_merge_1", "quests.title.pet_merge_1", "Merge a pet", QuestRewardType.Gems, 2L, QuestConditionType.TotalPetMerges, 1),
        Create("quest_pet_merge_3", "quests.title.pet_merge_3", "Merge pets three times", QuestRewardType.Gems, 3L, QuestConditionType.TotalPetMerges, 3),

        Create("quest_rebirth_1", "quests.title.rebirth_1", "Do your first rebirth", QuestRewardType.Gems, 3L, QuestConditionType.MaxRebirthCount, 1),
        Create("quest_rebirth_3", "quests.title.rebirth_3", "Do three rebirths", QuestRewardType.Gems, 5L, QuestConditionType.MaxRebirthCount, 3),
        Create("quest_rebirth_10", "quests.title.rebirth_10", "Do ten rebirths", QuestRewardType.Gems, 7L, QuestConditionType.MaxRebirthCount, 10),

        Create("quest_money_1m", "quests.title.money_1m", "Reach 1 million", QuestRewardType.Money, 1_000_000L, QuestConditionType.MaxMoney, 1_000_000L),
        Create("quest_money_10m", "quests.title.money_10m", "Reach 10 million", QuestRewardType.Money, 2_000_000L, QuestConditionType.MaxMoney, 10_000_000L),
        Create("quest_money_100m", "quests.title.money_100m", "Reach 100 million", QuestRewardType.Money, 5_000_000L, QuestConditionType.MaxMoney, 100_000_000L),
        Create("quest_money_1b", "quests.title.money_1b", "Reach 1 billion", QuestRewardType.Gems, 1L, QuestConditionType.MaxMoney, 1_000_000_000L),
        Create("quest_money_1t", "quests.title.money_1t", "Reach 1 trillion", QuestRewardType.Gems, 2L, QuestConditionType.MaxMoney, 1_000_000_000_000L),
        Create("quest_money_1q", "quests.title.money_1q", "Reach 1 quadrillion", QuestRewardType.Gems, 3L, QuestConditionType.MaxMoney, 1_000_000_000_000_000L)
    };

    private static readonly Dictionary<string, QuestDefinition> ById =
        new Dictionary<string, QuestDefinition>(StringComparer.Ordinal);

    public static IReadOnlyList<QuestDefinition> All => AllDefinitions;

    static QuestCatalog()
    {
        for (int i = 0; i < AllDefinitions.Length; i++)
        {
            QuestDefinition definition = AllDefinitions[i];
            if (definition == null || string.IsNullOrWhiteSpace(definition.id))
                continue;

            ById[definition.id] = definition;
        }
    }

    public static bool TryGet(string questId, out QuestDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(questId))
        {
            definition = null;
            return false;
        }

        return ById.TryGetValue(questId.Trim(), out definition);
    }

    private static QuestDefinition Create(
        string id,
        string titleKey,
        string fallbackTitle,
        QuestRewardType rewardType,
        long rewardAmount,
        QuestConditionType conditionType,
        long targetValue)
    {
        return new QuestDefinition
        {
            id = id,
            titleKey = titleKey,
            fallbackTitle = fallbackTitle,
            rewardType = rewardType,
            rewardAmount = Math.Max(0L, rewardAmount),
            conditionType = conditionType,
            targetValue = Math.Max(0L, targetValue)
        };
    }
}
