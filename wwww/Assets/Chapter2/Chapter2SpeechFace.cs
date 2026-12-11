using System;
using UnityEngine;

// Runs after the dramatic hands/mesh selection. Facial shapes coexist with each
// grip/fist/refusal variant; no camera or exploration-greeting behavior is changed.
[DefaultExecutionOrder(4490)]
[DisallowMultipleComponent]
public sealed class Chapter2SpeechFace:MonoBehaviour
{
    public const string Jaw="Story speech jaw",Angry="Story anger",Worried="Story worry",Closed="Story eyes closed";
    [Serializable] public class Surface {
        public SkinnedMeshRenderer body,renderer;
        public Chapter2FaceCut cut;
        public Mesh distantFace;
        public Transform head;
        public Vector3 origin,right,up,forward;
        [NonSerialized] public Material[] restingMaterials, speakingMaterials;
    }
    public Surface[] surfaces;
    public Chapter2Player DetailViewer { private get; set; }
    public float MouthWeight {get;private set;}
    public float AngerWeight {get;private set;}
    public float WorryWeight {get;private set;}
    public string Expression {get;private set;}
    Chapter2Actor actor;
    Chapter2CouncilDrama drama;
    AudioSource voice;
    bool recorded, textRemark, temporaryActorFace;
    Chapter2AudioManager chapterAudio;
    bool externalSpeaker;
    float guestDistress;
    float began,ends,voicePeak;
    string words="";
    readonly float[] samples=new float[256];
    MaterialPropertyBlock block;
    void Start(){
        actor=GetComponent<Chapter2Actor>();drama=GetComponent<Chapter2CouncilDrama>();
        block=new MaterialPropertyBlock();
    }
    public void BeginLine(string text,float seconds,Chapter2AudioManager audio)
    {
        words=text??"";began=Time.unscaledTime;ends=began+Mathf.Max(.1f,seconds);voicePeak=0;
        chapterAudio = audio;
        textRemark = false;
        voice = audio ? audio.CharacterOutput : null;
        recorded = voice && voice.isPlaying;
    }
    public void BeginChapterLine(string text, float seconds, Chapter2AudioManager audio)
    {
        BeginLine(text, seconds, audio);
        textRemark = !audio;
        // Police use the same authored face profile as their chapter-one model.
        temporaryActorFace = TryGetComponent<Chapter1SpeechFaces>(out _);
        if (temporaryActorFace) ShowGuestFace(true);
    }

    public void EndTextRemark()
    {
        if (!textRemark) return;
        ends = 0f;
        textRemark = false;
    }

    public void BeginRecordedLine(string text,AudioSource source)
    {
        BeginLine(text,source&&source.clip?source.clip.length/Mathf.Max(.1f,Mathf.Abs(source.pitch)):.1f,null);
        voice=source;recorded=voice&&voice.isPlaying;
    }
    public void BeginExplorationReply(string text, AudioSource source)
    {
        BeginRecordedLine(text, source);
        textRemark = true;
        temporaryActorFace = TryGetComponent<Chapter1SpeechFaces>(out _);
        if (temporaryActorFace) ShowGuestFace(true);
    }
    // Chapter one's wedding actors retain their own locomotion and Animator.
    public void BeginGuestLine(string text,float seconds,AudioSource source)
    {
        externalSpeaker = true;
        ShowGuestFace(true);
        BeginLine(text, seconds, null);
        voice = source;
        recorded = source != null;
    }
    public void EndGuestLine()
    {
        if (!externalSpeaker) return;
        ends = 0;
        voice = null;
        recorded = false;
        MouthWeight = 0;
        externalSpeaker = false;
        if (guestDistress <= 0f) ShowGuestFace(false);
    }

    public void SetGuestDistress(float intensity)
    {
        guestDistress = Mathf.Clamp01(intensity);
        ShowGuestFace(externalSpeaker || guestDistress > 0f);
    }

