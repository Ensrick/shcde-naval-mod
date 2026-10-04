using System;

namespace ByzantineNaval
{
    /// <summary>One placeholder ship the editor can place. All three share the Catapult carrier.</summary>
    public sealed class ShipKind
    {
        internal ShipKind(int index, string key, string displayName, string artFolder)
        {
            Index = index; Key = key; DisplayName = displayName; ArtFolder = artFolder;
        }

        /// <summary>Position in <see cref="ShipCatalog.Kinds"/>; never persisted.</summary>
        public int Index { get; }
        /// <summary>Stable saved key: dromon, dhow, cog.</summary>
        public string Key { get; }
        public string DisplayName { get; }
        /// <summary>Folder under the plugin's art\ directory (atlas.png, atlas_m.png, atlas.json).</summary>
        public string ArtFolder { get; }
        /// <summary>Editor menu icon file under the plugin's assets\ directory.</summary>
        public string MenuIcon => "menu_" + Key + ".png";
        /// <summary>Boarding limit, set from the config at start-up.</summary>
        public int Capacity { get; internal set; } = 10;
        public bool Civilian => Key == "fishing";
    }

    /// <summary>
    /// The carrier and the three ships. Carrier numbers are the installed Script Extender 2.10.4 /
    /// game values (docs/NAVAL_FEASIBILITY.md section 2); the plugin re-checks the names against the
    /// enums at start-up and stays off on a mismatch.
    /// </summary>
    public static class ShipCatalog
    {
        /// <summary>ModSaveDataAPI identifier for the ship registry.</summary>
        public const string SaveKey = "ByzantineNaval.Ships";
        /// <summary>SHCDESE.Interop.eChimps.CHIMP_TYPE_CATAPULT.</summary>
        public const int CarrierChimp = 39;
        public const string CarrierChimpName = "CHIMP_TYPE_CATAPULT";
        /// <summary>The carrier's sprite file: SpriteMapping.SetBodySprite receives it as "file".</summary>
        public const int CarrierGm = 62;
        public const string CarrierGmName = "GM_BODY_CATAPULT";
        /// <summary>
        /// The carrier's Map Editor troop tool in the game's Enums.eMappers: MAPPER_PEOPLE_CATAPULTS
        /// = 281 (ILSpy on the installed Assembly-CSharp; the native editor spawn switch 0x93750 case
        /// 0x119 maps it to unit type 0x27). MAPPER_CATAPULT (190) is the in-game siege tent item.
        /// </summary>
        public const string MapperName = "MAPPER_PEOPLE_CATAPULTS";
        public const int MapperFallback = 281;

        public static readonly ShipKind[] Kinds =
        {
            new ShipKind(0, "dromon", "Dromon", "ship_dromon"),
            new ShipKind(1, "dhow", "Dhow", "ship_dhow"),
            new ShipKind(2, "cog", "Cog", "ship_cog"),
            new ShipKind(3, "fishing", "Fishing boat", "ship_fishing")
        };

        public static bool TryFind(string key, out ShipKind kind)
        {
            kind = null;
            if (string.IsNullOrEmpty(key)) return false;
            foreach (ShipKind candidate in Kinds)
                if (string.Equals(candidate.Key, key, StringComparison.Ordinal)) { kind = candidate; return true; }
            return false;
        }
    }
}
