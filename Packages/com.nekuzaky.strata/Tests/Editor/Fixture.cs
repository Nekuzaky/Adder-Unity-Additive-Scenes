using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Strata.Tests
{
    /// <summary>A director on a <see cref="FakeBackend"/>, installed as Strata's, plus helpers.</summary>
    public abstract class Fixture
    {
        #region Private and Protected

        internal FakeBackend Backend { get; private set; }
        internal SceneDirector Director { get; private set; }

        private readonly List<Object> _created = new();

        #endregion


        #region Unity API

        [SetUp]
        public void CreateDirector()
        {
            Backend = new FakeBackend();
            Director = new SceneDirector(Backend);
            Strata.Override(Director);
        }

        [TearDown]
        public void DestroyCreated()
        {
            Strata.Override(null);
            StreamingSystem.Clear();
            foreach (var created in _created)
            {
                if (created != null) Object.DestroyImmediate(created);
            }
            _created.Clear();
        }

        #endregion


        #region Tools and Utilities

        protected SceneSet Set(string name, params string[] scenes)
        {
            var set = SceneSet.Create(name, scenes);
            _created.Add(set);
            return set;
        }

        protected GameObject Track(GameObject gameObject)
        {
            _created.Add(gameObject);
            return gameObject;
        }

        /// <summary>Ticks once without finishing anything.</summary>
        protected void Step() => Director.Tick();

        /// <summary>Ticks and finishes every load and unload until nothing moves any more.</summary>
        protected void Settle()
        {
            for (var i = 0; i < 100; i++)
            {
                Director.Tick();
                if (Backend.m_pending.Count == 0 && !Director.IsBusy) return;
                Backend.CompleteAll();
            }
            Assert.Fail("Strata did not settle in 100 frames.");
        }

        #endregion
    }
}
