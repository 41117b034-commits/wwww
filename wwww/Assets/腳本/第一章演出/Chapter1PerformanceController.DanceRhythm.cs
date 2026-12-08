using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using InputController = UnityEngine.InputSystem.XR.XRController;
using XRDevice = UnityEngine.XR.InputDevice;
using XRUsages = UnityEngine.XR.CommonUsages;

public partial class Chapter1PerformanceController
{
    internal const string DanceJoinPrompt = "靠近舞圈開始跳舞";
    const string DanceSwingPrompt = "白線進入綠區時，把任一隻手向前揮，再收回。";
    const string DesktopDancePrompt = "白線進入綠區時，將滑鼠向前滑，再收回。";
    const string DanceHitPrompt = "跟上節奏了！";
    const string DanceCompletePrompt = "你和族人一起跳完了這段舞。";
    const int RequiredDanceHits = 5;
    const float DanceWindowStart = .32f, DanceWindowEnd = 1f - DanceWindowStart;

    static float DanceCursorAt(float beatPosition) =>
        Mathf.PingPong(Mathf.Max(0f, beatPosition + .5f), 1f);

    AudioSource danceDrum, playerStep, partnerStep, circleStep;
    AudioClip softStep, firmStep;
    readonly int[] danceHitBeats = new int[RequiredDanceHits];
    double firstDanceBeat, danceBeatPeriod, dancePausedAt = -1d;
    int lastDanceHit, lastPlayedBeat, partnerAnswerBeat, circleAnswerBeat;
    int danceHitCount;
    string danceFeedback;
    float danceFeedbackUntilBeat;
    Vector3 mouseHandPosition;
    Mouse danceMouse;
    bool danceUsesHeadset;
    DanceHandStroke leftDanceHand, rightDanceHand;
    Coroutine playerDanceRoutine;
    internal float DanceBeatPosition { get; private set; }
    internal float DanceInvitation { get; private set; }
    internal float CircleLift { get; private set; }

    void StartDanceRhythm()
    {
        leftDanceHand = rightDanceHand = default;
        mouseHandPosition = Vector3.zero;
        danceMouse = null;
        lastDanceHit = lastPlayedBeat = -1;
        partnerAnswerBeat = circleAnswerBeat = -10;
        danceHitCount = 0;
        danceFeedback = null;
        danceTimingScale = 0f;
        danceFeedbackUntilBeat = float.NegativeInfinity;
        dancePausedAt = -1d;
        danceUsesHeadset = InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid || XRSettings.isDeviceActive;
        // One hand gesture per two song beats keeps the slower drum aligned with the singing.
        danceBeatPeriod = 120d / Mathf.Max(1f, weddingCircleTempoBpm);

        if (!danceDrum)
        {
            var clip = Resources.Load<AudioClip>("Chapter1DanceDrum");
            if (clip)
            {
                var emitter = new GameObject("Wedding dance drum");
                emitter.transform.SetParent(weddingAmbience ? weddingAmbience.transform : (danceCenter ? danceCenter : transform), false);
                danceDrum = emitter.AddComponent<AudioSource>();
                danceDrum.playOnAwake = false;
                danceDrum.loop = true;
                danceDrum.clip = clip;
                danceDrum.volume = .36f;
                danceDrum.dopplerLevel = 0f;
                if (weddingAmbience)
                {
                    danceDrum.outputAudioMixerGroup = weddingAmbience.outputAudioMixerGroup;
                    danceDrum.spatialBlend = weddingAmbience.spatialBlend;
                    danceDrum.minDistance = weddingAmbience.minDistance;
                    danceDrum.maxDistance = weddingAmbience.maxDistance;
                }
            }
        }
        // Leave time to enter the circle, then join the next accent in the wedding song.
        const double lead = 1.6d;
        double delay = lead;
        if (weddingAmbience && weddingAmbience.isPlaying && weddingAmbience.clip)
        {
            double songTime = (double)weddingAmbience.timeSamples / weddingAmbience.clip.frequency;
            const double firstAccent = .24d;
            double beat = Math.Ceiling((songTime + lead - firstAccent) / danceBeatPeriod);
            delay = firstAccent + beat * danceBeatPeriod - songTime;
        }
        firstDanceBeat = AudioSettings.dspTime + delay;
        DanceBeatPosition = (float)(-delay / danceBeatPeriod);
        if (danceDrum)
        {
            danceDrum.pitch = danceDrum.clip.length / (float)danceBeatPeriod;
            danceDrum.PlayScheduled(firstDanceBeat);
        }
    }

