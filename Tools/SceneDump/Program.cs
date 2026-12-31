using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Koshk.Core;

static class Program
{
    static void Num(StringBuilder sb, float v) => sb.Append(v.ToString("0.#####", CultureInfo.InvariantCulture));
    static void Vec(StringBuilder sb, Vec3 v)
    { sb.Append('['); Num(sb, v.x); sb.Append(','); Num(sb, v.y); sb.Append(','); Num(sb, v.z); sb.Append(']'); }

    static void Object(StringBuilder sb, Kiosk.Part p)
    {
        MeshData m = p.Mesh;
        sb.Append("{\"name\":\"").Append(p.Name).Append("\",\"mat\":\"").Append(p.Mat).Append("\",\"verts\":[");
        for (int i = 0; i < m.V.Count; i++) { if (i > 0) sb.Append(','); Vec(sb, m.V[i]); }
        sb.Append("],\"normals\":[");
        for (int i = 0; i < m.N.Count; i++) { if (i > 0) sb.Append(','); Vec(sb, m.N[i]); }
        sb.Append("],\"uv\":[");
        for (int i = 0; i < m.V.Count; i++) { if (i > 0) sb.Append(','); sb.Append('['); Num(sb, m.U[i]); sb.Append(','); Num(sb, m.Vv[i]); sb.Append(']'); }
        sb.Append("],\"colors\":[");
        for (int i = 0; i < m.V.Count; i++) { if (i > 0) sb.Append(','); sb.Append('['); Num(sb, m.C[i * 3]); sb.Append(','); Num(sb, m.C[i * 3 + 1]); sb.Append(','); Num(sb, m.C[i * 3 + 2]); sb.Append(']'); }
        sb.Append("],\"tris\":[");
        for (int i = 0; i < m.T.Count; i++) { if (i > 0) sb.Append(','); sb.Append(m.T[i]); }
        sb.Append("],\"sprites\":[");
        var puffs = Steam.Sample(Steam.Scene(), 3.0f);
        for (int i = 0; i < puffs.Count; i++)
        {
            if (i > 0) sb.Append(',');
            var q = puffs[i];
            sb.Append("{\"p\":[").Append(q.Pos.x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Pos.y.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Pos.z.ToString("0.###", CultureInfo.InvariantCulture)).Append("],\"s\":")
              .Append(q.Size.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\"a\":")
              .Append(q.Alpha.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\"tint\":[")
              .Append(q.Tint.x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Tint.y.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Tint.z.ToString("0.###", CultureInfo.InvariantCulture)).Append("],\"spin\":")
              .Append(q.Spin.ToString("0.###", CultureInfo.InvariantCulture)).Append("}");
        }
        sb.Append("]}");
    }

    static void LodReport(string path)
    {
        var parts = Koshk.Core.Kiosk.Build();
        var lines = new System.Text.StringBuilder();
        int t0 = 0, t1 = 0, t3 = 0;
        foreach (var part in parts)
        {
            int tris = part.Mesh.T.Count / 3;
            t0 += tris;
            // people drop hard, the stall keeps its detail: at street distance a customer is a
            // silhouette, and a 6 mm bevel on a crate is not
            float cell = part.Name.StartsWith("cust") || part.Name.StartsWith("walk") || part.Name.StartsWith("vendor") ? 0.045f : 0.030f;
            var chain = Koshk.Core.Lod.Chain(part.Mesh, cell, 2);
            t1 += (chain.Count > 1 ? chain[1].T.Count / 3 : chain[0].T.Count / 3); t3 += chain[chain.Count - 1].T.Count / 3;
            lines.AppendLine(Koshk.Core.Lod.Report(part.Name, chain));
        }
        lines.AppendLine(string.Format("TOTAL {0} tris -> LOD1 {1} ({2:0.0}%) -> LOD2 {3} ({4:0.0}%)", t0, t1, 100.0 * t1 / t0, t3, 100.0 * t3 / t0));
        lines.AppendLine("");
        lines.AppendLine("level a 1.72 m figure is drawn at, by tier (LOD bias from Quality.cs):");
        foreach (Koshk.Core.Tier tier in new[] { Koshk.Core.Tier.Low, Koshk.Core.Tier.Medium, Koshk.Core.Tier.High })
        {
            var prof = Koshk.Core.Quality.Get(tier);
            var row = new System.Text.StringBuilder();
            row.Append(prof.Name).Append(" bias ").Append(prof.LodBias.ToString("0.0")).Append(": ");
            foreach (float d in new[] { 2f, 5f, 12f })
                row.Append(d.ToString("0")).Append("m=L").Append(Koshk.Core.LodSelector.ForPerson(d, 1.72f, 34.5f, prof.LodBias)).Append("  ");
            lines.AppendLine(row.ToString());
        }
        System.IO.File.WriteAllText(path, lines.ToString());
        System.Console.WriteLine(lines.ToString().Split('\n')[lines.ToString().Split('\n').Length - 2]);
    }

