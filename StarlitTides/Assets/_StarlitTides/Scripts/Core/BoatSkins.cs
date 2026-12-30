// BoatSkins: the vessels the player can sail, bought with pearls in the harbour's
// Shipyard and kept between runs. No skin changes how the boat handles; all of them
// evolve as they are sailed, into two more forms with a stat and an ability (SkinForms).
//
//   Wayfarer's Fold       (free)      a plain ivory paper boat with a fine gold edge and a spirit lantern
//   Indigo Tide           Rare        blue-and-white porcelain under a folding-fan sail
//   Emberwing Phoenix     Legendary   a black firebird barge burning red at every edge: raised feathered wings, a brazier
//   Frostveil Crane       Legendary   a red-crowned crane over a glacier-ice hull, frost-tipped wings, a silver pavilion
//   The Drowned Wanderer  Legendary   a mossy ghost galleon; only after the Kraken is calmed
//   Night Blade           Legendary   a black neon racer from another age: glass canopy, tail fins, a jet engine
//   Celestial Wyrm        Mythic      a white dragon with a pale mane; gold comes with form II, fire with form III
//
// Out of the game for now (Shelved): Sakura Drift, Rare, a pearl boat under living cherry branches.
//
// Each look is a prefab baked from its concept (Resources/BoatSkins/<id>); BoatModel puts
// it on the boat and VesselFx animates its motes, petals, rune rings and lantern light.

using System;
using UnityEngine;

namespace StarlitTides
{
    public enum SkinStyle { Wayfarer, Sakura, Indigo, Phoenix, Crane, Wyrm, Wanderer, NightBlade }

    public sealed class BoatSkin
    {
        public string id, name, epithet, line;
        public Rarity rarity;
        public int cost;
        public SkinStyle style;
        /// <summary>Three colours for the Shipyard swatch: paper, accent, glow.</summary>
        public Color[] swatch;
        /// <summary>The boat light leans toward this colour (a little).</summary>
        public Color light;
        /// <summary>The baked vessel (Resources path). Every vessel is fitted to the same size
        /// (BoatModel.FitScale), so no skin looks bigger or smaller than another.</summary>
        public string vessel;
        /// <summary>A Captain's Log stat that must be reached before the skin can be bought, and what to tell the player.</summary>
        public string unlockStat, unlockNote;
    }

    public static class BoatSkins
    {
        const string EquipKey = "ST_BoatSkin";
        public static string OwnedKey(BoatSkin s) { return "ST_BoatSkinOwned_" + s.id; }

        public static readonly BoatSkin[] All =
        {
            new BoatSkin { id = "wayfarer", name = "Wayfarer's Fold", epithet = "The first fold", style = SkinStyle.Wayfarer, rarity = Rarity.Common, cost = 0,
                line = "Plain ivory paper, a thread of gold, and a spirit lantern that burns as bright as your light.", vessel = "BoatSkins/wayfarer", 
                swatch = new[] { C(0.96f, 0.92f, 0.84f), C(1f, 0.78f, 0.4f), C(0.55f, 0.6f, 0.72f) }, light = C(1f, 0.82f, 0.56f) },
            new BoatSkin { id = "indigo", name = "Indigo Tide", epithet = "Dyed in the deep", style = SkinStyle.Indigo, rarity = Rarity.Rare, cost = 150,
                line = "Blue-and-white porcelain mended with gold, a wave curling at the bow, a folding-fan sail.", vessel = "BoatSkins/indigo", 
                swatch = new[] { C(0.95f, 0.96f, 0.98f), C(0.12f, 0.22f, 0.6f), C(1f, 0.78f, 0.4f) }, light = C(0.7f, 0.85f, 1f) },
            new BoatSkin { id = "phoenix", name = "Emberwing Phoenix", epithet = "Reborn from the lantern's flame", style = SkinStyle.Phoenix, rarity = Rarity.Legendary, cost = 450,
                line = "A firebird in feathers of black coal, red fire along every edge: great wings raised as sails, and a brazier burning on deck.", vessel = "BoatSkins/phoenix", 
                swatch = new[] { C(0.12f, 0.04f, 0.05f), C(0.9f, 0.1f, 0.08f), C(1f, 0.42f, 0.22f) }, light = C(1f, 0.45f, 0.32f) },
            new BoatSkin { id = "crane", name = "Frostveil Crane", epithet = "A thousand folds of winter", style = SkinStyle.Crane, rarity = Rarity.Legendary, cost = 450,
                line = "A red-crowned crane over a hull of glacier ice: wings raised in the crane's dance, feathers tipped with frost, a silver pavilion and a frost lantern.", vessel = "BoatSkins/crane", 
                swatch = new[] { C(0.85f, 0.93f, 1f), C(0.45f, 0.65f, 0.95f), C(0.95f, 0.25f, 0.3f) }, light = C(0.75f, 0.9f, 1f) },
            new BoatSkin { id = "wanderer", name = "The Drowned Wanderer", epithet = "Risen from the Kraken's deep", style = SkinStyle.Wanderer, rarity = Rarity.Legendary, cost = 450,
                line = "A galleon the sea gave back: moss and weed on rotten timber, torn sails, ghost lanterns.", vessel = "BoatSkins/wanderer", 
                unlockStat = "krakenboss", unlockNote = "Calm the Kraken to raise it from the deep",
                swatch = new[] { C(0.16f, 0.2f, 0.16f), C(0.3f, 0.42f, 0.2f), C(0.35f, 1f, 0.7f) }, light = C(0.55f, 1f, 0.75f) },
            new BoatSkin { id = "nightblade", name = "Night Blade", epithet = "Faster than the dark", style = SkinStyle.NightBlade, rarity = Rarity.Legendary, cost = 450,
                line = "Black armour, neon seams, and an afterburner that lights when you dash.", vessel = "BoatSkins/nightblade", 
                swatch = new[] { C(0.12f, 0.11f, 0.2f), C(1f, 0.18f, 0.6f), C(0.2f, 0.9f, 1f) }, light = C(1f, 0.6f, 0.9f) },
            new BoatSkin { id = "wyrm", name = "Celestial Wyrm", epithet = "The sky's own dragon", style = SkinStyle.Wyrm, rarity = Rarity.Mythic, cost = 1000,
                line = "No boat at all: a dragon in pearl-white scales with a pale flowing mane, its wings spread and its long tail swimming behind. Its dash turns it comet and brings the stars down round it.", vessel = "BoatSkins/wyrm", 
                swatch = new[] { C(0.95f, 0.94f, 0.97f), C(1f, 0.76f, 0.36f), C(1f, 0.5f, 0.2f) }, light = C(1f, 0.92f, 0.78f) },
        };

