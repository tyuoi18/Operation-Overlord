#if OVERLORD_PARTE
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public partial class OperacionOverlord
{
    static readonly float[] ZOOM = { 26, 30, 18, 28, 56 };
    int gren = 4; bool paused, hq = true; float boomT; Vector3 boomPos; ParticleSystem ps;
    class Nade { public Transform t; public float fuse; }
    List<Nade> nades = new List<Nade>(); Queue<Transform> holes = new Queue<Transform>();

    void ExtraInit()
    {
        QualitySettings.pixelLightCount = 8; QualitySettings.antiAliasing = 2; QualitySettings.vSyncCount = 1;
        for (int i = 2; i < 5; i++)
        {
            var g = new GameObject("Gun" + i).transform; g.SetParent(vmRoot, false); g.gameObject.layer = VML; GN[i] = g;
            Bx(g, mWD, .05f, .07f, .75f, 0, -.02f, -.15f); Bx(g, mSTL, .05f, .06f, .24f, 0, .04f, .08f);
            Cy(g, mSTL, i == 2 ? .022f : .013f, .55f, 0, .035f, .45f);
            if (i == 2) { Cy(g, mDK, .016f, .4f, 0, -.005f, .4f); Bx(g, mWD, .055f, .05f, .16f, 0, -.01f, .38f); }
            if (i == 3) { Bx(g, mDK, .035f, .14f, .07f, 0, -.09f, .12f); Limb(g, mDK, new Vector3(0, .03f, .65f), new Vector3(.08f, -.12f, .68f), .012f); Limb(g, mDK, new Vector3(0, .03f, .65f), new Vector3(-.08f, -.12f, .68f), .012f); }
            if (i == 4) Cy(g, mDK, .022f, .28f, 0, .095f, .05f);
            Bx(g, mSKN, .06f, .055f, .07f, 0, -.04f, .36f); Limb(g, mSLV, new Vector3(-.2f, -.28f, -.1f), new Vector3(0, -.04f, .36f), .08f);
            Bx(g, mSKN, .065f, .06f, .08f, 0, -.06f, -.14f); Limb(g, mSLV, new Vector3(.22f, -.34f, -.5f), new Vector3(0, -.06f, -.14f), .085f);
            FLS[i] = MakeFlash(g, .74f);
        }
        var go = new GameObject("FX"); ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 800; m.gravityModifier = .6f;
        var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = MatSprite(tFlash, Color.white);
        ps.Play();
    }

    void Burst(Vector3 pos, Color c, int n, float speed, float size, float life)
    {
        for (int i = 0; i < n; i++)
        {
            var p = new ParticleSystem.EmitParams { position = pos, velocity = Random.insideUnitSphere * speed, startColor = c, startSize = size * RF(.5f, 1.5f), startLifetime = life * RF(.5f, 1f) };
            ps.Emit(p, 1);
        }
    }
    void Cover(int x, int y, float h)
    {
        var g = new GameObject("cover"); g.transform.SetParent(worldRoot, false);
        var b = g.AddComponent<BoxCollider>(); b.center = new Vector3(x + .5f, h / 2, y + .5f); b.size = new Vector3(1, h, 1);
    }
    void Sfx3D(Vector3 pos, float d, float fq) { Sfx(d, 0, fq); AudioSource.PlayClipAtPoint(clips[d + "_" + fq], pos, 1f); }

    void Shoot()
    {
        Vector3 eye = new Vector3(Px, 1.65f - .6f * agach, Pz);   // agachado, la bala sale de donde miras
        float spread = ((wp == 4 && ads < .8f) ? .06f : WP[wp].sp * (1 - ads * .6f)) * DispersionArma();
        int pellets = wp == 2 ? 9 : 1;
        for (int n = 0; n < pellets; n++)
        {
            float pp = pit + RF(-spread, spread), yy = yaw + RF(-spread, spread), cp = Mathf.Cos(pp);
            Vector3 dir = new Vector3(Mathf.Sin(yy) * cp, Mathf.Sin(pp), Mathf.Cos(yy) * cp);
            RaycastHit rh; bool wall = Physics.Raycast(eye, dir, out rh, 40f);
            float wallT = wall ? rh.distance : 40f, h2 = dir.x * dir.x + dir.z * dir.z, from = .2f;
            Vector3 end = eye + dir * wallT; bool touched = false;
            int pierce = wp == 4 ? 2 : 1;   // el 7,92 del Kar98k atraviesa a un segundo soldado
            for (int k = 0; k < pierce; k++)
            {
                Enemy best = null; bool head = false; float tt = wallT;
                foreach (var e in en)
                {
                    if (e.dead) continue;
                    float t = ((e.x - Px) * dir.x + (e.z - Pz) * dir.z) / h2;
                    if (t <= from || t >= tt) continue;
                    Vector3 p = eye + dir * t; float d = new Vector2(p.x - e.x, p.z - e.z).magnitude;
                    bool h = p.y > 1.5f && p.y < 1.95f && d < .24f, b = p.y > 0 && p.y <= 1.5f && d < .38f;
                    if (h || b) { best = e; tt = t; head = h; }
                }
                if (best == null) break;
                from = tt; touched = true; end = eye + dir * tt;
                float dmg = (WP[wp].dmg + R(10)) * (head ? 2.5f : 1f) * (k > 0 ? .6f : 1f);
                if (wp == 1) dmg = DanoWelrod(best, tt, dmg);
                best.hp -= dmg; best.st = true; best.fl = .12f; hitT = .18f;
                hitCol = head ? Hx(0xffd24a) : Hx(0xff5a46);
                Burst(end, new Color(.5f, .02f, .02f), 10, 1.5f, .08f, .4f);
                if (best.hp <= 0) Kill(best, head ? "¡Tiro a la cabeza!" : "Baja confirmada");
            }
            if (!touched && wall)
            {
                Burst(end + rh.normal * .05f, new Color(.75f, .68f, .5f), 6, 1.2f, .06f, .35f);
                var q = Prim(PrimitiveType.Quad, dynRoot, mDK, end + rh.normal * .02f, Vector3.one * .05f);
                q.rotation = Quaternion.LookRotation(-rh.normal); holes.Enqueue(q);
                if (holes.Count > 80) { var old = holes.Dequeue(); if (old != null) Destroy(old.gameObject); }
            }
            trLine.SetPosition(0, camT.position + camT.right * .15f - camT.up * .12f + camT.forward * .6f);
            trLine.SetPosition(1, end); trT = .05f;
        }
        AlDisparar();
    }
    void Casquillo()
    {
        var s = Prim(PrimitiveType.Cube, dynRoot, sBuck, camT.position + camT.right * .2f - camT.up * .18f + camT.forward * .45f, new Vector3(.015f, .015f, .045f));
        s.gameObject.layer = 2; s.gameObject.AddComponent<BoxCollider>();
        var rb = s.gameObject.AddComponent<Rigidbody>(); rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.velocity = camT.right * RF(1f, 2f) + Vector3.up * RF(1f, 2f); rb.angularVelocity = Random.insideUnitSphere * 20;
        Destroy(s.gameObject, 2.5f);
    }
    void Kill(Enemy e, string text) { e.dead = true; e.yd = e.g.eulerAngles.y; kills++; Sfx3D(new Vector3(e.x, 1, e.z), .25f, 500); Say(text); }

    void ExtraTick(float dt)
    {
        for (int i = 0; i < 5; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) && owned[i]) Swap(i);
        float wheel = Input.GetAxisRaw("Mouse ScrollWheel");
        if (wheel != 0)
            for (int k = 1; k < 5; k++)   // salta las armas que no tienes
            {
                int j = (wp + k * (wheel < 0 ? 1 : 4)) % 5;
                if (owned[j]) { Swap(j); break; }
            }
        if (Input.GetKeyDown(KeyCode.G) && gren > 0)
        {
            gren--;
            var t = Prim(PrimitiveType.Sphere, dynRoot, mOlive, camT.position + camT.forward * .2f, Vector3.one * .12f);
            t.gameObject.layer = 2; t.gameObject.AddComponent<SphereCollider>();
            var rb = t.gameObject.AddComponent<Rigidbody>(); rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.velocity = camT.forward * 10 + Vector3.up * 2; rb.angularDrag = 3;
            nades.Add(new Nade { t = t, fuse = 2.5f });
        }
        for (int i = nades.Count - 1; i >= 0; i--)
        {
            var n = nades[i];
            if (n.t == null) { nades.RemoveAt(i); continue; }
            n.fuse -= dt; if (n.fuse > 0) continue;
            Vector3 p = n.t.position; Destroy(n.t.gameObject); nades.RemoveAt(i);
            Burst(p, new Color(1f, .6f, .15f), 60, 6f, .45f, .4f); Burst(p, new Color(.25f, .23f, .2f, .6f), 40, 2f, .7f, 1.2f);
            Sfx3D(p, .8f, 250); Sfx(.8f, .5f, 250); boomT = .15f; boomPos = p + Vector3.up * .5f;
            foreach (var e in en)
            {
                float d = new Vector2(e.x - p.x, e.z - p.z).magnitude; e.st |= d < 20;
                if (e.dead || d > 4.5f || !Los(p.x, p.z, e.x, e.z)) continue;
                e.hp -= 170 * (1 - d / 5); e.fl = .12f; if (e.hp <= 0) Kill(e, "¡Granada!");
            }
            float pd = new Vector2(Px - p.x, Pz - p.z).magnitude;
            if (pd < 3.5f && Los(p.x, p.z, Px, Pz)) Damage((int)(50 * (1 - pd / 4)));
        }
    }

    void Separate(Enemy e)
    {
        foreach (var o in en)
        {
            if (o == e || o.dead) continue;
            float x = e.x - o.x, z = e.z - o.z, d = Mathf.Sqrt(x * x + z * z);
            if (d > .001f && d < .6f) Mv(ref e.x, ref e.z, x / d * (.6f - d) * .5f, z / d * (.6f - d) * .5f, .32f);
        }
    }
    void EnemyShot(Enemy e)
    {
        Vector3 p = new Vector3(e.x, 1.3f, e.z); p += (new Vector3(Px, 1.3f, Pz) - p).normalized * .7f;
        Burst(p, new Color(1f, .8f, .3f), 5, .5f, .2f, .08f); Sfx3D(p, .2f, 900);
    }
    void AddAmmo()
    {
        for (int i = 0; i < 5; i++) if (i != wp) AMM[i, 1] += WP[i].mx;
        res += WP[wp].mx; gren = Mathf.Min(6, gren + 1); Say("Munición y +1 granada");
    }

    bool Paused()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Free();
        else if (paused && Input.GetMouseButtonDown(0)) { Lock(); fireT = .25f; }
        paused = Cursor.lockState != CursorLockMode.Locked;
        Time.timeScale = paused ? 0 : 1;
        return paused;
    }
    void ExtraView(float dt)
    {
        if (state != St.Play) { paused = false; Time.timeScale = 1; }
        if (Input.GetKeyDown(KeyCode.F2)) { hq = !hq; QualitySettings.pixelLightCount = hq ? 8 : 3; QualitySettings.antiAliasing = hq ? 2 : 0; Say(hq ? "Calidad alta" : "Calidad rendimiento"); }
        wcam.enabled = !(wp == 4 && ads > .85f);
        if (boomT > 0) { boomT -= dt; mfLight.intensity = 6; mfLight.transform.position = boomPos; }
    }
    void ExtraGUI(float gw, float gh)
    {
        if (state != St.Play) return;
        if (wp == 4 && ads > .85f)
        {
            float side = (gw - gh) / 2;
            Rc(0, 0, side, gh, Color.black); Rc(gw - side, 0, side, gh, Color.black);
            Rc(side, gh / 2 - 1, gh, 2, Color.black); Rc(gw / 2 - 1, 0, 2, gh, Color.black);
        }
        Txt(24, gh - 104, 400, 24, "GRANADAS (G): " + gren, 14, Hx(0xd8c98a), TextAnchor.UpperLeft, true, false);
        if (paused) { Rc(0, 0, gw, gh, new Color(0, 0, 0, .65f)); Txt(0, 0, gw, gh, "PAUSA\nClic para continuar · F2 calidad", 30, Color.white, TextAnchor.MiddleCenter, true, false); }
    }
}
#endif // OVERLORD_PARTE
