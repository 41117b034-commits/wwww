using UnityEngine;

// Keep the feet fixed while the camera, tracked hands and collision capsule lower together.
internal sealed class ChapterPlayerCrouch
{
    readonly CharacterController motor;
    readonly Vector3 standingCenter;
    readonly float standingHeight, travel;
    bool toggled;
    public float Drop { get; private set; }
    public bool Lowered => Drop > .02f;

    public ChapterPlayerCrouch(CharacterController controller)
    {
        motor = controller;
        standingHeight = motor.height;
        standingCenter = motor.center;
        travel = Mathf.Clamp(standingHeight - 2 * motor.radius, 0, .58f);
    }

    public void Tick(bool available, bool togglePressed, bool held)
    {
        if (!available) toggled = false;
        else if (togglePressed) toggled = !toggled;
        float next = Mathf.MoveTowards(Drop, available && (toggled || held) ? travel : 0, 2.9f * Time.deltaTime);
        if (Mathf.Approximately(next, Drop) || !motor.enabled) return;
        if (next < Drop)
        {
            Vector3 top = motor.transform.TransformPoint(motor.center + Vector3.up * (motor.height * .5f - motor.radius));
            if (Physics.SphereCast(top, motor.radius * .95f, Vector3.up, out _, Drop - next + motor.skinWidth,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
        }
        Drop = next;
        motor.height = standingHeight - Drop;
        motor.center = standingCenter - Vector3.up * (.5f * Drop);
    }
}
