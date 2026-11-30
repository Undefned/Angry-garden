using UnityEngine;


[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class GrabTestObject : MonoBehaviour
{
    private void Reset()
    {
        var body = GetComponent<Rigidbody>();
        body.mass = 0.25f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        if (GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() == null)
            gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
    }
}
