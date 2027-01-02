using System.Linq;
using Exosuit;
using HarmonyLib;
using Mechsuit;
using UnityEngine;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// Right shoulder modules are positioned for dragoons, whose bodies are drawn much larger than a warcasket.
    /// This goes on a core and refits them to it.
    /// </summary>
    public class RightMountDrawing : DefModExtension
    {
        private const string RightMount = "MountRight";
        private const string BackMount = "Attachment";

        /// <summary>Fixed drop that the framework gives to turret guns, in cells.</summary>
        private const float TurretGunDrop = 0.5f;

        public float distanceFactor = 1f;
        public float sizeFactor = 1f;
        public DrawData offsets;

        public static bool TryGetFor(Pawn pawn, Thing module, out RightMountDrawing drawing)
        {
            drawing = null;
            var slots = module?.TryGetComp<CompSuitModule>()?.Slots;
            // Large packs also take the right mount, but sit on the back.
            if (slots == null || !slots.Any(slot => slot.defName == RightMount) || slots.Any(slot => slot.defName == BackMount))
            {
                return false;
            }
            if (pawn != null && pawn.TryGetExosuitCore(out var core))
            {
                drawing = core.def.GetModExtension<RightMountDrawing>();
            }
            return drawing != null;
        }

        public void Refit(PawnRenderNode node)
        {
            float drop = node is Mechsuit.PawnRenderNode_TurretGun ? TurretGunDrop : 0f;
            node.ChangeDrawData((rotation, data) =>
            {
                data.offset = Refit(data.offset ?? Vector3.zero, rotation, drop) + new Vector3(0f, 0f, drop);
                return data;
            }, sizeFactor);
        }

        /// <summary>Where the turret's gun is drawn, for aiming and muzzle effects.</summary>
        public Vector3 RefitTurretGun(Vector3 offset, Rot4 rotation)
        {
            return Refit(offset, rotation, TurretGunDrop);
        }

        private Vector3 Refit(Vector3 offset, Rot4 rotation, float drop)
        {
            offset.z -= drop;
            return offset * distanceFactor + (offsets?.OffsetForRot(rotation) ?? Vector3.zero);
        }
    }

    [HarmonyPatch(typeof(CompTurretGun), "TryGetTurretOffset")]
    public static class CompTurretGun_TryGetTurretOffset_Patch
    {
        public static void Postfix(CompTurretGun __instance, bool __result, ref Vector3 offset)
        {
            var pawn = (__instance.parent as RimWorld.Apparel)?.Wearer;
            if (__result && RightMountDrawing.TryGetFor(pawn, __instance.parent, out var drawing))
            {
                offset = drawing.RefitTurretGun(offset, pawn.Rotation);
            }
        }
    }
}
