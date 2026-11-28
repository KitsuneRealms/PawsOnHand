using System.Collections.Generic;
using UnityEngine;

// Uses image-space landmarks. No scene or animation state is mutated here.
public sealed class KotekRozpoznawanieGestow
{
    public enum Reakcja { Brak, Skok, Zamkniecie, Otwarcie }
    private struct Probka { public double czas; public Vector2 srodek; public float rozmiar; }
    private readonly Queue<Probka> ruch = new Queue<Probka>();
    private double ostatniCzas = -1, kandydatOd = -1, ostatniSkok = -100;
    private int kandydat, liczbaKlatek;
    public bool Zamknieta { get; private set; }
    public int ZgietePalce { get; private set; }
    public int ProstePalce { get; private set; }
    public float PredkoscWGore { get; private set; }
    public float DrogaWGore { get; private set; }

    public void Reset()
    {
        Zamknieta = false;
        ostatniSkok = -100;
        UtrataDloni();
    }

    public void UtrataDloni()
    {
        ruch.Clear();
        ostatniCzas = -1;
        kandydat = 0;
        kandydatOd = -1;
        liczbaKlatek = 0;
        PredkoscWGore = DrogaWGore = 0;
        ZgietePalce = ProstePalce = 0;
    }

    public Reakcja Przetworz(Vector3[] punkty, Vector2 srodek, float proporcje, double czas,
        float progPredkosci = 2.4f, float progDrogi = .45f, float przerwaSkoku = 1.8f)
    {
        if (punkty == null || punkty.Length < 21) { UtrataDloni(); return Reakcja.Brak; }
        if (ostatniCzas >= 0 && czas <= ostatniCzas) return Reakcja.Brak;
        if (ostatniCzas >= 0 && czas - ostatniCzas > .25) UtrataDloni();
        ostatniCzas = czas;
        ZgietePalce = ProstePalce = 0;
        Vector3 nadgarstek = Skala(punkty[0], proporcje);
        for (int mcp = 5; mcp <= 17; mcp += 4)
        {
            Vector3 baza = Skala(punkty[mcp], proporcje);
            Vector3 staw = Skala(punkty[mcp + 1], proporcje);
            Vector3 czubek = Skala(punkty[mcp + 3], proporcje);
            float kierunek = Vector3.Dot((staw - baza).normalized, (czubek - staw).normalized);
            float zasieg = Vector3.Distance(nadgarstek, czubek) / Mathf.Max(.0001f, Vector3.Distance(nadgarstek, staw));
            if (kierunek < .35f || zasieg < 1.02f) ZgietePalce++;
            if (kierunek > .55f && zasieg > 1.12f) ProstePalce++;
        }

        int stan = ZgietePalce >= 3 ? -1 : ProstePalce >= 3 ? 1 : 0;
        if (stan != kandydat) { kandydat = stan; kandydatOd = czas; liczbaKlatek = 1; }
        else liczbaKlatek++;
        if (stan != 0 && liczbaKlatek >= 3 && czas - kandydatOd >= .10)
        {
            if (stan == -1 && !Zamknieta)
            {
                Zamknieta = true;
                ruch.Clear();
                return Reakcja.Zamkniecie;
            }
            if (stan == 1 && Zamknieta)
            {
                Zamknieta = false;
                ruch.Clear();
                return Reakcja.Otwarcie;
            }
        }

        if (Zamknieta || stan != 1)
        {
            ruch.Clear();
            PredkoscWGore = DrogaWGore = 0;
            return Reakcja.Brak;
        }
        float rozmiar = Vector3.Distance(nadgarstek, Skala(punkty[9], proporcje));
        if (rozmiar < .025f) { ruch.Clear(); return Reakcja.Brak; }
        Vector2 pozycja = new Vector2(srodek.x * proporcje, srodek.y);
        // Discontinuous detection must not turn reacquiring a hand into a jump.
        if (ruch.Count > 0 && Vector2.Distance(ruch.Peek().srodek, pozycja) > rozmiar * 2.5f)
            ruch.Clear();
        ruch.Enqueue(new Probka { czas = czas, srodek = pozycja, rozmiar = rozmiar });
        while (ruch.Count > 1 && czas - ruch.Peek().czas > .22) ruch.Dequeue();
        Probka start = ruch.Peek();
        double dt = czas - start.czas;
        float przesuniecie = start.srodek.y - pozycja.y;
        DrogaWGore = przesuniecie / Mathf.Max(.025f, (rozmiar + start.rozmiar) * .5f);
        PredkoscWGore = dt > 0 ? DrogaWGore / (float)dt : 0;
        if (ruch.Count >= 3 && dt >= .06 && przesuniecie >= .035f && DrogaWGore >= progDrogi &&
            PredkoscWGore >= progPredkosci && czas - ostatniSkok >= przerwaSkoku)
        {
            ostatniSkok = czas;
            ruch.Clear();
            return Reakcja.Skok;
        }
        return Reakcja.Brak;
    }

    private static Vector3 Skala(Vector3 p, float proporcje) => new Vector3(p.x * proporcje, p.y, p.z * proporcje);
}
