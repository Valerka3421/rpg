using Microsoft.Xna.Framework;

    namespace Aethelgard.Structs
    {

    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Aethelgard.BaseClass;
    using Aethelgard.Entities;
    using Aethelgard.Entities.Monsters;
    using Aethelgard.Structs;
    using Aethelgard.World;
    using Aethelgard.Systems;
    using Aethelgard.Data;
    using Aethelgard.Net;
    using Aethelgard.Audio;
    /// <summary>
    /// Типизированный ключ предмета с редкостью. Перенесён из QuestData.cs,
    /// где он был объявлен «случайно» в конце файла с данными квестов.
    /// AffixSuffix — хвост ключа после «#» (аффиксная редкость
    /// «#r|m:stat=val,…», см. ItemData.ParseAffixes) — сохраняется и
    /// снова приклеивается в Key(), чтобы аффиксный предмет не терял
    /// свойства при проходе через ItemInstance.
    /// </summary>
    public sealed class ItemInstance
    {
        public string Base { get; }
        public int Rarity { get; }
        public string AffixSuffix { get; }

        public ItemInstance(string baseKey, int rarity = 0, string affixSuffix = "")
        {
            Base = baseKey;
            Rarity = rarity;
            AffixSuffix = affixSuffix;
        }

        /// <summary>Аффиксная редкость (0 обычный / 1 редкий / 2 мастерский).</summary>
        public int AffixRarity => ItemData.AffixRarityOf(Key());

        public string Key() => ItemData.MakeLootKey(Base, Rarity) + AffixSuffix;
        public override string ToString() => Key();
        public ItemData.Def Data() => ItemData.Get(Base) ?? new ItemData.Def { Key = Base };
        public string DisplayName() => ItemData.DisplayName(Key());
        public Color DisplayColor() => ItemData.DisplayColor(Key());
        public int SellPrice() => ItemData.SellPrice(Key());

        public static ItemInstance FromKey(string fullKey)
        {
            string suffix = "";
            if (!string.IsNullOrEmpty(fullKey))
            {
                int hash = fullKey.IndexOf('#');
                if (hash >= 0)
                {
                    suffix = fullKey[hash..];
                    fullKey = fullKey[..hash];
                }
            }
            var (baseKey, rarity) = ItemData.ParseItemKey(fullKey);
            return new ItemInstance(baseKey ?? "", rarity, suffix);
        }
    }
}
