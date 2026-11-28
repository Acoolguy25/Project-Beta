using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Universes.UniverseData.classic_horror.Editor {
    /// <summary>
    /// The set pieces of the minigames: the starter cord on the pack boat's own outboard and the chains and padlocks on the
    /// bell. The pack has no starter cord, chain or padlock prefab, so they are modelled here from lathed and swept meshes
    /// (saved as mesh assets) and lit like everything else; nothing is a Unity primitive and nothing glows.
    /// </summary>
    public static partial class CH_Authoring {
        static readonly Color EngineMetal = new(0.13f, 0.14f, 0.15f), CordGrip = new(0.85f, 0.5f, 0.12f), EngineRubber = new(0.04f, 0.04f, 0.045f);
        static readonly Color ChainIron = new(0.17f, 0.17f, 0.18f), LockBrass = new(0.62f, 0.45f, 0.18f);

        /// <summary>The pack boat's motor, in the hull mesh's own space (metres; measured from its vertices: the tank is about x -0.76 to 0.51, y to 2.48, z -0.72 to -0.17), and the starter cord's sizes.</summary>
        static class Outboard {
            public static readonly Vector3 StarterAt = new(0.52f, 2.12f, -0.45f);
            public const float CordLength = 0.3f, CordRadius = 0.01f, GripLength = 0.1f, GripRadius = 0.022f;
        }

        /// <summary>Sizes of the chains and padlocks on the bell.</summary>
        static class BellLocks {
            public const float BellRadius = 0.27f, Height = 0.34f, Standoff = 0.045f;
            public const int Links = 13;
            public const float LinkLength = 0.075f, LinkWidth = 0.046f, LinkTube = 0.0105f;
            public const float PadlockWidth = 0.06f, PadlockHeight = 0.11f, PadlockDepth = 0.026f, ShackleRadius = 0.032f, ShackleTube = 0.0085f;
        }

        static Material Metal(string name, Color colour, float metallic, float smoothness) {
            Material material = Material(name, colour);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject Piece(string name, Transform parent, Mesh mesh, Material material, Vector3 position, Vector3 angles = default, Vector3? scale = null) {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localEulerAngles = angles;
            piece.transform.localScale = scale ?? Vector3.one;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;
            return piece;
        }

        /// <summary>A round part from its rings: each is (height, half width, half depth) in metres.</summary>
        static Mesh Turned(string name, params Vector3[] rings) => LatheMesh(name, rings, 1f);

        /// <summary>
        /// A chain link: a tube swept round a stadium (two half circles joined by straight sides) in the XY plane, long
        /// side along Y. <paramref name="length"/> is the straight part; with zero it is a plain ring.
        /// </summary>
        static Mesh LinkMesh(string name, float length, float width, float tube) {
            const int Path = 40, Around = 10;
            string path = Root + "/Materials/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            float radius = width * 0.5f, half = length * 0.5f;
            Vector3 Centre(float t, out Vector3 tangent) {
                // Perimeter split: two straights of `length`, two half circles of pi * radius.
                float arc = Mathf.PI * radius, total = 2f * length + 2f * arc, d = t * total;
                if (d < length) { tangent = Vector3.up; return new Vector3(radius, -half + d, 0f); }
                d -= length;
                if (d < arc) { float a = d / radius; tangent = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f); return new Vector3(Mathf.Cos(a) * radius, half + Mathf.Sin(a) * radius, 0f); }
                d -= arc;
                if (d < length) { tangent = Vector3.down; return new Vector3(-radius, half - d, 0f); }
                d -= length;
                { float a = d / radius; tangent = new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f); return new Vector3(-Mathf.Cos(a) * radius, -half - Mathf.Sin(a) * radius, 0f); }
            }
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= Path; i++) {
                Vector3 centre = Centre(Mathf.Min(i / (float)Path, 0.9999f), out Vector3 tangent);
                Vector3 side = Vector3.forward, up = Vector3.Cross(tangent, side).normalized;
                for (int j = 0; j < Around; j++) {
                    float a = j * Mathf.PI * 2f / Around;
                    vertices.Add(centre + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * tube);
                }
            }
            for (int i = 0; i < Path; i++)
                for (int j = 0; j < Around; j++) {
                    int a = i * Around + j, b = i * Around + (j + 1) % Around, c = a + Around, d = b + Around;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>
        /// The ferry's engine is the pack boat's own outboard (modelled into the hull mesh on the stern, with its tank and
        /// tiller), so nothing is added that the boat already has. What the mesh lacks is the starter: a recoil housing on the
        /// end of the motor and a slack pull cord with a bright grip, which is what the first minigame is done with. They are
        /// children of the ferry (in the hull mesh's own space, <see cref="Outboard"/>) and sail with it.
        /// </summary>
        internal static GameObject BuildEngineStarter(Transform ferry) {
            var root = new GameObject("Engine starter").transform;
            root.SetParent(ferry, false);
            Material steel = Metal("EngineMetal", EngineMetal, 0.8f, 0.45f), rubber = Metal("EngineRubber", EngineRubber, 0f, 0.3f), grip = Metal("EngineCord", CordGrip, 0f, 0.4f);
            Vector3 R(float y, float x, float z) => new(y, x, z);
            Vector3 anchor = Outboard.StarterAt;
            // The recoil housing: a shallow drum on the end of the motor, its face looking aft.
            Piece("Recoil housing", root, Turned("CHEngineStarter", R(0f, 0.085f, 0.085f), R(0.012f, 0.095f, 0.095f), R(0.05f, 0.09f, 0.09f), R(0.062f, 0.05f, 0.05f), R(0.066f, 0f, 0f)),
                steel, anchor, new Vector3(0f, 0f, -90f));
            // The cord leaves the housing's face and hangs in two slack runs to the grip.
            Mesh run = Turned("CHEngineCord", R(0f, Outboard.CordRadius, Outboard.CordRadius), R(Outboard.CordLength * 0.5f, Outboard.CordRadius, Outboard.CordRadius), R(Outboard.CordLength, Outboard.CordRadius, Outboard.CordRadius));
            Vector3 start = anchor + Vector3.right * 0.066f;
            Vector3 first = new Vector3(0.55f, -0.83f, 0f).normalized, second = new Vector3(-0.35f, -0.94f, 0f).normalized;
            Piece("Cord upper", root, run, rubber, start, Quaternion.FromToRotation(Vector3.up, first).eulerAngles);
            Vector3 elbow = start + first * Outboard.CordLength;
            Piece("Cord lower", root, run, rubber, elbow, Quaternion.FromToRotation(Vector3.up, second).eulerAngles, new Vector3(1f, 0.7f, 1f));
            Vector3 gripAt = elbow + second * Outboard.CordLength * 0.7f;
            Piece("Cord grip", root, Turned("CHEngineGrip", R(0f, 0.006f, 0.006f), R(0.008f, Outboard.GripRadius * 0.9f, Outboard.GripRadius * 0.9f), R(Outboard.GripLength * 0.5f, Outboard.GripRadius, Outboard.GripRadius),
                R(Outboard.GripLength - 0.008f, Outboard.GripRadius * 0.9f, Outboard.GripRadius * 0.9f), R(Outboard.GripLength, 0.006f, 0.006f)), grip,
                gripAt, new Vector3(0f, 0f, 90f));
            return root.gameObject;
        }

        /// <summary>
        /// The chains and three padlocks holding the bell to the altar: two straps of links crossed over where the bell
        /// stands, one lock at each end and one where they cross. The client hides them when the third lock is picked.
        /// </summary>
        internal static GameObject BuildBellChains(Transform parent, Vector3 altarTop, Vector3 nave) {
            var root = new GameObject("Bell chains").transform;
            root.SetParent(parent, false);
            nave.y = 0f;
            root.SetPositionAndRotation(altarTop, Quaternion.LookRotation(nave.sqrMagnitude > 1e-4f ? nave : Vector3.forward));
            Material iron = Metal("ChainIron", ChainIron, 0.85f, 0.4f), brass = Metal("LockBrass", LockBrass, 0.9f, 0.6f);
            Mesh link = LinkMesh("CHChainLink", BellLocks.LinkLength, BellLocks.LinkWidth, BellLocks.LinkTube);
            const float Reach = BellLocks.BellRadius + BellLocks.Standoff, Rise = BellLocks.Height + BellLocks.Standoff;
            // Each strap is a half ellipse over the bell; links alternate a quarter turn about the strap's direction.
            for (int strap = 0; strap < 2; strap++) {
                var arc = new GameObject($"Strap {strap + 1}").transform;
                arc.SetParent(root, false);
                arc.localEulerAngles = new Vector3(0f, strap == 0 ? 40f : -40f, 0f);
                for (int i = 0; i < BellLocks.Links; i++) {
                    float t = (i + 0.5f) / BellLocks.Links * Mathf.PI;
                    Vector3 at = new(Mathf.Cos(t) * Reach, 0.03f + Mathf.Sin(t) * Rise, 0f);
                    Vector3 along = new Vector3(-Mathf.Sin(t) * Reach, Mathf.Cos(t) * Rise, 0f).normalized;
                    float roll = i % 2 == 0 ? 0f : 90f;
                    Quaternion face = Quaternion.FromToRotation(Vector3.up, along) * Quaternion.AngleAxis(roll, Vector3.up);
                    Piece($"Link {i + 1}", arc, link, iron, at, face.eulerAngles);
                }
            }
            // Three padlocks: at each end of the straps and on top where they cross.
            Mesh body = Turned("CHPadlockBody", new Vector3(0f, 0.045f, 0.02f), new Vector3(0.012f, BellLocks.PadlockWidth * 0.5f, BellLocks.PadlockDepth * 0.5f),
                new Vector3(BellLocks.PadlockHeight * 0.85f, BellLocks.PadlockWidth * 0.5f, BellLocks.PadlockDepth * 0.5f), new Vector3(BellLocks.PadlockHeight, 0.045f, 0.02f));
            Mesh shackle = LinkMesh("CHPadlockShackle", 0.012f, BellLocks.ShackleRadius * 2f, BellLocks.ShackleTube);
            Mesh keyhole = Turned("CHPadlockKeyhole", new Vector3(0f, 0.008f, 0.008f), new Vector3(0.003f, 0.008f, 0.008f), new Vector3(0.006f, 0.003f, 0.003f));
            Material hole = Metal("LockKeyhole", Color.black, 0f, 0.1f);
            // A padlock is hung on the last link of each strap, lying on the table with its shackle through the link, and
            // a third lies across the crown of the bell where the straps cross, its shackle through both.
            float shackleY = BellLocks.PadlockHeight + 0.018f;
            Vector3 lastLink = new(Reach * Mathf.Cos(0.5f / BellLocks.Links * Mathf.PI), 0.03f + Rise * Mathf.Sin(0.5f / BellLocks.Links * Mathf.PI), 0f);
            for (int i = 0; i < 3; i++) {
                bool crown = i == 2;
                float end = i == 0 ? -1f : 1f; // the ends on the nave side, where the player stands
                var padlock = new GameObject($"Padlock {i + 1}").transform;
                padlock.SetParent(crown ? root : root.Find($"Strap {i + 1}"), false);
                if (crown) { padlock.localPosition = new Vector3(0f, 0.03f + Rise, shackleY); padlock.localEulerAngles = new Vector3(-90f, 0f, 0f); }
                else {
                    padlock.localPosition = new Vector3(end * (lastLink.x + shackleY), 0.03f + BellLocks.PadlockWidth * 0.5f + 0.005f, 0f);
                    padlock.localEulerAngles = new Vector3(0f, 0f, end * 90f);
                }
                Piece("Body", padlock, body, brass, Vector3.zero);
                Piece("Shackle", padlock, shackle, iron, new Vector3(0f, shackleY, 0f));
                Piece("Keyhole", padlock, keyhole, hole, new Vector3(0f, BellLocks.PadlockHeight * 0.45f, BellLocks.PadlockDepth * 0.5f), new Vector3(90f, 0f, 0f));
            }
            return root.gameObject;
        }
    }
}
