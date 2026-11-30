using UnityEngine;

public sealed class DebugObjectSwitch : MonoBehaviour
{
    [SerializeField] private GameObject target;
    public GameObject Target => target;
    public void Toggle() => SetActive(!target.activeSelf);
    public void SetActive(bool active)
    {
        if (target == null) return;
        target.SetActive(active);
        Debug.Log($"[DebugSettings] {target.name} active={active}.");
    }
}
