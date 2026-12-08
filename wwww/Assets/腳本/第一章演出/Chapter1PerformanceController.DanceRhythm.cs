using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using XRUsages = UnityEngine.XR.CommonUsages;

public partial class Chapter1PerformanceController
{
    internal const string DanceJoinPrompt = "按 A 加入舞圈";
    const string DanceSwingPrompt = "聽著鼓聲，白線進入綠區時向前輕揮手把。";
    const string DanceTapPrompt = "也可以按 A，或把搖桿往前推一下。";
    const string DesktopDancePrompt = "聽著鼓聲，白線進入綠區時按 A 跟拍。";
    const string DanceHitPrompt = "跟上節奏了！";
    const string DanceCompletePrompt = "你和族人一起跳完了這段舞。";

    const int DancePhraseBeats = 24;
    const float DanceWindowStart = .32f, DanceWindowEnd = 1f - DanceWindowStart;

    // Each pass crosses the middle of the green band on an audible drumbeat.
    static float DanceCursorAt(float beatPosition) =>
        Mathf.PingPong(Mathf.Clamp(beatPosition + .5f, 0f, DancePhraseBeats), 1f);
    enum DanceAnswer { None, Partners, Circle }

    AudioSource danceDrum, playerStep, partnerStep, circleStep;
    AudioClip softStep, firmStep;
    readonly DanceAnswer[] danceAnswers = new DanceAnswer[DancePhraseBeats];
    double firstDanceBeat, danceBeatPeriod, dancePausedAt = -1d;
    int lastDanceHit, lastPlayedBeat, matchingBeats, partnerAnswerBeat, circleAnswerBeat;
    int danceHitCount;
    string danceFeedback;
    float danceFeedbackUntilBeat;
    DanceStickFlick leftDanceStick, rightDanceStick;
    bool danceUsesHeadset;
    DanceHandStroke leftDanceHand, rightDanceHand;
    Coroutine playerDanceRoutine;
    internal float DanceBeatPosition { get; private set; }
    internal float DanceInvitation { get; private set; }
    internal float CircleLift { get; private set; }

    void StartDanceRhythm()
    {
        leftDanceHand = rightDanceHand = default;
        leftDanceStick = rightDanceStick = default;
        lastDanceHit = lastPlayedBeat = -1;
        matchingBeats = 0;
        partnerAnswerBeat = circleAnswerBeat = -10;
        Array.Clear(danceAnswers, 0, danceAnswers.Length);
        danceHitCount = 0;
        danceFeedback = null;
        danceTimingScale = 0f;
        danceFeedbackUntilBeat = float.NegativeInfinity;
        dancePausedAt = -1d;
        danceUsesHeadset = InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid || XRSettings.isDeviceActive;
        danceBeatPeriod = 60d / Mathf.Max(1f, weddingCircleTempoBpm);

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
        const double lead = .9d;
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
            leftDanceStick = rightDanceStick = default;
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
        if (downbeat > lastPlayedBeat && downbeat < DancePhraseBeats)
        {
            lastPlayedBeat = downbeat;
            PlayDanceAnswer(downbeat);
        }
        CircleLift = DanceLiftSince(circleAnswerBeat);
        float guide = .5f + .5f * Mathf.Cos(2f * Mathf.PI * Mathf.Max(0f, DanceBeatPosition));
        DanceInvitation = Mathf.Clamp01(.18f + .42f * guide + .54f * DanceLiftSince(partnerAnswerBeat) + .18f * CircleLift);

        bool tap, pushLeft, pushRight;
        if (danceUsesHeadset)
        {
            if (!UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused)
            {
                leftDanceHand = rightDanceHand = default;
                leftDanceStick = rightDanceStick = default;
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
                    JudgeDanceInput(leftTime, XRNode.LeftHand);
                if (rightDanceHand.TryStroke(right, headPosition, forward, now, out double rightTime))
                    JudgeDanceInput(rightTime, XRNode.RightHand);
            }
            else leftDanceHand = rightDanceHand = default;

            pushLeft = leftDanceStick.Sample(left, UnityEngine.InputSystem.XR.XRController.leftHand);
            pushRight = rightDanceStick.Sample(right, UnityEngine.InputSystem.XR.XRController.rightHand);
            tap = choiceButtons.APressed;
        }
        else
        {
            if (dancePlaceReady && playerController is PCPlayerController desktop && !desktop.MovementInputEnabled)
                desktop.Look();
            var pad = Gamepad.current;
            pushLeft = leftDanceStick.Sample(default, pad, pad?.leftStick);
            pushRight = rightDanceStick.Sample(default, pad, pad?.rightStick);
            tap = pad?.buttonSouth.wasPressedThisFrame == true
                || Keyboard.current?.aKey.wasPressedThisFrame == true
                || IsCenterActionPressed(GetDanceInteractionKey(), centerDanceAltKey, centerDanceGamepadKey);
        }
        if (pushLeft) JudgeDanceInput(now, XRNode.LeftHand);
        if (tap || pushRight) JudgeDanceInput(now, XRNode.RightHand);
    }