    void StopDanceRhythm()
    {
        if (danceDrum) danceDrum.Stop();
        if (playerStep) playerStep.Stop();
        if (partnerStep) partnerStep.Stop();
        if (circleStep) circleStep.Stop();
        ReleaseDancePlace();
        danceBeatPeriod = 0d;
        DanceInvitation = CircleLift = 0f;
    }

    void UpdateDanceRhythm()
    {
        if (!danceRoutineRunning || danceBeatPeriod <= 0d) return;
        double now = AudioSettings.dspTime;
        if (Time.timeScale <= 0f || AudioListener.pause)
        {
            if (dancePausedAt < 0d)
            {
                dancePausedAt = now;
                if (danceDrum) danceDrum.Pause();
            }
            leftDanceHand = rightDanceHand = default;
            return;
        }
        if (dancePausedAt >= 0d)
        {
            firstDanceBeat += now - dancePausedAt;
            dancePausedAt = -1d;
            if (danceDrum)
            {
                if (firstDanceBeat > now)
                {
                    danceDrum.Stop();
                    danceDrum.PlayScheduled(firstDanceBeat);
                }
                else danceDrum.UnPause();
            }
        }

        DanceBeatPosition = (float)((now - firstDanceBeat) / danceBeatPeriod);
        int downbeat = Mathf.FloorToInt(DanceBeatPosition);
        if (downbeat > lastPlayedBeat)
        {
            lastPlayedBeat = downbeat;
            PlayDanceAnswer(downbeat);
        }
        CircleLift = DanceLiftSince(circleAnswerBeat);
        float guide = .5f + .5f * Mathf.Cos(2f * Mathf.PI * Mathf.Max(0f, DanceBeatPosition));
        DanceInvitation = Mathf.Clamp01(.18f + .42f * guide + .54f * DanceLiftSince(partnerAnswerBeat) + .18f * CircleLift);

        if (danceHitCount >= RequiredDanceHits) return;
        if (danceUsesHeadset)
        {
            if (!UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused)
            {
                leftDanceHand = rightDanceHand = default;
                return;
            }
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (TrackedDancePosition(head, out Vector3 headPosition)
                && head.TryGetFeatureValue(XRUsages.deviceRotation, out Quaternion headRotation))
            {
                Vector3 forward = Vector3.ProjectOnPlane(headRotation * Vector3.forward, Vector3.up);
                if (forward.sqrMagnitude < .01f) forward = Vector3.Cross(headRotation * Vector3.right, Vector3.up);
                forward.Normalize();
                if (leftDanceHand.TryStroke(left, headPosition, forward, now, out double leftTime))
                    JudgeDanceInput(leftTime);
                if (rightDanceHand.TryStroke(right, headPosition, forward, now, out double rightTime))
                    JudgeDanceInput(rightTime);
            }
            else leftDanceHand = rightDanceHand = default;

        }
        else
        {
            var mouse = Mouse.current;
            if (mouse != danceMouse || !Application.isFocused || mouse == null || mouse.rightButton.isPressed)
            {
                rightDanceHand = default;
                mouseHandPosition = Vector3.zero;
                danceMouse = mouse;
                if (Application.isFocused && mouse != null && mouse.rightButton.isPressed && dancePlaceReady
                    && playerController is PCPlayerController desktop && !desktop.MovementInputEnabled)
                    desktop.Look();
                return;
            }
            // An upward mouse stroke moves the desktop player's hand forward without a click.
            Vector2 delta = mouse.delta.ReadValue() / Mathf.Max(1, Screen.height);
            mouseHandPosition += new Vector3(delta.x, 0f, delta.y);
            if (rightDanceHand.TrySample(mouseHandPosition, Vector3.zero, Vector3.forward, now, out double crossing))
                JudgeDanceInput(crossing);
        }
    }

    void JudgeDanceInput(double eventTime)
    {
        float position = (float)((eventTime - firstDanceBeat) / danceBeatPeriod);
        int beat = Mathf.FloorToInt(position + .5f);
        if (beat < 0 || beat <= lastDanceHit || danceHitCount >= RequiredDanceHits) return;
        float cursor = DanceCursorAt(position);
        danceFeedbackUntilBeat = DanceBeatPosition + .85f;
        if (cursor < DanceWindowStart || cursor > DanceWindowEnd)
        {
            danceFeedback = position < beat ? "早了一點" : "晚了一點";
            return;
        }

        danceFeedback = DanceHitPrompt;
        danceHitBeats[danceHitCount++] = beat;
        lastDanceHit = beat;
        if (playerStep) playerStep.PlayOneShot((beat & 1) == 0 ? softStep : firmStep, .83f);
        if (danceUsesHeadset)
        {
            PulseDanceHand(XRNode.LeftHand);
            PulseDanceHand(XRNode.RightHand);
        }
    }