    static void RunLoop()
    {
        // A day, played by a simple bot, to prove the loop closes: arrive, take, pick, fry, judge,
        // assemble, serve, pay. The bot's fry timing is imperfect on purpose so the raw/burnt paths
        // are exercised rather than assumed.
        var loop = new Koshk.Core.Loop(7);
        var rng = new Random(3);
        float daySeconds = 240f, dt = 1f / 30f;
        int step = 0;
        float fryTarget = 6f;
        for (float t = 0; t < daySeconds; t += dt)
        {
            loop.Tick(dt);
            if (loop.DayOver) break;
            step++;
            switch (loop.Phase)
            {
                case Koshk.Core.Phase.Idle:
                    if (step % 90 == 0) loop.Arrive();
                    break;
                case Koshk.Core.Phase.CustomerAtCounter:
                    loop.TakeOrder();
                    break;
                case Koshk.Core.Phase.OrderTaken:
                    loop.PickItem();
                    break;
                case Koshk.Core.Phase.ItemPicked:
                    loop.StartFry();
                    fryTarget = 4.2f + (float)rng.NextDouble() * 7.0f;   // sometimes early, sometimes late
                    break;
                case Koshk.Core.Phase.Frying:
                    if (loop.FryTimer >= fryTarget) loop.StopFry();
                    break;
                case Koshk.Core.Phase.Fried:
                    loop.Assemble();
                    break;
                case Koshk.Core.Phase.Assembled:
                    loop.Serve();
                    break;
                case Koshk.Core.Phase.Served:
                    loop.TakeMoney();
                    break;
            }
        }
        loop.EndDay();
        foreach (var line in loop.Log) Console.WriteLine(line);
        Console.WriteLine("PHASE " + loop.Phase);
    }


    static bool cursorDown;
    static string foodMatOverride;
    static float pointerX, pointerY;

    static string StepLabel(Koshk.Core.Loop loop) { return Koshk.Core.Hud.Step(loop); }

    static Koshk.Core.PointerCamera CamFrom(string cam, int w, int h)
    {
        var c = cam.Split(',');
        return new Koshk.Core.PointerCamera(
            new Vec3(float.Parse(c[0], CultureInfo.InvariantCulture), float.Parse(c[1], CultureInfo.InvariantCulture), float.Parse(c[2], CultureInfo.InvariantCulture)),
            new Vec3(float.Parse(c[3], CultureInfo.InvariantCulture), float.Parse(c[4], CultureInfo.InvariantCulture), float.Parse(c[5], CultureInfo.InvariantCulture)),
            float.Parse(c[6], CultureInfo.InvariantCulture), w, h);
    }

    static void LiftBasket(List<Kiosk.Part> parts)
    {
        // the basket is out of the oil: the same geometry, moved, so the state is visible in the
        // scene and not only written in the HUD
        foreach (var part in parts)
            if (part.Name == "fryerBasket" || part.Name.StartsWith("fryerItem"))
                part.Mesh.Transform(new Vec3(0f, 0.20f, -0.10f), 0f);
    }

