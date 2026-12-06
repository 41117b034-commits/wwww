using UnityEngine;
using UnityEngine.XR;

// The three pieces that fall out of the roof are the actual puzzle stones.
// Their authored landing poses also determine the opening after Mona pushes the slab.
public sealed class Chapter4CaveFall
{
    readonly Transform[] stones, crowns;
    readonly MeshCollider[] surfaces = new MeshCollider[3];
    readonly Pose[] landings = new Pose[3];
    readonly Vector3[] crownRest = new Vector3[2];
    readonly AudioSource rumble;
    readonly Chapter4Evacuation flow;
    static readonly Vector3[] roofOffsets = {
        new Vector3(-.52f, 3.90f, .16f), new Vector3(-.64f, 3.27f, .24f), new Vector3(.72f, 3.35f, .10f)
    };
    static readonly float[] release = { .75f, 1.05f, 1.26f };
    static readonly float[] duration = { .83f, .78f, .79f };
    const float BounceTime = .22f;
    float elapsed;
    bool paused;
    public bool Started { get; private set; }
    public bool SlabLanded => elapsed >= release[0] + duration[0];
    public bool Settled => elapsed >= release[2] + duration[2] + BounceTime;

    public Chapter4CaveFall(Chapter4Evacuation flow, Transform frame, Transform slab,
        Transform[] loose, Transform leftCrown, Transform rightCrown)
    {
        this.flow = flow;
        stones = new[] { slab, loose[0], loose[1] };
        crowns = new[] { leftCrown, rightCrown };
        for (int i = 0; i < stones.Length; i++)
        {
            stones[i].GetLocalPositionAndRotation(out var position, out var rotation);
            landings[i] = new Pose(position, rotation);
            surfaces[i] = stones[i].GetComponentInChildren<MeshCollider>();
        }
        for (int i = 0; i < crowns.Length; i++) crownRest[i] = crowns[i].localPosition;
        rumble = frame.gameObject.AddComponent<AudioSource>();
        rumble.playOnAwake = false;
        rumble.spatialBlend = 1;
        rumble.dopplerLevel = 0;
        rumble.minDistance = 4;
        rumble.maxDistance = 22;
        rumble.volume = .72f;
        rumble.clip = Resources.Load<AudioClip>("Chapter4CaveRumble");
        Reset();
    }

    public void Reset()
    {
        elapsed = 0;
        Started = paused = false;
        rumble.Stop();
        for (int i = 0; i < stones.Length; i++)
        {
            surfaces[i].enabled = false;
            PoseStone(i);
        }
        for (int i = 0; i < crowns.Length; i++) crowns[i].localPosition = crownRest[i];
    }

    public void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        if (paused) rumble.Pause(); else rumble.UnPause();
    }

    public void Tick(bool nearDoor, float dt)
    {
        if (Settled || paused) return;
        if (!Started)
        {
            if (!nearDoor) return;
            Started = true;
            rumble.Play();
            Dust(stones[0].position - Vector3.up * .48f, false);
            Pulse(.18f, .22f);
        }
        float previous = elapsed;
        elapsed += dt;
        float shake = Mathf.Sin(elapsed * 36) * Mathf.Clamp01(elapsed * 9) * (1 - Mathf.Clamp01((elapsed - .7f) / .65f));
        for (int i = 0; i < crowns.Length; i++)
            crowns[i].localPosition = crownRest[i] + new Vector3(.045f, .028f, .014f) * (i == 0 ? shake : -shake);
        for (int i = 0; i < stones.Length; i++)
        {
            PoseStone(i);
            float impact = release[i] + duration[i];
            if (previous < impact && elapsed >= impact)
            {
                Dust(stones[i].position - Vector3.up * (i == 0 ? .48f : .12f), true);
                Pulse(i == 0 ? .34f : .15f, i == 0 ? .16f : .09f);
            }
            if (elapsed >= impact + BounceTime) surfaces[i].enabled = true;
        }
    }

    void PoseStone(int i)
    {
        var rest = landings[i];
        float t = Mathf.Clamp01((elapsed - release[i]) / duration[i]);
        float bounce = Mathf.Clamp01((elapsed - release[i] - duration[i]) / BounceTime);
        float rebound = Mathf.Sin(Mathf.PI * bounce) * (1 - bounce);
        float vibration = Mathf.Sin(elapsed * 37 + i) * Mathf.Clamp01(elapsed * 8) * (1 - t);
        Vector3 offset = roofOffsets[i] * (1 - t * t) + new Vector3(.04f * vibration, .09f * rebound, 0);
        Quaternion tilt = Quaternion.Euler((1 - t) * (12 - i * 8), 0, (1 - t) * (i == 2 ? -18 : 14) + rebound * 4);
        stones[i].SetLocalPositionAndRotation(rest.position + offset, rest.rotation * tilt);
    }

    void Dust(Vector3 position, bool impact) => flow.chapter.gas.atmosphere.CaveDustAt(position, impact);

    static void Pulse(float amplitude, float duration)
    {
        Send(XRNode.LeftHand);
        Send(XRNode.RightHand);
        void Send(XRNode hand)
        {
            var device = InputDevices.GetDeviceAtXRNode(hand);
            if (device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse && caps.numChannels > 0)
                device.SendHapticImpulse(0, amplitude, duration);
        }
    }
}
