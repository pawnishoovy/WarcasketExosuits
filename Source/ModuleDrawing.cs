using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>Adjusts how other mods' modules are drawn on a warcasket.</summary>
    [HarmonyPatch(typeof(PawnRenderTree), "AddChild")]
    public static class ModuleDrawing
    {
        private static readonly AccessTools.FieldRef<PawnRenderNode, PawnRenderNodeProperties> NodeProps =
            AccessTools.FieldRefAccess<PawnRenderNode, PawnRenderNodeProperties>("props");

        private static readonly Func<object, object> ShallowCopy =
            AccessTools.MethodDelegate<Func<object, object>>(typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic));

        public static void Prefix(PawnRenderTree __instance, PawnRenderNode child)
        {
            if (child?.apparel == null)
            {
                return;
            }
            if (RightMountDrawing.TryGetFor(__instance.pawn, child.apparel, out var drawing))
            {
                drawing.Refit(child);
            }
            else
            {
                ArmDrawing.Raise(__instance.pawn, child);
            }
        }

        /// <summary>Gives the node its own properties, because the originals are shared by every pawn with the module.</summary>
        public static void ChangeDrawData(this PawnRenderNode node, Func<Rot4, DrawData.RotationalData, DrawData.RotationalData> change, float sizeFactor = 1f)
        {
            var original = node.Props.drawData;
            if (original == null)
            {
                return;
            }
            var changed = DrawData.NewWithData(Rot4.AllRotations.Select(rotation => change(rotation, new DrawData.RotationalData(rotation, original.LayerForRot(rotation, node.Props.baseLayer))
            {
                offset = original.OffsetForRot(rotation),
                pivot = original.PivotForRot(rotation),
                rotationOffset = original.RotationOffsetForRot(rotation),
                flip = original.FlipForRot(rotation),
            })).ToArray());
            changed.scale = original.scale * sizeFactor;

            var props = (PawnRenderNodeProperties)ShallowCopy(node.Props);
            props.drawData = changed;
            NodeProps(node) = props;
        }
    }
}
