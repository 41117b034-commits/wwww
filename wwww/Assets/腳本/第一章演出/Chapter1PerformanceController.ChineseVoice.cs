using UnityEngine;

public partial class Chapter1PerformanceController
{
    GameChineseVoice chineseSpeech;
    Chapter2SpeechFace speakingFace;
    AudioSource receiverSpeechSource;
    string pendingFaceLine;
    float pendingFaceSeconds;

    static AudioClip WeddingRecording(string line)
    {
        string id;
        switch (line)
        {
            case "你來啦！今天是我們的婚禮，能幫我給客人送酒、分烤魚嗎？": id = "groom_request"; break;
            case "謝謝你。這裡給你留個位子，等一下來跟我們跳。": id = "elder_invites"; break;
            case "這杯我想和新郎一起喝。謝謝你跑這一趟！": id = "bride_toast"; break;
            case "好香！我把烤魚分一半給妹妹。": id = "child_fish"; break;
            case "我們只是辦婚禮，為什麼要這樣對我們？": id = "guest_protest"; break;
            case "來，跟著鼓聲一起踏步。今晚讓祖靈聽見我們的歌。": id = "invite_dance"; break;
            case "今晚一定要喝醉！": id = "party_drink"; break;
            case "願祖靈庇佑新人。": id = "party_bless"; break;
            case "火堆亮起來，祖靈會看見我們的歌聲。": id = "party_fire"; break;
            case "今天是新人的日子，先把煩惱放在山路外吧。": id = "party_trouble"; break;
            case "還有幾位賓客沒有酒，送完再一起跳舞。": id = "drinks_first"; break;
            case "先把食物分給族人，忙完再一起跳舞。": id = "food_first"; break;
            case "朋友，先幫我把酒送給賓客，也把食物分給族人，再一起來跳舞。": id = "both_first"; break;
            case "朋友，今晚人多。跟著橘紅色標記拿酒送給賓客，再跟著黃綠色標記把食物分給族人；忙完再到舞圈一起跳吧。": id = "start_feast"; break;
            case "酒已經送得差不多了，去看看還有沒有族人需要食物。": id = "drinks_done"; break;
            case "我已經拿到酒了，先送給其他人吧。": id = "have_wine"; break;
            case "食物已經分得差不多了，謝謝你。": id = "food_done"; break;
            case "我已經拿到食物了，分給其他人吧。": id = "have_food"; break;
            case "朋友，先幫我把酒送給大家，再一起來跳舞。": id = "help_first"; break;
            case "今天的事，族人不會忘記。": id = "memory"; break;
            case "住手！放開她！": id = "intervene"; break;
            case "不要！放開我！": id = "refuse"; break;
            case DoorwayProtest: id = "bride_protest"; break;
            default: return null;
        }
        return Resources.Load<AudioClip>("Chapter1Voice/Wedding/" + id);
    }

    private void OnEnable() => GameLanguageSettings.Changed += ClearGuestSpeech;

    private void ClearGuestSpeech()
    {
        if (speakingFace) speakingFace.EndGuestLine();
        speakingFace = null;
        pendingFaceLine = null;
        if (receiverSpeechSource) receiverSpeechSource.Stop();
        if (policeDialogueAudio) policeDialogueAudio.Stop();
    }

    private void StartGuestSpeech(Transform actor, string line, float seconds, AudioSource performed)
    {
        if (speakingFace) speakingFace.EndGuestLine();
        pendingFaceLine = null;
        speakingFace = actor ? Chapter1SpeechFaces.For(actor) : null;
        if (!speakingFace) return;
        if (GameLanguageSettings.ChineseVoice && chineseSpeech && chineseSpeech.Busy)
        {
            if (!chineseSpeech.HasAudio)
            {
                pendingFaceLine = line;
                pendingFaceSeconds = seconds;
                return;
            }
            performed = chineseSpeech.Output;
        }
        speakingFace.BeginGuestLine(line, seconds, performed);
    }

    private void UpdatePendingGuestSpeech()
    {
        if (pendingFaceLine == null || !speakingFace || !chineseSpeech) return;
        if (chineseSpeech.Busy && !chineseSpeech.HasAudio) return;
        speakingFace.BeginGuestLine(pendingFaceLine, pendingFaceSeconds,
            chineseSpeech.HasAudio ? chineseSpeech.Output : null);
        pendingFaceLine = null;
    }
    GameChineseVoice ChineseSpeech=>chineseSpeech?chineseSpeech:(chineseSpeech=gameObject.AddComponent<GameChineseVoice>());
    float BeginChineseLine(string speaker,string line,float seconds)
    {
        if(!GameLanguageSettings.ChineseVoice)return seconds;
        if(speaker=="系統"||speaker=="任務"||speaker=="動作"||speaker=="提示")return seconds;
        ChineseSpeech.Speak(speaker,line);
        return ChineseSpeech.HasAudio ? ChineseSpeech.Remaining+.12f : seconds;
    }
}
