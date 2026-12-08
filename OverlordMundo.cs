#if OVERLORD_PARTE
using System.Collections.Generic;
using UnityEngine;

public partial class OperacionOverlord
{
    static readonly int[] COUNT = { 0, 1, 1, 1, 2, 1, 1, 0 };
    static readonly int[] STYLE = { 1, 0, 0, 2, 0, 3, 0, 4 };   // 0 = interior
    HashSet<Enemy> looted = new HashSet<Enemy>();
    class Loot { public Transform t; public int slot; }
    List<Loot> loot = new List<Loot>();


    Vector2 Free2(int minX)
    {
        for (int i = 0; i < 500; i++)
        {
            int x = Random.Range(minX, N - 2), z = Random.Range(2, N - 2);
            if (mp[z, x] == 0) return new Vector2(x + .5f, z + .5f);
        }
        return new Vector2(N - 3.5f, N / 2 + .5f);
    }

    void Block3(int x, int z, float h, Material m, int kind)
    {
        mp[z, x] = kind;
        Bx(worldRoot, m, 1, h, 1, x + .5f, h / 2, z + .5f); Cover(x, z, h);
    }

    void Mundo(int act)
    {
        looted.Clear(); loot.Clear();
        int style = STYLE[act];
        RenderSettings.fogDensity = style == 0 ? .058f : .028f;
        horizon = null; cam.farClipPlane = style == 0 || style == 3 ? 60 : 300;
        if (style == 0)
        {
            // tarimas: el bloqueo de cada mueble ahora se ve entero
            for (int z = 1; z < N - 1; z++) for (int x = 1; x < N - 1; x++)
                    if (mp[z, x] == 9 && !gates.Exists(g => Mathf.Abs(g.x - x) + Mathf.Abs(g.z - z) <= 1))
                        Bx(dynRoot, mFrame, .98f, .14f, .98f, x + .5f, .07f, z + .5f);
            return;
        }

        foreach (Transform c in worldRoot) Destroy(c.gameObject);
        gates.Clear(); lampPos.Clear();
        N = 41; mp = new int[N, N]; seen = new bool[N, N];

        var ground = new Material(mFloor); ground.mainTextureScale = new Vector2(N / 2f, N / 2f);
        ground.color = style == 3 ? new Color(.8f, .8f, .85f) : new Color(.75f, .65f, .45f);
        Bx(worldRoot, ground, N, .2f, N, N / 2f, -.1f, N / 2f).gameObject.AddComponent<BoxCollider>();
        Material wall = style == 2 ? GetSandMat() : style == 3 ? sBrick.mt : sCon.mt;

        float alto = style == 3 ? 3 : 1.1f;   // en campo abierto el borde es bajo y se ve el horizonte
        Material borde = style == 3 ? sCon.mt : GetSandMat();
        for (int i = 0; i < N; i++)
        {
            Block3(i, 0, alto, borde, 1); Block3(i, N - 1, alto, borde, 1);
            if (i > 0 && i < N - 1) { Block3(0, i, alto, borde, 1); Block3(N - 1, i, alto, borde, 1); }
        }
        if (style != 3)
        {
            horizonMat = new Material(mFloor) { color = ground.color }; horizonMat.mainTextureScale = Vector2.one * 200;
            horizon = Prim(PrimitiveType.Quad, worldRoot, horizonMat, new Vector3(N / 2f, -.05f, N / 2f), new Vector3(400, 400, 1));
            horizon.localRotation = Quaternion.Euler(90, 0, 0);
        }
        if (style != 4)   // líneas defensivas / trincheras / muros, cada una con dos pasos
            for (int x = 9; x < N - 5; x += style == 2 ? 6 : 10)
            {
                int a = Random.Range(3, 16), b = Random.Range(22, 35);
                for (int z = 1; z < N - 1; z++)
                    if (Mathf.Abs(z - a) > 1 && Mathf.Abs(z - b) > 1) Block3(x, z, style == 1 ? 1.3f : 2.2f, wall, 1);
            }
        for (int i = 0; i < (style == 4 ? 110 : 45); i++)   // coberturas
        {
            Vector2 p = Free2(6); int x = (int)p.x, z = (int)p.y;
            if (mp[z, x - 1] != 0 || mp[z, x + 1] != 0) continue;
            Block3(x, z, .95f, i % 3 == 0 ? mCrate : GetSandMat(), 9);
        }

        Px = 2.5f; Pz = N / 2 + .5f; yaw = PI / 2; pit = 0;
        EXT = new Vector2(N - 2.5f, N / 2 + .5f);
        Bx(worldRoot, mExit, .15f, 3, .15f, N - 1.1f, 1.5f, EXT.y - .7f); Bx(worldRoot, mExit, .15f, 3, .15f, N - 1.1f, 1.5f, EXT.y + .7f);
        Bx(worldRoot, mExit, .15f, .15f, 1.55f, N - 1.1f, 3, EXT.y);

        var moon = new GameObject("Luna").AddComponent<Light>(); moon.transform.SetParent(worldRoot, false);
        moon.type = LightType.Directional; moon.color = new Color(.55f, .65f, .9f); moon.intensity = .8f;
        moon.transform.rotation = Quaternion.Euler(50, 30, 0); moon.cullingMask = ~(1 << VML);
        Color sky = style == 4 ? new Color(.3f, .22f, .2f) : new Color(.06f, .09f, .16f);
        cam.backgroundColor = sky; RenderSettings.fogColor = sky;

        foreach (var e in en) { Vector2 p = Free2(14); e.x = p.x; e.z = p.y; e.g.position = new Vector3(p.x, 0, p.y); }
        foreach (var k in pk) { Vector2 p = Free2(6); k.x = p.x; k.z = p.y; k.o.position = new Vector3(p.x, .35f, p.y); }
        Bfs();
    }

    void Drops()
    {
        foreach (var e in en)
        {
            if (!e.dead || !looted.Add(e)) continue;
            float r = Random.value; int slot = -1;
            if (e.o && !owned[0]) slot = 0;
            else if (r < .12f && !owned[4]) slot = 4;
            else if (r < .22f && !owned[2]) slot = 2;
            if (slot >= 0)
            {
                var t = new GameObject("Drop").transform; t.SetParent(dynRoot, false); t.position = new Vector3(e.x, .25f, e.z);
                Bx(t, mDK, .08f, .08f, slot == 4 ? .9f : .6f, 0, 0, 0); Bx(t, mWD, .09f, .14f, .16f, 0, -.04f, -.2f);
                Bx(t, mLamp, .05f, .05f, .05f, 0, .2f, 0);
                loot.Add(new Loot { t = t, slot = slot });
            }
            else if (r < .7f) MakePickup(e.x, e.z, true);
            else MakePickup(e.x, e.z, false);
        }
        for (int i = loot.Count - 1; i >= 0; i--)
        {
            var l = loot[i];
            l.t.Rotate(0, 90 * Time.deltaTime, 0);
            if (new Vector2(Px - l.t.position.x, Pz - l.t.position.z).magnitude > .9f) continue;
            owned[l.slot] = true; Say("Recogiste: " + WP[l.slot].n + " (tecla " + (l.slot + 1) + ")");
            Destroy(l.t.gameObject); loot.RemoveAt(i);
        }
    }
}
#endif // OVERLORD_PARTE