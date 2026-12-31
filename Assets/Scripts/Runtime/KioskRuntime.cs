using System.Collections.Generic;
using UnityEngine;
using Koshk.Core;

namespace Koshk.Runtime
{
    /// <summary>Puts the generated kiosk into a Unity scene and owns the game loop.
    ///
    /// This is the first runtime script in the project: everything under Scripts/Core is pure C# with
    /// no Unity types, so it can be measured headless, and this is the adapter that turns it into a
    /// running scene. It builds one GameObject per Kiosk part, ticks the Loop, and swaps the six
    /// fryer pieces' material from the loop's own judgement so the picture cannot claim a doneness
    /// the state machine did not reach.
    ///
    /// What it does NOT do yet: the HUD (uGUI), the order ticket on the counter, the LOD chain and
    /// the quality switch. Those are wired in the next pass; the loop and the press come first.</summary>
    public class KioskRuntime : MonoBehaviour
    {
        public Camera View;
        public float DayLengthSeconds = 240f;

        public Loop Loop { get; private set; }

        /// <summary>Every material this build made, for the self test and for anyone debugging the scene.</summary>
        public List<Material> Materials
        {
            get { return new List<Material>(materials.Values); }
        }

        public int Triangles
        {
            get
            {
                if (Parts == null) return 0;
                int n = 0;
                for (int i = 0; i < Parts.Count; i++) n += Parts[i].Mesh.T.Count / 3;
                return n;
            }
        }
        public List<Kiosk.Part> Parts { get; private set; }
        public PointerCamera Pointer { get; private set; }

        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<MeshRenderer> fryerPieces = new List<MeshRenderer>();
        Transform basket;
        Vector3 basketHome;

        // Base colours, close to the tint table the offline renderer uses. Textures are assigned
        // later: a material with the right colour is enough to see the scene and the loop.
        static readonly Dictionary<string, Color> Tints = new Dictionary<string, Color>
        {
            { "wood",       new Color(0.45f, 0.33f, 0.20f) },
            { "woodDark",   new Color(0.30f, 0.21f, 0.13f) },
            { "concrete",   new Color(0.28f, 0.27f, 0.25f) },
            { "concrete2",  new Color(0.44f, 0.42f, 0.40f) },
            { "concrete3",  new Color(0.34f, 0.35f, 0.36f) },
            { "steel",      new Color(0.72f, 0.74f, 0.78f) },
            { "steelDark",  new Color(0.30f, 0.31f, 0.33f) },
            { "paint",      new Color(0.62f, 0.56f, 0.42f) },
            { "paintGreen", new Color(0.30f, 0.42f, 0.34f) },
            { "paintCream", new Color(0.70f, 0.64f, 0.50f) },
            { "oil",        new Color(0.35f, 0.26f, 0.12f) },
            { "foodRaw",    new Color(0.86f, 0.80f, 0.66f) },
            { "foodFried",  new Color(0.74f, 0.52f, 0.24f) },
            { "foodDark",   new Color(0.06f, 0.05f, 0.04f) },
            { "skin",       new Color(0.72f, 0.56f, 0.42f) },
            { "cloth",      new Color(0.82f, 0.80f, 0.74f) },
            { "hair",       new Color(0.14f, 0.12f, 0.11f) },
            { "money",      new Color(0.62f, 0.56f, 0.34f) },
        };

        void Start()
        {
            Loop = new Loop(seed: 7);
            Parts = Kiosk.Build();
            BuildScene();
            if (View == null) View = Camera.main;
            Pointer = new PointerCamera(
                ToVec3(View.transform.position),
                ToVec3(View.transform.position + View.transform.forward * 4f),
                View.fieldOfView, Screen.width, Screen.height);
            Loop.Arrive();
            StartCoroutine(KioskSelfTest.Report(this));
        }

        void Update()
        {
            Loop.Tick(Time.deltaTime);
            // after a customer is paid for the counter is empty: the next one walks up. Without this
            // the build would serve exactly one man and then stand there for the rest of the day.
            if (Loop.Phase == Phase.Idle) Loop.Arrive();
            RefreshCustomer();
            // the pointer camera follows the view, because the player can move it
            Pointer = new PointerCamera(
                ToVec3(View.transform.position),
                ToVec3(View.transform.position + View.transform.forward * 4f),
                View.fieldOfView, Screen.width, Screen.height);
            UpdateFryerVisuals();
        }

        void BuildScene()
        {
            foreach (var part in Parts)
            {
                var go = SpawnPart(part);
                if (part.Name == "fryerBasket") { basket = go.transform; basketHome = basket.position; }
                if (part.Name.StartsWith("fryerItem")) fryerPieces.Add(go.GetComponent<MeshRenderer>());
            }
        }

