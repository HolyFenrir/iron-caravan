using System;
using System.Collections;
using System.Reflection;
using IronCaravan.Runtime;
using IronCaravan.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace IronCaravan.Tests
{
    public sealed class WorldPlayTests
    {
        private GameDirector _director;

        [UnitySetUp]
        public IEnumerator LoadWorld()
        {
            yield return SceneManager.LoadSceneAsync("World", LoadSceneMode.Single);
            foreach (var root in SceneManager.GetSceneByName("World").GetRootGameObjects())
                if (root.TryGetComponent(out GameDirector d)) _director = d;
            float limit = Time.realtimeSinceStartup + 10f;
            while (_director.Station == null && Time.realtimeSinceStartup < limit) yield return null;
        }

        private IEnumerator Drive(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _director.Input.SetLever(1f);
                yield return null;
            }
        }

        /// <summary>Calls every per-frame method of ours again in a running journey: none may allocate.</summary>
        [UnityTest]
        public IEnumerator FrameLoopsAllocateNothing()
        {
            var game = _director.Game;
            game.PlanRoute(3);
            _director.Depart();
            yield return Drive(1.5f);
            game.Attack.Start(game.Content.Waves[1]);
            yield return Drive(1.5f);

            var parts = new MonoBehaviour[]
            {
                _director.Hud, _director.Train, _director.Bandits, _director.World, _director.Rig, _director.Telegraph,
                _director.Sound, _director.GetComponent<GunView>(), _director.Station, _director.Station.Crowd, _director.Input, _director,
            };
            string failed = "";
            foreach (var part in parts)
            foreach (string name in new[] { "Update", "LateUpdate", "FixedUpdate" })
            {
                var method = part.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (method == null) continue;
                var call = (Action)Delegate.CreateDelegate(typeof(Action), part, method);
                call(); call(); // warm up caches
                if (new AllocatingGCMemoryConstraint().ApplyTo((object)(TestDelegate)(() => call())).IsSuccess)
                    failed += part.GetType().Name + "." + name + " ";
            }
            Assert.That(failed, Is.Empty);
        }

        [UnityTest]
        public IEnumerator StationSceneIsLoadedNextToTheWorld()
        {
            Assert.That(_director.Station, Is.Not.Null);
            Assert.That(SceneManager.GetSceneByName("Station").isLoaded);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TrainLeavesAndTheLocomotiveFollowsThePath()
        {
            var game = _director.Game;
            Assert.That(game.PlanRoute(3));
            _director.Depart();
            float start = game.LocoDistance;
            yield return Drive(2f);
            Assert.That(game.LocoDistance, Is.GreaterThan(start + 3f));
            yield return new WaitForEndOfFrame();
            game.Path.Evaluate(game.LocoDistance, out float x, out float y, out _, out _);
            var loco = _director.Train.LocomotiveTransform.position;
            Assert.That(Vector2.Distance(new Vector2(loco.x, loco.z), new Vector2(x, y)), Is.LessThan(1.5f));
        }

        [UnityTest]
        public IEnumerator RewindIsConsistentWithTheRecording()
        {
            var game = _director.Game;
            game.PlanRoute(3);
            _director.Depart();
            yield return Drive(1f);
            _director.enabled = false; // the test ticks by hand from here
            var distances = new float[50];
            for (int i = 0; i < 50; i++)
            {
                game.FixedTick(0.02f, new JourneyInput { Throttle = 1f });
                distances[i] = game.LocoDistance;
            }
            for (int i = 49; i >= 0; i--)
            {
                game.FixedTick(0.02f, new JourneyInput { Rewind = true });
                Assert.That(game.LocoDistance, Is.EqualTo(distances[i]).Within(0.0001f));
            }
        }

        [UnityTest]
        public IEnumerator AimedShotFindsTheRiderUnderThePointer()
        {
            var game = _director.Game;
            game.PlanRoute(3);
            _director.Depart();
            yield return Drive(1.5f);
            game.Attack.Start(game.Content.Waves[0]);
            yield return Drive(2.5f);
            yield return new WaitForEndOfFrame();
            var cam = Camera.main;
            var riders = _director.Bandits.GetComponentsInChildren<SphereCollider>();
            Assert.That(riders.Length, Is.EqualTo(game.Attack.Remaining));
            int found = 0;
            foreach (var r in riders) if (_director.Bandits.SlotAt(cam, cam.WorldToScreenPoint(r.bounds.center)) >= 0) found++;
            Assert.That(found, Is.EqualTo(riders.Length));
            Assert.That(_director.Bandits.SlotAt(cam, new Vector2(-500f, -500f)), Is.EqualTo(-1));
        }
    }
}
