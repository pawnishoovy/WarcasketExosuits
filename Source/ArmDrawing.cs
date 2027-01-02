using System.Linq;
using Exosuit;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>
    /// Arm modules are layered for dragoons, whose bodies and shoulder pads are drawn lower than a warcasket's.
    /// This brings the ones on the viewer's side above the pads.
    /// </summary>
    public static class ArmDrawing
    {
        private const string RightArm = "ArmRight";
        private const string LeftArm = "ArmLeft";

        /// <summary>Just above the shoulder pads, which Warcaskets.xml puts at 45.</summary>
        private const float LowestLayer = 46f;

        /// <summary>Keeps the modules in their own order without reaching the ones that are already above the pads.</summary>
        private const float LayerSpacing = 0.1f;

        public static void Raise(Pawn pawn, PawnRenderNode node)
        {
            var slots = node.apparel.TryGetComp<CompSuitModule>()?.Slots;
            if (slots == null || pawn == null || !pawn.TryGetExosuitCore(out var core) || !(core is WarcasketCore))
            {
                return;
            }

            // Two-handed modules are drawn on the right arm.
            if (slots.Any(slot => slot.defName == RightArm))
            {
                Raise(node, Rot4.East);
            }
            else if (slots.Any(slot => slot.defName == LeftArm))
            {
                Raise(node, Rot4.West);
            }
        }

        public static void Raise(PawnRenderNode node, Rot4 nearSide)
        {
            node.ChangeDrawData((rotation, data) =>
            {
                // Negative layers are meant to be behind the body.
                if ((rotation == Rot4.South || rotation == nearSide) && data.layer >= 0f && data.layer < LowestLayer)
                {
                    data.layer = LowestLayer + data.layer * LayerSpacing;
                }
                return data;
            });
        }
    }
}
