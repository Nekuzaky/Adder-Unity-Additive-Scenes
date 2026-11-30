using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The pieces every Adder inspector shares: a card with the component's icon and what it does, the default
    /// fields, a live status line in Play Mode and problems with their fixes.
    /// </summary>
    internal static class InspectorKit
    {
        #region Main API

        /// <summary>Root of an inspector: stylesheet, card, then the serialized fields.</summary>
        public static VisualElement Begin(UnityEditor.Editor editor, string icon, string title, string description, string docs)
        {
            var root = Ui.Box("ad-inspector");
            Glyphs.Style(root);
            root.Add(Card(icon, title, description, docs));
            var fields = new VisualElement();
            InspectorElement.FillDefaultInspector(fields, editor.serializedObject, editor);
            RemoveScriptField(fields);
            root.Add(fields);
            return root;
        }

        public static VisualElement Card(string icon, string title, string description, string docs)
        {
            var card = Ui.Box("ad-card");
            card.Add(Glyphs.AssetImage(icon, "ad-asset-icon--large"));
            var text = Ui.Box("ad-card-text");
            text.Add(Ui.Styled(title, "ad-card-title"));
            text.Add(Ui.Styled(description, "ad-card-description"));
            card.Add(text);
            if (!string.IsNullOrEmpty(docs)) card.Add(Ui.IconButton(Glyphs.Docs, "Documentation", () => Application.OpenURL(docs), "ad-button--flat", "ad-button--small"));
            return card;
        }

        /// <summary>A status line refreshed several times a second, with a glyph and a tone (idle, busy or live).</summary>
        public static VisualElement Status(Func<(string glyph, string text, string tone)> read)
        {
            var status = Ui.Box("ad-status");
            var icon = Glyphs.Icon(Glyphs.Live);
            var label = new Label();
            status.Add(icon);
            status.Add(label);

            void Update()
            {
                var (glyph, text, tone) = read();
                Ui.Show(status, !string.IsNullOrEmpty(text));
                if (string.IsNullOrEmpty(text)) return;
                Glyphs.Set(icon, glyph);
                label.text = text;
                status.EnableInClassList("ad-status--idle", tone == "idle");
                status.EnableInClassList("ad-status--busy", tone == "busy");
            }

            Update();
            status.schedule.Execute(Update).Every(150);
            return status;
        }

        /// <summary>Problems rebuilt only when <paramref name="key"/> changes, so their buttons stay clickable.</summary>
        public static VisualElement Problems(Func<string> key, Action<VisualElement> build)
        {
            var container = new VisualElement();
            string last = null;

            void Update()
            {
                var current = key();
                if (current == last) return;
                last = current;
                container.Clear();
                build(container);
            }

            Update();
            container.schedule.Execute(Update).Every(300);
            return container;
        }

        #endregion


        #region Tools and Utilities

        private static void RemoveScriptField(VisualElement fields)
        {
            var script = fields.Q<PropertyField>("PropertyField:m_Script");
            script?.RemoveFromHierarchy();
        }

        #endregion
    }
}
