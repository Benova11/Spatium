using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Bodies;
using Spatium.Services.Assets;
using Spatium.Services.Diagnostics;
using UnityEditor;
using UnityEngine;

namespace Spatium.Tests.EditMode.Gameplay.Session
{
    /// <summary>
    /// Terrain loading's failure policy (review finding 6): a missing or renamed height address no longer throws out of the start
    /// list — it is logged, its handle released, and the body keeps its analytic sphere; and a load cut short by the session's end
    /// releases its handle too (the release sits in a <c>finally</c>).
    /// </summary>
    public sealed class TerrainLoaderTests
    {
        static readonly BodyId Moon = new BodyId("moon");

        CelestialBodyAsset _moon;
        FakeAssets _assets;
        FakeRegistry _registry;
        FakeLog _log;
        TerrainLoader _loader;

        [SetUp]
        public void SetUp()
        {
            _moon = ScriptableObject.CreateInstance<CelestialBodyAsset>();
            var serialized = new SerializedObject(_moon);
            serialized.FindProperty("_displayName").stringValue = "Moon";
            serialized.FindProperty("_radius").doubleValue = 1_737_400.0;
            SerializedProperty addresses = serialized.FindProperty("_heightGridAddresses");
            addresses.arraySize = 2;
            addresses.GetArrayElementAtIndex(0).stringValue = "moon-global";
            addresses.GetArrayElementAtIndex(1).stringValue = "moon-renamed";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _assets = new FakeAssets();
            _registry = new FakeRegistry();
            _log = new FakeLog();
            _loader = new TerrainLoader(_assets, new OneBody(_moon), new NoDecoder(), _registry, new LandSeaMaskDecoder(), new LandSeaMaskRegistry(), _log);
        }

        [TearDown]
        public void TearDown()
        {
            _loader.Dispose();
            UnityEngine.Object.DestroyImmediate(_moon);
        }

        [Test]
        public void A_missing_height_address_is_logged_and_released_and_the_body_keeps_its_sphere()
        {
            _assets.Missing.Add("moon-global");

            UniTask load = _loader.LoadAsync(Moon, CancellationToken.None);

            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Succeeded), "the start list carries on: no throw");
            Assert.That(_registry.Registered, Is.Zero, "no field: contact and surface queries keep the sphere");
            Assert.That(_assets.Released, Is.EqualTo(new[] { "moon-global" }), "the failed load's handle is released");
            Assert.That(_log.Errors, Has.Count.EqualTo(1));
            Assert.That(_log.Errors[0], Does.Contain("Moon").And.Contain("analytic sphere"));
        }

        [Test]
        public void A_load_cut_short_by_the_session_end_releases_its_handle()
        {
            _assets.Hang = true;
            _loader.Request(Moon);
            Assert.That(_assets.Released, Is.Empty, "still loading");

            _loader.Dispose();

            Assert.That(_assets.Released, Is.EqualTo(new[] { "moon-global" }), "cancelled: released in the finally");
            Assert.That(_registry.Registered, Is.Zero);
            Assert.That(_log.Errors, Is.Empty, "the session ending is not a failure");
        }

        sealed class FakeAssets : IAssetService
        {
            public readonly HashSet<string> Missing = new HashSet<string>();
            public readonly List<string> Released = new List<string>();
            public bool Hang;

            public UniTask<T> LoadAsync<T>(string address, CancellationToken cancellationToken = default) where T : UnityEngine.Object
            {
                if (Hang)
                {
                    return UniTask.Never<T>(cancellationToken);
                }

                return Missing.Contains(address)
                    ? UniTask.FromException<T>(new InvalidOperationException($"No asset at '{address}'"))
                    : UniTask.FromResult<T>(null);
            }

            public void Release(string address) => Released.Add(address);

            public UniTask LoadSceneAsync(string address, CancellationToken cancellationToken = default) => UniTask.CompletedTask;
        }

        sealed class OneBody : IBodyPresentationCatalog
        {
            readonly CelestialBodyAsset _body;

            public OneBody(CelestialBodyAsset body) => _body = body;

            public CelestialBodyAsset Get(BodyId id) => _body;
        }

        sealed class NoDecoder : IHeightGridDecoder
        {
            public HeightGrid Decode(byte[] data, double referenceRadius) => throw new InvalidOperationException("not reached");
        }

        sealed class FakeRegistry : IHeightFieldRegistry
        {
            public int Registered { get; private set; }

            public void Register(BodyId body, BodyHeightField field) => Registered++;

            public int StagedCount => 0;

            public BodyId StagedBody(int index, out BodyHeightField field) => throw new InvalidOperationException("not reached");

            public void CommitStaged(BodyId body)
            {
            }
        }

        sealed class FakeLog : ILogService
        {
            public readonly List<string> Errors = new List<string>();

            public void Info(string source, string message)
            {
            }

            public void Warning(string source, string message)
            {
            }

            public void Error(string source, string message) => Errors.Add(message);

            public void Exception(string source, Exception exception) => Errors.Add(exception.Message);
        }
    }
}