    float DanceLiftSince(int beat)
    {
        float elapsed = DanceBeatPosition - beat;
        return elapsed < 0f || elapsed >= 1f ? 0f : Mathf.Sin(elapsed * Mathf.PI);
    }

    void PlayDanceAnswer(int beat)
    {
        int hit = Array.IndexOf(danceHitBeats, beat - 1, 0, danceHitCount);
        if (hit < 0) return;
        bool wholeCircle = hit >= 2 && danceHitBeats[hit - 2] == beat - 3;
        partnerAnswerBeat = beat;
        if (partnerStep) partnerStep.PlayOneShot(softStep, wholeCircle ? .9f : .72f);
        if (!wholeCircle) return;
        circleAnswerBeat = beat;
        if (circleStep) circleStep.PlayOneShot(firmStep, .88f);
    }

    static void PulseDanceHand(XRNode side)
    {
        const float amplitude = .36f, seconds = .10f;
        var controller = side == XRNode.LeftHand ? InputController.leftHand : InputController.rightHand;
        if (controller is UnityEngine.InputSystem.XR.XRControllerWithRumble rumble && rumble.enabled)
        {
            rumble.SendImpulse(amplitude, seconds);
            return;
        }
        var hand = InputDevices.GetDeviceAtXRNode(side);
        if (hand.isValid && hand.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            hand.SendHapticImpulse(0, amplitude, seconds);
    }

    internal bool HoldingDancePlace { get; private set; }
    internal float DanceTravelRadians { get; private set; }
    Chapter1CircleDancer dancePartner, otherDancePartner;
    Transform danceView, leftDancePalm, rightDancePalm;
    Transform danceEntryRoot;
    Vector3 danceEntryPosition;
    Quaternion danceEntryRotation;
    Renderer[] previousDanceRenderers;
    bool[] previousDanceVisibility;
    bool dancePlaceReady;

    void PrepareDanceCircle(Transform root, Transform center)
    {
        dancePartner = otherDancePartner = null;
        danceView = GetPlayerViewTransform();
        if (!weddingCircleConfigured || !root || !center || !danceView) return;
        // Slot zero lies between the first and last dancers in the circle's own order.
        foreach (var dancer in weddingCrowdDancers)
        {
            if (!dancer || !dancer.IsActivelyDancing || dancer.center != center) continue;
            if (!dancePartner || dancer.GetInstanceID() < dancePartner.GetInstanceID()) dancePartner = dancer;
            if (!otherDancePartner || dancer.GetInstanceID() > otherDancePartner.GetInstanceID()) otherDancePartner = dancer;
        }
        if (!dancePartner || dancePartner == otherDancePartner) return;
        DanceTravelRadians = CurrentDanceTravel();
        HoldingDancePlace = true;
        if (!softStep) softStep = Resources.Load<AudioClip>("Chapter3/Audio/footstep_grass_000");
        if (!firmStep) firmStep = Resources.Load<AudioClip>("Chapter3/Audio/footstep_grass_001");
        if (softStep && firmStep)
        {
            SetDanceStepSource(ref playerStep, root, "Player wedding footstep");
            SetDanceStepSource(ref partnerStep, dancePartner.transform, "Dance partner footstep");
            SetDanceStepSource(ref circleStep, otherDancePartner.transform, "Dance circle footstep");
        }
    }

    float CurrentDanceTravel()
    {
        return Time.time * Mathf.Max(72f, weddingCircleTempoBpm) / 60f * weddingCircleDegreesPerBeat * Mathf.Deg2Rad;
    }

    void SetDanceStepSource(ref AudioSource voice, Transform actor, string label)
    {
        if (!voice)
        {
            voice = new GameObject(label).AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = .86f;
            voice.dopplerLevel = 0f;
            if (weddingAmbience) voice.outputAudioMixerGroup = weddingAmbience.outputAudioMixerGroup;
        }
        voice.transform.SetParent(actor, false);
        voice.transform.localPosition = Vector3.zero;
        voice.minDistance = Mathf.Max(1f, weddingCircleRadius * .65f);
        voice.maxDistance = voice.minDistance * 6f;
    }

    void TakeDancePlace(Transform root, Transform center, bool headset)
    {
        if (!root || !center || !danceView || !dancePartner || !otherDancePartner) return;
        danceEntryRoot = root;
        danceEntryPosition = root.position;
        danceEntryRotation = root.rotation;
        float angle = weddingPlayerGapAngleRadians + DanceTravelRadians;
        Vector3 radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        Vector3 eye = center.position + radial * weddingCircleRadius * 1.18f;
        Vector3 callerEye = GetReceiverFacePosition(dancePartner.transform);
        eye.y = Mathf.Lerp(callerEye.y, GetReceiverFacePosition(otherDancePartner.transform).y, .12f);
        Vector3 toCaller = Vector3.ProjectOnPlane(callerEye - eye, Vector3.up);
        float callerDistance = toCaller.magnitude;
        toCaller.Normalize();
        // Anchor the timing strip beside the caller for the whole dance, including when the player turns.
        Vector3 innerSide = Vector3.Cross(Vector3.up, toCaller);
        if (Vector3.Dot(innerSide, -radial) < 0f) innerSide = -innerSide;
        float meterWidth = .92f * callerDistance;
        danceTimingScale = meterWidth / DanceTimingPanelWidth;
        danceTimingOffset = innerSide * (.58f * meterWidth) - toCaller * (.10f * callerDistance);

        Vector3 forward = (toCaller * .86f - radial * .48f).normalized;
        if (forward.sqrMagnitude < .01f) forward = -radial;
        Vector3 oldForward = Vector3.ProjectOnPlane(danceView.forward, Vector3.up);
        root.RotateAround(danceView.position, Vector3.up, Vector3.SignedAngle(oldForward, forward, Vector3.up));
        root.position += eye - danceView.position;
        if (!headset && playerController is PCPlayerController desktop)
            desktop.SetInitialLookAt(eye + forward - Vector3.up * .045f);
        if (playerStep)
        {
            Vector3 feet = eye;
            feet.y = Mathf.Lerp(dancePartner.transform.position.y, otherDancePartner.transform.position.y, .5f);
            playerStep.transform.position = feet;
        }
        dancePlaceReady = true;
        if (!cupHandMesh || !cupHandSkin) return;
        EnsureDancePalm(ref leftDancePalm, true);
        EnsureDancePalm(ref rightDancePalm, false);
        previousDanceRenderers = HidePlayerHandRenderers(out previousDanceVisibility, true);
        UpdateDancePalms();
    }

    internal bool TryGetDanceGuest(Chapter1CircleDancer partner, out Vector3 eye)
    {
        eye = default;
        if (!dancePlaceReady || !danceView || (partner != dancePartner && partner != otherDancePartner)) return false;
        eye = danceView.position;
        return true;
    }

    void ReturnToDanceEntrance()
    {
        if (danceEntryRoot) danceEntryRoot.SetPositionAndRotation(danceEntryPosition, danceEntryRotation);
        danceEntryRoot = null;
    }

    void EnsureDancePalm(ref Transform palm, bool left)
    {
        if (palm) return;
        palm = new GameObject(left ? "Player left dance hand" : "Player right dance hand",
            typeof(MeshFilter), typeof(MeshRenderer)).transform;
        palm.SetParent(danceView, false);
        palm.GetComponent<MeshFilter>().sharedMesh = cupHandMesh;
        var renderer = palm.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = cupHandSkin;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        palm.localScale = left ? new Vector3(-1f, 1f, 1f) : Vector3.one;
    }

    void UpdateDancePalms()
    {
        if (!dancePlaceReady || !leftDancePalm || !rightDancePalm) return;
        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        bool headset = danceUsesHeadset;
        Vector3 headPoint = default;
        bool tracking = headset && UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused
            && TrackedDancePosition(head, out headPoint);
        PlaceDancePalm(leftDancePalm, true, headset, tracking, headPoint);
        PlaceDancePalm(rightDancePalm, false, headset, tracking, headPoint);
    }

    void PlaceDancePalm(Transform palm, bool left, bool headset, bool tracking, Vector3 headPoint)
    {
        float side = left ? -1f : 1f;
        Vector3 position;
        Quaternion rotation;
        if (headset)
        {
            var device = InputDevices.GetDeviceAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand);
            if (!tracking || !TrackedDancePosition(device, out var point)
                || (device.TryGetFeatureValue(XRUsages.trackingState, out var pose) && (pose & InputTrackingState.Rotation) == 0)
                || !device.TryGetFeatureValue(XRUsages.deviceRotation, out rotation))
            {
                if (palm.gameObject.activeSelf) palm.gameObject.SetActive(false);
                return;
            }
            Transform trackingSpace = danceView.parent ? danceView.parent : danceView;
            position = danceView.position + trackingSpace.TransformVector(point - headPoint);
            rotation = trackingSpace.rotation * rotation;
        }
        else
        {
            float stroke = lastDanceHit >= 0 ? DanceLiftSince(lastDanceHit) : 0f;
            position = danceView.TransformPoint(new Vector3(side * (.22f + .045f * stroke),
                -.21f + .12f * stroke, .49f + .04f * stroke));
            rotation = danceView.rotation * Quaternion.Euler(-12f - 15f * stroke, -side * 18f, -side * 14f);
        }
        palm.SetPositionAndRotation(position, rotation);
        if (!palm.gameObject.activeSelf) palm.gameObject.SetActive(true);
    }

