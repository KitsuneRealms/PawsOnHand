using System.Collections.Generic;
using UnityEngine;

// A second hand must move across the projected animal. A stationary hover,
// entering the camera frame, or moving both hands together is not a stroke.
public sealed class KotekRozpoznawanieGlaskania
{
    private struct Sample { public double time; public Vector2 relative; }
    private readonly Queue<Sample> samples = new Queue<Sample>();
    private double lastTime = -1, lastStroke = -100;
    public bool NadKotkiem { get; private set; }
    public float Droga { get; private set; }

    public void Reset() { lastStroke = -100; UtrataKontaktu(); }
    public void UtrataKontaktu()
    {
        samples.Clear(); lastTime = -1; NadKotkiem = false; Droga = 0;
    }

    public bool Przetworz(Vector3[] support, Vector3[] second, Rect catRegion,
        float aspect, double time, bool eligible, float cooldown = 3.5f)
    {
        if (!eligible || support == null || second == null || support.Length != 21 || second.Length != 21)
        { UtrataKontaktu(); return false; }
        if (lastTime >= 0 && time <= lastTime) return false;
        if (lastTime >= 0 && time - lastTime > .25) UtrataKontaktu();
        lastTime = time;
        Vector2 palm = (XY(support[0], aspect) + XY(support[5], aspect) + XY(support[9], aspect)
            + XY(support[13], aspect) + XY(support[17], aspect)) / 5f;
        float size = Vector2.Distance(XY(support[0], aspect), XY(support[9], aspect));
        if (size < .025f) { UtrataKontaktu(); return false; }

        int extended = 0;
        for (int mcp = 5; mcp <= 17; mcp += 4)
        {
            Vector3 wrist = Scale(second[0], aspect), joint = Scale(second[mcp + 1], aspect);
            Vector3 tip = Scale(second[mcp + 3], aspect), root = Scale(second[mcp], aspect);
            if (Vector3.Dot((joint - root).normalized, (tip - joint).normalized) > .3f
                && Vector3.Distance(wrist, tip) > Vector3.Distance(wrist, joint) * 1.03f) extended++;
        }
        Vector2 probe = (XY(second[8], aspect) + XY(second[12], aspect) + XY(second[16], aspect)) / 3f;
        Rect region = Rect.MinMaxRect(catRegion.xMin * aspect, catRegion.yMin,
            catRegion.xMax * aspect, catRegion.yMax);
        float margin = size * .12f;
        region.xMin -= margin; region.xMax += margin; region.yMin -= margin; region.yMax += margin;
        NadKotkiem = extended >= 2 && (region.Contains(probe)
            || region.Contains(XY(second[8], aspect)) || region.Contains(XY(second[12], aspect)));
        if (!NadKotkiem) { samples.Clear(); Droga = 0; return false; }

        Vector2 along = (XY(support[9], aspect) - XY(support[0], aspect)).normalized;
        Vector2 across = new Vector2(-along.y, along.x);
        Vector2 delta = (probe - palm) / size;
        Vector2 relative = new Vector2(Vector2.Dot(delta, across), Vector2.Dot(delta, along));
        // Palm-local coordinates reject common translation, rotation and scale.
        if (samples.Count > 0 && Vector2.Distance(samples.Peek().relative, relative) > 2.2f)
            samples.Clear();
        samples.Enqueue(new Sample { time = time, relative = relative });
        while (samples.Count > 1 && time - samples.Peek().time > .8) samples.Dequeue();
        Sample first = samples.Peek();
        Droga = Vector2.Distance(first.relative, relative);
        if (samples.Count >= 4 && time - first.time >= .15 && Droga >= .35f && time - lastStroke >= cooldown)
        {
            lastStroke = time;
            samples.Clear();
            return true;
        }
        return false;
    }

    private static Vector2 XY(Vector3 p, float aspect) => new Vector2(p.x * aspect, p.y);
    private static Vector3 Scale(Vector3 p, float aspect) => new Vector3(p.x * aspect, p.y, p.z * aspect);
}
