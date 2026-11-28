using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animation), typeof(AudioSource))]
public sealed class KotekAnimacje : MonoBehaviour
{
    [SerializeField] private AnimationClip idle;
    [SerializeField] private AnimationClip jump;
    [SerializeField] private AnimationClip sitMeow;
    [SerializeField] private AudioClip[] meows = new AudioClip[0];

    private const float MeowCue = 1.25f;
    private const float BlendSeconds = 0.10f;
    private const float SeatedLeadIn = 21f / 24f;

    private Animation player;
    private AudioSource voice;
    private AnimationState idleState;
    private AnimationState jumpState;
    private AnimationState sitState;
    private AnimationState current;
    private bool cueReached;
    private bool returnAfterPetting;
    private int nextMeowIndex;

    public bool CzyGlaskany => returnAfterPetting;
    public bool CzySkacze => current != null && current == jumpState;

    // The prefab builder assigns the clips before the scene starts.
    public void Configure(AnimationClip idle, AnimationClip jump, AnimationClip sitMeow, params AudioClip[] meows)
    {
        this.idle = idle;
        this.jump = jump;
        this.sitMeow = sitMeow;
        this.meows = meows ?? new AudioClip[0];
        nextMeowIndex = 0;
        if (Application.isPlaying && player != null)
            BindClips();
    }

    private void Awake()
    {
        player = GetComponent<Animation>();
        voice = GetComponent<AudioSource>();
        player.playAutomatically = false;
        player.cullingType = AnimationCullingType.AlwaysAnimate;
        voice.playOnAwake = false;
        voice.loop = false;
        BindClips();
    }

    private void BindClips()
    {
        player.Stop();
        voice.Stop();
        current = null;
        cueReached = false;
        returnAfterPetting = false;
        idleState = Bind("Idle", idle, WrapMode.Loop);
        jumpState = Bind("Jump", jump, WrapMode.ClampForever);
        sitState = Bind("SitMeow", sitMeow, WrapMode.ClampForever);
        if (isActiveAndEnabled)
            Odpoczywaj();
    }

    private AnimationState Bind(string key, AnimationClip clip, WrapMode wrap)
    {
        if (clip == null)
            clip = player.GetClip(key);
        if (clip == null || !clip.legacy)
        {
            Debug.LogError($"KotekAnimacje: przypisz klip {key} zaimportowany w trybie Legacy.", this);
            return null;
        }
        if (player.GetClip(key) != clip)
            player.AddClip(clip, key);
        AnimationState state = player[key];
        state.wrapMode = wrap;
        return state;
    }

    [ContextMenu("Test / Odpoczywaj")]
    public void Odpoczywaj() => Play(idleState);

    [ContextMenu("Test / Skocz")]
    public void Skocz() => Play(jumpState);

    [ContextMenu("Test / Usiądź i miaucz")]
    public void UsiadzIMiaucz()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || sitState == null)
            return;
        // This manual command deliberately keeps the final seated pose.
        returnAfterPetting = false;
        if (current == sitState && current.time >= current.length)
        {
            // Replay the seated portion without snapping back to standing.
            voice.Stop();
            cueReached = false;
            current.time = SeatedLeadIn;
            return;
        }
        Play(sitState);
    }

    // A rejected stroke is not queued and does not consume a meow.
    public bool Poglaszcz()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || sitState == null
            || CzySkacze || CzyGlaskany)
            return false;

        Play(sitState, true);
        returnAfterPetting = true;
        return true;
    }

    private void Play(AnimationState next, bool restart = false)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || next == null || (next == current && !restart))
            return;

        voice.Stop();
        cueReached = false;
        returnAfterPetting = false;
        next.time = 0f;
        if (current == null || current == next)
            player.Play(next.name, PlayMode.StopAll);
        else
            player.CrossFade(next.name, BlendSeconds, PlayMode.StopAll);
        current = next;
    }

    private void LateUpdate()
    {
        if (current == null)
            return;
        if (current == jumpState && current.time >= current.length)
        {
            Odpoczywaj();
            return;
        }
        if (current != sitState)
            return;

        if (!cueReached && current.time >= MeowCue)
        {
            cueReached = true;
            StartMeow(current.time - MeowCue);
        }

        // Check this on every seated frame, including frames after the audio cue
        // and responses with no assigned audio. Never cut off a playing meow.
        if (returnAfterPetting && current.time >= current.length && !voice.isPlaying)
            Odpoczywaj();
    }

    private void StartMeow(float elapsed)
    {
        if (meows == null || meows.Length == 0)
            return;

        // Advance only when a meow starts, so interrupted gestures do not skip a sound.
        for (int offset = 0; offset < meows.Length; offset++)
        {
            int index = (nextMeowIndex + offset) % meows.Length;
            AudioClip meow = meows[index];
            if (meow == null || elapsed >= meow.length)
                continue;
            voice.clip = meow;
            voice.timeSamples = Mathf.Clamp(Mathf.RoundToInt(elapsed * meow.frequency), 0, meow.samples - 1);
            voice.Play();
            nextMeowIndex = (index + 1) % meows.Length;
            break;
        }
    }

    private void OnEnable()
    {
        if (current == null)
            Odpoczywaj();
    }

    private void OnDisable()
    {
        if (player != null)
            player.Stop();
        if (voice != null)
            voice.Stop();
        current = null;
        cueReached = false;
        returnAfterPetting = false;
    }
}