    void ShowGuestFace(bool visible)
    {
        if (enabled == visible) return;
        if (TryGetComponent(out Chapter1WeddingCrowdDetail crowdDetail)) crowdDetail.SetPortrait(visible);
        if (surfaces != null)
            foreach (var surface in surfaces)
            {
                if (surface.renderer) surface.renderer.enabled = visible;
                var materials = visible ? surface.speakingMaterials : surface.restingMaterials;
                if (surface.body && materials != null) surface.body.sharedMaterials = materials;
            }
        enabled = visible;
    }
    void LateUpdate()
    {
        if((!actor&&!externalSpeaker&&guestDistress<=0f)||surfaces==null)return;
        if(block==null)block=new MaterialPropertyBlock();
        bool sameLine = !chapterAudio || chapterAudio.CharacterLine == words;
        // Mandarin can become ready after the subtitle starts. Adopt the recording
        // on its first playing frame, and stop following this source on the next line.
        if (chapterAudio && sameLine && voice && voice.isPlaying) recorded = true;
        bool talking = sameLine && (externalSpeaker || (actor && !actor.fallen && (actor.speaking || textRemark))) &&
            (recorded ? voice && voice.isPlaying : Time.unscaledTime < ends);
        float open=0,elapsed=Time.unscaledTime-began;
        if(talking)
        {
            if(recorded)
            {
                if(voice&&voice.isPlaying){
                    voice.GetOutputData(samples,0);float sum=0;foreach(float v in samples)sum+=v*v;
                    float rms=Mathf.Sqrt(sum/samples.Length);
                    voicePeak=Mathf.Max(rms,voicePeak*Mathf.Exp(-Time.unscaledDeltaTime*.5f));
                    // Recorded lines vary in loudness; normalize articulation
                    // per line while keeping genuine silence closed.
                    open=rms>.0003f?Mathf.Clamp01(rms/Mathf.Max(.002f,voicePeak*.85f))*.9f:0;
                }
            }
            else
            {
                // Text-timed articulation includes closed intervals and punctuation rests.
                float pace=Mathf.Max(.16f,(ends-began)/Mathf.Max(1,words.Length));
                int index=Mathf.Clamp((int)(elapsed/pace),0,Mathf.Max(0,words.Length-1));
                bool pause=words.Length==0||char.IsPunctuation(words[index])||char.IsWhiteSpace(words[index]);
                open=pause?0:Mathf.Pow(Mathf.Max(0,Mathf.Sin(elapsed*Mathf.PI*7.2f)),.7f)*(.65f+.25f*Mathf.Sin(elapsed*3.7f));
            }
        }
        MouthWeight=Mathf.MoveTowards(MouthWeight,open,Time.unscaledDeltaTime*(open>MouthWeight?12:16));
        if (externalSpeaker && !talking && MouthWeight <= 0f && Time.timeScale > 0f && !AudioListener.pause)
        {
            EndGuestLine();
            if (guestDistress <= 0f) return;
        }
        if (temporaryActorFace && !talking && MouthWeight <= 0f && Time.unscaledTime >= ends &&
            !(sameLine && chapterAudio && chapterAudio.VoicePlaying))
        {
            temporaryActorFace = false;
            ShowGuestFace(false);
            return;
        }
        float anger=0,worry=0,closed=0;
        if(drama)
        {
            switch(drama.CurrentBeat)
            {
                case Chapter2CouncilDrama.Beat.Hilt:anger=talking?.82f:.28f;break;
                case Chapter2CouncilDrama.Beat.Fire:anger=.65f;break;
                case Chapter2CouncilDrama.Beat.Resolve:case Chapter2CouncilDrama.Beat.Declare:case Chapter2CouncilDrama.Beat.Pledge:case Chapter2CouncilDrama.Beat.Planted:anger=.42f;break;
                case Chapter2CouncilDrama.Beat.Concern:worry=.8f;break;
                case Chapter2CouncilDrama.Beat.EyesClosed:worry=.9f;closed=.75f;break;
                case Chapter2CouncilDrama.Beat.Cold:case Chapter2CouncilDrama.Beat.Expel:anger=1;break;
                case Chapter2CouncilDrama.Beat.Nod:worry=.45f;break;
            }
        }
        else if(talking&&(words.Contains("祖靈")||words.Contains("守護者")))worry=.5f;
        float jaw = MouthWeight;
        if (guestDistress > 0f)
        {
            float wince = .5f + .5f * Mathf.Sin(Time.time * 3.7f);
            worry = guestDistress;
            anger = guestDistress * .38f;
            closed = guestDistress * (.22f + .58f * wince * wince);
            jaw = Mathf.Max(jaw, guestDistress * (.20f + .23f * (1f - wince)));
        }
        AngerWeight=Mathf.MoveTowards(AngerWeight,anger,Time.unscaledDeltaTime*3);
        WorryWeight=Mathf.MoveTowards(WorryWeight,worry,Time.unscaledDeltaTime*3);
        Expression=guestDistress>0f?"痛苦":anger>.5f?"憤怒":worry>.5f?"擔憂":anger>0?"堅定":"平靜";
        foreach(var surface in surfaces)
        {
            if(!surface.renderer||!surface.renderer.sharedMesh)continue;
            UpdateFaceDetail(surface);
            ApplyBodyCut(surface.body, surface.head, surface.origin, surface.right, surface.up, surface.forward, block);
            Set(surface.renderer,Jaw,jaw);Set(surface.renderer,Angry,AngerWeight);
            Set(surface.renderer,Worried,WorryWeight);Set(surface.renderer,Closed,closed);
        }
    }
    static void Set(SkinnedMeshRenderer skin,string shape,float weight){int index=skin.sharedMesh.GetBlendShapeIndex(shape);if(index>=0)skin.SetBlendShapeWeight(index,weight*100);}
    public static void ApplyBodyCut(SkinnedMeshRenderer body, Transform head, Vector3 origin, Vector3 right,
        Vector3 up, Vector3 forward, MaterialPropertyBlock properties)
    {
        if (!body || !head) return;
        body.GetPropertyBlock(properties);
        properties.SetVector("_StoryCutOrigin", head.TransformPoint(origin));
        properties.SetVector("_StoryCutRight", InverseAxis(head.TransformVector(right)));
        properties.SetVector("_StoryCutUp", InverseAxis(head.TransformVector(up)));
        properties.SetVector("_StoryCutForward", InverseAxis(head.TransformVector(forward)));
        properties.SetFloat("_StoryCutEnabled", 1f);
        body.SetPropertyBlock(properties);
    }
    static Vector3 InverseAxis(Vector3 axis)=>axis/Mathf.Max(.00001f,axis.sqrMagnitude);
    void UpdateFaceDetail(Surface surface)
    {
        if (!DetailViewer || !surface.distantFace || !surface.head || !surface.cut || !surface.cut.face) return;
        Mesh current = surface.renderer.sharedMesh;
        if (current != surface.cut.face && current != surface.distantFace) return;
        // Different entry and exit distances prevent rapid switching at the boundary.
        float distance = current == surface.distantFace ? 2.75f : 3.5f;
        bool far = DetailViewer.IsVR && (DetailViewer.view.transform.position - surface.head.position).sqrMagnitude > distance * distance;
        SetFaceMesh(surface, far ? surface.distantFace : surface.cut.face);
    }

    static void SetFaceMesh(Surface surface, Mesh mesh)
    {
        var renderer = surface.renderer;
        if (renderer.sharedMesh == mesh) return;
        if (renderer.updateWhenOffscreen)
        {
            // Unity calculates skinned bounds from the current pose in this mode.
            renderer.sharedMesh = mesh;
            return;
        }
        var bounds = renderer.localBounds;
        renderer.sharedMesh = mesh;
        renderer.localBounds = bounds;
    }
    void OnDisable()
    {
        MouthWeight = 0;
        if (surfaces == null) return;
        foreach (var surface in surfaces)
            if (surface.distantFace && surface.renderer && surface.renderer.sharedMesh == surface.distantFace && surface.cut && surface.cut.face)
                SetFaceMesh(surface, surface.cut.face);
    }
}
