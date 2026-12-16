using UnityEngine;

/// <summary>One clock for all shield layers. Each phase runs in its own normalized time.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class ShieldBlockout : MonoBehaviour
{
    [Header("Appearance")]
    [Tooltip("Show rotating triangles on the orb. Explosion shards are always independent.")]
    public bool showOrbFacets;

    [Header("Timing in seconds")]
    [Min(.01f), Tooltip("Anticipation, star flash and expanding shell.")]
    public float startDuration = .40f;
    [Min(0), Tooltip("Time at full size before the overload begins.")]
    public float circleDuration = 1.50f;
    [Min(.01f), Tooltip("Overload, shatter and fadeout.")]
    public float explosionDuration = .65f;
    [Min(0)] public float startDelay = .50f;
    public bool loop = true;
    [Min(0)] public float loopGap = .25f;

    [Header("Layers")]
    [SerializeField] MeshRenderer mainShield;
    [SerializeField] MeshRenderer secondaryShield;
    [SerializeField] MeshRenderer groundLight;
    [SerializeField] ParticleSystem flash;
    [SerializeField] ParticleSystem glints;
    [SerializeField] ParticleSystem sparks;
    [SerializeField] ParticleSystem shards;

    public float CircleStart => startDelay + startDuration;
    public float ExplosionStart => CircleStart + circleDuration;
    public float Duration => ExplosionStart + explosionDuration;
    public float Cycle => Duration + loopGap;
    public float TimeInCycle { get; private set; }
    public bool Playing { get; set; }

    static readonly int Pose = Shader.PropertyToID("_Pose");
    static readonly int Gain = Shader.PropertyToID("_Gain");
    readonly ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[32];
    MaterialPropertyBlock properties;

    void OnEnable()
    {
        if (Application.IsPlaying(gameObject)) Restart();
        else Sample(CircleStart + .32f * circleDuration);
    }

    void OnDisable()
    {
        Playing = false;
        Sample(0);
    }

    void OnValidate()
    {
        startDuration = Mathf.Max(.01f, startDuration);
        circleDuration = Mathf.Max(0, circleDuration);
        explosionDuration = Mathf.Max(.01f, explosionDuration);
        startDelay = Mathf.Max(0, startDelay);
        loopGap = Mathf.Max(0, loopGap);
    }

    [ContextMenu("Replay")]
    public void Restart()
    {
        Sample(0);
        Playing = true;
    }

    void Update()
    {
        if (Application.IsPlaying(gameObject) && Playing) Advance(Time.deltaTime);
    }

    public void Advance(float delta)
    {
        float next = TimeInCycle + delta;
        if (loop) next %= Cycle;
        else if (next >= Duration) { next = Duration; Playing = false; }
        Sample(next);
    }

    static float Ease(float from, float to, float t) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));

    void Shell(MeshRenderer layer, float radius, float light, float spin, float charge)
    {
        if (!layer) return;
        properties.Clear();
        properties.SetVector(Pose, new Vector4(radius, light, spin, charge));
        layer.SetPropertyBlock(properties);
    }

    // Absolute sampling makes scrubbing, replay and changes to the timings deterministic.
    public void Sample(float seconds)
    {
        TimeInCycle = Mathf.Clamp(seconds, 0, Cycle);
        if (!mainShield || !secondaryShield || !groundLight || !flash || !glints || !sparks || !shards) return;
        properties ??= new MaterialPropertyBlock();

        float start = Mathf.Clamp01((TimeInCycle - startDelay) / startDuration);
        float hold = Mathf.Clamp01((TimeInCycle - CircleStart) / Mathf.Max(.001f, circleDuration));
        float end = Mathf.Clamp01((TimeInCycle - ExplosionStart) / explosionDuration);
        float charge = Ease(0, .09f, end) * (1 - Ease(.16f, .23f, end));
        float scatter = Ease(.17f, .32f, end);
        float flashLight = Ease(0, .06f, start) * (1 - Ease(.20f, .49f, start));
        float shell = Ease(.13f, .83f, start) * (1 - Ease(.005f, .32f, end));
        float plates = Ease(.02f, .18f, start) * (1 - Ease(.18f, .58f, end));
        float turn = -1.9f * (1 - start) * (1 - start) + 1.85f * hold + .42f * end;
        float radius = .07f + .93f * (1 - Mathf.Pow(1-start, 4)) - .09f * charge + .18f * scatter;
        float pulse = .994f + .008f * Mathf.Sin(hold * Mathf.PI * 3);
        float shellRadius = pulse * Ease(.13f, .68f, start) + .12f * scatter;
        float shellLight = shell * (1 - .35f * charge);
        if (!showOrbFacets)
        {
            // Let the smooth rim carry the cast, compression and afterglow.
            shellRadius = pulse * radius;
            shellLight = Ease(.035f, .68f, start) * (1 + .85f * charge)
                         * (1 - Ease(.14f, .52f, end));
        }
        Shell(mainShield, shellRadius, shellLight, 0, 0);
        Shell(secondaryShield, radius * 1.035f, showOrbFacets ? plates : 0, turn,
              .72f * (1 - Ease(.12f, .52f, start)) + .78f * charge);

        properties.Clear();
        properties.SetFloat(Gain, .082f * Ease(.02f, .75f, start) * (1 - Ease(.2f, 1, end))
            + .24f * charge + .07f * flashLight);
        groundLight.SetPropertyBlock(properties);

        Put(0, Vector3.zero, 2.95f * Mathf.Sqrt(flashLight), 0, flashLight);
        Submit(flash, flashLight > .001f ? 1 : 0);
        Glints(start, hold, end, flashLight);
        Sparks(start, hold, end);
        Shatter(end);
    }

    void Submit(ParticleSystem system, int count)
    {
        if (!system.gameObject.activeInHierarchy) return;
        if (count == 0 && system.isStopped) return;
        // Unity ignores particle writes until a stopped system has been initialized.
        // Pause after Play so the phase clock alone controls particle age and position.
        if (system.isStopped && count > 0)
        {
            system.Play(false);
            system.Pause(false);
        }
        system.SetParticles(buffer, count);
    }

    void Put(int index, Vector3 position, float size, float rotation, float opacity)
    {
        buffer[index] = new ParticleSystem.Particle
        {
            position = position, startSize = size, rotation = rotation,
            startLifetime = 1, remainingLifetime = 1, randomSeed = (uint)index + 1,
            startColor = new Color(1, 1, 1, Mathf.Clamp01(opacity))
        };
    }

    void Glints(float start, float hold, float end, float flashLight)
    {
        int count = 0;
        // Stack the provided filled circle at the centre of the cast flash.
        if (flashLight > .001f)
            for (int i = 0; i < 5; ++i)
                Put(count++, Vector3.zero, (.47f + i * .112f) * flashLight, 0, flashLight);
        float visibility = Ease(.14f, .43f, start) * (1 - Ease(.01f, .78f, end));
        for (int i = 0; i < 6 && visibility > 0; ++i)
        {
            float angle = i * 2.4f + .85f * start + 2.2f * hold + .4f * end;
            float wave = .5f + .5f * Mathf.Sin(i * 4.3f + hold * 8 + start * 2);
            Vector3 p = new Vector3(Mathf.Cos(angle), .53f * Mathf.Sin(i * 3.8f + hold * 3), Mathf.Sin(angle));
            float power = visibility * (.037f + .10f * (1 - start) + .05f * end) * wave;
            Put(count++, p.normalized * 1.04f, .67f + .62f * wave, 0, power);
        }
        Submit(glints, count);
    }

    void Sparks(float start, float hold, float end)
    {
        float strength = Ease(.15f, .55f, start) * (1 - Ease(.15f, .71f, end));
        int count = 0;
        for (int i = 0; i < 23 && strength > 0; ++i)
        {
            float t = Mathf.Repeat(i * .618f + .38f * start + 1.1f * hold + .62f * end, 1);
            float a = i * 1.87f + t * 1.1f;
            float y = 1.8f * t - .9f;
            float r = Mathf.Sqrt(1-y*y) * (.82f + .26f * Mathf.Sin(i * 8)) + .6f * end;
            Vector3 p = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            float twinkle = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 3);
            Put(count++, p, .007f + .017f * twinkle, i * 41, strength * twinkle);
        }
        Submit(sparks, count);
    }

    void Shatter(float end)
    {
        int count = 0;
        for (int i = 0; i < 18; ++i)
        {
            float seed = Mathf.Repeat(i * .618034f, 1);
            float t = Mathf.InverseLerp(.172f + .04f * seed, .55f + .35f * seed, end);
            if (t <= 0 || t >= 1) continue;
            float y = (i + .5f) / 9 - 1;
            float a = i * 2.4f + .48f;
            float r = Mathf.Sqrt(1-y*y);
            Vector3 dir = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            float travel = (1 - Mathf.Pow(1-t, 5)) * (.38f + .46f * seed);
            Vector3 p = dir * (.91f + travel) + Vector3.down * (.22f * t * t);
            p.y = Mathf.Max(-1.02f, p.y);
            float fade = 1 - Ease(.08f, 1, t);
            Put(count++, p, (.25f + .38f * seed) * fade, 0,
                Ease(0, .05f, t) * fade);
            buffer[count - 1].rotation3D = new Vector3(
                45 * Mathf.Sin(i + 3 * t), 39 * Mathf.Cos(i * 2 + t), i * 71 + (seed - .5f) * 245 * t);
        }
        Submit(shards, count);
    }
}
