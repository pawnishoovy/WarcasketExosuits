using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using Verse;

namespace WarcasketExosuits
{
    /// <summary>Reads and edits def XML at patch time, before inheritance has been resolved.</summary>
    public class DefXml
    {
        private readonly Dictionary<string, XmlElement> parents = new Dictionary<string, XmlElement>();

        public DefXml(XmlDocument xml)
        {
            foreach (var def in xml.SelectNodes("Defs/*[@Name]").OfType<XmlElement>())
            {
                parents.TryAdd(def.GetAttribute("Name"), def);
            }
        }

        /// <summary>The def, then each of its XML parents.</summary>
        public IEnumerable<XmlElement> Chain(XmlElement def)
        {
            while (def != null)
            {
                yield return def;
                def = parents.GetValueOrDefault(def.GetAttribute("ParentName"));
            }
        }

        /// <summary>The closest value for a field, inherited or not.</summary>
        public XmlElement Resolve(XmlElement def, string path)
        {
            return Chain(def).Select(node => node.SelectSingleNode(path) as XmlElement).FirstOrDefault(node => node != null);
        }

        public static float Number(XmlElement element)
        {
            return element == null ? 0f : float.Parse(element.InnerText, CultureInfo.InvariantCulture);
        }

        public static string ToText(float value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static XmlElement Add(XmlElement parent, string name)
        {
            return (XmlElement)parent.AppendChild(parent.OwnerDocument.CreateElement(name));
        }

        public static XmlElement GetOrAdd(XmlElement parent, string name)
        {
            return parent[name] ?? Add(parent, name);
        }

        public static void SetText(XmlElement parent, string name, string text)
        {
            GetOrAdd(parent, name).InnerText = text ?? "";
        }

        /// <summary>Replaces a field outright, instead of merging it with the parent def's.</summary>
        public static XmlElement SetOverriding(XmlElement parent, XmlElement field)
        {
            if (parent[field.Name] != null)
            {
                parent.RemoveChild(parent[field.Name]);
            }
            var added = (XmlElement)parent.AppendChild(parent.OwnerDocument.ImportNode(field, true));
            if (added.ChildNodes.OfType<XmlElement>().Any())
            {
                added.SetAttribute("Inherit", "False");
            }
            return added;
        }
    }
}
