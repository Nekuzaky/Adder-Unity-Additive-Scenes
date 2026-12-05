using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class PersistenceTests
    {
        #region Private and Protected

        private readonly List<GameObject> _created = new();

        [Serializable]
        private sealed class Quest
        {
            public int m_step;
            public string m_name;
        }

        #endregion


        #region Unity API

        [SetUp]
        public void ResetState() => WorldPersistence.Reset();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (var created in _created)
            {
                if (created != null) UnityEngine.Object.DestroyImmediate(created);
            }
            _created.Clear();
            WorldPersistence.Reset();
        }

        #endregion


        #region Main API

        [Test]
        public void Store_SetGetRemoveAndClear()
        {
            var state = Stackr.WorldState;
            state.Set("door", "open");
            state.Set("quest", new Quest { m_step = 3, m_name = "Bridge" });

            Assert.AreEqual("open", state.Get("door"));
            Assert.IsTrue(state.Has("door"));
            Assert.IsTrue(state.TryGet<Quest>("quest", out var quest));
            Assert.AreEqual(3, quest.m_step);
            Assert.AreEqual("Bridge", quest.m_name);
            Assert.AreEqual(2, state.Count);
            Assert.IsNull(state.Get("missing"));
            Assert.IsFalse(state.TryGet<Quest>("missing", out _));
            Assert.AreEqual(7, state.Get("missing", new Quest { m_step = 7 }).m_step);

            Assert.IsTrue(state.Remove("door"));
            Assert.IsFalse(state.Remove("door"));
            state.Set("quest", (string)null);
            Assert.AreEqual(0, state.Count);

            state.Set("a", "1");
            state.MarkDestroyed("enemy");
            state.Clear();
            Assert.AreEqual(0, state.Count);
            Assert.AreEqual(0, state.DestroyedCount);
        }

        [Test]
        public void Store_RaisesChanged()
        {
            var state = Stackr.WorldState;
            var changes = 0;
            state.Changed += () => changes++;

            state.Set("a", "1");
            state.MarkDestroyed("enemy");
            state.MarkDestroyed("enemy");
            state.Forget("enemy");
            state.Remove("missing");

            Assert.AreEqual(3, changes);
        }

        [Test]
        public void Store_RoundTripsThroughJson()
        {
            var state = Stackr.WorldState;
            state.Set("note", "with \"quotes\" and {braces}");
            state.SetObject("crate", "{\"m_hasActive\":true}");
            state.MarkDestroyed("enemy");

            var json = state.ToJson();
            var copy = new WorldState();
            copy.FromJson(json);

            Assert.AreEqual("with \"quotes\" and {braces}", copy.Get("note"));
            Assert.IsTrue(copy.HasObject("crate"));
            Assert.IsTrue(copy.IsDestroyed("enemy"));
            Assert.AreEqual(1, copy.Count);
            Assert.AreEqual(1, copy.ObjectCount);
            Assert.AreEqual(1, copy.DestroyedCount);

            copy.FromJson(null);
            Assert.AreEqual(0, copy.Count + copy.ObjectCount + copy.DestroyedCount);
        }

        [Test]
        public void Store_DestroyedWinsOverState()
        {
            var state = Stackr.WorldState;
            state.SetObject("enemy", "{}");
            state.MarkDestroyed("enemy");
            state.SetObject("enemy", "{}");

            Assert.IsFalse(state.HasObject("enemy"));
            Assert.IsTrue(state.IsDestroyed("enemy"));

            Assert.IsTrue(state.Forget("enemy"));
            Assert.IsFalse(state.IsDestroyed("enemy"));
        }

        [Test]
        public void Capture_ThenRestore_BringsBackActiveAndTransform()
        {
            var persistent = Create("Door");
            persistent.m_saveTransform = true;
            persistent.transform.localPosition = new Vector3(1f, 2f, 3f);
            persistent.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            persistent.gameObject.SetActive(false);

            WorldPersistence.Capture(persistent);
            persistent.transform.localPosition = Vector3.zero;
            persistent.transform.localRotation = Quaternion.identity;
            persistent.gameObject.SetActive(true);
            WorldPersistence.Restore(persistent);

            Assert.IsFalse(persistent.gameObject.activeSelf);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), persistent.transform.localPosition);
            Assert.That(Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f), persistent.transform.localRotation), Is.LessThan(0.01f));
            Assert.IsTrue(persistent.Restored);
        }

        [Test]
        public void Restore_KeepsWhatTheOptionsLeaveOut()
        {
            var persistent = Create("Crate");
            persistent.m_saveActive = false;
            persistent.transform.localPosition = new Vector3(5f, 0f, 0f);
            persistent.gameObject.SetActive(false);

            WorldPersistence.Capture(persistent);
            persistent.gameObject.SetActive(true);
            persistent.transform.localPosition = Vector3.zero;
            WorldPersistence.Restore(persistent);

            Assert.IsTrue(persistent.gameObject.activeSelf, "Active state is not saved.");
            Assert.AreEqual(Vector3.zero, persistent.transform.localPosition, "Transform is not saved by default.");
        }

        [Test]
        public void Restore_WithoutRecord_ChangesNothing()
        {
            var persistent = Create("Untouched");
            persistent.transform.localPosition = new Vector3(4f, 0f, 0f);

            WorldPersistence.Restore(persistent);

            Assert.IsTrue(persistent.gameObject.activeSelf);
            Assert.AreEqual(new Vector3(4f, 0f, 0f), persistent.transform.localPosition);
        }

        [Test]
        public void Destroyed_DuringPlay_IsDestroyedAgainOnRestore()
        {
            var persistent = Create("Enemy");
            var id = persistent.Id;

            WorldPersistence.HandleDestroyed(persistent, sceneClosing: false);
            Assert.IsTrue(Stackr.WorldState.IsDestroyed(id));

            var again = Create("Enemy (reloaded)");
            SetId(again, id);
            WorldPersistence.Restore(again);

            Assert.IsTrue(again == null, "The reloaded copy is destroyed before anything else runs.");
        }

        [Test]
        public void Destroyed_ByTheSceneUnloading_IsCapturedNotDestroyed()
        {
            var persistent = Create("Enemy");
            persistent.gameObject.SetActive(false);

            WorldPersistence.HandleDestroyed(persistent, sceneClosing: true);

            Assert.IsFalse(Stackr.WorldState.IsDestroyed(persistent.Id));
            Assert.IsTrue(Stackr.WorldState.HasObject(persistent.Id));
        }

        [Test]
        public void Destroyed_IsForgottenWhenTheOptionIsOff()
        {
            var persistent = Create("Barrel");
            persistent.m_rememberDestroyed = false;

            WorldPersistence.HandleDestroyed(persistent, sceneClosing: false);

            Assert.IsFalse(Stackr.WorldState.IsDestroyed(persistent.Id));
        }

        [Test]
        public void Components_CaptureAndRestoreTheirOwnState()
        {
            var persistent = Create("Chest");
            var first = persistent.gameObject.AddComponent<PersistenceTestCounter>();
            var second = persistent.gameObject.AddComponent<PersistenceTestCounter>();
            first.m_value = 4;
            second.m_value = 9;

            WorldPersistence.Capture(persistent);
            first.m_value = 0;
            second.m_value = 0;
            WorldPersistence.Restore(persistent);
            Assert.AreEqual(0, first.m_value, "Components restore at Start, not before.");

            WorldPersistence.RestoreComponents(persistent);
            Assert.AreEqual(4, first.m_value);
            Assert.AreEqual(9, second.m_value);
        }

        [Test]
        public void Components_NotRestoredYet_KeepTheirStateWhenCapturedAgain()
        {
            var persistent = Create("Chest");
            var counter = persistent.gameObject.AddComponent<PersistenceTestCounter>();
            counter.m_value = 6;
            persistent.gameObject.SetActive(false);
            WorldPersistence.Capture(persistent);

            counter.m_value = 0;
            WorldPersistence.Restore(persistent);
            WorldPersistence.Capture(persistent);
            persistent.PendingComponents = null;
            WorldPersistence.Restore(persistent);
            WorldPersistence.RestoreComponents(persistent);

            Assert.AreEqual(6, counter.m_value, "An object that never started does not overwrite the state it was waiting for.");
        }

        [Test]
        public void Components_ThatThrow_AreReportedAndSkipped()
        {
            var persistent = Create("Broken");
            persistent.gameObject.AddComponent<PersistenceTestThrower>();
            var counter = persistent.gameObject.AddComponent<PersistenceTestCounter>();
            counter.m_value = 2;

            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("capture"));
            WorldPersistence.Capture(persistent);
            counter.m_value = 0;
            WorldPersistence.Restore(persistent);
            WorldPersistence.RestoreComponents(persistent);

            Assert.AreEqual(2, counter.m_value);
        }

        [Test]
        public void RestoreWorldState_ReplacesTheStore()
        {
            Stackr.WorldState.Set("old", "1");
            var saved = new WorldState();
            saved.Set("new", "2");
            saved.MarkDestroyed("enemy");

            Stackr.RestoreWorldState(saved.ToJson());

            Assert.IsFalse(Stackr.WorldState.Has("old"));
            Assert.AreEqual("2", Stackr.WorldState.Get("new"));
            Assert.IsTrue(Stackr.WorldState.IsDestroyed("enemy"));
        }

        #endregion


        #region Tools and Utilities

        private PersistentObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            return gameObject.AddComponent<PersistentObject>();
        }

        private static void SetId(PersistentObject persistent, string id)
        {
            var serialized = new UnityEditor.SerializedObject(persistent.GetComponent<SceneObjectId>());
            serialized.FindProperty("_id").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
    }

    internal sealed class PersistenceTestCounter : MonoBehaviour, IPersistentState
    {
        #region Public

        public int m_value;

        #endregion


        #region Main API

        public string CaptureState() => m_value.ToString();

        public void RestoreState(string state) => m_value = int.Parse(state);

        #endregion
    }

    internal sealed class PersistenceTestThrower : MonoBehaviour, IPersistentState
    {
        #region Main API

        public string CaptureState() => throw new InvalidOperationException("capture failed");

        public void RestoreState(string state) => throw new InvalidOperationException("restore failed");

        #endregion
    }
}
