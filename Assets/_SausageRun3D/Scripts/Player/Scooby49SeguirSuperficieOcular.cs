using UnityEngine;

/// <summary>
/// Follows an empty calibration anchor attached to the actual animated Head bone.
/// This script ONLY changes the camera's world position. Existing mouse pitch,
/// camera orientation, player rotation, physics, crouch, and WASD are untouched.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(32050)]
public sealed class Scooby49SeguirSuperficieOcular : MonoBehaviour
{
    [Tooltip("Empty transform on the actual head bone, computed by step 49.")]
    public Transform ancoraOcular;

    [Tooltip("Optional movement controller; do not reposition the camera while the character is hidden/captured.")]
    public MonoBehaviour controladorMovimento;

    [Tooltip("Enable only when troubleshooting, to see the calibrated point in Scene view.")]
    public bool desenharReferencia;

    private void LateUpdate()
    {
        if (ancoraOcular == null) return;
        if (controladorMovimento != null && !controladorMovimento.isActiveAndEnabled) return;
        // No rotation assignment: the existing vertical controller (41) and
        // the main movement controller retain ownership of look direction.
        transform.position = ancoraOcular.position;
    }

    private void OnDrawGizmosSelected()
    {
        if (!desenharReferencia || ancoraOcular == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(ancoraOcular.position, 0.02f);
        Gizmos.DrawLine(transform.position, ancoraOcular.position);
    }
}
