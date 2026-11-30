using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Spatium.App;
using Spatium.Core.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Diagnostics;

namespace Spatium.Tests.EditMode.Guards
{
    /// <summary>
    /// The guard against DI mistakes (S5 T8, review E8): the root scope (from its prefab) and the sandbox and entry scopes (from their scenes, as
    /// the setup wrote them) are configured into containers exactly as at run time — with their build callbacks held back, so no entry point
    /// starts — and every type either scope registers is resolved. A missing registration, a constructor asking for something nobody
    /// provides, or a collection nobody fills (the checkpoints' <c>IReadOnlyList&lt;ICheckpointRestoreListener&gt;</c>) fails here, not
    /// at the first frame of a session.
    /// </summary>
    public sealed class SandboxScopeResolveTests
    {
        const string SandboxScene = "Assets/_Project/Scenes/Sandbox.unity";
        const string EntryScene = "Assets/_Project/Scenes/Entry.unity";
        const string RootPrefab = "Assets/_Project/Prefabs/RootLifetimeScope.prefab";

        /// <summary>A builder that passes every registration through and holds back the build callbacks (entry points, auto-injection).</summary>
        sealed class WithoutCallbacks : IContainerBuilder
        {
            readonly IContainerBuilder _inner;

            public WithoutCallbacks(IContainerBuilder inner) => _inner = inner;

            public object ApplicationOrigin { get => _inner.ApplicationOrigin; set => _inner.ApplicationOrigin = value; }
            public DiagnosticsCollector Diagnostics { get => _inner.Diagnostics; set => _inner.Diagnostics = value; }
            public int Count => _inner.Count;
            public RegistrationBuilder this[int index] { get => _inner[index]; set => _inner[index] = value; }
            public T Register<T>(T registrationBuilder) where T : RegistrationBuilder => _inner.Register(registrationBuilder);
            public void RegisterBuildCallback(Action<IObjectResolver> container) { }
            public bool Exists(Type type, bool includeInterfaceTypes = false, bool findParentScopes = false) => _inner.Exists(type, includeInterfaceTypes, findParentScopes);
        }

        [Test]
        public void Every_type_the_sandbox_scope_registers_resolves() => ResolveAll<SandboxLifetimeScope>(SandboxScene, scope =>
        {
            IReadOnlyList<ICheckpointRestoreListener> listeners = scope.Resolve<IReadOnlyList<ICheckpointRestoreListener>>();
            Assert.That(listeners.Count, Is.GreaterThanOrEqualTo(2), "the checkpoints reach every restore listener (the burn recorder and the engage timing)");
            // S7 T1: the headless world (tests, proofs) runs the scope's step, phase for phase, in its order.
            var resolved = new List<string>();
            foreach (ISimulationPhase phase in scope.Resolve<Spatium.Gameplay.Session.SimulationPhaseOrder>().Phases)
            {
                resolved.Add(phase.GetType().Name);
            }

            Assert.That(Spatium.Tests.EditMode.Core.Headless.HeadlessPhaseOrderGuardTests.HeadlessPhaseOrder(), Is.EqualTo(resolved),
                "HeadlessWorld's phases against the sandbox scope's resolved SimulationPhaseOrder");
        });

        /// <summary>The entry screen's scope (S6 T6b: its saves, CONTINUE and the pages) resolves the same way.</summary>
        [Test]
        public void Every_type_the_entry_scope_registers_resolves() => ResolveAll<EntryLifetimeScope>(EntryScene, _ => { });

