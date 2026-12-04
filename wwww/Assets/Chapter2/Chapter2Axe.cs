using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR;

public sealed class Chapter2Axe : MonoBehaviour
{
    public Transform bladeTip;
    public Material cutWood;
    public bool IsSwinging { get; private set; }
    public int Impacts { get; private set; }
    public float LastContactError { get; private set; }
    Transform scar;
    ParticleSystem chips;
    Transform homeParent;
    Vector3 homePosition;
    Quaternion homeRotation;
    Chapter2AxeVisuals visuals;
    public static readonly Vector3 GripFromTip = new Vector3(.245f, -.47f, 0);
    static readonly Quaternion GripRotation = Quaternion.Euler(0, 90, 0);
    Vector3 localGrip;
    HandStroke leftStroke, rightStroke;
    bool heldLeft;
    float nextMotionHit;
    [Header("斧頭與手部外觀")]
    public bool addImprovedVisuals = true;
    void Awake()
    {
        homeParent = transform.parent; homePosition = transform.localPosition; homeRotation = transform.localRotation;
        localGrip = transform.InverseTransformPoint(bladeTip.position) + GripFromTip;
        visuals = GetComponent<Chapter2AxeVisuals>();
        if (addImprovedVisuals && !visuals) visuals = gameObject.AddComponent<Chapter2AxeVisuals>();
    }
    // Read the virtual tip in tracking space, before locomotion or snap turns.
    struct HandStroke
    {
        Vector3 lastTip, lastRelative, travel;
        float lastTime, returnDistance;
        bool sampled, returning;
        int strokeAxis;
        public float Travel => Mathf.Max(travel.x, Mathf.Max(travel.y, travel.z));

