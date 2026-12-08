// =============================================================================
//  OPERACIÓN OVERLORD 3D  —  Unity 2019.4.40f1 (Built-in Render Pipeline)
//  Script ÚNICO y autocontenido: sin prefabs, sin texturas, sin sonidos externos.
//
//  USO:
//   1) Copia este archivo a Assets/ (cualquier carpeta).
//   2) Abre CUALQUIER escena (incluso la vacía por defecto) y pulsa Play.
//      El script se instala solo con [RuntimeInitializeOnLoadMethod]; desactiva
//      la cámara y luces que haya en la escena y crea todo lo necesario.
//      (Opcional: también puedes añadirlo manualmente a un GameObject vacío.)
//
//  CONTROLES (iguales a la versión web):
//   WASD mover · SHIFT correr · CLIC IZQ disparar (o ESPACIO) · CLIC DER apuntar
//   R recargar · 1 / 2 cambiar de arma (Thompson / Garand) · Flechas giran
//   ESC libera el ratón (haz clic para volver a capturarlo)
//
//  NOTAS:
//   - Usa el input antiguo (Input Manager) -> Edit > Project Settings > Player >
//     Active Input Handling = "Input Manager (Old)" o "Both" (por defecto en 2019.4).
//   - Usa la capa 9 para el modelo del arma (cámara superpuesta). Si la usas en
//     otra cosa, cambia la constante VML.
//   - Sensibilidad del ratón: constante MOUSE_SENS.
//   - Para compilar un build, añade "Standard" y "Sprites/Default" en
//     Project Settings > Graphics > Always Included Shaders.
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public partial class OperacionOverlord : MonoBehaviour
{
    // ------------------------------------------------------------------ bootstrap
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindObjectOfType<OperacionOverlord>() == null)
            new GameObject("OperacionOverlord").AddComponent<OperacionOverlord>();
    }

    // ------------------------------------------------------------------ constantes
    const float PI = Mathf.PI;
    const float RD = Mathf.Rad2Deg;
    const float MOUSE_SENS = 0.022f;   // radianes por unidad de eje (≈ 0.0022 rad/píxel)
    const int VML = 9;                 // capa del viewmodel
    static readonly int[] DX = { 1, -1, 0, 0 };
    static readonly int[] DZ = { 0, 0, 1, -1 };

    enum St { Menu, Load, Play, Dead, Win }

    class WeaponDef
    {
        public string n; public int mx; public float rate, dmg; public bool auto;
        public float sp, rl, rec, snd, ay, az;
        public WeaponDef(string n, int mx, float rate, float dmg, bool auto, float sp, float rl, float rec, float snd, float ay, float az)
        { this.n = n; this.mx = mx; this.rate = rate; this.dmg = dmg; this.auto = auto; this.sp = sp; this.rl = rl; this.rec = rec; this.snd = snd; this.ay = ay; this.az = az; }
    }
    static readonly WeaponDef[] WP = {
        new WeaponDef("THOMPSON M1A1", 30, .095f, 22, true,  .03f,  1.3f, 1f,   1800f, -.055f, -.1f),
        new WeaponDef("M1 GARAND",      8, .42f,  70, false, .008f, 1.6f, 1.8f, 1100f, -.085f, -.05f),
new WeaponDef("M1897 TRENCH", 6, .8f, 16, false, .085f, 2.2f, 2.5f, 600f, -.07f, -.05f),
new WeaponDef("BAR M1918", 20, .13f, 34, true, .022f, 2.2f, 1.5f, 900f, -.085f, -.05f),
new WeaponDef("SPRINGFIELD M1903", 5, 1.1f, 130, false, .002f, 2.4f, 2.6f, 800f, -.085f, -.05f)
    };

    class Sector
    {
        public string n, tip; public int gc, gr; public int[] pool; public Color fog;
        public Sector(string n, int gc, int gr, int[] pool, Color fog, string tip) { this.n = n; this.gc = gc; this.gr = gr; this.pool = pool; this.fog = fog; this.tip = tip; }
    }
    static readonly Sector[] SEC = {
        new Sector("BÚNKER COSTERO",3,2,new[]{5,1,2},Hx(0x0b0e12),"Los carteles no mienten: el enemigo escucha. Cada disparo alerta a los guardias cercanos."),
        new Sector("GALERÍAS INTERIORES",3,3,new[]{1,4,2,1},Hx(0x0e0c09),"Los botiquines aparecen en las enfermerías; la munición, en los depósitos."),
        new Sector("DEPÓSITO DE MUNICIONES",4,3,new[]{2,2,5,1},Hx(0x0b0e0a),"Apunta con clic derecho: gana precisión y zoom, pero te mueves más despacio."),
        new Sector("PUESTO DE MANDO",4,3,new[]{1,4,2,1},Hx(0x100d09),"Los oficiales aguantan más. Apunta a la cabeza.")
    };

    class Surf { public Material mt; public float rx, ry; public Surf(Material m, float rx, float ry) { mt = m; this.rx = rx; this.ry = ry; } }
    class Room { public int i, j, w, h, cx, cy, x0, x1, y0, y1, t; public bool last; }
    class Door { public int x, z, d; }
    class Enemy
    {
        public float x, z, hp, t, fall, fl, ph, yd; public bool o, st, dead, flashOn;
        public Transform g, lL, lR, aL, aR; public Renderer[] rends;
    }
    class Pickup { public float x, z; public bool ammo; public Transform o; }

    // ------------------------------------------------------------------ helpers estáticos
    static int R(int n) { return Random.Range(0, n); }
    static float RF(float a, float b) { return Random.Range(a, b); }
    static float Sgn(float v) { return v > 0 ? 1f : (v < 0 ? -1f : 0f); }
    static Color Hx(int hex) { return new Color32((byte)((hex >> 16) & 255), (byte)((hex >> 8) & 255), (byte)(hex & 255), 255); }
    static Color HSL(float h, float s, float l)
    {
        float c = (1 - Mathf.Abs(2 * l - 1)) * s, hp = h / 60f, x = c * (1 - Mathf.Abs(hp % 2 - 1)), r = 0, g = 0, b = 0;
        if (hp < 1) { r = c; g = x; } else if (hp < 2) { r = x; g = c; } else if (hp < 3) { g = c; b = x; }
        else if (hp < 4) { g = x; b = c; } else if (hp < 5) { r = x; b = c; } else { r = c; b = x; }
        float m0 = l - c / 2; return new Color(r + m0, g + m0, b + m0, 1);
    }

    // ------------------------------------------------------------------ "canvas" para texturas procedurales
    class Cv
    {
        int w, h; Color[] p;
        public Cv(int ww, int hh) { w = ww; h = hh; p = new Color[w * h]; }
        public Cv(int s) : this(s, s) { }
        public Cv Clear(Color c) { for (int i = 0; i < p.Length; i++) p[i] = c; return this; }
        public Cv Rect(float x, float y, float rw, float rh, Color c)
        {
            int x0 = Mathf.Max(0, (int)x), x1 = Mathf.Min(w, (int)(x + rw)), y0 = Mathf.Max(0, (int)y), y1 = Mathf.Min(h, (int)(y + rh));
            for (int yy = y0; yy < y1; yy++)
                for (int xx = x0; xx < x1; xx++)
                {
                    int i = (h - 1 - yy) * w + xx;
                    p[i] = c.a >= .999f ? c : Color.Lerp(p[i], new Color(c.r, c.g, c.b, 1), c.a);
                }
            return this;
        }
        public Cv Noise(int n, float a)
        {
            for (int i = 0; i < n; i++) { float v = Random.value; Rect(R(w), R(h), R(3) + 1, R(3) + 1, new Color(v, v, v, a)); }
            return this;
        }
        public Cv Line(float x0, float y0, float x1, float y1, float th, Color c)
        {
            int n = (int)Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 1;
            for (int i = 0; i <= n; i++) { float t = i / (float)n; Rect(Mathf.Lerp(x0, x1, t) - th / 2, Mathf.Lerp(y0, y1, t) - th / 2, th, th, c); }
            return this;
        }
        public Texture2D Tex()
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            t.SetPixels(p); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Bilinear; t.anisoLevel = 4; t.Apply(true);
            return t;
        }
    }

    // ------------------------------------------------------------------ constructor de mallas combinadas
    class MB
    {
        public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) < 0) { Vector3 tp = b; b = d; d = tp; Vector2 tu = ub; ub = ud; ud = tu; }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            n.Add(nrm); n.Add(nrm); n.Add(nrm); n.Add(nrm);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm)
        { Quad(a, b, c, d, nrm, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1)); }
        public void Box(Vector3 c, Vector3 s)
        {
            Vector3 h = s * .5f;
            Vector3 p000 = c + new Vector3(-h.x, -h.y, -h.z), p100 = c + new Vector3(h.x, -h.y, -h.z), p110 = c + new Vector3(h.x, h.y, -h.z), p010 = c + new Vector3(-h.x, h.y, -h.z);
            Vector3 p001 = c + new Vector3(-h.x, -h.y, h.z), p101 = c + new Vector3(h.x, -h.y, h.z), p111 = c + new Vector3(h.x, h.y, h.z), p011 = c + new Vector3(-h.x, h.y, h.z);
            Quad(p100, p110, p111, p101, Vector3.right);
            Quad(p000, p010, p011, p001, Vector3.left);
            Quad(p010, p110, p111, p011, Vector3.up);
            Quad(p000, p100, p101, p001, Vector3.down);
            Quad(p001, p101, p111, p011, Vector3.forward);
            Quad(p000, p100, p110, p010, Vector3.back);
        }
        public Mesh Build()
        {
            var ms = new Mesh(); ms.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            ms.SetVertices(v); ms.SetNormals(n); ms.SetUVs(0, uv); ms.SetTriangles(t, 0); ms.RecalculateBounds();
            return ms;
        }
    }

    // ------------------------------------------------------------------ estado
    bool ok;
    St state = St.Menu;
    int[,] mp; int N; int[,] fd; bool[,] seen;
    float Px = 1.5f, Pz = 1.5f, yaw = PI / 2, pit = 0;
    int hp = 100, mag = 30, res = 90, lv = 1, kills = 0, wp = 0;
    float fireT, rec, hurt, hitT, bob, rel, sw, bfsT, TT, msgT, flT, trT, sx, sy, ads;
    bool held, adsOn; Color hitCol = Color.red;
    int[,] AMM = { { 30, 90 }, { 8, 40 } };
    List<Enemy> en = new List<Enemy>(); List<Pickup> pk = new List<Pickup>();
    List<Vector3> lampPos = new List<Vector3>(); List<Object> garbage = new List<Object>();
    Vector2 EXT; string msg = "";
    // carga
    float ldP, ldWait; bool ldGen, ldPaused, ldReady;
    // tarjeta
    string cardT = "", cardX = ""; string cardB = ""; System.Action cardAct; System.Action pending;

    // escena
    Transform worldRoot, dynRoot, camT, vmRoot; Camera cam, wcam;
    Transform[] GN = new Transform[5]; Transform[] FLS = new Transform[5];
    Light plLight, mfLight; Light[] lampL = new Light[4];
    LineRenderer trLine; Material trMat;
    AudioSource aud; Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    // materiales / mallas
    Shader stdSh, spriteSh;
    Dictionary<PrimitiveType, Mesh> pm = new Dictionary<PrimitiveType, Mesh>();
    Surf sCon, sBrick, sWood, sPlas, sTile; Surf[] TLo, TUp; bool[] TFw;
    Material mFloor, mCeil, mFw, mCrate, mTrim, mFrame, mLamp, mExit, mOlive, mSTL, mDK, mWD, mSKN, mSLV, mFlash;
    Material sU, sH, sS, sB, sK, sBuck; Material[] mPoster = new Material[3];
    Texture2D tFlash, tVig, tDark, tRed; Texture2D mmTex; Color32[] mmBuf = new Color32[168 * 168];
    MaterialPropertyBlock mpbOn, mpbOff;

    // ================================================================== INIT
    void Awake()
    {
        foreach (var c in FindObjectsOfType<Camera>()) c.gameObject.SetActive(false);
        foreach (var l in FindObjectsOfType<Light>()) l.gameObject.SetActive(false);
        Init();
        Gen();
        Show("OPERACIÓN OVERLORD",
            "Sargento: la playa es nuestra, pero el búnker costero sigue activo. Abra paso por sus galerías hasta la puerta verde de cada sector. Cada galería es más grande y estará mejor defendida.\n\nBuena suerte.",
            "Desembarcar", NewGame);
        ExtraInit(); ok = true;
    }

    void Init()
    {
        // shaders (se roba el shader por defecto de las primitivas: siempre está incluido)
        foreach (PrimitiveType t in new[] { PrimitiveType.Cube, PrimitiveType.Cylinder, PrimitiveType.Sphere, PrimitiveType.Quad })
        {
            var tmp = GameObject.CreatePrimitive(t);
            pm[t] = tmp.GetComponent<MeshFilter>().sharedMesh;
            if (stdSh == null) stdSh = tmp.GetComponent<Renderer>().sharedMaterial.shader;
            DestroyImmediate(tmp);
        }
        spriteSh = Shader.Find("Sprites/Default"); if (spriteSh == null) spriteSh = stdSh;
        mpbOn = new MaterialPropertyBlock(); mpbOn.SetColor("_EmissionColor", new Color(.67f, .09f, .06f));
        mpbOff = new MaterialPropertyBlock(); mpbOff.SetColor("_EmissionColor", Color.black);

        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .058f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.26f, .26f, .21f);

        // cámaras
        var cg = new GameObject("MainCam"); camT = cg.transform;
        cam = cg.AddComponent<Camera>(); cam.nearClipPlane = .05f; cam.farClipPlane = 60; cam.fieldOfView = 72;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.cullingMask = ~(1 << VML); cg.AddComponent<AudioListener>();
        var wg = new GameObject("WeaponCam"); wg.transform.SetParent(camT, false);
        wcam = wg.AddComponent<Camera>(); wcam.nearClipPlane = .01f; wcam.farClipPlane = 6; wcam.fieldOfView = 48;
        wcam.clearFlags = CameraClearFlags.Depth; wcam.cullingMask = 1 << VML; wcam.depth = cam.depth + 1;

        // luces
        var pg = new GameObject("PlayerLight"); pg.transform.SetParent(camT, false); pg.transform.localPosition = new Vector3(0, .2f, 0);
        plLight = pg.AddComponent<Light>(); plLight.type = LightType.Point; plLight.color = Hx(0xffd9a0); plLight.range = 13; plLight.intensity = 1.3f; plLight.cullingMask = ~(1 << VML);
        for (int i = 0; i < 4; i++)
        {
            var lg = new GameObject("Lamp" + i); var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = Hx(0xffc27a); l.range = 10; l.intensity = 1.5f; l.cullingMask = ~(1 << VML); lampL[i] = l;
        }
        var mg = new GameObject("MuzzleLight"); mfLight = mg.AddComponent<Light>(); mfLight.type = LightType.Point; mfLight.color = Hx(0xffb050); mfLight.range = 9; mfLight.intensity = 0;
        var dg = new GameObject("VMLight"); dg.transform.SetParent(wg.transform, false); dg.transform.localRotation = Quaternion.LookRotation(new Vector3(-.4f, -.8f, .5f));
        var dl = dg.AddComponent<Light>(); dl.type = LightType.Directional; dl.color = Hx(0xfff0d0); dl.intensity = 1.1f; dl.cullingMask = 1 << VML;

        // audio
        aud = cg.AddComponent<AudioSource>(); aud.playOnAwake = false; aud.spatialBlend = 0;

        BuildAssets();
        BuildGuns();

        // tracer
        var tg = new GameObject("Tracer"); trLine = tg.AddComponent<LineRenderer>(); trLine.positionCount = 2; trLine.startWidth = trLine.endWidth = .012f;
        trMat = new Material(spriteSh); trLine.sharedMaterial = trMat; trLine.useWorldSpace = true; trLine.enabled = false;
        trLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        mmTex = new Texture2D(168, 168, TextureFormat.RGBA32, false); mmTex.filterMode = FilterMode.Bilinear;
    }

    // ------------------------------------------------------------------ materiales y texturas
    Material MatTex(Texture2D t, float gloss) { var m = new Material(stdSh); m.mainTexture = t; m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0); return m; }
    Material MatC(Color c, float rough, float metal) { var m = new Material(stdSh); m.color = c; m.SetFloat("_Glossiness", 1 - rough); m.SetFloat("_Metallic", metal * .4f); return m; }
    Material MatEm(Color c, Color em) { var m = MatC(c, .8f, 0); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", em); return m; }
    Material MatSprite(Texture2D t, Color c) { var m = new Material(spriteSh); if (t != null) m.mainTexture = t; m.color = c; return m; }

    void BuildAssets()
    {
        // concreto
        var c = new Cv(256).Clear(Hx(0x8d8c82)).Noise(7000, .09f);
        Color fr = Hx(0x4c4b44); c.Rect(0, 0, 256, 5, fr).Rect(0, 251, 256, 5, fr).Rect(0, 0, 5, 256, fr).Rect(251, 0, 5, 256, fr).Rect(126, 0, 5, 256, fr);
        for (int i = 0; i < 5; i++) { int x = R(256); float wd = RF(6, 20); for (int yy = 0; yy < 256; yy++) c.Rect(x, yy, wd, 1, new Color(.12f, .09f, .04f, .3f * (1 - yy / 256f))); }
        sCon = new Surf(MatTex(c.Tex(), .08f), 1, 1.6f);
        // ladrillo
        c = new Cv(256).Clear(Hx(0x3d312b));
        for (int r = 0; r < 16; r++) for (int x = -32; x < 256; x += 32) c.Rect(x + (r % 2) * 16 + 2, r * 16 + 2, 28, 12, HSL(10, .35f + R(15) / 100f, .27f + R(12) / 100f));
        c.Noise(3000, .07f); sBrick = new Surf(MatTex(c.Tex(), .05f), 2, 3);
        // madera
        c = new Cv(256);
        for (int i = 0; i < 8; i++) c.Rect(i * 32, 0, 30, 256, HSL(30, .38f, .24f + R(10) / 100f));
        c.Rect(0, 40, 256, 14, Hx(0x2a2014)).Rect(0, 200, 256, 14, Hx(0x2a2014)).Noise(3000, .06f);
        sWood = new Surf(MatTex(c.Tex(), .1f), 1, 1.6f);
        // yeso
        c = new Cv(256).Clear(Hx(0xb8ad8b)).Noise(5000, .07f);
        for (int i = 0; i < 7; i++) c.Rect(R(256), R(256), RF(10, 40), RF(20, 70), new Color(.31f, .24f, .1f, .1f));
        { float cx = R(256); for (int i = 0; i < 8; i++) { float nx = cx + RF(-14, 14); c.Line(cx, i * 32, nx, i * 32 + 32, 2, new Color(.24f, .18f, .08f, .35f)); cx = nx; } }
        sPlas = new Surf(MatTex(c.Tex(), .05f), 1, 1.6f);
        // azulejo
        c = new Cv(256).Clear(Hx(0xd9d7c9));
        for (int i = 0; i <= 256; i += 32) { c.Rect(i, 0, 3, 256, Hx(0x8f8e82)); c.Rect(0, i, 256, 3, Hx(0x8f8e82)); }
        c.Noise(2500, .05f); sTile = new Surf(MatTex(c.Tex(), .35f), 1, 1.6f);
        TLo = new[] { sCon, sWood, sBrick, sWood, sTile, sCon };
        TUp = new[] { sPlas, sPlas, sCon, sBrick, sPlas, sCon };
        TFw = new[] { false, true, false, true, false, false };

        // suelo
        c = new Cv(256).Clear(Hx(0x4a4638)).Noise(9000, .1f);
        for (int i = 0; i <= 256; i += 64) { c.Rect(i, 0, 4, 256, Hx(0x26241c)); c.Rect(0, i, 256, 4, Hx(0x26241c)); }
        mFloor = MatTex(c.Tex(), .05f);
        // techo
        c = new Cv(256); for (int i = 0; i < 8; i++) c.Rect(0, i * 32, 256, 30, HSL(28, .3f, .14f + R(7) / 100f)); c.Noise(2500, .05f);
        mCeil = MatTex(c.Tex(), .02f);
        // suelo de madera
        c = new Cv(256); for (int i = 0; i < 8; i++) c.Rect(0, i * 32, 256, 31, HSL(28, .34f, .26f + R(10) / 100f));
        for (int i = 0; i < 8; i++) c.Rect(R(256), i * 32, 2, 31, Hx(0x1d140a)); c.Noise(2500, .05f);
        mFw = MatTex(c.Tex(), .1f);
        // caja de munición
        c = new Cv(256).Clear(Hx(0x7a5a30));
        for (int i = 0; i < 4; i++) c.Rect(0, i * 64 + 3, 256, 58, HSL(32, .38f, .28f + R(8) / 100f));
        c.Rect(0, 0, 24, 256, Hx(0x4a3820)).Rect(232, 0, 24, 256, Hx(0x4a3820)).Rect(40, 112, 176, 40, new Color(.88f, .85f, .74f, .9f));
        for (int i = 0; i < 8; i++) c.Rect(48 + i * 20, 120, 12, 24, new Color(.2f, .16f, .08f, .9f));
        mCrate = MatTex(c.Tex(), .05f);

        // carteles
        c = new Cv(256, 360).Clear(Hx(0xd6c697)).Noise(2500, .08f).Rect(0, 0, 256, 80, Hx(0x1d1b17)).Rect(40, 26, 176, 28, Hx(0xe8dcb4));
        for (int i = 0; i < 3; i++) c.Rect(40, 110 + i * 75, 176, 50, Hx(0x9c1c14));
        mPoster[0] = MatTex(c.Tex(), .05f);
        c = new Cv(256, 360).Clear(Hx(0xd6c697)).Noise(2500, .08f).Rect(0, 90, 256, 270, Hx(0x8aa0a8)).Rect(0, 90, 256, 90, Hx(0xb9a878)).Rect(40, 36, 176, 24, Hx(0x1d1b17));
        c.Line(40, 300, 120, 190, 6, Hx(0x9c1c14)).Line(110, 320, 180, 210, 6, Hx(0x9c1c14)).Line(190, 310, 220, 200, 6, Hx(0x9c1c14));
        mPoster[1] = MatTex(c.Tex(), .05f);
        c = new Cv(256, 360).Clear(Hx(0xe0b520));
        for (int y = 0; y < 360; y++) for (int x = 0; x < 256; x++) if (((x * 3 + y) / 50) % 2 == 0) c.Rect(x, y, 1, 1, Hx(0x161612));
        c.Rect(16, 120, 224, 120, Hx(0x161612)).Rect(40, 148, 176, 26, Hx(0xe0b520)).Rect(40, 190, 176, 26, Hx(0xe0b520));
        mPoster[2] = MatTex(c.Tex(), .05f);

        // sólidos
        mTrim = MatC(Hx(0x3a2a18), .9f, 0); mFrame = MatC(Hx(0x4a3520), .8f, 0); mOlive = MatC(Hx(0x55603f), 1, 0);
        mLamp = MatEm(Hx(0xffd590), Hx(0xffb050) * 1.6f);
        mExit = MatEm(Hx(0x3dff7a), Hx(0x3dff7a) * 2f);
        mSTL = MatC(Hx(0x2a2b2a), .4f, .8f); mDK = MatC(Hx(0x131313), .6f, .3f); mWD = MatC(Hx(0x7a4f27), .7f, 0);
        mSKN = MatC(Hx(0xc89b74), .85f, 0); mSLV = MatC(Hx(0x4d5a3a), .95f, 0);
        sU = MatEm(Hx(0x5d6650), Color.black); sH = MatEm(Hx(0x4f5750), Color.black); sS = MatEm(Hx(0xc9a07c), Color.black);
        sB = MatEm(Hx(0x1a1a18), Color.black); sK = MatEm(Hx(0x2a1d12), Color.black); sBuck = MatC(Hx(0xb8a060), .4f, .6f);

        // sprites
        tFlash = new Texture2D(64, 64, TextureFormat.RGBA32, false); tFlash.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            { float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f); tFlash.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(1 - d, 1.6f))); }
        tFlash.Apply(); mFlash = MatSprite(tFlash, new Color(1f, .9f, .6f, .95f));
        tVig = new Texture2D(128, 128, TextureFormat.RGBA32, false); tVig.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
            { float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 64f; tVig.SetPixel(x, y, new Color(.6f, .03f, .03f, Mathf.Clamp01((d - .45f) / .65f) * .85f)); }
        tVig.Apply();
        tDark = new Texture2D(1, 1); tDark.SetPixel(0, 0, Hx(0x2b2a14)); tDark.Apply();
        tRed = new Texture2D(1, 1); tRed.SetPixel(0, 0, Hx(0xa3261c)); tRed.Apply();
    }

    // ------------------------------------------------------------------ primitivas sin colliders
    Transform Prim(PrimitiveType t, Transform par, Material mt, Vector3 pos, Vector3 sc)
    {
        var go = new GameObject("p"); var tr = go.transform;
        if (par != null) { tr.SetParent(par, false); go.layer = par.gameObject.layer; }
        tr.localPosition = pos; tr.localScale = sc;
        go.AddComponent<MeshFilter>().sharedMesh = pm[t];
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mt;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return tr;
    }
    Transform Bx(Transform par, Material mt, float w, float h, float d, float x, float y, float z)
    { return Prim(PrimitiveType.Cube, par, mt, new Vector3(x, y, z), new Vector3(w, h, d)); }
    Transform Cy(Transform par, Material mt, float r, float len, float x, float y, float z) // cilindro a lo largo de Z
    { var t = Prim(PrimitiveType.Cylinder, par, mt, new Vector3(x, y, z), new Vector3(r * 2, len / 2, r * 2)); t.localRotation = Quaternion.Euler(90, 0, 0); return t; }
    Transform Limb(Transform par, Material mt, Vector3 a, Vector3 b, float th)
    { var t = Prim(PrimitiveType.Cube, par, mt, (a + b) / 2, new Vector3(th, th, (b - a).magnitude)); t.localRotation = Quaternion.LookRotation(b - a); return t; }

    // ------------------------------------------------------------------ armas (viewmodel)
    void BuildGuns()
    {
        vmRoot = new GameObject("VM").transform; vmRoot.SetParent(wcam.transform, false); vmRoot.gameObject.layer = VML;
        for (int i = 0; i < 2; i++) { GN[i] = new GameObject("Gun" + i).transform; GN[i].SetParent(vmRoot, false); GN[i].gameObject.layer = VML; }
        // Thompson
        var g = GN[0];
        Bx(g, mSTL, .07f, .09f, .34f, 0, 0, .12f);
        Cy(g, mSTL, .016f, .3f, 0, .018f, .42f); Cy(g, mSTL, .026f, .18f, 0, .018f, .34f); Cy(g, mDK, .02f, .05f, 0, .018f, .58f);
        Bx(g, mWD, .035f, .1f, .04f, 0, -.085f, .27f);
        Bx(g, mWD, .04f, .12f, .05f, 0, -.1f, -.02f).localRotation = Quaternion.Euler(15, 0, 0);
        Bx(g, mWD, .05f, .08f, .3f, 0, -.02f, -.3f);
        Prim(PrimitiveType.Cylinder, g, mSTL, new Vector3(0, -.09f, .12f), new Vector3(.14f, .045f, .14f));
        Bx(g, mDK, .01f, .03f, .01f, 0, .06f, -.02f); Bx(g, mDK, .008f, .025f, .008f, 0, .05f, .52f);
        Bx(g, mSKN, .065f, .06f, .075f, 0, -.09f, .27f); Limb(g, mSLV, new Vector3(-.2f, -.3f, -.05f), new Vector3(0, -.09f, .27f), .08f);
        Bx(g, mSKN, .07f, .06f, .08f, 0, -.15f, -.03f); Limb(g, mSLV, new Vector3(.22f, -.34f, -.4f), new Vector3(0, -.15f, -.03f), .085f);
        FLS[0] = MakeFlash(g, .64f);
        // Garand
        g = GN[1];
        Bx(g, mWD, .045f, .07f, .9f, 0, -.02f, -.1f); Cy(g, mSTL, .012f, .55f, 0, .03f, .6f); Bx(g, mWD, .042f, .045f, .5f, 0, .01f, .4f);
        Bx(g, mSTL, .05f, .06f, .22f, 0, .045f, .08f);
        Bx(g, mDK, .01f, .03f, .01f, 0, .09f, -.02f); Bx(g, mDK, .008f, .025f, .008f, 0, .06f, .86f);
        Bx(g, mSKN, .06f, .055f, .07f, 0, -.03f, .38f); Limb(g, mSLV, new Vector3(-.2f, -.28f, -.1f), new Vector3(0, -.03f, .38f), .08f);
        Bx(g, mSKN, .065f, .06f, .08f, 0, -.06f, -.14f); Limb(g, mSLV, new Vector3(.22f, -.34f, -.5f), new Vector3(0, -.06f, -.14f), .085f);
        FLS[1] = MakeFlash(g, .9f);
    }
    Transform MakeFlash(Transform par, float z)
    {
        var f = new GameObject("Flash").transform; f.SetParent(par, false); f.gameObject.layer = VML; f.localPosition = new Vector3(0, .02f, z);
        for (int i = 0; i < 2; i++) { var q = Prim(PrimitiveType.Quad, f, mFlash, Vector3.zero, new Vector3(.22f, .22f, .22f)); q.localRotation = Quaternion.Euler(0, 0, i * 90 + 23); }
        f.gameObject.SetActive(false); return f;
    }

    // ================================================================== MAPA / FÍSICA SIMPLE
    bool Solid(float x, float z)
    { int ix = (int)x, iz = (int)z; if (x < 0 || z < 0 || ix >= N || iz >= N) return true; return mp[iz, ix] > 0; }
    void Mv(ref float x, ref float z, float dx, float dz, float r)
    {
        if (!Solid(x + dx + Sgn(dx) * r, z - r * .9f) && !Solid(x + dx + Sgn(dx) * r, z + r * .9f)) x += dx;
        if (!Solid(x - r * .9f, z + dz + Sgn(dz) * r) && !Solid(x + r * .9f, z + dz + Sgn(dz) * r)) z += dz;
    }
    bool Los(float x0, float z0, float x1, float z1)
    {
        int n = Mathf.CeilToInt(Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / .15f);
        for (int i = 1; i < n; i++) if (Solid(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n)) return false;
        return true;
    }
    void Bfs()
    {
        if (fd == null || fd.GetLength(0) != N) fd = new int[N, N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) fd[y, x] = 1000000000;
        var q = new List<int>(N * N); int sx0 = (int)Px, sz0 = (int)Pz; fd[sz0, sx0] = 0; q.Add(sz0 * N + sx0);
        for (int i = 0; i < q.Count; i++)
        {
            int x = q[i] % N, y = q[i] / N;
            for (int k = 0; k < 4; k++)
            {
                int X = x + DX[k], Y = y + DZ[k];
                if (X < 0 || Y < 0 || X >= N || Y >= N) continue;
                if (mp[Y, X] == 0 && fd[Y, X] > 100000000) { fd[Y, X] = fd[y, x] + 1; q.Add(Y * N + X); }
            }
        }
    }

    // ------------------------------------------------------------------ generación de sector
    static Vector3 FP(int x, int z, int d, float t, float y, float off)
    {
        if (DX[d] != 0) return new Vector3(DX[d] > 0 ? x + 1 + off : x - off, y, z + t);
        return new Vector3(x + t, y, DZ[d] > 0 ? z + 1 + off : z - off);
    }
    static void WallFace(MB mb, int x, int z, int d, float ya, float yb, float off, float rx, float ry)
    {
        mb.Quad(FP(x, z, d, 0, ya, off), FP(x, z, d, 1, ya, off), FP(x, z, d, 1, yb, off), FP(x, z, d, 0, yb, off), new Vector3(DX[d], 0, DZ[d]),
            new Vector2(0, ya / 3.2f * ry), new Vector2(rx, ya / 3.2f * ry), new Vector2(rx, yb / 3.2f * ry), new Vector2(0, yb / 3.2f * ry));
    }
    MB GetMB(Dictionary<Material, MB> d, Material m) { MB b; if (!d.TryGetValue(m, out b)) { b = new MB(); d[m] = b; } return b; }
    void Carve(int[,] zt, int x0, int y0, int x1, int y1)
    { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (mp[y, x] == 1) { mp[y, x] = 0; zt[y, x] = 0; } }

    void Gen()
    {
        foreach (var o in garbage) if (o != null) Destroy(o);
        garbage.Clear();
        if (worldRoot != null) Destroy(worldRoot.gameObject);
        if (dynRoot != null) Destroy(dynRoot.gameObject);
        worldRoot = new GameObject("World").transform; dynRoot = new GameObject("Dynamic").transform;
        var propRoot = new GameObject("Props").transform; propRoot.SetParent(worldRoot, false);
        en.Clear(); pk.Clear(); lampPos.Clear();

        Sector S = SEC[(lv - 1) % 4]; const int C = 14; int cols = S.gc, rows = S.gr, lp = (lv - 1) / 4;
        N = Mathf.Max(cols, rows) * C + 1;
        mp = new int[N, N]; var zt = new int[N, N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { mp[y, x] = 1; zt[y, x] = -1; }
        var rm = new List<Room>(); var doors = new List<Door>(); int[] SZ = { 5, 7, 9 };

        for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++)
            {
                int w = SZ[R(3)], h = SZ[R(3)], cx = i * C + 7, cy = j * C + 7;
                var r = new Room { i = i, j = j, w = w, h = h, cx = cx, cy = cy, x0 = cx - (w - 1) / 2, x1 = cx + (w - 1) / 2, y0 = cy - (h - 1) / 2, y1 = cy + (h - 1) / 2 };
                r.last = i == cols - 1 && j == rows - 1; r.t = r.last ? 3 : S.pool[(i * 2 + j * 3) % S.pool.Length];
                for (int y = r.y0; y <= r.y1; y++) for (int x = r.x0; x <= r.x1; x++) { mp[y, x] = 0; zt[y, x] = r.t; }
                rm.Add(r);
            }
        for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++)
            {
                Room a = rm[j * cols + i];
                if (i < cols - 1)
                {
                    Room b = rm[j * cols + i + 1]; Carve(zt, a.cx, a.cy - 1, b.cx, a.cy + 1);
                    doors.Add(new Door { x = a.x1 + 1, z = a.cy, d = 0 }); doors.Add(new Door { x = b.x0 - 1, z = a.cy, d = 0 });
                    lampPos.Add(new Vector3((a.x1 + b.x0) / 2f + .5f, 3, a.cy + .5f));
                }
                if (j < rows - 1 && (i == 0 || (i + j) % 2 == 1))
                {
                    Room b = rm[(j + 1) * cols + i]; Carve(zt, a.cx - 1, a.cy, a.cx + 1, b.cy);
                    doors.Add(new Door { x = a.cx, z = a.y1 + 1, d = 1 }); doors.Add(new Door { x = a.cx, z = b.y0 - 1, d = 1 });
                    lampPos.Add(new Vector3(a.cx + .5f, 3, (a.y1 + b.y0) / 2f + .5f));
                }
            }

        // ---- paredes: el material depende de la sala que miran (malla combinada, sólo caras visibles)
        var mbs = new Dictionary<Material, MB>();
        for (int y = 1; y < N - 1; y++) for (int x = 1; x < N - 1; x++)
            {
                if (mp[y, x] != 1) continue;
                int t = -1, f = -1;
                for (int d = 0; d < 4; d++) if (mp[y + DZ[d], x + DX[d]] != 1) { t = Mathf.Max(t, zt[y + DZ[d], x + DX[d]]); if (f < 0) f = d; }
                if (t < 0) continue;
                Surf lo = TLo[t], up = TUp[t];
                for (int d = 0; d < 4; d++)
                {
                    if (mp[y + DZ[d], x + DX[d]] == 1) continue;
                    WallFace(GetMB(mbs, lo.mt), x, y, d, 0, 1.1f, 0, lo.rx, lo.ry);
                    WallFace(GetMB(mbs, up.mt), x, y, d, 1.1f, 3.2f, 0, up.rx, up.ry);
                    WallFace(GetMB(mbs, mTrim), x, y, d, 1.06f, 1.14f, .015f, 1, 1);
                }
                if (t != 2 && (x * 3 + y * 5) % 11 == 0)
                {
                    Vector3 cc = new Vector3(x + .5f + DX[f] * .515f, 1.6f, y + .5f + DZ[f] * .515f), tg = DZ[f] != 0 ? Vector3.right : Vector3.forward, upv = Vector3.up * .56f;
                    GetMB(mbs, mPoster[(x + y) % 3]).Quad(cc - tg * .4f - upv, cc + tg * .4f - upv, cc + tg * .4f + upv, cc - tg * .4f + upv, new Vector3(DX[f], 0, DZ[f]));
                }
            }
        // suelo, techo, parquet
        Vector3 nUp = Vector3.up;
        GetMB(mbs, mFloor).Quad(new Vector3(0, 0, 0), new Vector3(N, 0, 0), new Vector3(N, 0, N), new Vector3(0, 0, N), nUp, new Vector2(0, 0), new Vector2(N, 0), new Vector2(N, N), new Vector2(0, N));
        GetMB(mbs, mCeil).Quad(new Vector3(0, 3.2f, 0), new Vector3(N, 3.2f, 0), new Vector3(N, 3.2f, N), new Vector3(0, 3.2f, N), Vector3.down, new Vector2(0, 0), new Vector2(N / 2f, 0), new Vector2(N / 2f, N / 2f), new Vector2(0, N / 2f));
        foreach (var r in rm) if (TFw[r.t])
                GetMB(mbs, mFw).Quad(new Vector3(r.x0, .01f, r.y0), new Vector3(r.x1 + 1, .01f, r.y0), new Vector3(r.x1 + 1, .01f, r.y1 + 1), new Vector3(r.x0, .01f, r.y1 + 1), nUp,
                    new Vector2(0, 0), new Vector2(r.w, 0), new Vector2(r.w, r.h), new Vector2(0, r.h));
        // vigas del techo
        for (int y = 1; y < N - 1; y++) for (int x = 4; x < N - 1; x += 4) if (mp[y, x] != 1) GetMB(mbs, mTrim).Box(new Vector3(x + .5f, 3.07f, y + .5f), new Vector3(.24f, .26f, 1));
        // marcos de puerta
        foreach (var d in doors)
        {
            var fb = GetMB(mbs, mFrame);
            if (d.d == 0) { fb.Box(new Vector3(d.x + .5f, 2.83f, d.z + .5f), new Vector3(.55f, .75f, 3.1f)); fb.Box(new Vector3(d.x + .5f, 1.25f, d.z - 1), new Vector3(.3f, 2.5f, .3f)); fb.Box(new Vector3(d.x + .5f, 1.25f, d.z + 2), new Vector3(.3f, 2.5f, .3f)); }
            else { fb.Box(new Vector3(d.x + .5f, 2.83f, d.z + .5f), new Vector3(3.1f, .75f, .55f)); fb.Box(new Vector3(d.x - 1, 1.25f, d.z + .5f), new Vector3(.3f, 2.5f, .3f)); fb.Box(new Vector3(d.x + 2, 1.25f, d.z + .5f), new Vector3(.3f, 2.5f, .3f)); }
        }

        // ---- mobiliario
        string[][] kinds = { null, new[] { "bunk" }, new[] { "crate", "barrel", "crate" }, new[] { "crate" }, new[] { "med" }, new[] { "sand", "barrel" } };
        foreach (var r in rm)
        {
            string[] K = kinds[r.t]; int n = 0; lampPos.Add(new Vector3(r.cx + .5f, 3, r.cy + .5f));
            if (r.w >= 9) { lampPos.Add(new Vector3(r.cx - 2.5f, 3, r.cy + .5f)); lampPos.Add(new Vector3(r.cx + 3.5f, 3, r.cy + .5f)); }
            for (int y = r.y0; y <= r.y1; y++) for (int x = r.x0; x <= r.x1; x++)
                {
                    bool e = x == r.x0 || x == r.x1, f = y == r.y0 || y == r.y1; if (!e && !f) continue;
                    if ((e && Mathf.Abs(y - r.cy) <= 1) || (f && Mathf.Abs(x - r.cx) <= 1)) continue;
                    if (r.t == 1 && !e) continue; if ((x + y) % 3 != 0) continue;
                    mp[y, x] = 9; Prop(propRoot, K[n++ % K.Length], x, y); Cover(x, y, 1f);
                }
            if (r.t == 3)
            {
                for (int k = -1; k <= 1; k++) mp[r.cy, r.cx + k] = 9;
                Bx(propRoot, mWD, 2.9f, .8f, .9f, r.cx + .5f, .4f, r.cy + .5f); for (int q = -1; q <= 1; q++) Cover(r.cx + q, r.cy, .8f);
                GetMB(mbs, mPoster[1]).Quad(new Vector3(r.cx + .5f - 1.2f, .81f, r.cy + .5f - .375f), new Vector3(r.cx + .5f + 1.2f, .81f, r.cy + .5f - .375f), new Vector3(r.cx + .5f + 1.2f, .81f, r.cy + .5f + .375f), new Vector3(r.cx + .5f - 1.2f, .81f, r.cy + .5f + .375f), nUp);
            }
        }
        // lámparas (geometría)
        foreach (var lpz in lampPos)
        {
            Cy(propRoot, mDK, .012f, .35f, lpz.x, 3f, lpz.z).localRotation = Quaternion.identity;
            Prim(PrimitiveType.Cylinder, propRoot, mDK, new Vector3(lpz.x, 2.86f, lpz.z), new Vector3(.4f, .03f, .4f));
            Prim(PrimitiveType.Sphere, propRoot, mLamp, new Vector3(lpz.x, 2.8f, lpz.z), new Vector3(.12f, .12f, .12f));
        }

        // ---- enemigos y objetos
        for (int k = 1; k < rm.Count; k++)
        {
            Room r = rm[k]; var q = new List<Vector2>();
            for (int y = r.y0 + 1; y < r.y1; y++) for (int x = r.x0 + 1; x < r.x1; x++) if (mp[y, x] == 0) q.Add(new Vector2(x + .5f, y + .5f));
            if (q.Count == 0) continue;
            int n = 1 + (lv > 1 ? 1 : 0) + lp + (r.last ? 2 : 0) + (r.w * r.h > 60 ? 1 : 0);
            for (int i = 0; i < n; i++) { Vector2 p = q[R(q.Count)]; Spawn(p.x, p.y, (r.last && i < 2) || R(4) == 0); }
            Vector2 a = q[R(q.Count)]; MakePickup(a.x, a.y, r.t != 4);
            if (r.t == 4 || r.t == 2 || R(3) == 0) { a = q[R(q.Count)]; MakePickup(a.x, a.y, r.t == 2); }
        }

        // ---- salida
        Room E = rm[rm.Count - 1]; EXT = new Vector2(E.x1 + .5f, E.cy + .5f); float ax = E.x1 + .92f;
        var xb = GetMB(mbs, mExit);
        xb.Box(new Vector3(ax, 1.5f, EXT.y - .6f), new Vector3(.15f, 3, .15f)); xb.Box(new Vector3(ax, 1.5f, EXT.y + .6f), new Vector3(.15f, 3, .15f)); xb.Box(new Vector3(ax, 2.9f, EXT.y), new Vector3(.15f, .15f, 1.3f));
        var gm = MatSprite(null, new Color(.24f, 1f, .48f, .28f)); garbage.Add(gm);
        var gl = Prim(PrimitiveType.Quad, worldRoot, gm, new Vector3(ax, 1.5f, EXT.y), new Vector3(1.1f, 2.8f, 1)); gl.localRotation = Quaternion.Euler(0, 90, 0);
        var exL = new GameObject("ExitLight"); exL.transform.SetParent(worldRoot, false); exL.transform.position = new Vector3(ax - .8f, 1.8f, EXT.y);
        var el = exL.AddComponent<Light>(); el.type = LightType.Point; el.color = Hx(0x3dff7a); el.range = 9; el.intensity = 1.6f; el.cullingMask = ~(1 << VML);

        // ---- construir mallas combinadas
        foreach (var kv in mbs)
        {
            var ms = kv.Value.Build(); garbage.Add(ms);
            var go = new GameObject("Geo"); go.transform.SetParent(worldRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = ms; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = kv.Key;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; go.AddComponent<MeshCollider>().sharedMesh = ms;
        }
        try { StaticBatchingUtility.Combine(propRoot.gameObject); } catch (System.Exception) { }

        // ---- jugador
        Room s0 = rm[0]; Px = s0.cx + .5f; Pz = s0.cy + .5f; yaw = PI / 2; pit = 0;
        seen = new bool[N, N]; Bfs();
        RenderSettings.fogColor = S.fog; cam.backgroundColor = S.fog;
    }

    void Prop(Transform par, string k, int x, int y)
    {
        var g = new GameObject("prop").transform; g.SetParent(par, false); g.position = new Vector3(x + .5f, 0, y + .5f);
        if (k == "crate") { Bx(g, mCrate, .9f, .9f, .9f, 0, .45f, 0); if (R(2) == 0) Bx(g, mCrate, .7f, .7f, .7f, .05f, 1.25f, 0); g.rotation = Quaternion.Euler(0, RF(-.3f, .3f) * RD, 0); }
        else if (k == "barrel")
        {
            Prim(PrimitiveType.Cylinder, g, GetBarrelMat(), new Vector3(0, .5f, 0), new Vector3(.64f, .5f, .64f));
            Prim(PrimitiveType.Cylinder, g, GetRingMat(), new Vector3(0, .7f, 0), new Vector3(.66f, .04f, .66f));
        }
        else if (k == "sand")
        {
            var sm = GetSandMat();
            for (int r = 0; r < 3; r++) for (int j = 0; j < 3 - r; j++) Prim(PrimitiveType.Sphere, g, sm, new Vector3(-.4f + j * .4f + r * .2f, .16f + r * .3f, 0), new Vector3(.4f, .17f, .26f));
            g.rotation = Quaternion.Euler(0, 90 * R(2), 0);
        }
        else if (k == "bunk")
        {
            for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) Bx(g, mFrame, .07f, 1.5f, .07f, a * .42f, .75f, b * .42f);
            foreach (float hh in new[] { .4f, 1.1f }) { Bx(g, mFrame, .88f, .08f, .88f, 0, hh, 0); Bx(g, mOlive, .8f, .1f, .8f, 0, hh + .08f, 0); }
        }
        else { Bx(g, GetBedMat(), .85f, .4f, .9f, 0, .35f, 0); Bx(g, GetSheetMat(), .8f, .1f, .85f, 0, .58f, 0); Bx(g, GetPillowMat(), .82f, .12f, .5f, 0, .62f, .2f); }
    }
    Material mBarrel, mRing, mSand, mBed, mSheet, mPillow;
    Material GetBarrelMat() { if (mBarrel == null) mBarrel = MatC(Hx(0x3b4a2c), .5f, .5f); return mBarrel; }
    Material GetRingMat() { if (mRing == null) mRing = MatC(Hx(0xb3261e), .5f, .4f); return mRing; }
    Material GetSandMat() { if (mSand == null) mSand = MatC(Hx(0x8b7a50), 1, 0); return mSand; }
    Material GetBedMat() { if (mBed == null) mBed = MatC(Hx(0xd8d6c8), .7f, 0); return mBed; }
    Material GetSheetMat() { if (mSheet == null) mSheet = MatC(Hx(0xe6e2d2), .9f, 0); return mSheet; }
    Material GetPillowMat() { if (mPillow == null) mPillow = MatC(Hx(0x8a9a78), 1, 0); return mPillow; }

    // ------------------------------------------------------------------ enemigos / objetos
    void Spawn(float x, float z, bool off)
    {
        var e = new Enemy { x = x, z = z, hp = off ? 90 : 60, o = off, t = 1 + Random.value, ph = Random.value * 6 };
        var g = new GameObject(off ? "Oficial" : "Soldado").transform; g.SetParent(dynRoot, false); g.position = new Vector3(x, 0, z);
        Bx(g, sU, .5f, .62f, .28f, 0, 1.2f, 0); Bx(g, sK, .52f, .07f, .3f, 0, .92f, 0); Bx(g, sBuck, .1f, .1f, .02f, 0, .92f, .15f);
        Prim(PrimitiveType.Sphere, g, sS, new Vector3(0, 1.68f, 0), new Vector3(.26f, .26f, .26f));
        if (off) { Bx(g, sH, .3f, .12f, .3f, 0, 1.84f, 0); Bx(g, sB, .34f, .04f, .38f, 0, 1.78f, .05f); }
        else { Prim(PrimitiveType.Sphere, g, sH, new Vector3(0, 1.76f, 0), new Vector3(.34f, .2f, .34f)); Prim(PrimitiveType.Cylinder, g, sH, new Vector3(0, 1.72f, 0), new Vector3(.42f, .0075f, .42f)); }
        Transform Lim(float lx, float ly) { var p = new GameObject("l").transform; p.SetParent(g, false); p.localPosition = new Vector3(lx, ly, 0); return p; }
        Transform lL = Lim(-.13f, .9f), lR = Lim(.13f, .9f), aL = Lim(-.33f, 1.46f), aR = Lim(.33f, 1.46f);
        Bx(lL, sU, .17f, .8f, .2f, 0, -.4f, 0); Bx(lR, sU, .17f, .8f, .2f, 0, -.4f, 0);
        Bx(lL, sB, .18f, .1f, .28f, 0, -.82f, .04f); Bx(lR, sB, .18f, .1f, .28f, 0, -.82f, .04f);
        Bx(aL, sU, .12f, .55f, .14f, 0, -.27f, 0); Bx(aR, sU, .12f, .55f, .14f, 0, -.27f, 0);
        Bx(aL, sS, .1f, .1f, .1f, 0, -.58f, 0); Bx(aR, sS, .1f, .1f, .1f, 0, -.58f, 0);
        var gn = new GameObject("gun").transform; gn.SetParent(aR, false); gn.localPosition = new Vector3(0, -.55f, .12f);
        Bx(gn, sB, .05f, .07f, .6f, 0, 0, .2f); if (!off) Bx(gn, sB, .03f, .14f, .05f, 0, -.09f, .15f);
        e.g = g; e.lL = lL; e.lR = lR; e.aL = aL; e.aR = aR; e.rends = g.GetComponentsInChildren<Renderer>();
        en.Add(e);
    }
    void SetFlash(Enemy e, bool on)
    { if (e.flashOn == on) return; e.flashOn = on; var b = on ? mpbOn : mpbOff; foreach (var r in e.rends) r.SetPropertyBlock(b); }

    void MakePickup(float x, float z, bool ammo)
    {
        var o = new GameObject(ammo ? "Municion" : "Botiquin").transform; o.SetParent(dynRoot, false);
        if (ammo) { Bx(o, GetAmmoMat(), .4f, .22f, .28f, 0, .11f, 0); Bx(o, GetYellowMat(), .3f, .03f, .08f, 0, .23f, 0); }
        else { Bx(o, GetBedMat(), .34f, .2f, .26f, 0, .1f, 0); Bx(o, GetRingMat(), .05f, .01f, .18f, 0, .205f, 0); Bx(o, GetRingMat(), .18f, .01f, .05f, 0, .205f, 0); }
        o.position = new Vector3(x, .35f, z); pk.Add(new Pickup { x = x, z = z, ammo = ammo, o = o });
    }
    Material mAmmo, mYellow;
    Material GetAmmoMat() { if (mAmmo == null) mAmmo = MatC(Hx(0x4b5232), .8f, .1f); return mAmmo; }
    Material GetYellowMat() { if (mYellow == null) mYellow = MatC(Hx(0xd8c24a), .6f, 0); return mYellow; }

    // ================================================================== AUDIO
    void Sfx(float d, float v, float fq)
    {
        if (aud == null) return;
        string key = d + "_" + fq; AudioClip c;
        if (!clips.TryGetValue(key, out c))
        {
            int sr = AudioSettings.outputSampleRate, n = (int)(sr * d); var data = new float[n];
            float a = Mathf.Clamp01(2 * PI * fq / sr), y = 0;
            for (int i = 0; i < n; i++) { float x = (Random.value * 2 - 1) * Mathf.Pow(1 - (float)i / n, 3); y += a * (x - y); data[i] = Mathf.Clamp(y * 2f, -1, 1); }
            c = AudioClip.Create("sfx" + key, n, 1, sr, false); c.SetData(data, 0); clips[key] = c;
        }
        aud.PlayOneShot(c, v);
    }

    // ================================================================== LÓGICA
    void Say(string t) { msg = t; msgT = 2.6f; }
    void Lock() { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    void Free() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    void Show(string t, string x, string b, System.Action fn) { Free(); cardT = t; cardX = x; cardB = b; cardAct = fn; }

    void NewGame() { wp = 0; rel = 0; AMM = new int[,] { { 30, 90 }, { 8, 40 }, { 6, 30 }, { 20, 80 }, { 5, 25 } }; gren = 4; hp = 100; mag = 30; res = 90; kills = 0; LoadScene(); }
    void LoadScene() { state = St.Load; Free(); ldP = 0; ldWait = 0; ldGen = false; ldPaused = false; ldReady = false; }
    void LoadTick(float dt)
    {
        if (ldReady) { if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Play(); return; }
        if (ldWait > 0) { ldWait -= dt; return; }
        ldP = Mathf.Min(100, ldP + dt * 45f * RF(.6f, 1.4f));
        if (ldP >= 42 && !ldGen) { ldGen = true; Gen(); return; }
        if (ldP > 66 && !ldPaused) { ldPaused = true; ldP = 70; ldWait = .42f; return; }
        if (ldP >= 100) ldReady = true;
    }
    void Play() { state = St.Play; held = false; adsOn = false; ads = 0; TT = 0; fireT = .35f; Lock(); Say("Sector " + lv); }

    void SwapBase(int i)
    {
        if (i == wp || state != St.Play) return; rel = 0;
        AMM[wp, 0] = mag; AMM[wp, 1] = res; wp = i; mag = AMM[wp, 0]; res = AMM[wp, 1]; sw = .35f; fireT = .3f; Say(WP[i].n);
    }
    void Damage(int n)
    {
        hp -= n; hurt = .5f; Sfx(.14f, .45f, 300);
        if (hp <= 0)
        {
            state = St.Dead;
            Show("CAÍDO EN COMBATE", "Bajas: " + kills + "\nSector alcanzado: " + lv + "\n\nTu escuadra recogerá tu placa.", "Reintentar", delegate { lv = 1; NewGame(); });
        }
    }

    void Tick(float dt)
    {
        TT += dt;
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        if (locked)
        {
            float k = MOUSE_SENS * (1 - ads * .5f), mx = Input.GetAxisRaw("Mouse X"), my = Input.GetAxisRaw("Mouse Y");
            yaw += mx * k; pit = Mathf.Clamp(pit + my * k, -1.3f, 1.3f); sx -= mx * 10; sy += my * 10;
        }
        else if (Input.GetMouseButtonDown(0)) Lock();
        bool down = Input.GetMouseButton(0) && locked; adsOn = Input.GetMouseButton(1) && locked;
        ExtraTick(dt);

        float sp = (Input.GetKey(KeyCode.LeftShift) ? 4.2f : 2.8f) * dt * (1 - ads * .4f);
        float f = ((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1 : 0) - ((Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1 : 0);
        float s = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), l = Mathf.Sqrt(f * f + s * s); if (l < .0001f) l = 1;
        yaw += ((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0)) * 2.2f * dt;
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw);
        Mv(ref Px, ref Pz, (fx * f + rx * s) / l * sp, (fz * f + rz * s) / l * sp, .28f);
        if (f != 0 || s != 0) bob += dt * (Input.GetKey(KeyCode.LeftShift) ? 12 : 8.5f);
        for (int y = -5; y <= 5; y++) for (int x = -5; x <= 5; x++) { int X = (int)Px + x, Y = (int)Pz + y; if (X >= 0 && Y >= 0 && X < N && Y < N) seen[Y, X] = true; }

        fireT -= dt; rec = Mathf.Max(0, rec - dt * 7); flT -= dt; sw = Mathf.Max(0, sw - dt); hurt = Mathf.Max(0, hurt - dt); hitT -= dt; msgT -= dt; trT -= dt;
        ads += ((adsOn ? 1 : 0) - ads) * Mathf.Min(1, dt * 11);
        WeaponDef W = WP[wp];
        if (Input.GetKeyDown(KeyCode.R) && rel <= 0 && mag < W.mx && res > 0) rel = W.rl;
        if (rel > 0) { rel -= dt; if (rel <= 0) { rel = 0; int k = Mathf.Min(W.mx - mag, res); mag += k; res -= k; } }
        else if (mag == 0 && res > 0) rel = W.rl;
        bool trg = down || (Input.GetKey(KeyCode.Space) && locked); if (!trg) held = false;
        if (trg && fireT <= 0 && mag > 0 && rel <= 0 && sw <= 0 && (W.auto || !held))
        {
            held = true; mag--; fireT = W.rate; rec = W.rec; flT = .05f; Sfx(.18f, .55f, W.snd); Shoot();
            foreach (var e in en) if (Mathf.Sqrt((e.x - Px) * (e.x - Px) + (e.z - Pz) * (e.z - Pz)) < 14) e.st = true;
        }
        else if (trg && fireT <= 0 && mag == 0 && res == 0 && rel <= 0) { fireT = .5f; Say("¡Sin munición!"); }

        bfsT -= dt; if (bfsT <= 0) { Bfs(); bfsT = .25f; }

        // ---- enemigos
        foreach (var e in en)
        {
            float dx = Px - e.x, dz = Pz - e.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            bool vis = d < 26; if (e.g.gameObject.activeSelf != vis) e.g.gameObject.SetActive(vis);
            if (e.dead)
            {
                SetFlash(e, false); e.fall = Mathf.Min(1, e.fall + dt * 3);
                e.g.rotation = Quaternion.Euler(-e.fall * 1.5f * RD, e.yd, 0); e.g.position = new Vector3(e.x, -.1f * e.fall, e.z); continue;
            }
            bool see = d < 14 && Los(e.x, e.z, Px, Pz); if (see) e.st = true;
            if (e.fl > 0) { e.fl -= dt; SetFlash(e, e.fl > 0); }
            if (!e.st) continue;
            float yE = Mathf.Atan2(dx, dz), wf = 0;
            if (!see || d > 5)
            {
                int ex = (int)e.x, ez = (int)e.z, bx = ex, bz = ez, bv = fd[ez, ex];
                for (int k = 0; k < 4; k++) { int X = ex + DX[k], Z = ez + DZ[k]; if (fd[Z, X] < bv) { bv = fd[Z, X]; bx = X; bz = Z; } }
                float tx = Px, tz = Pz; if (bx != ex || bz != ez) { tx = bx + .5f; tz = bz + .5f; }
                float ux = tx - e.x, uz = tz - e.z, q = Mathf.Max(.0001f, Mathf.Sqrt(ux * ux + uz * uz));
                Mv(ref e.x, ref e.z, ux / q * 1.5f * dt, uz / q * 1.5f * dt, .32f); wf = 1; yE = Mathf.Atan2(ux, uz); Separate(e);
            }
            e.ph += wf * dt * 8;
            e.lL.localRotation = Quaternion.Euler(Mathf.Sin(e.ph) * .7f * wf * RD, 0, 0); e.lR.localRotation = Quaternion.Euler(-Mathf.Sin(e.ph) * .7f * wf * RD, 0, 0);
            e.aL.localRotation = Quaternion.Euler((-.4f + Mathf.Sin(e.ph) * .3f * wf) * RD, 0, 0); e.aR.localRotation = Quaternion.Euler((see ? -1.45f : -.5f) * RD, 0, 0);
            e.yd = yE * RD; e.g.rotation = Quaternion.Euler(0, e.yd, 0);
            e.g.position = new Vector3(e.x, Mathf.Abs(Mathf.Sin(e.ph)) * .04f * wf, e.z);
            e.t -= dt;
            if (see && e.t <= 0)
            {
                e.t = (e.o ? .55f : .8f) + Random.value * .8f; EnemyShot(e);
                if (Random.value < Mathf.Max(.12f, .8f - d * .06f)) Damage((e.o ? 7 : 5) + R(6));
                if (state != St.Play) return;
            }
        }
        // ---- recogidas
        for (int i = pk.Count - 1; i >= 0; i--)
        {
            var p = pk[i]; p.o.Rotate(0, dt * 1.6f * RD, 0, Space.World); p.o.position = new Vector3(p.x, .35f + Mathf.Sin(TT * 2 + p.x) * .05f, p.z);
            if (Mathf.Sqrt((p.x - Px) * (p.x - Px) + (p.z - Pz) * (p.z - Pz)) > .7f) continue;
            if (p.ammo) AddAmmo(); else { if (hp >= 100) continue; hp = Mathf.Min(100, hp + 35); Say("+35 vida"); }
            Sfx(.1f, .25f, 3000); Destroy(p.o.gameObject); pk.RemoveAt(i);
        }
        // ---- salida
        if (Mathf.Sqrt((Px - EXT.x) * (Px - EXT.x) + (Pz - EXT.y) * (Pz - EXT.y)) < .8f)
        {
            state = St.Win;
            Show("SECTOR " + lv + " ASEGURADO", "Bajas totales: " + kills + "\nEl siguiente búnker es más profundo y mejor defendido.", "Siguiente sector",
                delegate { lv++; hp = Mathf.Min(100, hp + 25); AddAmmo(); LoadScene(); });
        }
    }

    // ================================================================== BUCLE
    void Update()
    {
        if (!ok) return;
        float dt = Mathf.Min(.05f, Time.deltaTime);
        if (pending != null) { var a = pending; pending = null; a(); }
        switch (state)
        {
            case St.Play: if (!Paused()) Tick(dt); break;
            case St.Menu: yaw += dt * .15f; TT += dt; break;
            case St.Load: LoadTick(dt); break;
        }
        if (state != St.Play) flT = trT = 0; FrameView(dt); ExtraView(dt);
        if (state == St.Play || state == St.Dead || state == St.Win) { if (Time.frameCount % 4 == 0) UpdateMini(); }
    }

    void FrameView(float dt)
    {
        float k = 1 - ads, by = Mathf.Abs(Mathf.Cos(bob)) * .05f * (1 - ads * .8f);
        camT.position = new Vector3(Px, 1.65f + by, Pz);
        camT.rotation = Quaternion.Euler(-pit * RD, yaw * RD, Mathf.Sin(bob) * .006f * RD);
        cam.fieldOfView = 72 - ads * ZOOM[wp];
        WeaponDef W = WP[wp];
        float lw = (rel > 0 ? Mathf.Sin(Mathf.Min(1, rel / W.rl) * PI) * .22f : 0) + sw * .5f;
        for (int i = 0; i < GN.Length; i++) GN[i].gameObject.SetActive(wp == i);
        sx += (0 - sx) * Mathf.Min(1, dt * 8); sy += (0 - sy) * Mathf.Min(1, dt * 8);
        vmRoot.localPosition = new Vector3(.17f - .17f * ads + Mathf.Sin(bob) * .012f * k + sx * .0003f,
            -.2f * k + W.ay * ads - Mathf.Abs(Mathf.Cos(bob)) * .01f * k - lw + sy * .0003f,
            .32f * k + (.1f - W.az) * ads - rec * .05f);
        vmRoot.localRotation = Quaternion.Euler(-(rec * .07f + lw * .6f) * RD, -.07f * k * RD, (Mathf.Sin(TT * 1.2f) * .004f + lw * .9f) * RD);
        bool fl = flT > 0;
        for (int i = 0; i < 5; i++)
        {
            FLS[i].gameObject.SetActive(fl && i == wp);
            if (fl && i == wp) { FLS[i].localRotation = Quaternion.Euler(0, 0, Random.value * 360); FLS[i].localScale = Vector3.one * RF(.7f, 1.3f); }
        }
        mfLight.intensity = fl ? 2.5f : 0; mfLight.transform.position = new Vector3(Px + Mathf.Sin(yaw) * .8f, 1.6f, Pz + Mathf.Cos(yaw) * .8f);
        trLine.enabled = trT > 0; if (trT > 0) trMat.color = new Color(1f, .91f, .63f, Mathf.Clamp01(trT / .05f));
        float lt = .85f + .15f * Mathf.Sin(TT * 31) * (Mathf.Sin(TT * .9f) > .7f ? 1f : .2f);
        mLamp.SetColor("_EmissionColor", Hx(0xffb050) * 1.6f * lt);
        if ((int)(TT * 4) != (int)((TT - dt) * 4) || lampL[0].intensity < .1f)
        {
            int[] bi = { -1, -1, -1, -1 }; float[] bd = { 1e9f, 1e9f, 1e9f, 1e9f };
            for (int i = 0; i < lampPos.Count; i++)
            {
                float d2 = (lampPos[i].x - Px) * (lampPos[i].x - Px) + (lampPos[i].z - Pz) * (lampPos[i].z - Pz); int c = i;
                for (int j = 0; j < 4; j++) if (d2 < bd[j]) { float td = bd[j]; int ti = bi[j]; bd[j] = d2; bi[j] = c; d2 = td; c = ti; if (c < 0) break; }
            }
            for (int j = 0; j < 4; j++) { lampL[j].enabled = bi[j] >= 0; if (bi[j] >= 0) lampL[j].transform.position = new Vector3(lampPos[bi[j]].x, 2.7f, lampPos[bi[j]].z); }
        }
    }

    void UpdateMini()
    {
        const int MS = 168; float S = MS / Mathf.Min(N, 31f);
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw);
        Color32 bgc = new Color32(8, 9, 6, 140), rim = new Color32(216, 201, 138, 255), wc = new Color32(122, 117, 92, 255), fc = new Color32(35, 38, 25, 255), xc = new Color32(61, 255, 122, 255), none = new Color32(0, 0, 0, 0);
        int ecx = (int)EXT.x, ecz = (int)EXT.y;
        for (int py = 0; py < MS; py++) for (int px = 0; px < MS; px++)
            {
                float dx = px - 83.5f, dy = py - 83.5f, d2 = dx * dx + dy * dy; Color32 c;
                if (d2 > 84 * 84) c = none; else if (d2 > 81 * 81) c = rim;
                else
                {
                    int cx = Mathf.FloorToInt(Px + (rx * dx - fx * dy) / S), cz = Mathf.FloorToInt(Pz + (rz * dx - fz * dy) / S); c = bgc;
                    if (cx >= 0 && cz >= 0 && cx < N && cz < N) { if (cx == ecx && cz == ecz) c = xc; else if (seen[cz, cx]) c = mp[cz, cx] > 0 ? wc : fc; }
                }
                mmBuf[(MS - 1 - py) * MS + px] = c;
            }
        Color32 rc = new Color32(255, 80, 64, 255), yc = new Color32(255, 210, 74, 255);
        foreach (var e in en)
        {
            if (e.dead || !e.st) continue; float ex = e.x - Px, ez = e.z - Pz; if (ex * ex + ez * ez > 144) continue;
            float sxp = 83.5f + (ex * rx + ez * rz) * S, syp = 83.5f - (ex * fx + ez * fz) * S;
            for (int yy = -2; yy <= 2; yy++) for (int xx = -2; xx <= 2; xx++)
                {
                    if (xx * xx + yy * yy > 6) continue; int X = (int)sxp + xx, Y = (int)syp + yy;
                    float ddx = X - 83.5f, ddy = Y - 83.5f; if (X < 0 || Y < 0 || X >= MS || Y >= MS || ddx * ddx + ddy * ddy > 80 * 80) continue;
                    mmBuf[(MS - 1 - Y) * MS + X] = rc;
                }
        }
        for (int yy = -7; yy <= 6; yy++) { int hw = Mathf.RoundToInt((yy + 7) * 5f / 13f); for (int xx = -hw; xx <= hw; xx++) { if (yy > 2 && Mathf.Abs(xx) < (yy - 2)) continue; mmBuf[(MS - 1 - (84 + yy)) * MS + 84 + xx] = yc; } }
        mmTex.SetPixels32(mmBuf); mmTex.Apply();
    }

    // ================================================================== GUI (IMGUI)
    GUIStyle sTxt, sBtn;
    void GuiInit()
    {
        sTxt = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, richText = true };
        sBtn = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sBtn.normal.background = tDark; sBtn.focused.background = tDark; sBtn.hover.background = tRed; sBtn.active.background = tRed;
        Color tc = Hx(0xe8dcb4); sBtn.normal.textColor = tc; sBtn.hover.textColor = tc; sBtn.active.textColor = tc; sBtn.focused.textColor = tc;
    }
    void Rc(float x, float y, float w, float h, Color c) { GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture); GUI.color = Color.white; }
    void Txt(float x, float y, float w, float h, string t, int size, Color c, TextAnchor a, bool shadow, bool wrap)
    {
        sTxt.fontSize = size; sTxt.alignment = a; sTxt.wordWrap = wrap;
        if (shadow)
        {
            sTxt.normal.textColor = new Color(0, 0, 0, c.a * .8f);
            GUI.Label(new Rect(x + 1.5f, y + 1.5f, w, h), System.Text.RegularExpressions.Regex.Replace(t, "</?color[^>]*>", ""), sTxt);
        }
        sTxt.normal.textColor = c; GUI.Label(new Rect(x, y, w, h), t, sTxt);
    }

    void OnGUI()
    {
        if (!ok) return;
        if (sTxt == null) GuiInit();
        float s = Screen.height / 720f; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1)); float gw = Screen.width / s, gh = 720f;
        if (state == St.Play || state == St.Dead || state == St.Win) DrawHud(gw, gh);
        if (state == St.Menu || state == St.Dead || state == St.Win) DrawCard(gw, gh);
        if (state == St.Load) DrawLoad(gw, gh); ExtraGUI(gw, gh);
    }

    void DrawHud(float gw, float gh)
    {
        Color K = Hx(0xd8c98a), Pc = Hx(0xe8e0c8);
        // daño
        float da = Mathf.Min(1, hurt * 2.2f + (hp < 30 ? .18f + .1f * Mathf.Sin(TT * 6) : 0));
        if (da > .01f) { GUI.color = new Color(1, 1, 1, da); GUI.DrawTexture(new Rect(0, 0, gw, gh), tVig); GUI.color = Color.white; }
        // vida
        Txt(24, gh - 72, 200, 22, "VIDA", 14, K, TextAnchor.UpperLeft, true, false);
        Rc(24, gh - 48, 260, 22, K); Rc(26, gh - 46, 256, 18, new Color(.03f, .035f, .024f, .95f));
        Rc(28, gh - 44, 248 * Mathf.Clamp01(hp / 100f), 14, hp < 35 ? Hx(0xd6402e) : Hx(0x7f9440));
        // munición
        WeaponDef W = WP[wp];
        Txt(gw - 420, gh - 112, 396, 80, "<size=68>" + (rel > 0 ? "··" : mag.ToString()) + "</size> <size=30><color=#d8c98a>/ " + res + "</color></size>", 30, Pc, TextAnchor.UpperRight, true, false);
        Txt(gw - 420, gh - 38, 396, 24, "<color=#d8c98a>" + W.n + (rel > 0 ? " · RECARGANDO" : "") + "</color>", 14, Pc, TextAnchor.UpperRight, true, false);
        // objetivo
        int alive = 0; foreach (var e in en) if (!e.dead) alive++;
        Txt(24, 18, 520, 100, "<color=#d8c98a>SECTOR " + lv + " · " + SEC[(lv - 1) % 4].n + "</color>\nAlcanza la puerta verde\nBajas: <color=#d8c98a>" + kills + "</color> · Enemigos: <color=#d8c98a>" + alive + "</color>", 15, Pc, TextAnchor.UpperLeft, true, false);
        // minimapa
        GUI.DrawTexture(new Rect(gw - 20 - 168, 20, 168, 168), mmTex);
        // mensaje
        if (msgT > 0) Txt(0, gh * .2f, gw, 40, msg, 22, new Color(1f, .91f, .63f, Mathf.Clamp01(msgT)), TextAnchor.UpperCenter, true, false);
        // mira
        if (state == St.Play)
        {
            float a = 1 - ads, cxp = gw / 2, cyp = gh / 2, sc = 1 + rec * .5f; Color cc = new Color(Pc.r, Pc.g, Pc.b, a);
            if (a > .02f)
            {
                Rc(cxp - 1, cyp - 14 * sc, 2, 8 * sc, cc); Rc(cxp - 1, cyp + 6 * sc, 2, 8 * sc, cc); Rc(cxp - 14 * sc, cyp - 1, 8 * sc, 2, cc); Rc(cxp + 6 * sc, cyp - 1, 8 * sc, 2, cc);
            }
            if (hitT > 0)
            {
                Matrix4x4 old = GUI.matrix; Color hc = hitCol; hc.a = Mathf.Clamp01(hitT * 5);
                GUIUtility.RotateAroundPivot(45, new Vector2(cxp, cyp)); Rc(cxp - 10, cyp - 1.5f, 20, 3, hc); Rc(cxp - 1.5f, cyp - 10, 3, 20, hc); GUI.matrix = old;
            }
        }
    }

    void DrawCard(float gw, float gh)
    {
        Rc(0, 0, gw, gh, new Color(.02f, .025f, .015f, .93f));
        float cw = 640, ch = 470, x = (gw - cw) / 2, y = (gh - ch) / 2;
        Rc(x + 6, y + 10, cw, ch, new Color(0, 0, 0, .5f)); Rc(x, y, cw, ch, Hx(0xcfc29a));
        Txt(x + 40, y + 28, 420, 20, "NORMANDÍA · 6 DE JUNIO DE 1944", 13, Hx(0x5e5520), TextAnchor.UpperLeft, false, false);
        Matrix4x4 old = GUI.matrix; GUIUtility.RotateAroundPivot(8, new Vector2(x + cw - 100, y + 44));
        Color red = new Color(.64f, .15f, .11f, .9f);
        Rc(x + cw - 180, y + 24, 160, 3, red); Rc(x + cw - 180, y + 60, 160, 3, red); Rc(x + cw - 180, y + 24, 3, 39, red); Rc(x + cw - 23, y + 24, 3, 39, red);
        Txt(x + cw - 180, y + 28, 160, 32, "CONFIDENCIAL", 18, red, TextAnchor.MiddleCenter, false, false); GUI.matrix = old;
        Txt(x + 40, y + 56, 560, 70, cardT, 44, Hx(0x2b2a14), TextAnchor.UpperLeft, false, false);
        Txt(x + 40, y + 135, 560, 170, cardX, 16, Hx(0x24210f), TextAnchor.UpperLeft, false, true);
        Txt(x + 40, y + 318, 560, 50, "WASD mover · SHIFT correr · CLIC disparar · CLIC DER. apuntar · R recargar · 1-5 / rueda: armas que tengas · G granada · ESC pausa", 13, Hx(0x2b2a14), TextAnchor.UpperLeft, false, true);
        if (GUI.Button(new Rect(x + 40, y + 390, 260, 54), cardB, sBtn)) pending = cardAct;
    }

    void DrawLoad(float gw, float gh)
    {
        Color K = Hx(0xd8c98a); Sector S = SEC[(lv - 1) % 4];
        Rc(0, 0, gw, gh, Hx(0x060705));
        Txt(0, 20, gw - 60, 240, "SECTOR " + lv, Mathf.Min(200, (int)(gw * .14f)), new Color(K.r, K.g, K.b, .13f), TextAnchor.UpperRight, false, false);
        float x0 = gw * .08f, bot = gh * .91f;
        Txt(x0, bot - 190, gw - x0 * 2, 70, S.n, 56, K, TextAnchor.UpperLeft, false, false);
        Txt(x0, bot - 115, Mathf.Min(gw * .6f, 720), 60, S.tip, 16, Hx(0xc9c3ad), TextAnchor.UpperLeft, false, true);
        Rc(x0, bot - 44, gw - x0 * 2, 18, K); Rc(x0 + 2, bot - 42, gw - x0 * 2 - 4, 14, Hx(0x060705)); Rc(x0 + 4, bot - 40, (gw - x0 * 2 - 8) * ldP / 100f, 10, K);
        Txt(x0, bot - 20, 600, 24, ldReady ? "HAZ CLIC PARA CONTINUAR" : "CARGANDO…", 15, K, TextAnchor.UpperLeft, false, false);
    }
}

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