    static string Mat(string albedo, string normal, string rough, float tile, float metallic, float roughBase, string tint, float joints = 0f)
    {
        return "{\"albedo\":\"" + albedo + "\",\"normal\":\"" + normal + "\",\"rough\":\"" + rough +
               "\",\"tile\":" + tile.ToString(CultureInfo.InvariantCulture) +
               ",\"metallic\":" + metallic.ToString(CultureInfo.InvariantCulture) +
               ",\"roughBase\":" + roughBase.ToString(CultureInfo.InvariantCulture) +
               ",\"joints\":" + joints.ToString(CultureInfo.InvariantCulture) +
               ",\"tint\":" + tint + "}";
    }

    /// <summary>One customer served start to finish, through the loop's own calls: the same path a
    /// player takes, so the next customer in the queue is there because the last one was paid for.</summary>
    static void ServeOne(Koshk.Core.Loop loop)
    {
        loop.Arrive();
        loop.TakeOrder(); loop.PickItem(); loop.StartFry();
        for (int i = 0; i < 400 && loop.FryTimer < 5.2f; i++) loop.Tick(1f / 30f);
        loop.StopFry(); loop.Assemble(); loop.Serve(); loop.TakeMoney();
        loop.Tick(1f / 30f);      // Paid -> Idle, which is what lets the next one walk up
    }