        /// <summary>The company scene's scope (S8 T3: the company game, the real flight side behind it, saves, screens and the Board) resolves the same way.</summary>
        [Test]
        public void Every_type_the_company_scope_registers_resolves() => ResolveAll<CompanyLifetimeScope>(CompanyScene, scope =>
        {
            // The real adapter stands behind the company's flight contract (no stand-in), on the real-numbers year.
            Assert.That(scope.Resolve<Spatium.Company.Flight.IFlightEstimator>().ModelId, Does.StartWith("sim:"));
            Assert.That(scope.Resolve<Spatium.Company.Flight.IFlightResolver>(), Is.InstanceOf<Spatium.Company.Flight.ProvenFlightResolver>());
            Assert.That(scope.Resolve<Spatium.Company.Definitions.ScenarioDefinition>().Id, Is.EqualTo("year-one-real"));
            Assert.That(scope.Resolve<IReadOnlyList<Spatium.Gameplay.Company.Flow.ICompanyFlowState>>().Count, Is.EqualTo(5), "Board, Jobs, Design, Watch, Record");
            Assert.That(scope.Resolve<Spatium.Services.Storage.IFlightSaveSections>().All[0].Key, Is.EqualTo(Spatium.Gameplay.Company.Session.CompanySaveSection.SectionKey),
                "the company is the first section restored");
        });

        public const string CompanyScene = "Assets/_Project/Scenes/Company.unity";

        static void ResolveAll<TScope>(string scenePath, Action<IObjectResolver> more) where TScope : VContainer.Unity.LifetimeScope
        {
            using (var harness = new ScopeHarness<TScope>(scenePath))
            {
                var failures = new List<string>();
                foreach (Type type in harness.Types)
                {
                    try
                    {
                        harness.Scope.Resolve(type);
                    }
                    catch (Exception exception)
                    {
                        failures.Add($"{type.Name}: {exception.GetBaseException().Message}");
                    }
                }

                Assert.That(failures, Is.Empty, $"{failures.Count} of {harness.Types.Count} registrations do not resolve:\n" + string.Join("\n", failures));
                more(harness.Scope);
            }
        }

        /// <summary>
        /// A scene's scope configured into a container exactly as at run time — the root from its prefab, the scene's scope as its child —
        /// with the build callbacks held back, so no entry point starts. Disposing closes the scene and the containers.
        /// </summary>
        public sealed class ScopeHarness<TScope> : IDisposable where TScope : VContainer.Unity.LifetimeScope
        {
            readonly Scene _scene;
            readonly HashSet<GameObject> _before;
            readonly IObjectResolver _root;

            public ScopeHarness(string scenePath)
            {
                _scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                _before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
                TScope sceneScope = Find<TScope>(_scene);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(RootPrefab).GetComponent<RootLifetimeScope>();
                Assert.That(sceneScope, Is.Not.Null, "the scene holds its lifetime scope");
                Assert.That(root, Is.Not.Null, "the root scope prefab");

                var rootBuilder = new ContainerBuilder();
                Configure(root, new WithoutCallbacks(rootBuilder));
                _root = rootBuilder.Build();
                var types = new List<Type>();
                Scope = _root.CreateScope(builder =>
                {
                    var held = new WithoutCallbacks(builder);
                    Configure(sceneScope, held);
                    for (int i = 0; i < held.Count; i++)
                    {
                        types.Add(Registered(held[i]));
                    }
                });
                Types = types;
            }

            public IScopedObjectResolver Scope { get; }

            /// <summary>The type each registration of the scene's scope answers to.</summary>
            public IReadOnlyList<Type> Types { get; }

            public void Dispose()
            {
                Scope.Dispose();
                _root.Dispose();
                foreach (GameObject made in SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (!_before.Contains(made))
                    {
                        UnityEngine.Object.DestroyImmediate(made);
                    }
                }

                EditorSceneManager.CloseScene(_scene, true);
            }
        }

        static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                var found = go.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>Runs a scope's own <c>Configure</c> (protected: the composition root is the code under test).</summary>
        static void Configure(VContainer.Unity.LifetimeScope scope, IContainerBuilder builder) =>
            scope.GetType().GetMethod("Configure", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(scope, new object[] { builder });

        /// <summary>The type a registration answers to: its first interface, else its implementation.</summary>
        static Type Registered(RegistrationBuilder registration)
        {
            const BindingFlags Field = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var interfaces = (List<Type>)typeof(RegistrationBuilder).GetField("InterfaceTypes", Field)!.GetValue(registration);
            var implementation = (Type)typeof(RegistrationBuilder).GetField("ImplementationType", Field)!.GetValue(registration);
            return interfaces != null && interfaces.Count > 0 ? interfaces[0] : implementation;
        }
    }
}