public partial class OperacionOverlord
{
    class Pose { public float tx, tz, wait, lastT, lastFl, kick, flinch, side; public Transform gun; }
    Dictionary<Enemy, Pose> poses = new Dictionary<Enemy, Pose>();
    float sweepT, run;

    void Vida()
    {
        if (paused) return;
        float dt = Mathf.Min(.05f, Time.deltaTime);

        // soldados "fantasma": objetos que no están en la lista de enemigos
        sweepT -= dt;
        if (sweepT <= 0)
        {
            sweepT = 1;
            var real = new HashSet<Transform>(); foreach (var e in en) real.Add(e.g);
            foreach (var t in FindObjectsOfType<Transform>())
                if ((t.name == "Soldado" || t.name == "Oficial") && !real.Contains(t))
                { Debug.LogWarning("Soldado fantasma eliminado en " + t.position); Destroy(t.gameObject); }
        }

        for (int i = 0; i < en.Count; i++)
        {
            var e = en[i]; Pose p;
            if (!poses.TryGetValue(e, out p))
            {
                p = poses[e] = new Pose { tx = e.x, tz = e.z, wait = RF(0, 2), lastT = e.t, side = R(2) * 2 - 1, gun = e.aR.Find("gun") };
                e.yd = RF(0, 360);
            }
            if (e.dead)
            {
                float k = e.fall * e.fall;
                e.g.rotation = Quaternion.Euler(p.side * 86 * k, e.yd, p.side * 10 * k);
                e.aL.localRotation = Quaternion.Euler(-40 * k, 0, -75 * k);
                e.aR.localRotation = Quaternion.Euler(-20 * k, 0, 60 * k);
                e.lL.localRotation = Quaternion.Euler(-18 * k, 0, -8 * k);
                continue;
            }

            // colisiones: con otros soldados y con el jugador
            for (int j = i + 1; j < en.Count; j++)
            {
                var o = en[j]; if (o.dead) continue;
                float ox = e.x - o.x, oz = e.z - o.z, od = Mathf.Sqrt(ox * ox + oz * oz);
                if (od >= .6f) continue;
                if (od < .001f) { ox = od = .01f; }
                float push = (.6f - od) * .5f / od;
                Mv(ref e.x, ref e.z, ox * push, oz * push, .32f); Mv(ref o.x, ref o.z, -ox * push, -oz * push, .32f);
            }
            float px = Px - e.x, pz = Pz - e.z, pd = Mathf.Sqrt(px * px + pz * pz);
            if (pd < .6f && pd > .001f) Mv(ref Px, ref Pz, px / pd * (.6f - pd), pz / pd * (.6f - pd), .28f);

            if (!e.st)   // patrulla mientras no te ha detectado
            {
                float dx = p.tx - e.x, dz = p.tz - e.z, d = Mathf.Sqrt(dx * dx + dz * dz), walk = 0;
                if (p.wait > 0)
                {
                    p.wait -= dt; e.yd += Mathf.Sin(Time.time * .9f + i) * 35 * dt;
                    if (p.wait <= 0)
                    {
                        float nx = e.x + RF(-2.5f, 2.5f), nz = e.z + RF(-2.5f, 2.5f);
                        if (!Solid(nx, nz) && Los(e.x, e.z, nx, nz)) { p.tx = nx; p.tz = nz; } else p.wait = .3f;
                    }
                }
                else if (d < .2f) p.wait = RF(1, 4);
                else
                {
                    float bx0 = e.x, bz0 = e.z; walk = 1;
                    Mv(ref e.x, ref e.z, dx / d * .7f * dt, dz / d * .7f * dt, .32f);
                    if (Mathf.Abs(e.x - bx0) + Mathf.Abs(e.z - bz0) < .3f * dt) p.wait = 1;
                    e.yd = Mathf.MoveTowardsAngle(e.yd, Mathf.Atan2(dx, dz) * RD, 240 * dt);
                }
                e.ph += walk * dt * 5;
                float step = Mathf.Sin(e.ph) * 30 * walk, breath = Mathf.Sin(Time.time * 2 + i) * 3;
                e.lL.localRotation = Quaternion.Euler(step, 0, 0); e.lR.localRotation = Quaternion.Euler(-step, 0, 0);
                e.aR.localRotation = Quaternion.Euler(-25 + breath, 0, 0);
                e.aL.localRotation = Quaternion.Euler(-45 + breath, 35, 0);
                e.g.rotation = Quaternion.Euler(0, e.yd, 0); e.g.position = new Vector3(e.x, 0, e.z);
            }
            else if (Quaternion.Angle(e.aR.localRotation, Quaternion.identity) > 60)
                e.aL.localRotation = Quaternion.Euler(-75, 30, 0);   // mano de apoyo al apuntar

            // retroceso, impacto, respiración y arma nivelada
            if (e.t > p.lastT + .1f) p.kick = 1;
            if (e.fl > p.lastFl + .01f) p.flinch = 1;
            p.lastT = e.t; p.lastFl = e.fl;
            p.kick = Mathf.MoveTowards(p.kick, 0, dt * 6); p.flinch = Mathf.MoveTowards(p.flinch, 0, dt * 4);
            if (p.gun != null) p.gun.localRotation = Quaternion.Inverse(e.aR.localRotation) * Quaternion.Euler(-p.kick * 14, 0, 0);
            e.aR.localRotation *= Quaternion.Euler(-p.kick * 8, 0, 0);
            e.g.rotation = Quaternion.Euler(0, e.yd, Mathf.Sin(e.ph) * 3) * Quaternion.Euler(-p.flinch * 16, 0, 0);
            e.g.localScale = new Vector3(1, 1 + Mathf.Sin(Time.time * 2.2f + i) * .008f, 1);
        }

        // tu arma: pose de carrera y giro al recargar
        bool moving = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D);
        run = Mathf.MoveTowards(run, moving && Input.GetKey(KeyCode.LeftShift) && ads < .1f && rel <= 0 && flT <= 0 ? 1 : 0, dt * 5);
        vmRoot.localPosition += new Vector3(-.05f, -.04f, 0) * run;
        float roll = rel > 0 ? Mathf.Sin((1 - rel / WP[wp].rl) * PI) * 35 : 0;
        vmRoot.localRotation *= Quaternion.Euler(12 * run, -35 * run, roll);
    }
}