    void ReleaseDancePlace()
    {
        if (!HoldingDancePlace) return;
        // Resume circle travel from the place where the dancers stopped to welcome the player.
        weddingPlayerGapAngleRadians = Mathf.Repeat(weddingPlayerGapAngleRadians + DanceTravelRadians - CurrentDanceTravel(), Mathf.PI * 2f);
        foreach (var dancer in weddingCrowdDancers)
            if (dancer) dancer.groupStartAngleDegrees = weddingPlayerGapAngleRadians * Mathf.Rad2Deg;
        HoldingDancePlace = dancePlaceReady = false;
        if (leftDancePalm) leftDancePalm.gameObject.SetActive(false);
        if (rightDancePalm) rightDancePalm.gameObject.SetActive(false);
        RestorePlayerHandRenderers(previousDanceRenderers, previousDanceVisibility);
        previousDanceRenderers = null;
        previousDanceVisibility = null;
    }

    static bool TrackedDancePosition(XRDevice device, out Vector3 position)
    {
        position = default;
        return device.isValid
            && (!device.TryGetFeatureValue(XRUsages.isTracked, out bool tracked) || tracked)
            && (!device.TryGetFeatureValue(XRUsages.trackingState, out InputTrackingState state)
                || (state & InputTrackingState.Position) != 0)
            && device.TryGetFeatureValue(XRUsages.devicePosition, out position);
    }

