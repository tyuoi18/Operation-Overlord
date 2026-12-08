using UnityEngine;

public class OverlordPlusHook : MonoBehaviour
{
    OperacionOverlord g;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear() { new GameObject("OverlordPlus").AddComponent<OverlordPlusHook>(); }
    void LateUpdate()
    {
        if (g == null) foreach (var o in FindObjectsOfType<OperacionOverlord>()) if (o.PlusListo()) g = o;
        if (g != null) g.PlusFrame();
    }
    void OnGUI() { if (g != null) g.PlusGUI(); }
}

public partial class OperacionOverlord
{
    bool plusInit, slideHeld; Transform horizon; Material horizonMat;
    AudioSource calm, combat;
    float agach, slide, vault, shake, hurtDir, popT, beat, lastX, lastZ, lastRel, lastHit;
    int lastKills, lastHp, lastStep; Vector2 slideDir, vFrom, vTo;

    public bool PlusListo() { return ok && camT != null && camT.gameObject.activeInHierarchy; }

    void PlusInit()
    {
        plusInit = true;
        int[,] size = { { 4, 3 }, { 4, 4 }, { 5, 4 }, { 5, 4 } };
        for (int i = 0; i < 4; i++) { SEC[i].gc = size[i, 0]; SEC[i].gr = size[i, 1]; }
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        pm[PrimitiveType.Capsule] = tmp.GetComponent<MeshFilter>().sharedMesh; Destroy(tmp);
        Armas();
        calm = Loop(false); combat = Loop(true);
    }

    // ---------- armas: C = cilindro, K = cápsula (a lo largo del cañón), S = esfera, B = caja
    void C(Transform g, Material m, float r, float len, float y, float z) { Cy(g, m, r, len, 0, y, z); }
    void K(Transform g, Material m, float r, float len, float y, float z, float tilt)
    { Prim(PrimitiveType.Capsule, g, m, new Vector3(0, y, z), new Vector3(r * 2, len / 2, r * 2)).localRotation = Quaternion.Euler(90 + tilt, 0, 0); }
    void S(Transform g, Material m, float d, float x, float y, float z) { Prim(PrimitiveType.Sphere, g, m, new Vector3(x, y, z), Vector3.one * d); }
    void B(Transform g, Material m, float w, float h, float d, float y, float z) { Bx(g, m, w, h, d, 0, y, z); }
    void Mano(Transform g, Vector3 p, Vector3 hombro)
    {
        K(g, mSKN, .032f, .1f, p.y, p.z, 15);
        for (int i = -1; i <= 1; i++) S(g, mSKN, .028f, .035f, p.y + .012f, p.z + i * .026f);
        var d = p - hombro;
        Prim(PrimitiveType.Capsule, g, mSLV, (p + hombro) / 2, new Vector3(.085f, d.magnitude / 2, .085f)).localRotation = Quaternion.FromToRotation(Vector3.up, d);
    }

    void Armas()
    {
        for (int n = 0; n < 5; n++)
        {
            var g = GN[n];
            foreach (Transform t in g) if (t != FLS[n]) Destroy(t.gameObject);
            if (n == 0) { C(g, mSTL, .036f, .34f, .01f, .1f); C(g, mDK, .015f, .26f, .015f, .4f); B(g, mDK, .035f, .2f, .05f, -.12f, .2f); K(g, mDK, .025f, .14f, -.08f, -.03f, 80); C(g, mDK, .008f, .3f, -.04f, -.2f); S(g, mDK, .025f, 0, .05f, .5f); }
            if (n == 1) { C(g, mSTL, .03f, .38f, .01f, .22f); for (int i = 0; i < 4; i++) C(g, mDK, .033f, .012f, .01f, .12f + i * .09f); K(g, mDK, .026f, .15f, -.075f, 0, 78); S(g, mSTL, .045f, 0, .01f, .02f); }
            if (n == 2) { C(g, mSTL, .022f, .6f, .035f, .45f); C(g, mDK, .018f, .46f, -.008f, .4f); K(g, mWD, .036f, .2f, -.008f, .38f, 0); B(g, mSTL, .055f, .09f, .22f, .015f, .05f); K(g, mWD, .042f, .34f, -.045f, -.2f, -8); S(g, sBuck, .018f, 0, .062f, .74f); }
            if (n == 3) { C(g, mSTL, .027f, .3f, .015f, .08f); C(g, mDK, .036f, .34f, .015f, .42f); Bx(g, mDK, .18f, .035f, .05f, -.1f, .015f, .1f); C(g, mSTL, .008f, .28f, -.01f, -.2f); K(g, mDK, .022f, .13f, -.075f, -.04f, 75); S(g, mDK, .05f, 0, .015f, .6f); }
            if (n == 4) { K(g, mWD, .036f, .72f, -.02f, .04f, 0); K(g, mWD, .045f, .32f, -.055f, -.28f, -10); C(g, mSTL, .012f, .6f, .025f, .6f); C(g, mDK, .024f, .26f, .095f, .05f); S(g, mSTL, .052f, 0, .095f, .18f); S(g, mSTL, .045f, 0, .095f, -.08f); S(g, mSTL, .035f, .06f, .03f, -.02f); }
            Mano(g, new Vector3(0, -.05f, n == 1 ? .06f : .3f), new Vector3(-.22f, -.32f, -.1f));
            Mano(g, new Vector3(0, -.085f, -.05f), new Vector3(.24f, -.36f, -.45f));
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = VML;
        }
    }

