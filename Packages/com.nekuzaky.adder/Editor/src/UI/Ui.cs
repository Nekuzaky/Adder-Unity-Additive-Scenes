using System;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>Small builders for the Adder editor UI, styled by <c>Adder.uss</c>.</summary>
    internal static class Ui
    {
        #region Main API

        public static Button IconButton(string glyph, string tooltip, Action click, params string[] classes)
        {
            var button = new Button(click) { tooltip = tooltip };
            button.AddToClassList("ad-button");
            button.AddToClassList("ad-button--icon");
            button.Add(Glyphs.Icon(glyph));
            foreach (var className in classes) button.AddToClassList(className);
            return button;
        }

        public static Button TextButton(string glyph, string text, Action click, params string[] classes)
        {
            var button = new Button(click);
            button.AddToClassList("ad-button");
            if (!string.IsNullOrEmpty(glyph)) button.Add(Glyphs.Icon(glyph));
            var label = new Label(text);
            if (!string.IsNullOrEmpty(glyph)) label.AddToClassList("ad-button-label");
            button.Add(label);
            foreach (var className in classes) button.AddToClassList(className);
            return button;
        }

        public static VisualElement GroupTitle(string glyph, string text)
        {
            var title = Box("ad-group-title");
            if (!string.IsNullOrEmpty(glyph)) title.Add(Glyphs.Icon(glyph, "ad-icon--small", "ad-icon--dim"));
            title.Add(new Label(text.ToUpperInvariant()));
            return title;
        }

        /// <summary>"1 scene", "6 scenes".</summary>
        public static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? string.Empty : "s")}";

        public static Label Help(string text) => Styled(text, "ad-help");

        public static Label Styled(string text, params string[] classes)
        {
            var label = new Label(text);
            foreach (var className in classes) label.AddToClassList(className);
            return label;
        }

        public static Label Chip(string text, string tone, string tooltip = null)
        {
            var chip = Styled(text, "ad-chip");
            if (!string.IsNullOrEmpty(tone)) chip.AddToClassList("ad-chip--" + tone);
            chip.tooltip = tooltip;
            return chip;
        }

        public static Label StateChip(SceneState state) => state switch
        {
            SceneState.Loaded => Chip("Loaded", "good"),
            SceneState.Loading => Chip("Loading", "warn"),
            SceneState.Ready => Chip("Preloaded", "info"),
            SceneState.Unloading => Chip("Unloading", "warn"),
            _ => Chip("Unloaded", null),
        };

        public static string StateClass(SceneState state) => state switch
        {
            SceneState.Loaded => "ad-cell--good",
            SceneState.Loading or SceneState.Unloading => "ad-cell--warn",
            SceneState.Ready => "ad-cell--info",
            _ => "ad-cell--dim",
        };

        /// <summary>A warning, error or note in plain words, with an optional fix button.</summary>
        public static VisualElement Problem(string text, string fixLabel = null, Action fix = null, string tone = "warn")
        {
            var row = Box("ad-problem");
            if (tone != "warn") row.AddToClassList("ad-problem--" + tone);
            var glyph = tone == "info" ? Glyphs.Info : Glyphs.Warning;
            row.Add(Glyphs.Icon(glyph, tone == "error" ? "ad-icon--bad" : tone == "info" ? "ad-icon--dim" : "ad-icon--warn"));
            row.Add(Styled(text, "ad-problem-text"));
            if (fix != null) row.Add(TextButton(Glyphs.Fix, fixLabel ?? "Fix", fix, "ad-button--small"));
            return row;
        }

        public static VisualElement Ok(string text)
        {
            var row = Box("ad-ok");
            row.Add(Glyphs.Icon(Glyphs.Ok, "ad-icon--good"));
            row.Add(new Label(text) { style = { color = new UnityEngine.Color(0.38f, 0.75f, 0.52f) } });
            return row;
        }

        public static VisualElement Stat(string label, out Label value)
        {
            var stat = Box("ad-stat");
            value = Styled("0", "ad-stat-value");
            stat.Add(value);
            stat.Add(Styled(label, "ad-stat-label"));
            return stat;
        }

        public static VisualElement Empty(string glyph, string title, string text)
        {
            var empty = Box("ad-empty");
            empty.Add(Glyphs.Icon(glyph));
            empty.Add(Styled(title, "ad-empty-title"));
            empty.Add(Styled(text, "ad-empty-text"));
            return empty;
        }

        public static VisualElement Spacer() => Box("ad-spacer");

        public static VisualElement Box(params string[] classes)
        {
            var box = new VisualElement();
            foreach (var className in classes) box.AddToClassList(className);
            return box;
        }

        public static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public static string Milliseconds(float value) => value < 1f ? $"{value:0.00} ms" : value < 1000f ? $"{value:0} ms" : $"{value / 1000f:0.00} s";

        #endregion
    }
}