    struct DanceHandStroke
    {
        const float ForwardReach = .065f, ReturnReach = .045f;
        XRDevice source;
        Vector3 previousHand, previousHead;
        double sampleTime, strokeStarted;
        float travel;
        bool sampled, returning;

        public bool TryStroke(XRDevice hand, Vector3 head, Vector3 forward, double now, out double crossingTime)
        {
            crossingTime = now;
            if (!TrackedDancePosition(hand, out Vector3 point))
            {
                this = default;
                return false;
            }

            if (hand != source) { this = default; source = hand; }
            return TrySample(point, head, forward, now, out crossingTime);
        }

        public bool TrySample(Vector3 point, Vector3 head, Vector3 forward, double now, out double crossingTime)
        {
            crossingTime = now;
            Vector3 handStep = point - previousHand, headStep = head - previousHead;
            double interval = now - sampleTime;
            bool continuous = sampled && interval >= 0d && interval <= .25d
                && handStep.sqrMagnitude < .45f * .45f && headStep.sqrMagnitude < .45f * .45f;
            previousHand = point;
            previousHead = head;
            sampleTime = now;
            sampled = true;
            if (!continuous)
            {
                travel = 0f;
                returning = false;
                return false;
            }

            // A stroke needs forward motion both in the room and relative to the head.
            float direct = Vector3.Dot(handStep, forward);
            float relative = Vector3.Dot(handStep - headStep, forward);
            float step = direct >= 0f ? Mathf.Clamp(relative, 0f, direct) : Mathf.Clamp(relative, direct, 0f);
            if (returning)
            {
                travel = Mathf.Max(0f, travel - step);
                if (travel >= ReturnReach) { returning = false; travel = 0f; }
                return false;
            }

            if (now - strokeStarted > .32d) travel = 0f;
            if (step > 0f && direct * direct < .25f * handStep.sqrMagnitude) step = 0f;
            if (travel <= 0f) strokeStarted = now - interval;
            float previous = travel;
            travel = Mathf.Max(0f, travel + step);
            if (travel < ForwardReach) return false;

            crossingTime = now - interval * (1d - Mathf.Clamp01((ForwardReach - previous) / step));
            travel = 0f;
            returning = true;
            return true;
        }
    }

}
