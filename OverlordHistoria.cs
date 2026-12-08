#if OVERLORD_PARTE
using System.Collections.Generic;
using UnityEngine;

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
#endif // OVERLORD_PARTE
