using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.PlayTests
{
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
            yield return Stackr.UnloadAll(includePersistent: true);
            StackrProjectSettings.SetInstance(null);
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

            yield return Stackr.Preload(level);
            Assert.AreEqual(SceneState.Ready, Stackr.GetState(RealSceneSetup.Gameplay));
            Assert.IsNull(GameObject.Find("Gameplay Root"), "A preloaded scene's objects do not exist yet.");

            var activation = Stackr.Activate(level);
            yield return activation;

            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Gameplay).isLoaded);
            Assert.IsNotNull(GameObject.Find("Gameplay Root"));
            Assert.Less(activation.Duration, 1f, "Activating a preloaded scene is quick.");
        }

        [UnityTest]
        public IEnumerator Preload_OfSeveralScenes_FinishesAndActivates()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Geometry, RealSceneSetup.Lighting, RealSceneSetup.Gameplay));

            var preload = Stackr.Preload(level);
            yield return WaitFor(() => preload.IsDone);
            var activation = Stackr.Activate(level);
            yield return WaitFor(() => activation.IsDone);

            Assert.IsTrue(Stackr.IsReady(level));
        }

        [UnityTest]
        public IEnumerator LoadedContent_IsFoundAndObjectsMoveIntoTheSet()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Gameplay));
            yield return Stackr.Load(level);

            var scenes = new System.Collections.Generic.List<Scene>();
            Stackr.GetScenes(level, scenes);
            Assert.AreEqual(1, scenes.Count);
            Assert.AreEqual("Gameplay Root", Stackr.FindInSet<Transform>(level).name);

            var spawned = new GameObject("Spawned");
            Assert.IsTrue(Stackr.MoveToSet(spawned, level));
            Assert.AreEqual(RealSceneSetup.Gameplay, spawned.scene.path);

            yield return Stackr.Unload(level);
            Assert.IsTrue(spawned == null, "It unloads with the set.");
        }

        [UnityTest]
        public IEnumerator CancelPreload_LeavesNothingLoaded()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Lighting));
            yield return Stackr.Preload(level);

            yield return Stackr.CancelPreload(level);
            yield return WaitFor(() => !Stackr.IsBusy);

            Assert.IsFalse(SceneManager.GetSceneByPath(RealSceneSetup.Lighting).isLoaded);
            Assert.AreEqual(SceneState.Unloaded, Stackr.GetState(RealSceneSetup.Lighting));
        }

        [UnityTest]
        public IEnumerator Transition_FadesSwitchesAndFadesBack()
        {
            var settings = Keep(ScriptableObject.CreateInstance<StackrProjectSettings>());
#if UNITY_EDITOR
            settings.m_panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Packages/com.nekuzaky.stackr/Runtime/UI/StackrPanelSettings.asset");
#endif
            StackrProjectSettings.SetInstance(settings);
            var first = Keep(SceneSet.Create("First", RealSceneSetup.Geometry));
            var second = Keep(SceneSet.Create("Second", RealSceneSetup.Lighting));
            yield return Stackr.Load(first);

            var fade = Keep(StackrTransition.Fade(fadeOut: 0.2f, fadeIn: 0.2f, showLoadingScreen: false));
            var transition = Stackr.SwitchTo(second, fade);
            yield return null;
            yield return null;
            Assert.IsTrue(Stackr.IsTransitioning);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Geometry).isLoaded, "The old set stays until the screen is covered.");

            yield return transition;

            Assert.IsFalse(SceneManager.GetSceneByPath(RealSceneSetup.Geometry).isLoaded);
            Assert.IsTrue(SceneManager.GetSceneByPath(RealSceneSetup.Lighting).isLoaded);
            Assert.AreEqual(0f, transition.Cover);
            Assert.IsFalse(Stackr.IsTransitioning);
        }

        [UnityTest]
        public IEnumerator CrossSceneReference_ResolvesWhenItsSceneLoads()
        {
            var reference = new CrossSceneReference<Transform>(RealSceneSetup.GeometryRootId, RealSceneSetup.Geometry);
            Transform resolved = null;
            reference.WhenAvailable(found => resolved = found);
            Assert.IsFalse(reference.IsAvailable);

            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Geometry));
            yield return Stackr.Load(level);

            Assert.IsNotNull(resolved);
            Assert.AreEqual("Geometry Root", resolved.name);
            Assert.AreSame(resolved, reference.Value);

            yield return Stackr.Unload(level);
            Assert.IsFalse(reference.IsAvailable);
        }

        [UnityTest]
        public IEnumerator AwaitingAnOperation_Works()
        {
            var level = Keep(SceneSet.Create("Level", RealSceneSetup.Gameplay));
            var finished = false;

            async void LoadAsync()
            {
                await Stackr.Load(level);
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