public class OverlordHistoriaGUI : MonoBehaviour { public OperacionOverlord g; void OnGUI() { g.HistoriaGUI(); } }

public partial class OperacionOverlord
{
    // nombre, informe, objetivo, desenlace. Reyes y Colette son ficticios; el marco es real.
    static readonly string[,] ACTOS = {
        { "EL MURO ATLÁNTICO", "5 de junio de 1944. La BBC emite a Verlaine: «Hieren mi corazón con monótona languidez». La invasión llega en horas. Cruza las defensas de Calvados hasta el búnker.", "Llega a la entrada", "Estás dentro del sector de la 716ª División de Infantería." },
        { "EL LIBRO DE CLAVES", "Eres el sargento Reyes, del SOE, armado con una Welrod. Roba el libro de claves sin que nadie sepa que estuviste ahí.", "Roba el libro de claves", "Las claves delatan a una prisionera: Colette, de la Resistencia." },
        { "PLAN VIOLETA", "La Resistencia está cortando los teléfonos mientras caen los planeadores en Bénouville. Rescata a Colette: sabe dónde está el depósito.", "Encuentra a Colette", "Colette: «Los teléfonos ya están cortados. Les queda la radio»." },
        { "SILENCIO DE RADIO", "Miles de paracaidistas están saltando. Si esta trinchera avisa por radio, los cazarán en tierra. Sabotéala y cuidado con la MG42.", "Sabotea la radio", "Sin teléfono ni radio, el sector está a ciegas." },
        { "EL DEPÓSITO", "Sin munición, las baterías de la costa no podrán batir la flota. Coloca dos cargas en el depósito.", "Coloca las 2 cargas", "Cargas puestas. Para entrar al puesto de mando necesitas un pase." },
        { "LA 716ª DIVISIÓN", "Los oficiales de la 716ª ocupan una aldea cerca del Orne. Róbales un pase.", "Roba el pase de oficial", "Con el pase, el puesto de mando está a tu alcance." },
        { "LOS PLANOS", "Los paracaidistas británicos asaltan la batería de Merville. Tú, fotografía los planos de las defensas que cubren la playa Sword.", "Fotografía los planos", "Tienes los planos. Llévalos a la playa." },
        { "PLAYA SWORD", "Los primeros blindados británicos tocan la arena. Cruza el fuego de artillería y la MG42, y entrega los planos.", "Llega a tus líneas", "" } };

