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
        trail = CreateLoop("Mountain Retreat");
        shelter = CreateLoop("Rock Shelter");
    }

    AudioSource CreateLoop(string title)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0;
        source.volume = 0;
        source.clip = Resources.Load<AudioClip>("Chapter4Music/" + title);
        if (!source.clip) Debug.LogError("Missing Chapter 4 music: " + title, this);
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
        float targetDuck = chapter.Voice && chapter.Voice.Speaking ? .34f : 1f;
        if (flow && flow.CaveExit != null && flow.CaveExit.FallInProgress) targetDuck = .22f;
        float dt = Time.unscaledDeltaTime;
        duck = Mathf.MoveTowards(duck, targetDuck, dt * (targetDuck < duck ? 4.5f : .85f));
        float step = dt / (finishing ? 1.45f : 2.4f);
        Mix(trail, ref trailFade, !indoors && !finishing, step, .38f * duck);
        Mix(shelter, ref shelterFade, indoors && !finishing, step, .28f * duck);
    }

    // Crossing back through the entrance reverses the fades from their current levels.
    // The inaudible stream stops decoding once it has faded all the way out.
    static void Mix(AudioSource source, ref float fade, bool wanted, float step, float gain)
    {
        if (!source.clip) return;
        float previous = fade;
        fade = Mathf.MoveTowards(fade, wanted ? 1f : 0f, step);
        if (previous == 0 && fade == 0) return;
        source.volume = gain * Mathf.Sin(fade * Mathf.PI * .5f);
        if (previous == 0) source.Play();
        else if (fade == 0) source.Stop();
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
