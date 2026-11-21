using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Spatium.Gameplay.Vehicles;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The art import's mechanism step: reads a part sidecar's <c>mechanism</c> (Blender part frame: pivots, hinge axes,
    /// stowed and deployed angles, logical parents; <c>aim_and_telescope</c> braces with their targets) and adds a
    /// <see cref="PartMechanismView"/> holding every piece's local pose in both states, then poses the prefab stowed. The
    /// meshes arrive authored deployed and flat under their LOD roots, so each piece's stowed pose is the chain of its logical
    /// parents' hinge turns, applied to its deployed pose. Blender part space (x, y, z) is the prefab root's (x, z, y): a
    /// reflection, so a turn is mapped as M·T·M. A brace gets an aim joint at its pivot (+Z along the brace) that turns onto
    /// its stowed target and telescopes along +Z. Types without a stowed state (a fairing's jettison halves) are left alone.
    /// </summary>
    public static class PartMechanismImport
    {
        static readonly string[] StowableTypes = { "accordion_array", "two_axis_pointing", "landing_leg" };

        const string AimAndTelescope = "aim_and_telescope";

        /// <summary>Adds the mechanism view to <paramref name="root"/> (the prefab root, at the origin) when the sidecar has a stowable mechanism.</summary>
        public static void Apply(GameObject root, Transform model, string sidecarJson)
        {
            JObject sidecar = JObject.Parse(sidecarJson);
            if (!(sidecar["mechanism"] is JObject mechanism) || !(mechanism["objects"] is JObject pieces)
                || System.Array.IndexOf(StowableTypes, (string)mechanism["type"]) < 0)
            {
                return;
            }

            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                byName[t.name] = t;
            }

            Vector3 defaultAxis = Vector(mechanism["hinge_axis"], Vector3.forward);
            var turns = new Dictionary<string, Matrix4x4>();
            var joints = new List<Transform>();
            var stowedPositions = new List<Vector3>();
            var stowedRotations = new List<Quaternion>();
            var stowedScales = new List<Vector3>();
            var deployedPositions = new List<Vector3>();
            var deployedRotations = new List<Quaternion>();
            var deployedScales = new List<Vector3>();
            var pieceNames = new List<string>();
            var lodNames = new List<string>();

            foreach (KeyValuePair<string, JToken> piece in pieces)
            {
                var entry = (JObject)piece.Value;
                foreach (string lod in LodNames(sidecar, piece.Key))
                {
                    if (!byName.TryGetValue(lod, out Transform t))
                    {
                        Debug.LogWarning($"[PartMechanismImport] {sidecar["id"]}: no '{lod}' in the model; its mechanism piece is not posed.");
                        continue;
                    }

                    Transform joint;
                    Matrix4x4 stowedRoot;
                    if ((string)entry["type"] == AimAndTelescope)
                    {
                        joint = AimJoint(root.transform, t, entry, out stowedRoot);
                        if (joint == null)
                        {
                            Debug.LogWarning($"[PartMechanismImport] {sidecar["id"]}: '{lod}' has a degenerate brace (target at its pivot); not posed.");
                            continue;
                        }
                    }
                    else
                    {
                        joint = t;
                        Matrix4x4 turn = Mirror * Turn(pieces, piece.Key, defaultAxis, turns) * Mirror;
                        stowedRoot = turn * (root.transform.worldToLocalMatrix * t.localToWorldMatrix);
                    }

                    Matrix4x4 stowedLocal = joint.parent.worldToLocalMatrix * root.transform.localToWorldMatrix * stowedRoot;
                    joints.Add(joint);
                    pieceNames.Add(piece.Key);
                    lodNames.Add(lod);
                    deployedPositions.Add(joint.localPosition);
                    deployedRotations.Add(joint.localRotation);
                    deployedScales.Add(joint.localScale);
                    stowedPositions.Add(stowedLocal.GetPosition());
                    stowedRotations.Add(stowedLocal.rotation);
                    stowedScales.Add(stowedLocal.lossyScale);
                }
            }

            if (joints.Count == 0)
            {
                return;
            }

            var view = root.AddComponent<PartMechanismView>();
            view.EditorAuthor(joints.ToArray(), stowedPositions.ToArray(), stowedRotations.ToArray(), stowedScales.ToArray(),
                deployedPositions.ToArray(), deployedRotations.ToArray(), deployedScales.ToArray());
            AuthorStroke(view, sidecar, joints, pieceNames, lodNames, deployedPositions);
            view.SetDeployment(0f);
        }

        /// <summary>
        /// A leg's shock absorber (sidecar <c>shock_absorber</c>): each LOD's footpad slides toward its strut's hinge as the strut
        /// compresses — the line from the pad's pivot to the hinge (the pivot lies on the absorber's axis), in the pad's parent space.
        /// </summary>
        static void AuthorStroke(PartMechanismView view, JObject sidecar, List<Transform> joints, List<string> pieceNames, List<string> lodNames,
            List<Vector3> deployedPositions)
        {
            if (sidecar["mechanism"]?["shock_absorber"] == null)
            {
                return;
            }

            var pads = new List<int>();
            var directions = new List<Vector3>();
            for (int i = 0; i < joints.Count; i++)
            {
                if (pieceNames[i] != "footpad")
                {
                    continue;
                }

                string lod = lodNames[i].Substring("footpad".Length);
                for (int j = 0; j < joints.Count; j++)
                {
                    if (pieceNames[j] != "main_strut" || lodNames[j] != "main_strut" + lod)
                    {
                        continue;
                    }

                    Vector3 hinge = joints[i].parent == joints[j] ? Vector3.zero : deployedPositions[j];
                    pads.Add(i);
                    directions.Add((hinge - deployedPositions[i]).normalized);
                    break;
                }
            }

            view.EditorAuthorStroke(pads.ToArray(), directions.ToArray());
        }

        /// <summary>Blender part space ↔ prefab root space: (x, y, z) ↔ (x, z, y). Its own inverse.</summary>
        static readonly Matrix4x4 Mirror = new Matrix4x4(
            new Vector4(1, 0, 0, 0), new Vector4(0, 0, 1, 0), new Vector4(0, 1, 0, 0), new Vector4(0, 0, 0, 1));

        /// <summary>A piece's stowed turn relative to deployed, Blender part space: its logical parent's, then its own hinge turn about its pivot.</summary>
        static Matrix4x4 Turn(JObject pieces, string name, Vector3 defaultAxis, Dictionary<string, Matrix4x4> turns)
        {
            if (turns.TryGetValue(name, out Matrix4x4 known))
            {
                return known;
            }

            var entry = (JObject)pieces[name];
            string parent = (string)entry["parent"];
            Matrix4x4 parentTurn = parent != null && pieces[parent] != null ? Turn(pieces, parent, defaultAxis, turns) : Matrix4x4.identity;
            Vector3 pivot = Vector(entry["pivot"], Vector3.zero);
            Vector3 axis = Vector(entry["axis"], defaultAxis);
            float angle = Number(entry["stowed_angle_deg"]) - Number(entry["deployed_angle_deg"]);
            Matrix4x4 own = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.AngleAxis(angle, axis.normalized)) * Matrix4x4.Translate(-pivot);
            Matrix4x4 turn = parentTurn * own;
            turns[name] = turn;
            return turn;
        }

        /// <summary>
        /// Puts <paramref name="brace"/> under a new aim joint at its pivot, +Z along the deployed brace; the stowed pose (prefab
        /// root space) turns the joint onto the stowed target and stretches +Z by the length ratio.
        /// </summary>
        static Transform AimJoint(Transform root, Transform brace, JObject entry, out Matrix4x4 stowedRoot)
        {
            Vector3 pivot = Mirror.MultiplyPoint3x4(Vector(entry["pivot"], Vector3.zero));
            Vector3 deployed = Mirror.MultiplyVector(Vector(entry["target_deployed"], Vector3.zero)) - pivot;
            Vector3 stowed = Mirror.MultiplyVector(Vector(entry["target_stowed"], Vector3.zero)) - pivot;
            if (deployed.sqrMagnitude < 1e-8f || stowed.sqrMagnitude < 1e-8f)
            {
                stowedRoot = Matrix4x4.identity;
                return null;
            }

            Vector3 up = Mathf.Abs(Vector3.Dot(deployed.normalized, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            Quaternion deployedAim = Quaternion.LookRotation(deployed.normalized, up);

            // The aim joint re-parents a piece of the imported model: the model instance is unpacked (its meshes stay the FBX's).
            GameObject instance = UnityEditor.PrefabUtility.GetOutermostPrefabInstanceRoot(brace.gameObject);
            if (instance != null)
            {
                UnityEditor.PrefabUtility.UnpackPrefabInstance(instance, UnityEditor.PrefabUnpackMode.OutermostRoot, UnityEditor.InteractionMode.AutomatedAction);
            }

            var aim = new GameObject(brace.name + "_aim").transform;
            aim.SetParent(brace.parent, false);
            aim.position = root.TransformPoint(pivot);
            aim.rotation = root.rotation * deployedAim;
            brace.SetParent(aim, true);

            Quaternion stowedAim = Quaternion.FromToRotation(deployed, stowed) * deployedAim;
            stowedRoot = Matrix4x4.TRS(pivot, stowedAim, new Vector3(1f, 1f, stowed.magnitude / deployed.magnitude));
            return aim;
        }

        /// <summary>The LOD copies of a mechanism piece (the sidecar's <c>objects[].lod_names</c>), else the piece's own name.</summary>
        static IEnumerable<string> LodNames(JObject sidecar, string piece)
        {
            if (sidecar["objects"] is JArray objects)
            {
                foreach (JToken o in objects)
                {
                    if ((string)o["name"] == piece && o["lod_names"] is JArray lods && lods.Count > 0)
                    {
                        foreach (JToken lod in lods)
                        {
                            yield return (string)lod;
                        }

                        yield break;
                    }
                }
            }

            yield return piece;
        }

        static Vector3 Vector(JToken token, Vector3 fallback) =>
            token is JArray a && a.Count == 3 ? new Vector3((float)a[0], (float)a[1], (float)a[2]) : fallback;

        static float Number(JToken token) => token == null || token.Type == JTokenType.Null ? 0f : (float)token;
    }
}
