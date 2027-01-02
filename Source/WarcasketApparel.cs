using System.Linq;
using Exosuit;
using RimWorld;
using VEF.Apparels;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// The framework's core takes every hit without asking its own comps, which would leave shields built into a warcasket body idle.
    /// </summary>
    public class WarcasketCore : Exosuit_Core
    {
        public override bool CheckPreAbsorbDamage(DamageInfo dinfo)
        {
            if (!ExosuitArmorModel.passingThroughToPilot)
            {
                foreach (var comp in AllComps)
                {
                    comp.PostPreApplyDamage(ref dinfo, out bool absorbed);
                    if (absorbed)
                    {
                        return true;
                    }
                }
            }
            return AbsorbsHit(dinfo) && base.CheckPreAbsorbDamage(dinfo);
        }

        /// <summary>VEF's shields look up their stats once, when the suit is made. Its quality is only set after that.</summary>
        public override void Notify_Equipped(Pawn pawn)
        {
            foreach (var shield in AllComps.OfType<CompShieldBubble>())
            {
                shield.cachedMaxShield = 0f;
                shield.cachedMaxRecharge = 0f;
            }
            base.Notify_Equipped(pawn);
        }

        /// <summary>Whether the suit's structure takes a hit that got past its shields. Otherwise it goes on to the pilot.</summary>
        protected virtual bool AbsorbsHit(DamageInfo dinfo)
        {
            return true;
        }
    }

    /// <summary>Same as VFE Pirates' Apparel_GuardianShoulders, which can't be used because it is an entombing part.</summary>
    public class GuardianShoulders : Apparel
    {
        private const float AbsorbChance = 0.25f;

        public override bool CheckPreAbsorbDamage(DamageInfo dinfo)
        {
            return Rand.Chance(AbsorbChance) || base.CheckPreAbsorbDamage(dinfo);
        }
    }
}