    static void Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "--lod") { LodReport(args[1]); return; }
        if (args.Length > 0 && args[0] == "--loop") { RunLoop(); return; }
        string state = args.Length > 1 ? args[1] : "fry";
        string story = null;
        foreach (var a in args) if (a.StartsWith("--story=")) story = a.Substring(8);
        // --queue=N: serve N customers first, so the frame can be of the third man in the queue
        int queue = 0;
        foreach (var a in args) if (a.StartsWith("--queue=")) int.TryParse(a.Substring(8), out queue);
        // who is at the counter and who is behind him, decided by the loop, read after it has run
        int counterVariant = 1, waitingVariant = -1;
        string speechText = null; float speechX = 0f, speechY = 0f;
        bool fryerOut = state == "out";
        float fryAt = state == "raw" ? 1.5f : (state == "out" || state == "burnt") ? 9.0f : 5.2f;
        // a close camera, so the food can be shown at a size where its colour reads
        string cam = null;
        foreach (var a in args) if (a.StartsWith("--cam=")) cam = a.Substring(6);
        string outPath = args.Length > 0 ? args[0] : "/tmp/scene.json";
        var sb = new StringBuilder();
        if (cam != null)
        {
            var c = cam.Split(',');
            sb.Append("{\"camera\":{\"pos\":[").Append(c[0]).Append(',').Append(c[1]).Append(',').Append(c[2])
              .Append("],\"target\":[").Append(c[3]).Append(',').Append(c[4]).Append(',').Append(c[5])
              .Append("],\"fovY\":").Append(c[6]).Append(",\"width\":1280,\"height\":720},");
        }
        else sb.Append("{\"camera\":{\"pos\":[2.90,1.58,-5.60],\"target\":[-0.60,1.15,0.30],\"fovY\":34.5,\"width\":1280,\"height\":720},");
        sb.Append("\"sun\":{\"dir\":[-0.42,-0.72,0.55],\"color\":[1.0,0.93,0.80],\"intensity\":3.0},");
        sb.Append("\"sky\":{\"zenith\":[0.34,0.46,0.62],\"horizon\":[0.74,0.70,0.63],\"ground\":[0.16,0.15,0.14],\"intensity\":0.95,\"fog\":0.009},");
        {
            if (System.Array.IndexOf(args, "panel") >= 0)
            {
                var st = new Koshk.Core.Settings();
                sb.Append("\"ui\":{\"rect\":[80,100,440,296],\"title\":\"الجودة و الدقة\",\"current\":\"")
                  .Append(st.Profile.NameAr).Append("\",\"tiers\":[");
                for (int ti = 0; ti < Koshk.Core.Quality.Count; ti++)
                {
                    var pr = Koshk.Core.Quality.Get((Koshk.Core.Tier)ti);
                    if (ti > 0) sb.Append(',');
                    sb.Append("{\"name\":\"").Append(pr.NameAr)
                      .Append("\",\"res\":\"").Append(pr.Width).Append('x').Append(pr.Height)
                      .Append("\",\"nums\":\"").Append(Koshk.Core.Quality.Numbers(pr))
                      .Append("\",\"on\":").Append((int)st.Tier == ti ? "true" : "false").Append('}');
                }
                sb.Append("],\"button\":\"اضغط لتغيير الجودة\"},");
            }
        }
        // ---- the loop, on screen: a day clock, the money, and the step the player is on. Driven by
        // the real state machine so the HUD cannot show a step the game is not in.
        {
            var loop = new Koshk.Core.Loop(7);
            string inputStep = null;
            foreach (var a in args) if (a.StartsWith("--input=")) inputStep = a.Substring(8);
            if (inputStep != null)
            {
                // the press path: the pointer is aimed at the fryer through the same camera the
                // frame is drawn with, and the loop only moves because the ray reached the fryer
                var pcam = cam != null
                    ? CamFrom(cam, 1280, 720)
                    : new Koshk.Core.PointerCamera(new Vec3(2.90f, 1.58f, -5.60f), new Vec3(-0.60f, 1.15f, 0.30f), 34.5f, 1280, 720);
                var hitParts = Koshk.Core.Kiosk.Build();
                pcam.Project(new Vec3(-0.58f, 1.345f, 0.02f), out pointerX, out pointerY);
                loop.Arrive(); loop.TakeOrder(); loop.PickItem();
                if (inputStep == "aim")
                {
                    var probeHit = Koshk.Core.Picker.Cast(hitParts, pcam.Pos, pcam.RayDir(pointerX, pointerY));
                    Console.WriteLine("aim: pointer " + pointerX.ToString("0") + "," + pointerY.ToString("0")
                        + " -> " + (probeHit.Any ? probeHit.Name + " at " + probeHit.Distance.ToString("0.00") + " m" : "nothing"));
                }
                if (inputStep == "fry" || inputStep == "done")
                    Console.WriteLine(Koshk.Core.Press.At(hitParts, pcam, pointerX, pointerY, loop, loop.Log));
                if (inputStep == "fry") { for (int i = 0; i < 30; i++) loop.Tick(1f / 30f); }
                if (inputStep == "done")
                {
                    for (int i = 0; i < 600 && loop.FryTimer < 5.2f; i++) loop.Tick(1f / 30f);
                    Console.WriteLine(Koshk.Core.Press.At(hitParts, pcam, pointerX, pointerY, loop, loop.Log));
                }
                cursorDown = inputStep != "aim";
            }
            else if (story != null)
            {
                // the customer's own arc: he walks up and orders, he waits, then money leaves his
                // hand. Every step is a real Loop call, so the HUD and the speech follow the state.
                for (int q = 0; q < queue; q++) ServeOne(loop);
                loop.Arrive();
                counterVariant = loop.CustomerVariant;
                waitingVariant = loop.Next != null ? loop.CustomerIndex % 3 : -1;
                if (story != "order")
                {
                    loop.TakeOrder(); loop.PickItem(); loop.StartFry();
                    for (int i = 0; i < 400 && loop.FryTimer < 5.2f; i++) loop.Tick(1f / 30f);
                }
                if (story == "pay")
                {
                    loop.StopFry(); loop.Assemble(); loop.Serve(); loop.TakeMoney();
                }
                // the bubble sits over the customer's head, at the pixel the camera puts it
                var scam = cam != null
                    ? CamFrom(cam, 1280, 720)
                    : new Koshk.Core.PointerCamera(new Vec3(-1.85f, 1.60f, -2.35f), new Vec3(0.05f, 1.15f, 0.10f), 42f, 1280, 720);
                scam.Project(new Vec3(-0.55f, 1.62f, -1.40f), out speechX, out speechY);
                speechText = Koshk.Core.Hud.Speech(loop);
            }
            else
            {
                loop.Arrive(); loop.TakeOrder(); loop.PickItem(); loop.StartFry();
                while (loop.FryTimer < fryAt) loop.Tick(1f / 30f);
                if (state != "fry") loop.StopFry();   // pressed again: out of the oil, too late
            }
            if (story != null)
                foodMatOverride = loop.Phase == Koshk.Core.Phase.CustomerAtCounter ? "foodRaw"
                    : loop.Phase == Koshk.Core.Phase.Frying ? "foodFried" : "foodFried";
            if (inputStep != null)
                foodMatOverride = loop.Phase == Koshk.Core.Phase.ItemPicked ? "foodRaw"
                    : loop.Phase == Koshk.Core.Phase.Frying
                        ? (loop.FryTimer < 4.0f ? "foodRaw" : "foodFried")
                    : loop.Result == Koshk.Core.Doneness.Burnt ? "foodDark"
                    : loop.Result == Koshk.Core.Doneness.Raw ? "foodRaw" : "foodFried";
            // the money line is the loop's own running total, not a set figure: at 08:00 in an
            // input frame that is 0, and the day strip is where it climbs
            int mins = 8 * 60 + (int)(loop.Clock * 60f / 60f);
            string clock = (mins / 60).ToString("00") + ":" + (mins % 60).ToString("00");
            int net = loop.Day.NetPiastres / 100;
            string step = StepLabel(loop);
            if (System.Array.IndexOf(args, "--nohud") < 0) {
            sb.Append("\"hud\":{\"rect\":[800,20,456,200],\"clock\":\"").Append(clock)
              .Append("\",\"money\":\"").Append(net).Append(" ج\",\"step\":\"").Append(step)
              .Append("\",\"fry\":\"").Append(loop.FryTimer.ToString("0.0"))
              .Append("s\",\"order\":\"").Append(Koshk.Core.Hud.OrderLine(loop))
              .Append("\",\"speech\":\"").Append(Koshk.Core.Hud.Speech(loop)).Append("\"},");
            if (cursorDown || inputStep == "aim")
                sb.Append("\"cursor\":{\"x\":").Append(pointerX.ToString("0")).Append(",\"y\":").Append(pointerY.ToString("0"))
                  .Append(",\"down\":").Append(cursorDown ? "true" : "false").Append("},");
            // the order slip is real geometry on the counter now (Kiosk: ticketSlip), not an overlay
            }
        }
        sb.Append("\"lamps\":[{\"pos\":[-0.72,1.82,-0.50],\"color\":[1.0,0.82,0.55],\"intensity\":7.0,\"range\":1.15},{\"pos\":[0.72,1.82,-0.50],\"color\":[1.0,0.82,0.55],\"intensity\":7.0,\"range\":1.15},{\"pos\":[0.10,1.20,0.72],\"color\":[1.0,0.90,0.74],\"intensity\":9.0,\"range\":1.0}],");
        sb.Append("\"materials\":{");
        sb.Append("\"wood\":").Append(Mat("/tmp/tex/wf/color.raw", "/tmp/tex/wf/normal.raw", "/tmp/tex/wf/rough.raw", 0.55f, 0f, 1f, "[1,1,1]")).Append(',');
        sb.Append("\"concrete\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 1.2f, 0f, 1f, "[0.28,0.27,0.25]", 0.6f)).Append(',');
        sb.Append("\"woodDark\":").Append(Mat("/tmp/tex/wood/color.raw", "/tmp/tex/wood/normal.raw", "/tmp/tex/wood/rough.raw", 0.9f, 0f, 1f, "[1,1,1]")).Append(',');
        sb.Append("\"groundDark\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 1.5f, 0f, 1f, "[0.10,0.10,0.10]")).Append(',');
        sb.Append("\"paintGreen\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.75f, 0.08f, 1f, "[0.30,0.42,0.34]")).Append(',');
        sb.Append("\"paintCream\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.75f, 0.05f, 1f, "[0.70,0.64,0.50]")).Append(',');
        sb.Append("\"concrete2\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 1.4f, 0f, 1f, "[0.44,0.42,0.40]", 0f)).Append(',');
        sb.Append("\"concrete3\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 1.1f, 0f, 1f, "[0.34,0.35,0.36]", 0f)).Append(',');
        sb.Append("\"steel\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.5f, 0.8f, 0.8f, "[0.72,0.74,0.78]")).Append(',');
        sb.Append("\"steelDark\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.35f, 0.7f, 0.9f, "[0.30,0.31,0.33]")).Append(',');
        sb.Append("\"paint\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.8f, 0.05f, 1.0f, "[0.62,0.56,0.42]")).Append(',');
        sb.Append("\"paintRed\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.6f, 0.1f, 1.0f, "[0.62,0.20,0.15]")).Append(',');
        sb.Append("\"glass\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.3f, 0.0f, 0.35f, "[0.50,0.65,0.55]")).Append(',');
        sb.Append("\"lamp\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.4f, 0.0f, 0.6f, "[1.0,0.95,0.85]")).Append(',');
        sb.Append("\"sign\":{\"albedo\":\"/tmp/tex/sign.raw\",\"normal\":\"/tmp/tex/sign_normal.raw\",\"rough\":\"/tmp/tex/sign_rough.raw\",\"texSize\":[128,512],\"tile\":1.0,\"metallic\":0.0,\"roughBase\":1.0,\"joints\":0.0,\"tint\":[1,1,1]},");
        sb.Append("\"paintWood\":").Append(Mat("/tmp/tex/wf/color.raw", "/tmp/tex/wf/normal.raw", "/tmp/tex/wf/rough.raw", 0.7f, 0.05f, 1f, "[0.62,0.64,0.52]")).Append(',');
        sb.Append("\"tinRed\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.35f, 0.4f, 1f, "[0.62,0.18,0.14]")).Append(',');
        sb.Append("\"tinGold\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.35f, 0.5f, 1f, "[0.74,0.58,0.24]")).Append(',');
        sb.Append("\"oil\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.25f, 0.0f, 0.35f, "[0.88,0.60,0.16]")).Append(',');
        sb.Append("\"foodBread\":").Append(Mat("/tmp/tex/wood/color.raw", "/tmp/tex/wood/normal.raw", "/tmp/tex/wood/rough.raw", 0.22f, 0f, 1f, "[1.45,1.10,0.80]")).Append(',');
        sb.Append("\"foodDark\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.18f, 0f, 1f, "[0.055,0.042,0.036]")).Append(',');
        sb.Append("\"ticketPaper\":{\"albedo\":\"/tmp/tex/ticket_world.raw\",\"normal\":\"/tmp/tex/cloth/normal.raw\",\"rough\":\"/tmp/tex/cloth/rough.raw\",\"texSize\":[512,512],\"tile\":1.0,\"metallic\":0.0,\"roughBase\":1.0,\"joints\":0.0,\"tint\":[0.22,0.21,0.19]},");
        sb.Append("\"foodRaw\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.10f, 0f, 1f, "[2.55,2.35,1.95]")).Append(',');
        sb.Append("\"foodFried\":").Append(Mat("/tmp/tex/wf/color.raw", "/tmp/tex/wf/normal.raw", "/tmp/tex/wf/rough.raw", 0.12f, 0f, 1f, "[1.25,0.92,0.50]")).Append(',');
        sb.Append("\"foodGreen\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.15f, 0f, 1f, "[0.38,0.56,0.26]")).Append(',');
        sb.Append("\"money\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.30f, 0.0f, 1f, "[0.62,0.56,0.34]")).Append(',');
        sb.Append("\"paper\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.12f, 0f, 1f, "[0.92,0.91,0.87]")).Append(',');
        sb.Append("\"screen\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.2f, 0.0f, 0.3f, "[0.10,0.13,0.16]")).Append(',');
        sb.Append("\"menu\":{\"albedo\":\"/tmp/tex/menu.raw\",\"normal\":\"/tmp/tex/menu_normal.raw\",\"rough\":\"/tmp/tex/menu_rough.raw\",\"texSize\":[384,512],\"tile\":1.0,\"metallic\":0.0,\"roughBase\":1.0,\"joints\":0.0,\"tint\":[1,1,1]},");
        sb.Append("\"glassGreen\":").Append(Mat("/tmp/tex/Metal032/color.raw", "/tmp/tex/Metal032/normal.raw", "/tmp/tex/Metal032/rough.raw", 0.3f, 0.0f, 0.35f, "[0.35,0.50,0.32]")).Append(',');
        sb.Append("\"skin\":").Append(Mat("/tmp/tex/skin/color.raw", "/tmp/tex/skin/normal.raw", "/tmp/tex/skin/rough.raw", 0.10f, 0f, 1f, "[1,1,1]")).Append(',');
        sb.Append("\"cloth\":").Append(Mat("/tmp/tex/cloth/color.raw", "/tmp/tex/cloth/normal.raw", "/tmp/tex/cloth/rough.raw", 0.50f, 0f, 1f, "[1,1,1]")).Append(',');   // matte: 0.12 blew the sleeves to white
        sb.Append("\"galabeya\":").Append(Mat("/tmp/tex/conc/color.raw", "/tmp/tex/conc/normal.raw", "/tmp/tex/conc/rough.raw", 0.55f, 0f, 1f, "[1,1,1]")).Append(',');   // flat cotton: the vertex colour carries the cloth, not the shirt texture
        sb.Append("\"hair\":{\"albedo\":\"/tmp/tex/cloth/color.raw\",\"normal\":\"/tmp/tex/cloth/normal.raw\",\"rough\":\"/tmp/tex/cloth/rough.raw\",\"tile\":0.05,\"metallic\":0.0,\"roughBase\":1.0,\"joints\":0.0,\"specScale\":0.18,\"tint\":[1,1,1]},");
        sb.Append("\"leather\":").Append(Mat("/tmp/tex/cloth/color.raw", "/tmp/tex/cloth/normal.raw", "/tmp/tex/cloth/rough.raw", 0.06f, 0.1f, 0.8f, "[1,1,1]"));
        sb.Append("},\"objects\":[");

        var parts = story != null ? Kiosk.Build(counterVariant, story == "pay", waitingVariant) : Kiosk.Build();
        if (fryerOut) LiftBasket(parts);
        // the food takes its colour from the loop's judgement, so the picture cannot claim a
        // doneness the state machine did not reach
        {
            var probe = new Koshk.Core.Loop(7);
            probe.Arrive(); probe.TakeOrder(); probe.PickItem(); probe.StartFry();
            while (probe.FryTimer < fryAt) probe.Tick(1f / 30f);
            if (state != "fry") probe.StopFry();
            string foodMat = foodMatOverride ?? (probe.Phase == Koshk.Core.Phase.Frying
                ? (probe.FryTimer < 4.0f ? "foodRaw" : "foodFried")
                : probe.Result == Koshk.Core.Doneness.Burnt ? "foodDark"
                : probe.Result == Koshk.Core.Doneness.Raw ? "foodRaw" : "foodFried");
            foreach (var part in parts) if (part.Name.StartsWith("fryerItem")) part.Mat = foodMat;
        }
        int tris = 0, verts = 0, bad = 0;
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0) sb.Append(',');
            Object(sb, parts[i]);
            tris += parts[i].Mesh.TriangleCount;
            verts += parts[i].Mesh.VertexCount;
            bad += Weld.WindingErrors(parts[i].Mesh);
        }
        sb.Append("],\"sprites\":[");
        var puffs = Steam.Sample(Steam.Scene(), 3.0f);
        for (int i = 0; i < puffs.Count; i++)
        {
            if (i > 0) sb.Append(',');
            var q = puffs[i];
            sb.Append("{\"p\":[").Append(q.Pos.x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Pos.y.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Pos.z.ToString("0.###", CultureInfo.InvariantCulture)).Append("],\"s\":")
              .Append(q.Size.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\"a\":")
              .Append(q.Alpha.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\"tint\":[")
              .Append(q.Tint.x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Tint.y.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
              .Append(q.Tint.z.ToString("0.###", CultureInfo.InvariantCulture)).Append("],\"spin\":")
              .Append(q.Spin.ToString("0.###", CultureInfo.InvariantCulture)).Append("}");
        }
        sb.Append("]}");
        System.IO.File.WriteAllText(outPath, sb.ToString());
        Console.WriteLine($"wrote {outPath}: parts={parts.Count} verts={verts} tris={tris} windingErrors={bad}");
        for (int i = 0; i < parts.Count; i++) { int e = Weld.WindingErrors(parts[i].Mesh); if (e > 0) Console.WriteLine($"  winding: {parts[i].Name} {e}/{parts[i].Mesh.TriangleCount}"); }
    }
}
