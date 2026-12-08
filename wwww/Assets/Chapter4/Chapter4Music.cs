using UnityEngine;

[DisallowMultipleComponent]
public sealed class Chapter4Music : MonoBehaviour
{
    Chapter4SceneController chapter;
    AudioSource trail, shelter;
    float trailFade, shelterFade, duck = 1;
    bool paused;

    public void Initialize(Chapter4SceneController owner)
    {
        chapter = owner;
        trail = CreateLoop(owner.trailMusic, "Mountain Retreat");
        shelter = CreateLoop(owner.shelterMusic, "Rock Shelter");
    }

    AudioSource CreateLoop(AudioClip clip, string title)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0;
        source.volume = 0;
        source.priority = 48;
        source.clip = clip ? clip : Resources.Load<AudioClip>("Chapter4Music/" + title);
        if (!source.clip) Debug.LogError("Missing Chapter 4 music: " + title, this);
        else if (source.clip.loadState == AudioDataLoadState.Unloaded) source.clip.LoadAudioData();
        return source;
    }

    void LateUpdate()
    {
        if (!chapter) return;
        if (chapter.IsPaused != paused)
        {
            paused = chapter.IsPaused;
            if (paused) { trail.Pause(); shelter.Pause(); }
            else { trail.UnPause(); shelter.UnPause(); }
        }
        if (paused) return;

        var flow = chapter.evacuation;
        var ending = chapter.ending;
        bool indoors = (ending && ending.HasStarted) || (flow && flow.PlayerInShelter);
        bool finishing = ending && (ending.CurrentStage == Chapter4Ending.Stage.FadingOut ||
            ending.CurrentStage == Chapter4Ending.Stage.Complete);
        float targetDuck = chapter.Voice && chapter.Voice.Speaking ? .58f : 1f;
        if (flow && flow.CaveExit != null && flow.CaveExit.FallInProgress) targetDuck = .40f;
        float dt = Time.unscaledDeltaTime;
        duck = Mathf.MoveTowards(duck, targetDuck, dt * (targetDuck < duck ? 4.5f : .85f));
        float step = dt / (finishing ? 1.45f : 1.20f);
        Mix(trail, ref trailFade, !indoors && !finishing, step, .52f * duck);
        Mix(shelter, ref shelterFade, indoors && !finishing, step, .44f * duck);
    }

    // Crossing back through the entrance reverses the fades from their current levels.
    static void Mix(AudioSource source, ref float fade, bool wanted, float step, float gain)
    {
        if (!source.clip || source.clip.loadState != AudioDataLoadState.Loaded) return;
        fade = Mathf.MoveTowards(fade, wanted ? 1f : 0f, step);
        source.volume = gain * Mathf.Sin(fade * Mathf.PI * .5f);
        if (wanted && !source.isPlaying) source.Play();
        else if (!wanted && fade == 0 && source.isPlaying) source.Stop();
    }

    void OnDisable()
    {
        if (trail) trail.Stop();
        if (shelter) shelter.Stop();
        trailFade = shelterFade = 0;
        duck = 1;
        paused = false;
    }
}
