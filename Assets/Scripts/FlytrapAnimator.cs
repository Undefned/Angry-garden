using UnityEngine;

/// <summary>
/// Plays the Flytrap animations that come from vr.blend.
/// Unity imports the Blender actions (Flytrap_Chew + Flytrap_Sway_Chew) as ONE take named "Scene":
/// 0..~2.6 s = chew/bite (jaw + tongue), ~2.6..10.4 s = gentle sway. The editor importer
/// (ModelAnimationExtractor) copies that clip to Resources/Animations as a legacy .anim asset, so
/// nothing has to be wired in the scene: this component adds a legacy Animation component to the
/// "vr" root at runtime.
/// - Idle: loops only the sway part (the clip wraps from the end straight back to swayStart).
/// - Feeding: restarts the clip from 0 so the flytrap visibly chews the caterpillar, then sways on.
/// If separate clips with "chew"/"sway" in the name exist, they are used instead.
/// </summary>
public sealed class FlytrapAnimator : MonoBehaviour
{
    [Tooltip("С какой секунды в общем клипе начинается покачивание (до неё — жевание).")]
    [SerializeField] private float combinedSwayStart = 2.6f;
    [Tooltip("Сколько секунд длится фаза жевания в общем клипе.")]
    [SerializeField] private float combinedChewDuration = 2.6f;

    private Animation animation;
    private AnimationClip chewClip;
    private AnimationClip swayClip;
    private bool combined;
    private bool chewing;
    private float chewUntil;
    private bool ready;

    public bool HasChew => chewClip != null;
    public bool HasSway => swayClip != null;
    public bool SwayOn { get; private set; }
    public string ChewClipName => chewClip != null ? chewClip.name : "-";
    public string SwayClipName => swayClip != null ? swayClip.name : "-";
    public float ClipLength => chewClip != null ? chewClip.length : 0f;

    public void Init(Transform vrRoot)
    {
        if (vrRoot == null)
        {
            Debug.LogWarning("[Flytrap] Корень 'vr' не найден — анимации мухоловки недоступны.");
            return;
        }

        AnimationClip first = null;
        var all = Resources.LoadAll<AnimationClip>("Animations");
        foreach (var clip in all)
        {
            if (clip == null || clip.length <= 0.01f) continue;
            if (first == null) first = clip;
            var lower = clip.name.ToLowerInvariant();
            if (lower.Contains("sway") && swayClip == null) swayClip = clip;
            else if (lower.Contains("chew") && chewClip == null) chewClip = clip;
        }

        if (chewClip == null && swayClip == null && first != null)
        {
            // Single combined take ("Scene"): chew first, sway after.
            chewClip = first;
            swayClip = first;
            combined = true;
        }
        if (chewClip == null && swayClip == null)
        {
            Debug.LogWarning("[Flytrap] Клипы не найдены в Resources/Animations. Переимпортируй vr.blend (ПКМ по модели → Reimport): редакторный скрипт ModelAnimationExtractor выложит клип мухоловки туда автоматически.");
            return;
        }

        animation = vrRoot.GetComponent<Animation>();
        if (animation == null) animation = vrRoot.gameObject.AddComponent<Animation>();
        animation.playAutomatically = false;
        animation.cullingType = AnimationCullingType.AlwaysAnimate;
        animation.wrapMode = WrapMode.Loop;

        if (chewClip != null && !combined)
        {
            chewClip.wrapMode = WrapMode.Once;
            animation.AddClip(chewClip, chewClip.name);
        }
        if (swayClip != null && !combined)
        {
            swayClip.wrapMode = WrapMode.Loop;
            animation.AddClip(swayClip, swayClip.name);
        }
        if (combined)
        {
            chewClip.wrapMode = WrapMode.Loop;
            animation.AddClip(chewClip, chewClip.name);
            if (combinedSwayStart >= chewClip.length - 0.05f) combinedSwayStart = Mathf.Max(0f, chewClip.length * 0.25f);
        }

        ready = true;
        Debug.Log($"[Flytrap] Анимации готовы: clip='{ChewClipName}' длина={ClipLength:0.00} с, режим={(combined ? "общий клип (жевание 0-" + combinedSwayStart.ToString("0.0") + " с, покачивание с " + combinedSwayStart.ToString("0.0") + " с)" : "раздельные клипы")}, кривых={chewClip.GetCurveBindingsCountSafe()}.");

        if (combined) StartAt(combinedSwayStart);
        else if (swayClip != null) animation.Play(swayClip.name);
        SwayOn = swayClip != null;
    }

    private void StartAt(float time)
    {
        if (!ready || chewClip == null) return;
        animation.Play(chewClip.name);
        var state = animation[chewClip.name];
        if (state != null)
        {
            state.time = Mathf.Clamp(time, 0f, Mathf.Max(0f, chewClip.length - 0.02f));
            state.speed = 1f;
        }
    }

    /// <summary>Plays the chewing/bite phase once, then returns to the swaying.</summary>
    public void PlayChew()
    {
        if (!ready || chewClip == null) return;
        if (combined)
        {
            StartAt(0f);
            chewing = true;
            chewUntil = Time.time + combinedChewDuration;
            SwayOn = true;
        }
        else if (swayClip != null)
        {
            animation.Play(chewClip.name);
            animation.PlayQueued(swayClip.name, QueueMode.CompleteOthers);
            SwayOn = true;
        }
        else
        {
            animation.Play(chewClip.name);
            SwayOn = false;
        }
        Debug.Log($"[Flytrap] Жевание: {chewClip.name}.");
    }

    public void SetSway(bool on)
    {
        if (!ready) return;
        if (!on)
        {
            SwayOn = false;
            chewing = false;
            if (animation != null) animation.Stop();
            return;
        }
        SwayOn = swayClip != null;
        if (combined) StartAt(combinedSwayStart);
        else if (swayClip != null)
        {
            animation.wrapMode = WrapMode.Loop;
            animation.Play(swayClip.name);
        }
    }

    private void Update()
    {
        if (!ready || !combined || animation == null || chewClip == null) return;
        if (chewing && Time.time >= chewUntil) chewing = false;
        if (chewing || !animation.IsPlaying(chewClip.name)) return;

        // The combined clip wraps from its end back to 0 (= the chew phase). In idle we skip the
        // chew and jump straight to the sway part, so the flytrap only chews when it is fed.
        var state = animation[chewClip.name];
        if (state == null) return;
        if (state.time > 0.02f && state.time < combinedSwayStart - 0.02f)
            state.time = combinedSwayStart;
    }
}

internal static class AnimationClipCompat
{
    // AnimationUtility is editor-only; at runtime there is no public API to count bindings, so the
    // count is reported only when the editor assembly is present.
    public static int GetCurveBindingsCountSafe(this AnimationClip clip)
    {
#if UNITY_EDITOR
        return clip != null ? UnityEditor.AnimationUtility.GetCurveBindings(clip).Length : 0;
#else
        return 0;
#endif
    }
}