    // ---------- audio procedural ----------
    AudioSource Loop(bool war)
    {
        const int sr = 22050; var data = new float[sr * 8];
        float[] notes = { 73.4f, 87.3f, 58.3f, 65.4f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)sr, f = notes[(int)(t / 2)], local = t % 2;
            if (!war)
                data[i] = (Mathf.Sin(2 * PI * f * t) + .5f * Mathf.Sin(2 * PI * f * 1.5f * t) + .25f * Mathf.Sin(2 * PI * f * 2.01f * t)) * Mathf.Sin(PI * local / 2) * .22f;
            else
            {
                float k = t % .5f, s = (t + .25f) % 1f;
                data[i] = Mathf.Sin(2 * PI * (45 * k - 4 * Mathf.Exp(-k * 20))) * Mathf.Exp(-k * 9) * .5f
                        + (Random.value - .5f) * Mathf.Exp(-s * 22) * .5f
                        + Mathf.Sign(Mathf.Sin(2 * PI * f * t)) * Mathf.Exp(-(t % .25f) * 12) * .1f;
            }
        }
        var c = AudioClip.Create("musica", data.Length, 1, sr, false); c.SetData(data, 0);
        var a = gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.volume = 0; a.ignoreListenerPause = true; a.Play();
        return a;
    }
    void Tono(float f, float dur, float vol)
    {
        string key = "t" + f + "_" + dur; AudioClip c;
        if (!clips.TryGetValue(key, out c))
        {
            const int sr = 22050; var data = new float[(int)(sr * dur)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Sin(2 * PI * f * i / sr) * (1 - i / (float)data.Length);
            c = AudioClip.Create(key, data.Length, 1, sr, false); c.SetData(data, 0); clips[key] = c;
        }
        aud.PlayOneShot(c, vol);
    }

    // el mundo exterior se construye solo en OverlordMundo.cs
    bool EsPuerta(int x, int z)
    { return gates.Exists(p => p.d == 0 ? x == p.x && Mathf.Abs(z - p.z) <= 1 : z == p.z && Mathf.Abs(x - p.x) <= 1); }

    // ---------- cada frame ----------
    public void PlusFrame()
    {
        if (!plusInit) PlusInit();
        if (horizon)
        {
            horizon.position = new Vector3(Px, -.05f, Pz);
            horizonMat.mainTextureOffset = new Vector2(Mathf.Repeat(Px / 2, 1), Mathf.Repeat(Pz / 2, 1));
        }

        bool alert = false; foreach (var e in en) if (!e.dead && e.st) alert = true;
        float u = Time.unscaledDeltaTime;
        calm.volume = Mathf.MoveTowards(calm.volume, alert ? 0 : .3f, u * .5f);
        combat.volume = Mathf.MoveTowards(combat.volume, alert && state == St.Play ? .3f : 0, u * .5f);
        if (Input.GetKeyDown(KeyCode.M)) calm.mute = combat.mute = !calm.mute;

        if (state != St.Play || paused) { lastX = Px; lastZ = Pz; lastHp = hp; lastKills = kills; return; }
        float dt = Time.deltaTime;

        // agacharse (C / Ctrl), deslizarse (corriendo + agacharse), saltar coberturas (F)
        bool c = Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
        Vector2 fwd = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        if (c && !slideHeld && Input.GetKey(KeyCode.LeftShift)) { slide = .55f; slideDir = fwd; Sfx(.5f, .35f, 700); }
        slideHeld = c;
        agach = Mathf.MoveTowards(agach, c ? 1 : 0, dt * 6);
        if (slide > 0) { slide -= dt; Mv(ref Px, ref Pz, slideDir.x * 6 * dt, slideDir.y * 6 * dt, .28f); }
        else if (c && Vector2.Distance(new Vector2(Px, Pz), new Vector2(lastX, lastZ)) < 1)
        { Px = Mathf.Lerp(lastX, Px, .5f); Pz = Mathf.Lerp(lastZ, Pz, .5f); }
        if (c) foreach (var m in mem.Values) m.sus = Mathf.Max(0, m.sus - dt * .6f);
        if (Input.GetKeyDown(KeyCode.F) && vault <= 0)
        {
            Vector2 p = new Vector2(Px, Pz), a = p + fwd * .8f, b = p + fwd * 1.8f;
            if (Solid(a.x, a.y) && mp[(int)a.y, (int)a.x] == 9 && !EsPuerta((int)a.x, (int)a.y) && !Solid(b.x, b.y)) { vault = .4f; vFrom = p; vTo = b; Sfx(.2f, .4f, 500); }
        }
        float hop = 0;
        if (vault > 0)
        {
            vault -= dt; float k = 1 - Mathf.Clamp01(vault / .4f);
            Px = Mathf.Lerp(vFrom.x, vTo.x, k); Pz = Mathf.Lerp(vFrom.y, vTo.y, k); hop = Mathf.Sin(k * PI) * .45f;
        }
        lastX = Px; lastZ = Pz;

        // feedback
        int step = (int)(bob / PI);
        if (step != lastStep) { lastStep = step; Sfx(.07f, c ? .05f : .2f, horizon ? 250 : 600); }
        if (rel > 0 && lastRel <= 0) Tono(900, .05f, .3f);
        if (rel <= 0 && lastRel > 0) Tono(1400, .06f, .3f);
        lastRel = rel;
        if (hitT > lastHit) Tono(2200, .03f, .25f);
        lastHit = hitT;
        if (kills > lastKills) { popT = 1.2f; Tono(660, .25f, .35f); }
        lastKills = kills;
        if (hp < lastHp)
        {
            shake = .3f; Tono(110, .2f, .6f);
            float best = 999;
            foreach (var e in en)
            {
                float d = new Vector2(e.x - Px, e.z - Pz).magnitude;
                if (!e.dead && e.st && d < best) { best = d; hurtDir = Mathf.DeltaAngle(yaw * RD, Mathf.Atan2(e.x - Px, e.z - Pz) * RD); }
            }
        }
        lastHp = hp;
        beat -= dt; if (hp < 35 && beat <= 0) { beat = .9f; Tono(60, .15f, .8f); }
        shake -= dt; popT -= dt; if (boomT > 0) shake = .4f;
        camT.position += Vector3.up * (hop - .6f * agach) + (shake > 0 ? Random.insideUnitSphere * shake * .12f : Vector3.zero);
    }

    public void PlusGUI()
    {
        if (state != St.Play || paused || sTxt == null) return;
        float s = Screen.height / 720f, w = Screen.width / s; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        var center = new Vector2(w / 2, 360);
        if (shake > 0)
        {
            var old = GUI.matrix; GUIUtility.RotateAroundPivot(hurtDir, center);
            Rc(w / 2 - 40, 250, 80, 10, new Color(1, .15f, .1f, .85f)); GUI.matrix = old;
        }
        if (popT > 0) Txt(0, 400, w, 30, "BAJA  ·  " + kills, 22, new Color(1, .8f, .3f, popT), TextAnchor.UpperCenter, true, false);
        if (mag <= WP[wp].mx / 4 && rel <= 0) Txt(0, 480, w, 26, res > 0 ? "RECARGA (R)" : "SIN RESERVA", 17, Hx(0xff6a50), TextAnchor.UpperCenter, true, false);
        Txt(24, 142, 600, 22, "C agacharse · Shift+C deslizarse · F saltar cobertura · M música", 12, Hx(0xc9c3ad), TextAnchor.UpperLeft, true, false);
    }
}
