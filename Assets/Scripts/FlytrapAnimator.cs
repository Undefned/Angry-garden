using UnityEngine;

/// <summary>
/// Plays the Flytrap animations that come from vr.blend (Flytrap_Chew, Flytrap_Sway_Chew).
/// The clips are copied to Resources/Animations by the editor importer (ModelAnimationExtractor),
/// so nothing has to be wired in the scene: the component adds a legacy Animation component to the
/// "vr" root at runtime and plays the clips on the Flytrap rig bones.
/// </summary>
public sealed class FlytrapAnimator : MonoBehaviour
{
    private Animation animation;
    private AnimationClip chewClip;
    private AnimationClip swayClip;
    private bool ready;

    public bool HasChew => chewClip != null;
    public bool HasSway => swayClip != null;
    public bool SwayOn { get; private set; }
    public string ChewClipName => chewClip != null ? chewClip.name : "-";
    public string SwayClipName => swayClip != null ? swayClip.name : "-";

    public void Init(Transform vrRoot)
    {
        if (vrRoot == null)
        {
            Debug.LogWarning("[Flytrap] Корень 'vr' не найден — анимации мухоловки недоступны.");
            return;
        }

        foreach (var clip in Resources.LoadAll<AnimationClip>("Animations"))
        {
            if (clip == null) continue;
            var lower = clip.name.ToLowerInvariant();
            if (lower.Contains("sway") && swayClip == null) swayClip = clip;
            else if (lower.Contains("chew") && chewClip == null) chewClip = clip;
        }

        if (chewClip == null && swayClip == null)
        {
            Debug.LogWarning("[Flytrap] Клипы не найдены в Resources/Animations. Переимпортируй vr.blend (ПКМ по модели → Reimport): редакторный скрипт ModelAnimationExtractor выложит Flytrap_Chew и Flytrap_Sway_Chew туда автоматически.");
            return;
        }

        animation = vrRoot.GetComponent<Animation>();
        if (animation == null) animation = vrRoot.gameObject.AddComponent<Animation>();
        animation.playAutomatically = false;
        animation.cullingType = AnimationCullingType.AlwaysAnimate;
        animation.wrapMode = WrapMode.Loop;

        if (chewClip != null)
        {
            chewClip.wrapMode = WrapMode.Once;
            animation.AddClip(chewClip, chewClip.name);
        }
        if (swayClip != null)
        {
            swayClip.wrapMode = WrapMode.Loop;
            animation.AddClip(swayClip, swayClip.name);
        }

        ready = true;
        Debug.Log($"[Flytrap] Анимации готовы: chew={(chewClip != null ? chewClip.name + " (" + chewClip.length.ToString("0.00") + " с)" : "нет")}, sway={(swayClip != null ? swayClip.name + " (" + swayClip.length.ToString("0.00") + " с)" : "нет")}, костей в клипе жевания={(chewClip != null ? chewClip.GetCurveBindingsCountSafe() : 0)}.");

        if (swayClip != null)
        {
            animation.Play(swayClip.name);
            SwayOn = true;
        }
    }

    /// <summary>Plays the chewing/bite animation once, then returns to the looping sway.</summary>
    public void PlayChew()
    {
        if (!ready || chewClip == null) return;
        if (swayClip != null)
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
        if (!ready || swayClip == null) return;
        SwayOn = on;
        if (on)
        {
            animation.wrapMode = WrapMode.Loop;
            animation.Play(swayClip.name);
        }
        else if (animation.IsPlaying(swayClip.name))
        {
            animation.Stop(swayClip.name);
        }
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
