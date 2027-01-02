using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using VFEPirates;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// The Brute's shield detonation. VFE Pirates' own is scaled for a shield several times stronger:
    /// with the one from Shields.xml it would reach 3 cells for 8 damage.
    /// </summary>
    public class ShieldDetonation : Verb_ShieldDetonation
    {
        /// <summary>What a full Brute set's shield holds at normal quality. Radius and damage are for this much, and scale with the energy.</summary>
        private const float ReferenceEnergy = 165f;
        private const float Radius = 5f;
        private const float Damage = 35f;

        protected override bool TryCastShot()
        {
            var shields = GetShieldComps.ToList();
            float strength = shields.Sum(shield => shield.Energy) / ReferenceEnergy;
            GenExplosion.DoExplosion(Caster.Position, Caster.Map, Radius * strength, DamageDefOf.Bomb, Caster,
                Mathf.RoundToInt(Damage * strength), weapon: EquipmentSource?.def, ignoredThings: new List<Thing> { Caster });
            foreach (var shield in shields)
            {
                shield.Energy = 0f;
            }
            return true;
        }
    }
}
