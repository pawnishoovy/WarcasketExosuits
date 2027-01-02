using System.Linq;
using System.Xml;
using Verse;
using static WarcasketExosuits.DefXml;

namespace WarcasketExosuits
{
    /// <summary>
    /// Gives every weapon that VFE Pirates only builds as a crate an ordinary recipe, with the crate's research.
    /// </summary>
    public class PatchOperationCraftCratedWeapons : PatchOperation
    {
        public class Bench
        {
            public string recipeUser;
            public int crafting;
        }

#pragma warning disable CS0649 // Assigned from XML
        private Bench industrial;
        private Bench spacer;
        private XmlContainer recipeMaker;
#pragma warning restore CS0649

        protected override bool ApplyWorker(XmlDocument xml)
        {
            var defs = new DefXml(xml);
            bool any = false;
            foreach (var crate in xml.SelectNodes("Defs/ThingDef[comps/li/weaponToEquip]").OfType<XmlElement>().ToList())
            {
                string weaponDefName = crate.SelectSingleNode("comps/li/weaponToEquip").InnerText.Trim();
                if (xml.SelectSingleNode($"Defs/ThingDef[defName=\"{weaponDefName}\"]") is XmlElement weapon)
                {
                    AddRecipe(defs, weapon, crate);
                    any = true;
                }
            }
            return any;
        }

        private void AddRecipe(DefXml defs, XmlElement weapon, XmlElement crate)
        {
            if (defs.Resolve(weapon, "costList") == null)
            {
                weapon.AppendChild(defs.Resolve(crate, "costList").CloneNode(true));
            }
            var bench = defs.Resolve(weapon, "costList/ComponentSpacer") != null ? spacer : industrial;

            // VFE Pirates sets IsNull on the parent defs' recipes. Merging clears that; overriding with Inherit="False" would keep it.
            var maker = SetOverriding(weapon, recipeMaker.node as XmlElement);
            maker.RemoveAttribute("Inherit");
            SetText(maker, "unfinishedThingDef", defs.Resolve(weapon, "verbs") != null ? "UnfinishedGun" : "UnfinishedWeapon");
            SetText(Add(maker, "recipeUsers"), "li", bench.recipeUser);
            SetText(Add(maker, "skillRequirements"), "Crafting", ToText(bench.crafting));

            var research = Add(maker, "researchPrerequisites");
            foreach (var project in defs.Chain(crate).SelectMany(def => def.SelectNodes("researchPrerequisites/li").OfType<XmlElement>()))
            {
                research.AppendChild(project.CloneNode(true));
            }
        }
    }
}