    void JudgeDanceInput(double eventTime, XRNode hand)
    {
        float position = (float)((eventTime - firstDanceBeat) / danceBeatPeriod);
        int beat = Mathf.FloorToInt(position + .5f);
        if (beat <= lastDanceHit || beat < 0 || beat >= DancePhraseBeats) return;
        float cursor = DanceCursorAt(position);
        danceFeedbackUntilBeat = DanceBeatPosition + .85f;
        if (cursor < DanceWindowStart || cursor > DanceWindowEnd)
        {
            danceFeedback = position < beat ? "早了一點" : "晚了一點";
            return;
        }

        danceFeedback = DanceHitPrompt;
        danceHitCount++;
        matchingBeats = lastDanceHit == beat - 1 ? matchingBeats + 1 : 1;
        lastDanceHit = beat;
        if (beat + 1 < DancePhraseBeats)
            danceAnswers[beat + 1] = matchingBeats % 3 == 0 ? DanceAnswer.Circle : DanceAnswer.Partners;
        if (playerStep) playerStep.PlayOneShot((beat & 1) == 0 ? softStep : firmStep, .83f);
        if (danceUsesHeadset) PulseDanceHand(hand);
    }

    float DanceLiftSince(int beat)
    {
        float elapsed = DanceBeatPosition - beat;
        return elapsed < 0f || elapsed >= 1f ? 0f : Mathf.Sin(elapsed * Mathf.PI);
    }

    void PlayDanceAnswer(int beat)
    {
        DanceAnswer answer = danceAnswers[beat];
        // The last four counts close the phrase together if the guest has joined in.
        if ((beat == DancePhraseBeats - 4 || beat == DancePhraseBeats - 1) && lastDanceHit >= 0)
            answer = DanceAnswer.Circle;
        if (answer == DanceAnswer.None) return;
        partnerAnswerBeat = beat;
        if (partnerStep) partnerStep.PlayOneShot(softStep, answer == DanceAnswer.Circle ? .9f : .72f);
        if (answer != DanceAnswer.Circle) return;
        circleAnswerBeat = beat;
        if (circleStep) circleStep.PlayOneShot(firmStep, .88f);
    }

    static void PulseDanceHand(XRNode side)
    {
        var hand = InputDevices.GetDeviceAtXRNode(side);
        if (hand.isValid && hand.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            hand.SendHapticImpulse(0, .32f, .085f);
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

            Vector3 handStep = point - previousHand, headStep = head - previousHead;
            double interval = now - sampleTime;
            bool continuous = sampled && hand == source && interval >= 0d && interval <= .25d
                && handStep.sqrMagnitude < .45f * .45f && headStep.sqrMagnitude < .45f * .45f;
            source = hand;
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

    struct DanceStickFlick
    {
        XRDevice xrSource;
        UnityEngine.InputSystem.InputDevice inputSource;
        Vector2Control thumbstick;
        bool armed;

        public bool Sample(XRDevice hand, UnityEngine.InputSystem.InputDevice device, Vector2Control gamepadStick = null)
        {
            if (hand != xrSource || device != inputSource)
            {
                xrSource = hand;
                inputSource = device;
                thumbstick = gamepadStick ?? device?.TryGetChildControl<Vector2Control>("thumbstick")
                    ?? device?.TryGetChildControl<Vector2Control>("primary2DAxis");
                armed = false;
            }

            Vector2 axis = Vector2.zero;
            bool available = hand.isValid && (hand.TryGetFeatureValue(XRUsages.primary2DAxis, out axis)
                || hand.TryGetFeatureValue(XRUsages.secondary2DAxis, out axis));
            if (thumbstick != null && device.enabled)
            {
                Vector2 input = thumbstick.ReadUnprocessedValue();
                if (input.sqrMagnitude > axis.sqrMagnitude) axis = input;
                available = true;
            }
            if (!available) { armed = false; return false; }
            if (axis.sqrMagnitude <= .25f * .25f) armed = true;
            if (!armed || Mathf.Max(Mathf.Abs(axis.x), Mathf.Abs(axis.y)) < .60f) return false;

            armed = false;
            return axis.y >= .60f && Mathf.Abs(axis.x) < .45f;
        }
    }
}
