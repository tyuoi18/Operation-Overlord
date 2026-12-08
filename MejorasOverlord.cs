#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class MejorarOverlord
{
    static string src, fail;
    static void R(string a, string b)
    {
        int i = src.IndexOf(a, System.StringComparison.Ordinal);
        if (i < 0) { fail += "\n" + a; return; }
        src = src.Substring(0, i) + b + src.Substring(i + a.Length);
    }

    // Quita solo las directivas "using ...;" (también los alias), no los bloques using ( )
    static string Unir(string s, string extra)
    {
        string t = Regex.Replace(File.ReadAllText(extra), @"(?m)^(#if OVERLORD_PARTE|#endif // OVERLORD_PARTE)[ \t]*\r?(\n|$)", "");
        return s + "\n" + Regex.Replace(t, @"(?m)^using [^(\r\n]*;[ \t]*\r?\n", "");
    }

    static string Buscar(string nombre)
    {
        var f = Directory.GetFiles(Application.dataPath, nombre, SearchOption.AllDirectories);
        return f.Length > 0 ? f[0] : null;
    }

    // Busca la parte dentro de cualquier carpeta llamada "Updates"
    static string EnUpdates(string nombre)
    {
        foreach (var dir in Directory.GetDirectories(Application.dataPath, "Updates", SearchOption.AllDirectories))
        {
            string f = Path.Combine(dir, nombre + ".cs");
            if (File.Exists(f)) return f;
        }
        return null;
    }

    static bool Parcheado(string t) { return t.Contains("partial class OperacionOverlord"); }

    static readonly string[] PARTES = { "OverlordExtras", "OverlordDetalles", "OverlordVida", "OverlordHistoria", "OverlordMundo" };

    // Un arma que no tienes no se equipa; la rueda salta a la siguiente que sí.
    const string SWAP =
        "\npublic partial class OperacionOverlord { void Swap(int i) { if (storyInit && owned[1] && !owned[i]) { float w = Input.GetAxisRaw(\"Mouse ScrollWheel\"); if (w == 0) return; do i = (i + (w < 0 ? 1 : 4)) % 5; while (!owned[i]); } SwapBase(i); } }\n";

    [MenuItem("Overlord/Aplicar mejoras")]
    static void Apply()
    {
        string path = Buscar("OperacionOverlord.cs");
        if (path == null) path = EditorUtility.OpenFilePanel("Script del juego", Application.dataPath, "cs");
        if (string.IsNullOrEmpty(path)) { Debug.LogError("Falta el script del juego."); return; }
        string actual = File.ReadAllText(path);

        // Siempre se reconstruye desde el original sin parches
        string original = actual;
        if (Parcheado(original) && File.Exists(path + ".bak")) original = File.ReadAllText(path + ".bak");
        if (Parcheado(original))
        {
            string elegido = EditorUtility.OpenFilePanel("Elige tu script ORIGINAL (sin parches)", Path.GetDirectoryName(path), "");
            if (string.IsNullOrEmpty(elegido)) return;
            original = File.ReadAllText(elegido);
            if (Parcheado(original)) { Debug.LogError("Ese archivo ya está parcheado. No se modificó nada."); return; }
        }

        var partes = new string[PARTES.Length];
        for (int i = 0; i < PARTES.Length; i++)
        {
            partes[i] = EnUpdates(PARTES[i]);
            if (partes[i] == null) { Debug.LogError("Falta " + PARTES[i] + ".cs en la carpeta Updates. No se modificó nada."); return; }
        }
        if (!File.ReadAllText(partes[3]).Contains("Mundo(act)")) { Debug.LogError("OverlordHistoria.cs es antiguo. Usa el nuevo."); return; }

        src = original.Replace("\r\n", "\n"); fail = "";
        R("public class OperacionOverlord", "public partial class OperacionOverlord");
        R("GN = new Transform[2]; Transform[] FLS = new Transform[2];", "GN = new Transform[5]; Transform[] FLS = new Transform[5];");
        R("-.085f, -.05f)", "-.085f, -.05f),\nnew WeaponDef(\"M1897 TRENCH\", 6, .8f, 16, false, .085f, 2.2f, 2.5f, 600f, -.07f, -.05f),\nnew WeaponDef(\"BAR M1918\", 20, .13f, 34, true, .022f, 2.2f, 1.5f, 900f, -.085f, -.05f),\nnew WeaponDef(\"SPRINGFIELD M1903\", 5, 1.1f, 130, false, .002f, 2.4f, 2.6f, 800f, -.085f, -.05f)");
        R("ok = true;", "ExtraInit(); ok = true;");
        R("if (!Solid(x + dx + Sgn(dx) * r, z)) x += dx;", "if (!Solid(x + dx + Sgn(dx) * r, z - r * .9f) && !Solid(x + dx + Sgn(dx) * r, z + r * .9f)) x += dx;");
        R("if (!Solid(x, z + dz + Sgn(dz) * r)) z += dz;", "if (!Solid(x - r * .9f, z + dz + Sgn(dz) * r) && !Solid(x + r * .9f, z + dz + Sgn(dz) * r)) z += dz;");
        R("mr.receiveShadows = false;", "mr.receiveShadows = false; go.AddComponent<MeshCollider>().sharedMesh = ms;");
        R("Prop(propRoot, K[n++ % K.Length], x, y);", "Prop(propRoot, K[n++ % K.Length], x, y); Cover(x, y, 1f);");
        R("r.cx + .5f, .4f, r.cy + .5f);", "r.cx + .5f, .4f, r.cy + .5f); for (int q = -1; q <= 1; q++) Cover(r.cx + q, r.cy, .8f);");
        int a = src.IndexOf("void Shoot()"), b = src.IndexOf("void Tick(float dt)");
        if (a < 0 || b < a) fail += "\nShoot()"; else src = src.Remove(a, b - a);
        R("AMM = new int[,] { { 30, 90 }, { 8, 40 } };", "AMM = new int[,] { { 30, 90 }, { 8, 40 }, { 6, 30 }, { 20, 80 }, { 5, 25 } }; gren = 4;");
        R("state != St.Play || rel > 0) return;", "state != St.Play) return; rel = 0;");
        R("TT = 0; Lock();", "TT = 0; fireT = .35f; Lock();");
        R("if (Input.GetKeyDown(KeyCode.Alpha1)) Swap(0); if (Input.GetKeyDown(KeyCode.Alpha2)) Swap(1);", "ExtraTick(dt);");
        R("e.fall = Mathf.Min(1, e.fall + dt * 3);", "SetFlash(e, false); e.fall = Mathf.Min(1, e.fall + dt * 3);");
        R("wf = 1; yE = Mathf.Atan2(ux, uz);", "wf = 1; yE = Mathf.Atan2(ux, uz); Separate(e);");
        R("Sfx(.2f, .3f, 900);", "EnemyShot(e);");
        R("{ res += 30; Say(\"+30 cartuchos\"); }", "AddAmmo();");
        R("res += 30; LoadScene();", "AddAmmo(); LoadScene();");
        R("case St.Play: Tick(dt); break;", "case St.Play: if (!Paused()) Tick(dt); break;");
        R("FrameView(dt);", "if (state != St.Play) flT = trT = 0; FrameView(dt); ExtraView(dt);");
        R("state == St.Win) UpdateMini();", "state == St.Win) { if (Time.frameCount % 4 == 0) UpdateMini(); }");
        R("72 - ads * 26;", "72 - ads * ZOOM[wp];");
        R("GN[0].gameObject.SetActive(wp == 0); GN[1].gameObject.SetActive(wp == 1);", "for (int i = 0; i < GN.Length; i++) GN[i].gameObject.SetActive(wp == i);");
        src = Regex.Replace(src, @"i < 2; i\+\+\)(\s*\{\s*FLS)", "i < 5; i++)$1");
        R("DrawLoad(gw, gh);", "DrawLoad(gw, gh); ExtraGUI(gw, gh);");
        R("1 / 2 arma", "1-5 / rueda: armas que tengas · G granada · ESC pausa");
        string antes = src;
        src = Regex.Replace(src, @"void Swap\(int (\w+)\)", "void SwapBase(int $1)");
        if (src == antes) fail += "\nvoid Swap(int i)";
        if (fail != "") { Debug.LogError("No se modificó nada. No encontré:" + fail); return; }

        foreach (var p in partes) src = Unir(src, p);
        File.WriteAllText(path + ".anterior.bak", actual);
        File.WriteAllText(path + ".bak", original);
        File.WriteAllText(path, src + SWAP);

        // Las partes se quedan en Updates, desactivadas para que no se compilen dos veces
        foreach (var p in partes)
        {
            string t = File.ReadAllText(p);
            if (!t.Contains("#if OVERLORD_PARTE")) File.WriteAllText(p, "#if OVERLORD_PARTE\n" + t + "\n#endif // OVERLORD_PARTE\n");
        }
        // Copias sueltas fuera de Updates: se apartan como .bak
        foreach (var n in PARTES)
            foreach (var f in Directory.GetFiles(Application.dataPath, n + ".cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(Path.GetDirectoryName(f)) == "Updates") continue;
                if (File.Exists(f + ".bak")) File.Delete(f + ".bak");
                File.Move(f, f + ".bak"); File.Delete(f + ".meta");
            }
        AssetDatabase.Refresh();
        Debug.Log("Campaña completa aplicada en un solo script. Pulsa Play.");
    }
}
#endif