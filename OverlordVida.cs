#if OVERLORD_PARTE
using System.Collections.Generic;
using UnityEngine;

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
#endif // OVERLORD_PARTE
