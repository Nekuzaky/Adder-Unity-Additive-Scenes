using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.PlayTests
{
    /// <summary>Preloading, transitions and cross-scene references with real scenes and SceneManager.</summary>
    [PrebuildSetup(typeof(RealSceneSetup))]
    [PostBuildCleanup(typeof(RealSceneSetup))]
    public sealed class AdvancedRealSceneTests
    {
        #region Private and Protected

        private readonly System.Collections.Generic.List<Object> _created = new();

        #endregion


        #region Unity API

        [UnityTearDown]
        public IEnumerator Clean()
        {
            yield return Adder.UnloadAll(includePersistent: true);
            AdderProjectSettings.SetInstance(null);
            foreach (var created in _created)
            {
                if (created != null) Object.Destroy(created);
            }
            _created.Clear();
        }

        #endregion


        #region Main API

        [UnityTest]
        public IEnumerator Preload_KeepsTheSceneInactiveUntilActivated()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Gameplay));

            yield return Adder.Preload(level);
            Assert.AreEqual(SceneState.Ready, Adder.GetState(RealSceneSetup.Gameplay));
            Assert.IsNull(GameObject.Find("Gameplay Root"), "A preloaded scene's objects do not exist yet.");

            var activation = Adder.Activate(level);
            yield return activation;

            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
            Assert.IsNotNull(GameObject.Find("Gameplay Root"));
            Assert.Less(activation.Duration, 1f, "Activating a preloaded scene is quick.");
        }

        [UnityTest]
        public IEnumerator CancelPreload_LeavesNothingLoaded()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Lighting));
            yield return Adder.Preload(level);

            yield return Adder.CancelPreload(level);
            yield return WaitFor(() => !Adder.IsBusy);

            Assert.IsFalse(SceneManager.GetSceneByPath(RealSceneSetup.Lighting).isLoaded);
            Assert.AreEqual(SceneState.Unloaded, Adder.GetState(RealSceneSetup.Lighting));
        }

        [UnityTest]
        public IEnumerator Transition_FadesSwitchesAndFadesBack()
        {
            var settings = Keep(ScriptableObject.CreateInstance<AdderProjectSettings>());
#if UNITY_EDITOR
            settings.m_panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Packages/com.nekuzaky.adder/Runtime/UI/AdderPanelSettings.asset");
#endif
            AdderProjectSettings.SetInstance(settings);
            var first = Keep(SceneSet.Create("First", RealSceneSetup.Geometry));
            var second = Keep(SceneSet.Create("Second", RealSceneSetup.Lighting));
            yield return Adder.Load(first);

            var fade = Keep(AdderTransition.Fade(fadeOut: 0.2f, fadeIn: 0.2f, showLoadingScreen: false));
            var transition = Adder.SwitchTo(second, fade);
            yield return null;
            yield return null;
            Assert.IsTrue(Adder.IsTransitioning);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Geometry).isLoaded, "The old set stays until the screen is covered.");

            yield return transition;

            Assert.IsFalse(SceneManager.GetSceneByPath(RealSceneSetup.Geometry).isLoaded);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Lighting).isLoaded);
            Assert.AreEqual(0f, transition.Cover);
            Assert.IsFalse(Adder.IsTransitioning);
        }

        [UnityTest]
        public IEnumerator CrossSceneReference_ResolvesWhenItsSceneLoads()
        {
            var reference = new CrossSceneReference<Transform>(RealSceneSetup.GeometryRootId, RealSceneSetup.Geometry);
            Transform resolved = null;
            reference.WhenAvailable(found => resolved = found);
            Assert.IsFalse(reference.IsAvailable);

            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Geometry));
            yield return Adder.Load(level);

            Assert.IsNotNull(resolved);
            Assert.AreEqual("Geometry Root", resolved.name);
            Assert.AreSame(resolved, reference.Value);

            yield return Adder.Unload(level);
            Assert.IsFalse(reference.IsAvailable);
        }

        [UnityTest]
        public IEnumerator AwaitingAnOperation_Works()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Gameplay));
            var finished = false;

            async void LoadAsync()
            {
                await Adder.Load(level);
                finished = true;
            }

            LoadAsync();
            yield return WaitFor(() => finished);

            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
        }

        #endregion


        #region Tools and Utilities

        private T Keep<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private static IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (var frame = 0; frame < 600 && !condition(); frame++) yield return null;
            Assert.IsTrue(condition(), "Timed out after 600 frames.");
        }

        #endregion
    }
}
