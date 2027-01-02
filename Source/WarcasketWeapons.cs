using System.Collections.Generic;
using System.Linq;
using Fortified;
using VEF.Weapons;
using Verse;

namespace WarcasketExosuits
{
    public static class WarcasketWeapons
    {
        private const string WarcasketTrait = "VFEP_WarcasketTrait";

        /// <summary>
        /// Adds every suit that could carry warcasket weapons to those weapons' tier. Other exosuit mods list their suits
        /// on the weapon itself, and not every one is also listed on the tier.
        /// </summary>
        /// <param name="cores">Converted warcasket bodies, all of which can carry these weapons.</param>
        public static void AddSuitsToTiers(IEnumerable<ThingDef> cores)
        {
            foreach (var weapon in DefDatabase<ThingDef>.AllDefs)
            {
                var heavy = weapon.GetModExtension<HeavyWeapon>();
                var tier = weapon.GetModExtension<HeavyEquippableExtension>()?.EquippableDef;
                if (heavy?.supportedTraits == null || tier == null || !heavy.supportedTraits.Contains(WarcasketTrait))
                {
                    continue;
                }
                var suits = (heavy.supportedArmors ?? new List<string>()).Select(DefDatabase<ThingDef>.GetNamedSilentFail).Where(suit => suit != null);
                tier.EquippableWithApparel ??= new List<ThingDef>();
                tier.EquippableWithApparel.AddRange(suits.Concat(cores).Except(tier.EquippableWithApparel).ToList());
            }
        }
    }
}