        GameObject SpawnPart(Kiosk.Part part)
        {
            var go = new GameObject(part.Name);
            go.transform.SetParent(transform, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = ToMesh(part);
            mr.sharedMaterial = MaterialFor(part);
            return go;
        }

        // ---- the customer: he is built from the same AddCustomer call the frames come from, and
        // rebuilt when the loop says his pose changed (arriving, or holding the note out to pay).
        // Without this the build would show a stall with nobody at it while the frame shows a queue.
        int customerVariant = -2, waitingVariant = -2;
        bool customerNote;
        readonly List<GameObject> customerObjects = new List<GameObject>();

        void RefreshCustomer()
        {
            bool present = Loop.Current != null && Loop.Phase != Phase.Idle && Loop.Phase != Phase.DayOver;
            bool note = Loop.Phase == Phase.Served || Loop.Phase == Phase.Paid;
            // the queue: who is at the counter comes from the loop, and the next one stands behind
            int variant = present ? Loop.CustomerVariant : -1;
            int waiting = present && Loop.Next != null ? Loop.CustomerIndex % 3 : -1;
            if (variant == customerVariant && waiting == waitingVariant && note == customerNote) return;
            customerVariant = variant; waitingVariant = waiting; customerNote = note;
            for (int i = 0; i < customerObjects.Count; i++)
                if (customerObjects[i] != null) Destroy(customerObjects[i]);
            customerObjects.Clear();
            if (!present) return;
            var list = new List<Kiosk.Part>();
            People.AddCustomer(list, variant, new Vec3(-0.62f, 0f, -1.95f), 8f, note);
            if (waiting >= 0)
                People.AddCustomer(list, waiting, new Vec3(0.33f, 0f, -3.10f), 8f, false);
            foreach (var part in list) customerObjects.Add(SpawnPart(part));
        }

        void UpdateFryerVisuals()
        {
            string key = Loop.Phase == Phase.ItemPicked ? "foodRaw"
                : Loop.Phase == Phase.Frying ? (Loop.FryTimer < 4.0f ? "foodRaw" : "foodFried")
                : Loop.Result == Doneness.Burnt ? "foodDark"
                : Loop.Result == Doneness.Raw ? "foodRaw" : "foodFried";
            var mat = MaterialFor(key);
            foreach (var mr in fryerPieces) if (mr.sharedMaterial != mat) mr.sharedMaterial = mat;

            if (basket != null)
            {
                bool lifted = Loop.Phase == Phase.Fried || Loop.Phase == Phase.Assembled
                           || Loop.Phase == Phase.Served || Loop.Phase == Phase.Paid;
                Vector3 target = basketHome + (lifted ? new Vector3(0f, 0.20f, -0.10f) : Vector3.zero);
                basket.position = Vector3.MoveTowards(basket.position, target, 0.6f * Time.deltaTime);
            }
        }

        /// <summary>A material for one part, coloured from the part itself.
        ///
        /// URP's Lit shader has no COLOR in its vertex input, so `mesh.colors` is written into the
        /// mesh and thrown away by the shader. Colour therefore has to arrive as a material, and it
        /// has to arrive per part: the vendor's white shirt, the customer's navy galabeya and the
        /// walkers' shirts all share the "cloth" material name and differ only in their vertex
        /// colours, so one material per material name would paint them all the same. The rasteriser
        /// multiplies the material tint by the vertex colour, so this does the same thing, and parts
        /// that end up with the same colour share one material rather than one material each.
        /// No MaterialPropertyBlock anywhere: that is incompatible with the SRP Batcher.</summary>
        Material MaterialFor(Kiosk.Part part)
        {
            Color tint;
            if (!Tints.TryGetValue(part.Mat, out tint)) tint = Color.white;
            Color vc = AverageColour(part.Mesh);
            Color final = new Color(tint.r * vc.r, tint.g * vc.g, tint.b * vc.b, 1f);
            string key = part.Mat + "#" + Mathf.RoundToInt(final.r * 40f) + "_"
                       + Mathf.RoundToInt(final.g * 40f) + "_" + Mathf.RoundToInt(final.b * 40f);
            return MaterialFor(key, final);
        }

        /// <summary>The mean of a part's vertex colours: the tint the offline renderer multiplies
        /// in, and the only per-part colour the mesh carries that the shader would otherwise drop.</summary>
        static Color AverageColour(MeshData md)
        {
            int n = md.C.Count / 3;
            if (n <= 0) return Color.white;
            float r = 0f, g = 0f, b = 0f;
            for (int i = 0; i < n; i++) { r += md.C[i * 3]; g += md.C[i * 3 + 1]; b += md.C[i * 3 + 2]; }
            return new Color(r / n, g / n, b / n, 1f);
        }

        /// <summary>A material by name alone, for the fryer pieces whose colour is chosen by the
        /// loop's own judgement of doneness rather than by the mesh.</summary>
        Material MaterialFor(string key)
        {
            Color c;
            if (!Tints.TryGetValue(key, out c)) c = Color.white;
            return MaterialFor(key, c);
        }

        Material MaterialFor(string key, Color colour)
        {
            Material m;
            if (materials.TryGetValue(key, out m)) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader) { name = "kiosk-" + key };
            m.color = colour;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            materials[key] = m;
            return m;
        }

        static Mesh ToMesh(Kiosk.Part part)
        {
            var mesh = new Mesh { name = part.Name };
            var md = part.Mesh;
            var verts = new Vector3[md.V.Count];
            var normals = new Vector3[md.N.Count];
            var uvs = new Vector2[md.V.Count];
            for (int i = 0; i < md.V.Count; i++)
            {
                verts[i] = ToVector3(md.V[i]);
                normals[i] = ToVector3(md.N[i]);
                uvs[i] = new Vector2(md.U[i], md.Vv[i]);
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = md.T.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 ToVector3(Vec3 v) { return new Vector3(v.x, v.y, v.z); }
        static Vec3 ToVec3(Vector3 v) { return new Vec3(v.x, v.y, v.z); }
    }
}
