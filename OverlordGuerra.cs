using System.Collections.Generic;
using UnityEngine;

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
    class Nido { public Enemy tirador; public Vector2 p; public Transform raiz; public float tiro, pausa; public int balas; }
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
        if (act == 0 || act == 3 || act == 7) CrearNido();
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
        if (wp == 0 && Input.GetKeyDown(KeyCode.X) && ocupada <= 0)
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
        if (wp == 3 && atascada && Input.GetKeyDown(KeyCode.T)) { atascada = false; ocupada = .9f; Tono(450, .1f, .4f); }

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
            else if (cargaT <= 0) { mag++; res--; cargaT = wp == 2 ? .45f : .65f; Tono(wp == 2 ? 700 : 950, .05f, .4f); }
        }

        // M1897: con el gatillo apretado, dispara al cerrar la corredera ("slam fire")
        if (wp == 2 && mantenido && ocupada <= 0 && mag > 0)
        {
            mag--; Shoot(); flT = .05f; Sfx(.25f, .7f, 300);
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
    void CrearNido()
    {
        Enemy tirador = en.Find(e => !e.dead && !e.o);
        if (tirador == null) return;
        for (int x = N * 2 / 3; x > N / 3; x--)
            for (int k = 0; k < 10; k++)
            {
                int z = N / 2 + (k % 2 == 0 ? k : -k);
                if (mp[z, x] != 0 || mp[z, x - 1] != 0) continue;
                var r = new GameObject("NidoMG42").transform; r.SetParent(dynRoot, false);
                r.position = new Vector3(x + .5f, 0, z + .5f); r.rotation = Quaternion.Euler(0, 270, 0);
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
        if (e.dead) { Say("Nido de MG42 silenciado"); nido = null; return; }

        float ang = 270 + Mathf.Sin(Time.time * .6f) * 50;
        e.x = nido.p.x; e.z = nido.p.y; e.yd = ang;
        e.g.position = new Vector3(e.x, 0, e.z); e.g.rotation = Quaternion.Euler(0, ang, 0);
        nido.raiz.rotation = Quaternion.Euler(0, ang, 0);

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
        Vector3 boca = new Vector3(nido.p.x, 1.1f, nido.p.y) + dir * .9f;
        float alcance = .5f;
        while (alcance < 24)
        {
            Vector3 q = boca + dir * alcance;
            if (q.x < 1 || q.z < 1 || q.x >= N - 1 || q.z >= N - 1 || mp[(int)q.z, (int)q.x] == 1) break;
            alcance += .5f;
        }
        ps.Emit(new ParticleSystem.EmitParams { position = boca, velocity = dir * 35, startColor = new Color(1f, .75f, .2f), startSize = .1f, startLifetime = alcance / 35 }, 1);
        Sfx3D(boca, .05f, 1300);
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
            obus = new Vector3(Mathf.Clamp(Px + 3 + Mathf.Cos(a) * r, 1.5f, N - 2), .2f, Mathf.Clamp(Pz + Mathf.Sin(a) * r, 1.5f, N - 2));
            obusEnVuelo = true; impactoT = 1.4f; Tono(1250, .5f, .25f); Tono(900, 1.2f, .2f);
            if (!obusAvisado) { obusAvisado = true; Say("¡Obuses! Agáchate cuando silben"); }
            return;
        }
        Burst(obus, new Color(.6f, .55f, .45f, .5f), 1, .4f, .12f, .3f);   // marca dónde va a caer
        impactoT -= dt; if (impactoT > 0) return;
        obusEnVuelo = false; obusT = RF(2, 5);
        Burst(obus, new Color(1f, .6f, .15f), 50, 6f, .45f, .4f); Burst(obus, new Color(.3f, .26f, .2f, .6f), 40, 2.5f, .7f, 1.4f);
        Sfx3D(obus, .8f, 250); Sfx(.8f, .35f, 120); boomT = .15f; boomPos = obus + Vector3.up;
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