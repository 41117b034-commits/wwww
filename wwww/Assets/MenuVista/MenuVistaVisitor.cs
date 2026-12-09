using UnityEngine;

/// <summary>Small head movements as the visitor watches the view ahead.</summary>
public sealed class MenuVistaVisitor : MonoBehaviour
{
    [SerializeField] private Transform head;
    private Quaternion restingRotation;
    private bool hasRestingPose;

    private void Awake()
    {
        if (!head)
        {
            enabled = false;
            return;
        }
        restingRotation = head.localRotation;
        hasRestingPose = true;
    }

    private void LateUpdate()
    {
        float time = Time.timeSinceLevelLoad;
        float yaw = 3f * Mathf.Sin(time * .46f);
        float pitch = 1.3f * Mathf.Sin(time * .78f);
        Quaternion glance = Quaternion.AngleAxis(yaw, transform.up) * Quaternion.AngleAxis(pitch, transform.right);
        head.rotation = glance * head.parent.rotation * restingRotation;
    }

    private void OnDisable()
    {
        if (head && hasRestingPose) head.localRotation = restingRotation;
    }
}
