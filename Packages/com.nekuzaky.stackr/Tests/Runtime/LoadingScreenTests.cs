using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.PlayTests
{
    [PrebuildSetup(typeof(RealSceneSetup))]
    [PostBuildCleanup(typeof(RealSceneSetup))]
    public sealed class LoadingScreenTests
    {
        #region Private and Protected

        private GameObject _host;
        private RenderTexture _target;
        private SceneSet _set;

        #endregion


        #region Unity API

        [UnityTearDown]
        public IEnumerator Clean()
        {
            yield return Stackr.UnloadAll(includePersistent: true);
            if (_host != null) Object.Destroy(_host);
            if (_target != null) _target.Release();
            if (_set != null) Object.Destroy(_set);
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator TrackedRequest_ShowsTheScreenUntilItIsDone()
        {
            var screen = CreateScreen(minimum: 0.2f);
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);

            var operation = LoadingScreen.Track(Stackr.Load(_set));
            yield return null;
            Assert.IsTrue(screen.IsVisible, "The screen appears as soon as a request is tracked.");

            yield return operation;
            Assert.IsTrue(screen.IsVisible, "The bar fills to the end before the screen hides.");

            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(1f, screen.Progress, 0.001f);
            Assert.IsFalse(screen.IsVisible, "The screen fades out once the request is done and the minimum time is over.");
        }

        [UnityTest]
        public IEnumerator TransitionWithNothingToLoad_EndsDespiteTheScreen()
        {
            CreateScreen(minimum: 0f);
            var fade = StackrTransition.Fade(fadeOut: 0f, fadeIn: 0f, showLoadingScreen: true);

            var transition = Stackr.Transition(fade, () => null);
            var deadline = Time.realtimeSinceStartup + 5f;
            while (!transition.IsDone && Time.realtimeSinceStartup < deadline) yield return null;
            Object.Destroy(fade);

            Assert.IsTrue(transition.IsDone);
        }

        [UnityTest]
        public IEnumerator UntrackedRequest_DoesNotShowTheScreen()
        {
            var screen = CreateScreen(minimum: 0f);
            _set = SceneSet.Create("Chunk", RealSceneSetup.Gameplay);

            Stackr.Load(_set);
            for (var i = 0; i < 10; i++)
            {
                Assert.IsFalse(screen.IsVisible, "Streaming in the background never brings the screen up.");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Screen_DrawsOnItsPanel()
        {
            var screen = CreateScreen(minimum: 1f);
            _set = SceneSet.Create("Level", RealSceneSetup.Lighting);
            LoadingScreen.Track(Stackr.Load(_set));
            yield return new WaitForSecondsRealtime(0.17f);
            Capture("loading-screen");
            yield return new WaitForSecondsRealtime(0.33f);

            var image = Read();
            var center = image.GetPixel(image.width / 2, image.height / 4);
            Object.Destroy(image);

            Assert.IsTrue(screen.IsVisible);
            Assert.Less(Mathf.Abs(center.r - screen.m_background.r) + Mathf.Abs(center.b - screen.m_background.b), 0.1f, "The background covers the panel.");
        }

        #endregion


        #region Tools and Utilities

        private LoadingScreen CreateScreen(float minimum)
        {
            _host = new GameObject("Loading Screen");
            _host.SetActive(false);
            var screen = _host.AddComponent<LoadingScreen>();
            screen.m_panelSettings = Panel();
            screen.m_minimumDuration = minimum;
            screen.m_fadeDuration = 0.1f;
            screen.m_dontDestroyOnLoad = false;
            screen.m_tips = new[] { "Scenes shared by two sets are loaded once." };
            _host.SetActive(true);
            return screen;
        }

        private PanelSettings Panel()
        {
#if UNITY_EDITOR
            var shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset");
            Assert.IsNotNull(shipped, "The package ships its panel settings.");
            var panel = Object.Instantiate(shipped);
#else
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
#endif
            _target = new RenderTexture(960, 540, 24);
            panel.targetTexture = _target;
            return panel;
        }

        private Texture2D Read()
        {
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var image = new Texture2D(_target.width, _target.height, TextureFormat.RGBA32, mipChain: false);
            image.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            return image;
        }

        private void Capture(string name)
        {
            var folder = System.Environment.GetEnvironmentVariable("STACKR_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            var image = Read();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            Object.Destroy(image);
        }

        #endregion
    }
}
