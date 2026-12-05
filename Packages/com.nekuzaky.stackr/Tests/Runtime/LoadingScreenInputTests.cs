using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.PlayTests
{
    [PrebuildSetup(typeof(RealSceneSetup))]
    [PostBuildCleanup(typeof(RealSceneSetup))]
    public sealed class LoadingScreenInputTests
    {
        #region Private and Protected

        private GameObject _host;
        private RenderTexture _target;
        private SceneSet _set;
        private StackrTransition _transition;

        #endregion


        #region Unity API

        [UnityTearDown]
        public IEnumerator Clean()
        {
            var deadline = Time.realtimeSinceStartup + 5f;
            while (Stackr.IsTransitioning && Time.realtimeSinceStartup < deadline)
            {
                if (LoadingScreen.Current != null) LoadingScreen.Current.Continue();
                yield return null;
            }
            yield return Stackr.UnloadAll(includePersistent: true);
            if (_host != null) Object.Destroy(_host);
            if (_target != null) _target.Release();
            if (_set != null) Object.Destroy(_set);
            if (_transition != null) Object.Destroy(_transition);
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator WaitForInput_KeepsTheScreenUntilContinue()
        {
            var screen = CreateScreen(waitForInput: true);
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);

            yield return LoadingScreen.Track(Stackr.Load(_set));
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsTrue(screen.IsVisible, "Loading is over, but nobody pressed a key.");
            Assert.IsTrue(screen.IsWaitingForInput);
            Assert.AreEqual(1f, screen.Progress, 0.001f);

            screen.Continue();
            Assert.IsFalse(screen.IsWaitingForInput);
            yield return new WaitForSecondsRealtime(0.4f);

            Assert.IsFalse(screen.IsVisible, "The screen fades out once continued.");
        }

        [UnityTest]
        public IEnumerator WaitForInput_IgnoresContinueWhileLoading()
        {
            var screen = CreateScreen(waitForInput: true);
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);

            var operation = LoadingScreen.Track(Stackr.Load(_set));
            screen.Continue();
            yield return operation;
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsTrue(screen.IsWaitingForInput, "A key pressed before the end of loading does not skip the wait.");
            screen.Continue();
        }

        [UnityTest]
        public IEnumerator WithoutWaitForInput_TheScreenHidesByItself()
        {
            var screen = CreateScreen(waitForInput: false);
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);

            yield return LoadingScreen.Track(Stackr.Load(_set));
            Assert.IsFalse(screen.IsWaitingForInput);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsFalse(screen.IsVisible);
        }

        [UnityTest]
        public IEnumerator Transition_WaitsForInputBeforeUncovering()
        {
            var screen = CreateScreen(waitForInput: true);
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);
            _transition = StackrTransition.Fade(fadeOut: 0.05f, fadeIn: 0.05f, showLoadingScreen: true);
            _transition.m_minimumDuration = 0f;

            var transition = Stackr.Transition(_transition, () => Stackr.Load(_set));
            yield return WaitUntil(() => transition.Request != null && transition.Request.IsDone, 10f);
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.IsFalse(transition.IsDone);
            Assert.AreEqual(TransitionOperation.Phase.Loading, transition.CurrentPhase, "The transition waits on the screen.");
            Assert.IsTrue(screen.IsWaitingForInput);

            screen.Continue();
            yield return WaitUntil(() => transition.IsDone, 5f);

            Assert.IsTrue(transition.IsDone);
            Assert.IsFalse(screen.IsVisible);
        }

        [UnityTest]
        public IEnumerator LongTransition_KeepsTheScreenUpUntilItCoversIt()
        {
            var screen = CreateScreen(waitForInput: false);
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);
            _transition = StackrTransition.Fade(fadeOut: 0.05f, fadeIn: 0.05f, showLoadingScreen: true);
            _transition.m_minimumDuration = 2f;

            var transition = Stackr.Transition(_transition, () => Stackr.Load(_set));
            yield return WaitUntil(() => transition.Request != null && transition.Request.IsDone, 10f);
            yield return new WaitForSecondsRealtime(0.3f);

            var frames = 0;
            while (transition.CurrentPhase == TransitionOperation.Phase.Loading)
            {
                Assert.AreEqual(1f, screen.Opacity, 0.001f, "The screen does not uncover the world while the transition still waits.");
                frames++;
                yield return null;
            }

            Assert.Greater(frames, 0);
            yield return WaitUntil(() => transition.IsDone, 5f);
            Assert.IsTrue(transition.IsDone);
            Assert.IsFalse(screen.IsVisible);
        }

        [UnityTest]
        public IEnumerator Tips_RotateEveryInterval()
        {
            var screen = CreateScreen(waitForInput: true);
            screen.m_tips = new[] { "First", "Second", "Third" };
            screen.m_tipInterval = 0.1f;
            _set = SceneSet.Create("Level", RealSceneSetup.Gameplay);

            yield return LoadingScreen.Track(Stackr.Load(_set));
            var first = screen.CurrentTip;
            var changed = false;
            var deadline = Time.realtimeSinceStartup + 1f;
            while (!changed && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                changed = screen.CurrentTip != first;
            }

            CollectionAssert.Contains(screen.m_tips, first);
            Assert.IsTrue(changed, "Another tip shows after the interval.");
            screen.Continue();
        }

        #endregion


        #region Tools and Utilities

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        private LoadingScreen CreateScreen(bool waitForInput)
        {
            _host = new GameObject("Loading Screen");
            _host.SetActive(false);
            var screen = _host.AddComponent<LoadingScreen>();
            screen.m_panelSettings = Panel();
            screen.m_minimumDuration = 0f;
            screen.m_fadeDuration = 0.1f;
            screen.m_dontDestroyOnLoad = false;
            screen.m_waitForInput = waitForInput;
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

        #endregion
    }
}