        public bool Sample(Pose pose, Vector3 head, bool left, float now)
        {
            Vector3 tip = pose.position - pose.rotation * GripRotation * GripFromTip;
            Vector3 relative = tip - head;
            Vector3 step = tip - lastTip, relativeStep = relative - lastRelative;
            float dt = now - lastTime;
            bool gap = !sampled || dt <= 0 || dt > .45f || step.sqrMagnitude > .65f * .65f;
            sampled = true; lastTip = tip; lastRelative = relative; lastTime = now;
            if (gap) { travel = Vector3.zero; returning = false; return false; }

            // Count the part the hand moved independently of the head.
            for (int i = 0; i < 3; i++)
            {
                float d = step[i], r = relativeStep[i];
                step[i] = d * r > 0 ? Mathf.Sign(d) * Mathf.Min(Mathf.Abs(d), Mathf.Abs(r)) : 0;
            }
            step.x *= left ? 1 : -1;
            step.y = -step.y;
            if (returning)
            {
                returnDistance = Mathf.Max(0, returnDistance - step[strokeAxis]);
                if (returnDistance >= .09f) returning = false;
                return false;
            }
            for (int i = 0; i < 3; i++)
            {
                float distance = step[i];
                if (distance >= 0 && distance < .18f * dt) distance = -.22f * dt;
                travel[i] = Mathf.Max(0, travel[i] + distance);
            }
            if (Travel < .15f) return false;
            // A return along the stroke axis re-arms this hand for the next swing.
            strokeAxis = travel.x >= travel.y && travel.x >= travel.z ? 0 : (travel.y >= travel.z ? 1 : 2);
            travel = Vector3.zero; returning = true; returnDistance = 0;
            return true;
        }
    }
    public bool TrackHands(Chapter2Player player)
    {
        float now = Time.unscaledTime;
        Vector3 head = player.view.transform.localPosition;
        bool left = player.TryGetHandPose(XRNode.LeftHand, out Pose l);
        bool right = player.TryGetHandPose(XRNode.RightHand, out Pose r);
        if (!left) leftStroke = default;
        if (!right) rightStroke = default;
        if (!left && !right) return false;
        bool hitLeft = left && leftStroke.Sample(l, head, true, now);
        bool hitRight = right && rightStroke.Sample(r, head, false, now);
        if (!right || !left) heldLeft = left;
        else if (hitLeft != hitRight) heldLeft = hitLeft;
        else if (Mathf.Abs(leftStroke.Travel - rightStroke.Travel) > .04f) heldLeft = leftStroke.Travel > rightStroke.Travel;

        Pose hand = heldLeft ? l : r;
        if (transform.parent != player.transform) transform.SetParent(player.transform, false);
        Quaternion rotation = hand.rotation * GripRotation;
        transform.SetLocalPositionAndRotation(hand.position - rotation * Vector3.Scale(localGrip, transform.localScale), rotation);
        if (visuals) visuals.SetHeldLeft(heldLeft);
        if ((!hitLeft && !hitRight) || now < nextMotionHit) return false;
        nextMotionHit = now + .23f;
        return true;
    }
    public void RestoreDesktopGrip()
    {
        if (transform.parent == homeParent) return;
        transform.SetParent(homeParent, false);
        transform.SetLocalPositionAndRotation(homePosition, homeRotation);
        if (visuals) visuals.SetHeldLeft(false);
        leftStroke = rightStroke = default;
        nextMotionHit = 0; heldLeft = false;
    }
    void OnDisable()
    {
        if (homeParent) RestoreDesktopGrip();
    }
    public void TrackedImpact(RaycastHit contact)
    {
        Impacts++;
        ShowImpact(contact);
    }
    public IEnumerator Swing(RaycastHit contact, Action impact)
    {
        IsSwinging = true;
        Vector3 start = transform.position;
        Quaternion startRotation = transform.rotation;
        Vector3 raised = start + transform.parent.up * .25f + transform.parent.right * .12f - transform.parent.forward * .13f;
        Quaternion raisedRotation = startRotation * Quaternion.Euler(-28, 0, -28);
        // The forged edge points along local -X. Its tip lands on the real trunk mesh.
        Quaternion hitRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, -contact.normal), Vector3.up);
        Vector3 localTip = transform.InverseTransformPoint(bladeTip.position);
        Vector3 hitPosition = contact.point - hitRotation * Vector3.Scale(localTip, transform.lossyScale);
        for (float t = 0; t < 1; t += Time.deltaTime / .22f) { transform.SetPositionAndRotation(Vector3.Lerp(start, raised, t), Quaternion.Slerp(startRotation, raisedRotation, t)); yield return null; }
        for (float t = 0; t < 1; t += Time.deltaTime / .20f) { float u = t * t; transform.SetPositionAndRotation(Vector3.Lerp(raised, hitPosition, u), Quaternion.Slerp(raisedRotation, hitRotation, u)); yield return null; }
        transform.SetPositionAndRotation(hitPosition, hitRotation); LastContactError = Vector3.Distance(bladeTip.position, contact.point); Impacts++;
        ShowImpact(contact); impact?.Invoke();
        yield return new WaitForSeconds(.1f);
        for (float t = 0; t < 1; t += Time.deltaTime / .28f)
        {
            transform.position = Vector3.Lerp(hitPosition, transform.parent.TransformPoint(homePosition), Mathf.SmoothStep(0, 1, t));
            transform.rotation = Quaternion.Slerp(hitRotation, transform.parent.rotation * homeRotation, t); yield return null;
        }
        transform.localPosition = homePosition; transform.localRotation = homeRotation; IsSwinging = false;
    }
    void ShowImpact(RaycastHit hit)
    {
        if (!scar)
        {
            scar = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; scar.name = "Fresh axe notch"; Destroy(scar.GetComponent<Collider>());
            scar.GetComponent<Renderer>().sharedMaterial = cutWood;
            var debris = new GameObject("Flying wood chips"); chips = debris.AddComponent<ParticleSystem>();
            var main = chips.main; main.playOnAwake = false; main.loop = false; main.startLifetime = .5f; main.startSpeed = 1.8f; main.startSize = .035f; main.gravityModifier = 1; main.maxParticles = 80; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = chips.emission; emission.enabled = false; var shape = chips.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 40; shape.radius = .07f;
            var renderer = chips.GetComponent<ParticleSystemRenderer>(); renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = scar.GetComponent<MeshFilter>().sharedMesh; renderer.sharedMaterial = cutWood;
        }
        scar.SetParent(hit.collider.transform, true); scar.position = hit.point + hit.normal * .012f;
        scar.rotation = Quaternion.LookRotation(hit.normal, Vector3.up) * Quaternion.Euler(0, 0, -12);
        scar.localScale = new Vector3(.12f + Mathf.Min(Impacts, 10) * .03f, .035f + Mathf.Min(Impacts, 10) * .006f, .012f);
        chips.transform.SetPositionAndRotation(hit.point + hit.normal * .04f, Quaternion.LookRotation(hit.normal + Vector3.up * .5f)); chips.Emit(14);
    }
    void OnDestroy() { if (scar) Destroy(scar.gameObject); if (chips) Destroy(chips.gameObject); }
}
