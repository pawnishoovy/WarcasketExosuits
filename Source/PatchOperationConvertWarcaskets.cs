using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Verse;
using static WarcasketExosuits.DefXml;

namespace WarcasketExosuits
{
    /// <summary>
    /// Turns every warcasket part into the worn half of an exosuit module and adds a craftable item for the other half.
    /// Mass, cost and research are copied as they stand when this runs, so rebalancing patches have to come first.
    /// </summary>
    public class PatchOperationConvertWarcaskets : PatchOperation
    {
        public const string ItemSuffix = "_Module";

        private const string WarcasketDefXPath = "Defs/VFEPirates.WarcasketDef";
        private const string DefaultRotation = "defaultData";
        private static readonly string[] Rotations = { DefaultRotation, "dataNorth", "dataEast", "dataSouth", "dataWest" };

#pragma warning disable CS0649 // Assigned from XML
        public class Slot
        {
            public string flag;
            public string slot;
            public string thingClass;
            public string labelSuffix = "";
            public float hitPoints;
            public float hitPointsPerMass;
            public float carryingCapacityPerMass;
            public XmlContainer statBases;
            public XmlContainer apparel;
            public XmlContainer layers;
            public XmlContainer recipeMaker;
        }

        public class Tier
        {
            public string research;
            public float factor = 1f;
            public string recipeUser;
            public int crafting;
        }

        private List<Slot> slots;
        private List<Tier> tiers;
#pragma warning restore CS0649

        private DefXml defs;

        protected override bool ApplyWorker(XmlDocument xml)
        {
            defs = new DefXml(xml);
            bool any = false;
            foreach (var worn in xml.SelectNodes(WarcasketDefXPath + "[defName]").OfType<XmlElement>().ToList())
            {
                var slot = slots.FirstOrDefault(s => defs.Resolve(worn, s.flag)?.InnerText.Trim().ToLowerInvariant() == "true");
                if (slot != null)
                {
                    AddItem(worn, slot);
                    ConvertWorn(worn, slot);
                    any = true;
                }
            }
            defs = null;
            return any;
        }

        private void ConvertWorn(XmlElement worn, Slot slot)
        {
            SetText(worn, "thingClass", slot.thingClass);

            var apparel = GetOrAdd(worn, "apparel");
            var drawData = MakeDrawData(worn, slot);
            foreach (var field in slot.apparel.node.ChildNodes.OfType<XmlElement>())
            {
                SetOverriding(apparel, field);
            }
            SetOverriding(apparel, drawData);

            if (slot.statBases != null)
            {
                foreach (var stat in slot.statBases.node.ChildNodes.OfType<XmlElement>())
                {
                    if (defs.Resolve(worn, "statBases/" + stat.Name) == null)
                    {
                        GetOrAdd(worn, "statBases").AppendChild(worn.OwnerDocument.ImportNode(stat, true));
                    }
                }
            }
            if (slot.carryingCapacityPerMass > 0f)
            {
                SetText(GetOrAdd(worn, "equippedStatOffsets"), "CarryingCapacity", ToText(Mass(worn) * slot.carryingCapacityPerMass));
            }

            var comps = GetOrAdd(worn, "comps");
            if (!defs.Chain(worn).Any(def => def.SelectSingleNode("comps/li[compClass='CompQuality']") != null))
            {
                SetText(Add(comps, "li"), "compClass", "CompQuality");
            }
            AddModuleComp(comps, slot, "ItemDef", worn["defName"].InnerText + ItemSuffix);
        }