        /// <summary>Boats taken out of the game for now: not in the Shipyard, and whoever wore one sails the
        /// Wayfarer. Who owns one stays saved, so moving it back into All gives it back.</summary>
        public static readonly BoatSkin[] Shelved =
        {
            new BoatSkin { id = "sakura", name = "Sakura Drift", epithet = "Spring on the night sea", style = SkinStyle.Sakura, rarity = Rarity.Rare, cost = 150,
                line = "A broad pearl boat under living cherry branches hung with lanterns. Petals fall in its wake.", vessel = "BoatSkins/sakura", 
                swatch = new[] { C(0.98f, 0.9f, 0.92f), C(1f, 0.62f, 0.75f), C(0.9f, 0.3f, 0.45f) }, light = C(1f, 0.82f, 0.86f) },
        };

        public static event Action OnChanged;

        static Color C(float r, float g, float b) { return new Color(r, g, b); }

        public static BoatSkin Find(string id)
        {
            foreach (BoatSkin s in All) if (s.id == id) return s;
            return null;
        }

        public static bool Owns(BoatSkin s) { return s != null && (s.cost <= 0 || SaveVault.GetInt(OwnedKey(s), 0) == 1); }

        public static BoatSkin Equipped
        {
            get
            {
                BoatSkin s = Find(PlayerPrefs.GetString(EquipKey, All[0].id));
                return s != null && Owns(s) ? s : All[0];
            }
        }

        public static bool IsEquipped(BoatSkin s) { return s == Equipped; }

        /// <summary>True until the skin's Captain's Log condition is met (the Wanderer waits for the Kraken).</summary>
        public static bool Locked(BoatSkin s) { return s != null && !string.IsNullOrEmpty(s.unlockStat) && !Owns(s) && VoyageLog.Stat(s.unlockStat) < 1; }

        public static bool CanBuy(BoatSkin s) { return s != null && !Owns(s) && !Locked(s) && Pearls.Total >= s.cost; }

        /// <summary>Spends the pearls and puts the skin on. False if it is owned already or too dear.</summary>
        public static bool Buy(BoatSkin s)
        {
            if (s == null || Owns(s) || Locked(s) || !Pearls.Spend(s.cost)) return false;
            SaveVault.SetInt(OwnedKey(s), 1);
            SaveVault.Save();
            Pearls.NotifyChanged();
            Equip(s);
            return true;
        }

        public static void Equip(BoatSkin s)
        {
            if (!Owns(s)) return;
            PlayerPrefs.SetString(EquipKey, s.id);
            PlayerPrefs.Save();
            Wear(s);
            if (OnChanged != null) OnChanged();
        }

        /// <summary>Testing only (editor menu): own every skin, or forget them all and go back to the Wayfarer.</summary>
        public static void DebugSetAllOwned(bool owned)
        {
            foreach (BoatSkin s in All)
                if (s.cost > 0) { if (owned) SaveVault.SetInt(OwnedKey(s), 1); else SaveVault.DeleteKey(OwnedKey(s)); }
            if (!owned) PlayerPrefs.DeleteKey(EquipKey);
            PlayerPrefs.Save();
            SaveVault.Save();
            Wear(Equipped);
            if (OnChanged != null) OnChanged();
        }

        /// <summary>Dresses the boat in a skin without owning it (playtest keys, previews).</summary>
        public static void Wear(BoatSkin s) { if (s != null) Wear(s, SkinForms.Look(s)); }
        public static void Wear(BoatSkin s, int form)
        {
            if (BoatController.Instance != null) BoatModel.ApplySkin(BoatController.Instance, s, form);
        }
    }
}