    static readonly string[] HECHOS = {
        "El Muro Atlántico era la línea de búnkeres, minas y obstáculos de la costa. Rommel la reforzó en 1944.",
        "El SOE británico infiltraba agentes en la Francia ocupada. La Welrod se diseñó para ese trabajo.",
        "El Plan Violeta saboteó líneas telefónicas. A las 00:16 los planeadores del mayor Howard asaltaron el puente Pegasus.",
        "Los paracaidistas estadounidenses cayeron muy dispersos por el Cotentin; los británicos, al este del Orne.",
        "La Resistencia y la aviación atacaron depósitos, vías y puentes para frenar los refuerzos alemanes.",
        "La 716ª era una división estática encargada de la costa frente a Caen.",
        "A las 04:30 el teniente coronel Otway atacó Merville con solo parte de su batallón. A las 04:45 la había tomado.",
        "El 6 de junio llegaron a Normandía unos 156.000 soldados aliados. Empezaba la liberación de Francia." };

    class Mem { public float x, z, yd, hp, sus; public bool st; }
    Dictionary<Enemy, Mem> mem = new Dictionary<Enemy, Mem>();
    List<Transform> goals = new List<Transform>();
    bool[] owned = new bool[5];
    Transform storyWorld; Vector2 realExit; string prompt = "";
    int lastWp = 1, alarms; float knifeT; bool storyInit, carded;

