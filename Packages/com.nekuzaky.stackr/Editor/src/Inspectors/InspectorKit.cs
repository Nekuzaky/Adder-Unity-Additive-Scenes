using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal static class InspectorKit
    {
        #region Main API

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
            if (!string.IsNullOrEmpty(docs)) card.Add(Ui.IconButton(Glyphs.Docs, "Documentation", () => StudioWindow.OpenPage(docs), "ad-button--flat", "ad-button--small"));
            return card;
        }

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

        public static PropertyField Field(VisualElement root, string property) => root.Q<PropertyField>("PropertyField:" + property);

        public static void ShowWhen(VisualElement root, string property, Func<bool> visible)
        {
            var field = Field(root, property);
            if (field == null) return;
            Ui.Show(field, visible());
            root.schedule.Execute(() => Ui.Show(field, visible())).Every(200);
        }

        public static void SetActions(VisualElement root, string property, Func<SceneSet> read)
        {
            var container = Ui.Box("ad-set-actions");
            SceneSet shown = null;
            string key = null;

            void Update()
            {
                var set = read();
                var current = set != null ? SceneSetPanel.ActionKey(set) : null;
                if (set == shown && current == key) return;
                shown = set;
                key = current;
                container.Clear();
                if (set != null) container.Add(SceneSetPanel.ActionRow(set, compact: true));
            }

            Update();
            container.schedule.Execute(Update).Every(300);
            var field = Field(root, property);
            if (field?.parent != null) field.parent.Insert(field.parent.IndexOf(field) + 1, container);
            else root.Add(container);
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
