using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The icons of the editor UI (Bootstrap Icons, imported as vector images) and of the components.
    /// </summary>
    internal static class Glyphs
    {
        #region Public

        public const string Logo = "layers-fill";
        public const string Sets = "collection";
        public const string Live = "activity";
        public const string Streaming = "broadcast";
        public const string Zone = "bounding-box";
        public const string Warning = "exclamation-triangle-fill";
        public const string Ok = "check-circle-fill";
        public const string Info = "info-circle";
        public const string Docs = "book";
        public const string GitHub = "github";
        public const string Coffee = "cup-hot-fill";
        public const string Search = "search";
        public const string Open = "folder2-open";
        public const string Add = "plus-lg";
        public const string Close = "x-lg";
        public const string Load = "box-arrow-in-down";
        public const string Unload = "box-arrow-up";
        public const string Switch = "arrow-left-right";
        public const string Persistent = "pin-angle-fill";
        public const string Active = "star-fill";
        public const string Loading = "hourglass-split";
        public const string Unloaded = "dash-circle-fill";
        public const string Loaded = "record-circle-fill";
        public const string History = "clock-history";
        public const string Ping = "box-arrow-up-right";
        public const string Memory = "hdd-stack";
        public const string Scene = "file-earmark";
        public const string Fix = "magic";
        public const string Refresh = "arrow-repeat";
        public const string Time = "stopwatch";
        public const string Shared = "diagram-3-fill";
        public const string Cost = "cpu";
        public const string Build = "stack";
        public const string Map = "map";
        public const string Settings = "gear-fill";
        public const string Preload = "hourglass-bottom";
        public const string Reference = "link-45deg";
        public const string Transition = "circle-half";
        public const string Events = "lightning-fill";
        public const string Proxy = "box";
        public const string Debug = "bug-fill";

        /// <summary>The Adder stylesheet.</summary>
        public static StyleSheet StyleSheet => AssetDatabase.LoadAssetAtPath<StyleSheet>($"{Root}/Adder.uss");

        #endregion


        #region Private and Protected

        private const string Package = "Packages/com.nekuzaky.adder/Editor";
        private const string Root = Package + "/UI";
        private const string IconRoot = Package + "/Icons";
        private const string GlyphFolder = Root + "/Icons";

        private static readonly Dictionary<string, VectorImage> _cache = new();

        #endregion


        #region Main API

        public static VectorImage Get(string name)
        {
            if (_cache.TryGetValue(name, out var cached) && cached != null) return cached;

            var image = AssetDatabase.LoadAssetAtPath<VectorImage>($"{GlyphFolder}/{name}.svg");
            _cache[name] = image;
            return image;
        }

        public static VisualElement Icon(string name, params string[] classes)
        {
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("ad-icon");
            Set(icon, name);
            foreach (var className in classes) icon.AddToClassList(className);
            return icon;
        }

        public static void Set(VisualElement icon, string name)
        {
            var image = Get(name);
            icon.style.backgroundImage = image != null ? new StyleBackground(image) : StyleKeyword.Null;
        }

        /// <summary>A component icon (Scene Set, Streaming Zone...), from <c>Editor/Icons</c>.</summary>
        public static Texture2D AssetIcon(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{IconRoot}/{name}.png");

        public static Image AssetImage(string name, string className)
        {
            var image = new Image { image = AssetIcon(name), pickingMode = PickingMode.Ignore };
            image.AddToClassList(className);
            return image;
        }

        /// <summary>Adds the stylesheet once.</summary>
        public static void Style(VisualElement root)
        {
            var sheet = StyleSheet;
            if (sheet != null && !root.styleSheets.Contains(sheet)) root.styleSheets.Add(sheet);
        }

        #endregion
    }
}
