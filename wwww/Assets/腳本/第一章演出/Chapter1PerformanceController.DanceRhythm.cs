using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevice;
using XRUsages = UnityEngine.XR.CommonUsages;

public partial class Chapter1PerformanceController
{
    internal const string DanceJoinPrompt = "按 A 加入舞圈";
    const string DanceSwingPrompt = "聽著鼓聲，任一隻手輕輕跟著節奏擺動。";
    const string DanceTapPrompt = "也可以在聽到鼓聲時按 A 跟拍。";
    const string DanceHitPrompt = "跟上節奏了！";
    const string DanceCompletePrompt = "你和族人一起跳完了這段舞。";

    AudioSource danceDrum;
    double firstDanceBeat, danceBeatPeriod;
    int lastDanceHit;
    float danceHitVisibleUntil;
    DanceHandStroke leftDanceHand, rightDanceHand;

    void StartDanceRhythm()
    {
        leftDanceHand = rightDanceHand = default;
        lastDanceHit = -1;
        danceHitVisibleUntil = 0f;
        danceBeatPeriod = 60d / Mathf.Max(1f, weddingCircleTempoBpm);

        if (!danceDrum)
        {
            var clip = Resources.Load<AudioClip>("Chapter1DanceDrum");
            if (!clip)
            {
                StopDanceRhythm();
                return;
            }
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
        // Enter on the next beat of the playing song after giving the player time to read.
        const double lead = .55d;
        double delay = lead;
        if (weddingAmbience && weddingAmbience.isPlaying && weddingAmbience.clip)
        {
            double songTime = (double)weddingAmbience.timeSamples / weddingAmbience.clip.frequency;
            const double firstAccent = .24d;
            double beat = Math.Ceiling((songTime + lead - firstAccent) / danceBeatPeriod);
            delay = firstAccent + beat * danceBeatPeriod - songTime;
        }
        firstDanceBeat = AudioSettings.dspTime + delay;

        // The clip has one drum attack and enough silence for exactly one beat.
        danceDrum.pitch = danceDrum.clip.length / (float)danceBeatPeriod;
        danceDrum.PlayScheduled(firstDanceBeat);
    }

    void StopDanceRhythm()
    {
        if (danceDrum) danceDrum.Stop();
        danceBeatPeriod = 0d;
        danceHitVisibleUntil = 0f;
    }

    void UpdateDanceRhythm()
    {
        if (!danceRoutineRunning || danceBeatPeriod <= 0d) return;
        if (Time.timeScale <= 0f || AudioListener.pause)
        {
            leftDanceHand = rightDanceHand = default;
            return;
        }

        XRDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        bool gesture = false;
        bool tap;
        if (head.isValid)
        {
            tap = choiceButtons.APressed;
            if (UnityEngine.XR.OpenXR.OpenXRUtility.IsSessionFocused && TrackedDancePosition(head, out Vector3 headPosition))
            {
                bool left = leftDanceHand.Sample(InputDevices.GetDeviceAtXRNode(XRNode.LeftHand), headPosition);
                bool right = rightDanceHand.Sample(InputDevices.GetDeviceAtXRNode(XRNode.RightHand), headPosition);
                gesture = left || right;
            }
            else leftDanceHand = rightDanceHand = default;
        }
        else
        {
            leftDanceHand = rightDanceHand = default;
            tap = Gamepad.current?.buttonSouth.wasPressedThisFrame == true
                || Keyboard.current?.aKey.wasPressedThisFrame == true
                || IsCenterActionPressed(GetDanceInteractionKey(), centerDanceAltKey, centerDanceGamepadKey);
        }
        if (!gesture && !tap) return;
        double elapsed = AudioSettings.dspTime - firstDanceBeat;
        if (elapsed < 0d) return;
        int beat = (int)Math.Floor(elapsed / danceBeatPeriod + .5d);
        double tolerance = Math.Min(.155d, danceBeatPeriod * .26d);
        if (beat == lastDanceHit || Math.Abs(elapsed - beat * danceBeatPeriod) > tolerance) return;
        lastDanceHit = beat;
        danceHitVisibleUntil = Time.time + .85f;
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
        Vector3 previousHand, previousHead, stroke, direction;
        bool sampled;

        public bool Sample(XRDevice hand, Vector3 head)
        {
            if (!TrackedDancePosition(hand, out Vector3 point))
            {
                this = default;
                return false;
            }
            // A modest wrist swing also moves the point beyond the controller grip.
            if (hand.TryGetFeatureValue(XRUsages.deviceRotation, out Quaternion rotation))
                point += rotation * (Vector3.forward * .15f);
            Vector3 handStep = point - previousHand;
            Vector3 headStep = head - previousHead;
            previousHand = point;
            previousHead = head;
            if (!sampled || handStep.sqrMagnitude > .45f * .45f || headStep.sqrMagnitude > .45f * .45f)
            {
                sampled = true;
                stroke = direction = Vector3.zero;
                return false;
            }
            if (handStep.sqrMagnitude < .00000001f) return false;
            // Only accumulate physical hand movement that also moves relative to the head.
            float independent = Mathf.Clamp01(Vector3.Dot(handStep - headStep, handStep) / handStep.sqrMagnitude);
            stroke += handStep * independent;
            if (Vector3.Dot(stroke, direction) > 0f)
                stroke = Vector3.zero; // continuing one swing cannot trigger another beat
            const float reach = .045f;
            if (stroke.sqrMagnitude < reach * reach) return false;
            direction = stroke.normalized;
            stroke = Vector3.zero;
            return true;
        }
    }
}
