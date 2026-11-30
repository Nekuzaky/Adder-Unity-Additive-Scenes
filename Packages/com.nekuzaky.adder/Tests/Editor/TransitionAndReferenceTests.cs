using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Adder.Tests
{
    /// <summary>Transitions (driven by hand, without drawing), streaming prediction, and cross-scene references.</summary>
    public sealed class TransitionAndReferenceTests : Fixture
    {
        #region Main API

        [Test]
        public void Transition_StartsTheRequestOnlyOnceTheScreenIsCovered()
        {
            var transition = Keep(AdderTransition.Fade(fadeOut: 0.5f, fadeIn: 0.5f, showLoadingScreen: false));
            var started = false;
            var operation = TransitionPlayer.Play(transition, () =>
            {
                started = true;
                return Adder.Load(Set("Level", "A"));
            });

            Advance(0.3f);
            Assert.IsFalse(started, "Still fading out.");
            Assert.That(operation.Cover, Is.InRange(0.2f, 0.9f));

            Advance(0.3f);
            Assert.IsTrue(started);
            Assert.AreEqual(1f, operation.Cover);
            Assert.AreEqual(TransitionOperation.Phase.Loading, operation.CurrentPhase);

            Settle();
            Advance(0.3f);
            Advance(0.6f);

            Assert.IsTrue(operation.IsDone);
            Assert.AreEqual(0f, operation.Cover);
            CollectionAssert.Contains(Backend.m_loaded, "A");
        }

        [Test]
        public void Transition_StaysCoveredTheMinimumTime()
        {
            var transition = Keep(AdderTransition.Fade(fadeOut: 0f, fadeIn: 0f, showLoadingScreen: false));
            transition.m_minimumDuration = 1f;
            var operation = TransitionPlayer.Play(transition, () => Adder.Load(Set("Level", "A")));
            Advance(0.1f);
            Advance(0.1f);
            Settle();

            Advance(0.3f);
            Assert.IsFalse(operation.IsDone);

            Advance(0.8f);
            Advance(0.1f);
            Assert.IsTrue(operation.IsDone);
        }

        [Test]
        public void Transitions_PlayOneAfterTheOther()
        {
            var transition = Keep(AdderTransition.Fade(fadeOut: 0.1f, fadeIn: 0.1f, showLoadingScreen: false));
            var first = TransitionPlayer.Play(transition, () => Adder.Load(Set("First", "A")));
            var second = TransitionPlayer.Play(transition, () => Adder.Load(Set("Second", "B")));

            for (var i = 0; i < 20 && !first.IsDone; i++)
            {
                Advance(0.05f);
                Settle();
            }

            Assert.IsTrue(first.IsDone);
            Assert.AreEqual(TransitionOperation.Phase.Waiting, second.CurrentPhase);
            Assert.IsNull(second.Request, "The second transition waits for the first one.");
        }

        [Test]
        public void Lookahead_LoadsZonesAheadOfAFastSource()
        {
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.transform.position = new Vector3(100f, 0f, 0f);
            zone.m_sceneSet = Set("Ahead", "Ahead");
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = 5f;
            zone.m_unloadDistance = 10f;
            StreamingSystem.Register(zone);
            var car = Track(new GameObject("Car")).AddComponent<StreamingSource>();
            car.m_lookahead = 2f;
            StreamingSystem.Register(car);

            car.transform.position = Vector3.zero;
            StreamingSystem.Tick(budget: 8, deltaTime: 0.1f);
            for (var i = 1; i <= 10; i++)
            {
                car.transform.position = new Vector3(i * 4f, 0f, 0f); // 40 m/s.
                StreamingSystem.Tick(budget: 8, deltaTime: 0.1f);
            }

            Assert.IsTrue(zone.IsInRange, "At 40 m/s, 2 s ahead reaches the zone 55 m away.");
        }

        [Test]
        public void MinimumLoadedTime_KeepsAZoneThatWasJustLoaded()
        {
            var zone = Track(new GameObject("Zone")).AddComponent<StreamingZone>();
            zone.m_sceneSet = Set("Chunk", "Chunk");
            zone.m_size = Vector3.one * 10f;
            zone.m_loadDistance = 5f;
            zone.m_unloadDistance = 10f;
            zone.m_minimumLoadedTime = 60f;
            StreamingSystem.Register(zone);
            var player = Track(new GameObject("Player")).AddComponent<StreamingSource>();
            StreamingSystem.Register(player);
            StreamingSystem.Tick(budget: 8);
            Assert.IsTrue(zone.IsInRange);

            player.transform.position = new Vector3(500f, 0f, 0f);
            StreamingSystem.Tick(budget: 8);

            Assert.IsTrue(zone.IsInRange);
        }

        [Test]
        public void CrossSceneReference_ResolvesWhileTheTargetExists()
        {
            var target = Track(new GameObject("Door"));
            var id = target.AddComponent<SceneObjectId>();
            var light = target.AddComponent<Light>();
            id.SendMessage("OnEnable");
            var reference = new CrossSceneReference<Light>(id.Id, "Assets/Level.unity");

            Assert.IsTrue(reference.IsAvailable);
            Assert.AreSame(light, reference.Value);
            Assert.IsTrue(reference.TryGet<GameObject>(out var gameObject));
            Assert.AreSame(target, gameObject);

            id.SendMessage("OnDisable");
            Assert.IsFalse(reference.IsAvailable);
            Assert.IsNull(reference.Value);
        }

        [Test]
        public void WhenAvailable_WaitsForTheTarget()
        {
            var target = Track(new GameObject("Door"));
            var id = target.AddComponent<SceneObjectId>();
            id.SendMessage("OnDisable");
            var reference = new CrossSceneReference<Transform>(id.Id);
            Transform resolved = null;

            reference.WhenAvailable(found => resolved = found);
            Assert.IsNull(resolved);
            id.SendMessage("OnEnable");

            Assert.AreSame(target.transform, resolved);
        }

        [Test]
        public void DuplicatedIds_AreRegeneratedInTheEditor()
        {
            var original = Track(new GameObject("Original")).AddComponent<SceneObjectId>();
            original.SendMessage("OnEnable");
            var copy = Object.Instantiate(original.gameObject);
            Track(copy);
            var copyId = copy.GetComponent<SceneObjectId>();
            copyId.SendMessage("OnEnable");

            Assert.AreNotEqual(original.Id, copyId.Id);
            Assert.AreSame(original.gameObject, SceneObjects.Find(original.Id));
            Assert.AreSame(copy, SceneObjects.Find(copyId.Id));
        }

        #endregion


        #region Tools and Utilities

        private void Advance(float seconds)
        {
            TransitionPlayer.Tick(seconds, host: null);
            Director.Tick();
        }

        #endregion
    }
}