    void StoryInit()
    {
        storyInit = true;
        gameObject.AddComponent<OverlordHistoriaGUI>().g = this;
        
        WP[0] = new WeaponDef("MP40 CAPTURADO", 32, .12f, 24, true, .035f, 1.6f, 1.1f, 1500f, -.055f, -.1f);
        WP[1] = new WeaponDef("WELROD (SILENCIOSA)", 6, .2f, 80, false, .01f, 2.2f, .6f, 220f, -.055f, -.05f);
        WP[3] = new WeaponDef("STEN MK IIS (SILENCIADO)", 32, .13f, 24, true, .03f, 1.8f, .7f, 320f, -.085f, -.05f);
        WP[4] = new WeaponDef("KAR98K CON MIRA", 5, 1.2f, 130, false, .002f, 2.4f, 2.4f, 800f, -.085f, -.05f);
        // los modelos de las armas se crean solo en OverlordPlus.cs
        FLS[1].localPosition = new Vector3(0, .01f, .42f);
    }

    void Guion()
    {
        if (!storyInit) StoryInit();
        int act = (lv - 1) % 8;
        SEC[(lv - 1) % 4].n = ACTOS[act, 0]; SEC[(lv - 1) % 4].tip = ACTOS[act, 1];
        vmRoot.gameObject.SetActive(state == St.Play);
        if (state == St.Menu)
        {
            cardT = "SOMBRA EN EL MURO";
            cardX = ACTOS[0, 1] + "\n\nE interactuar · V cuchillo · X culata (MP40) · T desatascar (Sten)\nPor la espalda no te ven.";
            cardB = "Infiltrarse";
        }
        if (state == St.Win && !carded)
        {
            carded = true; cardT = "ACTO " + lv + " COMPLETADO"; cardX = ACTOS[act, 3] + "\n\nEN LA HISTORIA: " + HECHOS[act] + "\n\nAlarmas: " + alarms;
            if (act == 7)
            {
                cardT = "MISIÓN CUMPLIDA"; cardB = "Jugar de nuevo";
                cardX = (alarms == 0 ? "Nadie supo que estuviste ahí. El depósito estalla a tus espaldas y las baterías callan." : "Sales entre sirenas y disparos, pero los planos llegan a tiempo.") + "\n\nEN LA HISTORIA: " + HECHOS[7] + "\nReyes y Colette son ficticios.\nAlarmas: " + alarms;
                cardAct = delegate { lv = 1; NewGame(); };
            }
        }
        if (state != St.Play || paused) return;
        carded = false;

        if (storyWorld != dynRoot)
        {
            storyWorld = dynRoot; mem.Clear(); goals.Clear(); Mundo(act);
            if (lv == 1)
            {
                owned = new[] { false, true, false, false, false }; alarms = 0;
                AMM = new int[,] { { 32, 64 }, { 6, 30 }, { 6, 18 }, { 32, 96 }, { 5, 20 } };
                wp = lastWp = 1; mag = 6; res = 30; gren = 1;
            }
            for (int i = 0; i < COUNT[act]; i++)
            {
                var e = en[i == 0 ? en.Count - 1 : en.Count / 2];
                var t = new GameObject("Objetivo").transform; t.SetParent(dynRoot, false); t.position = new Vector3(e.x, 0, e.z);
                if (act == 2) { Bx(t, GetPillowMat(), .4f, .9f, .25f, 0, .75f, 0); Bx(t, mSKN, .24f, .24f, .24f, 0, 1.38f, 0); }
                Bx(t, mLamp, .3f, .08f, .22f, 0, act == 2 ? 1.75f : .9f, 0);
                goals.Add(t);
            }
            realExit = EXT; if (goals.Count > 0) EXT = new Vector2(-99, -99);
            for (int i = 0; i < 5; i++) GN[i].gameObject.SetActive(i == wp);
        }

        // un arma que no tienes no se equipa ni avisa
        if (!owned[wp])
        {
            float wheel = Input.GetAxisRaw("Mouse ScrollWheel"); int j = lastWp;
            if (wheel != 0) { j = wp; do j = (j + (wheel < 0 ? 1 : 4)) % 5; while (!owned[j]); }
            AMM[wp, 0] = mag; AMM[wp, 1] = res; wp = j; mag = AMM[j, 0]; res = AMM[j, 1];
            sw = 0; msgT = 0; if (wheel != 0 && j != lastWp) Say(WP[j].n);
            for (int i = 0; i < 5; i++) GN[i].gameObject.SetActive(i == wp);
        }
        Drops();

        // objetivos
        prompt = "";
        for (int i = goals.Count - 1; i >= 0; i--)
        {
            if (new Vector2(Px - goals[i].position.x, Pz - goals[i].position.z).magnitude > 1.5f) continue;
            prompt = "E · " + ACTOS[act, 2];
            if (!Input.GetKeyDown(KeyCode.E)) continue;
            Destroy(goals[i].gameObject); goals.RemoveAt(i);
            if (act == 2) { owned[3] = true; Say("Colette te entrega un Sten silenciado (4)"); }
            if (act == 4) { owned[2] = true; Say("Carga colocada. Hallaste una escopeta (3)"); }
            if (goals.Count == 0) { EXT = realExit; if (act != 2 && act != 4) Say("Hecho. Ve a la puerta verde"); }
        }
        if (goals.Count > 0 && new Vector2(Px - realExit.x, Pz - realExit.y).magnitude < 1.8f) prompt = "Aún no: " + ACTOS[act, 2];

        // cuchillo
        knifeT -= Time.deltaTime;
        if (knifeT > .3f) vmRoot.localPosition += new Vector3(-.1f, .03f, .18f);
        if (Input.GetKeyDown(KeyCode.V) && knifeT <= 0)
        {
            knifeT = .5f;
            foreach (var e in en)
            {
                Vector3 to = new Vector3(e.x - Px, 0, e.z - Pz);
                if (e.dead || to.magnitude > 1.4f || Vector3.Angle(to, new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw))) > 50) continue;
                if (!e.st) Kill(e, "Eliminación silenciosa"); else { e.hp -= 40; e.fl = .12f; if (e.hp <= 0) Kill(e, "Baja a cuchillo"); }
                break;
            }
        }
    }

    void Sigilo()
    {
        if (paused) return;
        bool loud = ruido, alarmOn = false; ruido = false;
        foreach (var e in en) { Mem o; if (!e.dead && mem.TryGetValue(e, out o) && o.st) alarmOn = true; }
        foreach (var e in en)
        {
            if (e.dead) continue;
            Mem m; if (!mem.TryGetValue(e, out m)) mem[e] = m = new Mem { x = e.x, z = e.z, yd = e.yd, hp = e.hp };
            if (m.st) continue;
            float dx = Px - m.x, dz = Pz - m.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            bool sees = d < 10 && Mathf.Abs(Mathf.DeltaAngle(m.yd, Mathf.Atan2(dx, dz) * RD)) < 60 && Los(m.x, m.z, Px, Pz);
            m.sus = Mathf.Clamp01(m.sus + Time.deltaTime * (sees ? (1.8f - d * .15f) * (run > .5f ? 2 : 1) : -.4f));
            bool called = false;
            foreach (var a in en) { Mem o; if (a != e && !a.dead && mem.TryGetValue(a, out o) && o.st && Mathf.Abs(a.x - e.x) + Mathf.Abs(a.z - e.z) < 5 && Los(a.x, a.z, e.x, e.z)) called = true; }
            if (m.sus >= 1 || e.hp < m.hp || (loud && d < 14) || (boomT > 0 && d < 20) || called)
            {
                e.st = true;
                if (!alarmOn) { alarmOn = true; alarms++; Say("¡ALARMA!"); }
            }
            else if (e.st) { e.st = false; e.x = m.x; e.z = m.z; e.yd = m.yd; e.t = 1; }
        }
    }
    void Recordar()
    {
        foreach (var e in en) { Mem m; if (mem.TryGetValue(e, out m)) { m.x = e.x; m.z = e.z; m.yd = e.yd; m.hp = e.hp; m.st = e.st; } }
        lastWp = wp;
    }

    public void HistoriaGUI()
    {
        if (state != St.Play || paused || sTxt == null) return;
        float s = Screen.height / 720f, gw = Screen.width / s; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        Txt(24, 96, 600, 24, "OBJETIVO: " + (goals.Count > 0 ? ACTOS[(lv - 1) % 8, 2] : "escapa por la puerta verde") + "   ·   Alarmas: " + alarms, 15, Hx(0xffd24a), TextAnchor.UpperLeft, true, false);
        if (prompt != "") Txt(0, 450, gw, 30, prompt, 20, Color.white, TextAnchor.UpperCenter, true, false);
        float sus = 0; foreach (var m in mem) if (!m.Key.dead && !m.Value.st) sus = Mathf.Max(sus, m.Value.sus);
        if (sus > .02f) { Rc(gw / 2 - 60, 300, 120, 8, new Color(0, 0, 0, .6f)); Rc(gw / 2 - 60, 300, 120 * sus, 8, Color.Lerp(Color.yellow, Color.red, sus)); }
    }
}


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

public partial class OperacionOverlord { void Swap(int i) { if (storyInit && owned[1] && !owned[i]) { float w = Input.GetAxisRaw("Mouse ScrollWheel"); if (w == 0) return; do i = (i + (w < 0 ? 1 : 4)) % 5; while (!owned[i]); } SwapBase(i); } }
