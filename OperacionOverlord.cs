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
//   WASD mover · ESPACIO saltar · SHIFT correr · CLIC IZQ disparar · CLIC DER apuntar
//   R recargar · 1-9 / rueda cambiar de arma · C agacharse · G granada · Flechas giran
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

// =============================================================================
//  [QA-CLAUDE-APLICADO] Parche de control de calidad + mejoras tipo FPS WWII
//  Hecho por Claude (Anthropic) :)   Cada cambio esta marcado con [Claude :)]
// =============================================================================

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
    float MOUSE_SENS = 0.022f;   // radianes por unidad de eje (≈ 0.0022 rad/píxel)
    const int VML = 9;                 // capa del viewmodel
    const int NW = 12;                 // cantidad de armas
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
new WeaponDef("SPRINGFIELD M1903", 5, 1.1f, 130, false, .002f, 2.4f, 2.6f, 800f, -.085f, -.05f),
new WeaponDef("WALTHER P38", 8, .2f, 38, false, .02f, 1.6f, .8f, 1100f, -.065f, -.04f),
new WeaponDef("THOMPSON M1A1", 30, .09f, 30, true, .032f, 2.0f, 1.2f, 1300f, -.07f, -.05f),
new WeaponDef("GEWEHR 43", 10, .26f, 70, false, .008f, 2.3f, 1.7f, 700f, -.07f, -.05f),
new WeaponDef("BREN MK II", 30, .11f, 42, true, .02f, 3.2f, 1.9f, 1000f, -.075f, -.05f),
        new WeaponDef("STG 44 (STURMGEWEHR)", 30, .105f, 34, true, .018f, 2.0f, 1.3f, 1250f, -.072f, -.05f),
        new WeaponDef("M1 GARAND (.30-06)", 8, .36f, 76, false, .007f, 1.55f, 1.8f, 1150f, -.082f, -.05f),
        new WeaponDef("BAZOOKA M1A1", 1, 1.1f, 180, false, .005f, 2.7f, 3.2f, 2200f, -.06f, -.04f)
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
        public float x, y, z, hp, t, fall, fl, ph, yd; public bool o, st, dead, flashOn, nader; public float grenT;   // [Claude :)] soldados con granada
        public float homeX, homeZ, patAng, patT, lastX, lastZ, alertT, strafeT, strafeDir;
        public int burst;
        public Transform g, lL, lR, aL, aR; public Renderer[] rends;
    }
    class Pickup { public float x, y, z; public bool ammo; public Transform o; }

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
        public Cv Circ(float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(w, (int)(cx + r + 1));
            int y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(h, (int)(cy + r + 1));
            float r2 = r * r;
            for (int yy = y0; yy < y1; yy++)
                for (int xx = x0; xx < x1; xx++)
                {
                    float dx = xx - cx, dy = yy - cy;
                    if (dx * dx + dy * dy <= r2)
                    {
                        int i = (h - 1 - yy) * w + xx;
                        p[i] = c.a >= .999f ? c : Color.Lerp(p[i], new Color(c.r, c.g, c.b, 1), c.a);
                    }
                }
            return this;
        }
        public Cv Grain(float sx0, float sy0, float amp, Color col)
        {
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float n = Mathf.PerlinNoise(x / (float)w * sx0, y / (float)h * sy0);
                int i = (h - 1 - y) * w + x;
                p[i] = Color.Lerp(p[i], col, n * amp);
            }
            return this;
        }
        public Texture2D Tex()
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            t.SetPixels(p); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.Apply(true);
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
    const float CEIL_H = 7.4f;
    int[,] mp; int N; int[,] fd; bool[,] seen;
    float[,] fh, rampLo, rampHi, coverH; int[,] ramp;
    float Px = 1.5f, Py = 0f, Pz = 1.5f, vy = 0f, yaw = PI / 2, pit = 0;
    bool grounded = true; float coyoteT = 0f, jumpBufT = 0f, landDip = 0f;
    int hp = 100, mag = 30, res = 90, lv = 1, kills = 0, headshots = 0, wp = 0;
    float campaignT = 0f;
    float fireT, rec, hurt, hitT, bob, rel, sw, bfsT, TT, msgT, flT, trT, sx, sy, ads;
    bool held, adsOn; Color hitCol = Color.red;
    int[,] AMM = { { 30, 90 }, { 8, 40 } };
    List<Enemy> en = new List<Enemy>(); List<Pickup> pk = new List<Pickup>();
    List<Vector3> lampPos = new List<Vector3>(); List<Object> garbage = new List<Object>();
    class WavingFlag { public Mesh mesh; public Vector3[] baseV; public float w, h, ph; public bool vertical; }
    List<WavingFlag> flagsWave = new List<WavingFlag>();
    Material[] skyMats = new Material[4];
    Material cloudMatLow, cloudMatHigh, hazeMat, beamMat;
    Transform skyDome; Transform[] skyBeams = new Transform[3]; Light skyMoon;
    int skyType = 0; bool skyExterior = false; float skyFlashT = 0f, skyNextFlash = 4f, enemyVoiceT;
    Vector2 EXT; string msg = "";
    // carga
    float ldP, ldWait; bool ldGen, ldPaused, ldReady;
    // tarjeta
    string cardT = "", cardX = ""; string cardB = ""; System.Action cardAct; System.Action pending;

    // escena
    Transform worldRoot, dynRoot, camT, vmRoot; Camera cam, wcam;
    Transform[] GN = new Transform[NW]; Transform[] FLS = new Transform[NW];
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
        cam.allowMSAA = true; cam.allowHDR = true;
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
        var dl = dg.AddComponent<Light>(); dl.type = LightType.Directional; dl.color = Hx(0xfff0d0); dl.intensity = 1.15f; dl.cullingMask = 1 << VML;
        var rg = new GameObject("VMRimLight"); rg.transform.SetParent(wg.transform, false); rg.transform.localRotation = Quaternion.LookRotation(new Vector3(.6f, .3f, -.7f));
        var rl = rg.AddComponent<Light>(); rl.type = LightType.Directional; rl.color = Hx(0x88b4e8); rl.intensity = .55f; rl.cullingMask = 1 << VML;

        // audio
        aud = cg.AddComponent<AudioSource>(); aud.playOnAwake = false; aud.spatialBlend = 0;

        BuildAssets();
        BuildGuns();
        LoadExternalSfx();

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
        // concreto armado Regelbau (512x512 con encofrado, orificios de tirante y humedad)
        var c = new Cv(512).Clear(Hx(0x8d8c82)).Grain(8, 8, .28f, Hx(0x5a5950)).Noise(18000, .09f);
        Color fr = Hx(0x4c4b44);
        for (int y = 0; y < 512; y += 64) c.Rect(0, y, 512, 4, new Color(.22f, .21f, .18f, .55f));
        for (int y = 32; y < 512; y += 128) for (int x = 64; x < 512; x += 128)
            c.Rect(x - 5, y - 5, 10, 10, Hx(0x36352e)).Rect(x - 3, y - 3, 6, 6, Hx(0x1e1d19));
        c.Rect(0, 0, 512, 8, fr).Rect(0, 504, 512, 8, fr).Rect(0, 0, 8, 512, fr).Rect(504, 0, 8, 512, fr);
        for (int i = 0; i < 10; i++) { int x = R(512); float wd = RF(8, 28); for (int yy = 0; yy < 512; yy++) c.Rect(x, yy, wd, 1, new Color(.12f, .09f, .04f, .28f * (1 - yy / 512f))); }
        sCon = new Surf(MatTex(c.Tex(), .1f), 1, 1.6f);
        // ladrillo normando (512x512 con mortero hundido y desgaste)
        c = new Cv(512).Clear(Hx(0x3a2e28)).Grain(10, 10, .2f, Hx(0x241c18));
        for (int r = 0; r < 32; r++) for (int x = -32; x < 512; x += 32)
            c.Rect(x + (r % 2) * 16 + 2, r * 16 + 2, 28, 12, HSL(10 + R(6), .36f + R(16) / 100f, .25f + R(14) / 100f));
        c.Noise(10000, .08f); sBrick = new Surf(MatTex(c.Tex(), .06f), 2, 3);
        // madera de encofrado / paneles (512x512 con veta fina)
        c = new Cv(512);
        for (int i = 0; i < 16; i++) c.Rect(i * 32, 0, 30, 512, HSL(30, .38f, .22f + R(10) / 100f));
        c.Grain(4, 36, .3f, Hx(0x281c10)).Rect(0, 80, 512, 20, Hx(0x2a2014)).Rect(0, 400, 512, 20, Hx(0x2a2014)).Noise(9000, .06f);
        sWood = new Surf(MatTex(c.Tex(), .14f), 1, 1.6f);
        // yeso desconchado (512x512)
        c = new Cv(512).Clear(Hx(0xb8ad8b)).Grain(6, 6, .25f, Hx(0x887d5f)).Noise(14000, .07f);
        for (int i = 0; i < 14; i++) c.Rect(R(512), R(512), RF(15, 60), RF(25, 90), new Color(.31f, .24f, .1f, .12f));
        { float cx = R(512); for (int i = 0; i < 16; i++) { float nx = cx + RF(-20, 20); c.Line(cx, i * 32, nx, i * 32 + 32, 2.5f, new Color(.22f, .16f, .08f, .38f)); cx = nx; } }
        sPlas = new Surf(MatTex(c.Tex(), .06f), 1, 1.6f);
        // azulejo enfermería (512x512)
        c = new Cv(512).Clear(Hx(0xd9d7c9)).Grain(8, 8, .1f, Hx(0xbcb9a8));
        for (int i = 0; i <= 512; i += 64) { c.Rect(i, 0, 4, 512, Hx(0x7c7b70)); c.Rect(0, i, 512, 4, Hx(0x7c7b70)); }
        c.Noise(6000, .05f); sTile = new Surf(MatTex(c.Tex(), .42f), 1, 1.6f);
        TLo = new[] { sCon, sWood, sBrick, sWood, sTile, sCon };
        TUp = new[] { sPlas, sPlas, sCon, sBrick, sPlas, sCon };
        TFw = new[] { false, true, false, true, false, false };

        // suelo hormigón (512x512)
        c = new Cv(512).Clear(Hx(0x4a4638)).Grain(9, 9, .26f, Hx(0x2e2c22)).Noise(20000, .1f);
        for (int i = 0; i <= 512; i += 128) { c.Rect(i, 0, 5, 512, Hx(0x222018)); c.Rect(0, i, 512, 5, Hx(0x222018)); }
        mFloor = MatTex(c.Tex(), .08f);
        // techo (512x512)
        c = new Cv(512); for (int i = 0; i < 16; i++) c.Rect(0, i * 32, 512, 30, HSL(28, .3f, .14f + R(7) / 100f)); c.Grain(20, 4, .22f, Hx(0x18130c)).Noise(6000, .05f);
        mCeil = MatTex(c.Tex(), .04f);
        // suelo de madera (512x512 con tablas alternadas y clavos)
        c = new Cv(512); for (int i = 0; i < 16; i++) c.Rect(0, i * 32, 512, 30, HSL(28, .36f, .25f + R(10) / 100f));
        for (int i = 0; i < 16; i++) { int jx = R(512); c.Rect(jx, i * 32, 3, 30, Hx(0x1d140a)); c.Rect((jx + 8) % 512, i * 32 + 6, 3, 3, Hx(0x14100a)); c.Rect((jx + 8) % 512, i * 32 + 22, 3, 3, Hx(0x14100a)); }
        c.Grain(24, 4, .25f, Hx(0x24190e)).Noise(7000, .05f);
        mFw = MatTex(c.Tex(), .14f);
        // caja de munición (512x512)
        c = new Cv(512).Clear(Hx(0x7a5a30));
        for (int i = 0; i < 4; i++) c.Rect(0, i * 128 + 6, 512, 116, HSL(32, .38f, .28f + R(8) / 100f));
        c.Grain(24, 6, .25f, Hx(0x3a2814)).Rect(0, 0, 44, 512, Hx(0x4a3820)).Rect(468, 0, 44, 512, Hx(0x4a3820)).Rect(80, 224, 352, 80, new Color(.88f, .85f, .74f, .9f));
        for (int i = 0; i < 8; i++) c.Rect(96 + i * 40, 240, 24, 48, new Color(.2f, .16f, .08f, .9f));
        mCrate = MatTex(c.Tex(), .08f);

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

        // sólidos con texturas procedurales de nogal, acero pavonado, tela militar y cuero
        var tWood = new Cv(256).Clear(Hx(0x6e4420)).Grain(3, 28, .42f, Hx(0x341c0a)).Noise(3500, .05f).Tex();
        var tSteel = new Cv(256).Clear(Hx(0x2d3032)).Grain(28, 3, .28f, Hx(0x141618)).Noise(4500, .06f).Tex();
        var tCloth = new Cv(128).Clear(Hx(0x5a634c)).Grain(16, 16, .22f, Hx(0x3b4231)).Noise(2500, .07f).Tex();
        var tLth = new Cv(128).Clear(Hx(0x261b12)).Grain(12, 12, .25f, Hx(0x120c07)).Noise(2000, .06f).Tex();

        mTrim = MatC(Hx(0x3a2a18), .85f, 0); mFrame = MatTex(tWood, .15f); mFrame.color = Hx(0x887458);
        mOlive = MatTex(tCloth, .08f); mOlive.color = Hx(0x9aa484);
        mLamp = MatEm(Hx(0xffd590), Hx(0xffb050) * 1.6f);
        mExit = MatEm(Hx(0x3dff7a), Hx(0x3dff7a) * 2f);
        mSTL = MatTex(tSteel, .62f); mSTL.SetFloat("_Metallic", .75f);
        mDK = MatTex(tSteel, .45f); mDK.color = Hx(0x55585c); mDK.SetFloat("_Metallic", .55f);
        mWD = MatTex(tWood, .38f);
        mSKN = MatC(Hx(0xc89b74), .85f, 0);
        mSLV = MatTex(tCloth, .1f); mSLV.color = Hx(0x8d9b76);
        sU = MatTex(tCloth, .08f); sU.EnableKeyword("_EMISSION"); sU.SetColor("_EmissionColor", Color.black);
        sH = MatTex(tSteel, .32f); sH.color = Hx(0x828e80); sH.EnableKeyword("_EMISSION"); sH.SetColor("_EmissionColor", Color.black);
        sS = MatEm(Hx(0xc9a07c), Color.black);
        sB = MatTex(tLth, .35f); sB.color = Hx(0x666460); sB.EnableKeyword("_EMISSION"); sB.SetColor("_EmissionColor", Color.black);
        sK = MatTex(tLth, .28f); sK.EnableKeyword("_EMISSION"); sK.SetColor("_EmissionColor", Color.black);
        sBuck = MatC(Hx(0xb8a060), .4f, .7f);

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

    // ================================================================== MAPA / FÍSICA 3D
    bool Solid(float x, float z)
    { int ix = (int)x, iz = (int)z; if (x < 0 || z < 0 || ix >= N || iz >= N) return true; return mp[iz, ix] > 0; }

    float SampleFloorY(float x, float z)
    {
        if (fh == null) return 0f;
        int ix = Mathf.Clamp((int)x, 0, N - 1), iz = Mathf.Clamp((int)z, 0, N - 1);
        if (ramp != null && ramp[iz, ix] != 0)
        {
            float fx = x - ix, fz = z - iz; int d = ramp[iz, ix];
            float t = d == 1 ? fx : (d == 2 ? 1f - fx : (d == 3 ? fz : 1f - fz));
            return Mathf.Lerp(rampLo[iz, ix], rampHi[iz, ix], Mathf.Clamp01(t));
        }
        return fh[iz, ix];
    }

    float SurfaceY(float x, float z, float py)
    {
        if (fh == null) return 0f;
        int ix = Mathf.Clamp((int)x, 0, N - 1), iz = Mathf.Clamp((int)z, 0, N - 1);
        if (mp[iz, ix] == 9 && !EsPuerta(ix, iz))
        {
            float top = fh[iz, ix] + (coverH != null ? coverH[iz, ix] : .85f);
            if (py >= top - .45f) return top;
        }
        return SampleFloorY(x, z);
    }

    bool BlockedAt(float x, float z, float py)
    {
        int ix = (int)x, iz = (int)z;
        if (x < 0 || z < 0 || ix >= N || iz >= N) return true;
        int m = mp[iz, ix];
        if (m == 1) return true;
        if (m == 9)
        {
            if (EsPuerta(ix, iz)) return py < 2.5f;
            float top = (fh != null ? fh[iz, ix] : 0f) + (coverH != null ? coverH[iz, ix] : .85f);
            return py < top - .45f;
        }
        return SampleFloorY(x, z) > py + .50f;
    }

    float GroundHeightUnder(float x, float z, float py, float r)
    {
        float best = -99f;
        float[] ox = { 0, -r * .7f, r * .7f, 0, 0 };
        float[] oz = { 0, 0, 0, -r * .7f, r * .7f };
        for (int i = 0; i < 5; i++)
        {
            float sx0 = x + ox[i], sz0 = z + oz[i];
            if (BlockedAt(sx0, sz0, py + .05f)) continue;
            float sy0 = SurfaceY(sx0, sz0, py);
            if (sy0 <= py + .52f && sy0 > best) best = sy0;
        }
        return best > -50f ? best : SampleFloorY(x, z);
    }

    void Mv(ref float x, ref float z, float dx, float dz, float r)
    {
        if (!Solid(x + dx + Sgn(dx) * r, z - r * .9f) && !Solid(x + dx + Sgn(dx) * r, z + r * .9f)) x += dx;
        if (!Solid(x - r * .9f, z + dz + Sgn(dz) * r) && !Solid(x + r * .9f, z + dz + Sgn(dz) * r)) z += dz;
    }

    void Mv3D(ref float x, ref float z, float py, float dx, float dz, float r)
    {
        if (!BlockedAt(x + dx + Sgn(dx) * r, z - r * .85f, py) && !BlockedAt(x + dx + Sgn(dx) * r, z + r * .85f, py)) x += dx;
        if (!BlockedAt(x - r * .85f, z + dz + Sgn(dz) * r, py) && !BlockedAt(x + r * .85f, z + dz + Sgn(dz) * r, py)) z += dz;
    }

    void MvEnemy(ref float x, ref float y, ref float z, float dx, float dz, float r)
    {
        float py = y;
        // [Claude :)] los enemigos ya no se tiran a fosos/trincheras de los que no pueden salir
        if (!BlockedAt(x + dx + Sgn(dx) * r, z - r * .85f, py) && !BlockedAt(x + dx + Sgn(dx) * r, z + r * .85f, py) && !Cae(x + dx + Sgn(dx) * r, z, py)) x += dx;
        if (!BlockedAt(x - r * .85f, z + dz + Sgn(dz) * r, py) && !BlockedAt(x + r * .85f, z + dz + Sgn(dz) * r, py) && !Cae(x, z + dz + Sgn(dz) * r, py)) z += dz;
        y = SampleFloorY(x, z);
    }

    bool Los(float x0, float z0, float x1, float z1)
    {
        int n = Mathf.CeilToInt(Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / .15f);
        for (int i = 1; i < n; i++) if (Solid(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n)) return false;
        return true;
    }

    bool Los3D(float x0, float y0, float z0, float x1, float y1, float z1)
    {
        int n = Mathf.CeilToInt(Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0) + (z1 - z0) * (z1 - z0)) / .18f);
        for (int i = 1; i < n; i++)
        {
            float t = (float)i / n;
            float cx = x0 + (x1 - x0) * t, cy = y0 + (y1 - y0) * t, cz = z0 + (z1 - z0) * t;
            int ix = (int)cx, iz = (int)cz;
            if (cx < 0 || cz < 0 || ix >= N || iz >= N) return false;
            if (mp[iz, ix] == 1) return false;
            if (mp[iz, ix] == 9)
            {
                float top = (fh != null ? fh[iz, ix] : 0f) + (EsPuerta(ix, iz) ? 2.5f : (coverH != null ? coverH[iz, ix] : .9f));
                if (cy < top) return false;
            }
            if (fh != null && cy < SampleFloorY(cx, cz)) return false;
        }
        return true;
    }

    void Bfs()
    {
        if (fd == null || fd.GetLength(0) != N) fd = new int[N, N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) fd[y, x] = 1000000000;
        var q = new List<int>(N * N); int sx0 = Mathf.Clamp((int)Px, 0, N - 1), sz0 = Mathf.Clamp((int)Pz, 0, N - 1);
        fd[sz0, sx0] = 0; q.Add(sz0 * N + sx0);
        for (int i = 0; i < q.Count; i++)
        {
            int x = q[i] % N, y = q[i] / N;
            float curH = fh != null ? fh[y, x] : 0f;
            for (int k = 0; k < 4; k++)
            {
                int X = x + DX[k], Y = y + DZ[k];
                if (X < 0 || Y < 0 || X >= N || Y >= N) continue;
                bool pass = (mp[Y, X] == 0 || (mp[Y, X] == 9 && EsPuerta(X, Y)));
                if (pass && fh != null && ramp != null && ramp[Y, X] == 0 && ramp[y, x] == 0 && Mathf.Abs(fh[Y, X] - curH) > .65f) pass = false;
                if (pass && fd[Y, X] > 100000000) { fd[Y, X] = fd[y, x] + 1; q.Add(Y * N + X); }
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
        float u0 = ((DX[d] != 0 ? z : x) % 2) * .5f * rx, u1 = u0 + .5f * rx;
        mb.Quad(FP(x, z, d, 0, ya, off), FP(x, z, d, 1, ya, off), FP(x, z, d, 1, yb, off), FP(x, z, d, 0, yb, off), new Vector3(DX[d], 0, DZ[d]),
            new Vector2(u0, ya / 2.8f * ry), new Vector2(u1, ya / 2.8f * ry), new Vector2(u1, yb / 2.8f * ry), new Vector2(u0, yb / 2.8f * ry));
    }
    MB GetMB(Dictionary<Material, MB> d, Material m) { MB b; if (!d.TryGetValue(m, out b)) { b = new MB(); d[m] = b; } return b; }
    void Carve(int[,] zt, int x0, int y0, int x1, int y1)
    { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { if (noProp != null) noProp[y, x] = true; if (mp[y, x] == 1) { mp[y, x] = 0; zt[y, x] = 0; } } }

    void EnsureConnected(int sx, int sz, int[,] zt)
    {
        for (int pass = 0; pass < 40; pass++)
        {
            var vis = new bool[N, N];
            var q = new Queue<int>();
            var reach = new List<int>();
            sx = Mathf.Clamp(sx, 1, N - 2); sz = Mathf.Clamp(sz, 1, N - 2);
            mp[sz, sx] = 0;
            vis[sz, sx] = true; q.Enqueue(sz * N + sx);
            while (q.Count > 0)
            {
                int cur = q.Dequeue(); reach.Add(cur);
                int cx = cur % N, cz = cur / N;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + DX[d], nz = cz + DZ[d];
                    if (nx > 0 && nz > 0 && nx < N - 1 && nz < N - 1 && !vis[nz, nx] && mp[nz, nx] != 1)
                    { vis[nz, nx] = true; q.Enqueue(nz * N + nx); }
                }
            }
            int tx = -1, tz = -1;
            for (int z = 1; z < N - 1 && tx < 0; z++)
                for (int x = 1; x < N - 1; x++)
                    if (mp[z, x] != 1 && !vis[z, x]) { tx = x; tz = z; break; }
            if (tx < 0) break; // 100% conexo

            // Conecta el componente aislado con la celda alcanzable más cercana
            int bx = sx, bz = sz, bd = 1000000;
            foreach (int c in reach)
            {
                int rx = c % N, rz = c / N;
                int dist = Mathf.Abs(rx - tx) + Mathf.Abs(rz - tz);
                if (dist < bd) { bd = dist; bx = rx; bz = rz; }
            }
            int x0 = Mathf.Min(tx, bx), x1 = Mathf.Max(tx, bx);
            int z0 = Mathf.Min(tz, bz), z1 = Mathf.Max(tz, bz);
            for (int x = x0; x <= x1; x++) for (int dz = -1; dz <= 1; dz++)
                { int zz = Mathf.Clamp(tz + dz, 1, N - 2); if (mp[zz, x] == 1) { mp[zz, x] = 0; if (zt != null) zt[zz, x] = 0; } }
            for (int z = z0; z <= z1; z++) for (int dx = -1; dx <= 1; dx++)
                { int xx = Mathf.Clamp(bx + dx, 1, N - 2); if (mp[z, xx] == 1) { mp[z, xx] = 0; if (zt != null) zt[z, xx] = 0; } }
        }
    }

    void Gen()
    {
        foreach (var o in garbage) if (o != null) Destroy(o);
        garbage.Clear();
        if (worldRoot != null) Destroy(worldRoot.gameObject);
        if (dynRoot != null) Destroy(dynRoot.gameObject);
        worldRoot = new GameObject("World").transform; dynRoot = new GameObject("Dynamic").transform;
        var propRoot = new GameObject("Props").transform; propRoot.SetParent(worldRoot, false);
        en.Clear(); pk.Clear(); lampPos.Clear(); flagsWave.Clear(); elevs.Clear();

        EnsureThemeMats();
        Sector S = SEC[(lv - 1) % 4]; int lp = (lv - 1) / 4;
        int layout = new[] { 0, 1, 2, 3, 0, 1, 3, 3 }[(lv - 1) % 8];   // [Claude :)] el Chateau (acto 7) usaba el layout del Metro // 0: Depósito/Hangar en T, 1: Hotel Normandía en U, 2: Metro Diagonal en S, 3: Château de Merville en Cruz
        N = layout == 0 ? 68 : (layout == 1 ? 66 : (layout == 2 ? 66 : 64));
        mp = new int[N, N]; var zt = new int[N, N]; openSky = new bool[N, N]; noProp = new bool[N, N];
        fh = new float[N, N]; ramp = new int[N, N]; rampLo = new float[N, N]; rampHi = new float[N, N]; coverH = new float[N, N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { mp[y, x] = 1; zt[y, x] = -1; }
        var rm = new List<Room>(); var doors = new List<Door>();

        System.Func<int, int, int, int, int, bool, Room> AddRoom = (x0, y0, x1, y1, type, isLast) =>
        {
            x0 = Mathf.Clamp(x0, 2, N - 4); y0 = Mathf.Clamp(y0, 2, N - 4);
            x1 = Mathf.Clamp(x1, x0 + 3, N - 3); y1 = Mathf.Clamp(y1, y0 + 3, N - 3);
            var r = new Room { x0 = x0, y0 = y0, x1 = x1, y1 = y1, w = x1 - x0 + 1, h = y1 - y0 + 1, cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, t = type, last = isLast };
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { mp[y, x] = 0; zt[y, x] = type; }
            rm.Add(r); return r;
        };

        if (layout == 1)
        {
            // ACTO 2 / HOTEL NORMANDÍA (3 Pisos: Lobby + Jardín Central + Suites + Ático + Elevador)
            var lobby = AddRoom(16, 4, 46, 18, 0, false);
            var wingW1 = AddRoom(4, 20, 15, 34, 1, false);
            var wingW2 = AddRoom(4, 38, 15, 52, 4, false);
            var wingE1 = AddRoom(47, 20, 58, 34, 1, false);
            var wingE2 = AddRoom(47, 38, 58, 52, 2, false);
            var park = AddRoom(18, 20, 44, 39, 5, false);
            var suiteN = AddRoom(18, 42, 44, 56, 3, true);
            Carve(zt, 8, 12, 16, 22); Carve(zt, 46, 12, 54, 22);
            Carve(zt, 8, 34, 11, 38); Carve(zt, 51, 34, 54, 38);
            Carve(zt, 15, 29, 22, 31); Carve(zt, 40, 29, 47, 31);
            Carve(zt, 15, 48, 18, 50); Carve(zt, 44, 43, 47, 45);
            Carve(zt, 29, 39, 33, 42); Carve(zt, 29, 18, 33, 21);

            // Piso 2 (+2.4m): Balcón Mezzanine en Lobby y Ala Oeste, con escalera monumental
            Plat(18, 5, 25, 11, 2.4f); Escalera(26, 6, 0f, 2.4f);
            Plat(6, 22, 13, 28, 2.4f); Escalera(6, 29, 0f, 2.4f);
            // Piso 3 (+4.8m): Ático del Comandante junto a la suite norte
            Plat(20, 44, 28, 51, 4.8f); Escalera(29, 45, 2.4f, 4.8f);
            Plat(29, 44, 35, 51, 2.4f); Escalera(36, 45, 0f, 2.4f);
            // Elevador del Hotel (3 pisos: Lobby -> Mezzanine -> Ático)
            ElevadorMulti(38, 6, new[] { 0f, 2.4f, 4.8f }, new[] { "P1 · Lobby", "P2 · Suites", "P3 · Ático" });

            // Jardín central del hotel a cielo abierto
            for (int y = 20; y <= 39; y++) for (int x = 18; x <= 44; x++) openSky[y, x] = true;
            Prop(propRoot, "reception", 31, 10); mp[10, 31] = 9;
            Prop(propRoot, "fountain", 31, 30); mp[30, 31] = 9;
            foreach (int tx in new[] { 22, 40 }) foreach (int tz in new[] { 24, 35 }) { Prop(propRoot, "tree", tx, tz); mp[tz, tx] = 9; }
            foreach (int bx in new[] { 27, 35 }) { Prop(propRoot, "bench", bx, 26); mp[26, bx] = 9; Prop(propRoot, "bench", bx, 34); mp[34, bx] = 9; }
            Prop(propRoot, "lamp_post", 25, 22); mp[22, 25] = 9; Prop(propRoot, "lamp_post", 37, 37); mp[37, 37] = 9;
            foreach (int px in new[] { 20, 42 }) foreach (int pz in new[] { 8, 15 }) { Prop(propRoot, "pillar", px, pz); mp[pz, px] = 9; }
            // Mobiliario de hotel en habitaciones (camas y mesas)
            Prop(propRoot, "bed", 7, 42); mp[42, 7] = 9; Prop(propRoot, "bed", 12, 48); mp[48, 12] = 9;
            Prop(propRoot, "dining", 52, 25); mp[25, 52] = 9; Prop(propRoot, "dining", 52, 44); mp[44, 52] = 9;
        }
        else if (layout == 2)
        {
            // ACTO 3 / METRO DE CAEN (Vías hundidas con vagón de tren, andenes, pasarela superior y elevador)
            var ent = AddRoom(4, 4, 16, 16, 0, false);
            var platW = AddRoom(12, 18, 34, 32, 2, false);
            var hub = AddRoom(28, 26, 46, 44, 3, false);
            var platE = AddRoom(38, 40, 54, 54, 5, false);
            var sideN = AddRoom(10, 42, 22, 54, 4, false);
            var sideS = AddRoom(42, 10, 54, 22, 1, false);
            var vault = AddRoom(46, 48, 59, 59, 3, true);
            Carve(zt, 9, 16, 16, 22); Carve(zt, 24, 28, 28, 34);
            Carve(zt, 38, 36, 44, 42); Carve(zt, 50, 52, 54, 56);
            Carve(zt, 15, 32, 18, 42); Carve(zt, 42, 18, 46, 26);

            // Foso de vías (-0.75m) con rieles 3D, durmientes y Vagón de Metro estacionado
            for (int x = 14; x <= 32; x++) for (int y = 21; y <= 24; y++) fh[y, x] = -.75f;
            ramp[20, 18] = 4; rampLo[20, 18] = -.75f; rampHi[20, 18] = 0f; fh[20, 18] = -.38f;
            ConstruirVagonMetro(propRoot, 23f, -.75f, 23f);

            // Piso 2 (+2.4m): Pasarela superior sobre el andén + Piso 3 (+4.8m): Sala de Control
            Plat(14, 27, 26, 31, 2.4f); Escalera(27, 28, 0f, 2.4f);
            Plat(32, 34, 42, 42, 2.4f); Escalera(30, 36, 0f, 2.4f);
            Plat(34, 36, 40, 41, 4.8f); Escalera(28, 37, 2.4f, 4.8f);
            ElevadorMulti(42, 28, new[] { 0f, 2.4f, 4.8f }, new[] { "P1 · Andén", "P2 · Pasarela", "P3 · Control" });

            // Taquillas, bancos de estación y faroles
            Prop(propRoot, "reception", 10, 10); mp[10, 10] = 9;
            foreach (int bx in new[] { 18, 28 }) { Prop(propRoot, "bench", bx, 26); mp[26, bx] = 9; }
            Prop(propRoot, "lamp_post", 16, 26); mp[26, 16] = 9; Prop(propRoot, "lamp_post", 44, 46); mp[46, 44] = 9;
        }
        else if (layout == 0)
        {
            // ACTO 5 / EL DEPÓSITO DE MUNICIONES (Nave de carga con vagón blindado, pasarelas +2.4m, puente grúa +4.8m y montacargas)
            var entry = AddRoom(4, 24, 14, 38, 0, false);
            var mainBay = AddRoom(15, 18, 54, 44, 2, false);
            var northOf = AddRoom(24, 46, 42, 58, 3, false);
            var southBoiler = AddRoom(18, 4, 38, 16, 5, false);
            var eastLoad = AddRoom(50, 24, 60, 40, 3, true);
            Carve(zt, 14, 29, 16, 33); Carve(zt, 31, 44, 35, 46); Carve(zt, 26, 16, 30, 18); Carve(zt, 49, 29, 51, 35);

            // Foso de vías de carga y plataforma lateral
            for (int x = 20; x <= 46; x++) for (int y = 29; y <= 32; y++) fh[y, x] = -.7f;
            ramp[30, 19] = 2; rampLo[30, 19] = -.7f; rampHi[30, 19] = 0f; fh[30, 19] = -.35f;
            ramp[30, 47] = 1; rampLo[30, 47] = -.7f; rampHi[30, 47] = 0f; fh[30, 47] = -.35f;
            ConstruirVagonCarga(propRoot, 33f, -.7f, 31f);

            // Piso 2 (+2.4m): Pasarela de municiones + Piso 3 (+4.8m): Puente Grúa
            Plat(20, 19, 36, 24, 2.4f); Escalera(37, 20, 0f, 2.4f);
            Plat(22, 39, 38, 43, 2.4f); Escalera(39, 40, 0f, 2.4f);
            Plat(24, 20, 32, 23, 4.8f); Escalera(18, 20, 2.4f, 4.8f);
            ElevadorMulti(44, 20, new[] { 0f, 2.4f, 4.8f }, new[] { "P1 · Almacén", "P2 · Pasarela", "P3 · Grúa" });

            // Tragaluz bombardeado en el techo del depósito
            for (int y = 26; y <= 36; y++) for (int x = 28; x <= 42; x++) openSky[y, x] = true;
            Prop(propRoot, "flag_axis", 35, 36); mp[36, 35] = 9;
            foreach (int cx in new[] { 18, 48 }) foreach (int cz in new[] { 22, 38 }) { Prop(propRoot, "crate", cx, cz); mp[cz, cx] = 9; }
        }
        else
        {
            // ACTO 7 / CHÂTEAU DE MERVILLE (Gran Salón de Banquetes, Claustro Jardín, Galería +2.4m, Torreón +4.8m y Elevador)
            var gate = AddRoom(4, 24, 14, 34, 0, false);
            var greatHall = AddRoom(18, 18, 40, 40, 1, false);
            var libraryN = AddRoom(22, 43, 36, 56, 3, false);
            var cellarS = AddRoom(22, 4, 36, 15, 2, false);
            var chapel = AddRoom(8, 42, 18, 54, 4, false);
            var towerE = AddRoom(44, 22, 57, 38, 3, true);
            Carve(zt, 14, 27, 18, 31); Carve(zt, 27, 40, 31, 43); Carve(zt, 27, 15, 31, 18);
            Carve(zt, 18, 46, 22, 50); Carve(zt, 40, 28, 44, 32);

            // Piso 2 (+2.4m): Galería de madera del Gran Salón + Torreón nivel 2 y nivel 3 (+4.8m)
            Plat(19, 19, 26, 24, 2.4f); Escalera(27, 19, 0f, 2.4f);
            Plat(46, 24, 54, 35, 2.4f); Escalera(45, 24, 0f, 2.4f);
            Plat(48, 27, 55, 33, 4.8f); Escalera(46, 32, 2.4f, 4.8f);
            ElevadorMulti(45, 35, new[] { 0f, 2.4f, 4.8f }, new[] { "P1 · Gran Salón", "P2 · Galería", "P3 · Torreón" });

            // Claustro jardín aristocrático a cielo abierto
            for (int y = 24; y <= 35; y++) for (int x = 24; x <= 35; x++) openSky[y, x] = true;
            Prop(propRoot, "fountain", 29, 29); mp[29, 29] = 9;
            foreach (int tx in new[] { 25, 33 }) foreach (int tz in new[] { 25, 33 }) { Prop(propRoot, "tree", tx, tz); mp[tz, tx] = 9; }
            Prop(propRoot, "lamp_post", 29, 24); mp[24, 29] = 9; Prop(propRoot, "lamp_post", 29, 34); mp[34, 29] = 9;
            foreach (int px in new[] { 20, 38 }) foreach (int pz in new[] { 20, 38 }) { Prop(propRoot, "pillar", px, pz); mp[pz, px] = 9; }
            // Mesas de banquete en el Gran Salón y camas en aposentos
            foreach (int dx in new[] { 24, 34 }) { Prop(propRoot, "dining", dx, 20); mp[20, dx] = 9; Prop(propRoot, "dining", dx, 38); mp[38, dx] = 9; }
            Prop(propRoot, "bed", 11, 46); mp[46, 11] = 9; Prop(propRoot, "radio", 28, 49); mp[49, 28] = 9;
        }
        EnsureConnected(rm[0].cx, rm[0].cy, zt);

        // ---- paredes: el material depende de la sala que miran (malla combinada, sólo caras visibles)
        var mbs = new Dictionary<Material, MB>();
        for (int y = 1; y < N - 1; y++) for (int x = 1; x < N - 1; x++)
            {
                if (mp[y, x] != 1) continue;
                int t = -1, f = -1;
                for (int d = 0; d < 4; d++) if (mp[y + DZ[d], x + DX[d]] != 1) { t = Mathf.Max(t, zt[y + DZ[d], x + DX[d]]); if (f < 0) f = d; }
                if (t < 0) continue;
                Surf lo = TLo[t], up = TUp[t];
                Material loMt = layout == 1 ? (mHotelWall ?? lo.mt) : (layout == 2 ? (mMetroTile ?? lo.mt) : (layout == 0 ? (mRustMetal ?? lo.mt) : (mCastleStone ?? lo.mt)));
                Material upMt = layout == 1 ? (mHotelWall ?? up.mt) : (layout == 2 ? (mMetroTile ?? up.mt) : (layout == 0 ? (mRustMetal ?? up.mt) : (mCastleStone ?? up.mt)));
                for (int d = 0; d < 4; d++)
                {
                    if (mp[y + DZ[d], x + DX[d]] == 1) continue;
                    WallFace(GetMB(mbs, loMt), x, y, d, -.8f, 1.1f, 0, lo.rx, lo.ry * 1.4f);
                    WallFace(GetMB(mbs, upMt), x, y, d, 1.1f, CEIL_H, 0, up.rx, up.ry * 2.1f);
                    WallFace(GetMB(mbs, mTrim), x, y, d, 1.06f, 1.14f, .015f, 1, 1);
                }
                if (t != 2 && (x * 3 + y * 5) % 11 == 0)
                {
                    float py0 = fh[y + DZ[f], x + DX[f]] + 1.6f;
                    Vector3 cc = new Vector3(x + .5f + DX[f] * .515f, py0, y + .5f + DZ[f] * .515f), tg = DZ[f] != 0 ? Vector3.right : Vector3.forward, upv = Vector3.up * .56f;
                    GetMB(mbs, mPoster[(x + y) % 3]).Quad(cc - tg * .4f - upv, cc + tg * .4f - upv, cc + tg * .4f + upv, cc - tg * .4f + upv, new Vector3(DX[f], 0, DZ[f]));
                }
            }
        // suelo 3D por celda (con rampas y desniveles), techo alto y parquet
        Vector3 nUp = Vector3.up;
        Material themeFloor = layout == 1 ? (mMarble ?? mFloor) : (layout == 2 ? sCon.mt : (layout == 0 ? mFloor : (mCastleStone ?? mFloor)));
        Material themeWood = layout == 1 ? (mCarpet ?? mFw) : (layout == 3 ? (mOakFloor ?? mFw) : mFw);
        BuildFloorMesh(mbs, themeFloor, sCon.mt, themeWood, rm);
        bool hasOpenSky = false;
        var ceilMb = GetMB(mbs, mCeil);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            if (openSky[y, x])
            {
                hasOpenSky = true;
                if (mp[y, x] != 1 && (layout == 1 || layout == 3) && ramp[y, x] == 0)
                    GetMB(mbs, mGrass).Quad(new Vector3(x, fh[y, x] + .016f, y), new Vector3(x + 1, fh[y, x] + .016f, y), new Vector3(x + 1, fh[y, x] + .016f, y + 1), new Vector3(x, fh[y, x] + .016f, y + 1), nUp,
                        new Vector2(x * .5f, y * .5f), new Vector2((x + 1) * .5f, y * .5f), new Vector2((x + 1) * .5f, (y + 1) * .5f), new Vector2(x * .5f, (y + 1) * .5f));
            }
            else if (mp[y, x] != 1)
            {
                ceilMb.Quad(new Vector3(x, CEIL_H, y), new Vector3(x + 1, CEIL_H, y), new Vector3(x + 1, CEIL_H, y + 1), new Vector3(x, CEIL_H, y + 1), Vector3.down,
                    new Vector2(x * .5f, y * .5f), new Vector2((x + 1) * .5f, y * .5f), new Vector2((x + 1) * .5f, (y + 1) * .5f), new Vector2(x * .5f, (y + 1) * .5f));
            }
        }
        for (int y = 1; y < N - 1; y++) for (int x = 4; x < N - 1; x += 4) if (mp[y, x] != 1 && !openSky[y, x]) GetMB(mbs, mTrim).Box(new Vector3(x + .5f, CEIL_H - .13f, y + .5f), new Vector3(.24f, .26f, 1));
        // marcos de hormigón armado Regelbau (pasos anchos de 5 casillas)
        foreach (var d in doors)
        {
            if (mp[d.z, d.x] == 1) continue;
            var fb = GetMB(mbs, mFrame);
            if (d.d == 0)
            {
                if (mp[d.z - 2, d.x] == 1 || mp[d.z + 2, d.x] == 1) continue;
                fb.Box(new Vector3(d.x + .5f, 4.4f, d.z + .5f), new Vector3(.65f, 2.4f, 5.1f));
                fb.Box(new Vector3(d.x + .5f, 1.6f, d.z - 2), new Vector3(.35f, 3.2f, .35f));
                fb.Box(new Vector3(d.x + .5f, 1.6f, d.z + 3), new Vector3(.35f, 3.2f, .35f));
            }
            else
            {
                if (mp[d.z, d.x - 2] == 1 || mp[d.z, d.x + 2] == 1) continue;
                fb.Box(new Vector3(d.x + .5f, 4.4f, d.z + .5f), new Vector3(5.1f, 2.4f, .65f));
                fb.Box(new Vector3(d.x - 2, 1.6f, d.z + .5f), new Vector3(.35f, 3.2f, .35f));
                fb.Box(new Vector3(d.x + 3, 1.6f, d.z + .5f), new Vector3(.35f, 3.2f, .35f));
            }
        }

        // ---- mobiliario
        string[][] kinds = { new[] { "sand", "dragon", "crate" }, new[] { "bunk", "crate" }, new[] { "crate", "barrel", "hedgehog" }, new[] { "radio", "crate" }, new[] { "med" }, new[] { "sand", "barrel", "flak" } };
        foreach (var r in rm)
        {
            string[] K = kinds[r.t]; int n = 0; AddLamps(r);   // [Claude :)] antes colgaban lamparas en el aire sobre los patios
            for (int y = r.y0; y <= r.y1; y++) for (int x = r.x0; x <= r.x1; x++)
                {
                    bool e = x == r.x0 || x == r.x1, f = y == r.y0 || y == r.y1; if (!e && !f) continue;
                    if ((e && Mathf.Abs(y - r.cy) <= 1) || (f && Mathf.Abs(x - r.cx) <= 1)) continue;
                    if (r.t == 1 && !e) continue; if ((x + y) % 3 != 0) continue;
                    if (ramp[y, x] != 0 || noProp[y, x]) continue;   // [Claude :)] el mobiliario ya no estrecha las puertas
                    mp[y, x] = 9; Prop(propRoot, K[n++ % K.Length], x, y); Cover(x, y, coverH[y, x]);
                }
            if (r.t == 3 && ramp[r.cy, r.cx] == 0)
            {
                float ty = fh[r.cy, r.cx];
                for (int k = -1; k <= 1; k++) { mp[r.cy, r.cx + k] = 9; coverH[r.cy, r.cx + k] = .8f; }
                Bx(propRoot, mWD, 2.9f, .8f, .9f, r.cx + .5f, ty + .4f, r.cy + .5f); for (int q = -1; q <= 1; q++) Cover(r.cx + q, r.cy, .8f);
                GetMB(mbs, mPoster[1]).Quad(new Vector3(r.cx + .5f - 1.2f, ty + .81f, r.cy + .5f - .375f), new Vector3(r.cx + .5f + 1.2f, ty + .81f, r.cy + .5f - .375f), new Vector3(r.cx + .5f + 1.2f, ty + .81f, r.cy + .5f + .375f), new Vector3(r.cx + .5f - 1.2f, ty + .81f, r.cy + .5f + .375f), nUp);
                // Fichas tácticas de avance sobre el mapa del puesto de mando
                Bx(propRoot, GetRingMat(), .12f, .08f, .12f, r.cx + .1f, ty + .85f, r.cy + .4f);
                Bx(propRoot, GetRingMat(), .12f, .08f, .12f, r.cx + .75f, ty + .85f, r.cy + .6f);
                Bx(propRoot, mExit, .14f, .09f, .14f, r.cx + .45f, ty + .85f, r.cy + .35f);
            }
            // Estandarte colgante de la Wehrmacht en salas principales y búnkeres
            if (r.w >= 7)
            {
                float bz = r.y1 + .95f;
                if (mp[r.y1 + 1, r.cx] == 1)
                {
                    Bx(propRoot, mDK, 1.3f, .06f, .06f, r.cx + .5f, CEIL_H - .55f, bz);
                    Prim(PrimitiveType.Sphere, propRoot, mLamp, new Vector3(r.cx + .5f - .68f, CEIL_H - .55f, bz), Vector3.one * .1f);
                    Prim(PrimitiveType.Sphere, propRoot, mLamp, new Vector3(r.cx + .5f + .68f, CEIL_H - .55f, bz), Vector3.one * .1f);
                    CreateWavingFlag(propRoot, GetFlagAxisMat(), new Vector3(r.cx + .5f, CEIL_H - .58f, bz), 1.1f, 2.4f, true);
                }
                // Tubería de ventilación superior del búnker
                Cy(propRoot, mSTL, .11f, r.w - 1.5f, r.cx + .5f, CEIL_H - .24f, r.y0 + .45f).localRotation = Quaternion.Euler(0, 0, 90);
            }
        }
        // lámparas (geometría)
        foreach (var lpz in lampPos)
        {
            Cy(propRoot, mDK, .012f, .35f, lpz.x, lpz.y, lpz.z).localRotation = Quaternion.identity;
            Prim(PrimitiveType.Cylinder, propRoot, mDK, new Vector3(lpz.x, lpz.y - .14f, lpz.z), new Vector3(.4f, .03f, .4f));
            Prim(PrimitiveType.Sphere, propRoot, mLamp, new Vector3(lpz.x, lpz.y - .2f, lpz.z), new Vector3(.12f, .12f, .12f));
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
        Room E = rm[rm.Count - 1]; EXT = new Vector2(E.x1 + .5f, E.cy + .5f); float ax = E.x1 + .92f, ey0 = SampleFloorY(EXT.x, EXT.y);
        var xb = GetMB(mbs, mExit);
        xb.Box(new Vector3(ax, ey0 + 1.5f, EXT.y - .6f), new Vector3(.15f, 3, .15f)); xb.Box(new Vector3(ax, ey0 + 1.5f, EXT.y + .6f), new Vector3(.15f, 3, .15f)); xb.Box(new Vector3(ax, ey0 + 2.9f, EXT.y), new Vector3(.15f, .15f, 1.3f));
        var gm = MatSprite(null, new Color(.24f, 1f, .48f, .28f)); garbage.Add(gm);
        var gl = Prim(PrimitiveType.Quad, worldRoot, gm, new Vector3(ax, ey0 + 1.5f, EXT.y), new Vector3(1.1f, 2.8f, 1)); gl.localRotation = Quaternion.Euler(0, 90, 0);
        var exL = new GameObject("ExitLight"); exL.transform.SetParent(worldRoot, false); exL.transform.position = new Vector3(ax - .8f, ey0 + 1.8f, EXT.y);
        var el = exL.AddComponent<Light>(); el.type = LightType.Point; el.color = Hx(0x3dff7a); el.range = 9; el.intensity = 1.6f; el.cullingMask = ~(1 << VML);

        // ---- construir mallas combinadas
        foreach (var kv in mbs)
        {
            var ms = kv.Value.Build(); garbage.Add(ms);
            var go = new GameObject("Geo"); go.transform.SetParent(worldRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = ms; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = kv.Key;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true; go.AddComponent<MeshCollider>().sharedMesh = ms;
        }
        try { StaticBatchingUtility.Combine(propRoot.gameObject); } catch (System.Exception) { }

        // ---- jugador
        Room s0 = rm[0]; Px = s0.cx + .5f; Pz = s0.cy + .5f; Py = SampleFloorY(Px, Pz); vy = 0; grounded = true; yaw = PI / 2; pit = 0;
        seen = new bool[N, N]; Bfs();
        if (hasOpenSky)
        {
            skyMoon = new GameObject("LunaPatio").AddComponent<Light>(); skyMoon.transform.SetParent(worldRoot, false);
            skyMoon.type = LightType.Directional; skyMoon.cullingMask = ~(1 << VML);
            skyMoon.shadows = hq ? LightShadows.Soft : LightShadows.None;
            ApplySky(layout == 1 ? 2 : (layout == 0 ? 1 : 0), false);
            cam.farClipPlane = 420f;
            RenderSettings.fogDensity = .014f;
        }
        else
        {
            RenderSettings.fogColor = S.fog; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = .035f;
            skyExterior = false; skyDome = null; skyMoon = null;
            RenderSettings.skybox = null; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = S.fog;
            RenderSettings.ambientLight = new Color(.26f, .26f, .21f);
        }
    }

    void BuildFloorMesh(Dictionary<Material, MB> mbs, Material fl, Material stepM, Material woodM, List<Room> rm)
    {
        Vector3 nUp = Vector3.up;
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++)
        {
            if (mp[z, x] == 1) continue;
            float h0 = fh[z, x];
            if (ramp[z, x] != 0)
            {
                int d = ramp[z, x]; float lo = rampLo[z, x], hi = rampHi[z, x];
                float y00 = d == 1 || d == 3 ? lo : hi, y10 = d == 2 || d == 3 ? lo : hi;
                float y01 = d == 1 || d == 4 ? lo : hi, y11 = d == 2 || d == 4 ? lo : hi;
                if (d == 1) { y00 = y01 = lo; y10 = y11 = hi; }
                else if (d == 2) { y00 = y01 = hi; y10 = y11 = lo; }
                else if (d == 3) { y00 = y10 = lo; y01 = y11 = hi; }
                else { y00 = y10 = hi; y01 = y11 = lo; }
                Vector3 v00 = new Vector3(x, y00, z), v10 = new Vector3(x + 1, y10, z), v11 = new Vector3(x + 1, y11, z + 1), v01 = new Vector3(x, y01, z + 1);
                Vector3 rn = Vector3.Cross(v10 - v00, v01 - v00).normalized; if (rn.y < 0) rn = -rn;
                GetMB(mbs, woodM).Quad(v00, v10, v11, v01, rn,
                    new Vector2(x * .5f, z * .5f), new Vector2((x + 1) * .5f, z * .5f), new Vector2((x + 1) * .5f, (z + 1) * .5f), new Vector2(x * .5f, (z + 1) * .5f));
                var sm = GetMB(mbs, stepM);
                sm.Quad(new Vector3(x, -1, z), new Vector3(x + 1, -1, z), v10, v00, Vector3.back);
                sm.Quad(new Vector3(x, -1, z + 1), new Vector3(x + 1, -1, z + 1), v11, v01, Vector3.forward);
                sm.Quad(new Vector3(x, -1, z), new Vector3(x, -1, z + 1), v01, v00, Vector3.left);
                sm.Quad(new Vector3(x + 1, -1, z), new Vector3(x + 1, -1, z + 1), v11, v10, Vector3.right);
            }
            else
            {
                GetMB(mbs, fl).Quad(new Vector3(x, h0, z), new Vector3(x + 1, h0, z), new Vector3(x + 1, h0, z + 1), new Vector3(x, h0, z + 1), nUp,
                    new Vector2(x * .5f, z * .5f), new Vector2((x + 1) * .5f, z * .5f), new Vector2((x + 1) * .5f, (z + 1) * .5f), new Vector2(x * .5f, (z + 1) * .5f));
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], nz = z + DZ[d];
                    if (nx < 0 || nz < 0 || nx >= N || nz >= N || mp[nz, nx] == 1 || ramp[nz, nx] != 0) continue;
                    float nh = fh[nz, nx];
                    if (h0 > nh + .01f) WallFace(GetMB(mbs, stepM), x, z, d, nh, h0, 0, 1, Mathf.Max(.4f, (h0 - nh) * .8f));
                }
            }
        }
        if (rm != null) foreach (var r in rm) if (TFw[r.t])
            for (int z = r.y0; z <= r.y1; z++) for (int x = r.x0; x <= r.x1; x++)
                if (mp[z, x] != 1 && ramp[z, x] == 0)
                    GetMB(mbs, woodM).Quad(new Vector3(x, fh[z, x] + .012f, z), new Vector3(x + 1, fh[z, x] + .012f, z), new Vector3(x + 1, fh[z, x] + .012f, z + 1), new Vector3(x, fh[z, x] + .012f, z + 1), nUp,
                        new Vector2(x * .5f, z * .5f), new Vector2((x + 1) * .5f, z * .5f), new Vector2((x + 1) * .5f, (z + 1) * .5f), new Vector2(x * .5f, (z + 1) * .5f));
    }

    void Prop(Transform par, string k, int x, int y)
    {
        float fy = fh != null ? fh[y, x] : 0f;
        var g = new GameObject("prop").transform; g.SetParent(par, false); g.position = new Vector3(x + .5f, fy, y + .5f);
        float ch = .85f;
        if (k == "crate")
        {
            int pisos = R(2) == 0 ? 2 : 1; ch = pisos == 2 ? 1.52f : .86f;
            for (int c = 0; c < pisos; c++)
            {
                float t = c == 0 ? .86f : .66f, alt = c == 0 ? .43f : 1.19f, h = t / 2;
                Bx(g, mCrate, t, t, t, 0, alt, 0);
                for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2)
                { Bx(g, mFrame, .08f, t + .04f, .08f, a * h, alt, b * h); Bx(g, mFrame, t, .07f, .07f, 0, alt + a * h, b * h); Bx(g, mFrame, .07f, .07f, t, a * h, alt + b * h, 0); }
                Bx(g, mFrame, t * 1.15f, .06f, .04f, 0, alt, h + .01f).localRotation = Quaternion.Euler(0, 0, 45);
            }
            g.rotation = Quaternion.Euler(0, RF(-.3f, .3f) * RD, 0);
        }
        else if (k == "barrel")
        {
            ch = 1.0f;
            T(g, GetBarrelMat(), "barril", 0, 0, 0, 1, 1, 1);
            foreach (float alt in new[] { .04f, .32f, .68f, .96f }) T(g, alt > .5f && alt < .9f ? GetRingMat() : mSTL, "aro", 0, alt, 0, alt > .1f && alt < .9f ? 1.07f : 1, 1, alt > .1f && alt < .9f ? 1.07f : 1);
            T(g, mDK, "esfera", .14f, 1.005f, 0, .09f, .04f, .09f);
        }
        else if (k == "sand")
        {
            ch = .65f;
            var sm = GetSandMat();
            for (int r = 0; r < 3; r++) for (int j = 0; j < 3 - r; j++)
                T(g, sm, "saco", -.34f + j * .34f + r * .17f, .11f + r * .19f, RF(-.02f, .02f), .38f, .22f, .34f).localRotation = Quaternion.Euler(0, RF(-8, 8), RF(-4, 4));
            g.rotation = Quaternion.Euler(0, 90 * R(2), 0);
        }
        else if (k == "bunk")
        {
            ch = 1.5f;
            for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) Bx(g, mFrame, .07f, 1.5f, .07f, a * .42f, .75f, b * .42f);
            foreach (float hh in new[] { .4f, 1.1f }) { Bx(g, mFrame, .88f, .08f, .88f, 0, hh, 0); Bx(g, mOlive, .8f, .1f, .8f, 0, hh + .08f, 0); }
        }
        else if (k == "hedgehog")
        {
            ch = 1.05f;
            for (int i = 0; i < 3; i++)
            {
                var beam = Bx(g, mSTL, .12f, 1.25f, .12f, 0, .52f, 0);
                beam.localRotation = Quaternion.Euler(i == 0 ? 45 : (i == 1 ? -45 : 0), i * 60f, i == 2 ? 45 : 0);
            }
        }
        else if (k == "dragon")
        {
            ch = 1.05f;
            Bx(g, sCon.mt, .88f, .42f, .88f, 0, .21f, 0);
            Bx(g, sCon.mt, .62f, .42f, .62f, 0, .60f, 0);
            Bx(g, sCon.mt, .34f, .28f, .34f, 0, .92f, 0);
        }
        else if (k == "flak")
        {
            ch = 1.25f;
            Bx(g, sCon.mt, .92f, .45f, .92f, 0, .225f, 0);
            Bx(g, mSTL, .42f, .5f, .42f, 0, .7f, 0);
            Bx(g, mDK, .65f, .55f, .08f, 0, .98f, .22f);
            Cy(g, mSTL, .04f, .95f, 0, 1.02f, .45f).localRotation = Quaternion.Euler(78, 0, 0);
        }
        else if (k == "radio")
        {
            ch = 1.2f;
            Bx(g, mWD, .85f, .65f, .6f, 0, .325f, 0);
            Bx(g, mSTL, .68f, .48f, .42f, 0, .89f, 0);
            Bx(g, mLamp, .12f, .08f, .04f, -.15f, .96f, .22f);
            Bx(g, mExit, .12f, .08f, .04f, .15f, .96f, .22f);
            Cy(g, mDK, .012f, .75f, .24f, 1.45f, -.1f).localRotation = Quaternion.identity;
        }
        else if (k == "flag_axis" || k == "flag_allied")
        {
            ch = 1.1f;
            Bx(g, sCon.mt, .65f, .32f, .65f, 0, .16f, 0);
            Bx(g, mDK, .36f, .12f, .36f, 0, .36f, 0);
            Cy(g, mSTL, .045f, 4.6f, 0, 2.35f, 0).localRotation = Quaternion.identity;
            Cy(g, mDK, .009f, 4.2f, .06f, 2.35f, 0).localRotation = Quaternion.identity; // driza
            // Remate metálico superior y anillas de sujeción
            Prim(PrimitiveType.Sphere, g, mLamp, new Vector3(0, 4.72f, 0), new Vector3(.14f, .2f, .14f));
            Bx(g, mSTL, .08f, .03f, .08f, .03f, 4.35f, 0);
            Bx(g, mSTL, .08f, .03f, .08f, .03f, 3.50f, 0);
            Material fm = k == "flag_allied" ? GetFlagAlliedMat() : GetFlagAxisMat();
            CreateWavingFlag(g, fm, new Vector3(.04f, 3.92f, 0), 1.85f, .96f, false);
        }
        else if (k == "higgins")
        {
            ch = 1.15f;
            Bx(g, mOlive, 1.88f, .55f, 3.65f, 0, .28f, 0);
            Bx(g, mSTL, 1.94f, .12f, 3.68f, 0, .98f, 0); // borda metálica
            Bx(g, mOlive, .16f, .76f, 3.4f, -.86f, .68f, 0);
            Bx(g, mOlive, .16f, .76f, 3.4f, .86f, .68f, 0);
            Bx(g, mSTL, 1.6f, .12f, 1.3f, 0, .14f, 2.28f).localRotation = Quaternion.Euler(14, 0, 0); // rampa caída
            for (int r = -2; r <= 2; r++) Bx(g, mDK, 1.45f, .04f, .06f, 0, .22f - r * .02f, 1.95f + r * .22f); // peldaños rampa
            Bx(g, mWD, 1.52f, .08f, 2.65f, 0, .56f, -.2f); // cubierta madera
            Bx(g, mDK, .6f, .52f, .68f, 0, .86f, -1.35f); // puesto de timonel
            Cy(g, mSTL, .18f, .04f, 0, 1.05f, -1.02f).localRotation = Quaternion.Euler(70, 0, 0); // timón
            Cy(g, mDK, .025f, .55f, -.72f, 1.18f, -1.1f).localRotation = Quaternion.Euler(65, 0, 0); // montaje Breda/Browning
            Cy(g, mDK, .025f, .55f, .72f, 1.18f, -1.1f).localRotation = Quaternion.Euler(65, 0, 0);
            Bx(g, GetRingMat(), .28f, .28f, .06f, -.96f, .68f, -.6f); // salvavidas rojo
        }
        else if (k == "radar")
        {
            ch = 1.5f;
            Bx(g, sCon.mt, 1.1f, .85f, 1.1f, 0, .425f, 0);
            Bx(g, mExit, .24f, .18f, .04f, 0, .55f, .56f); // pantalla radar verde
            Cy(g, mSTL, .14f, 1.4f, 0, 1.45f, 0).localRotation = Quaternion.identity;
            for (int i = -1; i <= 1; i += 2) Limb(g, mDK, new Vector3(i * .35f, .85f, 0), new Vector3(0, 1.95f, 0), .04f);
            var dish = Bx(g, mSTL, 1.65f, 1.25f, .12f, 0, 2.38f, 0);
            dish.localRotation = Quaternion.Euler(-22, 25, 0);
            for (int r = -1; r <= 1; r++) Bx(g, mDK, 1.68f, .04f, .14f, 0, 2.38f + r * .38f, 0).localRotation = Quaternion.Euler(-22, 25, 0);
            Cy(g, mDK, .03f, .78f, -.18f, 2.48f, .38f).localRotation = Quaternion.Euler(70, 0, 0);
        }
        else if (k == "searchlight")
        {
            ch = 1.2f;
            Bx(g, mDK, .82f, .25f, .82f, 0, .125f, 0);
            Limb(g, mSTL, new Vector3(-.28f, .25f, 0), new Vector3(-.28f, 1.18f, 0), .035f);
            Limb(g, mSTL, new Vector3(.28f, .25f, 0), new Vector3(.28f, 1.18f, 0), .035f);
            var drum = Cy(g, mOlive, .38f, .58f, 0, 1.22f, 0);
            drum.localRotation = Quaternion.Euler(55, 0, 0);
            Bx(g, mLamp, .54f, .54f, .06f, 0, 1.39f, .25f).localRotation = Quaternion.Euler(-35, 0, 0);
            Bx(g, mSTL, .58f, .04f, .04f, 0, 1.39f, .29f).localRotation = Quaternion.Euler(-35, 0, 0);
            Bx(g, mSTL, .04f, .58f, .04f, 0, 1.39f, .29f).localRotation = Quaternion.Euler(-35, 0, 0);
        }
        else if (k == "reception")
        {
            ch = 1.05f;
            Bx(g, mOakFloor != null ? mOakFloor : mWD, .94f, .98f, .65f, 0, .49f, 0);
            Bx(g, mMarble != null ? mMarble : sTile.mt, .98f, .08f, .72f, 0, 1.02f, 0);
            Bx(g, mLamp, .14f, .18f, .14f, -.25f, 1.15f, 0);
            Bx(g, mRing != null ? mRing : mFrame, .24f, .04f, .32f, .2f, 1.08f, 0); // libro de huéspedes
        }
        else if (k == "dining")
        {
            ch = .85f;
            Bx(g, mWD, .88f, .08f, .88f, 0, .74f, 0);
            Bx(g, GetSheetMat(), .82f, .04f, .82f, 0, .8f, 0);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                Bx(g, mFrame, .07f, .72f, .07f, a * .36f, .36f, b * .36f);
            Bx(g, mLamp, .08f, .18f, .08f, 0, .91f, 0);
        }
        else if (k == "pillar")
        {
            ch = 3.2f;
            Bx(g, mMarble != null ? mMarble : sCon.mt, .75f, .35f, .75f, 0, .175f, 0);
            Cy(g, mMarble != null ? mMarble : sCon.mt, .26f, 4.6f, 0, 2.5f, 0).localRotation = Quaternion.identity;
        }
        else if (k == "tree")
        {
            ch = 2.6f;
            Cy(g, mWD, .16f, 2.3f, 0, 1.15f, 0).localRotation = Quaternion.identity;
            Material fm = mFoliage != null ? mFoliage : mOlive;
            Prim(PrimitiveType.Sphere, g, fm, new Vector3(0, 2.65f, 0), new Vector3(1.85f, 1.55f, 1.85f));
            Prim(PrimitiveType.Sphere, g, fm, new Vector3(.45f, 2.35f, .35f), new Vector3(1.25f, 1.15f, 1.25f));
            Prim(PrimitiveType.Sphere, g, fm, new Vector3(-.45f, 2.4f, -.35f), new Vector3(1.2f, 1.1f, 1.2f));
        }
        else if (k == "fountain")
        {
            ch = 1.0f;
            Material st = mMarble != null ? mMarble : sCon.mt;
            Material wt = mWater != null ? mWater : sTile.mt;
            Cy(g, st, .92f, .38f, 0, .19f, 0).localRotation = Quaternion.identity;
            Cy(g, wt, .8f, .1f, 0, .36f, 0).localRotation = Quaternion.identity;
            Cy(g, st, .18f, 1.05f, 0, .62f, 0).localRotation = Quaternion.identity;
            Cy(g, st, .42f, .12f, 0, 1.05f, 0).localRotation = Quaternion.identity;
            Prim(PrimitiveType.Sphere, g, wt, new Vector3(0, 1.25f, 0), Vector3.one * .26f);
        }
        else if (k == "bench")
        {
            ch = .65f;
            Bx(g, mWD, .92f, .08f, .42f, 0, .42f, 0);
            Bx(g, mWD, .92f, .36f, .07f, 0, .66f, -.17f);
            Bx(g, mDK, .08f, .42f, .4f, -.38f, .21f, 0);
            Bx(g, mDK, .08f, .42f, .4f, .38f, .21f, 0);
        }
        else if (k == "lamp_post")
        {
            ch = 2.8f;
            Bx(g, mDK, .32f, .35f, .32f, 0, .175f, 0);
            Cy(g, mDK, .05f, 3.1f, 0, 1.75f, 0).localRotation = Quaternion.identity;
            Bx(g, mLamp, .24f, .3f, .24f, 0, 3.45f, 0);
            Bx(g, mDK, .32f, .08f, .32f, 0, 3.63f, 0);
        }
        else { ch = .65f; Bx(g, GetBedMat(), .85f, .4f, .9f, 0, .35f, 0); Bx(g, GetSheetMat(), .8f, .1f, .85f, 0, .58f, 0); Bx(g, GetPillowMat(), .82f, .12f, .5f, 0, .62f, .2f); }
        if (coverH != null) coverH[y, x] = ch;
        { var pcol = g.gameObject.AddComponent<BoxCollider>(); pcol.center = new Vector3(0, ch / 2f, 0); pcol.size = new Vector3(.95f, ch, .95f); }   // [Claude :)] pilares, arboles, fuentes... ahora frenan balas y granadas
        Biselar(g);
    }
    Material mBarrel, mRing, mSand, mBed, mSheet, mPillow, mFlagAxis, mFlagAllied;
    Material mHotelWall, mCarpet, mMarble, mMetroTile, mRustMetal, mCastleStone, mOakFloor, mGrass, mFoliage, mWater;
    bool[,] openSky;
    void EnsureThemeMats()
    {
        if (mHotelWall != null) return;
        var c = new Cv(512).Clear(Hx(0x6e2629));
        for (int x = 0; x < 512; x += 24) c.Rect(x, 0, 4, 512, Hx(0x5a1d20));
        c.Grain(14f, 8f, .14f, Color.black);
        c.Rect(0, 380, 512, 132, Hx(0x3b2416)); // zócalo de madera noble
        c.Rect(0, 372, 512, 8, Hx(0xc29b48));   // moldura dorada
        mHotelWall = MatTex(c.Tex(), .18f);

        c = new Cv(512).Clear(Hx(0x7c181e));
        c.Grain(28f, 28f, .22f, Color.black);
        c.Rect(0, 0, 512, 22, Hx(0xc8a24a)); c.Rect(0, 490, 512, 22, Hx(0xc8a24a));
        c.Rect(0, 240, 512, 32, new Color(0, 0, 0, .12f));
        mCarpet = MatTex(c.Tex(), .04f);

        c = new Cv(512).Clear(Hx(0xdcd6c8));
        c.Grain(6f, 6f, .22f, Hx(0x9a9488));
        for (int i = 0; i < 512; i += 128) { c.Rect(i, 0, 3, 512, new Color(0, 0, 0, .18f)); c.Rect(0, i, 512, 3, new Color(0, 0, 0, .18f)); }
        mMarble = MatTex(c.Tex(), .55f);

        c = new Cv(512).Clear(Hx(0xc8d0cc));
        c.Grain(10f, 10f, .1f, Color.black);
        for (int y = 0; y < 512; y += 32) c.Rect(0, y, 512, 2, new Color(0, 0, 0, .26f));
        for (int x = 0; x < 512; x += 64) c.Rect(x, 0, 2, 512, new Color(0, 0, 0, .22f));
        c.Rect(0, 420, 512, 92, Hx(0x28483a)); // franja verde metro antiguo
        mMetroTile = MatTex(c.Tex(), .48f);

        c = new Cv(512).Clear(Hx(0x3a4248));
        for (int x = 0; x < 512; x += 16) { c.Rect(x, 0, 5, 512, new Color(0, 0, 0, .25f)); c.Rect(x + 6, 0, 4, 512, new Color(1, 1, 1, .08f)); }
        c.Grain(16f, 16f, .25f, Hx(0x5a3622));
        mRustMetal = MatTex(c.Tex(), .42f); mRustMetal.SetFloat("_Metallic", .55f);

        c = new Cv(512).Clear(Hx(0x767064));
        c.Grain(12f, 12f, .28f, Hx(0x3e3a32));
        for (int y = 0; y < 512; y += 64)
        {
            c.Rect(0, y, 512, 4, new Color(0, 0, 0, .35f));
            int off = (y / 64) % 2 == 0 ? 0 : 64;
            for (int x = off; x < 512; x += 128) c.Rect(x, y, 4, 64, new Color(0, 0, 0, .32f));
        }
        mCastleStone = MatTex(c.Tex(), .12f);

        c = new Cv(512).Clear(Hx(0x4b2e1b));
        c.Grain(36f, 6f, .24f, Hx(0x24140a));
        for (int y = 0; y < 512; y += 32) c.Rect(0, y, 512, 2, new Color(0, 0, 0, .3f));
        mOakFloor = MatTex(c.Tex(), .36f);

        c = new Cv(512).Clear(Hx(0x2b4523));
        c.Grain(26f, 26f, .32f, Hx(0x1a2c15));
        c.Noise(12000, .09f);
        mGrass = MatTex(c.Tex(), .04f);

        c = new Cv(256).Clear(Hx(0x223b1c));
        c.Grain(18f, 18f, .3f, Hx(0x12220e));
        mFoliage = MatTex(c.Tex(), .05f);

        mWater = MatC(Hx(0x245874), .85f, .1f);
    }
    Material GetFlagAxisMat()
    {
        if (mFlagAxis != null) return mFlagAxis;
        var c = new Cv(512, 256).Clear(Hx(0x881818));
        // Trama textil y pliegues diagonales suaves
        for (int x = 0; x < 512; x += 2) c.Rect(x, 0, 1, 256, new Color(0, 0, 0, x % 4 == 0 ? .06f : .02f));
        for (int y = 0; y < 256; y += 3) c.Rect(0, y, 512, 1, new Color(1, 1, 1, .025f));
        c.Grain(22f, 12f, .18f, Color.black);
        // Bandas militares de Reichskriegsflagge (blanco/negro) sin símbolos prohibidos
        c.Rect(0, 112, 512, 32, Hx(0x161616));
        c.Rect(0, 118, 512, 20, Hx(0xe6dfd0));
        c.Rect(240, 0, 32, 256, Hx(0x161616));
        c.Rect(246, 0, 20, 256, Hx(0xe6dfd0));
        // Disco central y Balkenkreuz de la Wehrmacht
        c.Circ(256, 128, 76, Hx(0xe6dfd0));
        c.Circ(256, 128, 68, Hx(0x151515));
        c.Circ(256, 128, 63, Hx(0xe6dfd0));
        c.Rect(242, 76, 28, 104, Hx(0x141414));
        c.Rect(204, 114, 104, 28, Hx(0x141414));
        c.Rect(248, 82, 16, 92, Hx(0xe6dfd0));
        c.Rect(210, 120, 92, 16, Hx(0xe6dfd0));
        c.Rect(252, 87, 8, 82, Hx(0x141414));
        c.Rect(215, 124, 82, 8, Hx(0x141414));
        // Cruz de Hierro en esquina superior izquierda (cantón)
        c.Rect(42, 26, 44, 44, Hx(0x151515));
        c.Rect(58, 30, 12, 36, Hx(0xe6dfd0));
        c.Rect(46, 42, 36, 12, Hx(0xe6dfd0));
        c.Rect(61, 33, 6, 30, Hx(0x151515));
        c.Rect(49, 45, 30, 6, Hx(0x151515));
        // Borde cosido oscuro
        c.Rect(0, 0, 512, 5, Hx(0x281010)); c.Rect(0, 251, 512, 5, Hx(0x281010));
        mFlagAxis = MatTex(c.Tex(), .12f);
        return mFlagAxis;
    }
    Material GetFlagAlliedMat()
    {
        if (mFlagAllied != null) return mFlagAllied;
        var c = new Cv(512, 256).Clear(Hx(0x19315c));
        for (int x = 0; x < 512; x += 2) c.Rect(x, 0, 1, 256, new Color(0, 0, 0, x % 4 == 0 ? .06f : .02f));
        for (int y = 0; y < 256; y += 3) c.Rect(0, y, 512, 1, new Color(1, 1, 1, .025f));
        c.Grain(22f, 12f, .18f, Color.black);
        // Franjas blancas y negras de invasión (Día D) y emblema aliado
        c.Rect(0, 0, 512, 34, Hx(0xe4decb));
        c.Rect(0, 222, 512, 34, Hx(0xe4decb));
        c.Rect(0, 34, 512, 12, Hx(0x141414));
        c.Rect(0, 210, 512, 12, Hx(0x141414));
        c.Rect(0, 96, 512, 64, Hx(0x9b2222));
        c.Circ(256, 128, 52, Hx(0x19315c));
        c.Circ(256, 128, 44, Hx(0xebe5d3));
        c.Circ(256, 128, 36, Hx(0x19315c));
        // Estrella aliada de 5 puntas aproximada
        c.Circ(256, 128, 16, Hx(0xebe5d3));
        c.Rect(251, 96, 10, 64, Hx(0xebe5d3));
        c.Rect(224, 122, 64, 12, Hx(0xebe5d3));
        c.Line(234, 152, 278, 104, 10, Hx(0xebe5d3));
        c.Line(234, 104, 278, 152, 10, Hx(0xebe5d3));
        mFlagAllied = MatTex(c.Tex(), .12f);
        return mFlagAllied;
    }

    Transform CreateWavingFlag(Transform par, Material mat, Vector3 pos, float w, float h, bool vertical)
    {
        const int SX = 14, SY = 7;
        var go = new GameObject("WavingFlag");
        go.transform.SetParent(par, false);
        go.transform.localPosition = pos;
        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        int cols = SX + 1, rows = SY + 1;
        var verts = new Vector3[cols * rows * 2];
        var norms = new Vector3[cols * rows * 2];
        var uvs = new Vector2[cols * rows * 2];
        var tris = new int[SX * SY * 12];
        for (int iy = 0; iy < rows; iy++)
        {
            float v = iy / (float)SY;
            for (int ix = 0; ix < cols; ix++)
            {
                float u = ix / (float)SX;
                Vector3 p = vertical
                    ? new Vector3((u - .5f) * w, -v * h, 0)
                    : new Vector3(u * w, (v - .5f) * h, 0);
                int i0 = iy * cols + ix;
                int i1 = cols * rows + i0;
                verts[i0] = p; verts[i1] = p;
                norms[i0] = Vector3.back; norms[i1] = Vector3.forward;
                uvs[i0] = new Vector2(u, v); uvs[i1] = new Vector2(1f - u, v);
            }
        }
        int ti = 0, off = cols * rows;
        for (int iy = 0; iy < SY; iy++)
            for (int ix = 0; ix < SX; ix++)
            {
                int a = iy * cols + ix, b = a + 1, c = a + cols, d = c + 1;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                int a2 = off + a, b2 = off + b, c2 = off + c, d2 = off + d;
                tris[ti++] = a2; tris[ti++] = b2; tris[ti++] = c2;
                tris[ti++] = b2; tris[ti++] = d2; tris[ti++] = c2;
            }
        var ms = new Mesh();
        ms.vertices = verts; ms.normals = norms; ms.uv = uvs; ms.triangles = tris;
        ms.RecalculateBounds();
        mf.sharedMesh = ms;
        garbage.Add(ms);
        flagsWave.Add(new WavingFlag { mesh = ms, baseV = (Vector3[])verts.Clone(), w = w, h = h, ph = Random.value * 6.28f, vertical = vertical });
        return go.transform;
    }
    Material GetBarrelMat() { if (mBarrel == null) mBarrel = MatC(Hx(0x3b4a2c), .5f, .5f); return mBarrel; }
    Material GetRingMat() { if (mRing == null) mRing = MatC(Hx(0xb3261e), .5f, .4f); return mRing; }
    Material GetSandMat() { if (mSand == null) mSand = MatC(Hx(0x8b7a50), 1, 0); return mSand; }
    Material GetBedMat() { if (mBed == null) mBed = MatC(Hx(0xd8d6c8), .7f, 0); return mBed; }
    Material GetSheetMat() { if (mSheet == null) mSheet = MatC(Hx(0xe6e2d2), .9f, 0); return mSheet; }
    Material GetPillowMat() { if (mPillow == null) mPillow = MatC(Hx(0x8a9a78), 1, 0); return mPillow; }

    // ------------------------------------------------------------------ enemigos / objetos (modelos 3D detallados WWII)
    Material sOffU, sStrap;
    Material GetOffMat() { if (sOffU == null) sOffU = MatEm(Hx(0x3a4236), Color.black); return sOffU; }
    Material GetStrapMat() { if (sStrap == null) sStrap = MatEm(Hx(0x1f1914), Color.black); return sStrap; }

    void Spawn(float x, float z, bool off)
    {
        float ey = SampleFloorY(x, z);
        var e = new Enemy { x = x, y = ey, z = z, homeX = x, homeZ = z, lastX = x, lastZ = z, patAng = Random.value * 6.28f, patT = RF(1f, 3f), strafeDir = Random.value < .5f ? 1f : -1f, strafeT = RF(.6f, 1.8f), hp = off ? 95 : 60, o = off, t = .8f + Random.value, ph = Random.value * 6, nader = !off && Random.value < .4f, grenT = RF(6f, 14f) };
        var g = new GameObject(off ? "Oficial" : "Soldado").transform; g.SetParent(dynRoot, false); g.position = new Vector3(x, ey, z);
        Material uni = off ? GetOffMat() : sU, lth = GetStrapMat();

        // torso anatómico, faldón de guerrera, cuello y cabeza esculpida
        T(g, uni, "torso", 0, .9f, 0, 1.02f, 1.02f, .64f);
        Bx(g, uni, .42f, .24f, .28f, 0, .82f, 0); // faldón inferior de la guerrera
        T(g, sS, "miembro", 0, 1.50f, 0, .12f, .1f, .12f);
        Bx(g, uni, .18f, .06f, .16f, 0, 1.48f, 0); // cuello de la guerrera
        // cabeza: cráneo, mandíbula, nariz, orejas, cejas y ojos
        T(g, sS, "esfera", 0, 1.68f, 0, .23f, .26f, .24f);
        Bx(g, sS, .15f, .1f, .14f, 0, 1.60f, .03f); // mandíbula
        Bx(g, sS, .034f, .065f, .05f, 0, 1.66f, .125f); // nariz
        for (int i = -1; i <= 1; i += 2)
        {
            Bx(g, sS, .03f, .07f, .04f, i * .115f, 1.67f, -.01f); // orejas
            Bx(g, sB, .042f, .016f, .02f, i * .048f, 1.71f, .112f); // cejas
            Bx(g, sB, .022f, .018f, .02f, i * .045f, 1.685f, .112f); // ojos
            // correaje Y (Tragegestell), cartucheras y hombreras
            Bx(g, uni, .14f, .035f, .09f, i * .22f, 1.46f, 0); // hombreras
            if (off) Bx(g, sBuck, .12f, .025f, .07f, i * .22f, 1.475f, 0); // galones de oficial
            Bx(g, off ? sBuck : sK, .085f, .045f, .03f, i * .07f, 1.48f, .11f); // insignias de cuello
            Bx(g, lth, .042f, .52f, .025f, i * .125f, 1.22f, .155f); // tirantes frontales
            Bx(g, lth, .042f, .44f, .025f, i * .11f, 1.25f, -.145f); // tirantes espalda
            if (!off) Bx(g, lth, .14f, .12f, .085f, i * .14f, .96f, .175f); // cartucheras triples MP40/Kar98
        }
        for (int i = 0; i < 4; i++) T(g, sBuck, "esfera", 0, 1.42f - i * .11f, .165f, .024f, .024f, .02f); // botones
        Bx(g, lth, .47f, .075f, .32f, 0, .92f, 0); // cinturón
        Bx(g, sBuck, .095f, .078f, .025f, 0, .92f, .168f); // hebilla Wehrmacht

        if (off)
        {
            // Gorra de plato (Schirmmütze) con visera, banda oscura, barboquejo y águila/escarapela
            T(g, sH, "gorra", 0, 1.76f, 0, 1.04f, 1.04f, 1.04f);
            Cy(g, sB, .135f, .05f, 0, 1.78f, 0).localRotation = Quaternion.identity;
            Bx(g, sB, .22f, .02f, .12f, 0, 1.765f, .155f); // visera
            Bx(g, sBuck, .23f, .016f, .02f, 0, 1.79f, .135f); // cordón plateado/dorado
            Bx(g, sBuck, .045f, .045f, .02f, 0, 1.84f, .158f); // emblema
            Bx(g, lth, .1f, .18f, .12f, -.22f, .88f, .02f); // funda de pistola P38 en cadera
            Bx(g, lth, .14f, .18f, .07f, .21f, .88f, -.05f); // portamapas (Kartentasche)
        }
        else
        {
            // Casco Stahlhelm M40 con ala trasera, barboquejo y equipo dorsal completo
            T(g, sH, "casco", 0, 1.72f, -.01f, 1.03f, 1.03f, 1.1f);
            Bx(g, lth, .22f, .02f, .025f, 0, 1.60f, .105f); // barboquejo bajo barbilla
            Bx(g, uni, .32f, .28f, .13f, 0, 1.24f, -.22f); // macuto de asalto (Sturmgepäck)
            Bx(g, sK, .24f, .16f, .12f, -.05f, .96f, -.21f); // bolsa de pan (Brotbeutel)
            Cy(g, sH, .062f, .27f, 0, 1.08f, -.25f).localRotation = Quaternion.Euler(0, 0, 90); // bote máscara de gas
            Cy(g, sK, .045f, .14f, .14f, .94f, -.20f).localRotation = Quaternion.identity; // cantimplora
        }

        Transform Lim(float lx, float ly) { var p = new GameObject("l").transform; p.SetParent(g, false); p.localPosition = new Vector3(lx, ly, 0); return p; }
        Transform lL = Lim(-.13f, .9f), lR = Lim(.13f, .9f), aL = Lim(-.31f, 1.43f), aR = Lim(.31f, 1.43f);
        foreach (var l in new[] { lL, lR })
        {
            T(l, uni, "miembro", 0, -.2f, 0, .205f, .44f, .215f);
            T(l, uni, "esfera", 0, -.43f, .005f, .155f, .155f, .165f);
            T(l, lth, "miembro", 0, -.63f, 0, .165f, .42f, .175f); // caña alta de bota Marschstiefel
            Bx(l, sB, .155f, .105f, .28f, 0, -.84f, .05f); // bota
            Bx(l, sB, .16f, .03f, .1f, 0, -.88f, -.04f); // tacón
        }
        foreach (var a in new[] { aL, aR })
        {
            T(a, uni, "esfera", 0, -.02f, 0, .175f, .175f, .175f);
            T(a, uni, "miembro", 0, -.15f, 0, .14f, .3f, .145f);
            T(a, uni, "miembro", 0, -.40f, 0, .115f, .27f, .125f);
            Bx(a, uni, .115f, .04f, .115f, 0, -.51f, 0); // bocamanga
            T(a, sS, "esfera", 0, -.57f, .01f, .088f, .11f, .098f); // mano
        }

        // Arma 3D detallada en manos del enemigo (P38 para oficial, MP40/Kar98 para soldado)
        var gn = new GameObject("gun").transform; gn.SetParent(aR, false); gn.localPosition = new Vector3(0, -.55f, .12f);
        if (off)
        {
            Bx(gn, sB, .03f, .04f, .2f, 0, .02f, .08f);
            Cy(gn, sB, .01f, .12f, 0, .025f, .18f);
            Bx(gn, lth, .032f, .09f, .045f, 0, -.04f, .01f);
        }
        else
        {
            Bx(gn, sK, .045f, .085f, .28f, 0, -.02f, -.08f);
            Bx(gn, sB, .055f, .072f, .30f, 0, 0, .18f);
            Cy(gn, sB, .014f, .34f, 0, .012f, .48f);
            Bx(gn, sB, .012f, .035f, .012f, 0, .045f, .62f);
            Bx(gn, sB, .026f, .18f, .042f, 0, -.11f, .21f); // cargador MP40
            Bx(gn, lth, .02f, .02f, .36f, .026f, -.03f, .15f); // correa del arma
        }
        Biselar(g);
        e.g = g; e.lL = lL; e.lR = lR; e.aL = aL; e.aR = aR; e.rends = g.GetComponentsInChildren<Renderer>();
        en.Add(e);
    }
    void SetFlash(Enemy e, bool on)
    { if (e.flashOn == on) return; e.flashOn = on; var b = on ? mpbOn : mpbOff; foreach (var r in e.rends) r.SetPropertyBlock(b); }

    void MakePickup(float x, float z, bool ammo)
    {
        var o = new GameObject(ammo ? "Municion" : "Botiquin").transform; o.SetParent(dynRoot, false);
        if (ammo)
        {
            // Caja metálica de munición con refuerzos, asa, cierre y balas 3D de latón
            Bx(o, GetAmmoMat(), .44f, .22f, .30f, 0, .11f, 0);
            Bx(o, mSTL, .46f, .035f, .32f, 0, .20f, 0);
            Bx(o, mDK, .08f, .06f, .03f, 0, .15f, .155f);
            Bx(o, GetYellowMat(), .34f, .04f, .02f, 0, .11f, .152f);
            for (int b = -2; b <= 2; b++)
            {
                Cy(o, sBuck, .016f, .08f, b * .055f, .24f, 0).localRotation = Quaternion.identity;
                Cy(o, mSTL, .012f, .03f, b * .055f, .29f, 0).localRotation = Quaternion.identity;
            }
        }
        else
        {
            // Maletín médico 3D con tapa biselada, asa, cierres metálicos y cruz roja en relieve
            Bx(o, GetBedMat(), .38f, .18f, .28f, 0, .09f, 0);
            Bx(o, GetBedMat(), .36f, .05f, .26f, 0, .195f, 0);
            Bx(o, mSTL, .12f, .025f, .03f, 0, .23f, 0);
            Bx(o, mSTL, .04f, .04f, .02f, -.11f, .14f, .145f);
            Bx(o, mSTL, .04f, .04f, .02f, .11f, .14f, .145f);
            Bx(o, GetRingMat(), .055f, .018f, .18f, 0, .222f, 0);
            Bx(o, GetRingMat(), .18f, .018f, .055f, 0, .222f, 0);
            Bx(o, GetRingMat(), .045f, .10f, .018f, 0, .10f, .145f);
            Bx(o, GetRingMat(), .10f, .045f, .018f, 0, .10f, .145f);
        }
        float py0 = SampleFloorY(x, z); o.position = new Vector3(x, py0 + .35f, z); pk.Add(new Pickup { x = x, y = py0, z = z, ammo = ammo, o = o });
    }
    Material mAmmo, mYellow;
    Material GetAmmoMat() { if (mAmmo == null) mAmmo = MatC(Hx(0x4b5232), .8f, .1f); return mAmmo; }
    Material GetYellowMat() { if (mYellow == null) mYellow = MatC(Hx(0xd8c24a), .6f, 0); return mYellow; }

    // ================================================================== AUDIO PROCEDURAL + CARGA DE CARPETA "SFX"
    static readonly string[] SFX_NAMES = { "RELOAD", "FIRE1", "FIRE2", "NAZIALARM", "NAZIDEATH", "NAZITALKING", "GRAB" };
    Dictionary<string, AudioClip> extSfx = new Dictionary<string, AudioClip>();
    bool sfxLoaded; float naziTalkT = 4f;

    void LoadExternalSfx()
    {
        if (sfxLoaded) return; sfxLoaded = true;
        // 1) Buscar en Resources/SFX (funciona en Editor y Builds)
        try
        {
            var resClips = Resources.LoadAll<AudioClip>("SFX");
            if (resClips != null)
                foreach (var rc in resClips)
                    if (rc != null) extSfx[rc.name.ToUpperInvariant()] = rc;
            foreach (var nm in SFX_NAMES)
                if (!extSfx.ContainsKey(nm))
                {
                    var rc = Resources.Load<AudioClip>("SFX/" + nm);
                    if (rc != null) extSfx[nm] = rc;
                }
        }
        catch { }

        // 2) Buscar en carpeta "SFX" junto al script, en Assets/SFX o en directorio actual
        var dirs = new List<string>();
        try { string sd = System.IO.Path.GetDirectoryName(AquiScript()); if (!string.IsNullOrEmpty(sd)) dirs.Add(System.IO.Path.Combine(sd, "SFX")); } catch { }
        dirs.Add(System.IO.Path.Combine(Application.dataPath, "SFX"));
        dirs.Add(System.IO.Path.Combine(Application.dataPath, "Resources/SFX"));
        dirs.Add(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "SFX"));

        foreach (var dir in dirs)
        {
            if (string.IsNullOrEmpty(dir) || !System.IO.Directory.Exists(dir)) continue;
            string[] files;
            try { files = System.IO.Directory.GetFiles(dir); } catch { continue; }
            foreach (var f in files)
            {
                string key = System.IO.Path.GetFileNameWithoutExtension(f).ToUpperInvariant();
                if (System.Array.IndexOf(SFX_NAMES, key) < 0 || extSfx.ContainsKey(key)) continue;
                string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".wav")
                {
                    var wc = LoadWavClip(key, f);
                    if (wc != null) extSfx[key] = wc;
                }
                else if (ext == ".ogg" || ext == ".mp3" || ext == ".aiff" || ext == ".aif")
                {
                    StartCoroutine(LoadAudioFileRoutine(key, f));
                }
            }
        }
    }

    System.Collections.IEnumerator LoadAudioFileRoutine(string key, string path)
    {
        string url = new System.Uri(path).AbsoluteUri;
        using (var req = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(url, AudioType.UNKNOWN))
        {
            yield return req.SendWebRequest();
            if (!req.isNetworkError && !req.isHttpError)
            {
                var c = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(req);
                if (c != null) { c.name = key; extSfx[key] = c; }
            }
        }
    }

    static AudioClip LoadWavClip(string name, string path)
    {
        try
        {
            byte[] b = System.IO.File.ReadAllBytes(path);
            if (b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F') return null;
            int ch = 1, sr = 44100, bps = 16, pos = 12, dataPos = -1, dataLen = 0;
            while (pos + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int sz = System.BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt " && pos + 24 <= b.Length)
                {
                    ch = System.BitConverter.ToInt16(b, pos + 10);
                    sr = System.BitConverter.ToInt32(b, pos + 12);
                    bps = System.BitConverter.ToInt16(b, pos + 22);
                }
                else if (id == "data") { dataPos = pos + 8; dataLen = Mathf.Min(sz, b.Length - dataPos); break; }
                pos += 8 + sz + (sz & 1);
            }
            if (dataPos < 0 || dataLen <= 0 || ch <= 0) return null;
            int bytesPerSample = Mathf.Max(1, bps / 8);
            int totalSamples = dataLen / bytesPerSample;
            var samples = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                int off = dataPos + i * bytesPerSample;
                if (bps == 8) samples[i] = (b[off] - 128) / 128f;
                else if (bps == 16) samples[i] = System.BitConverter.ToInt16(b, off) / 32768f;
                else if (bps == 24)
                {
                    int v = (b[off] | (b[off + 1] << 8) | (b[off + 2] << 16));
                    if ((v & 0x800000) != 0) v |= unchecked((int)0xFF000000);
                    samples[i] = v / 8388608f;
                }
                else if (bps == 32) samples[i] = System.BitConverter.ToSingle(b, off);
            }
            var clip = AudioClip.Create(name, totalSamples / ch, ch, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }
        catch { return null; }
    }

    AudioClip GetSfx(string name, AudioClip fallback = null)
    {
        AudioClip c;
        if (extSfx.TryGetValue(name, out c) && c != null) return c;
        return fallback;
    }
    AudioClip MakeClip(string key, float dur, System.Func<int, int, float[]> gen)
    {
        AudioClip c;
        if (clips.TryGetValue(key, out c)) return c;
        int sr = 44100;
        float[] data = gen(sr, Mathf.Max(64, (int)(sr * dur)));
        c = AudioClip.Create(key, data.Length, 1, sr, false);
        c.SetData(data, 0);
        clips[key] = c;
        return c;
    }

    static float SoftClip(float x) { return x / (1f + Mathf.Abs(x)); }

    void PlayClip(AudioClip c, float v) { if (aud != null && c != null) aud.PlayOneShot(c, v); }
    void PlayClip3D(AudioClip c, Vector3 pos, float v) { if (c != null) AudioSource.PlayClipAtPoint(c, pos, v); }

    AudioClip BuildGunClip(int w, bool silenced, bool indoor)
    {
        string key = "gun_" + w + "_" + (silenced ? 1 : 0) + "_" + (indoor ? 1 : 0);
        float dur = silenced ? .22f : (w == 2 || w == 4 ? .55f : .36f);
        return MakeClip(key, dur, (sr, n) =>
        {
            var data = new float[n];
            float fStart = w == 2 ? 125f : (w == 4 || w == 7 ? 155f : (w == 1 || w == 5 ? 250f : 200f));
            float fEnd = w == 2 ? 32f : (w == 4 || w == 7 ? 38f : 65f);
            float ph = 0f, lp = 0f, hp0 = 0f, prevX = 0f;
            float lpCut = silenced ? .16f : (w == 2 ? .32f : .58f);
            int d1 = (int)(sr * .013f), d2 = (int)(sr * .027f), d3 = (int)(sr * .043f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * (silenced ? 24f : (w == 2 ? 7.5f : 11f)));
                float fq = Mathf.Lerp(fEnd, fStart, Mathf.Exp(-t * 32f));
                ph += 2f * PI * fq / sr;
                float punch = Mathf.Sin(ph) * Mathf.Exp(-t * (silenced ? 35f : 18f)) * (silenced ? .45f : .85f);
                float noise = Random.value * 2f - 1f;
                lp += lpCut * (noise - lp);
                hp0 = .85f * (hp0 + noise - prevX); prevX = noise;
                float crack = hp0 * Mathf.Exp(-t * (silenced ? 180f : 95f)) * (silenced ? .25f : .95f);
                float body = lp * env * (silenced ? .35f : .9f);
                float mech = Mathf.Sin(2f * PI * 2400f * t) * Mathf.Exp(-t * 140f) * (w == 1 || w == 5 ? .35f : .18f);
                float s = punch + crack + body + mech;
                if (indoor && !silenced)
                {
                    if (i >= d1) s += data[i - d1] * .28f;
                    if (i >= d2) s += data[i - d2] * .18f;
                    if (i >= d3) s += data[i - d3] * .11f;
                }
                data[i] = SoftClip(s * 1.35f);
            }
            return data;
        });
    }

    AudioClip BuildExplosionClip()
    {
        return MakeClip("boom_ww2", 1.4f, (sr, n) =>
        {
            var data = new float[n];
            float ph = 0f, lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float fq = Mathf.Lerp(20f, 75f, Mathf.Exp(-t * 6f));
                ph += 2f * PI * fq / sr;
                float sub = Mathf.Sin(ph) * Mathf.Exp(-t * 2.8f) * 1.1f;
                float nz = Random.value * 2f - 1f;
                lp += .08f * (nz - lp);
                lp2 += .35f * (nz - lp2);
                float crackle = lp2 * Mathf.Exp(-t * 5.5f) * (.5f + .5f * Mathf.Sin(t * 90f));
                float rumble = lp * Mathf.Exp(-t * 1.9f) * 1.3f;
                data[i] = SoftClip((sub + crackle + rumble) * 1.2f);
            }
            return data;
        });
    }

    AudioClip BuildStepClip(bool indoor)
    {
        return MakeClip(indoor ? "step_in" : "step_out", .11f, (sr, n) =>
        {
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float heel = Mathf.Exp(-t * 55f) * Mathf.Sin(2f * PI * (indoor ? 135f : 95f) * t);
                float toe = t > .028f ? Mathf.Exp(-(t - .028f) * 65f) * Mathf.Sin(2f * PI * (indoor ? 175f : 115f) * t) * .7f : 0f;
                float nz = Random.value * 2f - 1f;
                lp += (indoor ? .22f : .42f) * (nz - lp);
                float grit = lp * Mathf.Exp(-t * (indoor ? 42f : 28f)) * (indoor ? .35f : .65f);
                data[i] = SoftClip(heel + toe + grit);
            }
            return data;
        });
    }

    AudioClip BuildAlarmClip()
    {
        return MakeClip("alarm_klaxon", .65f, (sr, n) =>
        {
            var data = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float fq = 370f + 150f * Mathf.Sin(PI * t / .65f);
                ph += 2f * PI * fq / sr;
                float horn = Mathf.Sin(ph) + .45f * Mathf.Sin(ph * 2f) + .25f * Mathf.Sin(ph * 3f);
                float env = Mathf.Sin(PI * t / .65f);
                data[i] = SoftClip(horn * env * .35f);
            }
            return data;
        });
    }

    AudioClip BuildReloadClip(bool start)
    {
        return MakeClip(start ? "rel_out" : "rel_in", .14f, (sr, n) =>
        {
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f1 = start ? 1400f : 1950f, f2 = start ? 2300f : 3100f;
                float click = (Mathf.Sin(2f * PI * f1 * t) + .6f * Mathf.Sin(2f * PI * f2 * t)) * Mathf.Exp(-t * 48f);
                float slide = (Random.value * 2f - 1f) * Mathf.Exp(-t * 35f) * .25f;
                data[i] = SoftClip((click + slide) * .7f);
            }
            return data;
        });
    }

    void Sfx(float d, float v, float fq)
    {
        if (aud == null) return;
        string key = d + "_" + fq;
        var c = MakeClip(key, d, (sr, n) =>
        {
            var data = new float[n];
            float a = Mathf.Clamp01(2 * PI * fq / sr), y = 0;
            for (int i = 0; i < n; i++) { float x = (Random.value * 2 - 1) * Mathf.Pow(1 - (float)i / n, 3); y += a * (x - y); data[i] = Mathf.Clamp(y * 2f, -1, 1); }
            return data;
        });
        aud.PlayOneShot(c, v);
    }

    // ================================================================== LÓGICA
    void Say(string t) { msg = t; msgT = 2.6f; }
    void Lock() { if (EsMovil()) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; } else { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } }
    void Free() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    void Show(string t, string x, string b, System.Action fn) { Free(); cardT = t; cardX = x; cardB = b; cardAct = fn; }

    void NewGame() { cheatGod = cheatAmmo = cheatClip = cheatPos = false; wp = 0; rel = 0; AMM = new int[,] { { 30, 90 }, { 8, 40 }, { 6, 30 }, { 20, 80 }, { 5, 25 }, { 8, 48 }, { 30, 120 }, { 10, 50 }, { 30, 120 }, { 30, 120 }, { 8, 48 }, { 1, 5 } }; gren = 4; hp = 100; mag = 30; res = 90; kills = 0; headshots = 0; campaignT = 0f; vy = 0f; grounded = true; LoadScene(); }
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
        if (cheatGod) return;   // IDDQD
        if (playerTurret != null && n > 0) n = Mathf.Max(1, Mathf.RoundToInt(n * .65f));   // escudo blindado de la torreta
        if (n > 0) n = Mathf.Max(1, Mathf.RoundToInt(n * DIF_DMG[dif]));   // [Claude :)] dificultad (F6)
        hp -= n; hurt = .5f; Sfx(.14f, .45f, 300);
        if (hp <= 0)
        {
            state = St.Dead;
            Show("CAÍDO EN COMBATE", "Bajas: " + kills + "\nSector alcanzado: " + lv + "\n\nTu escuadra recogerá tu placa.", "Reintentar sector", delegate { Reintentar(); });   // [Claude :)] antes morir te mandaba al sector 1
        }
    }

    void Tick(float dt)
    {
        TT += dt; campaignT += dt;
        bool movil = EsMovil();
        if (movil) TouchTick(dt);
        bool locked = movil ? !Paused() : (Cursor.lockState == CursorLockMode.Locked);
        if (locked && !movil)
        {
            float k = MOUSE_SENS * (1 - ads * .5f), mx = Input.GetAxisRaw("Mouse X"), my = Input.GetAxisRaw("Mouse Y");
            yaw += mx * k; pit = Mathf.Clamp(pit + my * k * (invY ? -1 : 1), -1.3f, 1.3f); sx -= mx * 10; sy += my * 10;
        }
        else if (!movil && Input.GetMouseButtonDown(0)) Lock();
        bool down = movil ? touchFire : (Input.GetMouseButton(0) && locked);
        adsOn = movil ? touchAds : (Input.GetMouseButton(1) && locked);
        ExtraTick(dt);

        if (playerTurret == null)
        {
        bool mSprint = movil ? (joyVec.magnitude > .85f) : Input.GetKey(KeyCode.LeftShift);
        float sp = (mSprint ? 4.4f : 2.9f) * dt * (1 - ads * .4f);
        float f = movil ? joyVec.y : (((Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1 : 0) - ((Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1 : 0));
        float s = movil ? joyVec.x : ((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0));
        float l = Mathf.Sqrt(f * f + s * s); if (l < .0001f) l = 1; else if (movil && l < 1f) l = 1f;
        yaw += ((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0)) * 2.2f * dt;
        float fx = Mathf.Sin(yaw), fz = Mathf.Cos(yaw), rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw);
        float mvx = (fx * f + rx * s) / l * sp, mvz = (fz * f + rz * s) / l * sp;
        if (cheatClip) MoverClip(mvx, mvz);
        else Mv3D(ref Px, ref Pz, Py, mvx, mvz, .28f);

        // Salto 3D con Espacio + gravedad + aterrizaje sobre cajas y plataformas
        float curGround = GroundHeightUnder(Px, Pz, Py, .28f);
        if (Py <= curGround + .04f && vy <= .1f) { grounded = true; coyoteT = .12f; }
        else { grounded = false; coyoteT = Mathf.Max(0, coyoteT - dt); }
        if (locked && (Input.GetKeyDown(KeyCode.Space) || touchJump)) { jumpBufT = .12f; touchJump = false; }
        else jumpBufT = Mathf.Max(0, jumpBufT - dt);
        if (jumpBufT > 0 && (grounded || coyoteT > 0))
        {
            vy = 7.4f; grounded = false; coyoteT = 0; jumpBufT = 0; agach = 0;
            PlayClip(BuildStepClip(!horizon), .35f);
        }
        vy -= 20f * dt;
        Py += vy * dt;
        if (!horizon && Py + 1.8f > CEIL_H) { Py = CEIL_H - 1.8f; if (vy > 0) vy = 0; }
        float newGround = GroundHeightUnder(Px, Pz, Py, .28f);
        if (Py <= newGround)
        {
            if (vy < -3.5f) { landDip = Mathf.Clamp(-vy * .018f, .03f, .18f); PlayClip(BuildStepClip(!horizon), Mathf.Clamp01(-vy / 12f) * .55f); }
            if (vy < -9.5f) Damage((int)((-vy - 8.5f) * 7f));   // caídas desde plataformas altas duelen
            Py = newGround; vy = 0; grounded = true;
        }
        landDip = Mathf.MoveTowards(landDip, 0, dt * 1.1f);

        if ((f != 0 || s != 0) && grounded) bob += dt * (Input.GetKey(KeyCode.LeftShift) ? 12 : 8.5f);
        for (int y = -5; y <= 5; y++) for (int x = -5; x <= 5; x++) { int X = (int)Px + x, Y = (int)Pz + y; if (X >= 0 && Y >= 0 && X < N && Y < N) seen[Y, X] = true; }

        fireT -= dt; rec = Mathf.Max(0, rec - dt * 7); flT -= dt; sw = Mathf.Max(0, sw - dt); hurt = Mathf.Max(0, hurt - dt); hitT -= dt; msgT -= dt; trT -= dt;
        ads += ((adsOn ? 1 : 0) - ads) * Mathf.Min(1, dt * 11);
        WeaponDef W = WP[wp];
        if ((Input.GetKeyDown(KeyCode.R) || touchReload) && rel <= 0 && mag < W.mx && res > 0) { rel = W.rl; touchReload = false; }
        touchReload = false;
        if (rel > 0) { rel -= dt; if (rel <= 0) { rel = 0; int k = Mathf.Min(W.mx - mag, res); mag += k; res -= k; } }
        else if (mag == 0 && res > 0) rel = W.rl;
        bool trg = down; if (!trg) held = false;
        if (trg && fireT <= 0 && mag > 0 && rel <= 0 && sw <= 0 && (W.auto || !held))
        {
            held = true; mag--; fireT = W.rate; rec = W.rec; flT = .05f; string fk = (wp == 2 || wp == 4 || wp == 7 || wp == 8) ? "FIRE2" : "FIRE1"; PlayClip(GetSfx(fk, GetSfx("FIRE1", BuildGunClip(wp, wp == 1 || (wp == 3 && !recalentado), !horizon))), .65f); Shoot();
            foreach (var e in en) if (Mathf.Sqrt((e.x - Px) * (e.x - Px) + (e.z - Pz) * (e.z - Pz)) < 14) e.st = true;
        }
        else if (trg && fireT <= 0 && mag == 0 && res == 0 && rel <= 0) { fireT = .5f; Say("¡Sin munición!"); }
        }
        else { rec = Mathf.Max(0, rec - dt * 7); flT = Mathf.Max(0, flT - dt); hurt = Mathf.Max(0, hurt - dt); hitT -= dt; msgT -= dt; trT -= dt; ads += ((adsOn ? 1 : 0) - ads) * Mathf.Min(1, dt * 11); }

        bfsT -= dt; if (bfsT <= 0) { Bfs(); bfsT = .25f; }

        // ---- enemigos (IA táctica: patrulla, cono de visión, alertas de escuadra, flanqueo y ráfagas)
        if (enemyVoiceT > 0) enemyVoiceT -= dt;
        foreach (var e in en)
        {
            float dx = Px - e.x, dz = Pz - e.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            bool vis = d < 32; if (e.g.gameObject.activeSelf != vis) e.g.gameObject.SetActive(vis);
            if (e.dead)
            {
                SetFlash(e, false); e.fall = Mathf.Min(1, e.fall + dt * 3);
                e.g.rotation = Quaternion.Euler(-e.fall * 1.5f * RD, e.yd, 0); e.g.position = new Vector3(e.x, e.y - .1f * e.fall, e.z); continue;
            }
            if (e.fl > 0) { e.fl -= dt; SetFlash(e, e.fl > 0); }

            // Detección por cono de visión + agachado + alertas de compañeros cercanos o caídos
            float toPlayerAng = Mathf.Atan2(dx, dz);
            float angDiff = Mathf.Abs(Mathf.DeltaAngle(e.yd, toPlayerAng * RD));
            float sightDist = (angDiff < 68f ? 19f : 6f) * (agach > .5f ? .68f : 1f);
            bool see = d < sightDist && Los3D(e.x, e.y + 1.45f, e.z, Px, Py + 1.35f - .45f * agach, Pz);
            if (!e.st && !see && d < 12f)
            {
                foreach (var ally in en)
                    if (ally != e && ((ally.st && !ally.dead) || ally.dead) && (ally.x - e.x) * (ally.x - e.x) + (ally.z - e.z) * (ally.z - e.z) < 42f)
                    { e.st = true; e.lastX = Px; e.lastZ = Pz; e.alertT = 8f; break; }
            }
            if (see)
            {
                if (!e.st && enemyVoiceT <= 0)
                {
                    var nt = GetSfx("NAZITALKING");
                    if (nt != null) PlayClip3D(nt, new Vector3(e.x, e.y + 1.4f, e.z), .75f);
                    enemyVoiceT = 3.2f;
                }
                e.st = true; e.lastX = Px; e.lastZ = Pz; e.alertT = 10f;
            }
            else if (e.st) e.alertT -= dt;

            float yE = e.yd / RD, wf = 0;
            if (!e.st)
            {
                // Patrulla suave alrededor de su puesto
                e.patT -= dt;
                if (e.patT <= 0) { e.patAng += RF(-1.8f, 1.8f); e.patT = RF(1.5f, 3.6f); }
                float px = Mathf.Sin(e.patAng), pz = Mathf.Cos(e.patAng);
                float ox = e.x, oz = e.z;
                if ((e.x - e.homeX) * (e.x - e.homeX) + (e.z - e.homeZ) * (e.z - e.homeZ) > 16f)
                {
                    px = e.homeX - e.x; pz = e.homeZ - e.z;
                    float pm = Mathf.Max(.01f, Mathf.Sqrt(px * px + pz * pz));
                    px /= pm; pz /= pm; e.patAng = Mathf.Atan2(px, pz);
                }
                MvEnemy(ref e.x, ref e.y, ref e.z, px * .75f * dt, pz * .75f * dt, .32f);
                if (Mathf.Abs(e.x - ox) + Mathf.Abs(e.z - oz) < .002f) e.patAng += 1.9f;
                wf = .55f; yE = Mathf.Atan2(px, pz);
            }
            else if (see)
            {
                // Combate táctico: mantiene distancia óptima, flanquea (strafe) o retrocede
                yE = toPlayerAng;
                e.strafeT -= dt;
                if (e.strafeT <= 0) { e.strafeDir = Random.value < .5f ? 1f : -1f; e.strafeT = RF(.7f, 1.9f); }
                float efx = dx / Mathf.Max(.01f, d), efz = dz / Mathf.Max(.01f, d);
                float sx0 = -efz * e.strafeDir, sz0 = efx * e.strafeDir;
                float spd = e.o ? 2.15f : 1.75f;
                float mx = sx0 * .75f, mz = sz0 * .75f;
                if (d > 10.5f) { mx += efx * .9f; mz += efz * .9f; }
                else if (d < 4.0f) { mx -= efx * .85f; mz -= efz * .85f; }
                float qm = Mathf.Max(.01f, Mathf.Sqrt(mx * mx + mz * mz));
                MvEnemy(ref e.x, ref e.y, ref e.z, mx / qm * spd * dt, mz / qm * spd * dt, .32f);
                Separate(e); wf = .95f;
            }
            else if (e.alertT > 0)
            {
                // Persigue usando BFS o última posición conocida
                int ex = Mathf.Clamp((int)e.x, 0, N - 1), ez = Mathf.Clamp((int)e.z, 0, N - 1), bx = ex, bz = ez, bv = fd[ez, ex];
                for (int k = 0; k < 4; k++) { int X = ex + DX[k], Z = ez + DZ[k]; if (X >= 0 && Z >= 0 && X < N && Z < N && fd[Z, X] < bv) { bv = fd[Z, X]; bx = X; bz = Z; } }
                float tx = e.lastX, tz = e.lastZ; if (bx != ex || bz != ez) { tx = bx + .5f; tz = bz + .5f; }
                float ux = tx - e.x, uz = tz - e.z, q = Mathf.Max(.0001f, Mathf.Sqrt(ux * ux + uz * uz));
                float spd = e.o ? 2.25f : 1.9f;
                MvEnemy(ref e.x, ref e.y, ref e.z, ux / q * spd * dt, uz / q * spd * dt, .32f);
                wf = 1f; yE = Mathf.Atan2(ux, uz); Separate(e);
            }
            else { e.st = false; }

            e.ph += wf * dt * 8;
            e.lL.localRotation = Quaternion.Euler(Mathf.Sin(e.ph) * .7f * wf * RD, 0, 0); e.lR.localRotation = Quaternion.Euler(-Mathf.Sin(e.ph) * .7f * wf * RD, 0, 0);
            e.aL.localRotation = Quaternion.Euler((-.4f + Mathf.Sin(e.ph) * .3f * wf) * RD, 0, 0); e.aR.localRotation = Quaternion.Euler((see ? -1.45f : -.5f) * RD, 0, 0);
            e.yd = Mathf.MoveTowardsAngle(e.yd, yE * RD, 320f * dt); e.g.rotation = Quaternion.Euler(0, e.yd, 0);
            e.g.position = new Vector3(e.x, e.y + Mathf.Abs(Mathf.Sin(e.ph)) * .04f * wf, e.z);
            e.t -= dt;
            if (see && e.t <= 0)
            {
                if (e.burst <= 0) e.burst = e.o ? 3 : 2;
                e.burst--;
                e.t = e.burst > 0 ? (e.o ? .14f : .18f) : ((e.o ? .6f : .9f) + Random.value * .7f);
                EnemyShot(e);
                float hitChance = Mathf.Max(.1f, (.72f - d * .045f) * (agach > .5f ? .75f : 1f));
                if (Random.value < hitChance) Damage((e.o ? 7 : 5) + R(5));
                if (state != St.Play) return;
            }
            // [Claude :)] soldados con granada de mano (Stielhandgranate): te obligan a salir de la cobertura
            if (e.nader && e.st)
            {
                e.grenT -= dt;
                if (see && e.grenT <= 0f && d > 6f && d < 18f) { e.grenT = RF(9f, 16f); LanzarGranadaEnemiga(e); }
            }
        }
        // ---- recogidas
        for (int i = pk.Count - 1; i >= 0; i--)
        {
            var p = pk[i]; p.o.Rotate(0, dt * 1.6f * RD, 0, Space.World); p.o.position = new Vector3(p.x, p.y + .35f + Mathf.Sin(TT * 2 + p.x) * .05f, p.z);
            if (Mathf.Sqrt((p.x - Px) * (p.x - Px) + (p.z - Pz) * (p.z - Pz)) > .75f || Mathf.Abs(Py - p.y) > 1.5f) continue;
            if (p.ammo) AddAmmo(); else { if (hp >= 100) continue; hp = Mathf.Min(100, hp + 35); Say("+35 vida"); }
            var gr = GetSfx("GRAB"); if (gr != null) PlayClip(gr, .6f); else Sfx(.1f, .25f, 3000); Destroy(p.o.gameObject); pk.RemoveAt(i);
        }
        // ---- salida
        if (Mathf.Sqrt((Px - EXT.x) * (Px - EXT.x) + (Pz - EXT.y) * (Pz - EXT.y)) < .9f && Mathf.Abs(Py - SampleFloorY(EXT.x, EXT.y)) < 1.8f)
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
        if (state != St.Play && playerTurret != null) { playerTurret.playerUsing = false; playerTurret = null; }
        if (playerTurret != null)
        {
            Vector3 tfwd = Quaternion.Euler(-playerTurret.pitch * RD, playerTurret.yaw * RD, 0) * Vector3.forward;
            camT.position = playerTurret.pos + Vector3.up * 1.48f - tfwd * .45f + Vector3.up * (.02f * rec);
            camT.rotation = Quaternion.Euler(-playerTurret.pitch * RD, playerTurret.yaw * RD, 0);
            cam.fieldOfView = fovBase - ads * 22f;
        }
        else
        {
            camT.position = new Vector3(Px, Py + 1.65f + by - landDip, Pz);
            camT.rotation = Quaternion.Euler(-pit * RD, yaw * RD, Mathf.Sin(bob) * .006f * RD);
            float sprintBoost = (run > .5f && ads < .1f) ? 4.5f : 0f;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovBase - ads * ZOOM[wp] + sprintBoost, Mathf.Min(1f, dt * 10f));
        }
        WeaponDef W = WP[wp];
        float lw = (rel > 0 ? Mathf.Sin(Mathf.Min(1, rel / W.rl) * PI) * .22f : 0) + sw * .5f;
        vmRoot.gameObject.SetActive(playerTurret == null);
        for (int i = 0; i < GN.Length; i++) GN[i].gameObject.SetActive(playerTurret == null && wp == i);
        sx += (0 - sx) * Mathf.Min(1, dt * 8); sy += (0 - sy) * Mathf.Min(1, dt * 8);
        vmRoot.localPosition = new Vector3(.17f - .17f * ads + Mathf.Sin(bob) * .012f * k + sx * .0003f,
            -.2f * k + W.ay * ads - Mathf.Abs(Mathf.Cos(bob)) * .01f * k - lw + sy * .0003f,
            .32f * k + (.1f - W.az) * ads - rec * .05f);
        vmRoot.localRotation = Quaternion.Euler(-(rec * .07f + lw * .6f) * RD, -.07f * k * RD, (Mathf.Sin(TT * 1.2f) * .004f + lw * .9f) * RD);
        bool fl = flT > 0;
        for (int i = 0; i < NW; i++)
        {
            FLS[i].gameObject.SetActive(fl && i == wp);
            if (fl && i == wp) { FLS[i].localRotation = Quaternion.Euler(0, 0, Random.value * 360); FLS[i].localScale = Vector3.one * RF(.7f, 1.3f); }
        }
        mfLight.intensity = fl ? 2.5f : 0; mfLight.transform.position = new Vector3(Px + Mathf.Sin(yaw) * .8f, Py + 1.6f, Pz + Mathf.Cos(yaw) * .8f);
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
            for (int j = 0; j < 4; j++) { lampL[j].enabled = bi[j] >= 0; if (bi[j] >= 0) { lampL[j].range = 14f; lampL[j].transform.position = new Vector3(lampPos[bi[j]].x, lampPos[bi[j]].y - .35f, lampPos[bi[j]].z); } }
            lampL[0].shadows = hq ? LightShadows.Soft : LightShadows.None;
            lampL[0].shadowStrength = .45f;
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
        // [Claude :)] el objetivo parpadea en el minimapa (se pega al borde si esta lejos)
        foreach (var gt in goals)
        {
            if (gt == null) continue;
            float gx = gt.position.x - Px, gz = gt.position.z - Pz;
            float gsx = 83.5f + (gx * rx + gz * rz) * S, gsy = 83.5f - (gx * fx + gz * fz) * S;
            float gdx = gsx - 83.5f, gdy = gsy - 83.5f, gdd = Mathf.Sqrt(gdx * gdx + gdy * gdy);
            if (gdd > 72f) { gsx = 83.5f + gdx / gdd * 72f; gsy = 83.5f + gdy / gdd * 72f; }
            Color32 gc = ((int)(TT * 3f)) % 2 == 0 ? yc : rc;
            for (int yy = -3; yy <= 3; yy++) for (int xx = -3; xx <= 3; xx++)
            {
                int X = (int)gsx + xx, Y = (int)gsy + yy;
                if (X < 0 || Y < 0 || X >= MS || Y >= MS) continue;
                mmBuf[(MS - 1 - Y) * MS + X] = gc;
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
        if (!cfgOpen && (state == St.Menu || state == St.Dead || state == St.Win)) DrawCard(gw, gh);
        if (state == St.Load) DrawLoad(gw, gh); ExtraGUI(gw, gh); GuardadoGUI(gw, gh);
    }

    void DrawHud(float gw, float gh)
    {
        Color K = Hx(0xd8c98a), Pc = Hx(0xe8e0c8);
        HudGfx(gw, gh);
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
        Txt(x + 40, y + 318, 560, 50, "WASD mover · ESPACIO saltar · SHIFT correr · CLIC disparar · CLIC DER. apuntar · R recargar · 1-9 / rueda: armas · G granada · ESC pausa", 13, Hx(0x2b2a14), TextAnchor.UpperLeft, false, true);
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
    static readonly float[] ZOOM = { 26, 30, 18, 28, 56, 22, 26, 34, 24, 30, 32, 24 };
    int gren = 4; bool paused, hq = true; float boomT; Vector3 boomPos; ParticleSystem ps;
    class Nade { public Transform t; public float fuse; public bool hostil; }
    class Rocket { public Transform t; public Vector3 vel; public float life; }
    List<Nade> nades = new List<Nade>(); List<Rocket> rockets = new List<Rocket>(); Queue<Transform> holes = new Queue<Transform>();

    void ExtraInit()
    {
        QualitySettings.pixelLightCount = 8; QualitySettings.antiAliasing = 4; QualitySettings.vSyncCount = 1;
        for (int i = 2; i < NW; i++)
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
        InitPulidoVisual();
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
        var b = g.AddComponent<BoxCollider>(); b.center = new Vector3(x + .5f, (fh != null ? fh[y, x] : 0f) + h / 2, y + .5f); b.size = new Vector3(1, h, 1);   // [Claude :)] a la altura del suelo real
    }
    void Sfx3D(Vector3 pos, float d, float fq) { Sfx(d, 0, fq); AudioSource.PlayClipAtPoint(clips[d + "_" + fq], pos, 1f); }

    AudioClip garandPing;
    AudioClip BuildPingClip()
    {
        if (garandPing != null) return garandPing;
        int sr = 44100, len = (int)(sr * .48f); var d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / sr;
            float env = Mathf.Exp(-t * 9.5f);
            float s = Mathf.Sin(2 * PI * 2980f * t) * .6f + Mathf.Sin(2 * PI * 4420f * t) * .35f + Mathf.Sin(2 * PI * 1490f * t) * .25f;
            d[i] = SoftClip(s * env * 1.1f);
        }
        garandPing = AudioClip.Create("garand_ping", len, 1, sr, false); garandPing.SetData(d, 0);
        return garandPing;
    }

    void Shoot()
    {
        if (wp == 10 && mag == 0) PlayClip(BuildPingClip(), .65f);
        if (wp == 11)
        {
            Vector3 reye = new Vector3(Px, Py + 1.65f - .6f * agach - landDip, Pz);
            Vector3 rdir = camT.forward.normalized;
            var rt = new GameObject("Rocket").transform; rt.SetParent(dynRoot, false);
            rt.position = reye + rdir * .6f + camT.right * .12f - camT.up * .06f;
            rt.rotation = Quaternion.LookRotation(rdir);
            Cy(rt, mOlive, .035f, .34f, 0, 0, 0).localRotation = Quaternion.Euler(90, 0, 0);
            Bx(rt, mLamp, .05f, .05f, .08f, 0, 0, -.18f);
            rockets.Add(new Rocket { t = rt, vel = rdir * 26f, life = 3.5f });
            AlDisparar();
            return;
        }
        Vector3 eye = new Vector3(Px, Py + 1.65f - .6f * agach - landDip, Pz);   // altura real 3D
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
                    float t = ((e.x - eye.x) * dir.x + (e.z - eye.z) * dir.z) / h2;
                    if (t <= from || t >= tt) continue;
                    Vector3 p = eye + dir * t; float d = new Vector2(p.x - e.x, p.z - e.z).magnitude;
                    bool h = p.y > e.y + 1.5f && p.y < e.y + 1.95f && d < .24f, b = p.y > e.y && p.y <= e.y + 1.5f && d < .38f;
                    if (h || b) { best = e; tt = t; head = h; }
                }
                if (best == null) break;
                from = tt; touched = true; end = eye + dir * tt;
                float dmg = (WP[wp].dmg + R(10)) * (head ? 2.5f : 1f) * (k > 0 ? .6f : 1f);
                if (wp == 1) dmg = DanoWelrod(best, tt, dmg);
                best.hp -= dmg; best.st = true; best.fl = .12f; hitT = .18f;
                hitCol = head ? Hx(0xffd24a) : Hx(0xff5a46);
                Burst(end, new Color(.5f, .02f, .02f), 10, 1.5f, .08f, .4f);
                if (best.hp <= 0) { if (head) headshots++; Kill(best, head ? "¡Tiro a la cabeza!" : "Baja confirmada"); }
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
    void Kill(Enemy e, string text) { e.dead = true; e.yd = e.g.eulerAngles.y; kills++; var nd = GetSfx("NAZIDEATH"); if (nd != null) PlayClip3D(nd, new Vector3(e.x, e.y + 1f, e.z), .9f); else Sfx3D(new Vector3(e.x, e.y + 1f, e.z), .25f, 500); Say(text); }

    void ExtraTick(float dt)
    {
        if (playerTurret == null && !Input.GetKey(KeyCode.F3) && !Input.GetKey(KeyCode.F4))
        {
            for (int i = 0; i < 5; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) CategoriaTecla(i);   // 1-5 = categoría; repetir = siguiente arma
            if (Input.GetKeyDown(KeyCode.Q))
                for (int k = 1; k < NW; k++) { int j = ORDEN[(System.Array.IndexOf(ORDEN, wp) + k) % NW]; if (owned[j]) { SwapBase(j); break; } }
        }
        TorretasTick(dt);
        PulidoTick(dt);
        CieloVivoTick(dt);
        for (int i = rockets.Count - 1; i >= 0; i--)
        {
            var rk = rockets[i];
            if (rk.t == null) { rockets.RemoveAt(i); continue; }
            rk.life -= dt;
            Vector3 step = rk.vel * dt;
            RaycastHit rhit;
            bool hitObj = Physics.Raycast(rk.t.position, rk.vel.normalized, out rhit, step.magnitude + .25f);
            bool hitEnemy = false;
            foreach (var e in en) if (!e.dead && Vector3.Distance(rk.t.position, new Vector3(e.x, e.y + 1f, e.z)) < .65f) { hitEnemy = true; break; }
            if (hitObj || hitEnemy || rk.life <= 0)
            {
                Vector3 p = hitObj ? rhit.point : rk.t.position;
                Destroy(rk.t.gameObject); rockets.RemoveAt(i);
                Burst(p, new Color(1f, .62f, .18f), 70, 7f, .55f, .45f);
                Burst(p, new Color(.24f, .22f, .2f, .7f), 45, 2.5f, .85f, 1.35f);
                var bc = BuildExplosionClip(); PlayClip3D(bc, p, 1f); PlayClip(bc, .55f);
                boomT = .22f; boomPos = p + Vector3.up * .5f;
                foreach (var e in en)
                {
                    float d = new Vector2(e.x - p.x, e.z - p.z).magnitude; e.st |= d < 24;
                    if (!e.dead && d < 6.5f) { e.hp -= 190 * (1 - d / 6.5f); e.fl = .2f; if (e.hp <= 0) Kill(e, "¡Impacto directo de Bazooka!"); }
                }
                if (new Vector2(Px - p.x, Pz - p.z).magnitude < 5f) Damage((int)(45 * (1 - new Vector2(Px - p.x, Pz - p.z).magnitude / 5f)));
            }
            else
            {
                rk.t.position += step;
                if (Random.value < .75f) Burst(rk.t.position - rk.vel.normalized * .25f, new Color(.65f, .62f, .58f, .45f), 1, .3f, .24f, .45f);
            }
        }
        float wheel = Input.GetAxisRaw("Mouse ScrollWheel");
        if (wheel != 0)
            for (int k = 1; k < NW; k++)   // salta las armas que no tienes
            {
                int j = ORDEN[(System.Array.IndexOf(ORDEN, wp) + k * (wheel < 0 ? 1 : NW - 1)) % NW]; if (owned[j]) { SwapBase(j); break; }
            }
        if ((Input.GetKeyDown(KeyCode.G) || touchGren) && gren > 0)
        {
            touchGren = false;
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
            var bc = BuildExplosionClip(); PlayClip3D(bc, p, 1f); PlayClip(bc, .45f); boomT = .15f; boomPos = p + Vector3.up * .5f;
            foreach (var e in en)
            {
                float d = new Vector2(e.x - p.x, e.z - p.z).magnitude; e.st |= d < 20;
                if (n.hostil || e.dead || d > 4.5f || !Los(p.x, p.z, e.x, e.z)) continue;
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
        Vector3 p = new Vector3(e.x, e.y + 1.3f, e.z); p += (new Vector3(Px, Py + 1.3f, Pz) - p).normalized * .7f;
        Burst(p, new Color(1f, .8f, .3f), 5, .5f, .2f, .08f); PlayClip3D(GetSfx("FIRE1", BuildGunClip(0, false, !horizon)), p, .75f);
    }
    void AddAmmo()
    {
        for (int i = 0; i < NW; i++) if (i != wp) AMM[i, 1] += WP[i].mx;
        res += WP[wp].mx; gren = Mathf.Min(6, gren + 1); Say("Munición y +1 granada");
    }

    bool Paused()
    {
        if (EsMovil())
        {
            paused = cfgOpen;
            Time.timeScale = paused ? 0 : 1;
            return paused;
        }
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Free();
        else if (paused && !cfgOpen && Input.GetMouseButtonDown(0)) { Lock(); fireT = .25f; }
        paused = Cursor.lockState != CursorLockMode.Locked;
        Time.timeScale = paused ? 0 : 1;
        return paused;
    }
    void ExtraView(float dt)
    {
        if (state != St.Play) { paused = false; Time.timeScale = 1; }
        if (!cfgInit) CfgInit();
        if (Input.GetKeyDown(KeyCode.F5) || (cfgOpen && Input.GetKeyDown(KeyCode.Escape))) AjustesToggle();
        if (Input.GetKeyDown(KeyCode.F7)) { lv = lv < 9 ? 9 : 9 + (lv - 8) % 4; if (state == St.Menu) NewGame(); else LoadScene(); }
        if (Input.GetKeyDown(KeyCode.F6)) { dif = (dif + 1) % 3; Say("Dificultad: " + DIF_NAME[dif]); }
        if (Input.GetKeyDown(KeyCode.F2)) { hq = !hq; QualitySettings.pixelLightCount = hq ? 8 : 3; QualitySettings.antiAliasing = hq ? 2 : 0; Say(hq ? "Calidad alta" : "Calidad rendimiento"); }
        wcam.enabled = !(wp == 4 && ads > .85f);
        if (boomT > 0) { boomT -= dt; mfLight.intensity = 6; mfLight.transform.position = boomPos; }
        if (skyExterior)
        {
            
            if (skyDome != null) skyDome.position = new Vector3(Px, 0, Pz);
            if (cloudMatLow != null) cloudMatLow.mainTextureOffset += new Vector2(dt * .011f, dt * .004f);
            if (cloudMatHigh != null) cloudMatHigh.mainTextureOffset += new Vector2(-dt * .005f, dt * .013f);
            for (int bi = 0; bi < skyBeams.Length; bi++)
                if (skyBeams[bi] != null)
                    skyBeams[bi].localRotation = Quaternion.Euler(22f + Mathf.Sin(TT * (.45f + bi * .15f) + bi * 2.1f) * 14f, bi * 115f + TT * (9f + bi * 4f), 0);
            if (skyType == 1)
            {
                skyNextFlash -= dt;
                if (skyNextFlash <= 0) { skyFlashT = .28f; skyNextFlash = RF(4.5f, 10f); }
                if (skyFlashT > 0)
                {
                    skyFlashT -= dt;
                    float k = Mathf.Clamp01(skyFlashT / .28f);
                    if (skyMoon != null) skyMoon.intensity = .85f + k * 2.6f;
                    if (cloudMatLow != null) cloudMatLow.color = Color.Lerp(new Color(.26f, .29f, .38f, .82f), new Color(.85f, .92f, 1f, .95f), k);
                    if (cloudMatHigh != null) cloudMatHigh.color = Color.Lerp(new Color(.35f, .40f, .52f, .48f), new Color(.9f, .96f, 1f, .85f), k);
                }
                else
                {
                    if (skyMoon != null) skyMoon.intensity = .72f;
                    if (cloudMatLow != null) cloudMatLow.color = new Color(.26f, .29f, .38f, .82f);
                    if (cloudMatHigh != null) cloudMatHigh.color = new Color(.35f, .40f, .52f, .48f);
                }
            }
        }
        for (int fi = 0; fi < flagsWave.Count; fi++)
        {
            var fw = flagsWave[fi];
            if (fw.mesh == null) continue;
            var v = fw.mesh.vertices;
            for (int vi = 0; vi < v.Length; vi++)
            {
                Vector3 bv = fw.baseV[vi];
                float dist = fw.vertical ? Mathf.Clamp01(-bv.y / fw.h) : Mathf.Clamp01(bv.x / fw.w);
                float amp = (fw.vertical ? .045f : .14f) * dist;
                float wave = Mathf.Sin(TT * 3.6f + fw.ph - dist * 5.2f + bv.y * 1.4f) * amp
                           + Mathf.Sin(TT * 6.4f + fw.ph * 1.7f - dist * 8.5f) * amp * .35f;
                v[vi] = new Vector3(bv.x, bv.y - dist * (fw.vertical ? 0f : .08f), bv.z + wave);
            }
            fw.mesh.vertices = v;
        }
    }
    void ExtraGUI(float gw, float gh) { AjustesGUI(gw, gh); if (state != St.Play) return;
        GranadasEnemigasGUI(gw, gh);   // [Claude :)] indicador de granada entrante
        if (wp == 4 && ads > .85f)
        {
            float side = (gw - gh) / 2;
            Rc(0, 0, side, gh, Color.black); Rc(gw - side, 0, side, gh, Color.black);
            Rc(side, gh / 2 - 1, gh, 2, Color.black); Rc(gw / 2 - 1, 0, 2, gh, Color.black);
        }
        BarraCategorias(gw, gh);
        Txt(24, gh - 104, 520, 24, "GRANADAS (G): " + gren + "  ·  1-5 armas  ·  F5 ajustes", 14, Hx(0xd8c98a), TextAnchor.UpperLeft, true, false);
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

        // relieve en paredes, suelo, techo, madera de armas, acero y tela
        foreach (var m in new[] { sCon.mt, sBrick.mt, sWood.mt, sPlas.mt, sTile.mt, mFloor, mCeil, mFw, mWD, mSTL, mDK, sU }) Bump(m);
        QualitySettings.shadowDistance = 55f;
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
            lastWorld = worldRoot; poses.Clear(); gates.Clear(); if (PUERTAS) BuildGates(); FixPosters();
            foreach (var mf in worldRoot.GetComponentsInChildren<MeshFilter>())
                if (mf.name == "Geo") mf.sharedMesh.RecalculateTangents();
        }
        Guion();
        Graficos();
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
            foreach (Transform t in dynRoot)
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
            if (pd < .6f && pd > .001f && Mathf.Abs(Py - e.y) < 1.5f) Mv3D(ref Px, ref Pz, Py, px / pd * (.6f - pd), pz / pd * (.6f - pd), .28f);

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
                e.y = SampleFloorY(e.x, e.z); e.g.rotation = Quaternion.Euler(0, e.yd, 0); e.g.position = new Vector3(e.x, e.y, e.z);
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
        { "HOTEL NORMANDÍA", "Eres el sargento Reyes, del SOE. Oficiales nazis se hospedan en un hotel de la costa: infíltrate entre las suites y roba el libro de claves.", "Roba el libro de claves", "Las claves delatan a una prisionera: Colette, de la Resistencia." },
        { "METRO DE CAEN", "La Resistencia está cortando los teléfonos en los túneles de la estación subterránea. Rescata a Colette: sabe dónde está el depósito.", "Encuentra a Colette", "Colette: «Los teléfonos ya están cortados. Les queda la radio»." },
        { "SILENCIO DE RADIO", "Miles de paracaidistas están saltando. Si esta trinchera avisa por radio, los cazarán en tierra. Sabotéala y cuidado con la MG42.", "Sabotea la radio", "Sin teléfono ni radio, el sector está a ciegas." },
        { "EL DEPÓSITO", "Sin munición, las baterías de la costa no podrán batir la flota. Coloca dos cargas en el depósito.", "Coloca las 2 cargas", "Cargas puestas. Para entrar al puesto de mando necesitas un pase." },
        { "LA 716ª DIVISIÓN", "Los oficiales de la 716ª ocupan una aldea cerca del Orne. Róbales un pase.", "Roba el pase de oficial", "Con el pase, el puesto de mando está a tu alcance." },
        { "CHÂTEAU DE MERVILLE", "El estado mayor alemán guarda los planos de Playa Sword en una mansión ocupada. Entra al gran salón y fotografíalos.", "Fotografía los planos", "Tienes los planos. Llévalos a la playa." },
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
    bool[] owned = new bool[NW];
    Transform storyWorld; Vector2 realExit; string prompt = "";
    int lastWp = 1, alarms; float knifeT; bool storyInit, carded;

    void StoryInit()
    {
        storyInit = true;
        gameObject.AddComponent<OverlordHistoriaGUI>().g = this;
        
        WP[0] = new WeaponDef("MP40 CAPTURADO", 32, .12f, 24, true, .035f, 1.6f, 1.1f, 1500f, -.055f, -.1f);
        WP[1] = new WeaponDef("WELROD (SILENCIOSA)", 6, .2f, 80, false, .01f, 2.2f, .6f, 220f, -.055f, -.05f);
        WP[3] = new WeaponDef("STEN MK IIS (SILENCIADO)", 32, .13f, 24, true, .03f, 1.8f, .7f, 320f, -.065f, -.05f);
        WP[4] = new WeaponDef("KAR98K CON MIRA", 5, 1.2f, 130, false, .002f, 2.4f, 2.4f, 800f, -.085f, -.05f);
        // los modelos de las armas se crean solo en OverlordPlus.cs
        FLS[1].localPosition = new Vector3(0, .01f, .42f);
    }

    void Guion()
    {
        if (!storyInit) StoryInit();
        GuardadoTick();
        int act = (lv - 1) % 8;
        SEC[(lv - 1) % 4].n = ACTOS[act, 0]; SEC[(lv - 1) % 4].tip = ACTOS[act, 1];
        if (lv > 8) { SEC[(lv - 1) % 4].n = OPS[(lv - 9) % 4]; SEC[(lv - 1) % 4].tip = "Operación especial: cumple los objetivos en orden."; }
        vmRoot.gameObject.SetActive(state == St.Play);
        if (state == St.Menu)
        {
            cardT = "SOMBRA EN EL MURO";
            cardX = ACTOS[0, 1] + "\n\nE interactuar · V cuchillo · X culata (MP40) · T desatascar (Sten)\nPor la espalda no te ven.\nF6 dificultad: " + DIF_NAME[dif] + "   F3 guardar / F4 cargar";
            cardB = "Infiltrarse";
        }
        if (state == St.Win && !carded)
        {
            carded = true; cardT = "ACTO " + lv + " COMPLETADO"; cardX = ACTOS[act, 3] + "\n\nEN LA HISTORIA: " + HECHOS[act] + "\n\nAlarmas: " + alarms + "   Tiempo: " + TiempoTxt() + "   Cabezas: " + headshots;
            if (lv > 8) { cardT = "OPERACIÓN COMPLETADA"; cardX = OPS[(lv - 9) % 4] + "\nAlarmas: " + alarms + "   Tiempo: " + TiempoTxt(); }
            else if (act == 7)
            {
                cardT = "MISIÓN CUMPLIDA"; cardB = "Operaciones especiales";
                cardX = (alarms == 0 ? "Nadie supo que estuviste ahí. El depósito estalla a tus espaldas y las baterías callan." : "Sales entre sirenas y disparos, pero los planos llegan a tiempo.") + "\n\nEN LA HISTORIA: " + HECHOS[7] + "\nReyes y Colette son ficticios.\nAlarmas: " + alarms;
                cardAct = delegate { lv = 9; AddAmmo(); LoadScene(); };
            }
        }
        if (state != St.Play || paused) return;
        carded = false;

        if (storyWorld != dynRoot)
        {
            storyWorld = dynRoot; mem.Clear(); goals.Clear(); Mundo(act);
            if (lv == 1 || cargaPend || AMM.GetLength(0) < NW)
            {
                owned = new bool[NW]; owned[1] = true; alarms = 0;
                AMM = new int[,] { { 32, 64 }, { 6, 30 }, { 6, 18 }, { 32, 96 }, { 5, 20 }, { 8, 48 }, { 30, 120 }, { 10, 50 }, { 30, 120 }, { 30, 120 }, { 8, 48 }, { 1, 5 } };
                wp = lastWp = 1; mag = 6; res = 30; gren = 1;
                if (cargaPend) AplicarCarga();
            }
            if (lv > 8) ObjetivosGrandes();
            for (int i = 0; i < (lv > 8 ? 0 : COUNT[act]); i++)
            {
                var e = en[i == 0 ? en.Count - 1 : en.Count / 2];
                var t = new GameObject("Objetivo").transform; t.SetParent(dynRoot, false); t.position = new Vector3(e.x, e.y, e.z);
                if (act == 2) { Bx(t, GetPillowMat(), .4f, .9f, .25f, 0, .75f, 0); Bx(t, mSKN, .24f, .24f, .24f, 0, 1.38f, 0); }
                Bx(t, mLamp, .3f, .08f, .22f, 0, act == 2 ? 1.75f : .9f, 0);
                goals.Add(t);
            }
            realExit = EXT; if (goals.Count > 0) EXT = new Vector2(-99, -99);
            TomarCheckpoint();   // [Claude :)] punto de control al empezar cada sector
            for (int i = 0; i < NW; i++) GN[i].gameObject.SetActive(i == wp);
        }

        // un arma que no tienes no se equipa ni avisa
        if (!owned[wp])
        {
            float wheel = Input.GetAxisRaw("Mouse ScrollWheel"); int j = lastWp;
            if (wheel != 0) { j = wp; do j = (j + (wheel < 0 ? 1 : NW - 1)) % NW; while (!owned[j]); }
            AMM[wp, 0] = mag; AMM[wp, 1] = res; wp = j; mag = AMM[j, 0]; res = AMM[j, 1];
            sw = 0; msgT = 0; if (wheel != 0 && j != lastWp) Say(WP[j].n);
            for (int i = 0; i < NW; i++) GN[i].gameObject.SetActive(i == wp);
        }
        Drops(); OperacionTick();

        // objetivos
        prompt = "";
        for (int i = goals.Count - 1; i >= 0; i--)
        {
            if (new Vector2(Px - goals[i].position.x, Pz - goals[i].position.z).magnitude > 1.5f || Mathf.Abs(Py - goals[i].position.y) > 1.8f) continue;
            prompt = "E · " + TxtObj();
            if (!Input.GetKeyDown(KeyCode.E) && !touchInteract) continue;
            var gr = GetSfx("GRAB"); if (gr != null) PlayClip(gr, .65f); Destroy(goals[i].gameObject); goals.RemoveAt(i);
            if (lv <= 8 && act == 2) { owned[3] = true; Say("Colette te entrega un Sten silenciado (4)"); }
            if (lv <= 8 && act == 4) { owned[2] = true; Say("Carga colocada. Hallaste una escopeta (3)"); }
            if (lv <= 8 && act == 5) { owned[6] = true; Say("Con el pase, una Thompson M1A1 (7)"); }
            if (lv <= 8 && act == 6) { owned[8] = true; Say("Un paracaidista te cede una Bren (9)"); }
            if (goals.Count == 0) { EXT = realExit; if (act != 2 && act != 4 && act != 5 && act != 6) Say("Hecho. Ve a la puerta verde"); }
        }
        if (goals.Count > 0 && new Vector2(Px - realExit.x, Pz - realExit.y).magnitude < 1.8f) prompt = "Aún no: " + TxtObj();

        // cuchillo
        knifeT -= Time.deltaTime;
        if (knifeT > .3f) vmRoot.localPosition += new Vector3(-.1f, .03f, .18f);
        if (Input.GetKeyDown(KeyCode.V) && knifeT <= 0)
        {
            knifeT = .5f;
            foreach (var e in en)
            {
                Vector3 to = new Vector3(e.x - Px, 0, e.z - Pz);
                if (e.dead || to.magnitude > 1.4f || Mathf.Abs(Py - e.y) > 1.4f || Vector3.Angle(to, new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw))) > 50) continue;
                if (!e.st) Kill(e, "Eliminación silenciosa"); else { e.hp -= 40; e.fl = .12f; if (e.hp <= 0) Kill(e, "Baja a cuchillo"); }
                break;
            }
        }
    }

    void Sigilo()
    {
        if (paused) return;
        bool loud = ruido, alarmOn = false; ruido = false;
        naziTalkT -= Time.deltaTime;
        if (naziTalkT <= 0)
        {
            naziTalkT = RF(6f, 11f);
            var nt = GetSfx("NAZITALKING");
            if (nt != null)
            {
                Enemy speaker = en.Find(x => !x.dead && Vector2.Distance(new Vector2(x.x, x.z), new Vector2(Px, Pz)) < 16f);
                if (speaker != null) PlayClip3D(nt, new Vector3(speaker.x, speaker.y + 1.6f, speaker.z), .75f);
            }
        }
        foreach (var e in en) { Mem o; if (!e.dead && mem.TryGetValue(e, out o) && o.st) alarmOn = true; }
        foreach (var e in en)
        {
            if (e.dead) continue;
            Mem m; if (!mem.TryGetValue(e, out m)) mem[e] = m = new Mem { x = e.x, z = e.z, yd = e.yd, hp = e.hp };
            if (m.st) continue;
            float dx = Px - m.x, dz = Pz - m.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            bool sees = d < 12 && Mathf.Abs(Mathf.DeltaAngle(m.yd, Mathf.Atan2(dx, dz) * RD)) < 60 && Los3D(m.x, e.y + 1.45f, m.z, Px, Py + 1.35f, Pz);
            m.sus = Mathf.Clamp01(m.sus + Time.deltaTime * (sees ? (1.8f - d * .15f) * (run > .5f ? 2 : 1) : -.4f));
            bool called = false;
            foreach (var a in en) { Mem o; if (a != e && !a.dead && mem.TryGetValue(a, out o) && o.st && Mathf.Abs(a.x - e.x) + Mathf.Abs(a.z - e.z) < 5 && Los(a.x, a.z, e.x, e.z)) called = true; }
            if (m.sus >= 1 || e.hp < m.hp || (loud && d < 14) || (boomT > 0 && d < 20) || called)
            {
                e.st = true;
                if (!alarmOn) { alarmOn = true; alarms++; PlayClip(GetSfx("NAZIALARM", BuildAlarmClip()), .65f); Say("¡ALARMA!"); }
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
        Txt(24, 96, 600, 24, "OBJETIVO: " + (goals.Count > 0 ? TxtObj() + DistObjetivo() : "escapa por la puerta verde") + "   ·   Alarmas: " + alarms, 15, Hx(0xffd24a), TextAnchor.UpperLeft, true, false);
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
            if (mp[z, x] == 0 && ramp[z, x] == 0 && fh[z, x] > -.3f) return new Vector2(x + .5f, z + .5f);   // [Claude :)] nada nace en fosos/rampas
        }
        return new Vector2(N - 3.5f, N / 2 + .5f);
    }

    void Block3(int x, int z, float h, Material m, int kind)
    {
        float fy = fh != null ? fh[z, x] : 0f;
        mp[z, x] = kind;
        if (coverH != null) coverH[z, x] = h;
        Bx(worldRoot, m, 1, h, 1, x + .5f, fy + h / 2, z + .5f); Cover(x, z, h);
    }

    void SetRamp(int x, int z, int dir, float lo, float hi)
    {
        if (x < 1 || z < 1 || x >= N - 1 || z >= N - 1) return;
        mp[z, x] = 0; ramp[z, x] = dir; rampLo[z, x] = lo; rampHi[z, x] = hi; fh[z, x] = (lo + hi) * .5f;
    }

    static float SkyHash(int x, int y, int z)
    {
        int h = x * 374761393 + y * 668265263 + z * 2147483647;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0x7fffffff) / (float)0x7fffffff;
    }

    static float SkyNoise3(float x, float y, float z)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
        float fx = x - ix, fy = y - iy, fz = z - iz;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float c000 = SkyHash(ix, iy, iz), c100 = SkyHash(ix + 1, iy, iz);
        float c010 = SkyHash(ix, iy + 1, iz), c110 = SkyHash(ix + 1, iy + 1, iz);
        float c001 = SkyHash(ix, iy, iz + 1), c101 = SkyHash(ix + 1, iy, iz + 1);
        float c011 = SkyHash(ix, iy + 1, iz + 1), c111 = SkyHash(ix + 1, iy + 1, iz + 1);
        float x00 = Mathf.Lerp(c000, c100, fx), x10 = Mathf.Lerp(c010, c110, fx);
        float x01 = Mathf.Lerp(c001, c101, fx), x11 = Mathf.Lerp(c011, c111, fx);
        return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
    }

    static float SkyFbm(Vector3 d)
    {
        float v = 0, amp = .5f; Vector3 p = d * 3.1f;
        for (int i = 0; i < 5; i++) { v += amp * SkyNoise3(p.x, p.y, p.z); p *= 2.07f; amp *= .5f; }
        return v;
    }

    static readonly string[] SKY_NAMES = { "Noche Estrellada", "Tormenta del Canal", "Crepúsculo Azul", "Amanecer de Playa Sword" };

    Mesh BuildSkySphereMesh(float radius, int segs, int rings, bool invert, bool cloudDome)
    {
        var ms = new Mesh();
        int cols = segs + 1, rows = rings + 1;
        var verts = new Vector3[cols * rows];
        var uvs = new Vector2[cols * rows];
        var colsArr = new Color[cols * rows];
        var tris = new int[segs * rings * 6];
        for (int iy = 0; iy < rows; iy++)
        {
            float v = iy / (float)rings;
            float phi = cloudDome ? Mathf.Lerp(0f, PI * .47f, v) : Mathf.Lerp(-PI * .5f, PI * .5f, v);
            float cy = Mathf.Sin(phi), cr = Mathf.Cos(phi);
            float alpha = cloudDome ? Mathf.Clamp01(v * 3.8f) : 1f;
            for (int ix = 0; ix < cols; ix++)
            {
                float u = ix / (float)segs;
                float th = u * 2f * PI;
                Vector3 p = new Vector3(Mathf.Cos(th) * cr, cy, Mathf.Sin(th) * cr) * radius;
                int idx = iy * cols + ix;
                verts[idx] = p;
                uvs[idx] = cloudDome ? new Vector2(p.x / radius * 2.2f, p.z / radius * 2.2f) : new Vector2(u, v);
                colsArr[idx] = new Color(1, 1, 1, alpha);
            }
        }
        int ti = 0;
        for (int iy = 0; iy < rings; iy++)
            for (int ix = 0; ix < segs; ix++)
            {
                int a = iy * cols + ix, b = a + 1, c = a + cols, d = c + 1;
                if (invert)
                {
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
                else
                {
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }
        ms.vertices = verts; ms.uv = uvs; ms.colors = colsArr; ms.triangles = tris;
        ms.RecalculateNormals(); ms.RecalculateBounds();
        garbage.Add(ms);
        return ms;
    }

    Texture2D BuildSkyEquirectTex(int W, int H, int mode)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat; tex.filterMode = FilterMode.Bilinear;
        var px = new Color[W * H];
        Vector3 sunDir = (mode == 3 ? new Vector3(.85f, .16f, .48f) : mode == 2 ? new Vector3(-.72f, .24f, .65f) : new Vector3(.42f, .62f, .66f)).normalized;

        Color zenith = mode == 0 ? Hx(0x030712) : mode == 1 ? Hx(0x0a0d18) : mode == 2 ? Hx(0x0d1433) : Hx(0x101830);
        Color midSky = mode == 0 ? Hx(0x0b1630) : mode == 1 ? Hx(0x1b2236) : mode == 2 ? Hx(0x2e2a54) : Hx(0x3a2a44);
        Color horiz  = mode == 0 ? Hx(0x1a2e4a) : mode == 1 ? Hx(0x283244) : mode == 2 ? Hx(0x884858) : Hx(0xc86234);
        Color seaCol = mode == 0 ? Hx(0x050912) : mode == 1 ? Hx(0x0d111a) : mode == 2 ? Hx(0x161428) : Hx(0x2a1a18);

        for (int y = 0; y < H; y++)
        {
            float v = y / (float)(H - 1);
            float phi = Mathf.Lerp(-PI * .5f, PI * .5f, v);
            float dy = Mathf.Sin(phi), cr = Mathf.Cos(phi);
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W;
                float th = u * 2f * PI;
                Vector3 d = new Vector3(Mathf.Cos(th) * cr, dy, Mathf.Sin(th) * cr);

                float h = d.y;
                Color col = h >= 0
                    ? Color.Lerp(Color.Lerp(horiz, midSky, Mathf.Pow(Mathf.Clamp01(h), .46f)), zenith, Mathf.Pow(Mathf.Clamp01(h), 1.3f))
                    : Color.Lerp(horiz, seaCol, Mathf.Clamp01(-h * 3.5f));

                float sd = Mathf.Max(0, Vector3.Dot(d, sunDir));
                if (mode == 3)
                {
                    col += new Color(1f, .48f, .18f) * Mathf.Pow(sd, 6f) * .62f;
                    col += new Color(1f, .88f, .64f) * Mathf.Pow(sd, 85f) * .95f;
                }
                else if (mode == 2)
                {
                    col += new Color(.95f, .42f, .35f) * Mathf.Pow(sd, 5f) * .45f;
                    col += new Color(1f, .78f, .62f) * Mathf.Pow(sd, 55f) * .42f;
                }
                else
                {
                    float moonPow = mode == 1 ? .14f : .32f;
                    col += new Color(.35f, .48f, .82f) * Mathf.Pow(sd, 10f) * moonPow;
                    if (mode == 0 && sd > .9986f)
                    {
                        float crat = SkyNoise3(d.x * 95f, d.y * 95f, d.z * 95f);
                        float edge = Mathf.Clamp01((sd - .9986f) / .0004f);
                        col = Color.Lerp(col, new Color(.86f, .9f, .98f) * (.82f + crat * .26f), edge);
                    }
                }

                if (h > .02f && mode != 1)
                {
                    float starFade = Mathf.Clamp01((h - .02f) * 4f) * (mode == 0 ? 1f : (mode == 2 ? .65f : .3f));
                    float milky = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(d.y * .65f - d.x * .55f + d.z * .35f)), 4f);
                    col += new Color(.06f, .08f, .15f) * milky * starFade;
                    int sx = Mathf.FloorToInt((d.x + 1.5f) * 145f), sy = Mathf.FloorToInt((d.y + 1.5f) * 145f), sz = Mathf.FloorToInt((d.z + 1.5f) * 145f);
                    float sh = SkyHash(sx, sy, sz);
                    if (sh > .9905f)
                    {
                        float bri = Mathf.Pow((sh - .9905f) / .0095f, 2f) * starFade;
                        col += Color.Lerp(new Color(.8f, .88f, 1f), new Color(1f, .92f, .78f), SkyHash(sx + 7, sy, sz)) * bri * 1.5f;
                    }
                }

                if (h > 0 && h < .45f)
                {
                    float flakGlow = Mathf.Pow(Mathf.Clamp01(1f - h * 5.5f), 2f) * Mathf.Pow(Mathf.Max(0, Mathf.Sin(d.x * 7f + d.z * 5f)), 4f);
                    col += new Color(.95f, .38f, .14f) * flakGlow * (mode == 3 ? .38f : .16f);
                }
                px[y * W + x] = col;
            }
        }
        tex.SetPixels(px); tex.Apply(false, true);
        return tex;
    }

    Material GetSkyMat(int mode)
    {
        if (skyMats[mode] != null) return skyMats[mode];
        Shader sh = Shader.Find("Unlit/Texture");
        if (sh == null) sh = spriteSh;
        var m = new Material(sh);
        m.mainTexture = BuildSkyEquirectTex(1024, 512, mode);
        skyMats[mode] = m;
        return m;
    }

    Material MakeTransSkyMat(Texture2D tex, Color tint, bool additive)
    {
        Shader sh = Shader.Find(additive ? "Particles/Additive" : "Sprites/Default");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (sh == null) sh = spriteSh;
        var m = new Material(sh);
        m.mainTexture = tex;
        m.color = tint;
        return m;
    }

    Texture2D BuildCloudLayerTex(int S, float freq, float thresh, float soft)
    {
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat; tex.filterMode = FilterMode.Trilinear;
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
        {
            float ay = y / (float)S * 2f * PI;
            for (int x = 0; x < S; x++)
            {
                float ax = x / (float)S * 2f * PI;
                // Muestreo toroidal 4D->3D para repetición perfecta sin costuras
                Vector3 p = new Vector3(Mathf.Cos(ax), Mathf.Sin(ax) + Mathf.Cos(ay) * .7f, Mathf.Sin(ay)) * freq;
                float n = SkyFbm(p * .45f);
                float a = Mathf.Clamp01((n - thresh) / soft);
                a = a * a * (3f - 2f * a);
                float shade = Mathf.Clamp01(.55f + (n - .5f) * .9f);
                px[y * S + x] = new Color(shade, shade * .98f, shade * 1.04f, a);
            }
        }
        tex.SetPixels(px); tex.Apply(true);
        return tex;
    }

    Texture2D BuildHazeTex()
    {
        var tex = new Texture2D(32, 128, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear;
        var px = new Color[32 * 128];
        for (int y = 0; y < 128; y++)
        {
            float t = y / 127f;
            float a = Mathf.Pow(1f - t, 1.9f) * .58f;
            for (int x = 0; x < 32; x++) px[y * 32 + x] = new Color(1, 1, 1, a);
        }
        tex.SetPixels(px); tex.Apply(false, true);
        return tex;
    }

    void EnsureSkyLayers()
    {
        if (cloudMatLow == null) cloudMatLow = MakeTransSkyMat(BuildCloudLayerTex(256, 2.8f, .44f, .24f), Color.white, false);
        if (cloudMatHigh == null) cloudMatHigh = MakeTransSkyMat(BuildCloudLayerTex(256, 4.6f, .48f, .22f), Color.white, false);
        if (hazeMat == null) hazeMat = MakeTransSkyMat(BuildHazeTex(), Color.white, false);
        if (beamMat == null)
        {
            var bt = new Texture2D(32, 64, TextureFormat.RGBA32, false); bt.wrapMode = TextureWrapMode.Clamp;
            var bpx = new Color[32 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 32; x++)
                {
                    float dy = 1f - y / 63f;
                    float dx = 1f - Mathf.Abs((x / 31f) * 2f - 1f);
                    bpx[y * 32 + x] = new Color(.85f, .92f, 1f, dy * dy * dx * .16f);
                }
            bt.SetPixels(bpx); bt.Apply(false, true);
            beamMat = MakeTransSkyMat(bt, new Color(.75f, .86f, 1f, .22f), true);
        }
        if (skyDome == null)
        {
            skyDome = new GameObject("SkyDome").transform;
            skyDome.SetParent(worldRoot, false);
            skyDome.position = new Vector3(Px, 0, Pz);

            var bgGo = new GameObject("SkySphere"); bgGo.transform.SetParent(skyDome, false);
            bgGo.AddComponent<MeshFilter>().sharedMesh = BuildSkySphereMesh(220f, 40, 20, true, false);
            var bgMr = bgGo.AddComponent<MeshRenderer>();
            bgMr.sharedMaterial = GetSkyMat(skyType);
            bgMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bgMr.receiveShadows = false;

            var c1Go = new GameObject("CloudDomeLow"); c1Go.transform.SetParent(skyDome, false);
            c1Go.AddComponent<MeshFilter>().sharedMesh = BuildSkySphereMesh(165f, 36, 14, true, true);
            var c1Mr = c1Go.AddComponent<MeshRenderer>(); c1Mr.sharedMaterial = cloudMatLow;
            c1Mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; c1Mr.receiveShadows = false;

            var c2Go = new GameObject("CloudDomeHigh"); c2Go.transform.SetParent(skyDome, false);
            c2Go.AddComponent<MeshFilter>().sharedMesh = BuildSkySphereMesh(190f, 36, 14, true, true);
            var c2Mr = c2Go.AddComponent<MeshRenderer>(); c2Mr.sharedMaterial = cloudMatHigh;
            c2Mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; c2Mr.receiveShadows = false;

            // Haces de reflectores antiaéreos semitransparentes
            for (int bi = 0; bi < 3; bi++)
            {
                var bp = new GameObject("SkyBeam" + bi).transform; bp.SetParent(skyDome, false);
                bp.localPosition = new Vector3((bi - 1) * 32f, -2f, 36f - bi * 22f);
                var q1 = Prim(PrimitiveType.Quad, bp, beamMat, new Vector3(0, 44f, 0), new Vector3(10f, 90f, 1));
                var q2 = Prim(PrimitiveType.Quad, bp, beamMat, new Vector3(0, 44f, 0), new Vector3(10f, 90f, 1));
                q2.localRotation = Quaternion.Euler(0, 90, 0);
                skyBeams[bi] = bp;
            }
        }
    }

    void ApplySky(int mode, bool notify)
    {
        skyType = mode; skyExterior = true;
        EnsureSkyLayers();
        Color fogC = mode == 0 ? new Color(.06f, .1f, .18f) : mode == 1 ? new Color(.11f, .14f, .2f) : mode == 2 ? new Color(.22f, .16f, .28f) : new Color(.36f, .22f, .18f);
        Color ambC = mode == 0 ? new Color(.19f, .23f, .31f) : mode == 1 ? new Color(.16f, .18f, .24f) : mode == 2 ? new Color(.25f, .21f, .30f) : new Color(.34f, .25f, .22f);
        Color sunC = mode == 0 ? new Color(.58f, .7f, .96f) : mode == 1 ? new Color(.48f, .56f, .76f) : mode == 2 ? new Color(.84f, .62f, .78f) : new Color(.95f, .72f, .52f);

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = fogC;
        cam.farClipPlane = 450f;
        RenderSettings.skybox = null;
        var bgT = skyDome.Find("SkySphere");
        if (bgT != null) bgT.GetComponent<MeshRenderer>().sharedMaterial = GetSkyMat(mode);
        RenderSettings.fogColor = fogC;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = mode == 1 ? .015f : (mode == 3 ? .011f : .0125f);
        RenderSettings.ambientLight = ambC;

        if (skyMoon != null)
        {
            skyMoon.color = sunC;
            skyMoon.intensity = mode == 3 ? 1.05f : (mode == 1 ? .72f : .88f);
            skyMoon.transform.rotation = Quaternion.Euler(mode == 3 ? 24 : 48, mode == 3 ? 65 : 30, 0);
        }
        cloudMatLow.color = mode == 0 ? new Color(.38f, .48f, .68f, .58f) : mode == 1 ? new Color(.26f, .29f, .38f, .82f) : mode == 2 ? new Color(.68f, .48f, .58f, .64f) : new Color(.88f, .58f, .42f, .62f);
        cloudMatHigh.color = mode == 0 ? new Color(.52f, .64f, .88f, .36f) : mode == 1 ? new Color(.35f, .40f, .52f, .48f) : mode == 2 ? new Color(.92f, .64f, .62f, .42f) : new Color(1f, .78f, .56f, .44f);
        hazeMat.color = new Color(fogC.r * 1.15f, fogC.g * 1.15f, fogC.b * 1.15f, .7f);
        for (int bi = 0; bi < skyBeams.Length; bi++) if (skyBeams[bi] != null) skyBeams[bi].gameObject.SetActive(mode != 3);
        if (notify) Say("Cielo: " + SKY_NAMES[mode] + " (F5)");
    }

    void Mundo(int act)
    {
        looted.Clear(); loot.Clear(); elevs.Clear(); cola.Clear();
        if (lv > 8) { MundoGrande((lv - 9) % 4); return; }
        int style = STYLE[act];
        // [Claude :)] en los patios a cielo abierto (hotel, hangar, chateau) esto dejaba el horizonte a 80 m y el cielo no se veia
        if (!(style == 0 && skyExterior)) { RenderSettings.fogDensity = style == 0 ? .058f : .022f; cam.farClipPlane = style == 0 || style == 3 ? 80 : 300; }
        horizon = null;
        if (style == 0)
        {
            // tarimas: el bloqueo de cada mueble ahora se ve entero a su altura 3D
            for (int z = 1; z < N - 1; z++) for (int x = 1; x < N - 1; x++)
                    if (mp[z, x] == 9 && !gates.Exists(g => Mathf.Abs(g.x - x) + Mathf.Abs(g.z - z) <= 1))
                        Bx(dynRoot, mFrame, .98f, .14f, .98f, x + .5f, (fh != null ? fh[z, x] : 0f) + .07f, z + .5f);
            return;
        }

        foreach (Transform c in worldRoot) Destroy(c.gameObject);
        gates.Clear(); lampPos.Clear();
        EnsureThemeMats();
        N = style == 4 ? 84 : (style == 3 ? 80 : (style == 2 ? 78 : 76));
        mp = new int[N, N]; seen = new bool[N, N];
        fh = new float[N, N]; ramp = new int[N, N]; rampLo = new float[N, N]; rampHi = new float[N, N]; coverH = new float[N, N];

        var ground = new Material(mFloor); ground.mainTextureScale = new Vector2(N / 2f, N / 2f);
        ground.color = style == 3 ? new Color(.8f, .8f, .85f) : new Color(.75f, .65f, .45f);
        Material wall = style == 2 ? GetSandMat() : style == 3 ? sBrick.mt : sCon.mt;

        // Relieve 3D a gran escala (mapas grandes de 76..84 con múltiples alturas y compuestos pseudo-abiertos)
        if (style == 1) // Acto 0: Gran Playa de Calvados (76x76)
        {
            for (int z = 1; z < N - 1; z++) for (int x = 1; x < N - 1; x++)
            {
                if ((x >= 22 && x <= 25 || x >= 38 && x <= 40) && z > 6 && z < N - 7) fh[z, x] = -.75f;
                else if (x >= 56) fh[z, x] = 2.2f;
                else if (x >= 44 && x < 56) fh[z, x] = 1.1f;
            }
            foreach (int rz in new[] { 14, 38, 60 }) { SetRamp(43, rz, 1, 0f, 1.1f); SetRamp(55, rz, 1, 1.1f, 2.2f); }
            foreach (int tx in new[] { 22, 38 }) foreach (int rz in new[] { 14, 38, 60 })
            { SetRamp(tx - 1, rz, 2, -.75f, 0f); SetRamp(tx + (tx == 22 ? 4 : 3), rz, 1, -.75f, 0f); }
            for (int z = 35; z <= 41; z++) for (int x = 47; x <= 52; x++) fh[z, x] = 2.6f;
            SetRamp(45, 38, 1, 1.1f, 1.85f); SetRamp(46, 38, 1, 1.85f, 2.6f);
        }
        else if (style == 2) // Acto 3: Red de Trincheras y Parque de Artillería (78x78)
        {
            for (int z = 1; z < N - 1; z++) for (int x = 1; x < N - 1; x++)
            {
                if (((x >= 14 && x <= 17) || (x >= 30 && x <= 33) || (x >= 46 && x <= 49)) && z > 4 && z < N - 5) fh[z, x] = -.85f;
                if (x >= 58 && z >= 16 && z <= 62) fh[z, x] = 2.0f;
            }
            foreach (int tx in new[] { 14, 30, 46 }) foreach (int rz in new[] { 16, 39, 60 })
            { SetRamp(tx - 1, rz, 2, -.85f, 0f); SetRamp(tx + 4, rz, 1, -.85f, 0f); }
            foreach (int rz in new[] { 22, 39, 56 }) { SetRamp(56, rz, 1, 0f, 1.0f); SetRamp(57, rz, 1, 1.0f, 2.0f); }
            foreach (var c0 in new[] { new Vector2(24, 24), new Vector2(40, 50), new Vector2(52, 26) })
                for (int dz = -3; dz <= 3; dz++) for (int dx = -3; dx <= 3; dx++)
                    if (dx * dx + dz * dz <= 9) fh[(int)c0.y + dz, (int)c0.x + dx] = -.6f;
            // Torre de antena de radio alemana (Acto: Silencio de Radio)
            TorreRadio3D(64f, 2.0f, 40f);
        }
        else if (style == 3) // Acto 5: Gran Aldea del Orne + Plaza Parque + 6 Casas con Azoteas (80x80)
        {
            for (int z = 2; z < N - 2; z++) for (int x = 44; x <= 48; x++) fh[z, x] = -.95f;
            foreach (int bz in new[] { 10, 34, 58 })
            {
                for (int z = bz; z <= bz + 9; z++) for (int x = 20; x <= 32; x++) fh[z, x] = 2.2f;
                SetRamp(18, bz + 4, 1, 0f, 1.1f); SetRamp(19, bz + 4, 1, 1.1f, 2.2f);
                for (int z = bz + 1; z <= bz + 8; z++) for (int x = 55; x <= 65; x++) fh[z, x] = 1.8f;
                SetRamp(53, bz + 4, 1, 0f, .9f); SetRamp(54, bz + 4, 1, .9f, 1.8f);
            }
            foreach (int pz0 in new[] { 16, 38, 62 })
            {
                for (int z = pz0; z <= pz0 + 4; z++) for (int x = 42; x <= 50; x++) fh[z, x] = 1.4f;
                for (int z = pz0 + 1; z <= pz0 + 3; z++)
                {
                    SetRamp(40, z, 1, 0f, .7f); SetRamp(41, z, 1, .7f, 1.4f);
                    SetRamp(51, z, 2, .7f, 1.4f); SetRamp(52, z, 2, 0f, .7f);
                }
            }
        }
        else // Acto 7: Gran Playa Sword al Amanecer (84x84)
        {
            for (int z = 1; z < N - 1; z++) for (int x = 1; x < N - 1; x++)
            {
                if (x >= 60) fh[z, x] = 2.4f;
                else if (x >= 40 && x < 60) fh[z, x] = 1.2f;
            }
            foreach (var c0 in new[] { new Vector2(18, 20), new Vector2(24, 56), new Vector2(32, 38), new Vector2(34, 66) })
                for (int dz = -3; dz <= 3; dz++) for (int dx = -3; dx <= 3; dx++)
                    if (dx * dx + dz * dz <= 9) fh[(int)c0.y + dz, (int)c0.x + dx] = -.65f;
            foreach (int rz in new[] { 18, 42, 66 }) { SetRamp(39, rz, 1, 0f, 1.2f); SetRamp(58, rz, 1, 1.2f, 1.8f); SetRamp(59, rz, 1, 1.8f, 2.4f); }
        }

        float alto = style == 3 ? 3.5f : 1.4f;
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
        // Estructuras abiertas de la Wehrmacht / Muro Atlántico (casamatas, dientes de dragón, erizos checos, puestos Flak)
        if (style == 1 || style == 4)
        {
            // Dos casamatas Regelbau abiertas por detrás con tronera frontal
            foreach (int cz in new[] { 15, 39 })
            {
                int cx0 = style == 1 ? 57 : 62;
                for (int dz = -3; dz <= 3; dz++)
                {
                    if (Mathf.Abs(dz) <= 1) Block3(cx0, cz + dz, 1.0f, sCon.mt, 9); // tronera saltable
                    else Block3(cx0, cz + dz, 2.8f, sCon.mt, 1);
                    if (Mathf.Abs(dz) == 3) for (int dx = 1; dx <= 4; dx++) Block3(cx0 + dx, cz + dz, 2.8f, sCon.mt, 1);
                }
                Prop(worldRoot, "flak", cx0 + 2, cz); mp[cz, cx0 + 2] = 9;
            }
            // Lanchas de desembarco Higgins (LCVP) varadas en la orilla + bandera aliada en la cabeza de playa
            foreach (int hz in new[] { 13, 39 })
            {
                if (mp[hz, 6] == 0) { mp[hz, 6] = 9; Prop(worldRoot, "higgins", 6, hz); Cover(6, hz, 1.15f); }
            }
            if (mp[20, 4] == 0) { mp[20, 4] = 9; Prop(worldRoot, "flag_allied", 4, 20); Cover(4, 20, 1.1f); }
            int fx0 = style == 1 ? 58 : 63;
            if (mp[11, fx0] == 0) { Prop(worldRoot, "flag_axis", fx0, 11); mp[11, fx0] = 9; }
            if (mp[54, fx0] == 0) { Prop(worldRoot, "radar", fx0, 54); mp[54, fx0] = 9; }
            if (mp[26, 22] == 0) { Prop(worldRoot, "searchlight", 22, 26); mp[26, 22] = 9; }
            // Línea dispersa de dientes de dragón y erizos checos en la playa
            for (int z = 4; z < N - 4; z += 4)
            {
                int ox = style == 1 ? 14 + (z % 8) : 16 + (z % 6);
                if (ramp[z, ox] == 0 && mp[z, ox] == 0) { mp[z, ox] = 9; Prop(worldRoot, (z / 4) % 2 == 0 ? "hedgehog" : "dragon", ox, z); Cover(ox, z, 1.05f); }
            }
        }
        else if (style == 2)
        {
            // Búnker de radio elevado (Funkbunker) con antena, radar, reflectores y bandera del Eje
            Prop(worldRoot, "radio", 47, 27); mp[27, 47] = 9; Cover(47, 27, 1.2f);
            Prop(worldRoot, "radar", 47, 22); mp[22, 47] = 9; Cover(47, 22, 1.5f);
            Prop(worldRoot, "flag_axis", 47, 32); mp[32, 47] = 9; Cover(47, 32, 1.1f);
            if (mp[27, 22] == 0) { Prop(worldRoot, "searchlight", 22, 27); mp[27, 22] = 9; }
            Cy(worldRoot, mSTL, .05f, 7f, 48.5f, fh[27, 48] + 3.5f, 27.5f).localRotation = Quaternion.identity;
            foreach (int rz in new[] { 18, 36 })
                for (int dx = -1; dx <= 1; dx++) if (mp[rz, 43 + dx] == 0) { mp[rz, 43 + dx] = 9; Prop(worldRoot, "sand", 43 + dx, rz); Cover(43 + dx, rz, .65f); }
        }
        else if (style == 3)
        {
            // Aldea del Orne: 6 casas normandas + plaza central tipo parque con fuente, árboles y farolas
            foreach (int bz in new[] { 10, 34, 58 })
            {
                for (int x = 20; x <= 32; x++)
                    if (x != 25 && x != 26) { Block3(x, bz, 2.6f, sBrick.mt, 1); Block3(x, bz + 9, 2.6f, sBrick.mt, 1); }
            }
            Prop(worldRoot, "fountain", 12, 40); mp[40, 12] = 9;
            foreach (int tz in new[] { 26, 52 }) { Prop(worldRoot, "tree", 10, tz); mp[tz, 10] = 9; Prop(worldRoot, "bench", 14, tz); mp[tz, 14] = 9; }
            Prop(worldRoot, "lamp_post", 12, 32); mp[32, 12] = 9; Prop(worldRoot, "lamp_post", 12, 48); mp[48, 12] = 9;
            foreach (int sz in new[] { 24, 54 }) { mp[sz, 36] = 9; Prop(worldRoot, "hedgehog", 36, sz); Cover(36, sz, 1.05f); }
            Prop(worldRoot, "flag_axis", 36, 40); mp[40, 36] = 9;
            Prop(worldRoot, "flag_axis", 60, 40); mp[40, 60] = 9;
        }

        for (int i = 0; i < (style == 4 ? 95 : 55); i++)   // coberturas variadas y espacios abiertos para flanquear
        {
            Vector2 p = Free2(6); int x = (int)p.x, z = (int)p.y;
            if (ramp[z, x] != 0 || mp[z, x - 1] != 0 || mp[z, x + 1] != 0) continue;
            string pkKind = i % 5 == 0 ? "hedgehog" : (i % 5 == 1 ? "dragon" : (i % 3 == 0 ? "crate" : "sand"));
            mp[z, x] = 9; Prop(worldRoot, pkKind, x, z); Cover(x, z, coverH[z, x]);
        }

        EnsureConnected(2, N / 2, null);
        // Construir malla 3D del terreno exterior con colisionador
        var extMbs = new Dictionary<Material, MB>();
        muroMat = new Material[N, N]; MejorasViejas(style, wall);
        BuildFloorMesh(extMbs, ground, wall, mFw, null); MurosAMalla(extMbs);
        foreach (var kv in extMbs)
        {
            var ms = kv.Value.Build(); garbage.Add(ms);
            var go = new GameObject("ExtGeo"); go.transform.SetParent(worldRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = ms; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = kv.Key;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            go.AddComponent<MeshCollider>().sharedMesh = ms;
        }

        Px = 2.5f; Pz = N / 2 + .5f; Py = SampleFloorY(Px, Pz); vy = 0; grounded = true; yaw = PI / 2; pit = 0;
        EXT = new Vector2(N - 2.5f, N / 2 + .5f);
        float exY = SampleFloorY(EXT.x, EXT.y);
        Bx(worldRoot, mExit, .15f, 3, .15f, N - 1.1f, exY + 1.5f, EXT.y - .7f); Bx(worldRoot, mExit, .15f, 3, .15f, N - 1.1f, exY + 1.5f, EXT.y + .7f);
        Bx(worldRoot, mExit, .15f, .15f, 1.55f, N - 1.1f, exY + 3, EXT.y);

        skyMoon = new GameObject("Luna").AddComponent<Light>(); skyMoon.transform.SetParent(worldRoot, false);
        skyMoon.type = LightType.Directional;
        skyMoon.cullingMask = ~(1 << VML); skyMoon.shadows = hq ? LightShadows.Soft : LightShadows.None;
        int initSky = style == 4 ? 3 : (style == 3 ? 2 : (style == 2 ? 1 : 0));
        ApplySky(initSky, false);

        {   // [Claude :)] los mapas exteriores (76-84 de lado) tenian ~10 enemigos: se rellenan
            int extraWant = style == 4 ? 26 : (style == 3 ? 22 : 18);
            while (en.Count < extraWant) { Vector2 pEx = Free2(14); Spawn(pEx.x, pEx.y, R(5) == 0); }
        }
        foreach (var e in en) { Vector2 p = Free2(14); e.x = p.x; e.z = p.y; e.homeX = p.x; e.homeZ = p.y; e.lastX = p.x; e.lastZ = p.y; e.y = SampleFloorY(p.x, p.y); e.g.position = new Vector3(p.x, e.y, p.y); }
        foreach (var k in pk) { Vector2 p = Free2(6); k.x = p.x; k.z = p.y; k.y = SampleFloorY(p.x, p.y); k.o.position = new Vector3(p.x, k.y + .35f, p.y); }
        SoldadosDiferidos(); Bfs(); } void Drops()
    {
        foreach (var e in en)
        {
            if (!e.dead || !looted.Add(e)) continue;
            float r = Random.value; int slot = -1;
            if (e.o && !owned[0]) slot = 0;
            else if (e.o && !owned[9]) slot = 9;
            else if (e.o && !owned[5]) slot = 5;
            else if (r < .11f && !owned[10]) slot = 10;
            else if (r < .19f && !owned[4]) slot = 4;
            else if (r < .27f && !owned[2]) slot = 2;
            else if (r < .34f && !owned[11] && lv >= 2) slot = 11;
            else if (r < .41f && !owned[7]) slot = 7;
            else if (r < .48f && !owned[8]) slot = 8;
            if (slot >= 0)
            {
                var t = new GameObject("Drop").transform; t.SetParent(dynRoot, false); t.position = new Vector3(e.x, e.y + .28f, e.z);
                Bx(t, mSTL, .055f, .075f, slot == 4 || slot == 7 ? .55f : .35f, 0, 0, 0);
                Cy(t, mDK, .016f, slot == 4 || slot == 7 ? .55f : .38f, 0, .015f, .32f);
                Bx(t, mWD, .05f, .11f, .26f, 0, -.03f, -.22f);
                if (slot == 0 || slot == 3 || slot == 6) Bx(t, mDK, .03f, .16f, .05f, 0, -.1f, .1f);
                Bx(t, mLamp, .04f, .04f, .04f, 0, .22f, 0);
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
            owned[l.slot] = true; var gr = GetSfx("GRAB"); if (gr != null) PlayClip(gr, .65f);
            string kHint = l.slot < 9 ? (l.slot + 1).ToString() : (l.slot == 9 ? "0" : (l.slot == 10 ? "-" : "="));
            Say("Recogiste: " + WP[l.slot].n + " (tecla " + kHint + ")");
            Destroy(l.t.gameObject); loot.RemoveAt(i);
        }
    }
}

public partial class OperacionOverlord { void Swap(int i) { if (storyInit && owned[1] && !owned[i]) { float w = Input.GetAxisRaw("Mouse ScrollWheel"); if (w == 0) return; do i = (i + (w < 0 ? 1 : NW - 1)) % NW; while (!owned[i]); } SwapBase(i); } }

// ===== OverlordPlus.cs =====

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
        int[,] size = { { 5, 4 }, { 5, 5 }, { 6, 5 }, { 6, 5 } };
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
        // palma, 4 dedos articulados, pulgar, bocamanga y reloj militar en muñeca izquierda
        K(g, mSKN, .032f, .095f, p.y, p.z, 15);
        for (int i = 0; i < 4; i++)
        {
            float fz = p.z - .03f + i * .021f;
            S(g, mSKN, .025f, .033f, p.y + .014f, fz); // nudillo
            Pieza(g, mSKN, Pv(.034f, p.y + .014f, fz), Pv(.012f, p.y - .025f, fz), .017f, .016f); // falange
        }
        Pieza(g, mSKN, Pv(-.028f, p.y + .005f, p.z - .02f), Pv(-.02f, p.y + .028f, p.z + .03f), .02f, .02f); // pulgar
        var d = p - hombro;
        Vector3 wrist = Vector3.Lerp(p, hombro, .18f);
        Tubo(g, mSKN, p, wrist, .031f);
        Tubo(g, mSLV, wrist, hombro, .044f);
        var cuff = Prim(PrimitiveType.Cylinder, g, mOlive, wrist, new Vector3(.094f, .018f, .094f));
        cuff.localRotation = Quaternion.FromToRotation(Vector3.up, d);
        if (hombro.x < 0)
        {
            Bx(g, mDK, .012f, .032f, .032f, wrist.x - .034f, wrist.y + .012f, wrist.z);
            Bx(g, mLamp, .006f, .02f, .02f, wrist.x - .039f, wrist.y + .012f, wrist.z);
        }
    }

    // ---------- piezas de armas ----------
    // Todo se define por extremos (a -> b) y cada unión se solapa con la pieza vecina,
    // así ninguna parte queda flotando: cuerpo, cañón, empuñadura, cargador y culata se tocan.
    static Vector3 Pv(float x, float y, float z) { return new Vector3(x, y, z); }

    // caja entre dos puntos: w = ancho (X), h = grosor (perpendicular), ex = solape extra en ambos extremos
    Transform Pieza(Transform g, Material m, Vector3 a, Vector3 b, float w, float h, float ex = 0)
    {
        Vector3 d = (b - a).normalized; a -= d * ex; b += d * ex;
        Vector3 up = Mathf.Abs(Vector3.Dot(d, Vector3.up)) > .98f ? Vector3.back : Vector3.up;
        var t = Prim(PrimitiveType.Cube, g, m, (a + b) / 2, new Vector3(w, h, (b - a).magnitude));
        t.localRotation = Quaternion.LookRotation(b - a, up); return t;
    }

    // cilindro entre dos puntos
    Transform Tubo(Transform g, Material m, Vector3 a, Vector3 b, float r)
    {
        Vector3 d = b - a;
        var t = Prim(PrimitiveType.Cylinder, g, m, (a + b) / 2, new Vector3(r * 2, d.magnitude / 2, r * 2));
        t.localRotation = Quaternion.FromToRotation(Vector3.up, d); return t;
    }
    Transform TuboZ(Transform g, Material m, float r, float z0, float z1, float x, float y)
    { return Tubo(g, m, Pv(x, y, z0), Pv(x, y, z1), r); }

    // sólido de revolución a lo largo de Z: pares (radio, distancia desde z0); empezar y acabar en radio 0 lo cierra
    Transform Revol(Transform g, Material m, float x, float y, float z0, params float[] p)
    {
        string k = "rv" + string.Join<float>(",", p); Mesh me;
        if (!formas.TryGetValue(k, out me)) { me = Torno(p); formas[k] = me; }
        var t = Prim(PrimitiveType.Sphere, g, m, Pv(x, y, z0), Vector3.one);
        t.GetComponent<MeshFilter>().sharedMesh = me; t.localRotation = Quaternion.Euler(90, 0, 0); return t;
    }

    // guardamonte con gatillo, colgado de la pieza que está justo encima (yTop)
    void Guardamonte(Transform g, float yTop, float zF, float zR, float prof)
    {
        Vector3 a = Pv(0, yTop + .004f, zF), b = Pv(0, yTop - prof, zF - .012f), c = Pv(0, yTop - prof, zR + .006f), d = Pv(0, yTop + .004f, zR);
        Pieza(g, mDK, a, b, .008f, .008f, .004f); Pieza(g, mDK, b, c, .008f, .008f, .004f); Pieza(g, mDK, c, d, .008f, .008f, .004f);
        float zm = (zF + zR) / 2;
        Pieza(g, mSTL, Pv(0, yTop + .004f, zm), Pv(0, yTop - prof * .7f, zm - .012f), .007f, .009f);
    }

    // culata: tramo de madera/metal con su cantonera pegada al extremo
    void Culata(Transform g, Material m, Vector3 a, Vector3 b, float w, float h)
    {
        Pieza(g, m, a, b, w, h, .004f);
        Vector3 d = (b - a).normalized;
        Pieza(g, mDK, b - d * .004f, b + d * .012f, w + .003f, h + .006f);
    }

    // alza (dos orejas) y punto de mira, apoyados en la base de cada uno
    void Miras(Transform g, float ht, float zr, float br, float zf, float bf, float hueco)
    {
        float hr = ht - br + .004f, hf = ht - bf + .004f;
        for (int i = -1; i <= 1; i += 2) Bx(g, mDK, .007f, hr, .012f, i * hueco, br - .004f + hr / 2, zr);
        Bx(g, mDK, .006f, hf, .01f, 0, bf - .004f + hf / 2, zf);
    }

    void Armas()
    {
        for (int n = 0; n < NW; n++)
        {
            var g = GN[n];
            foreach (Transform t in g) if (t != FLS[n]) Destroy(t.gameObject);
            float ht = -WP[n].ay + (n == 5 ? .012f : .016f);   // altura de la línea de mira
            Vector3 boca = Pv(0, .02f, .7f);
            if (n == 0) { ArmaMP40(g, ht); boca = Pv(0, .015f, .66f); }
            if (n == 1) { ArmaWelrod(g, ht); boca = Pv(0, .02f, .5f); }
            if (n == 2) { ArmaTrench(g, ht); boca = Pv(0, .04f, .77f); }
            if (n == 3) { ArmaSten(g, ht); boca = Pv(0, .015f, .66f); }
            if (n == 4) { ArmaKar98(g); boca = Pv(0, .026f, .82f); }
            if (n == 5) { ArmaP38(g, ht); boca = Pv(0, .036f, .26f); }
            if (n == 6) { ArmaThompson(g, ht); boca = Pv(0, .025f, .64f); }
            if (n == 7) { ArmaG43(g, ht); boca = Pv(0, .037f, .8f); }
            if (n == 8) { ArmaBren(g, ht); boca = Pv(0, .015f, .92f); }
            if (n == 9) { ArmaStG44(g, ht); boca = Pv(0, .02f, .78f); }
            if (n == 10) { ArmaGarand(g, ht); boca = Pv(0, .024f, .84f); }
            if (n == 11) { ArmaBazooka(g, ht); boca = Pv(0, .04f, .95f); }
            FLS[n].localPosition = boca;
            Mano(g, new Vector3(0, -.05f, n == 1 || n == 5 ? .02f : .3f), new Vector3(-.22f, -.32f, -.1f));
            Mano(g, new Vector3(0, -.085f, -.05f), new Vector3(.24f, -.36f, -.45f));
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = VML;
            Biselar(g);
        }
    }

    // ---- StG 44 (Sturmgewehr 44): primer fusil de asalto, cargador curvo característico
    void ArmaStG44(Transform g, float ht)
    {
        Culata(g, mWD, Pv(0, -.01f, -.04f), Pv(0, -.035f, -.32f), .044f, .095f);
        Bx(g, mSTL, .046f, .072f, .36f, 0, .005f, .12f);
        Bx(g, mDK, .04f, .05f, .24f, 0, .01f, .42f);
        TuboZ(g, mDK, .015f, .28f, .54f, 0, .038f); // tubo de gases superior
        TuboZ(g, mDK, .012f, .45f, .74f, 0, .02f);  // cañón
        Pieza(g, mDK, Pv(0, -.02f, .02f), Pv(0, -.12f, -.025f), .036f, .044f);
        Guardamonte(g, -.038f, .085f, .015f, .044f);
        // cargador curvo banana
        Pieza(g, mSTL, Pv(0, -.03f, .21f), Pv(0, -.13f, .23f), .03f, .062f, .005f);
        Pieza(g, mDK, Pv(0, -.13f, .23f), Pv(0, -.23f, .27f), .028f, .06f, .005f);
        Bx(g, mDK, .02f, .028f, .022f, 0, .046f, .69f);
        Miras(g, ht, .04f, .042f, .69f, .035f, .011f);
    }

    // ---- M1 Garand: fusil semiautomático estándar del Ejército de EE.UU.
    void ArmaGarand(Transform g, float ht)
    {
        Culata(g, mWD, Pv(0, -.01f, -.05f), Pv(0, -.045f, -.34f), .046f, .098f);
        Bx(g, mWD, .052f, .065f, .56f, 0, -.01f, .22f);
        Bx(g, mWD, .044f, .04f, .34f, 0, .02f, .42f);
        Bx(g, mSTL, .048f, .052f, .22f, 0, .022f, .08f);
        TuboZ(g, mDK, .013f, .52f, .81f, 0, .024f);
        TuboZ(g, mDK, .011f, .52f, .76f, 0, .006f);
        Bx(g, mDK, .022f, .026f, .024f, 0, .045f, .77f);
        Miras(g, ht, .02f, .048f, .77f, .036f, .012f);
    }

    // ---- Bazooka M1A1: lanzacohetes antitanque estadounidense
    void ArmaBazooka(Transform g, float ht)
    {
        TuboZ(g, mOlive, .052f, -.32f, .92f, 0, .04f); // tubo lanzador principal
        TuboZ(g, mDK, .058f, .86f, .94f, 0, .04f);    // boca reforzada
        TuboZ(g, mDK, .058f, -.34f, -.26f, 0, .04f);  // tobera trasera
        Bx(g, mWD, .044f, .06f, .22f, 0, -.02f, -.04f); // apoyo de hombro
        Pieza(g, mDK, Pv(0, -.01f, .16f), Pv(0, -.12f, .14f), .036f, .042f);
        Pieza(g, mDK, Pv(0, -.01f, .42f), Pv(0, -.11f, .42f), .034f, .04f);
        Guardamonte(g, -.02f, .22f, .15f, .042f);
        Bx(g, mSTL, .018f, .05f, .04f, -.058f, .055f, .58f); // mira lateral
    }

    // ---- MP40: receptor tubular, cargador que sirve de empuñadura delantera, culata plegable (se añade aparte)
    void ArmaMP40(Transform g, float ht)
    {
        TuboZ(g, mSTL, .029f, -.08f, .3f, 0, .015f);                    // receptor
        S(g, mSTL, .058f, 0, .015f, -.08f);                             // tapa trasera
        Bx(g, mDK, .05f, .06f, .31f, 0, -.022f, .105f);                 // caja inferior
        Bx(g, mDK, .036f, .05f, .03f, 0, -.005f, -.088f);               // bisagra de la culata
        Bx(g, mDK, .05f, .06f, .09f, 0, -.035f, .3f);                   // alojamiento del cargador
        Bx(g, mSTL, .03f, .17f, .06f, 0, -.13f, .3f);                   // cargador
        Bx(g, mDK, .034f, .01f, .065f, 0, -.218f, .3f);
        TuboZ(g, mSTL, .02f, .28f, .5f, 0, .015f);                     // funda del cañón
        TuboZ(g, mSTL, .023f, .47f, .5f, 0, .015f);
        TuboZ(g, mDK, .011f, .48f, .6f, 0, .015f);                     // cañón
        Revol(g, mDK, 0, .015f, .57f, 0, 0, .017f, 0, .017f, .05f, 0, .05f);   // tuerca de boca
        Pieza(g, mDK, Pv(0, -.03f, .005f), Pv(0, -.13f, -.045f), .034f, .042f);   // empuñadura
        Guardamonte(g, -.052f, .08f, .0f, .045f);
        Bx(g, mDK, .03f, .016f, .035f, .04f, .025f, .05f);              // palanca de montar
        Bx(g, mDK, .006f, .018f, .07f, .027f, .012f, .12f);             // ventana de expulsión
        Pieza(g, mDK, Pv(0, -.005f, .28f), Pv(0, -.018f, .47f), .018f, .016f); // barra de apoyo bajo el cañón
        Bx(g, mDK, .018f, .028f, .018f, .028f, .015f, .54f); // anilla correa
        Bx(g, mSTL, .022f, .024f, .022f, 0, .038f, .595f); // túnel del punto de mira
        Miras(g, ht, .02f, .044f, .595f, .031f, .012f);
    }

    // ---- Welrod: tubo silenciador continuo, cerrojo atrás, cargador dentro de la empuñadura
    void ArmaWelrod(Transform g, float ht)
    {
        TuboZ(g, mDK, .024f, -.01f, .46f, 0, .02f);
        Revol(g, mDK, 0, .02f, .45f, 0, 0, .024f, 0, .022f, .02f, .016f, .035f, 0, .035f);
        foreach (float z in new[] { .1f, .2f, .3f, .4f }) TuboZ(g, mSTL, .0265f, z, z + .012f, 0, .02f);
        TuboZ(g, mSTL, .027f, -.04f, -.01f, 0, .02f);                  // collar trasero
        TuboZ(g, mSTL, .011f, -.12f, .02f, 0, .02f);                    // cerrojo
        S(g, mSTL, .03f, 0, .02f, -.125f);                              // pomo del cerrojo
        Pieza(g, mDK, Pv(0, .012f, .035f), Pv(0, -.13f, .01f), .034f, .05f);   // empuñadura
        Bx(g, mDK, .036f, .012f, .058f, 0, -.133f, .008f);              // culatín del cargador
        Guardamonte(g, -.004f, .09f, .03f, .04f);
        Bx(g, mSTL, .012f, .012f, .03f, .026f, .03f, .0f);              // seguro
        Pieza(g, mSTL, Pv(0, .02f, -.09f), Pv(.035f, .02f, -.09f), .008f, .008f); // palanca cerrojo
        Bx(g, mExit, .005f, .006f, .006f, 0, ht + .002f, .44f); // punto luminoso nocturno
        Miras(g, ht, .03f, .044f, .44f, .044f, .011f);
    }

    // ---- M1897 Trench: protector térmico, tubo-depósito bajo el cañón, corredera de madera
    void ArmaTrench(Transform g, float ht)
    {
        Bx(g, mSTL, .05f, .08f, .24f, 0, .02f, .06f);                  // receptor
        Bx(g, mDK, .006f, .025f, .08f, .027f, .035f, .06f);            // ventana de expulsión
        TuboZ(g, mSTL, .018f, .1f, .72f, 0, .04f);                     // cañón
        TuboZ(g, mDK, .025f, .3f, .62f, 0, .04f);                      // protector térmico
        TuboZ(g, mSTL, .027f, .3f, .315f, 0, .04f); TuboZ(g, mSTL, .027f, .605f, .62f, 0, .04f);
        TuboZ(g, mDK, .015f, .14f, .64f, 0, -.005f);                   // tubo del depósito
        TuboZ(g, mSTL, .018f, .62f, .65f, 0, -.005f);
        Bx(g, mSTL, .03f, .07f, .03f, 0, .015f, .6f);                  // abrazaderas cañón-tubo
        Bx(g, mSTL, .03f, .07f, .03f, 0, .015f, .33f);
        Bx(g, mWD, .055f, .07f, .2f, 0, -.01f, .3f);                   // corredera
        for (int i = 0; i < 4; i++) Bx(g, mDK, .057f, .073f, .006f, 0, -.01f, .24f + i * .03f);
        Pieza(g, mWD, Pv(0, .02f, -.05f), Pv(0, -.005f, -.22f), .04f, .075f, .004f);   // cuello
        Pieza(g, mWD, Pv(0, .012f, -.03f), Pv(0, -.095f, -.07f), .036f, .045f);        // caída hacia la mano
        Culata(g, mWD, Pv(0, -.005f, -.2f), Pv(0, -.05f, -.37f), .042f, .1f);
        Guardamonte(g, -.02f, .07f, -.01f, .045f);
        Pieza(g, mSTL, Pv(0, .052f, -.045f), Pv(0, .08f, -.075f), .012f, .018f);       // martillo
        for (int i = 0; i < 6; i++) TuboZ(g, mSTL, .0265f, .33f + i * .05f, .342f + i * .05f, 0, .04f); // anillos del disipador
        Bx(g, mSTL, .026f, .038f, .04f, 0, -.018f, .67f); // engarce de bayoneta
        Bx(g, sBuck, .01f, .015f, .05f, .026f, .035f, .06f); // teja elevadora latón
        Miras(g, ht, .0f, .06f, .705f, .058f, .012f);
        S(g, sBuck, .012f, 0, ht - .004f, .705f);
    }

    // ---- Sten Mk IIS: tubo, silenciador largo, cargador lateral y culata de tubo con placa en T
    void ArmaSten(Transform g, float ht)
    {
        TuboZ(g, mDK, .027f, -.1f, .3f, 0, .015f);
        Revol(g, mSTL, 0, .015f, -.12f, 0, 0, .029f, 0, .029f, .025f, 0, .025f);
        TuboZ(g, mDK, .036f, .2f, .62f, 0, .015f);                    // silenciador
        foreach (float z in new[] { .26f, .34f, .42f, .5f, .58f }) TuboZ(g, mSTL, .0385f, z, z + .012f, 0, .015f);
        Revol(g, mSTL, 0, .015f, .61f, 0, 0, .034f, 0, .03f, .02f, 0, .02f);
        Bx(g, mDK, .04f, .035f, .14f, 0, -.025f, .02f);                // caja del disparador
        Bx(g, mDK, .06f, .05f, .07f, -.045f, .015f, .1f);              // alojamiento del cargador lateral
        Bx(g, mSTL, .17f, .03f, .05f, -.15f, .015f, .1f);              // cargador
        Bx(g, mDK, .01f, .036f, .054f, -.238f, .015f, .1f);
        Pieza(g, mDK, Pv(0, -.005f, .0f), Pv(0, -.125f, -.045f), .032f, .036f);       // empuñadura
        Guardamonte(g, -.04f, .085f, .0f, .04f);
        Bx(g, mDK, .03f, .018f, .035f, .04f, .03f, .03f);              // palanca de montar
        Bx(g, mSTL, .006f, .02f, .06f, .027f, .02f, .12f);
        Tubo(g, mSTL, Pv(0, .0f, -.1f), Pv(0, -.005f, -.42f), .009f);                  // culata de tubo
        Pieza(g, mSTL, Pv(0, .005f, -.25f), Pv(0, -.045f, -.42f), .012f, .012f); // tirante triangular de culata
        Bx(g, sBuck, .015f, .02f, .04f, -.06f, .025f, .1f); // cartucho latón visible
        Bx(g, mDK, .08f, .05f, .012f, 0, -.005f, -.425f);              // placa en T
        Miras(g, ht, -.02f, .042f, .27f, .051f, .012f);
    }

    // ---- Kar98k con mira: caja de madera, cerrojo con manija acodada, visor sobre dos anillas
    void ArmaKar98(Transform g)
    {
        Bx(g, mWD, .042f, .07f, .55f, 0, -.015f, .275f);               // guardamanos
        Bx(g, mSTL, .04f, .05f, .2f, 0, .02f, .07f);                   // receptor
        TuboZ(g, mSTL, .012f, .15f, .8f, 0, .026f);                    // cañón
        TuboZ(g, mDK, .0145f, .775f, .8f, 0, .026f);
        Bx(g, mSTL, .048f, .076f, .015f, 0, -.012f, .5f);              // abrazadera
        Bx(g, mSTL, .044f, .05f, .02f, 0, -.01f, .56f);                // abocinado
        Bx(g, mDK, .03f, .012f, .1f, 0, -.052f, .13f);                 // placa del depósito
        Pieza(g, mWD, Pv(0, .012f, -.03f), Pv(0, -.005f, -.2f), .04f, .07f, .004f);   // cuello
        Pieza(g, mWD, Pv(0, .012f, -.03f), Pv(0, -.095f, -.07f), .034f, .045f);        // caída hacia la mano
        Culata(g, mWD, Pv(0, -.005f, -.19f), Pv(0, -.05f, -.4f), .042f, .11f);
        Guardamonte(g, -.045f, .1f, .01f, .04f);
        TuboZ(g, mSTL, .011f, -.06f, .1f, 0, .04f);                    // cerrojo
        Tubo(g, mSTL, Pv(.01f, .04f, -.035f), Pv(.065f, .03f, -.035f), .006f);         // manija
        Tubo(g, mSTL, Pv(.065f, .03f, -.035f), Pv(.075f, -.005f, -.045f), .006f);
        S(g, mSTL, .024f, .077f, -.012f, -.048f);
        Bx(g, mDK, .026f, .036f, .028f, 0, .057f, .02f);               // anillas del visor
        Bx(g, mDK, .026f, .036f, .028f, 0, .057f, .15f);
        TuboZ(g, mDK, .021f, -.07f, .2f, 0, .095f);                    // visor
        Revol(g, mDK, 0, .095f, .2f, 0, 0, .022f, 0, .032f, .035f, .032f, .065f, 0, .065f);
        Revol(g, mDK, 0, .095f, -.095f, 0, 0, .026f, 0, .026f, .025f, .021f, .035f, 0, .035f);
        Tubo(g, mSTL, Pv(0, .105f, .1f), Pv(0, .13f, .1f), .009f);     // torreta de elevación
        Tubo(g, mSTL, Pv(.02f, .095f, .1f), Pv(.04f, .095f, .1f), .009f);   // torreta de deriva
        TuboZ(g, mDK, .004f, .52f, .76f, 0, .004f); // baqueta de limpieza
        Bx(g, mSTL, .018f, .028f, .025f, 0, .004f, .74f); // engarce bayoneta
        Cy(g, mExit, .02f, .006f, 0, .095f, .26f); // lente óptica delantera
    }

    // ---- Walther P38: corredera, armazón, cañón asomando y empuñadura inclinada
    void ArmaP38(Transform g, float ht)
    {
        Bx(g, mSTL, .028f, .036f, .2f, 0, .035f, .08f);                // corredera
        Bx(g, mDK, .018f, .008f, .19f, 0, .056f, .08f);                // cinta superior
        Bx(g, mDK, .026f, .03f, .22f, 0, .007f, .08f);                 // armazón
        for (int i = 0; i < 3; i++) Bx(g, mDK, .03f, .03f, .004f, 0, .035f, -.012f + i * .008f);   // estrías
        TuboZ(g, mSTL, .009f, .15f, .235f, 0, .036f);                  // cañón
        TuboZ(g, mDK, .014f, .17f, .19f, 0, .036f);
        Pieza(g, mDK, Pv(0, .008f, .012f), Pv(0, -.125f, -.03f), .03f, .045f);        // empuñadura
        Bx(g, mDK, .032f, .012f, .055f, 0, -.13f, -.032f);             // culatín del cargador
        Guardamonte(g, -.008f, .1f, .03f, .032f);
        Bx(g, mSTL, .008f, .016f, .014f, 0, .05f, -.026f);             // martillo
        Bx(g, mRing, .006f, .006f, .01f, 0, .052f, -.015f); // indicador recámara cargada
        Bx(g, mSTL, .034f, .075f, .038f, 0, -.06f, -.01f); // cachas estriadas
        Miras(g, ht, -.01f, .058f, .165f, .058f, .008f);
    }

    // ---- Thompson M1A1: receptor, guardamanos y culata de madera, cargador recto de 30
    void ArmaThompson(Transform g, float ht)
    {
        Bx(g, mSTL, .05f, .07f, .3f, 0, .015f, .06f);                  // receptor
        TuboZ(g, mSTL, .0145f, .18f, .6f, 0, .025f);                   // cañón
        Bx(g, mWD, .054f, .065f, .2f, 0, -.005f, .3f);                 // guardamanos
        TuboZ(g, mSTL, .02f, .4f, .43f, 0, .025f);                     // anillo del cañón
        Revol(g, mDK, 0, .025f, .57f, 0, 0, .017f, 0, .017f, .04f, 0, .04f);
        Bx(g, mDK, .026f, .17f, .045f, 0, -.1f, .13f);                 // cargador
        Bx(g, mDK, .03f, .01f, .05f, 0, -.188f, .13f);
        Pieza(g, mWD, Pv(0, -.01f, .005f), Pv(0, -.13f, -.045f), .034f, .04f);        // empuñadura
        Guardamonte(g, -.02f, .07f, -.005f, .045f);
        Pieza(g, mWD, Pv(0, .012f, -.09f), Pv(0, -.01f, -.22f), .04f, .07f, .004f);   // cuello
        Culata(g, mWD, Pv(0, -.01f, -.2f), Pv(0, -.05f, -.37f), .042f, .095f);
        Bx(g, mDK, .03f, .014f, .03f, .038f, .04f, .04f);              // palanca de montar
        Bx(g, mDK, .006f, .03f, .07f, .026f, .025f, .1f);              // ventana de expulsión
        Bx(g, mDK, .036f, .012f, .04f, 0, .054f, -.04f);               // base del alza
        for (int i = 0; i < 4; i++) Bx(g, mSTL, .028f, .005f, .048f, 0, -.05f - i * .035f, .13f); // nervaduras del cargador
        Bx(g, mDK, .012f, .012f, .018f, .028f, .03f, .04f); // palanca de montar lateral
        Miras(g, ht, -.04f, .05f, .56f, .0395f, .012f);
        for (int i = -1; i <= 1; i += 2) Bx(g, mDK, .005f, .03f, .012f, i * .011f, .055f, .56f);   // orejas del punto de mira
    }

    // ---- Gewehr 43: caja de madera con cubrecañón, cargador de caja, cerrojo y carril del visor
    void ArmaG43(Transform g, float ht)
    {
        Bx(g, mSTL, .046f, .05f, .24f, 0, .03f, .06f);                 // receptor
        Bx(g, mWD, .044f, .065f, .52f, 0, -.012f, .26f);               // caja
        Bx(g, mWD, .04f, .034f, .3f, 0, .037f, .34f);                  // cubrecañón
        TuboZ(g, mSTL, .012f, .15f, .76f, 0, .037f);                   // cañón
        Revol(g, mDK, 0, .037f, .73f, 0, 0, .016f, 0, .016f, .035f, 0, .035f);
        TuboZ(g, mDK, .019f, .695f, .705f, 0, .037f);                  // base del punto de mira
        Bx(g, mDK, .03f, .12f, .07f, 0, -.07f, .11f);                  // cargador
        Bx(g, mSTL, .034f, .01f, .074f, 0, -.13f, .11f);
        Bx(g, mDK, .01f, .03f, .14f, -.028f, .04f, .08f);              // carril lateral
        Tubo(g, mSTL, Pv(.02f, .035f, .02f), Pv(.055f, .035f, .02f), .006f);           // manija
        S(g, mSTL, .018f, .058f, .035f, .02f);
        Pieza(g, mWD, Pv(0, .012f, -.06f), Pv(0, -.012f, -.22f), .04f, .075f, .004f); // cuello
        Pieza(g, mWD, Pv(0, .012f, -.03f), Pv(0, -.095f, -.07f), .034f, .045f);       // caída hacia la mano
        Culata(g, mWD, Pv(0, -.012f, -.2f), Pv(0, -.055f, -.37f), .042f, .1f);
        Guardamonte(g, -.0445f, .08f, .0f, .04f);
        TuboZ(g, mSTL, .01f, .42f, .62f, 0, .053f); // toma de gases superior
        Bx(g, mSTL, .016f, .028f, .025f, 0, .054f, .62f);
        Miras(g, ht, .1f, .055f, .7f, .049f, .012f);
    }

    // ---- Bren Mk II: cargador curvo arriba, cañón con aletas, cilindro de gases, bipode
    void ArmaBren(Transform g, float ht)
    {
        Bx(g, mSTL, .07f, .085f, .4f, 0, 0, .09f);                     // receptor
        Bx(g, mDK, .006f, .03f, .12f, .036f, .02f, .1f);               // ventana de expulsión
        Bx(g, mDK, .045f, .03f, .09f, 0, .055f, .1f);                  // alojamiento del cargador
        Pieza(g, mDK, Pv(0, .06f, .1f), Pv(0, .12f, .11f), .03f, .042f, .01f);        // cargador curvo
        Pieza(g, mDK, Pv(0, .12f, .11f), Pv(0, .17f, .14f), .03f, .042f, .01f);
        TuboZ(g, mDK, .019f, .25f, .8f, 0, .015f);                     // cañón
        for (int i = 0; i < 5; i++) TuboZ(g, mSTL, .023f, .3f + i * .03f, .312f + i * .03f, 0, .015f);
        TuboZ(g, mSTL, .015f, .2f, .62f, 0, -.02f);                    // cilindro de gases
        TuboZ(g, mDK, .0175f, .6f, .64f, 0, -.02f);
        Bx(g, mDK, .03f, .04f, .04f, 0, -.004f, .3f);                  // bloques cañón-cilindro
        Bx(g, mDK, .03f, .04f, .04f, 0, -.004f, .58f);
        Bx(g, mDK, .012f, .036f, .014f, 0, .048f, .4f);                // asa de transporte
        Bx(g, mDK, .012f, .036f, .014f, 0, .048f, .5f);
        Pieza(g, mDK, Pv(0, .063f, .39f), Pv(0, .063f, .51f), .014f, .014f);
        Revol(g, mDK, 0, .015f, .78f, 0, 0, .02f, 0, .022f, .012f, .03f, .045f, .03f, .1f, .02f, .11f, 0, .11f);   // apagallamas
        Pieza(g, mDK, Pv(0, -.02f, 0f), Pv(0, -.13f, -.05f), .034f, .04f);            // empuñadura
        Guardamonte(g, -.0425f, .08f, .0f, .05f);
        Pieza(g, mWD, Pv(0, .0f, -.1f), Pv(0, -.02f, -.26f), .05f, .085f, .004f);     // cuello
        Culata(g, mWD, Pv(0, -.02f, -.24f), Pv(0, -.065f, -.42f), .05f, .11f);
        TuboZ(g, mDK, .019f, .56f, .6f, 0, -.02f);                     // collar del bipode
        for (int i = -1; i <= 1; i += 2)
        {
            Tubo(g, mDK, Pv(i * .012f, -.035f, .58f), Pv(i * .11f, -.17f, .64f), .007f);
            S(g, mDK, .02f, i * .11f, -.17f, .64f);
        }
        for (int i = 0; i < 3; i++) Pieza(g, mSTL, Pv(0, .065f + i * .035f, .1f + i * .012f), Pv(0, .072f + i * .035f, .145f + i * .012f), .033f, .008f); // nervaduras cargador Bren
        Bx(g, mWD, .012f, .095f, .02f, 0, -.065f, -.43f); // cantonera trasera
        Miras(g, ht, -.04f, .0425f, .74f, .034f, .012f);
    }

    // ---------- audio procedural ----------
    AudioSource Loop(bool war)
    {
        const int sr = 22050; var data = new float[sr * 8];
        float[] notes = { 73.42f, 58.27f, 49.00f, 55.00f }; // Re menor -> Sib -> Solm -> La
        float lp = 0f, snLp = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)sr, f = notes[(int)(t / 2)], local = t % 2;
            if (!war)
            {
                float vib = 1f + .003f * Mathf.Sin(2f * PI * 4.5f * t);
                float cello = Mathf.Sin(2f * PI * f * vib * t) + .45f * Mathf.Sin(2f * PI * f * 1.5f * t) + .25f * Mathf.Sin(2f * PI * f * 2.005f * t);
                float fifth = Mathf.Sin(2f * PI * f * 3f * t) * .12f;
                lp += .08f * (cello + fifth - lp);
                float swell = .55f + .45f * Mathf.Sin(PI * local / 2f);
                float timp = Mathf.Sin(2f * PI * 55f * (local % 2f)) * Mathf.Exp(-(local % 2f) * 6f) * .22f;
                data[i] = SoftClip((lp * swell * .28f) + timp);
            }
            else
            {
                float k = t % .5f, s = (t + .25f) % .5f, m16 = t % .125f;
                float kick = Mathf.Sin(2f * PI * (55f * k - 5f * Mathf.Exp(-k * 24f))) * Mathf.Exp(-k * 10f) * .55f;
                float nz = Random.value * 2f - 1f;
                snLp += .35f * (nz - snLp);
                float snare = snLp * (Mathf.Exp(-s * 24f) * .45f + Mathf.Exp(-m16 * 32f) * .12f);
                float brassRaw = ((t * f) % 1f) * 2f - 1f;
                float brass = (brassRaw + (((t * f * 1.5f) % 1f) * 2f - 1f) * .5f) * Mathf.Exp(-(t % .25f) * 8f) * .16f;
                lp += .15f * (brass - lp);
                data[i] = SoftClip(kick + snare + lp);
            }
        }
        var c = AudioClip.Create("musica_" + (war ? "war" : "calm"), data.Length, 1, sr, false); c.SetData(data, 0);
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
        if (Input.GetKeyDown(KeyCode.M) || touchMute) { calm.mute = combat.mute = !calm.mute; touchMute = false; }

        if (state != St.Play || paused) { lastX = Px; lastZ = Pz; lastHp = hp; lastKills = kills; return; }
        float dt = Time.deltaTime;

        // agacharse (C / Ctrl) y deslizarse (corriendo + agacharse); el salto 3D usa Espacio
        bool c = Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl) || touchCrouch;
        Vector2 fwd = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
        if (c && !slideHeld && Input.GetKey(KeyCode.LeftShift) && grounded) { slide = .55f; slideDir = fwd; Sfx(.5f, .35f, 700); }
        slideHeld = c;
        agach = Mathf.MoveTowards(agach, c && grounded ? 1 : 0, dt * 6);
        if (slide > 0) { slide -= dt; Mv3D(ref Px, ref Pz, Py, slideDir.x * 6 * dt, slideDir.y * 6 * dt, .28f); }
        else if (c && grounded && Vector2.Distance(new Vector2(Px, Pz), new Vector2(lastX, lastZ)) < 1)
        { Px = Mathf.Lerp(lastX, Px, .5f); Pz = Mathf.Lerp(lastZ, Pz, .5f); }
        if (c) foreach (var m in mem.Values) m.sus = Mathf.Max(0, m.sus - dt * .6f);
        lastX = Px; lastZ = Pz;

        // feedback
        int step = (int)(bob / PI);
        if (step != lastStep && grounded) { lastStep = step; PlayClip(BuildStepClip(!horizon), c ? .08f : .26f); }
        if (rel > 0 && lastRel <= 0) PlayClip(GetSfx("RELOAD", BuildReloadClip(true)), .55f);
        if (rel <= 0 && lastRel > 0) { if (GetSfx("RELOAD") == null) PlayClip(BuildReloadClip(false), .45f); }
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
        camT.position += Vector3.up * (-.6f * agach) + (shake > 0 ? Random.insideUnitSphere * shake * .12f : Vector3.zero);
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
        if (!EsMovil()) Txt(24, 142, 600, 22, "ESPACIO saltar · C agacharse · L linterna · F torreta · M música", 12, Hx(0xc9c3ad), TextAnchor.UpperLeft, true, false);
        TorretaGUI(w);
        ElevadorGUI(w);
        MovilGUI(w, 720f);
    }
}

// ===== OverlordGuerra.cs =====

public class OverlordGuerraGUI : MonoBehaviour { public OperacionOverlord g; void OnGUI() { g.GuerraGUI(); } }

// Cada arma con su propio manejo, nido de MG42, artillería y reloj del Día D.
public partial class OperacionOverlord
{
    // ---------- estado de las armas ----------
    bool culataAbierta, atascada, cerrojoPendiente, cargando, mantenido, ruido, recalentado, expulsar, sinAire;
    float ocupada, calor, dispersion, cargaT, aliento = 4;
    int armaAntes = -1;
    Transform culata;

    // ---------- guerra ----------
    class Nido { public Enemy tirador; public Vector2 p; public Transform raiz, arma; public float tiro, pausa; public int balas; }
    Nido nido;
    Transform guerraWorld; OverlordGuerraGUI guerraGui;
    float reloj, obusT, impactoT; bool obusEnVuelo, obusAvisado; Vector3 obus;

    // minutos desde las 00:00 del 5 de junio
    static readonly int[] HORA = { 1320, 1390, 1456, 1520, 1600, 1650, 1710, 1885 };
    static readonly string[] LUGAR = { "Costa de Calvados", "Búnker costero", "Galerías", "Trincheras", "Depósito", "Aldea junto al Orne", "Puesto de mando", "Playa Sword" };

    bool Ruidoso() { return wp == 0 || wp == 2 || wp == 4 || (wp == 3 && recalentado); }

    float DispersionArma()
    {
        if (wp == 0) return (culataAbierta ? .55f : 1f) * (1 + dispersion);
        if (wp == 3) return 1 + dispersion;
        return 1;
    }

    // Welrod: letal a quemarropa si no te esperan, floja de lejos
    float DanoWelrod(Enemy e, float dist, float dmg)
    {
        if (!e.st && dist < 2.5f) return 999;
        return dmg * Mathf.Clamp(1 - (dist - 7) / 10f, .25f, 1f);
    }

    // lo llama Shoot() después de cada disparo
    void AlDisparar()
    {
        cargando = false;
        if (wp == 0)        // MP40: ráfagas cortas
        {
            dispersion = Mathf.Min(1.5f, dispersion + (culataAbierta ? .12f : .28f));
            Casquillo();
        }
        else if (wp == 1) cerrojoPendiente = true;
        else if (wp == 2) { ocupada = .45f; expulsar = true; mantenido = true; }
        else if (wp == 3)   // Sten Mk IIS: se calienta y se atasca
        {
            Casquillo();
            dispersion = Mathf.Min(1.5f, dispersion + .3f);
            calor = Mathf.Min(1.2f, calor + .11f);
            if (!recalentado && calor >= 1) { recalentado = true; Say("¡Silenciador al rojo! Ahora se oye"); }
            if (mag > 0 && Random.value < (mag >= 28 ? .06f : .012f)) { atascada = true; Say("¡Atascado! Pulsa T"); }
        }
        else if (wp == 4) { ocupada = 1.1f; expulsar = true; }
        if (Ruidoso()) ruido = true;
    }

    // ---------- cada frame (lo llama LateUpdate) ----------
    void Guerra()
    {
        if (paused) return;
        if (guerraGui == null) { guerraGui = gameObject.AddComponent<OverlordGuerraGUI>(); guerraGui.g = this; }
        float dt = Time.deltaTime;
        int act = (lv - 1) % 8;
        if (guerraWorld != dynRoot) NuevoActo(act);
        reloj += dt;
        ArmasTick(dt);
        NidoTick(dt, act);
        if (act == 7) Artilleria(dt);
    }

    void NuevoActo(int act)
    {
        guerraWorld = dynRoot;
        reloj = 0; calor = 0; dispersion = 0; ocupada = 0; aliento = 4; armaAntes = -1;
        culataAbierta = atascada = cerrojoPendiente = cargando = mantenido = recalentado = expulsar = sinAire = ruido = false;
        obusT = 5; obusEnVuelo = obusAvisado = false;
        nido = null;
        if (act == 0 || act == 3 || act == 7 || lv > 8) CrearNido();
    }

    void ArmasTick(float dt)
    {
        if (wp != armaAntes) { armaAntes = wp; cargando = expulsar = mantenido = false; ocupada = 0; dispersion = 0; }
        bool gatillo = Input.GetMouseButton(0);
        if (!gatillo) mantenido = false;
        dispersion = Mathf.MoveTowards(dispersion, 0, dt * 2.5f);
        calor = Mathf.MoveTowards(calor, 0, dt * .22f);
        if (recalentado && calor < .4f) { recalentado = false; Say("Silenciador frío"); }

        // MP40: culata plegable (X). Al correr se pliega sola
        if (wp == 0 && (Input.GetKeyDown(KeyCode.X) || touchStock) && ocupada <= 0)
        {
            culataAbierta = !culataAbierta; ocupada = .5f; Tono(500, .06f, .4f);
            Say(culataAbierta ? "Culata desplegada: más control" : "Culata plegada");
        }
        if (run > .5f) culataAbierta = false;
        if (culata == null && plusInit)
        {
            culata = new GameObject("Culata").transform; culata.SetParent(GN[0], false);
            Limb(culata, mDK, new Vector3(0, -.01f, -.08f), new Vector3(0, -.02f, -.42f), .018f);
            Limb(culata, mDK, new Vector3(0, -.12f, -.43f), new Vector3(0, 0, -.42f), .022f);
            foreach (var t in culata.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = VML;
        }
        if (culata != null) culata.gameObject.SetActive(culataAbierta);

        // Welrod: el cerrojo se mueve a mano al soltar el gatillo
        if (wp == 1 && rel > 0) cerrojoPendiente = false;
        if (wp == 1 && cerrojoPendiente && !gatillo && ocupada <= 0)
        { cerrojoPendiente = false; ocupada = .8f; expulsar = true; Tono(320, .08f, .4f); }

        // Sten: desatascar (cambiar el cargador también sirve)
        if (wp == 3 && rel > 0) atascada = false;
        if (wp == 3 && atascada && (Input.GetKeyDown(KeyCode.T) || touchUnjam)) { touchUnjam = false; atascada = false; ocupada = .9f; Tono(450, .1f, .4f); }

        // corredera o cerrojo
        if (ocupada > 0)
        {
            ocupada -= dt;
            if (ocupada <= 0 && expulsar) { expulsar = false; Casquillo(); Tono(1100, .05f, .35f); }
        }

        // escopeta y Kar98k con mira: se cargan de uno en uno y se puede interrumpir disparando
        if ((wp == 2 || wp == 4) && rel > 0)
        {
            rel = 0;
            if (!cargando) { cargando = true; cargaT = .4f; }
        }
        if (cargando)
        {
            vmRoot.localPosition += new Vector3(0, -.05f, 0);
            cargaT -= dt;
            if (mag >= WP[wp].mx || res <= 0) cargando = false;
            else if (cargaT <= 0) { mag++; res--; cargaT = wp == 2 ? .45f : .65f; var rl = GetSfx("RELOAD"); if (rl != null) PlayClip(rl, .4f); else Tono(wp == 2 ? 700 : 950, .05f, .4f); }
        }

        // M1897: con el gatillo apretado, dispara al cerrar la corredera ("slam fire")
        if (wp == 2 && mantenido && ocupada <= 0 && mag > 0)
        {
            mag--; Shoot(); flT = .05f; PlayClip(GetSfx("FIRE2", GetSfx("FIRE1", BuildGunClip(2, false, !horizon))), .75f);
        }

        // Kar98k: mover el cerrojo te saca de la mira; Shift aguanta la respiración
        if (wp == 4 && ocupada > 0) ads = Mathf.Min(ads, .4f);
        if (wp == 4 && ads > .85f)
        {
            if (aliento <= 0) sinAire = true; else if (aliento > 2) sinAire = false;
            bool aguanta = Input.GetKey(KeyCode.LeftShift) && !sinAire;
            aliento = Mathf.Clamp(aliento + dt * (aguanta ? -1 : .6f), 0, 4);
            float amp = aguanta ? .002f : sinAire ? .045f : .02f;
            yaw += Mathf.Cos(Time.time * 1.7f) * amp * dt;
            pit += Mathf.Cos(Time.time * 2.9f) * amp * dt;
        }
        else aliento = Mathf.Min(4, aliento + dt);

        // mientras el arma no está lista, no dispara
        if (ocupada > 0 || (wp == 1 && cerrojoPendiente) || (wp == 3 && atascada)) fireT = Mathf.Max(fireT, .12f);
    }

    // ---------- nido de MG42 ----------
    void CrearNidoViejo()
    {
        Enemy tirador = en.Find(e => !e.dead && !e.o);
        if (tirador == null) return;
        for (int x = N * 2 / 3; x > N / 3; x--)
            for (int k = 0; k < 10; k++)
            {
                int z = N / 2 + (k % 2 == 0 ? k : -k);
                if (mp[z, x] != 0 || mp[z, x - 1] != 0) continue;
                var r = new GameObject("NidoMG42").transform; r.SetParent(dynRoot, false);
                float ny = SampleFloorY(x + .5f, z + .5f); r.position = new Vector3(x + .5f, ny, z + .5f); r.rotation = Quaternion.Euler(0, 270, 0);
                Bx(r, GetSandMat(), 1.1f, .55f, .3f, 0, .27f, .55f);
                Bx(r, GetSandMat(), .3f, .55f, .8f, -.55f, .27f, .15f);
                Bx(r, GetSandMat(), .3f, .55f, .8f, .55f, .27f, .15f);
                Cy(r, mDK, .035f, .75f, .1f, 1.1f, .6f);
                Limb(r, mDK, new Vector3(.1f, 1.08f, .75f), new Vector3(.25f, .55f, .65f), .02f);
                Limb(r, mDK, new Vector3(.1f, 1.08f, .75f), new Vector3(-.05f, .55f, .65f), .02f);
                nido = new Nido { tirador = tirador, p = new Vector2(x + .5f, z + .5f), raiz = r };
                return;
            }
    }

    // los muros siempre tapan; los sacos y cajas, solo si estás agachado
    bool Cubierto(Vector2 desde)
    {
        Vector2 v = new Vector2(Px, Pz) - desde; float largo = v.magnitude;
        if (largo < .01f) return false;
        v /= largo;
        for (float s = .8f; s < largo - .3f; s += .25f)
        {
            Vector2 q = desde + v * s; int tipo = mp[(int)q.y, (int)q.x];
            if (tipo == 1 || (tipo == 9 && agach > .5f)) return true;
        }
        return false;
    }

    void NidoTick(float dt, int act)
    {
        if (nido == null) return;
        var e = nido.tirador;
        if (!e.dead && boomT > .08f && new Vector2(boomPos.x - nido.p.x, boomPos.z - nido.p.y).magnitude < 4f) Kill(e, "¡Nido de MG42 destruido!");
        if (e.dead) { Say("Nido de MG42 silenciado"); nido = null; return; }

        float ang = 270 + Mathf.Sin(Time.time * .6f) * 50;
        e.x = nido.p.x; e.z = nido.p.y; e.yd = ang;
        e.y = SampleFloorY(nido.p.x, nido.p.y); e.g.position = new Vector3(e.x, e.y, e.z); e.g.rotation = Quaternion.Euler(0, ang, 0);
        (nido.arma != null ? nido.arma : nido.raiz).rotation = Quaternion.Euler(0, ang, 0);

        // en sigilo calla hasta que suene la alarma; en la playa dispara siempre
        bool activo = act == 7 || en.Exists(o => !o.dead && o.st);
        if (!activo) return;
        if (nido.pausa > 0) { nido.pausa -= dt; return; }

        float dx = Px - nido.p.x, dz = Pz - nido.p.y, dist = Mathf.Sqrt(dx * dx + dz * dz);
        float haciaTi = Mathf.Atan2(dx, dz) * RD;
        if (dist > 24 || Mathf.Abs(Mathf.DeltaAngle(270, haciaTi)) > 65) return;

        nido.tiro -= dt; if (nido.tiro > 0) return;
        nido.tiro = .07f; nido.balas++;
        Vector3 dir = Quaternion.Euler(0, ang + RF(-3, 3), 0) * Vector3.forward;
        Vector3 boca = new Vector3(nido.p.x, e.y + 1.1f, nido.p.y) + dir * .9f;
        float alcance = .5f;
        while (alcance < 24)
        {
            Vector3 q = boca + dir * alcance;
            if (q.x < 1 || q.z < 1 || q.x >= N - 1 || q.z >= N - 1 || mp[(int)q.z, (int)q.x] == 1) break;
            alcance += .5f;
        }
        ps.Emit(new ParticleSystem.EmitParams { position = boca, velocity = dir * 35, startColor = new Color(1f, .75f, .2f), startSize = .1f, startLifetime = alcance / 35 }, 1);
        PlayClip3D(GetSfx("FIRE2", GetSfx("FIRE1", BuildGunClip(8, false, !horizon))), boca, .65f);
        if (Mathf.Abs(Mathf.DeltaAngle(ang, haciaTi)) < 10 && nido.balas % 3 == 0 && !Cubierto(nido.p)) Damage(4);

        if (nido.balas >= 150) { nido.balas = 0; nido.pausa = 4; Say("La MG42 cambia el cañón: ¡muévete!"); }
        else if (nido.balas % 14 == 0) nido.pausa = .5f;
    }

    // ---------- artillería en la playa ----------
    void Artilleria(float dt)
    {
        if (!obusEnVuelo)
        {
            obusT -= dt; if (obusT > 0) return;
            float a = RF(0, 2 * PI), r = RF(1.5f, 10);
            float ox0 = Mathf.Clamp(Px + 3 + Mathf.Cos(a) * r, 1.5f, N - 2), oz0 = Mathf.Clamp(Pz + Mathf.Sin(a) * r, 1.5f, N - 2);
            obus = new Vector3(ox0, SampleFloorY(ox0, oz0) + .2f, oz0);
            obusEnVuelo = true; impactoT = 1.4f; Tono(1250, .5f, .25f); Tono(900, 1.2f, .2f);
            if (!obusAvisado) { obusAvisado = true; Say("¡Obuses! Agáchate cuando silben"); }
            return;
        }
        Burst(obus, new Color(.6f, .55f, .45f, .5f), 1, .4f, .12f, .3f);   // marca dónde va a caer
        impactoT -= dt; if (impactoT > 0) return;
        obusEnVuelo = false; obusT = RF(2, 5);
        Burst(obus, new Color(1f, .6f, .15f), 50, 6f, .45f, .4f); Burst(obus, new Color(.3f, .26f, .2f, .6f), 40, 2.5f, .7f, 1.4f);
        var bc = BuildExplosionClip(); PlayClip3D(bc, obus, 1f); PlayClip(bc, .4f); boomT = .15f; boomPos = obus + Vector3.up;
        foreach (var e in en)
            if (!e.dead && new Vector2(e.x - obus.x, e.z - obus.z).magnitude < 3) Kill(e, "Cayó por la artillería");
        float d = new Vector2(Px - obus.x, Pz - obus.z).magnitude;
        if (d < 4) Damage((int)(40 * (1 - d / 4) * (agach > .5f ? .35f : 1)));
    }

    // ---------- pantalla ----------
    public void GuerraGUI()
    {
        if (state != St.Play || paused || sTxt == null) return;
        float s = Screen.height / 720f, w = Screen.width / s; GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        int act = (lv - 1) % 8, m = HORA[act] + Mathf.Min(40, (int)(reloj / 4));
        string hora = (m >= 1440 ? "6" : "5") + " JUN 1944 · " + (m / 60 % 24).ToString("00") + ":" + (m % 60).ToString("00");
        Txt(24, 119, 600, 22, hora + " · " + LUGAR[act], 14, Hx(0xe8dcb4), TextAnchor.UpperLeft, true, false);

        string estado = "";
        if (wp == 0) estado = culataAbierta ? "Culata desplegada · X plegar" : "Culata plegada · X desplegar";
        if (wp == 1) estado = cerrojoPendiente ? "Suelta el gatillo para mover el cerrojo" : "";
        if (wp == 2) estado = cargando ? "Cargando cartuchos..." : "Mantén el gatillo para disparo rápido";
        if (wp == 3) estado = atascada ? "ATASCADO · T" : recalentado ? "SILENCIADOR RECALENTADO" : "Silenciador";
        if (wp == 4) estado = cargando ? "Cargando balas..." : ads > .85f ? "Shift: aguantar la respiración" : "";
        if (estado != "") Txt(0, 520, w, 24, estado, 15, atascada && wp == 3 ? Hx(0xff6a50) : Hx(0xc9c3ad), TextAnchor.UpperCenter, true, false);

        if (wp == 3) { Rc(w / 2 - 60, 546, 120, 6, new Color(0, 0, 0, .6f)); Rc(w / 2 - 60, 546, 120 * Mathf.Clamp01(calor), 6, Color.Lerp(Color.yellow, Color.red, calor)); }
        if (wp == 4 && ads > .85f) { Rc(w / 2 - 60, 546, 120, 6, new Color(0, 0, 0, .6f)); Rc(w / 2 - 60, 546, 30 * aliento, 6, Hx(0x9fd0ff)); }
    }
}

// ===== GRÁFICOS =====
public partial class OperacionOverlord
{
    Transform gfxWorld; Material gfxAO, gfxHalo, gfxShadow; Texture2D gfxVig; ParticleSystem gfxDust; float gfxDustT;
    Dictionary<Enemy, Transform> gfxSombras = new Dictionary<Enemy, Transform>();
    List<Transform> gfxHalos = new List<Transform>();

    static Texture2D GfxTex(int n, System.Func<float, float, Color> f)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f(x / (n - 1f), y / (n - 1f)));
        t.Apply(); return t;
    }
    static float GfxR(float u, float v) { return Mathf.Clamp01(new Vector2(u - .5f, v - .5f).magnitude * 2); }

    void GfxInit()
    {
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
        gfxAO = MatSprite(GfxTex(32, (u, v) => new Color(0, 0, 0, .65f * (1 - v) * (1 - v))), Color.white);
        var soft = GfxTex(64, (u, v) => new Color(1, 1, 1, Mathf.Pow(1 - GfxR(u, v), 2)));
        gfxHalo = MatSprite(soft, new Color(1f, .72f, .38f, .3f));
        gfxShadow = MatSprite(soft, new Color(0, 0, 0, .7f));
        gfxVig = GfxTex(128, (u, v) => new Color(0, 0, 0, Mathf.Clamp01((GfxR(u, v) - .55f) * 1.1f)));
        // fogonazo en forma de estrella
        mFlash.mainTexture = GfxTex(64, (u, v) =>
        {
            float d = GfxR(u, v), a = Mathf.Atan2(v - .5f, u - .5f);
            float rayo = .45f + .55f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3)), 6);
            return new Color(1, 1, 1, Mathf.Clamp01((rayo - d) * 2));
        });
        // suciedad y variación en paredes, suelo y techo
        foreach (var m in new[] { sCon.mt, sBrick.mt, sWood.mt, sPlas.mt, sTile.mt, mFloor, mCeil, mFw })
        {
            var t = (Texture2D)m.mainTexture; var p = t.GetPixels(); int w = t.width;
            for (int i = 0; i < p.Length; i++)
            {
                float x = i % w / (float)w, y = i / w / (float)t.height;
                float k = .78f + .3f * Mathf.PerlinNoise(x * 5, y * 5) + .12f * Mathf.PerlinNoise(x * 23, y * 23);
                p[i] = new Color(p[i].r * k, p[i].g * k, p[i].b * k, 1);
            }
            t.SetPixels(p); t.Apply(true);
        }
        mSTL.SetFloat("_Glossiness", .72f); mSTL.SetFloat("_Metallic", .55f); mWD.SetFloat("_Glossiness", .45f);
        // polvo en suspensión
        var go = new GameObject("Polvo"); gfxDust = go.AddComponent<ParticleSystem>();
        gfxDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = gfxDust.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 150;
        var em = gfxDust.emission; em.enabled = false; var sh = gfxDust.shape; sh.enabled = false;
        gfxDust.GetComponent<ParticleSystemRenderer>().sharedMaterial = MatSprite(soft, Color.white);
        gfxDust.Play();
    }

    // sombreado oscuro en las uniones de pared con suelo y techo
    void GfxMundo()
    {
        gfxWorld = worldRoot; gfxSombras.Clear(); gfxHalos.Clear(); gfxDust.Clear();
        var mb = new MB(); bool interior = !horizon;
        for (int z = 1; z < N - 1; z++) for (int x = 1; x < N - 1; x++)
        {
            if (mp[z, x] != 1) continue;
            for (int d = 0; d < 4; d++)
            {
                if (mp[z + DZ[d], x + DX[d]] == 1) continue;
                var dir = new Vector3(DX[d], 0, DZ[d]) * .45f;
                for (int c = 0; c < (interior ? 2 : 1); c++)
                {
                    if (c == 1 && openSky != null && openSky.GetLength(0) == N && openSky[z + DZ[d], x + DX[d]]) continue;   // [Claude :)] sin sombras de techo sobre los patios
                    float y = c == 0 ? .018f : CEIL_H - .015f;
                    Vector3 a = FP(x, z, d, 0, y, 0), b = FP(x, z, d, 1, y, 0);
                    mb.Quad(a, b, b + dir, a + dir, Vector3.up);
                }
            }
        }
        var ms = mb.Build(); var col = new Color[mb.v.Count];
        for (int i = 0; i < col.Length; i++) col[i] = Color.white;
        ms.colors = col; garbage.Add(ms);
        var go = new GameObject("AO"); go.transform.SetParent(worldRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = ms; go.AddComponent<MeshRenderer>().sharedMaterial = gfxAO;
        if (interior) foreach (var l in lampPos)
        {
            gfxHalos.Add(Prim(PrimitiveType.Quad, worldRoot, gfxHalo, new Vector3(l.x, l.y - .22f, l.z), Vector3.one * .9f));
            var cone = Prim(PrimitiveType.Quad, worldRoot, gfxHalo, new Vector3(l.x, l.y - 1.15f, l.z), new Vector3(1.9f, 2.2f, 1f));
            cone.name = "VolCone";
            gfxHalos.Add(cone);
        }
    }

    void Graficos()
    {
        if (gfxAO == null) GfxInit();
        if (worldRoot != gfxWorld) GfxMundo();
        foreach (var h in gfxHalos) if (h) { h.gameObject.SetActive(hq); if (h.name == "VolCone") { Vector3 toCam = camT.position - h.position; toCam.y = 0; if (toCam.sqrMagnitude > .001f) h.rotation = Quaternion.LookRotation(-toCam); } else h.rotation = camT.rotation; }
        foreach (var e in en)
        {
            Transform s;
            if (!gfxSombras.TryGetValue(e, out s))
            {
                s = Prim(PrimitiveType.Quad, dynRoot, gfxShadow, Vector3.zero, Vector3.one);
                s.name = "sombra"; s.rotation = Quaternion.Euler(90, 0, 0); gfxSombras[e] = s;
            }
            s.gameObject.SetActive(e.g.gameObject.activeSelf);
            s.position = new Vector3(e.x, e.y + .025f, e.z); s.localScale = Vector3.one * (e.dead ? 1.5f : .95f);
        }
        gfxDustT -= Time.deltaTime;
        if (hq && !horizon && gfxDustT <= 0)
        {
            gfxDustT = .08f;
            var p = new ParticleSystem.EmitParams
            {
                position = new Vector3(Px + RF(-4, 4), RF(.4f, 2.8f), Pz + RF(-4, 4)),
                velocity = Random.insideUnitSphere * .08f, startSize = RF(.012f, .03f), startLifetime = 6,
                startColor = new Color(1f, .9f, .7f, .35f)
            };
            gfxDust.Emit(p, 1);
        }
    }

    void Panel(float x, float y, float w, float h)
    {
        Rc(x, y, w, h, new Color(.03f, .035f, .02f, .55f));
        Rc(x, y, 3, h, Hx(0xd8c98a)); Rc(x, y, w, 1, new Color(.85f, .79f, .54f, .35f));
    }

    void HudGfx(float gw, float gh)
    {
        if (gfxVig) GUI.DrawTexture(new Rect(0, 0, gw, gh), gfxVig);
        Panel(12, 12, 460, 156); Panel(12, gh - 112, 290, 98); Panel(gw - 280, gh - 118, 266, 106);
        Txt(80, gh - 72, 80, 22, Mathf.Max(0, hp).ToString(), 14, Hx(0xe8e0c8), TextAnchor.UpperLeft, true, false);
        // brújula: la marca verde señala la salida
        float cx = gw / 2, rumbo = yaw * RD;
        Panel(cx - 180, 14, 360, 30);
        string[] pts = { "N", "NE", "E", "SE", "S", "SO", "O", "NO" };
        for (int i = 0; i < 8; i++)
        {
            float d = Mathf.DeltaAngle(rumbo, i * 45);
            if (Mathf.Abs(d) < 82) Txt(cx + d * 2 - 20, 18, 40, 22, pts[i], 15, Hx(0xe8dcb4), TextAnchor.UpperCenter, true, false);
        }
        float obj = Mathf.DeltaAngle(rumbo, Mathf.Atan2(EXT.x - Px, EXT.y - Pz) * RD);
        if (EXT.x >= 0) Rc(cx + Mathf.Clamp(obj, -85, 85) * 2 - 3, 38, 6, 9, Hx(0x3dff7a));
        // [Claude :)] marca AMARILLA = objetivo de la mision (antes no habia ninguna pista de donde estaba)
        { Transform gObj = GoalMasCercano(); if (gObj != null) { float oa = Mathf.DeltaAngle(rumbo, Mathf.Atan2(gObj.position.x - Px, gObj.position.z - Pz) * RD); Rc(cx + Mathf.Clamp(oa, -85, 85) * 2 - 3, 38, 6, 9, Hx(0xffd24a)); } }
        Rc(cx - 1, 10, 2, 8, Color.white);
    }
}

// ===== MODELOS PROCEDURALES =====
public partial class OperacionOverlord
{
    Dictionary<string, Mesh> formas = new Dictionary<string, Mesh>();

    // sustituye los cubos de un modelo por cajas con aristas biseladas
    void Biselar(Transform raiz)
    {
        foreach (var mf in raiz.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != pm[PrimitiveType.Cube]) continue;
            Vector3 t = mf.transform.localScale; mf.sharedMesh = Caja(t); mf.transform.localScale = Vector3.one;
        }
    }

    Mesh Caja(Vector3 t)
    {
        string key = "c" + t.ToString("F3"); Mesh m;
        if (formas.TryGetValue(key, out m)) return m;
        Vector3 h = t / 2; float b = Mathf.Min(.025f, Mathf.Min(t.x, Mathf.Min(t.y, t.z)) * .22f);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        System.Func<int, int, int, int, Vector3> P = (x, y, z, eje) => new Vector3(
            x * (h.x - (eje == 0 ? 0 : b)), y * (h.y - (eje == 1 ? 0 : b)), z * (h.z - (eje == 2 ? 0 : b)));
        System.Action<Vector3, Vector3, Vector3> Tri = (a, c, d) =>
        {
            Vector3 n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, a + c + d) < 0) { var q = c; c = d; d = q; n = -n; }
            foreach (var p in new[] { a, c, d })
            {
                tri.Add(v.Count); v.Add(p);
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                uv.Add(ax >= ay && ax >= az ? new Vector2(p.z / t.z, p.y / t.y) : ay >= az ? new Vector2(p.x / t.x, p.z / t.z) : new Vector2(p.x / t.x, p.y / t.y));
                uv[uv.Count - 1] += new Vector2(.5f, .5f);
            }
        };
        System.Action<Vector3, Vector3, Vector3, Vector3> Q = (a, c, d, e) => { Tri(a, c, d); Tri(a, d, e); };
        for (int s = -1; s <= 1; s += 2)
        {
            Q(P(s, -1, -1, 0), P(s, 1, -1, 0), P(s, 1, 1, 0), P(s, -1, 1, 0));
            Q(P(-1, s, -1, 1), P(1, s, -1, 1), P(1, s, 1, 1), P(-1, s, 1, 1));
            Q(P(-1, -1, s, 2), P(1, -1, s, 2), P(1, 1, s, 2), P(-1, 1, s, 2));
            for (int r = -1; r <= 1; r += 2)
            {
                Q(P(s, r, -1, 0), P(s, r, 1, 0), P(s, r, 1, 1), P(s, r, -1, 1));
                Q(P(s, -1, r, 0), P(s, 1, r, 0), P(s, 1, r, 2), P(s, -1, r, 2));
                Q(P(-1, s, r, 1), P(1, s, r, 1), P(1, s, r, 2), P(-1, s, r, 2));
                for (int q = -1; q <= 1; q += 2) Tri(P(s, r, q, 0), P(s, r, q, 1), P(s, r, q, 2));
            }
        }
        m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents();
        formas[key] = m; return m;
    }

    // sólido de revolución: pares (radio, altura) de abajo hacia arriba
    Mesh Torno(params float[] p)
    {
        const int L = 24; int n = p.Length / 2;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i < n; i++) for (int j = 0; j <= L; j++)
        {
            float a = j * 2 * PI / L;
            v.Add(new Vector3(Mathf.Cos(a) * p[i * 2], p[i * 2 + 1], Mathf.Sin(a) * p[i * 2])); uv.Add(new Vector2(j / (float)L, i / (n - 1f)));
        }
        for (int i = 0; i < n - 1; i++) for (int j = 0; j < L; j++)
        {
            int a = i * (L + 1) + j, b = a + L + 1;
            tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
        }
        var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents();
        return m;
    }

    Mesh Forma(string k)
    {
        Mesh m; if (formas.TryGetValue(k, out m)) return m;
        if (k == "esfera") m = pm[PrimitiveType.Sphere];
        else if (k == "torso") m = Torno(0, 0, .2f, 0, .21f, .1f, .2f, .18f, .25f, .45f, .26f, .54f, .2f, .6f, .07f, .64f, 0, .64f);
        else if (k == "miembro") m = Torno(0, -.52f, .36f, -.5f, .4f, -.3f, .5f, .2f, .48f, .45f, .3f, .53f, 0, .55f);
        else if (k == "casco") m = Torno(.185f, -.045f, .165f, -.01f, .152f, .03f, .145f, .08f, .115f, .125f, .065f, .15f, 0, .16f);
        else if (k == "gorra") m = Torno(.13f, 0, .135f, .05f, .175f, .1f, .165f, .125f, 0, .14f);
        else if (k == "barril") m = Torno(0, 0, .3f, 0, .32f, .1f, .335f, .5f, .32f, .9f, .3f, 1, .27f, 1, .265f, .97f, 0, .97f);
        else if (k == "aro") m = Torno(.3f, -.025f, .328f, -.015f, .328f, .015f, .3f, .025f);
        else m = Torno(0, -.5f, .36f, -.44f, .5f, -.15f, .5f, .15f, .36f, .44f, 0, .5f); // saco
        formas[k] = m; return m;
    }

    Transform T(Transform par, Material mt, string k, float x, float y, float z, float sx0, float sy0, float sz0)
    {
        var t = Prim(PrimitiveType.Sphere, par, mt, new Vector3(x, y, z), new Vector3(sx0, sy0, sz0));
        t.GetComponent<MeshFilter>().sharedMesh = Forma(k); return t;
    }
}

// ===== GUARDADO (carpeta "Saves" junto a este script) =====
public partial class OperacionOverlord
{
    // Cada ranura es Saves/Slot1.txt ... Slot4.txt (texto plano legible y editable):
    //   LVL=3          nivel (1-99)
    //   ARMAS=111010000   una cifra 0/1 por arma (1-9)
    //   ARMA=0         arma equipada actualmente (0-8)
    //   MUNICION=32/64,6/30,...   cargador/reserva de las 9 armas
    //   HP=85          vida (1-100)
    //   G=2            granadas (0-6)
    //   X=12.50        posición X
    //   Y=1.60         altura vertical Y (ahora 100% 3D)
    //   Z=8.25         posición Z
    //   YAW=90         ángulo horizontal (-360..360)
    //   PIT=0          ángulo vertical (-75..75)
    //   BAJAS=14       bajas totales
    //   CABEZAS=5      tiros a la cabeza
    //   ALARMAS=1      alarmas activadas
    //   TIEMPO=245.5   tiempo de campaña en segundos
    //   OBJETIVOS=1    objetivos restantes en el sector
    //   FECHA=2026-12-08 04:45   fecha y hora del guardado
    // Lo que se escribe pegado al final de un valor (ej. ARMAS=111010000IDKFA) activa claves secretas.
    const int RANURAS = 4;
    class Partida
    {
        public int lvl, hp, gren, yaw, pit, arma = -1, bajas, cabezas, alarmas, objetivos = -1;
        public float x, y, z, tiempo;
        public bool hasY, hasAmmo;
        public bool[] armas = new bool[NW];
        public int[,] municion = new int[NW, 2];
        public string fecha = "";
        public bool god, ammo, fa, clip, pos, sinPos;
    }
    string rutaSaves; bool cargaPend; Partida cargaDat;
    bool[] hayGuardado = new bool[RANURAS]; string[] infoGuardado = new string[RANURAS];
    float[] azulT = new float[RANURAS]; float panelT; int panelModo = 3;
    // claves secretas activas
    bool cheatGod, cheatAmmo, cheatClip, cheatPos; float clipDentro, clipX, clipZ;
    // falso error
    bool errOn; float errEdad; string errTipo = "", errDet = "", errFichero = "", errTraza = "";

    static string AquiScript([System.Runtime.CompilerServices.CallerFilePath] string p = "") { return p; }

    string CarpetaSaves()
    {
        if (rutaSaves == null)
        {
            string d = "";
            if (Application.isEditor)
            {
                try { d = System.IO.Path.GetDirectoryName(AquiScript()); } catch { }
                if (string.IsNullOrEmpty(d) || !System.IO.Directory.Exists(d)) d = Application.dataPath;
            }
            else
            {
                d = Application.persistentDataPath;
            }
            rutaSaves = System.IO.Path.Combine(d, "Saves");
        }
        return rutaSaves;
    }
    string RutaRanura(int s) { return System.IO.Path.Combine(CarpetaSaves(), "Slot" + (s + 1) + ".txt"); }

    // ---------- lectura y validación ----------
    static readonly string[] TRUCOS = { "IDSPISPOPD", "IDCLIP", "IDMYPOS", "IDDQD", "IDKFA", "IDFA" };
    static readonly string[] CLAVES_REQ = { "LVL", "ARMAS", "HP", "G", "X", "Z", "YAW", "PIT" };
    static readonly string[] CLAVES_EXT = { "ARMA", "MUNICION", "Y", "BAJAS", "CABEZAS", "ALARMAS", "TIEMPO", "OBJETIVOS", "FECHA" };

    // consume claves secretas pegadas; devuelve lo que no reconoce ("" si todo era válido)
    string Trucos(string s, Partida d)
    {
        s = s.Trim().ToUpper();
        while (s.Length > 0)
        {
            string hallado = null;
            foreach (var t in TRUCOS) if (s.StartsWith(t, System.StringComparison.Ordinal)) { hallado = t; break; }
            if (hallado == null) return s;
            if (hallado == "IDKFA") d.ammo = true;
            else if (hallado == "IDFA") d.fa = true;
            else if (hallado == "IDDQD") d.god = true;
            else if (hallado == "IDMYPOS") d.pos = true;
            else d.clip = true;   // IDCLIP / IDSPISPOPD
            s = s.Substring(hallado.Length).TrimStart();
        }
        return "";
    }

    // true si el archivo es válido; si no, devuelve el tipo y detalle del "error"
    bool Analizar(string[] lineas, out Partida d, out string tipo, out string det)
    {
        d = new Partida(); tipo = det = "";
        var vistos = new HashSet<string>();
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var raw in lineas)
        {
            string ln = raw.Trim(); if (ln.Length == 0 || ln.StartsWith("#") || ln.StartsWith("//")) continue;
            int eq = ln.IndexOf('=');
            if (eq < 0)
            {
                string resto = Trucos(ln, d);
                if (resto != "") { tipo = "NullReferenceException"; det = "Object reference not set to an instance of an object\n(token '" + resto + "')"; return false; }
                continue;
            }
            string k = ln.Substring(0, eq).Trim().ToUpper(), v = ln.Substring(eq + 1).Trim();
            if (System.Array.IndexOf(CLAVES_REQ, k) < 0 && System.Array.IndexOf(CLAVES_EXT, k) < 0)
            { tipo = "MissingFieldException"; det = "Field 'OperacionOverlord.Partida." + k + "' not found."; return false; }
            if (!vistos.Add(k)) { tipo = "ArgumentException"; det = "An item with the same key has already been added. Key: '" + k + "'"; return false; }

            if (k == "FECHA") { d.fecha = v; continue; }
            if (k == "MUNICION")
            {
                string[] parts = v.Split(',');
                if (parts.Length != NW && parts.Length != 9) { tipo = "IndexOutOfRangeException"; det = "MUNICION expected " + NW + " entries, got " + parts.Length; return false; }
                for (int i = 0; i < parts.Length; i++)
                {
                    string[] ab = parts[i].Trim().Split('/');
                    int m0, r0;
                    if (ab.Length != 2 || !int.TryParse(ab[0], out m0) || !int.TryParse(ab[1], out r0) || m0 < 0 || r0 < 0 || m0 > 999 || r0 > 9999)
                    { tipo = "FormatException"; det = "Input string was not in a correct format. [MUNICION[" + i + "]]"; return false; }
                    d.municion[i, 0] = m0; d.municion[i, 1] = r0;
                }
                d.hasAmmo = true;
                continue;
            }

            // cuerpo = parte numérica inicial; el resto, si lo hay, solo puede ser claves secretas
            int n = 0;
            if (k == "ARMAS") while (n < v.Length && char.IsDigit(v[n])) n++;
            else while (n < v.Length && (char.IsDigit(v[n]) || v[n] == '.' || v[n] == ',' || v[n] == '-' || v[n] == '+')) n++;
            string cuerpo = v.Substring(0, n), cola = v.Substring(n);
            if (Trucos(cola, d) != "") { tipo = "FormatException"; det = "Input string was not in a correct format. [" + k + "]"; return false; }

            if (k == "ARMAS")
            {
                if (cuerpo.Length != NW && cuerpo.Length != 9) { tipo = "IndexOutOfRangeException"; det = "Index was outside the bounds of the array. (ARMAS length " + cuerpo.Length + ", expected " + NW + ")"; return false; }
                bool alguna = false;
                for (int i = 0; i < cuerpo.Length; i++)
                {
                    if (cuerpo[i] != '0' && cuerpo[i] != '1') { tipo = "InvalidCastException"; det = "Specified cast is not valid. (ARMAS[" + i + "] = '" + cuerpo[i] + "' is not Boolean)"; return false; }
                    d.armas[i] = cuerpo[i] == '1'; alguna |= d.armas[i];
                }
                if (!alguna) { tipo = "InvalidOperationException"; det = "Sequence contains no elements (player.weapons)"; return false; }
                continue;
            }
            if (k == "X" || k == "Y" || k == "Z" || k == "TIEMPO")
            {
                float f;
                if (!float.TryParse(cuerpo.Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out f) || float.IsNaN(f) || float.IsInfinity(f))
                { tipo = "FormatException"; det = "Input string was not in a correct format. [" + k + "]"; return false; }
                float loF = k == "Y" ? -10f : 0f, hiF = k == "TIEMPO" ? 999999f : 200f;
                if (f < loF || f > hiF) { tipo = "ArgumentOutOfRangeException"; det = "Value was outside the valid bounds.\nParameter name: " + k.ToLower(); return false; }
                if (k == "X") d.x = f; else if (k == "Y") { d.y = f; d.hasY = true; } else if (k == "Z") d.z = f; else d.tiempo = f;
                continue;
            }
            int e;
            if (!int.TryParse(cuerpo, System.Globalization.NumberStyles.AllowLeadingSign, ci, out e))
            { tipo = "FormatException"; det = "Input string was not in a correct format. [" + k + "]"; return false; }
            int lo = 0, hi = 0;
            if (k == "LVL") { lo = 1; hi = 99; }
            else if (k == "HP") { lo = 1; hi = 100; }
            else if (k == "G") { lo = 0; hi = 6; }
            else if (k == "YAW") { lo = -360; hi = 360; }
            else if (k == "PIT") { lo = -75; hi = 75; }
            else if (k == "ARMA") { lo = 0; hi = NW - 1; }
            else if (k == "OBJETIVOS") { lo = 0; hi = 10; }
            else { lo = 0; hi = 99999; }
            if (e < lo || e > hi) { tipo = "ArgumentOutOfRangeException"; det = "Index was out of range.\nParameter name: " + k.ToLower(); return false; }
            if (k == "LVL") d.lvl = e; else if (k == "HP") d.hp = e; else if (k == "G") d.gren = e;
            else if (k == "YAW") d.yaw = e; else if (k == "PIT") d.pit = e;
            else if (k == "ARMA") d.arma = e; else if (k == "BAJAS") d.bajas = e;
            else if (k == "CABEZAS") d.cabezas = e; else if (k == "ALARMAS") d.alarmas = e;
            else if (k == "OBJETIVOS") d.objetivos = e;
        }
        foreach (var k in CLAVES_REQ)
            if (!vistos.Contains(k)) { tipo = "KeyNotFoundException"; det = "The given key '" + k + "' was not present in the dictionary."; return false; }
        return true;
    }

    // 0 = vacía, 1 = válida, 2 = corrupta
    int LeerRanura(int s, out Partida d, out string tipo, out string det)
    {
        d = null; tipo = det = "";
        try
        {
            string f = RutaRanura(s);
            if (!System.IO.File.Exists(f)) return 0;
            return Analizar(System.IO.File.ReadAllLines(f), out d, out tipo, out det) ? 1 : 2;
        }
        catch (System.Exception ex) { tipo = ex.GetType().Name; det = ex.Message; return 2; }
    }

    void RefrescarSaves()
    {
        for (int i = 0; i < RANURAS; i++)
        {
            Partida d; string t, m; int r = LeerRanura(i, out d, out t, out m);
            hayGuardado[i] = r != 0;
            if (r == 0) infoGuardado[i] = "";
            else if (r == 2) infoGuardado[i] = "??? ARCHIVO ???\nERROR";
            else
            {
                string armaNombre = d.arma >= 0 && d.arma < NW ? WP[d.arma].n.Split(' ')[0] : "SOE";
                int mins = (int)(d.tiempo / 60f), secs = (int)(d.tiempo % 60f);
                infoGuardado[i] = "SECTOR " + d.lvl + " · HP " + d.hp + " · G " + d.gren + "\n"
                    + armaNombre + " · Bajas " + d.bajas + " · Al " + d.alarmas + "\n"
                    + mins.ToString("00") + ":" + secs.ToString("00") + (d.fecha != "" ? " · " + d.fecha : "");
            }
        }
    }

    // ---------- guardar / cargar ----------
    void Guardar(int s)
    {
        if (state != St.Play) { Say("Solo se puede guardar durante la partida"); return; }
        var sb = new System.Text.StringBuilder(); for (int i = 0; i < NW; i++) sb.Append(owned[i] ? '1' : '0');
        AMM[wp, 0] = mag; AMM[wp, 1] = res;
        var mun = new System.Text.StringBuilder();
        for (int i = 0; i < NW; i++) { if (i > 0) mun.Append(','); mun.Append(AMM[i, 0]).Append('/').Append(AMM[i, 1]); }
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        int yawG = ((Mathf.RoundToInt(yaw * RD) % 360) + 360) % 360, pitG = Mathf.Clamp(Mathf.RoundToInt(pit * RD), -75, 75);
        string fecha = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", ci);
        try
        {
            System.IO.Directory.CreateDirectory(CarpetaSaves());
            System.IO.File.WriteAllText(RutaRanura(s),
                "LVL=" + Mathf.Clamp(lv, 1, 99) + "\r\n"
                + "ARMAS=" + sb + "\r\n"
                + "ARMA=" + wp + "\r\n"
                + "MUNICION=" + mun + "\r\n"
                + "HP=" + Mathf.Clamp(hp, 1, 100) + "\r\n"
                + "G=" + Mathf.Clamp(gren, 0, 6) + "\r\n"
                + "X=" + Px.ToString("0.00", ci) + "\r\n"
                + "Y=" + Py.ToString("0.00", ci) + "\r\n"
                + "Z=" + Pz.ToString("0.00", ci) + "\r\n"
                + "YAW=" + yawG + "\r\n"
                + "PIT=" + pitG + "\r\n"
                + "BAJAS=" + kills + "\r\n"
                + "CABEZAS=" + headshots + "\r\n"
                + "ALARMAS=" + alarms + "\r\n"
                + "TIEMPO=" + campaignT.ToString("0.0", ci) + "\r\n"
                + "OBJETIVOS=" + goals.Count + "\r\n"
                + "FECHA=" + fecha + "\r\n");
        }
        catch { Say("No se pudo guardar"); return; }
        if (hayGuardado[s]) azulT[s] = .7f;   // sobreescribe: azul un momento y vuelve a verde
        RefrescarSaves(); panelT = 1.6f; Say("Partida guardada en la ranura " + (s + 1));
    }

    void Cargar(int s)
    {
        if (state == St.Load) return;
        Partida d; string tipo, det; int r = LeerRanura(s, out d, out tipo, out det);
        if (r == 0) { Say("La ranura " + (s + 1) + " está vacía"); return; }
        if (r == 2) { FalsoError(s, tipo, det); return; }
        azulT[s] = .7f; panelT = 1.6f;
        cargaDat = d; cargaPend = true;
        lv = d.lvl; NewGame();
        cheatGod = d.god; cheatAmmo = d.ammo; cheatClip = d.clip; cheatPos = d.pos; clipDentro = 0;
    }

    // al terminar de generar el nivel se aplican los datos guardados
    void AplicarCarga()
    {
        cargaPend = false; var d = cargaDat;
        for (int i = 0; i < NW; i++) owned[i] = d.armas[i];
        if (d.hasAmmo) for (int i = 0; i < NW; i++) { AMM[i, 0] = d.municion[i, 0]; AMM[i, 1] = d.municion[i, 1]; }
        int f = (d.arma >= 0 && d.arma < NW && owned[d.arma]) ? d.arma : -1;
        if (f < 0) { if (owned[1]) f = 1; else for (int i = 0; i < NW; i++) if (owned[i]) { f = i; break; } }
        wp = lastWp = f; mag = AMM[f, 0]; res = AMM[f, 1];
        hp = d.hp; gren = d.gren;
        kills = d.bajas; headshots = d.cabezas; alarms = d.alarmas; campaignT = d.tiempo;
        if (!d.sinPos)
        {
            yaw = d.yaw * Mathf.Deg2Rad; pit = d.pit * Mathf.Deg2Rad;
            ColocarJugador(d.x, d.z);
            Py = d.hasY ? Mathf.Max(SampleFloorY(Px, Pz), d.y) : SampleFloorY(Px, Pz);
        }
        vy = 0; grounded = true; clipX = Px; clipZ = Pz;
        if (d.objetivos >= 0)
        {
            while (goals.Count > d.objetivos) { int last = goals.Count - 1; if (goals[last]) Destroy(goals[last].gameObject); goals.RemoveAt(last); }
            if (goals.Count == 0) EXT = realExit;
        }
        if (d.fa) { for (int i = 0; i < NW; i++) AMM[i, 1] = 500; res = 500; }
        string t = ""; if (d.god) t += " IDDQD"; if (d.ammo) t += " IDKFA"; if (d.fa) t += " IDFA"; if (d.clip) t += " IDCLIP"; if (d.pos) t += " IDMYPOS";
        if (t != "") Say("Trucos:" + t);
    }

    void ColocarJugador(float x, float z)
    {
        x = Mathf.Clamp(x, 1, N - 2); z = Mathf.Clamp(z, 1, N - 2);
        if (!Solid(x, z)) { Px = x; Pz = z; return; }
        for (int r = 1; r <= 6; r++)
            for (int dx = -r; dx <= r; dx++) for (int dz = -r; dz <= r; dz++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                float cx = (int)x + dx + .5f, cz = (int)z + dz + .5f;
                if (!Solid(cx, cz)) { Px = cx; Pz = cz; return; }
            }
    }

    // ---------- el falso error ----------
    void FalsoError(int s, string tipo, string det)
    {
        errOn = true; errEdad = 0; errTipo = tipo; errDet = det; errFichero = "Saves/Slot" + (s + 1) + ".txt";
        int l = 300 + s * 17;
        errTraza = "  at OperacionOverlord.Analizar (System.String[] lineas) [0x0" + (0x1a3 + s * 7).ToString("x") + "] in OperacionOverlord.cs:" + (l + 214) + "\n"
                 + "  at OperacionOverlord.Cargar (System.Int32 s) [0x00" + (0x4f + s).ToString("x") + "] in OperacionOverlord.cs:" + (l + 261) + "\n"
                 + "  at OperacionOverlord.GuardadoTick () [0x000a1] in OperacionOverlord.cs:" + (l + 300) + "\n"
                 + "  at OperacionOverlord.Guion () [0x0001c] in OperacionOverlord.cs:" + (l + 120) + "\n"
                 + "  at OperacionOverlord.LateUpdate () [0x0003d] in OperacionOverlord.cs:" + (l + 80) + "\n\n"
                 + "Memory dump: 0x7FF6A2C4 0xDEADBEEF 0x00000000 0xBAADF00D\nGame state corrupted. Load aborted.";
        Debug.LogError(tipo + ": " + det + "\n" + errTraza);
        Free();   // al soltar el cursor el juego se pausa solo
    }

    // ---------- cada frame ----------
    void GuardadoTick()
    {
        float udt = Time.unscaledDeltaTime;
        if (errOn)
        {
            errEdad += udt;
            if ((errEdad > 2 && Input.anyKeyDown) || errEdad > 12) { errOn = false; if (state == St.Play) { Lock(); fireT = .25f; } }
            return;
        }
        if (state == St.Play && !paused) TrucosTick(Time.deltaTime);
        for (int i = 0; i < RANURAS; i++) if (azulT[i] > 0) azulT[i] -= udt;
        if (panelT > 0) panelT -= udt;
        bool f3 = Input.GetKey(KeyCode.F3), f4 = Input.GetKey(KeyCode.F4);
        if (Input.GetKeyDown(KeyCode.F3) || Input.GetKeyDown(KeyCode.F4)) RefrescarSaves();
        if (f3 || f4) panelModo = f3 ? 3 : 4;
        else return;
        for (int i = 0; i < RANURAS; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            { if (panelModo == 3) Guardar(i); else Cargar(i); }
    }

    void TrucosTick(float dt)
    {
        if (cheatAmmo)   // IDKFA: munición infinita
        {
            mag = WP[wp].mx; res = Mathf.Max(res, 99);
            for (int i = 0; i < NW; i++) if (i != wp) { AMM[i, 0] = WP[i].mx; AMM[i, 1] = Mathf.Max(AMM[i, 1], 99); }
        }
        if (cheatClip)   // IDCLIP: puedes atravesar muros, pero como mucho 1,2 s seguidos dentro de ellos
        {
            if (Solid(Px, Pz))
            {
                clipDentro += dt;
                if (clipDentro > 1.2f) { Px = clipX; Pz = clipZ; clipDentro = 0; Say("IDCLIP: la pared te expulsa"); }
            }
            else { clipDentro = 0; clipX = Px; clipZ = Pz; }
        }
    }

    // IDCLIP: movimiento sin colisiones (más lento y sin salir del mapa)
    void MoverClip(float dx, float dz)
    {
        Px = Mathf.Clamp(Px + dx * .6f, 1.2f, N - 1.2f); Pz = Mathf.Clamp(Pz + dz * .6f, 1.2f, N - 1.2f);
        if (Input.GetKey(KeyCode.Space)) Py += 4f * Time.deltaTime;
        if (Input.GetKey(KeyCode.C)) Py = Mathf.Max(0, Py - 4f * Time.deltaTime);
    }

    void GuardadoGUI(float gw, float gh)
    {
        if (sTxt == null) return;
        if (errOn)
        {
            Rc(0, 0, gw, gh, new Color(0, 0, 0, .95f));
            float fl = Mathf.Sin(Time.unscaledTime * 37f) > .88f ? .45f : 1f;
            Rc(0, 0, gw, 6, new Color(1, .1f, .05f, fl));
            Txt(50, 40, gw - 100, 36, "UNHANDLED EXCEPTION", 28, new Color(1, .15f, .1f, fl), TextAnchor.UpperLeft, true, false);
            Txt(50, 90, gw - 100, 120, errTipo + ": " + errDet, 17, new Color(1, .85f, .8f), TextAnchor.UpperLeft, true, true);
            Txt(50, 220, gw - 100, 260, errTraza, 14, new Color(.75f, .75f, .75f), TextAnchor.UpperLeft, true, true);
            Txt(50, gh - 110, gw - 100, 24, "Fichero: " + errFichero, 14, new Color(1, .4f, .3f), TextAnchor.UpperLeft, true, false);
            if (errEdad > 2) Txt(50, gh - 70, gw - 100, 24, "[ pulsa una tecla ]", 15, new Color(1, 1, 1, .5f + .5f * Mathf.Sin(Time.unscaledTime * 4)), TextAnchor.UpperLeft, true, false);
            return;
        }
        if (cheatPos && state == St.Play)
            Txt(24, 176, 480, 22, "X " + Px.ToString("0.00") + "  Y " + Py.ToString("0.00") + "  Z " + Pz.ToString("0.00") + "  YAW " + Mathf.RoundToInt(yaw * RD) + "  PIT " + Mathf.RoundToInt(pit * RD), 13, Hx(0xe8dcb4), TextAnchor.UpperLeft, true, false);
        if (!(Input.GetKey(KeyCode.F3) || Input.GetKey(KeyCode.F4) || panelT > 0)) return;
        float w = 220, h = 98, sep = 12, x0 = (gw - (w * RANURAS + sep * (RANURAS - 1))) / 2, y = gh - 204;
        Txt(0, y - 30, gw, 24, panelModo == 3 ? "GUARDAR  ·  F3 + 1-4" : "CARGAR  ·  F4 + 1-4", 16, Hx(0xe8dcb4), TextAnchor.UpperCenter, true, false);
        for (int i = 0; i < RANURAS; i++)
        {
            float x = x0 + i * (w + sep);
            Color c = azulT[i] > 0 ? new Color(.15f, .4f, 1f, .75f) : hayGuardado[i] ? new Color(.1f, .65f, .25f, .65f) : new Color(0, 0, 0, .6f);
            Rc(x, y, w, h, c);
            Txt(x + 8, y + 4, w - 16, 22, "RANURA " + (i + 1), 15, Color.white, TextAnchor.UpperLeft, true, false);
            Txt(x + 8, y + 28, w - 16, 66, hayGuardado[i] ? infoGuardado[i] : "vacía", 12, new Color(1, 1, 1, hayGuardado[i] ? 1 : .5f), TextAnchor.UpperLeft, true, false);
        }
    }
}


// ===== QA + MEJORAS WWII (parche de Claude :) ) =====
public partial class OperacionOverlord
{
    int dif = 1;   // 0 recluta, 1 soldado, 2 veterano (F6)
    static readonly float[] DIF_DMG = { .6f, 1f, 1.5f };
    static readonly string[] DIF_NAME = { "RECLUTA", "SOLDADO", "VETERANO" };
    bool[,] noProp;
    Partida ckDat; bool ckOk;

    // los enemigos no bajan escalones de mas de .55 m (antes caian a fosos y trincheras y se quedaban atrapados)
    bool Cae(float x, float z, float py) { return SampleFloorY(x, z) < py - .55f; }

    // lamparas de techo solo donde hay techo
    void AddLamps(Room r)
    {
        var cand = new List<Vector2>();
        cand.Add(new Vector2(r.cx + .5f, r.cy + .5f));
        if (r.w >= 9) { cand.Add(new Vector2(r.cx - 2.5f, r.cy + .5f)); cand.Add(new Vector2(r.cx + 3.5f, r.cy + .5f)); }
        if (openSky[r.cy, r.cx])   // patio central: se alumbra el anillo cubierto de alrededor
        {
            cand.Add(new Vector2(r.cx + .5f, r.y0 + 1.5f)); cand.Add(new Vector2(r.cx + .5f, r.y1 - .5f));
            cand.Add(new Vector2(r.x0 + 1.5f, r.cy + .5f)); cand.Add(new Vector2(r.x1 - .5f, r.cy + .5f));
        }
        foreach (var c in cand)
        {
            int ix = Mathf.Clamp((int)c.x, 0, N - 1), iz = Mathf.Clamp((int)c.y, 0, N - 1);
            if (!openSky[iz, ix]) lampPos.Add(new Vector3(c.x, CEIL_H - .2f, c.y));
        }
    }

    Transform GoalMasCercano()
    {
        Transform best = null; float bd = 1e9f;
        foreach (var g in goals)
        {
            if (g == null) continue;
            float d = new Vector2(g.position.x - Px, g.position.z - Pz).magnitude;
            if (d < bd) { bd = d; best = g; }
        }
        return best;
    }

    string DistObjetivo()
    {
        var g = GoalMasCercano(); if (g == null) return "";
        return "  (" + Mathf.RoundToInt(new Vector2(g.position.x - Px, g.position.z - Pz).magnitude) + " m)";
    }

    string TiempoTxt() { int m = (int)(campaignT / 60f), s = (int)(campaignT % 60f); return m.ToString("00") + ":" + s.ToString("00"); }

    // ---------- punto de control: al morir vuelves al inicio del SECTOR con tu equipo (no al sector 1)
    void TomarCheckpoint()
    {
        var d = new Partida();
        d.lvl = lv; d.hp = Mathf.Clamp(hp, 70, 100); d.gren = Mathf.Clamp(gren, 2, 6); d.arma = wp;
        d.bajas = kills; d.cabezas = headshots; d.alarmas = alarms; d.tiempo = campaignT;
        d.hasAmmo = true; d.sinPos = true;
        AMM[wp, 0] = mag; AMM[wp, 1] = res;
        for (int i = 0; i < NW; i++)
        {
            d.armas[i] = owned[i];
            d.municion[i, 0] = AMM[i, 0];
            d.municion[i, 1] = owned[i] ? Mathf.Max(AMM[i, 1], WP[i].mx * 2) : AMM[i, 1];
        }
        d.god = cheatGod; d.ammo = cheatAmmo; d.clip = cheatClip; d.pos = cheatPos;
        ckDat = d; ckOk = true;
    }

    void Reintentar()
    {
        if (!ckOk) { lv = 1; NewGame(); return; }
        var d = ckDat;
        cargaDat = d; cargaPend = true;
        lv = d.lvl; NewGame();
        cheatGod = d.god; cheatAmmo = d.ammo; cheatClip = d.clip; cheatPos = d.pos; clipDentro = 0;
    }

    // ---------- granadas de mano enemigas (tiro parabolico hacia ti) + aviso en pantalla
    void LanzarGranadaEnemiga(Enemy e)
    {
        float ang = e.yd / RD;
        Vector3 s = new Vector3(e.x + Mathf.Sin(ang) * .5f, e.y + 1.5f, e.z + Mathf.Cos(ang) * .5f);
        Vector3 tgt = new Vector3(Px, Py + .3f, Pz) + Random.insideUnitSphere * .9f;
        float dist = new Vector2(tgt.x - s.x, tgt.z - s.z).magnitude;
        float tf = Mathf.Clamp(dist / 9f, .7f, 1.6f);
        Vector3 vel = (tgt - s) / tf; vel.y -= .5f * Physics.gravity.y * tf;
        var t = Prim(PrimitiveType.Sphere, dynRoot, mOlive, s, Vector3.one * .12f);
        t.gameObject.layer = 2; t.gameObject.AddComponent<SphereCollider>();
        var rb = t.gameObject.AddComponent<Rigidbody>(); rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.velocity = vel; rb.angularDrag = 3;
        nades.Add(new Nade { t = t, fuse = 2.4f, hostil = true });
        Say("¡GRANADA!"); Tono(900, .12f, .5f);
    }

    void GranadasEnemigasGUI(float gw, float gh)
    {
        foreach (var n in nades)
        {
            if (!n.hostil || n.t == null) continue;
            Vector3 dv = n.t.position - camT.position;
            if (new Vector2(dv.x, dv.z).magnitude > 16f) continue;
            float a = Mathf.DeltaAngle(yaw * RD, Mathf.Atan2(dv.x, dv.z) * RD);
            float blink = .55f + .45f * Mathf.Sin(Time.unscaledTime * 16f);
            Matrix4x4 old = GUI.matrix; GUIUtility.RotateAroundPivot(a, new Vector2(gw / 2, gh / 2));
            Rc(gw / 2 - 16, gh / 2 - 175, 32, 32, new Color(.9f, .1f, .05f, blink));
            Rc(gw / 2 - 3, gh / 2 - 171, 6, 15, Color.white); Rc(gw / 2 - 3, gh / 2 - 151, 6, 6, Color.white);
            GUI.matrix = old;
            Txt(0, gh / 2 + 130, gw, 30, "GRANADA!", 22, new Color(1f, .35f, .2f, blink), TextAnchor.UpperCenter, true, false);
        }
    }
}

// ===== OPERACIONES ESPECIALES: mapas gigantes con alturas (Claude) =====
public partial class OperacionOverlord
{
    static readonly string[] OPS = { "MURO ATLÁNTICO", "FORTALEZA DE LA MONTAÑA", "FÁBRICA DE COHETES V2", "PUEBLO OCUPADO" };
    class Elev { public int x, z, pisoDest; public float lo, hi, y, dest, t; public float[] pisos; public string[] nombres; public Transform o; }
    class Meta { public string txt; public int x, z; public Meta(string s, int x, int z) { txt = s; this.x = x; this.z = z; } }
    readonly List<Elev> elevs = new List<Elev>();
    readonly List<Meta> cola = new List<Meta>();
    string metaTxt = "";
    Material[,] muroMat;

    string TxtObj() { return lv > 8 ? metaTxt : ACTOS[(lv - 1) % 8, 2]; }

    void Plat(int x0, int z0, int x1, int z1, float h) { for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) fh[z, x] = h; }
    // escalera de 3 de ancho que sube hacia +x, peldaños de .4 m
    void Escalera(int x, int z, float baja, float alta)
    {
        int n = Mathf.RoundToInt((alta - baja) / .4f) - 1;
        for (int i = 0; i < n; i++) Plat(x + i, z, x + i, z + 2, baja + (alta - baja) * (i + 1) / (n + 1));
    }
    void Muro(int x, int z, float h, Material m, int tipo) { mp[z, x] = tipo; coverH[z, x] = h; muroMat[z, x] = m; }
    void Deco(string k, int x, int z) { if (mp[z, x] != 0 || ramp[z, x] != 0) return; mp[z, x] = 9; Prop(worldRoot, k, x, z); Cover(x, z, coverH[z, x]); }
    void Soldado(float x, float z, bool oficial)
    {
        if (difer) { guar.Add(new Vector3(x, oficial ? 1 : 0, z)); return; }
        Spawn(x, z, oficial); var e = en[en.Count - 1];
        e.homeX = e.lastX = x; e.homeZ = e.lastZ = z;
    }
    // búnker/casa de 9x9: puertas al oeste y este, troneras al norte y sur, guarnición dentro
    void Bunker(int x0, int z0, Material m)
    {
        float b = fh[z0 + 4, x0 + 4];
        for (int i = 0; i < 9; i++) for (int j = 0; j < 9; j++)
        {
            if (i > 0 && i < 8 && j > 0 && j < 8) continue;
            if ((i == 0 || i == 8) && j >= 3 && j <= 5) continue;
            bool tronera = (j == 0 || j == 8) && (i == 3 || i == 5);
            Muro(x0 + i, z0 + j, tronera ? 1.1f : 2.5f, m, tronera ? 9 : 1);
        }
        Bx(worldRoot, m, 9, .2f, 9, x0 + 4.5f, b + 2.6f, z0 + 4.5f);
        Deco("bunk", x0 + 1, z0 + 1); Deco("crate", x0 + 7, z0 + 7); Deco("barrel", x0 + 7, z0 + 1); Deco("med", x0 + 1, z0 + 7);
        Soldado(x0 + 3.5f, z0 + 2.5f, false); Soldado(x0 + 5.5f, z0 + 6.5f, false);
        MakePickup(x0 + 4.5f, z0 + 1.5f, true);
    }
    void Torre(int x, int z) { float b = fh[z + 2, x + 2]; Plat(x, z, x + 4, z + 4, b + 2.4f); Escalera(x - 5, z + 1, b, b + 2.4f); Soldado(x + 2.5f, z + 2.5f, false); Deco("sand", x + 4, z + 1); Deco("sand", x + 4, z + 3); }
    void Elevador(int x, int z, float lo, float hi)
    {
        Plat(x, z, x + 2, z + 2, lo);
        var o = Bx(worldRoot, mDK, 2.96f, hi - lo + .2f, 2.96f, x + 1.5f, lo - (hi - lo + .2f) / 2 + .02f, z + 1.5f);
        elevs.Add(new Elev { x = x, z = z, lo = lo, hi = hi, y = lo, dest = lo, o = o });
    }

    void MundoGrande(int op)
    {
        foreach (Transform c in worldRoot) Destroy(c.gameObject);
        foreach (var e in en) if (e.g != null) Destroy(e.g.gameObject);
        foreach (var k in pk) if (k.o != null) Destroy(k.o.gameObject);
        en.Clear(); pk.Clear(); gates.Clear(); lampPos.Clear(); EnsureThemeMats();
        N = 96; mp = new int[N, N]; seen = new bool[N, N]; openSky = new bool[N, N]; noProp = new bool[N, N];
        fh = new float[N, N]; ramp = new int[N, N]; rampLo = new float[N, N]; rampHi = new float[N, N]; coverH = new float[N, N];
        muroMat = new Material[N, N];
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) openSky[z, x] = true;
        Material con = sCon.mt, ladr = sBrick.mt, arena = GetSandMat();

        if (op == 0)
        {
            foreach (int tx in new[] { 18, 34 })
            {
                Plat(tx, 6, tx + 2, 89, -.8f);
                foreach (int rz in new[] { 24, 48, 72 }) { SetRamp(tx - 1, rz, 2, -.8f, 0); SetRamp(tx + 3, rz, 1, -.8f, 0); }
                for (int z = 12; z < 88; z += 15) Soldado(tx + 1.5f, z + .5f, false);
            }
            Plat(64, 1, 94, 94, 2.4f); Escalera(59, 20, 0, 2.4f); Escalera(59, 72, 0, 2.4f);
            for (int z = 46; z <= 50; z++) for (int i = 0; i < 4; i++) SetRamp(60 + i, z, 1, i * .6f, (i + 1) * .6f);
            foreach (int bz in new[] { 16, 40, 70 }) Bunker(44, bz, con);
            Bunker(72, 20, con); Bunker(72, 66, con);
            for (int z = 6; z < 90; z += 5) { Deco("hedgehog", 10, z); Deco("dragon", 28, z + 2); Deco("sand", 65, z); }
            foreach (int cz in new[] { 24, 70 }) { Cy(worldRoot, mDK, .35f, 5, 87, 3.8f, cz + .5f).localRotation = Quaternion.Euler(0, 90, 0); Bx(worldRoot, mOlive, 2, 1.2f, 2, 85.5f, 3, cz + .5f); }
            cola.Add(new Meta("dinamitar el cañón norte", 83, 70)); cola.Add(new Meta("dinamitar el cañón sur", 83, 24)); cola.Add(new Meta("cortar la radio", 76, 48));
        }
        else if (op == 1)
        {
            Plat(28, 1, 94, 94, 1.2f); Plat(52, 1, 94, 94, 2.4f);
            foreach (int sz in new[] { 20, 46, 72 }) { Escalera(26, sz, 0, 1.2f); Escalera(50, sz, 1.2f, 2.4f); }
            Plat(66, 38, 78, 58, 4.8f); Escalera(61, 39, 2.4f, 4.8f); Elevador(63, 47, 2.4f, 4.8f);
            Torre(14, 14); Torre(14, 76); Torre(84, 14); Torre(84, 76);
            Bunker(36, 20, con); Bunker(36, 66, con); Bunker(56, 10, con); Bunker(56, 76, con);
            for (int z = 38; z <= 58; z += 4) { Deco("sand", 78, z); Deco("flag_axis", 67, z); }
            for (int i = 0; i < 6; i++) Soldado(68.5f + i % 3 * 3, 42.5f + i / 3 * 11, i == 0);
            cola.Add(new Meta("robar los códigos", 40, 24)); cola.Add(new Meta("sabotear la radio", 58, 14)); cola.Add(new Meta("fotografiar los planos", 73, 48));
        }
        else if (op == 2)
        {
            for (int x = 24; x <= 80; x++) { Muro(x, 12, 5, con, 1); Muro(x, 84, 5, con, 1); }
            for (int z = 13; z < 84; z++) if (z < 46 || z > 50) { Muro(24, z, 5, con, 1); Muro(80, z, 5, con, 1); }
            Plat(40, 20, 42, 76, 2.4f); Plat(60, 20, 62, 76, 2.4f); Plat(43, 46, 59, 48, 2.4f);
            Escalera(35, 24, 0, 2.4f); Escalera(35, 70, 0, 2.4f); Elevador(63, 47, 0, 2.4f);
            foreach (var p in new[] { new Vector2(51, 32), new Vector2(51, 64), new Vector2(72, 30) })
            {
                Prim(PrimitiveType.Cylinder, worldRoot, mOlive, new Vector3(p.x, 3, p.y), new Vector3(1.8f, 3, 1.8f));
                Prim(PrimitiveType.Sphere, worldRoot, mDK, new Vector3(p.x, 6, p.y), new Vector3(1.8f, 2.6f, 1.8f));
                for (int i = -1; i <= 0; i++) for (int j = -1; j <= 0; j++) Muro((int)p.x + i, (int)p.y + j, .1f, con, 1);
            }
            for (int z = 16; z < 82; z += 6) { Deco("barrel", 27, z); Deco("crate", 32, z + 2); Deco("crate", 68, z); Deco("barrel", 77, z + 2); }
            for (int z = 24; z < 76; z += 10) { Soldado(41.5f, z + .5f, false); Soldado(61.5f, z + 3.5f, false); }
            Torre(14, 20); Torre(14, 70); Bunker(84, 24, con); Bunker(84, 62, con);
            cola.Add(new Meta("sabotear el control norte", 41, 66)); cola.Add(new Meta("sabotear el control sur", 61, 28)); cola.Add(new Meta("volar el combustible", 74, 76));
        }
        else
        {
            foreach (int hx in new[] { 16, 34, 66 }) foreach (int hz in new[] { 12, 36, 62 }) Bunker(hx, hz, ladr);
            foreach (int rz in new[] { 14, 72 }) { Plat(52, rz, 60, rz + 8, 2.4f); Escalera(47, rz + 3, 0, 2.4f); Soldado(56.5f, rz + 4.5f, false); }
            Plat(52, 52, 56, 56, 5.2f); Elevador(49, 53, 0, 5.2f);
            Prim(PrimitiveType.Cube, worldRoot, ladr, new Vector3(54.5f, 8.2f, 54.5f), new Vector3(5.4f, .3f, 5.4f));
            Deco("fountain", 55, 40);
            for (int z = 8; z < 90; z += 8) { Deco("lamp_post", 29, z); Deco("tree", 62, z); Deco("bench", 47, z + 3); Deco("sand", 80, z); }
            Torre(86, 20); Torre(86, 70);
            cola.Add(new Meta("liberar al contacto", 38, 40)); cola.Add(new Meta("tomar el campanario", 55, 54)); cola.Add(new Meta("capturar las órdenes del comandante", 70, 66));
            Soldado(70.5f, 64.5f, true);
        }

        for (int i = 0; i < N; i++) { Muro(i, 0, 6, con, 1); Muro(i, N - 1, 6, con, 1); Muro(0, i, 6, con, 1); Muro(N - 1, i, 6, con, 1); }
        while (en.Count < 42) { Vector2 p = Free2(14); Soldado(p.x, p.y, R(8) == 0); }
        for (int i = 0; i < 22; i++) { Vector2 p = Free2(6); MakePickup(p.x, p.y, i % 3 != 0); }

        // geometría en mallas combinadas (pocas llamadas de dibujo)
        var mbs = new Dictionary<Material, MB>();
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++)
        {
            if (muroMat[z, x] == null) continue;
            float top = fh[z, x] + coverH[z, x];
            GetMB(mbs, muroMat[z, x]).Box(new Vector3(x + .5f, (top - 1) / 2, z + .5f), new Vector3(1, top + 1, 1));
        }
        var suelo = new Material(mFloor) { color = op == 2 ? new Color(.6f, .6f, .62f) : op == 1 ? new Color(.8f, .8f, .85f) : new Color(.75f, .65f, .45f) };
        garbage.Add(suelo);
        BuildFloorMesh(mbs, suelo, con, mFw, null);
        foreach (var kv in mbs)
        {
            var ms = kv.Value.Build(); garbage.Add(ms);
            var go = new GameObject("OpGeo"); go.transform.SetParent(worldRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = ms; go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            go.AddComponent<MeshCollider>().sharedMesh = ms;
        }

        Px = 2.5f; Pz = N / 2 + .5f; Py = SampleFloorY(Px, Pz); vy = 0; grounded = true; yaw = PI / 2; pit = 0;
        EXT = new Vector2(N - 2.5f, N / 2 + .5f); float ey = SampleFloorY(EXT.x, EXT.y);
        Bx(worldRoot, mExit, .15f, 3, .15f, N - 1.1f, ey + 1.5f, EXT.y - .7f); Bx(worldRoot, mExit, .15f, 3, .15f, N - 1.1f, ey + 1.5f, EXT.y + .7f);
        Bx(worldRoot, mExit, .15f, .15f, 1.55f, N - 1.1f, ey + 3, EXT.y);
        horizonMat = new Material(suelo); horizonMat.mainTextureScale = Vector2.one * 200;
        horizon = Prim(PrimitiveType.Quad, worldRoot, horizonMat, new Vector3(N / 2f, -1.05f, N / 2f), new Vector3(400, 400, 1));
        horizon.localRotation = Quaternion.Euler(90, 0, 0);
        skyMoon = new GameObject("Luna").AddComponent<Light>(); skyMoon.transform.SetParent(worldRoot, false);
        skyMoon.type = LightType.Directional; skyMoon.cullingMask = ~(1 << VML); skyMoon.shadows = LightShadows.None;
        ApplySky(op, false);
        RenderSettings.fogDensity = .02f; cam.farClipPlane = 130;
        Bfs();
    }

    void SiguienteMeta()
    {
        var m = cola[0]; cola.RemoveAt(0); metaTxt = m.txt;
        var t = new GameObject("Objetivo").transform; t.SetParent(dynRoot, false);
        t.position = new Vector3(m.x + .5f, SampleFloorY(m.x + .5f, m.z + .5f), m.z + .5f);
        Bx(t, mOlive, .5f, .8f, .5f, 0, .4f, 0); Bx(t, mLamp, .3f, .08f, .22f, 0, .9f, 0);
        goals.Add(t);
    }

    void ObjetivosGrandes()
    {
        if (owned == null) owned = new bool[NW];
        foreach (int i in new[] { 0, 1, 3, 4, 6 }) owned[i] = true;
        gren = Mathf.Max(gren, 4);
        if (cola.Count > 0) SiguienteMeta();
        Say("Operación " + OPS[(lv - 9) % 4]);
    }

    void OperacionTick()
    {
        if (goals.Count == 0 && cola.Count > 0) { SiguienteMeta(); EXT = new Vector2(-99, -99); Say("Nuevo objetivo: " + metaTxt); }
        elevActivo = null;
        foreach (var l in elevs)
        {
            bool encima = Px >= l.x && Px < l.x + 3 && Pz >= l.z && Pz < l.z + 3 && Mathf.Abs(Py - l.y) < .75f;
            if (encima)
            {
                elevActivo = l;
                if (Input.GetKeyDown(KeyCode.E) || touchInteract)
                {
                    touchInteract = false;
                    if (l.pisos != null && l.pisos.Length > 0)
                    {
                        l.pisoDest = (l.pisoDest + 1) % l.pisos.Length;
                        l.dest = l.pisos[l.pisoDest];
                        Tono(260 + l.pisoDest * 60, .25f, .35f);
                        Say("Elevador -> " + (l.nombres != null && l.pisoDest < l.nombres.Length ? l.nombres[l.pisoDest] : "Piso " + (l.pisoDest + 1)));
                    }
                    else
                    {
                        l.dest = l.dest > l.lo ? l.lo : l.hi;
                        Tono(220, .3f, .3f);
                    }
                }
            }
            else
            {
                l.t = 0;
                if (new Vector2(Px - l.x - 1.5f, Pz - l.z - 1.5f).magnitude < 4.2f)
                {
                    if (l.pisos != null && l.pisos.Length > 0)
                    {
                        int best = 0; float bd = 999f;
                        for (int i = 0; i < l.pisos.Length; i++) { float dd = Mathf.Abs(Py - l.pisos[i]); if (dd < bd) { bd = dd; best = i; } }
                        l.pisoDest = best; l.dest = l.pisos[best];
                    }
                    else l.dest = Py > (l.lo + l.hi) / 2 ? l.hi : l.lo;
                }
            }
            l.y = Mathf.MoveTowards(l.y, l.dest, 2.0f * Time.deltaTime);
            for (int z = l.z; z < l.z + 3; z++) for (int x = l.x; x < l.x + 3; x++) fh[z, x] = l.y;
            var p = l.o.position; p.y = l.y - (l.hi - l.lo + .2f) / 2 + .02f; l.o.position = p;
        }
    }
}

// ===== ARMAS POR CATEGORÍA, MENÚ F5, NIDOS 3D Y MEJORAS A MAPAS ANTIGUOS (Claude) =====
public partial class OperacionOverlord
{
    static readonly string[] CAT_N = { "PISTOLA", "SUBFUSIL", "RIFLE", "CERROJO", "ESPECIAL" };
    static readonly int[][] CAT_W = { new[] { 1, 5 }, new[] { 0, 3, 6 }, new[] { 7, 10, 9, 8 }, new[] { 4 }, new[] { 2, 11 } };
    static readonly int[] ORDEN = { 1, 5, 0, 3, 6, 7, 10, 9, 8, 4, 2, 11 };
    int CatDe(int w) { for (int c = 0; c < 5; c++) if (System.Array.IndexOf(CAT_W[c], w) >= 0) return c; return 0; }

    void CategoriaTecla(int c)
    {
        selT = 3f; var l = CAT_W[c]; int ini = CatDe(wp) == c ? System.Array.IndexOf(l, wp) : -1;
        for (int k = 1; k <= l.Length; k++) { int w = l[(ini + k + l.Length) % l.Length]; if (owned[w]) { SwapBase(w); return; } }
        Say("No tienes armas de categoría " + CAT_N[c]);
    }

    // ---------- selector de armas estilo Half-Life: columnas por categoría, la activa se despliega
    float selT; int selWp = -1;
    static readonly Color HLC = new Color(1f, .65f, 0f);
    void Marco(float x, float y, float w, float h, Color c) { Rc(x, y, w, 2, c); Rc(x, y + h - 2, w, 2, c); Rc(x, y, 2, h, c); Rc(x + w - 2, y, 2, h, c); }
    void BarraCategorias(float gw, float gh)
    {
        if (wp != selWp) { if (selWp >= 0) { selT = 3f; Tono(1500, .03f, .12f); } selWp = wp; }
        if (Event.current.type == EventType.Repaint) selT -= Time.unscaledDeltaTime;
        if (selT <= 0) return;
        float a = Mathf.Clamp01(selT * 2f), x = 24, y = 130; int cur = CatDe(wp);
        for (int c = 0; c < 5; c++)
        {
            bool sel = c == cur; float w = sel ? 200 : 34;
            Rc(x, y, w, 24, new Color(0, 0, 0, .5f * a)); Marco(x, y, w, 24, new Color(HLC.r, HLC.g, HLC.b, (sel ? 1f : .55f) * a));
            Txt(x + 6, y + 2, w, 20, (c + 1).ToString() + (sel ? "   " + CAT_N[c] : ""), 15, new Color(HLC.r, HLC.g, HLC.b, a), TextAnchor.UpperLeft, false, false);
            float yy = y + 30;
            foreach (int wi in CAT_W[c])
            {
                if (!owned[wi]) continue;
                bool es = wi == wp;
                if (!sel) { Rc(x, yy, w, 16, new Color(0, 0, 0, .4f * a)); Marco(x, yy, w, 16, new Color(HLC.r, HLC.g, HLC.b, .4f * a)); yy += 20; continue; }
                int mg = es ? mag : AMM[wi, 0], rs = es ? res : AMM[wi, 1];
                Rc(x, yy, w, 36, es ? new Color(HLC.r, HLC.g, HLC.b, .28f * a) : new Color(0, 0, 0, .45f * a));
                Marco(x, yy, w, 36, es ? new Color(1f, .85f, .3f, a) : new Color(HLC.r, HLC.g, HLC.b, .5f * a));
                Txt(x + 8, yy + 3, w - 16, 18, WP[wi].n, 12, new Color(HLC.r, HLC.g, HLC.b, a), TextAnchor.UpperLeft, false, false);
                Txt(x + 8, yy + 3, w - 16, 18, mg + " / " + rs, 12, new Color(1f, .85f, .3f, a), TextAnchor.UpperRight, false, false);
                Rc(x + 8, yy + 26, w - 16, 5, new Color(0, 0, 0, .6f * a)); Rc(x + 8, yy + 26, (w - 16) * Mathf.Clamp01(mg / (float)WP[wi].mx), 5, new Color(HLC.r, HLC.g, HLC.b, a));
                yy += 40;
            }
            x += w + 6;
        }
    }

    // ---------- menú de ajustes (F5)
    bool cfgOpen, cfgInit, invY; float fovBase = 72;
    void SetHq(bool v) { hq = v; QualitySettings.pixelLightCount = hq ? 8 : 3; QualitySettings.antiAliasing = hq ? 4 : 2; if (skyMoon != null) skyMoon.shadows = hq ? LightShadows.Soft : LightShadows.None; }
    void CfgInit()
    {
        cfgInit = true; MOUSE_SENS = PlayerPrefs.GetFloat("ov_sens", .022f); fovBase = PlayerPrefs.GetFloat("ov_fov", 72);
        AudioListener.volume = PlayerPrefs.GetFloat("ov_vol", 1); invY = PlayerPrefs.GetInt("ov_inv", 0) == 1;
        dif = Mathf.Clamp(PlayerPrefs.GetInt("ov_dif", 1), 0, 2); if (PlayerPrefs.HasKey("ov_hq")) SetHq(PlayerPrefs.GetInt("ov_hq") == 1);
        postFxOn = PlayerPrefs.GetInt("ov_postfx", 1) == 1;
        ctrlMode = Mathf.Clamp(PlayerPrefs.GetInt("ov_ctrl", 0), 0, 2);
    }
    void CfgGuardar()
    {
        PlayerPrefs.SetFloat("ov_sens", MOUSE_SENS); PlayerPrefs.SetFloat("ov_fov", fovBase); PlayerPrefs.SetFloat("ov_vol", AudioListener.volume);
        PlayerPrefs.SetInt("ov_inv", invY ? 1 : 0); PlayerPrefs.SetInt("ov_dif", dif); PlayerPrefs.SetInt("ov_hq", hq ? 1 : 0); PlayerPrefs.SetInt("ov_postfx", postFxOn ? 1 : 0); PlayerPrefs.SetInt("ov_ctrl", ctrlMode); PlayerPrefs.Save();
    }
    void AjustesToggle()
    {
        if (state != St.Play && state != St.Menu) return;
        cfgOpen = !cfgOpen;
        if (state == St.Play) { if (cfgOpen) Free(); else { Lock(); fireT = .25f; } }
    }
    int Fila(float x, float y, string et, string val)
    {
        Txt(x, y + 5, 250, 26, et, 17, Hx(0xd8c98a), TextAnchor.UpperLeft, true, false);
        Rc(x + 270, y, 230, 34, new Color(.1f, .11f, .07f, .95f));
        Txt(x + 270, y + 5, 230, 26, "◄   " + val + "   ►", 16, Color.white, TextAnchor.UpperCenter, true, false);
        if (GUI.Button(new Rect(x + 270, y, 115, 34), "", GUIStyle.none)) return -1;
        if (GUI.Button(new Rect(x + 385, y, 115, 34), "", GUIStyle.none)) return 1;
        return 0;
    }
    void AjustesGUI(float gw, float gh)
    {
        if (!cfgOpen) return;
        Rc(0, 0, gw, gh, new Color(0, 0, 0, .82f));
        float x = gw / 2 - 250, y = 96;
        Txt(0, 40, gw, 40, "AJUSTES", 34, Hx(0xd8c98a), TextAnchor.UpperCenter, true, false);
        int d; bool ch = false;
        d = Fila(x, y, "Sensibilidad", Mathf.RoundToInt(MOUSE_SENS / .022f * 100) + "%"); if (d != 0) { MOUSE_SENS = Mathf.Clamp(MOUSE_SENS + d * .002f, .006f, .06f); ch = true; } y += 44;
        d = Fila(x, y, "Campo de visión", Mathf.RoundToInt(fovBase).ToString()); if (d != 0) { fovBase = Mathf.Clamp(fovBase + d * 4, 56, 100); ch = true; } y += 44;
        d = Fila(x, y, "Volumen", Mathf.RoundToInt(AudioListener.volume * 100) + "%"); if (d != 0) { AudioListener.volume = Mathf.Clamp01(AudioListener.volume + d * .1f); ch = true; } y += 44;
        d = Fila(x, y, "Calidad gráfica", hq ? "ALTA" : "RENDIMIENTO"); if (d != 0) { SetHq(!hq); ch = true; } y += 44;
        d = Fila(x, y, "Dificultad", DIF_NAME[dif]); if (d != 0) { dif = (dif + 3 + d) % 3; ch = true; } y += 44;
        d = Fila(x, y, "Invertir ratón (Y)", invY ? "SÍ" : "NO"); if (d != 0) { invY = !invY; ch = true; } y += 44;
        d = Fila(x, y, "Cielo (exteriores)", skyExterior ? SKY_NAMES[skyType] : "—"); if (d != 0 && skyExterior) ApplySky((skyType + 4 + d) % 4, false); y += 44;
        d = Fila(x, y, "Post-procesado", postFxOn ? "ACTIVADO" : "DESACTIVADO"); if (d != 0) { postFxOn = !postFxOn; ch = true; } y += 44;
        d = Fila(x, y, "Controles", CTRL_NAMES[ctrlMode]); if (d != 0) { ctrlMode = (ctrlMode + 3 + d) % 3; ch = true; if (state == St.Play && !cfgOpen) Lock(); } y += 48;
        if (ch) CfgGuardar();
        if (state == St.Play)
        {
            RefrescarSaves();
            Txt(x, y, 500, 22, "PARTIDA (Ranura 1-4): Guardar o Cargar", 14, Hx(0xd8c98a), TextAnchor.UpperCenter, true, false); y += 24;
            for (int si = 0; si < 4; si++)
            {
                float sx0 = x + si * 126;
                Rc(sx0, y, 120, 26, Hx(0x284a22)); Txt(sx0, y + 4, 120, 20, "GUARDAR " + (si + 1), 12, Color.white, TextAnchor.UpperCenter, true, false);
                if (GUI.Button(new Rect(sx0, y, 120, 26), "", GUIStyle.none)) { Guardar(si); AjustesToggle(); }
                Rc(sx0, y + 29, 120, 26, hayGuardado[si] ? Hx(0x4a3e1c) : new Color(.15f, .15f, .12f, .6f));
                Txt(sx0, y + 33, 120, 20, hayGuardado[si] ? "CARGAR " + (si + 1) : "VACÍA", 12, hayGuardado[si] ? Hx(0xffd24a) : Hx(0x777766), TextAnchor.UpperCenter, true, false);
                if (hayGuardado[si] && GUI.Button(new Rect(sx0, y + 29, 120, 26), "", GUIStyle.none)) { Cargar(si); AjustesToggle(); }
            }
            y += 66;
        }
        Rc(gw / 2 - 110, y, 220, 38, Hx(0x5a5a2a)); Txt(gw / 2 - 110, y + 7, 220, 26, "CERRAR (F5)", 17, Color.white, TextAnchor.UpperCenter, true, false);
        if (GUI.Button(new Rect(gw / 2 - 110, y, 220, 38), "", GUIStyle.none)) AjustesToggle();
    }

    // ---------- nido de MG42 con modelo detallado
    void CrearNido()
    {
        Enemy tirador = en.Find(e => !e.dead && !e.o);
        if (tirador == null) return;
        for (int x = N * 2 / 3; x > N / 3; x--)
            for (int k = 0; k < 14; k++)
            {
                int z = N / 2 + (k % 2 == 0 ? k : -k);
                if (!Libre(x - 1, z - 1, 3, 3) || elevs.Exists(l => x >= l.x - 1 && x <= l.x + 3 && z >= l.z - 1 && z <= l.z + 3)) continue;
                var r = new GameObject("NidoMG42").transform; r.SetParent(dynRoot, false);
                r.position = new Vector3(x + .5f, SampleFloorY(x + .5f, z + .5f), z + .5f); r.rotation = Quaternion.Euler(0, 270, 0);
                nido = new Nido { tirador = tirador, p = new Vector2(x + .5f, z + .5f), raiz = r, arma = ModeloNido(r) };
                return;
            }
    }

    Transform ModeloNido(Transform r)
    {
        var bolsa = GetSandMat(); Bx(r, mWD, 2.6f, .08f, 2.6f, 0, .04f, 0);
        for (int cap = 0; cap < 3; cap++) for (int c = 0; c < 10; c++)
            {
                float a = c * 36f + (cap % 2) * 18f, rd = a * Mathf.Deg2Rad;
                if (cap == 2 && Mathf.Abs(Mathf.DeltaAngle(a, 0)) < 55) continue;   // al frente queda hueco para el cañón
                Bx(r, bolsa, .76f, .27f, .4f, Mathf.Sin(rd) * 1.15f, .22f + cap * .26f, Mathf.Cos(rd) * 1.15f).localRotation = Quaternion.Euler(0, a, 0);
            }
        Bx(r, mCrate, .5f, .38f, .34f, -.7f, .27f, -.55f); Bx(r, mCrate, .5f, .38f, .34f, -.7f, .65f, -.55f); Bx(r, mOlive, .4f, .3f, .3f, .75f, .23f, -.5f);
        for (int i = 0; i < 4; i++) { Bx(r, GetYellowMat(), .03f, .03f, .08f, -.3f + i * .17f, .1f, .55f - i * .09f); }
        foreach (int px in new[] { -1, 1 }) foreach (int pz in new[] { -1, 0 }) Bx(r, mWD, .07f, 2.1f, .07f, px * 1.2f, 1.05f, pz * 1.1f);
        Bx(r, mOlive, 2.7f, .05f, 2.5f, 0, 2.12f, -.45f).localRotation = Quaternion.Euler(6, 0, 0);   // red de camuflaje
        var arma = new GameObject("MG42").transform; arma.SetParent(r, false); arma.localPosition = Vector3.zero;
        Limb(arma, mDK, new Vector3(0, 1.0f, .35f), new Vector3(0, .08f, .75f), .03f); Limb(arma, mDK, new Vector3(0, 1.0f, .35f), new Vector3(-.4f, .08f, .05f), .03f); Limb(arma, mDK, new Vector3(0, 1.0f, .35f), new Vector3(.4f, .08f, .05f), .03f);
        Bx(arma, mDK, .11f, .15f, .62f, 0, 1.06f, .3f); Bx(arma, mWD, .07f, .13f, .3f, 0, 1.0f, -.12f);
        Cy(arma, mSTL, .05f, .75f, 0, 1.08f, .95f); Cy(arma, mDK, .02f, .3f, 0, 1.08f, 1.45f);
        for (int i = 0; i < 4; i++) Bx(arma, mFrame, .11f, .012f, .03f, 0, 1.13f, .72f + i * .16f);   // ranuras de refrigeración
        Bx(arma, mOlive, .14f, .17f, .22f, .15f, .94f, .38f);
        for (int i = 0; i < 6; i++) Bx(arma, GetYellowMat(), .025f, .035f, .05f, .1f - i * .008f, .98f - i * .025f, .38f + i * .01f);   // cinta de balas
        return arma;
    }

    // ---------- mejoras a los mapas exteriores antiguos (búnkeres, torres con ascensor, guarniciones)
    bool difer; readonly List<Vector3> guar = new List<Vector3>();
    bool Libre(int x0, int z0, int w, int d)
    {
        if (x0 < 2 || z0 < 2 || x0 + w >= N - 2 || z0 + d >= N - 2) return false;
        float h = fh[z0, x0];
        for (int z = z0; z < z0 + d; z++) for (int x = x0; x < x0 + w; x++) if (mp[z, x] != 0 || ramp[z, x] != 0 || Mathf.Abs(fh[z, x] - h) > .01f) return false;
        return true;
    }
    bool Intentar(int x, int z, int w, int d, System.Action<int, int> f)
    {
        for (int k = 0; k < 9; k++) { int ax = x + (k % 3 - 1) * 9, az = z + (k / 3 - 1) * 10; if (Libre(ax, az, w, d)) { f(ax, az); return true; } }
        return false;
    }
    void MejorasViejas(int style, Material pared)
    {
        difer = true;
        Material con = sCon.mt;
        Vector2[] bun, tor;
        if (style == 1) { bun = new[] { new Vector2(60, 12), new Vector2(60, 56), new Vector2(8, 20) }; tor = new[] { new Vector2(70, 30) }; }
        else if (style == 2) { bun = new[] { new Vector2(62, 18), new Vector2(62, 48), new Vector2(20, 40) }; tor = new[] { new Vector2(70, 34) }; }
        else if (style == 3) { bun = new[] { new Vector2(68, 12), new Vector2(68, 30) }; tor = new[] { new Vector2(72, 58) }; }
        else { bun = new[] { new Vector2(64, 8), new Vector2(64, 70), new Vector2(46, 52) }; tor = new[] { new Vector2(72, 38) }; }
        foreach (var b in bun) Intentar((int)b.x, (int)b.y, 9, 9, (x, z) => Bunker(x, z, style == 3 ? sBrick.mt : con));
        foreach (var t in tor) Intentar((int)t.x, (int)t.y, 14, 5, (x, z) => TorreAscensor(x + 5, z));
    }
    void TorreAscensor(int x, int z)
    {
        float b = fh[z + 2, x + 2];
        Plat(x, z, x + 4, z + 4, b + 2.4f); Elevador(x - 3, z + 1, b, b + 2.4f);
        Soldado(x + 2.5f, z + 2.5f, false); Soldado(x + 3.5f, z + 1.5f, false); Deco("sand", x + 4, z + 2);
    }
    void MurosAMalla(Dictionary<Material, MB> mbs)
    {
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++)
        {
            if (muroMat[z, x] == null) continue;
            float top = fh[z, x] + coverH[z, x];
            GetMB(mbs, muroMat[z, x]).Box(new Vector3(x + .5f, (top - 1) / 2, z + .5f), new Vector3(1, top + 1, 1));
        }
    }
    void SoldadosDiferidos()
    {
        if (!difer) return; difer = false;
        foreach (var g in guar) Soldado(g.x, g.z, g.y > 0);
        guar.Clear();
    }
}


// ===== POST-PROCESADO NÍTIDO EN RESOLUCIÓN NATIVA (SIN PIXELACIÓN / MANTIENE MSAA) =====
public class OverlordPostFX : MonoBehaviour
{
    public OperacionOverlord g;
    Material fxMat;
    float thunderPulse;

    void EnsureMat()
    {
        if (fxMat != null) return;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh != null)
        {
            fxMat = new Material(sh);
            fxMat.hideFlags = HideFlags.HideAndDontSave;
            fxMat.mainTexture = Texture2D.whiteTexture;
            fxMat.color = Color.white;
        }
    }

    public void TriggerThunder() { thunderPulse = 1f; }

    void Update()
    {
        if (thunderPulse > 0) thunderPulse = Mathf.Max(0f, thunderPulse - Time.deltaTime * 3.5f);
    }

    void OnPostRender()
    {
        if (g == null || !g.PostFxEnabled()) return;
        EnsureMat();
        if (fxMat == null) return;

        fxMat.SetPass(0);
        GL.PushMatrix();
        GL.LoadOrtho();

        // 1. Tinte atmosférico suave en resolución nativa (sin reescalar ni pixelar el framebuffer)
        Color grade = g.PostColorTint(thunderPulse);
        if (grade.a > 0.002f)
        {
            GL.Begin(GL.QUADS);
            GL.Color(grade);
            GL.Vertex3(0, 0, 0); GL.Vertex3(1, 0, 0); GL.Vertex3(1, 1, 0); GL.Vertex3(0, 1, 0);
            GL.End();
        }

        // 2. Viñeta cinematográfica suave interpolada por vértices (8 triángulos alrededor del centro)
        float vigAlpha = g.PostVigAlpha();
        Color centerC = new Color(0, 0, 0, 0);
        Color edgeC = new Color(0, 0, 0, vigAlpha);
        GL.Begin(GL.TRIANGLES);
        Vector2[] ring = {
            new Vector2(0, 0), new Vector2(.5f, 0), new Vector2(1, 0),
            new Vector2(1, .5f), new Vector2(1, 1), new Vector2(.5f, 1),
            new Vector2(0, 1), new Vector2(0, .5f)
        };
        for (int i = 0; i < 8; i++)
        {
            Vector2 a = ring[i], b = ring[(i + 1) % 8];
            GL.Color(centerC); GL.Vertex3(.5f, .5f, 0);
            GL.Color(edgeC); GL.Vertex3(a.x, a.y, 0);
            GL.Color(edgeC); GL.Vertex3(b.x, b.y, 0);
        }
        GL.End();

        GL.PopMatrix();
    }
}

// ===== TORRETA DUAL-USE (ENEMIGOS + JUGADOR) + ILUMINACIÓN DINÁMICA + PULIDO FINAL =====
public partial class OperacionOverlord
{
    class Torreta
    {
        public Vector3 pos;
        public float baseYaw, yaw, pitch, calor, fireT, burstT, muzzleT, coolT;
        public int burstLeft;
        public bool recalentada, playerUsing;
        public Enemy operador;
        public Transform raiz, giro, canon, flash, heatRing;
        public Renderer heatRend;
    }

    readonly List<Torreta> torretas = new List<Torreta>();
    Torreta playerTurret;
    Transform torretaWorld;
    MaterialPropertyBlock heatMpb;

    // Pulido visual, post-procesado y luces dinámicas
    bool postFxOn = true;
    OverlordPostFX postFx;
    Light torchLight;
    bool torchOn;
    Light[] fxLights = new Light[3];
    float weatherT;

    public bool PostFxEnabled() { return postFxOn && ok; }

    public float PostVigAlpha()
    {
        float v = .28f;
        if (ads > .1f) v += ads * .14f;
        if (hp > 0 && hp < 35) v += (1f - hp / 35f) * .18f;
        return Mathf.Clamp(v, .15f, .55f);
    }

    public float PostBloomAmount()
    {
        float b = hq ? .18f : .10f;
        if (boomT > 0) b += .18f;
        if (flT > 0) b += .07f;
        if (playerTurret != null && playerTurret.muzzleT > 0) b += .10f;
        return Mathf.Clamp(b, .06f, .42f);
    }

    public Color PostColorTint(float thunder)
    {
        Color c = horizon
            ? (skyType == 1 ? new Color(.14f, .2f, .28f, .09f) : (skyType == 3 ? new Color(.55f, .32f, .16f, .07f) : new Color(.08f, .14f, .26f, .08f)))
            : new Color(.28f, .22f, .12f, .06f);
        if (hurt > 0) c = Color.Lerp(c, new Color(.75f, .05f, .04f, .28f), Mathf.Clamp01(hurt * 1.4f));
        if (hp > 0 && hp < 30 && state == St.Play)
        {
            float pulse = .5f + .5f * Mathf.Sin(TT * 5.5f);
            c = Color.Lerp(c, new Color(.65f, .04f, .04f, .22f), pulse * (1f - hp / 30f));
        }
        if (boomT > 0) c = Color.Lerp(c, new Color(1f, .78f, .42f, .22f), Mathf.Clamp01(boomT * 4f));
        if (thunder > 0.05f || skyFlashT > 0.05f) c = Color.Lerp(c, new Color(.8f, .9f, 1f, .26f), Mathf.Max(thunder, skyFlashT));
        return c;
    }

    void InitPulidoVisual()
    {
        heatMpb = new MaterialPropertyBlock();
        if (cam != null && postFx == null)
        {
            postFx = cam.gameObject.AddComponent<OverlordPostFX>();
            postFx.g = this;
        }
        if (camT != null && torchLight == null)
        {
            var tg = new GameObject("LinternaTactica");
            tg.transform.SetParent(camT, false);
            tg.transform.localPosition = new Vector3(.12f, -.08f, .15f);
            torchLight = tg.AddComponent<Light>();
            torchLight.type = LightType.Spot;
            torchLight.color = Hx(0xfff0cc);
            torchLight.spotAngle = 52f;
            torchLight.range = 24f;
            torchLight.intensity = 2.2f;
            torchLight.cullingMask = ~(1 << VML);
            torchLight.enabled = false;
        }
        for (int i = 0; i < fxLights.Length; i++)
        {
            if (fxLights[i] != null) continue;
            var lg = new GameObject("FxLight" + i);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Hx(0xffa640);
            l.range = 12f;
            l.intensity = 0f;
            l.cullingMask = ~(1 << VML);
            fxLights[i] = l;
        }
        if (skyMoon != null) skyMoon.shadows = hq ? LightShadows.Soft : LightShadows.None;
    }

    void PulidoTick(float dt)
    {
        if ((Input.GetKeyDown(KeyCode.L) || touchTorch) && torchLight != null)
        {
            torchOn = !torchOn;
            torchLight.enabled = torchOn;
            Tono(torchOn ? 920 : 620, .04f, .35f);
            Say(torchOn ? "Linterna táctica encendida" : "Linterna apagada");
        }

        // Luces dinámicas para explosiones, cohetes, granadas y torretas disparando
        int li = 0;
        if (boomT > 0 && li < fxLights.Length)
        {
            var l = fxLights[li++];
            l.transform.position = boomPos + Vector3.up * .4f;
            l.color = Hx(0xff8c28);
            l.range = 18f;
            l.intensity = Mathf.Clamp01(boomT * 5f) * 4.5f;
        }
        for (int i = 0; i < rockets.Count && li < fxLights.Length; i++)
        {
            if (rockets[i].t == null) continue;
            var l = fxLights[li++];
            l.transform.position = rockets[i].t.position;
            l.color = Hx(0xffb444);
            l.range = 10f;
            l.intensity = 2.6f;
        }
        for (int i = 0; i < torretas.Count && li < fxLights.Length; i++)
        {
            if (torretas[i].muzzleT <= 0) continue;
            var l = fxLights[li++];
            Vector3 fwd = Quaternion.Euler(-torretas[i].pitch * RD, torretas[i].yaw * RD, 0) * Vector3.forward;
            l.transform.position = torretas[i].pos + Vector3.up * 1.3f + fwd * 1.1f;
            l.color = Hx(0xffc255);
            l.range = 13f;
            l.intensity = 3.2f;
        }
        for (int i = li; i < fxLights.Length; i++) if (fxLights[i] != null) fxLights[i].intensity = 0f;

        // Lluvia en tormenta o chispas/brasas nocturnas en exteriores
        if (hq && horizon && ps != null)
        {
            weatherT -= dt;
            if (weatherT <= 0)
            {
                weatherT = skyType == 1 ? .02f : .12f;
                if (skyType == 1)
                {
                    for (int r = 0; r < 5; r++)
                        ps.Emit(new ParticleSystem.EmitParams
                        {
                            position = new Vector3(Px + RF(-9f, 9f), Py + RF(5f, 8.5f), Pz + RF(-9f, 9f)),
                            velocity = new Vector3(-1.4f, -15f, .6f),
                            startColor = new Color(.68f, .78f, .92f, .42f),
                            startSize = .035f,
                            startLifetime = .55f
                        }, 1);
                }
                else if (skyType == 0 || skyType == 2)
                {
                    ps.Emit(new ParticleSystem.EmitParams
                    {
                        position = new Vector3(Px + RF(-10f, 10f), Py + RF(.3f, 2.6f), Pz + RF(-10f, 10f)),
                        velocity = new Vector3(RF(-.3f, .3f), RF(.4f, 1.1f), RF(-.3f, .3f)),
                        startColor = new Color(1f, .52f, .16f, .55f),
                        startSize = .045f,
                        startLifetime = 1.8f
                    }, 1);
                }
            }
        }
    }

    void CrearTorretas()
    {
        torretaWorld = worldRoot;
        torretas.Clear();
        playerTurret = null;

        // Reflejos sutiles en suelos húmedos o de mármol
        if (mFloor != null) mFloor.SetFloat("_Glossiness", (horizon && skyType == 1) ? .68f : .35f);
        if (sTile != null && sTile.mt != null) sTile.mt.SetFloat("_Glossiness", .62f);

        int meta = lv > 8 ? 2 : (horizon ? 2 : 1);
        int creadas = 0;
        for (int intento = 0; intento < 80 && creadas < meta; intento++)
        {
            int x = R(N - 6) + 3, z = R(N - 6) + 3;
            if (!Libre(x - 1, z - 1, 3, 3)) continue;
            if (elevs.Exists(l => x >= l.x - 1 && x <= l.x + 3 && z >= l.z - 1 && z <= l.z + 3)) continue;
            if (new Vector2(x + .5f - Px, z + .5f - Pz).magnitude < 7f) continue;
            if (new Vector2(x + .5f - EXT.x, z + .5f - EXT.y).magnitude < 5f) continue;
            bool cercaOtra = false;
            foreach (var ot in torretas) if (new Vector2(ot.pos.x - (x + .5f), ot.pos.z - (z + .5f)).magnitude < 12f) cercaOtra = true;
            if (cercaOtra) continue;

            float y = SampleFloorY(x + .5f, z + .5f);
            float face = Mathf.Atan2(Px - (x + .5f), Pz - (z + .5f));
            var t = ConstruirTorreta(new Vector3(x + .5f, y, z + .5f), face);
            torretas.Add(t);
            if (noProp != null && x >= 0 && z >= 0 && x < N && z < N) noProp[z, x] = true;

            // El primer enemigo cercano libre puede empezar operando la primera torreta
            if (creadas == 0)
            {
                Enemy mejor = null; float md = 18f;
                foreach (var e in en)
                {
                    if (e.dead || e.o) continue;
                    if (nido != null && nido.tirador == e) continue;
                    float d = new Vector2(e.x - t.pos.x, e.z - t.pos.z).magnitude;
                    if (d < md && Mathf.Abs(e.y - t.pos.y) < 1.2f) { md = d; mejor = e; }
                }
                if (mejor != null) t.operador = mejor;
            }
            creadas++;
        }
    }

    Torreta ConstruirTorreta(Vector3 pos, float faceYaw)
    {
        var r = new GameObject("TorretaMG151").transform;
        r.SetParent(dynRoot, false);
        r.position = pos;

        // Base trípode blindada
        Cy(r, mDK, .42f, .14f, 0, .07f, 0);
        Cy(r, mSTL, .22f, .86f, 0, .52f, 0);
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            Limb(r, mDK, new Vector3(0, .72f, 0), new Vector3(Mathf.Sin(a) * .68f, .06f, Mathf.Cos(a) * .68f), .045f);
        }

        // Cabeza giratoria (yaw)
        var giro = new GameObject("TorretaYaw").transform;
        giro.SetParent(r, false);
        giro.localPosition = new Vector3(0, 1.15f, 0);
        giro.localRotation = Quaternion.Euler(0, faceYaw * RD, 0);
        Cy(giro, mSTL, .28f, .1f, 0, -.05f, 0);

        // Escudo frontal blindado con mirilla central
        Bx(giro, mOlive, .96f, .44f, .06f, 0, .04f, .28f).localRotation = Quaternion.Euler(-14, 0, 0);
        Bx(giro, mOlive, .34f, .32f, .06f, -.31f, .40f, .22f).localRotation = Quaternion.Euler(-14, 0, 0);
        Bx(giro, mOlive, .34f, .32f, .06f, .31f, .40f, .22f).localRotation = Quaternion.Euler(-14, 0, 0);
        Bx(giro, mSTL, .96f, .07f, .07f, 0, .54f, .18f);

        // Cuna del cañón (pitch)
        var canon = new GameObject("TorretaCanon").transform;
        canon.SetParent(giro, false);
        canon.localPosition = new Vector3(0, .18f, .05f);

        // Cajón de mecanismos + empuñaduras traseras
        Bx(canon, mDK, .26f, .18f, .52f, 0, 0, 0);
        Bx(canon, mOlive, .16f, .18f, .24f, -.22f, -.02f, -.02f);
        Bx(canon, mOlive, .16f, .18f, .24f, .22f, -.02f, -.02f);
        Bx(canon, sBuck, .04f, .06f, .14f, -.13f, .02f, .04f);
        Bx(canon, sBuck, .04f, .06f, .14f, .13f, .02f, .04f);
        Limb(canon, mDK, new Vector3(-.08f, .02f, -.25f), new Vector3(-.12f, -.08f, -.42f), .022f);
        Limb(canon, mDK, new Vector3(.08f, .02f, -.25f), new Vector3(.12f, -.08f, -.42f), .022f);

        // Doble cañón pesado con camisas de refrigeración y bocachas
        foreach (float sx in new[] { -.065f, .065f })
        {
            var bar = Cy(canon, mSTL, .036f, .72f, sx, .02f, .54f);
            bar.localRotation = Quaternion.Euler(90, 0, 0);
            var tip = Cy(canon, mDK, .022f, .34f, sx, .02f, 1.02f);
            tip.localRotation = Quaternion.Euler(90, 0, 0);
        }

        // Anillo indicador de calor en la recámara
        var hr = Cy(canon, mLamp, .07f, .08f, 0, .06f, .22f);
        hr.localRotation = Quaternion.Euler(90, 0, 0);

        // Fogonazo frontal
        var fl = Prim(PrimitiveType.Quad, canon, mFlash, new Vector3(0, .02f, 1.24f), new Vector3(.55f, .55f, 1f));
        fl.gameObject.SetActive(false);

        return new Torreta
        {
            pos = pos,
            baseYaw = faceYaw,
            yaw = faceYaw,
            pitch = 0f,
            raiz = r,
            giro = giro,
            canon = canon,
            flash = fl,
            heatRing = hr,
            heatRend = hr.GetComponent<Renderer>()
        };
    }

    void TorretasTick(float dt)
    {
        if (worldRoot != torretaWorld && worldRoot != null) { CrearTorretas(); ZonaDeInsercion(); CieloVivoInit(); }
        if (torretas.Count == 0) return;

        // Montar / desmontar torreta con [F] o [E] si no hay otra interacción prioritaria
        if (playerTurret != null)
        {
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || touchTurret || touchInteract)
            {
                touchTurret = false; touchInteract = false;
                DesmontarTorreta();
                return;
            }
        }
        else if (Input.GetKeyDown(KeyCode.F) || touchTurret)
        {
            touchTurret = false;
            Torreta cerca = TorretaCercana();
            if (cerca != null) MontarTorreta(cerca);
        }

        foreach (var t in torretas)
        {
            if (t.muzzleT > 0) t.muzzleT = Mathf.Max(0, t.muzzleT - dt);
            if (t.flash != null)
            {
                bool showFl = t.muzzleT > 0;
                if (t.flash.gameObject.activeSelf != showFl) t.flash.gameObject.SetActive(showFl);
                if (showFl) { t.flash.localRotation = Quaternion.Euler(0, 0, Random.value * 360f); t.flash.localScale = Vector3.one * RF(.45f, .75f); }
            }

            if (t.recalentada)
            {
                t.coolT -= dt;
                t.calor = Mathf.Clamp01(t.coolT / 2.2f);
                if (hq && Random.value < .35f) Burst(t.pos + Vector3.up * 1.35f, new Color(.85f, .85f, .85f, .4f), 1, .6f, .18f, .5f);
                if (t.coolT <= 0) { t.recalentada = false; t.calor = 0; if (t.playerUsing) Say("Cañón refrigerado"); }
            }
            else
            {
                t.calor = Mathf.Max(0, t.calor - dt * .24f);
            }

            if (t.heatRend != null && heatMpb != null)
            {
                Color hc = Color.Lerp(Color.black, new Color(1.6f, .32f, .05f), t.calor);
                heatMpb.SetColor("_EmissionColor", hc);
                t.heatRend.SetPropertyBlock(heatMpb);
            }

            t.fireT -= dt;

            // --- MODO JUGADOR ---
            if (t.playerUsing)
            {
                t.yaw = yaw;
                t.pitch = Mathf.Clamp(pit, -.45f, .65f);
                pit = t.pitch;
                Vector3 fwd = Quaternion.Euler(0, t.yaw * RD, 0) * Vector3.forward;
                Px = t.pos.x - fwd.x * .72f;
                Pz = t.pos.z - fwd.z * .72f;
                Py = t.pos.y;
                t.giro.localRotation = Quaternion.Euler(0, t.yaw * RD, 0);
                t.canon.localRotation = Quaternion.Euler(-t.pitch * RD, 0, 0);

                bool locked = EsMovil() ? !Paused() : (Cursor.lockState == CursorLockMode.Locked);
                bool trig = EsMovil() ? touchFire : Input.GetMouseButton(0);
                if (locked && trig && t.fireT <= 0 && !t.recalentada)
                {
                    DispararTorreta(t, true);
                }
                continue;
            }

            // --- MODO ENEMIGO ---
            if (t.operador != null && t.operador.dead)
            {
                t.operador = null;
                Say("Torreta libre · Pulsa [F] para usarla");
            }

            // Si está libre y el jugador no está encima, un enemigo alerta cercano puede tomarla
            if (t.operador == null && new Vector2(Px - t.pos.x, Pz - t.pos.z).magnitude > 3.2f)
            {
                foreach (var e in en)
                {
                    if (e.dead || e.o || !e.st) continue;
                    if (nido != null && nido.tirador == e) continue;
                    if (torretas.Exists(ot => ot.operador == e)) continue;
                    if (new Vector2(e.x - t.pos.x, e.z - t.pos.z).magnitude < 3.5f && Mathf.Abs(e.y - t.pos.y) < .9f)
                    {
                        t.operador = e;
                        break;
                    }
                }
            }

            if (t.operador != null)
            {
                var e = t.operador;
                float dx = Px - t.pos.x, dz = Pz - t.pos.z, dist = Mathf.Sqrt(dx * dx + dz * dz);
                float dy = (Py + 1.15f - .4f * agach) - (t.pos.y + 1.33f);
                float aimYaw = Mathf.Atan2(dx, dz);
                float aimPitch = Mathf.Clamp(Mathf.Atan2(dy, Mathf.Max(1f, dist)), -.35f, .45f);

                bool seePlayer = e.st && dist < 28f && !Physics.Linecast(t.pos + Vector3.up * 1.4f, new Vector3(Px, Py + 1.2f, Pz));
                float targetYaw = seePlayer ? aimYaw : t.baseYaw + Mathf.Sin(TT * .7f + t.pos.x) * .55f;
                float targetPitch = seePlayer ? aimPitch : 0f;

                float yd = Mathf.MoveTowardsAngle(t.yaw * RD, targetYaw * RD, (seePlayer ? 115f : 45f) * dt);
                t.yaw = yd * Mathf.Deg2Rad;
                t.pitch = Mathf.MoveTowards(t.pitch, targetPitch, dt * 1.4f);

                t.giro.localRotation = Quaternion.Euler(0, yd, 0);
                t.canon.localRotation = Quaternion.Euler(-t.pitch * RD, 0, 0);

                // Posicionar al enemigo detrás de las empuñaduras
                Vector3 fwd = Quaternion.Euler(0, yd, 0) * Vector3.forward;
                e.x = t.pos.x - fwd.x * .82f;
                e.z = t.pos.z - fwd.z * .82f;
                e.y = t.pos.y;
                e.yd = yd;
                e.g.position = new Vector3(e.x, e.y, e.z);
                e.g.rotation = Quaternion.Euler(0, yd, 0);
                e.aL.localRotation = Quaternion.Euler(-78, 0, 0);
                e.aR.localRotation = Quaternion.Euler(-78, 0, 0);

                if (seePlayer && !t.recalentada)
                {
                    if (t.burstT > 0) { t.burstT -= dt; }
                    else if (t.fireT <= 0)
                    {
                        if (t.burstLeft <= 0) t.burstLeft = 5;
                        t.burstLeft--;
                        DispararTorreta(t, false);
                        if (t.burstLeft <= 0) t.burstT = RF(.75f, 1.3f);
                    }
                }
            }
        }
    }

    Torreta TorretaCercana()
    {
        Torreta best = null; float bd = 2.4f;
        foreach (var t in torretas)
        {
            if (t.operador != null || t.playerUsing) continue;
            float d = new Vector2(Px - t.pos.x, Pz - t.pos.z).magnitude;
            if (d < bd && Mathf.Abs(Py - t.pos.y) < 1.4f) { bd = d; best = t; }
        }
        return best;
    }

    void MontarTorreta(Torreta t)
    {
        playerTurret = t;
        t.playerUsing = true;
        agach = 0; ads = 0; rel = 0;
        yaw = t.yaw; pit = t.pitch;
        Tono(440, .06f, .45f);
        Say("Torreta MG-151 tomada · [F / E / ESPACIO] para soltar");
    }

    void DesmontarTorreta()
    {
        if (playerTurret == null) return;
        playerTurret.playerUsing = false;
        Vector3 fwd = Quaternion.Euler(0, playerTurret.yaw * RD, 0) * Vector3.forward;
        Px = playerTurret.pos.x - fwd.x * .95f;
        Pz = playerTurret.pos.z - fwd.z * .95f;
        Py = SampleFloorY(Px, Pz);
        playerTurret = null;
        Tono(340, .05f, .4f);
    }

    void DispararTorreta(Torreta t, bool byPlayer)
    {
        t.fireT = byPlayer ? .085f : .125f;
        t.muzzleT = .05f;
        t.calor = Mathf.Min(1f, t.calor + (byPlayer ? .042f : .05f));
        if (t.calor >= 1f)
        {
            t.recalentada = true;
            t.coolT = 2.2f;
            if (byPlayer) Say("¡Cañón sobrecalentado!");
        }

        Vector3 dir = Quaternion.Euler(-t.pitch * RD + RF(-1.4f, 1.4f), t.yaw * RD + RF(-1.4f, 1.4f), 0) * Vector3.forward;
        Vector3 boca = t.pos + Vector3.up * 1.33f + dir * 1.25f;

        PlayClip3D(GetSfx("FIRE2", GetSfx("FIRE1", BuildGunClip(8, false, !horizon))), boca, byPlayer ? .8f : .6f);

        if (byPlayer)
        {
            rec = Mathf.Min(2.5f, rec + .65f);
            flT = .045f;
            Casquillo();
            foreach (var e in en) if (new Vector2(e.x - Px, e.z - Pz).magnitude < 20f) e.st = true;
        }

        RaycastHit rh;
        bool wall = Physics.Raycast(boca, dir, out rh, 48f);
        float wallT = wall ? rh.distance : 48f;
        Vector3 end = boca + dir * wallT;

        if (byPlayer)
        {
            float h2 = Mathf.Max(.0001f, dir.x * dir.x + dir.z * dir.z);
            Enemy best = null; bool head = false; float tt = wallT;
            foreach (var e in en)
            {
                if (e.dead) continue;
                float u = ((e.x - boca.x) * dir.x + (e.z - boca.z) * dir.z) / h2;
                if (u <= .1f || u >= tt) continue;
                Vector3 p = boca + dir * u;
                float d = new Vector2(p.x - e.x, p.z - e.z).magnitude;
                bool h = p.y > e.y + 1.5f && p.y < e.y + 1.98f && d < .28f;
                bool b = p.y > e.y && p.y <= e.y + 1.5f && d < .42f;
                if (h || b) { best = e; tt = u; head = h; }
            }
            if (best != null)
            {
                end = boca + dir * tt;
                float dmg = (42 + R(12)) * (head ? 2.2f : 1f);
                best.hp -= dmg; best.st = true; best.fl = .14f; hitT = .18f;
                hitCol = head ? Hx(0xffd24a) : Hx(0xff5a46);
                Burst(end, new Color(.55f, .04f, .04f), 12, 1.8f, .09f, .4f);
                if (best.hp <= 0) { if (head) headshots++; Kill(best, head ? "¡Destrozado por la torreta!" : "Baja con torreta pesada"); }
            }
            else if (wall)
            {
                Burst(end + rh.normal * .05f, new Color(1f, .78f, .3f), 8, 2.2f, .05f, .28f);
                Burst(end + rh.normal * .05f, new Color(.7f, .65f, .55f), 5, 1.1f, .08f, .35f);
            }
        }
        else
        {
            float dp = new Vector2(Px - boca.x, Pz - boca.z).magnitude;
            if (dp < wallT + .5f)
            {
                Vector3 toP = new Vector3(Px, Py + 1.15f, Pz) - boca;
                if (Vector3.Angle(dir, toP.normalized) < 4.5f && Random.value < .48f) Damage(7 + R(4));
            }
            if (wall) Burst(end + rh.normal * .05f, new Color(1f, .75f, .25f), 5, 1.6f, .05f, .25f);
        }

        if (ps != null)
        {
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = boca,
                velocity = dir * 42f,
                startColor = new Color(1f, .82f, .32f, 1f),
                startSize = .11f,
                startLifetime = Mathf.Clamp(wallT / 42f, .03f, .9f)
            }, 1);
        }
        trLine.SetPosition(0, boca);
        trLine.SetPosition(1, end);
        trT = .045f;
    }

    void TorretaGUI(float w)
    {
        if (playerTurret != null)
        {
            Txt(0, 494, w, 24, "TORRETA PESADA MG-151  ·  [F / E / ESPACIO] SOLTAR", 15, Hx(0xffd24a), TextAnchor.UpperCenter, true, false);
            Rc(w / 2 - 90, 524, 180, 10, new Color(0, 0, 0, .7f));
            Color barC = playerTurret.recalentada ? Hx(0xff4433) : Color.Lerp(Hx(0xd8c98a), Hx(0xff5522), playerTurret.calor);
            Rc(w / 2 - 88, 526, 176 * Mathf.Clamp01(playerTurret.calor), 6, barC);
            Txt(0, 536, w, 20, playerTurret.recalentada ? "SOBRECALENTADA — REFRIGERANDO" : "CALOR DEL CAÑÓN", 12, Hx(0xe8dcb4), TextAnchor.UpperCenter, true, false);
        }
        else
        {
            Torreta c = TorretaCercana();
            if (c != null)
                Txt(0, 446, w, 26, "[F] MONTAR TORRETA PESADA MG-151", 16, Hx(0xffd24a), TextAnchor.UpperCenter, true, false);
        }
        if (torchLight != null)
            Txt(w - 268, 586, 250, 20, "LINTERNA [L]: " + (torchOn ? "ENCENDIDA" : "APAGADA"), 12, torchOn ? Hx(0xffdf7a) : Hx(0x9a9580), TextAnchor.UpperRight, true, false);
    }
}


// ===== ZONA DE INSERCIÓN REALISTA + AVIONES EN EL CIELO + FLASHES AA + COLOR =====
public partial class OperacionOverlord
{
    class AvionCielo
    {
        public Transform t;
        public float x, y, z, vx, vz, speed, bankPhase, smokeT;
        public bool bomber;
    }

    readonly List<AvionCielo> aviones = new List<AvionCielo>();
    Material matBomber, matFighter, matFlakFlash;
    float nextFlakT = 1.2f, flakLightT = 0f;
    Light skyFlakLight;

    void EnsureColorAndSkyMats()
    {
        // Enriquecer saturación/color del ambiente y materiales clave
        if (mOlive != null) mOlive.color = Hx(0x889e64);
        if (mWD != null) mWD.color = Hx(0xa67446);
        if (mCrate != null) mCrate.color = Hx(0xd4b27c);
        if (mGrass != null) mGrass.color = Hx(0x52823c);
        if (mFoliage != null) mFoliage.color = Hx(0x467834);
        if (sBrick != null && sBrick.mt != null) sBrick.mt.color = Hx(0xc88672);

        if (!horizon)
            RenderSettings.ambientLight = new Color(.34f, .31f, .24f);
        else if (skyType == 3)
            RenderSettings.ambientLight = new Color(.44f, .34f, .28f);
        else if (skyType == 1)
            RenderSettings.ambientLight = new Color(.24f, .29f, .36f);
        else
            RenderSettings.ambientLight = new Color(.22f, .27f, .36f);

        if (matBomber == null)
        {
            // Silueta 2D detallada de bombardero cuatrimotor (B-17 / Lancaster)
            var cv = new Cv(128, 64).Clear(new Color(0, 0, 0, 0));
            Color body = new Color(.14f, .16f, .20f, .94f);
            Color hi = new Color(.28f, .31f, .36f, .95f);
            Color navR = new Color(1f, .25f, .2f, .95f);
            Color navG = new Color(.25f, 1f, .35f, .95f);
            // Fuselaje
            cv.Rect(58, 8, 12, 48, body).Rect(60, 12, 8, 40, hi);
            // Alas principales
            cv.Rect(10, 24, 108, 10, body).Rect(18, 26, 92, 6, hi);
            // 4 motores / hélices
            foreach (int mx in new[] { 28, 44, 80, 96 })
                cv.Rect(mx, 19, 4, 9, body).Rect(mx - 2, 17, 8, 2, new Color(.75f, .78f, .82f, .7f));
            // Estabilizador trasero
            cv.Rect(44, 50, 40, 6, body);
            // Luces de navegación en puntas de ala
            cv.Rect(9, 27, 3, 3, navR).Rect(116, 27, 3, 3, navG);
            var tex = cv.Tex(); tex.wrapMode = TextureWrapMode.Clamp;
            matBomber = MatSprite(tex, Color.white);
        }

        if (matFighter == null)
        {
            // Silueta 2D de caza escolta (Spitfire / P-51)
            var cv = new Cv(96, 48).Clear(new Color(0, 0, 0, 0));
            Color body = new Color(.16f, .18f, .22f, .92f);
            Color stripe = new Color(.85f, .82f, .72f, .9f); // franjas de invasión Día-D
            cv.Rect(44, 6, 8, 36, body);
            cv.Rect(12, 18, 72, 8, body);
            cv.Rect(24, 18, 8, 8, stripe).Rect(64, 18, 8, 8, stripe);
            cv.Rect(34, 37, 28, 4, body);
            var tex = cv.Tex(); tex.wrapMode = TextureWrapMode.Clamp;
            matFighter = MatSprite(tex, Color.white);
        }

        if (matFlakFlash == null)
        {
            var t = GfxTex(64, (u, v) =>
            {
                float r = GfxR(u, v);
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.8f);
                return new Color(1f, .72f, .28f, a);
            });
            matFlakFlash = MatSprite(t, Color.white);
        }

        if (skyFlakLight == null)
        {
            var fg = new GameObject("SkyFlakLight");
            skyFlakLight = fg.AddComponent<Light>();
            skyFlakLight.type = LightType.Directional;
            skyFlakLight.color = Hx(0xff9c38);
            skyFlakLight.intensity = 0f;
            skyFlakLight.cullingMask = ~(1 << VML);
        }
    }

    void ZonaDeInsercion()
    {
        if (worldRoot == null) return;
        EnsureColorAndSkyMats();

        // Calcular dirección opuesta hacia donde mira el jugador inicialmente (detrás de él)
        Vector3 fwd = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
        Vector3 right = new Vector3(fwd.z, 0, -fwd.x);
        Vector3 behind = new Vector3(Px, Py, Pz) - fwd * 2.2f;

        var iz = new GameObject("ZonaDeInsercion").transform;
        iz.SetParent(worldRoot, false);

        int act = (lv - 1) % 8;
        if (horizon)
        {
            if (act == 0 || act == 7 || (lv > 8 && (lv - 9) % 4 == 0))
            {
                // Inserción anfibia: Lancha Higgins LCVP varada justo detrás con rampa bajada y radio de playa
                var boat = new GameObject("LanchaInsercion").transform;
                boat.SetParent(iz, false);
                boat.position = new Vector3(Px, Py, Pz) - fwd * 3.1f;
                boat.rotation = Quaternion.LookRotation(fwd);
                Bx(boat, mOlive, 2.1f, .55f, 3.6f, 0, .28f, 0);
                Bx(boat, mSTL, 2.16f, .12f, 3.65f, 0, .98f, 0);
                Bx(boat, mOlive, .16f, .76f, 3.4f, -.95f, .68f, 0);
                Bx(boat, mOlive, .16f, .76f, 3.4f, .95f, .68f, 0);
                Bx(boat, mWD, 1.7f, .08f, 2.7f, 0, .56f, -.2f);
                Bx(boat, mSTL, 1.75f, .12f, 1.45f, 0, .14f, 2.3f).localRotation = Quaternion.Euler(14, 0, 0);
                // Luz verde de embarque / radio de playa
                Bx(boat, mExit, .18f, .12f, .08f, .75f, 1.05f, 1.2f);
                Bx(iz, mCrate, .55f, .42f, .42f, (Px + right.x * 1.1f), Py + .21f, (Pz + right.z * 1.1f));
                Bx(iz, mExit, .12f, .08f, .12f, (Px + right.x * 1.1f), Py + .46f, (Pz + right.z * 1.1f));
            }
            else
            {
                // Inserción aerotransportada / comando: contenedor de paracaídas, tela desplegada y bengala verde
                var drop = new GameObject("InsercionParacaidas").transform;
                drop.SetParent(iz, false);
                drop.position = behind;
                drop.rotation = Quaternion.LookRotation(fwd);
                Bx(drop, mOlive, .95f, .45f, .55f, 0, .225f, 0);
                Bx(drop, mSTL, .98f, .06f, .58f, 0, .46f, 0);
                Bx(drop, GetYellowMat(), .82f, .08f, .04f, 0, .24f, .28f); // franja amarilla aerotransportada
                // Paracaídas plegado en el suelo detrás del contenedor
                Bx(drop, GetSheetMat(), 1.8f, .08f, 1.4f, -.2f, .04f, -1.1f).localRotation = Quaternion.Euler(0, 18, 0);
                Cy(drop, mExit, .05f, .22f, .65f, .11f, .3f).localRotation = Quaternion.identity; // bengala verde
            }
        }
        else
        {
            // Inserción interior: compuerta blindada forzada / escotilla de infiltración detrás del jugador
            var hatch = new GameObject("AccesoInfiltracion").transform;
            hatch.SetParent(iz, false);
            hatch.position = new Vector3(Px, Py, Pz) - fwd * 1.35f;
            hatch.rotation = Quaternion.LookRotation(fwd);
            Bx(hatch, mDK, 1.6f, 2.35f, .14f, 0, 1.175f, -.25f);
            Bx(hatch, mSTL, 1.45f, 2.2f, .08f, .45f, 1.12f, .15f).localRotation = Quaternion.Euler(0, -32, 0); // hoja blindada entreabierta
            Bx(hatch, GetYellowMat(), 1.5f, .12f, .16f, 0, 2.25f, -.22f); // franja de seguridad
            Bx(hatch, mExit, .24f, .08f, .08f, -.55f, 1.95f, -.18f); // luz verde de acceso asegurado
            Bx(hatch, mCrate, .52f, .38f, .38f, -.55f, .19f, .35f);
        }
    }

    void CieloVivoInit()
    {
        foreach (var a in aviones) if (a.t != null) Destroy(a.t.gameObject);
        aviones.Clear();
        EnsureColorAndSkyMats();

        bool hasOpenCourtyard = false;
        if (openSky != null)
        {
            int len = openSky.GetLength(0);
            for (int z = 0; z < len && !hasOpenCourtyard; z += 2)
                for (int x = 0; x < len; x += 2)
                    if (openSky[z, x]) { hasOpenCourtyard = true; break; }
        }
        if (!horizon && !hasOpenCourtyard) return;

        // Escuadrón de bombarderos + cazas de escolta sobrevolando el cielo
        for (int i = 0; i < 6; i++)
        {
            bool isBomber = i < 4;
            var q = Prim(PrimitiveType.Quad, worldRoot, isBomber ? matBomber : matFighter, Vector3.zero,
                isBomber ? new Vector3(11f, 5.5f, 1f) : new Vector3(6.8f, 3.4f, 1f));
            q.name = isBomber ? "BombarderoCielo" : "CazaCielo";
            float ang = RF(-.4f, .4f) + (i % 2 == 0 ? .2f : -.1f);
            float spd = isBomber ? RF(6.5f, 9f) : RF(11.5f, 14.5f);
            var av = new AvionCielo
            {
                t = q,
                x = N * .5f + RF(-90f, 90f),
                y = isBomber ? RF(46f, 68f) : RF(36f, 52f),
                z = N * .5f + RF(-90f, 90f),
                vx = Mathf.Cos(ang) * spd,
                vz = Mathf.Sin(ang) * spd,
                speed = spd,
                bankPhase = RF(0f, 6.28f),
                bomber = isBomber
            };
            aviones.Add(av);
        }
    }

    void CieloVivoTick(float dt)
    {
        if (aviones.Count == 0) return;
        float cx = N * .5f, cz = N * .5f;
        foreach (var a in aviones)
        {
            if (a.t == null) continue;
            a.x += a.vx * dt;
            a.z += a.vz * dt;
            if (a.x > cx + 130f) a.x = cx - 130f;
            if (a.x < cx - 130f) a.x = cx + 130f;
            if (a.z > cz + 130f) a.z = cz - 130f;
            if (a.z < cz - 130f) a.z = cz + 130f;

            float bobY = Mathf.Sin(TT * 1.1f + a.bankPhase) * .6f;
            a.t.position = new Vector3(a.x, a.y + bobY, a.z);
            float heading = Mathf.Atan2(a.vx, a.vz) * RD;
            a.t.rotation = Quaternion.Euler(90f, heading, Mathf.Sin(TT * .7f + a.bankPhase) * 8f);

            // Estela de condensación ocasional detrás de los aviones
            a.smokeT -= dt;
            if (hq && a.smokeT <= 0 && ps != null)
            {
                a.smokeT = .18f;
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = a.t.position,
                    velocity = new Vector3(RF(-.2f, .2f), RF(-.1f, .1f), RF(-.2f, .2f)),
                    startColor = new Color(.85f, .88f, .92f, .22f),
                    startSize = a.bomber ? .42f : .26f,
                    startLifetime = 2.4f
                }, 1);
            }
        }

        // Flashes de explosiones antiaéreas (Flak) en el cielo
        if (flakLightT > 0)
        {
            flakLightT = Mathf.Max(0, flakLightT - dt * 4.5f);
            if (skyFlakLight != null) skyFlakLight.intensity = flakLightT * .95f;
        }
        nextFlakT -= dt;
        if (nextFlakT <= 0)
        {
            nextFlakT = horizon ? RF(1.4f, 3.8f) : RF(2.8f, 6f);
            Vector3 fp = new Vector3(Px + RF(-65f, 65f), RF(28f, 58f), Pz + RF(-65f, 65f));
            flakLightT = 1f;
            if (skyFlakLight != null) skyFlakLight.transform.rotation = Quaternion.LookRotation(new Vector3(Px, Py, Pz) - fp);

            // Destello plano visible en el cielo + nube oscura de explosión antiaérea
            if (worldRoot != null && matFlakFlash != null)
            {
                var fq = Prim(PrimitiveType.Quad, worldRoot, matFlakFlash, fp, Vector3.one * RF(5.5f, 10f));
                fq.rotation = camT != null ? camT.rotation : Quaternion.identity;
                Destroy(fq.gameObject, .16f);
            }
            if (ps != null)
            {
                for (int k = 0; k < 4; k++)
                    ps.Emit(new ParticleSystem.EmitParams
                    {
                        position = fp + Random.insideUnitSphere * 1.5f,
                        velocity = Random.insideUnitSphere * 1.2f,
                        startColor = k == 0 ? new Color(1f, .78f, .32f, .85f) : new Color(.14f, .14f, .16f, .72f),
                        startSize = k == 0 ? 1.8f : RF(1.5f, 2.8f),
                        startLifetime = k == 0 ? .22f : RF(1.4f, 2.6f)
                    }, 1);
            }
            if (horizon && Random.value < .55f) Tono(RF(75f, 125f), .28f, .18f);
        }
    }
}


// ===== PORT MÓVIL AUTOMÁTICO (DETECCIÓN PC vs CELULAR + JOYSTICK DINÁMICO + BOTONES) =====
public partial class OperacionOverlord
{
    static readonly string[] CTRL_NAMES = { "AUTO", "PC", "MÓVIL" };
    int ctrlMode = 0; // 0 = Auto, 1 = PC, 2 = Móvil

    bool EsMovil()
    {
        if (ctrlMode == 1) return false;
        if (ctrlMode == 2) return true;
        return Application.isMobilePlatform || Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
    }

    // Estado táctil multi-touch
    int joyId = -1, lookId = -1, fireId = -1;
    Vector2 joyOrigin, joyPos, joyVec;
    Vector2 lookLast, fireLast;
    bool touchFire, touchAds, touchJump, touchReload, touchGren, touchCrouch;
    bool touchInteract, touchTurret, touchTorch, touchUnjam, touchStock, touchMute;
    Texture2D texCircle;

    void EnsureMobileTex()
    {
        if (texCircle != null) return;
        texCircle = GfxTex(128, (u, v) =>
        {
            float r = GfxR(u, v);
            float a = r > 1f ? 0f : (r > .88f ? .85f : .28f);
            return new Color(1f, 1f, 1f, a);
        });
    }

    // Zonas de botones en coordenadas virtuales (altura = 720, ancho = gw)
    struct TouchBtn { public string id; public Rect r; public string lbl; public bool active; }

    List<TouchBtn> GetMobileButtons(float gw)
    {
        var list = new List<TouchBtn>();
        // Arco ergonómico derecho para el pulgar
        list.Add(new TouchBtn { id = "fire", r = new Rect(gw - 154, 496, 126, 126), lbl = "DISPARAR", active = touchFire });
        list.Add(new TouchBtn { id = "ads", r = new Rect(gw - 260, 540, 88, 88), lbl = "APUNTAR", active = touchAds });
        list.Add(new TouchBtn { id = "jump", r = new Rect(gw - 134, 386, 94, 94), lbl = "SALTAR", active = false });
        list.Add(new TouchBtn { id = "reload", r = new Rect(gw - 246, 442, 82, 82), lbl = "RECARGA", active = false });
        list.Add(new TouchBtn { id = "crouch", r = new Rect(gw - 350, 560, 76, 76), lbl = "AGACHAR", active = touchCrouch });
        list.Add(new TouchBtn { id = "gren", r = new Rect(gw - 344, 470, 76, 76), lbl = "GRAN (" + gren + ")", active = false });

        // Cambio de arma (izq / der) y utilidades arriba-centro/derecha
        list.Add(new TouchBtn { id = "wprev", r = new Rect(gw - 280, 650, 70, 46), lbl = "◄ ARMA", active = false });
        list.Add(new TouchBtn { id = "wnext", r = new Rect(gw - 202, 650, 70, 46), lbl = "ARMA ►", active = false });
        list.Add(new TouchBtn { id = "torch", r = new Rect(gw - 122, 18, 102, 38), lbl = torchOn ? "LUZ ON" : "LUZ", active = torchOn });
        list.Add(new TouchBtn { id = "cfg", r = new Rect(gw / 2 - 55, 14, 110, 36), lbl = "AJUSTES", active = cfgOpen });
        list.Add(new TouchBtn { id = "mute", r = new Rect(gw / 2 + 66, 14, 86, 36), lbl = "MÚSICA", active = false });

        // Botones contextuales cómodos
        if (playerTurret != null || TorretaCercana() != null)
            list.Add(new TouchBtn { id = "turret", r = new Rect(gw / 2 - 90, 412, 180, 54), lbl = playerTurret != null ? "SOLTAR TORRETA" : "USAR TORRETA", active = playerTurret != null });

        list.Add(new TouchBtn { id = "use", r = new Rect(gw - 234, 344, 86, 82), lbl = "USAR (E)", active = false });

        if (wp == 3 && atascada)
            list.Add(new TouchBtn { id = "unjam", r = new Rect(gw / 2 - 95, 348, 190, 50), lbl = "DESATASCAR (T)", active = true });
        else if (wp == 0)
            list.Add(new TouchBtn { id = "stock", r = new Rect(gw - 122, 64, 102, 36), lbl = "CULATA (X)", active = culataAbierta });

        return list;
    }

    void TriggerMobileBtn(string id)
    {
        switch (id)
        {
            case "ads": touchAds = !touchAds; break;
            case "jump": touchJump = true; break;
            case "reload": touchReload = true; break;
            case "crouch": touchCrouch = !touchCrouch; break;
            case "gren": touchGren = true; break;
            case "use": touchInteract = true; break;
            case "turret": touchTurret = true; break;
            case "torch": touchTorch = true; break;
            case "unjam": touchUnjam = true; break;
            case "stock": touchStock = true; break;
            case "mute": touchMute = true; break;
            case "cfg": AjustesToggle(); break;
            case "wprev":
                for (int k = 1; k < NW; k++) { int j = ORDEN[(System.Array.IndexOf(ORDEN, wp) + k * (NW - 1)) % NW]; if (owned[j]) { SwapBase(j); break; } }
                break;
            case "wnext":
                for (int k = 1; k < NW; k++) { int j = ORDEN[(System.Array.IndexOf(ORDEN, wp) + k) % NW]; if (owned[j]) { SwapBase(j); break; } }
                break;
        }
    }

    void TouchTick(float dt)
    {
        float s = Screen.height / 720f;
        float gw = Screen.width / Mathf.Max(.01f, s);
        var btns = GetMobileButtons(gw);

        // Limpiar pulsos de un solo frame
        touchInteract = false;
        touchTorch = false;
        touchStock = false;

        // En editor con modo MÓVIL forzado y sin toques físicos, permitir simular 1 dedo con el ratón
        bool simMouse = (ctrlMode == 2 && Input.touchCount == 0 && !Paused());
        int count = simMouse ? (Input.GetMouseButton(0) || Input.GetMouseButtonDown(0) || Input.GetMouseButtonUp(0) ? 1 : 0) : Input.touchCount;

        bool sawJoy = false, sawLook = false, sawFire = false;
        float joyMaxR = 95f;

        for (int i = 0; i < count; i++)
        {
            int fid;
            TouchPhase ph;
            Vector2 sp;
            if (simMouse)
            {
                fid = 999;
                sp = Input.mousePosition;
                ph = Input.GetMouseButtonDown(0) ? TouchPhase.Began : (Input.GetMouseButtonUp(0) ? TouchPhase.Ended : TouchPhase.Moved);
            }
            else
            {
                Touch t = Input.GetTouch(i);
                fid = t.fingerId;
                sp = t.position;
                ph = t.phase;
            }

            Vector2 gp = new Vector2(sp.x / s, (Screen.height - sp.y) / s);

            if (ph == TouchPhase.Began)
            {
                // 1. Comprobar botones primero
                string hitBtn = null;
                foreach (var b in btns)
                    if (b.r.Contains(gp)) { hitBtn = b.id; break; }

                if (hitBtn != null)
                {
                    if (hitBtn == "fire")
                    {
                        fireId = fid; fireLast = gp; touchFire = true; sawFire = true;
                    }
                    else
                    {
                        TriggerMobileBtn(hitBtn);
                    }
                    continue;
                }

                // 2. Mitad izquierda = Joystick dinámico flotante
                if (gp.x < gw * .46f && gp.y > 165f && joyId == -1)
                {
                    joyId = fid;
                    joyOrigin = gp;
                    joyPos = gp;
                    joyVec = Vector2.zero;
                    sawJoy = true;
                }
                // 3. Mitad derecha = Cámara táctil
                else if (gp.x >= gw * .46f && lookId == -1)
                {
                    lookId = fid;
                    lookLast = gp;
                    sawLook = true;
                }
            }
            else if (ph == TouchPhase.Moved || ph == TouchPhase.Stationary)
            {
                if (fid == joyId)
                {
                    sawJoy = true;
                    Vector2 d = gp - joyOrigin;
                    float magD = d.magnitude;
                    if (magD > joyMaxR) d = d / magD * joyMaxR;
                    joyPos = joyOrigin + d;
                    // Y de GUI crece hacia abajo, adelante es -d.y
                    joyVec = new Vector2(d.x / joyMaxR, -d.y / joyMaxR);
                }
                else if (fid == fireId)
                {
                    sawFire = true;
                    touchFire = true;
                    Vector2 d = gp - fireLast;
                    fireLast = gp;
                    float k = MOUSE_SENS * .22f * (1 - ads * .45f);
                    yaw += d.x * k;
                    pit = Mathf.Clamp(pit - d.y * k * (invY ? -1 : 1), -1.3f, 1.3f);
                }
                else if (fid == lookId)
                {
                    sawLook = true;
                    Vector2 d = gp - lookLast;
                    lookLast = gp;
                    float k = MOUSE_SENS * .28f * (1 - ads * .45f);
                    yaw += d.x * k;
                    pit = Mathf.Clamp(pit - d.y * k * (invY ? -1 : 1), -1.3f, 1.3f);
                }
            }
            else if (ph == TouchPhase.Ended || ph == TouchPhase.Canceled)
            {
                if (fid == joyId) { joyId = -1; joyVec = Vector2.zero; }
                if (fid == fireId) { fireId = -1; touchFire = false; }
                if (fid == lookId) { lookId = -1; }
            }
        }

        if (!sawJoy) { joyId = -1; joyVec = Vector2.zero; }
        if (!sawFire) { fireId = -1; touchFire = false; }
        if (!sawLook) { lookId = -1; }
    }

    void MovilGUI(float gw, float gh)
    {
        if (!EsMovil() || state != St.Play || paused || sTxt == null) return;
        EnsureMobileTex();

        // Joystick dinámico izquierdo
        if (joyId != -1)
        {
            GUI.color = new Color(.95f, .9f, .72f, .45f);
            GUI.DrawTexture(new Rect(joyOrigin.x - 95, joyOrigin.y - 95, 190, 190), texCircle);
            GUI.color = joyVec.magnitude > .85f ? new Color(1f, .78f, .25f, .85f) : new Color(.95f, .9f, .72f, .82f);
            GUI.DrawTexture(new Rect(joyPos.x - 36, joyPos.y - 36, 72, 72), texCircle);
            GUI.color = Color.white;
        }
        else
        {
            // Guía sutil de zona táctil de movimiento
            GUI.color = new Color(.9f, .86f, .7f, .18f);
            GUI.DrawTexture(new Rect(95, gh - 235, 130, 130), texCircle);
            GUI.color = Color.white;
        }

        // Botones de acción ergonómicos
        foreach (var b in GetMobileButtons(gw))
        {
            bool round = b.id == "fire" || b.id == "ads" || b.id == "jump" || b.id == "reload" || b.id == "crouch" || b.id == "gren" || b.id == "use";
            Color bg = b.id == "fire"
                ? (b.active ? new Color(.88f, .22f, .16f, .78f) : new Color(.62f, .16f, .12f, .52f))
                : (b.active ? new Color(.85f, .68f, .22f, .72f) : new Color(.08f, .10f, .07f, .55f));
            if (round && texCircle != null)
            {
                GUI.color = bg;
                GUI.DrawTexture(b.r, texCircle);
                GUI.color = Color.white;
            }
            else
            {
                Rc(b.r.x, b.r.y, b.r.width, b.r.height, bg);
                Marco(b.r.x, b.r.y, b.r.width, b.r.height, b.active ? Hx(0xffd24a) : new Color(.85f, .79f, .54f, .55f));
            }
            int fs = b.id == "fire" ? 15 : 12;
            Txt(b.r.x, b.r.y, b.r.width, b.r.height, b.lbl, fs, b.active ? Color.white : Hx(0xe8dcb4), TextAnchor.MiddleCenter, true, false);
        }
    }
}


// ===== ELEVADORES MULTIPISO CON SELECTOR + ELEMENTOS TEMÁTICOS POR MAPA =====
public partial class OperacionOverlord
{
    Elev elevActivo;

    void ElevadorMulti(int x, int z, float[] pisos, string[] nombres)
    {
        float lo = pisos[0], hi = pisos[pisos.Length - 1];
        Plat(x, z, x + 2, z + 2, lo);
        var o = Bx(worldRoot, mDK, 2.96f, hi - lo + .2f, 2.96f, x + 1.5f, lo - (hi - lo + .2f) / 2 + .02f, z + 1.5f);
        // Postes guía metálicos en las esquinas y baliza verde del elevador
        foreach (int dx in new[] { 0, 3 }) foreach (int dz in new[] { 0, 3 })
            Cy(worldRoot, mSTL, .06f, hi - lo + 2.2f, x + dx, (lo + hi) * .5f + 1.1f, z + dz).localRotation = Quaternion.identity;
        Bx(worldRoot, mExit, .42f, .12f, .12f, x + 1.5f, lo + 2.2f, z + .05f);
        elevs.Add(new Elev { x = x, z = z, lo = lo, hi = hi, y = lo, dest = lo, pisos = pisos, nombres = nombres, pisoDest = 0, o = o });
    }

    void ElevadorGUI(float w)
    {
        if (elevActivo == null || elevActivo.pisos == null || elevActivo.pisos.Length < 2) return;
        float bw = 152f, gap = 8f, total = elevActivo.pisos.Length * bw + (elevActivo.pisos.Length - 1) * gap;
        float sx = w / 2 - total / 2, sy = 562f;
        Txt(0, sy - 24, w, 22, "ELEVADOR · PULSA [E] O ELIGE PISO", 14, Hx(0xffd24a), TextAnchor.UpperCenter, true, false);
        for (int i = 0; i < elevActivo.pisos.Length; i++)
        {
            float bx = sx + i * (bw + gap);
            bool sel = elevActivo.pisoDest == i;
            Rc(bx, sy, bw, 34, sel ? Hx(0x2d6628) : new Color(.08f, .1f, .07f, .88f));
            Marco(bx, sy, bw, 34, sel ? Hx(0x55ff77) : Hx(0xd8c98a));
            string lbl = (elevActivo.nombres != null && i < elevActivo.nombres.Length) ? elevActivo.nombres[i] : ("Piso " + (i + 1));
            Txt(bx, sy + 7, bw, 22, lbl, 13, Color.white, TextAnchor.UpperCenter, true, false);
            if (GUI.Button(new Rect(bx, sy, bw, 34), "", GUIStyle.none))
            {
                elevActivo.pisoDest = i;
                elevActivo.dest = elevActivo.pisos[i];
                Tono(260 + i * 60, .25f, .35f);
            }
        }
    }

    void ConstruirVagonMetro(Transform par, float cx, float fy, float cz)
    {
        // Rieles de acero y durmientes de madera en el foso de vías
        for (float dz = -1.2f; dz <= 1.2f; dz += 2.4f)
            Bx(par, mSTL, 16f, .12f, .12f, cx, fy + .06f, cz + dz * .45f);
        for (float dx = -7.5f; dx <= 7.5f; dx += .85f)
            Bx(par, mWD, .22f, .08f, 2.2f, cx + dx, fy + .03f, cz);

        // Vagón de Metro 3D estacionado (carrocería verde/crema, ventanas, focos y techo)
        var v = new GameObject("VagonMetro").transform; v.SetParent(par, false);
        v.position = new Vector3(cx, fy + .14f, cz);
        Bx(v, mDK, 9.6f, .35f, 2.35f, 0, .18f, 0); // chasis/bogies
        Bx(v, mOlive, 9.4f, 1.15f, 2.25f, 0, .92f, 0); // carrocería inferior
        Bx(v, GetSheetMat(), 9.35f, .85f, 2.22f, 0, 1.92f, 0); // franja superior crema
        Bx(v, mDK, 9.5f, .24f, 2.3f, 0, 2.45f, 0); // techo curvo
        for (int i = -3; i <= 3; i++)
            Bx(v, mDK, .92f, .62f, 2.28f, i * 1.25f, 1.9f, 0); // ventanas
        Bx(v, mLamp, .12f, .28f, .28f, -4.72f, 1.0f, -.55f); // focos delanteros
        Bx(v, mLamp, .12f, .28f, .28f, -4.72f, 1.0f, .55f);
    }

    void ConstruirVagonCarga(Transform par, float cx, float fy, float cz)
    {
        // Vía férrea de carga + vagón plataforma con cajas de artillería
        for (float dz = -1.1f; dz <= 1.1f; dz += 2.2f)
            Bx(par, mSTL, 20f, .12f, .12f, cx, fy + .06f, cz + dz * .45f);
        for (float dx = -9.5f; dx <= 9.5f; dx += .9f)
            Bx(par, mWD, .22f, .08f, 2.1f, cx + dx, fy + .03f, cz);

        var v = new GameObject("VagonMuniciones").transform; v.SetParent(par, false);
        v.position = new Vector3(cx, fy + .14f, cz);
        Bx(v, mDK, 8.4f, .32f, 2.3f, 0, .18f, 0);
        Bx(v, mWD, 8.2f, .16f, 2.2f, 0, .42f, 0);
        Bx(v, mCrate, 1.6f, 1.2f, 1.6f, -2.4f, 1.1f, 0);
        Bx(v, mCrate, 1.4f, 1.0f, 1.5f, 0f, 1.0f, 0);
        Bx(v, mOlive, 1.8f, .95f, 1.5f, 2.4f, .98f, 0);
        Bx(v, GetYellowMat(), 1.82f, .12f, 1.52f, 2.4f, 1.1f, 0);
    }

    void TorreRadio3D(float x, float fy, float z)
    {
        var tr = new GameObject("TorreRadio").transform; tr.SetParent(worldRoot, false);
        tr.position = new Vector3(x, fy, z);
        Bx(tr, sCon.mt, 2.6f, .6f, 2.6f, 0, .3f, 0);
        foreach (int px in new[] { -1, 1 }) foreach (int pz in new[] { -1, 1 })
            Limb(tr, mSTL, new Vector3(px * .9f, .6f, pz * .9f), new Vector3(px * .25f, 9.5f, pz * .25f), .06f);
        for (float h = 2f; h <= 8f; h += 2f)
            Bx(tr, mDK, 1.8f - h * .14f, .08f, 1.8f - h * .14f, 0, h, 0);
        Cy(tr, mSTL, .04f, 3.2f, 0, 11.1f, 0).localRotation = Quaternion.identity;
        Prim(PrimitiveType.Sphere, tr, GetRingMat(), new Vector3(0, 12.7f, 0), Vector3.one * .28f); // baliza roja aérea
    }
}