        private void AddItem(XmlElement worn, Slot slot)
        {
            string wornDefName = worn["defName"].InnerText;
            var research = defs.Resolve(worn, "researchPrerequisites");
            var tier = FindTier(research);

            var item = worn.OwnerDocument.CreateElement("ThingDef");
            item.SetAttribute("ParentName", "ModuleItemBase");
            foreach (var attribute in new[] { "MayRequire", "MayRequireAnyOf" })
            {
                if (worn.HasAttribute(attribute))
                {
                    item.SetAttribute(attribute, worn.GetAttribute(attribute));
                }
            }

            SetText(item, "defName", wornDefName + ItemSuffix);
            SetText(item, "label", defs.Resolve(worn, "label")?.InnerText + slot.labelSuffix);
            SetText(item, "description", defs.Resolve(worn, "description")?.InnerText);
            SetText(Add(item, "descriptionHyperlinks"), "ThingDef", wornDefName);
            SetText(Add(item, "graphicData"), "texPath", defs.Resolve(worn, "graphicData/texPath")?.InnerText);

            var statBases = Add(item, "statBases");
            SetText(statBases, "MaxHitPoints", ToText((int)((slot.hitPoints + Mass(worn) * slot.hitPointsPerMass) * tier.factor)));
            SetText(statBases, "Mass", ToText(Mass(worn)));

            var costList = defs.Resolve(worn, "costList");
            if (costList != null)
            {
                item.AppendChild(costList.CloneNode(true));
                var recipeMaker = (XmlElement)item.AppendChild(item.OwnerDocument.ImportNode(slot.recipeMaker.node, true));
                SetText(recipeMaker, "workAmount", ToText((int)(Number(recipeMaker["workAmount"]) * tier.factor)));
                SetText(Add(recipeMaker, "recipeUsers"), "li", tier.recipeUser);
                SetText(Add(recipeMaker, "skillRequirements"), "Crafting", ToText(tier.crafting));
                if (research != null)
                {
                    recipeMaker.AppendChild(research.CloneNode(true));
                }
            }

            AddModuleComp(Add(item, "comps"), slot, "EquipedThingDef", wornDefName);
            worn.ParentNode.AppendChild(item);
        }

        private Tier FindTier(XmlElement research)
        {
            var projects = research?.ChildNodes.OfType<XmlElement>().Select(li => li.InnerText.Trim()).ToList();
            return tiers.LastOrDefault(tier => projects != null && projects.Contains(tier.research)) ?? tiers[0];
        }

        /// <summary>
        /// VFE Pirates stacks the parts with large height offsets, which would put them in front of everything else an exosuit draws.
        /// Those are swapped for render layers.
        /// </summary>
        private XmlElement MakeDrawData(XmlElement worn, Slot slot)
        {
            var drawData = worn.OwnerDocument.CreateElement("drawData");
            foreach (var field in defs.Resolve(worn, "apparel/drawData")?.ChildNodes.OfType<XmlElement>() ?? Enumerable.Empty<XmlElement>())
            {
                if (!Rotations.Contains(field.Name))
                {
                    drawData.AppendChild(field.CloneNode(true));
                }
            }
            foreach (var rotation in Rotations)
            {
                var original = defs.Resolve(worn, "apparel/drawData/" + rotation);
                var data = original != null ? (XmlElement)original.CloneNode(true) : worn.OwnerDocument.CreateElement(rotation);
                SetText(data, "layer", (slot.layers.node[rotation] ?? slot.layers.node[DefaultRotation]).InnerText);
                if (data["offset"] != null)
                {
                    var offset = data["offset"].InnerText.Trim('(', ')', ' ').Split(',');
                    SetText(data, "offset", $"({offset[0].Trim()}, 0, {offset[2].Trim()})");
                }
                drawData.AppendChild(data);
            }
            return drawData;
        }

        private static void AddModuleComp(XmlElement comps, Slot slot, string linkField, string linkedDefName)
        {
            var comp = Add(comps, "li");
            comp.SetAttribute("Class", "Exosuit.CompProperties_ExosuitModule");
            SetText(comp, linkField, linkedDefName);
            SetText(Add(comp, "occupiedSlots"), "li", slot.slot);
        }

        private float Mass(XmlElement worn)
        {
            return Number(defs.Resolve(worn, "statBases/Mass"));
        }
    }
}
