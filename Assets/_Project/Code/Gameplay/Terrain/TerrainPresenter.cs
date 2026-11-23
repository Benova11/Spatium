using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Gameplay.Bodies;
using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// Draws the ground of the origin's body from terrain patches while <see cref="ITerrainActivation"/> says so (ADR-0021's
    /// local terrain): each frame it takes the patches the builders finished (a bounded number, uploaded into pooled views),
    /// asks the quadtree what to draw from the camera's place, starts the builds it asks for, and poses the drawn patches
    /// through the floating origin — patch centres are body-fixed doubles, rotated with the body and offset from the origin in
    /// double before they are narrowed. Runs after the camera (it reads this frame's camera position).
    /// </summary>
    public sealed class TerrainPresenter : IFramePresenter, ITerrainPatchCache, IDisposable
    {
        sealed class Entry
        {
            public TerrainPatchView View;
            public Vector3d Centre;
            public double Extent;
            public double MinHeight;
            public double MaxHeight;
            public int LastDrawn;
            public int LastWanted;
            public double LastWantedAt;
            public bool Visible;
            public Vector3d Sun;
        }

        readonly IFloatingOrigin _origin;
        readonly ICameraPose _camera;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly IEphemeris _ephemeris;
        readonly ITerrainActivation _activation;
        readonly ITerrainPatchSelection _selection;
        readonly ITerrainBuildQueue _builds;
        readonly ITerrainPatchViews _views;

        readonly Dictionary<TerrainPatchKey, Entry> _built = new Dictionary<TerrainPatchKey, Entry>();
        readonly HashSet<TerrainPatchKey> _building = new HashSet<TerrainPatchKey>();
        readonly HashSet<TerrainPatchKey> _failed = new HashSet<TerrainPatchKey>();
        // Builds in flight that replace a drawn patch's mesh for a turned Sun (a subset of _building; leaves it wherever _building does).
        readonly HashSet<TerrainPatchKey> _rebuilds = new HashSet<TerrainPatchKey>();
        readonly Stack<Entry> _spareEntries = new Stack<Entry>();
        readonly List<TerrainPatchKey> _draw = new List<TerrainPatchKey>();
        readonly List<TerrainPatchKey> _request = new List<TerrainPatchKey>();
        readonly List<TerrainPatchKey> _evict = new List<TerrainPatchKey>();
        readonly TerrainSettings _settings;
        readonly ITerrainRelief _relief;
        readonly Spatium.Services.Rendering.IShadowRangeReader _shadows;
        readonly ITerrainReliefMaps _reliefMaps;
        readonly Spatium.Services.Diagnostics.ILogService _log;
        BodyId _body;
        int _frame;
        double _clock;

        public TerrainPresenter(IFloatingOrigin origin, ICameraPose camera, ISolarSystem solarSystem, ITerrainActivation activation,
            ITerrainPatchSelection selection, ITerrainBuildQueue builds, TerrainContext context)
        {
            _origin = origin;
            _camera = camera;
            _frames = solarSystem.Frames;
            _bodies = solarSystem.Bodies;
            _ephemeris = solarSystem.Ephemeris;
            _activation = activation;
            _selection = selection;
            _builds = builds;
            _views = context.Views;
            _settings = context.Settings;
            _relief = context.Relief;
            _shadows = context.Shadows;
            _reliefMaps = context.ReliefMaps;
            _log = context.Log;
        }

        /// <summary>Asked by the selection while it walks: a built patch it asks about is wanted this frame (kept from eviction).</summary>
        public bool IsBuilt(TerrainPatchKey key)
        {
            if (!_built.TryGetValue(key, out Entry entry))
            {
                return false;
            }

            entry.LastWanted = _frame;
            entry.LastWantedAt = _clock;
            return true;
        }

        public bool TryGetHeights(TerrainPatchKey key, out double lowest, out double highest)
        {
            if (_built.TryGetValue(key, out Entry entry))
            {
                // Asked about while the walk passes through it (its children drawn): an ancestor in use, kept from eviction.
                entry.LastWanted = _frame;
                entry.LastWantedAt = _clock;
                lowest = entry.MinHeight;
                highest = entry.MaxHeight;
                return true;
            }

            lowest = highest = 0;
            return false;
        }

        /// <summary>How many patches are drawn this frame (diagnostics).</summary>
        public int DrawnCount => _draw.Count;

        /// <summary>The patches drawn this frame (diagnostics; read by the dev tools).</summary>
        public IReadOnlyList<TerrainPatchKey> Drawn => _draw;

        /// <summary>Patches built and kept, being built, and asked for this frame (diagnostics).</summary>
        public int BuiltCount => _built.Count;

        /// <inheritdoc cref="BuiltCount"/>
        public int BuildingCount => _building.Count;

        /// <inheritdoc cref="BuiltCount"/>
        public int RequestedCount => _request.Count;

        public void Present(float frameSeconds)
        {
            _frame++;
            _clock += frameSeconds;
            BodyId body = _origin.Body;
            double radius = _bodies.Get(body).Radius;
            if (body != _body)
            {
                ReleaseAll();
                _failed.Clear();
                _body = body;
            }

            if (!_activation.IsActive(body, _origin.Position.Magnitude - radius, out BodyHeightField field))
            {
                HideAll();
                DropFinished(body);
                return;
            }

            TakeFinished(body);

            QuaternionD inertialFromBody = _frames.BodyFixedToInertial(body, _origin.Time);
            Vector3d cameraInertial = _origin.Position + SceneSpace.ToCore(_camera.Position);
            Vector3d cameraBody = inertialFromBody.Inverse.Rotate(cameraInertial);
            Vector3d forwardBody = inertialFromBody.Inverse.Rotate(SceneSpace.ToCore(_camera.Forward));
            Vector3d sunBody = body == _bodies.Root
                ? Vector3d.Zero
                : inertialFromBody.Inverse.Rotate(_ephemeris.StateRelativeTo(_bodies.Root, body, _origin.Time).Position).Normalized;
            _reliefMaps.TryGet(field, out TerrainReliefMap reliefMap);
            _selection.Select(new TerrainView(cameraBody, forwardBody, radius, _relief.LowestGround(body), field, reliefMap), this, _draw, _request);

            for (int i = 0; i < _request.Count; i++)
            {
                TerrainPatchKey key = _request[i];
                if (_building.Contains(key) || _failed.Contains(key))
                {
                    continue;
                }

                if (!_builds.TryStart(body, key, field, radius, sunBody))
                {
                    break;
                }

                _building.Add(key);
            }

            RebuildStaleHorizons(body, field, radius, sunBody);

            Quaternion sceneRotation = SceneSpace.ToScene(inertialFromBody);
            // Near-field ground casts into the Sun's shadow map (the vehicle on it, its shadow); beyond, the ground shades
            // itself from its baked horizon — a shadow map hundreds of kilometres across would only blot it.
            double castRange = System.Math.Min(_shadows.ShadowRange, _settings.ShadowCasterRange);
            // From higher above the ground than that, no patch is near: kilometre-wide patches would otherwise pass the test by their
            // extent and band the ground in coarse cascades at a low Sun (T10); the baked horizon shades it.
            bool nearGround = cameraBody.Magnitude - radius < castRange;
            for (int i = 0; i < _draw.Count; i++)
            {
                Entry entry = _built[_draw[i]];
                entry.View.SetPose(_origin.ToScene(body, inertialFromBody.Rotate(entry.Centre)), sceneRotation);
                // Only patches within the shadow range cast (their near side, the patch's half-diagonal ≈ its bounds' extent).
                entry.View.SetCastsShadows(nearGround && (cameraBody - entry.Centre).Magnitude - entry.Extent < castRange);
                entry.LastDrawn = _frame;
                if (!entry.Visible)
                {
                    entry.View.SetVisible(true);
                    entry.Visible = true;
                }
            }

            HideUndrawnAndEvict();
        }

        /// <summary>The scope is ending: the view pool destroys the views and meshes; this only forgets them.</summary>
        public void Dispose()
        {
            _built.Clear();
            _building.Clear();
            _rebuilds.Clear();
        }

        void TakeFinished(BodyId body)
        {
            for (int n = 0; n < _settings.MaxUploadsPerFrame && _builds.TryTakeFinished(out TerrainPatchData patch); n++)
            {
                _building.Remove(patch.Key);
                _rebuilds.Remove(patch.Key);
                if (patch.Failed && _failed.Add(patch.Key))
                {
                    _log.Error(nameof(TerrainPresenter), $"Terrain patch {patch.Key} of {patch.Body} could not be built ({patch.Error}); it is left out.");
                }

                if (!patch.Failed && patch.Body == body && _built.TryGetValue(patch.Key, out Entry stale))
                {
                    // A rebuild for a turned Sun: the new mesh takes the old one's place.
                    TerrainPatchView old = stale.View;
                    stale.View = _views.Acquire(body, patch);
                    stale.Sun = patch.SunDirection;
                    stale.Visible = false;
                    old.SetVisible(false);
                    _views.Release(old);
                }
                else if (!patch.Failed && patch.Body == body)
                {
                    Entry entry = _spareEntries.Count > 0 ? _spareEntries.Pop() : new Entry();
                    entry.View = _views.Acquire(body, patch);
                    entry.Centre = patch.Centre;
                    entry.Extent = 0.5 * (patch.BoundsMax - patch.BoundsMin).magnitude;
                    entry.MinHeight = patch.MinHeight;
                    entry.MaxHeight = patch.MaxHeight;
                    entry.LastDrawn = _frame;
                    entry.LastWanted = _frame;
                    entry.LastWantedAt = _clock;
                    entry.Visible = false;
                    entry.Sun = patch.SunDirection;
                    _built.Add(patch.Key, entry);
                }

                _builds.Recycle(patch);
            }
        }

        /// <summary>
        /// Drawn patches whose horizon was baked for a Sun that has since turned more than the refresh angle are built again, as
        /// far as the queue has room after the new patches (the old mesh stays drawn until the new one replaces it).
        /// </summary>
        void RebuildStaleHorizons(BodyId body, BodyHeightField field, double radius, Vector3d sunBody)
        {
            if (sunBody.SqrMagnitude < 0.5)
            {
                return;
            }

            // Rebuilds take at most half the queue, so new patches (the camera moving) always find room.
            double refresh = System.Math.Cos(_settings.HorizonRefreshDegrees * MathD.DegreesToRadians);
            int room = _settings.MaxBuildsInFlight / 2 - _rebuilds.Count;
            for (int i = 0; i < _draw.Count && room > 0; i++)
            {
                TerrainPatchKey key = _draw[i];
                Entry entry = _built[key];
                // A patch whose build failed is not retried every frame (it stays as it was baked).
                if (Vector3d.Dot(entry.Sun, sunBody) >= refresh || _building.Contains(key) || _failed.Contains(key))
                {
                    continue;
                }

                if (!_builds.TryStart(body, key, field, radius, sunBody))
                {
                    return;
                }

                _building.Add(key);
                _rebuilds.Add(key);
                room--;
            }
        }

        /// <summary>While the patches do not draw the body, finished builds are dropped (the body may come back into range later).</summary>
        void DropFinished(BodyId body)
        {
            while (_builds.TryTakeFinished(out TerrainPatchData patch))
            {
                _building.Remove(patch.Key);
                _rebuilds.Remove(patch.Key);
                _builds.Recycle(patch);
            }
        }

        void HideUndrawnAndEvict()
        {
            _evict.Clear();
            int spare = _built.Count - _settings.CacheCapacity;
            foreach (KeyValuePair<TerrainPatchKey, Entry> pair in _built)
            {
                Entry entry = pair.Value;
                if (entry.LastDrawn == _frame)
                {
                    continue;
                }

                if (entry.Visible)
                {
                    entry.View.SetVisible(false);
                    entry.Visible = false;
                }

                // Over capacity: release patches neither drawn nor asked about for a second (children still waiting for a
                // sibling are asked about every frame, so they stay).
                if (spare > 0 && _clock - entry.LastWantedAt > _settings.EvictionAge)
                {
                    _evict.Add(pair.Key);
                    spare--;
                }
            }

            for (int i = 0; i < _evict.Count; i++)
            {
                Release(_evict[i]);
            }
        }

        void HideAll()
        {
            foreach (KeyValuePair<TerrainPatchKey, Entry> pair in _built)
            {
                if (pair.Value.Visible)
                {
                    pair.Value.View.SetVisible(false);
                    pair.Value.Visible = false;
                }
            }
        }

        void ReleaseAll()
        {
            // Builds still in flight finish into an empty cache (taken as new patches or dropped): none of them is a rebuild any more.
            _rebuilds.Clear();
            _evict.Clear();
            foreach (KeyValuePair<TerrainPatchKey, Entry> pair in _built)
            {
                _evict.Add(pair.Key);
            }

            for (int i = 0; i < _evict.Count; i++)
            {
                Release(_evict[i]);
            }
        }

        void Release(TerrainPatchKey key)
        {
            Entry entry = _built[key];
            // A patch that failed only as a rebuild may be asked for again once it is gone (a fresh build, not a gap for the session).
            _failed.Remove(key);
            _views.Release(entry.View);
            entry.View = null;
            _built.Remove(key);
            _spareEntries.Push(entry);
        }
    }
}
