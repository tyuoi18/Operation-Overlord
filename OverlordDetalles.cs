#if OVERLORD_PARTE
using System.Collections.Generic;
using UnityEngine;

// Requiere haber aplicado antes "Overlord > Aplicar mejoras".
public partial class OperacionOverlord
{
    class Gate { public Transform t; public int x, z, d; public bool open; public float a; }
    List<Gate> gates = new List<Gate>();
    Transform lastWorld;

    // fuente 5x5: cinco filas por letra (A-Z), en base 32
    const string FONT = "EHVHHUHUHUFGGGFUHHHUVGUGVVGUGGFGJHFHHVHHV444V722ICHISIHGGGGVHRLHHHPLJHEHHHEUHUGGEHLIDUHUIHFGE1UV4444HHHHEHHHA4HHLRHHA4AHHA444V248V";

    void Letters(Cv c, string s, int y, int px, Color col)
    {
        int x = (256 - (s.Length * 6 - 1) * px) / 2;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == ' ') continue;
            char ch = s[i]; int left = x + i * 6 * px;
            if (ch == '!') { c.Rect(left + 2 * px, y, px, 3 * px, col); c.Rect(left + 2 * px, y + 4 * px, px, px, col); continue; }
            if (ch == '\u00D6' || ch == '\u00DC')
            {
                c.Rect(left + px, y - 2 * px, px, px, col); c.Rect(left + 3 * px, y - 2 * px, px, px, col);
                ch = ch == '\u00D6' ? 'O' : 'U';
            }
            for (int row = 0; row < 5; row++)
            {
                char k = FONT[(ch - 'A') * 5 + row]; int v = k <= '9' ? k - '0' : k - 'A' + 10;
                for (int b = 0; b < 5; b++)
                    if ((v & (16 >> b)) != 0) c.Rect(x + (i * 6 + b) * px, y + row * px, px, px, col);
            }
        }
    }

    static readonly bool PUERTAS = true;   // false = solo marcos, como en el HTML

    void Start()
    {
        Color paper = Hx(0xd6c697), ink = Hx(0x1d1b17), red = Hx(0x9c1c14), yellow = Hx(0xe0b520);

        var c = new Cv(256, 360).Clear(paper).Noise(2500, .08f).Rect(0, 0, 256, 80, ink);
        Letters(c, "ACHTUNG!", 28, 5, Hx(0xe8dcb4));
        Letters(c, "FEIND", 128, 7, red); Letters(c, "H\u00D6RT", 202, 7, red); Letters(c, "MIT", 274, 7, red);
        mPoster[0].mainTexture = c.Tex();

        c = new Cv(256, 360).Clear(paper).Noise(2500, .08f).Rect(0, 90, 256, 270, Hx(0x8aa0a8)).Rect(0, 90, 256, 90, Hx(0xb9a878));
        c.Line(40, 300, 120, 190, 6, red).Line(110, 320, 180, 210, 6, red).Line(190, 310, 220, 200, 6, red);
        Letters(c, "K\u00DCSTENKARTE", 40, 3, ink);
        mPoster[1].mainTexture = c.Tex();

        c = new Cv(256, 360).Clear(yellow);
        for (int i = -4; i < 8; i++) c.Line(i * 40 + 10, 0, i * 40 + 110, 360, 20, ink);
        c.Rect(16, 120, 224, 120, ink);
        Letters(c, "ZUTRITT", 145, 5, yellow); Letters(c, "VERBOTEN", 195, 5, yellow);
        mPoster[2].mainTexture = c.Tex();

        c = new Cv(256).Clear(Hx(0x7a5a30));
        for (int i = 0; i < 4; i++) c.Rect(0, i * 64 + 3, 256, 58, HSL(32, .38f, .28f + R(8) / 100f));
        c.Rect(0, 0, 24, 256, Hx(0x4a3820)).Rect(232, 0, 24, 256, Hx(0x4a3820));
        Letters(c, "MUNITION", 118, 4, Hx(0xe0d8bc));
        mCrate.mainTexture = c.Tex();

        // relieve en paredes, suelo y techo (el HTML usaba bump maps)
        foreach (var m in new[] { sCon.mt, sBrick.mt, sWood.mt, sPlas.mt, sTile.mt, mFloor, mCeil, mFw }) Bump(m);
        // luz ambiental en tres tonos, en lugar de un color plano
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.46f, .46f, .37f);
        RenderSettings.ambientEquatorColor = new Color(.36f, .35f, .28f);
        RenderSettings.ambientGroundColor = new Color(.24f, .22f, .17f);
    }

    void Bump(Material m)
    {
        var src = (Texture2D)m.mainTexture; var p = src.GetPixels(); int w = src.width, h = src.height;
        var o = new Color[p.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float dx = p[y * w + (x + w - 1) % w].grayscale - p[y * w + (x + 1) % w].grayscale;
                float dy = p[(y + h - 1) % h * w + x].grayscale - p[(y + 1) % h * w + x].grayscale;
                var n = new Vector3(dx * 2, dy * 2, 1).normalized * .5f;
                o[y * w + x] = new Color(n.x + .5f, n.y + .5f, n.z + .5f, 1);
            }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true); t.SetPixels(o); t.Apply();
        m.SetTexture("_BumpMap", t); m.EnableKeyword("_NORMALMAP");
    }

    void LateUpdate()
    {
        if (!ok) return;
        if (sTxt != null && sTxt.font == null)
        {
            sTxt.font = Font.CreateDynamicFontFromOSFont("Courier New", 16);
            sBtn.font = Font.CreateDynamicFontFromOSFont("Impact", 22);
        }
        if (worldRoot != lastWorld)
        {
            lastWorld = worldRoot; gates.Clear(); if (PUERTAS) BuildGates(); FixPosters();
            foreach (var mf in worldRoot.GetComponentsInChildren<MeshFilter>())
                if (mf.name == "Geo") mf.sharedMesh.RecalculateTangents();
        }
        Guion();
        if (state != St.Play) return;
        Sigilo(); Vida(); Guerra(); Recordar();
        foreach (var g in gates)
        {
            if (!g.open)
            {
                float x = g.x + .5f, z = g.z + .5f;
                g.open = new Vector2(Px - x, Pz - z).magnitude < 2.2f;
                foreach (var e in en)
                    if (!e.dead && e.st && new Vector2(e.x - x, e.z - z).magnitude < 1.8f) g.open = true;
                if (g.open) Sfx3D(new Vector3(x, 1.5f, z), .6f, 350);
            }
            else if (g.a < 1)
            {
                g.a = Mathf.MoveTowards(g.a, 1, Time.deltaTime * 1.8f);
                g.t.position = new Vector3(g.x + .5f, g.a * 2.4f, g.z + .5f);
                if (g.a > .6f) Block(g, 0);
            }
        }
    }

    void Block(Gate g, int value)
    {
        for (int k = -1; k <= 1; k++) mp[g.z + (g.d == 0 ? k : 0), g.x + (g.d == 1 ? k : 0)] = value;
    }

    // una puerta va donde un pasillo de 3 casillas se abre a una sala
    void BuildGates()
    {
        gates.Clear();
        for (int z = 2; z < N - 2; z++)
            for (int x = 2; x < N - 2; x++)
                for (int d = 0; d < 2; d++)
                {
                    int sx0 = d, sz0 = 1 - d;   // eje a lo ancho de la puerta
                    int ax = 1 - d, az = d;     // eje del pasillo
                    bool narrow = true, widens = false;
                    for (int k = -1; k <= 1; k++) narrow &= mp[z + sz0 * k, x + sx0 * k] != 1;
                    for (int s = -2; s <= 2; s += 4)
                    {
                        narrow &= mp[z + sz0 * s, x + sx0 * s] == 1;
                        for (int f = -1; f <= 1; f += 2) widens |= mp[z + sz0 * s + az * f, x + sx0 * s + ax * f] != 1;
                    }
                    if (narrow && widens) AddGate(x, z, d);
                }
        foreach (var g in gates) Block(g, 9);
    }

    void AddGate(int x, int z, int d)
    {
        var t = new GameObject("Puerta").transform; t.SetParent(worldRoot, false);
        Bx(t, mWD, .8f, 2.5f, 3f, 0, 1.25f, 0);
        foreach (float h in new[] { .45f, 1.95f }) Bx(t, mSTL, .86f, .16f, 3f, 0, h, 0);
        for (int k = -2; k <= 2; k++) Bx(t, mDK, .82f, 2.5f, .03f, 0, 1.25f, k * .5f);
        Bx(t, sBuck, .94f, .12f, .12f, 0, 1.15f, 1.1f);
        var col = t.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 1.25f, 0); col.size = new Vector3(.8f, 2.5f, 3);
        t.position = new Vector3(x + .5f, 0, z + .5f); t.rotation = Quaternion.Euler(0, d * 90, 0);
        gates.Add(new Gate { t = t, x = x, z = z, d = d });
    }

    // evita que el texto salga en espejo según hacia dónde mire la pared
    void FixPosters()
    {
        foreach (var mf in worldRoot.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (System.Array.IndexOf(mPoster, mr.sharedMaterial) < 0) continue;
            var m = mf.sharedMesh; var v = m.vertices; var n = m.normals; var uv = m.uv;
            for (int i = 0; i + 3 < v.Length; i += 4)
            {
                if (n[i].y > .5f) continue;
                Vector3 center = (v[i] + v[i + 1] + v[i + 2] + v[i + 3]) / 4, right = Vector3.Cross(Vector3.up, -n[i]);
                for (int j = i; j < i + 4; j++)
                    uv[j] = new Vector2(Vector3.Dot(v[j] - center, right) > 0 ? 1 : 0, v[j].y > center.y ? 1 : 0);
            }
            for (int i = 0; i < v.Length; i++) if (n[i].y < .5f) v[i] += n[i] * .012f;   // evita parpadeo con la moldura
            m.uv = uv; m.vertices = v;
        }
    }
}
#endif // OVERLORD_PARTE
