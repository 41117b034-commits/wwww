using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

// Three-minute free roam. Every daytime character can be approached.
public sealed partial class Chapter2Exploration : MonoBehaviour
{
    public Chapter2Controller chapter;
    public float interactionRadius = 3f;
    [Header("跳過自由探索")]
    public bool allowSkipExploration = true;
    bool skipRequested;
    RectTransform skipPrompt;
    public bool Active { get; private set; }
    public bool ChatOpen => current;
    public bool WaitingForReply => (client && client.Busy) || (pendingQuestion != null && LastError == null);
    public bool WaitingForAudio => waitStarted >= 0;
    public Chapter2LocalDialogue DialogueClient => client;
    public float RemainingSeconds => Active ? Mathf.Max(0, deadline - (WaitingForAudio ? waitStarted : ChapterExitMenu.StoryTime)) : 0;
    public Chapter2AmbientNPC Nearest { get; private set; }
    public Chapter2AmbientNPC Current => current;
    public string LastReply { get; private set; }
    public string LastError { get; private set; }
    public InputField QuestionInput => input;
    public int ParticipantCount => participants.Length;
    Chapter2AmbientNPC[] participants = new Chapter2AmbientNPC[0];
    readonly Dictionary<Chapter2AmbientNPC, List<Chapter2LocalDialogue.Message>> histories = new Dictionary<Chapter2AmbientNPC, List<Chapter2LocalDialogue.Message>>();
    readonly List<Chapter2GreetingBubble> greetings = new List<Chapter2GreetingBubble>();
    Chapter2AmbientNPC current;
    Chapter2LocalDialogue client;
    Chapter3SeediqVoice replyVoice, nextVoice;
    float waitStarted = -1;
    int queuedThrough, spokenThrough;
    string queuedText;
    bool speechFailed;
    readonly Queue<string> sentences = new Queue<string>();
    List<Chapter2LocalDialogue.Message> pendingHistory;
    AudioClip speakingClip;
    int shownCharacters = -1;
    GameObject panel;
    Button send, close;
    Text title, transcript, status, timer, skipLabel, closeLabel, sendLabel;
    ScrollRect scroll;
    Chapter2QuestionInput input;
    float deadline, answerVisibleUntil;
    int conversationVersion;
    string pendingQuestion;
    Keyboard imeKeyboard;
    bool imeComposing;
    int lastCompositionFrame = -10;

    public void PrepareDialogue()
    {
        if (client) return;
        client = Chapter2LocalDialogue.ClaimForest(transform);
        if (client) return;
        client = GetComponent<Chapter2LocalDialogue>();
        if (!client) client = gameObject.AddComponent<Chapter2LocalDialogue>();
        client.StartCoroutine(client.PrepareForest());
    }
    void EnsureUI()
    {
        if (panel) return;
        var parent = chapter.ui.canvas.transform;
        var statusArea = chapter.ui.StatusArea;
        var timerBox = Box(statusArea, "Exploration timer", new Vector2(.68f, .89f), new Vector2(.98f, .975f), new Color(.025f, .04f, .035f, .90f));
        timerBox.GetComponent<Image>().raycastTarget = false;
        timer = Label(timerBox, "探索時間", 28, new Vector2(.04f, 0), new Vector2(.96f, 1), TextAnchor.MiddleCenter);
        timer.color = new Color(.93f, .83f, .6f);
        skipPrompt = Box(statusArea, "Skip free exploration", new Vector2(.68f, .795f), new Vector2(.98f, .885f), new Color(.18f, .25f, .2f, 1));
        skipPrompt.GetComponent<Image>().raycastTarget = false;
        skipLabel = Label(skipPrompt, SkipPromptText, 26, new Vector2(.03f, .04f), new Vector2(.97f, .96f), TextAnchor.MiddleCenter);
        skipLabel.resizeTextForBestFit = true; skipLabel.resizeTextMinSize = 18; skipLabel.resizeTextMaxSize = 26;
        panel = Box(parent, "Roadside conversation", new Vector2(.10f, .025f), new Vector2(.90f, .46f), new Color(.025f, .04f, .035f, .96f)).gameObject;
        title = Label(panel.transform, "", 30, new Vector2(.035f, .87f), new Vector2(.965f, .98f), TextAnchor.MiddleLeft);
        title.color = new Color(.91f, .79f, .51f);
        chatTime = Label(panel.transform, "", 21, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
        keyboardToggle = Button(panel.transform, "Toggle Zhuyin keyboard", Vector2.zero, Vector2.one, out toggleLabel);
        toggleLabel.fontSize = 23;
        keyboardToggle.onClick.AddListener(() => SetKeyboardVisible(!keyboardOpen));
        close = Button(panel.transform, "Leave conversation", new Vector2(.035f, .025f), new Vector2(.48f, .16f), out closeLabel);
        closeLabel.text = "離開"; closeLabel.fontSize = 23; close.onClick.AddListener(CloseChat);
        var viewport = Box(panel.transform, "Conversation history", new Vector2(.035f, .43f), new Vector2(.965f, .85f), new Color(.01f, .02f, .016f, .55f));
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.horizontal = false; scroll.scrollSensitivity = 28;
        transcript = Label(viewport, "", 27, Vector2.zero, Vector2.one, TextAnchor.UpperLeft);
        var content = transcript.rectTransform;
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
        content.offsetMin = new Vector2(14, 0); content.offsetMax = new Vector2(-14, 0);
        transcript.verticalOverflow = VerticalWrapMode.Overflow;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        var field = Box(panel.transform, "Question input", new Vector2(.035f, .275f), new Vector2(.965f, .41f), new Color(.12f, .16f, .14f, 1));
        input = field.gameObject.AddComponent<Chapter2QuestionInput>(); input.targetGraphic = field.GetComponent<Image>();
        var value = Label(field, "", 26, new Vector2(.025f, .04f), new Vector2(.975f, .96f), TextAnchor.MiddleLeft);
        var placeholder = Label(field, "你想問什麼？", 25, new Vector2(.025f, .04f), new Vector2(.975f, .96f), TextAnchor.MiddleLeft);
        placeholder.color = new Color(.72f, .76f, .7f, .8f);
        input.textComponent = value; input.placeholder = placeholder; input.characterLimit = 240; input.lineType = InputField.LineType.MultiLineSubmit;
        input.Clicked = () => { if (chapter.player.IsVR && CanEditDraft && !keyboardOpen) SetKeyboardVisible(true); };
        input.onSubmit.AddListener(SubmitFromInput);
        send = Button(panel.transform, "Send question", new Vector2(.52f, .025f), new Vector2(.965f, .16f), out sendLabel);
        sendLabel.text = "送出"; send.onClick.AddListener(() => SubmitFromInput(input.text));
        status = Label(panel.transform, "", 21, new Vector2(.035f, .163f), new Vector2(.965f, .273f), TextAnchor.MiddleLeft);
        status.resizeTextForBestFit=true; status.resizeTextMinSize=17; status.resizeTextMaxSize=23;
        panel.SetActive(false); ShowExplorationControls(false);
        // Fade and authored story cards must stay above the temporary dialogue.
        chapter.ui.fade.transform.SetAsLastSibling(); chapter.ui.endingPanel.transform.SetAsLastSibling();
    }

    public IEnumerator Explore(float seconds)
    {
        PrepareDialogue();
        EnsureUI();
        zhuyin.Prepare();
        chapter.forestEscort.BeginExploration();
        participants = chapter.dayGroup.GetComponentsInChildren<Chapter2AmbientNPC>(false);
        if (greetings.Count == 0) foreach (var npc in participants) greetings.Add(Chapter2GreetingBubble.Create(this, npc));
        chapter.ui.fade.transform.SetAsLastSibling(); chapter.ui.endingPanel.transform.SetAsLastSibling();
        skipRequested = false; Active = true; deadline = ChapterExitMenu.StoryTime + Mathf.Max(1, seconds); answerVisibleUntil = 0;
        chapter.routeGuide.GuidanceEnabled = false;
        chapter.ui.objective.text = "自由探索，認識林間的人們";
        chapter.ui.hint.text = "";
        chapter.player.canMove = true; chapter.player.canLook = true;
        ShowExplorationControls(true);
        while (Active && !skipRequested && RemainingSeconds > 0) yield return null;
        if (!Active) yield break;
        HideGreetings();
        // A request already sent may finish. No new question can extend the timer.
        while (Active && !skipRequested && (WaitingForReply || shownCharacters >= 0 || ChapterExitMenu.StoryTime < answerVisibleUntil)) yield return null;
        if (!Active) yield break;
        CloseChat(); Active = false; Nearest = null; ShowExplorationControls(false);
        chapter.ui.hint.text = "探索結束，準備跟隨族人前往巨木。";
    }
    void Update()
    {
        if (ChapterExitMenu.BlocksInput) return;
        TrackInputComposition();
        if (!Active || !panel) return;
        var player = chapter.player;
        skipPrompt.gameObject.SetActive(allowSkipExploration && !current && !skipRequested);
        var keyboard = Keyboard.current;
        bool keyboardSkip = keyboard != null && !current && !input.isFocused && !imeComposing &&
            string.IsNullOrEmpty(Input.compositionString) && Time.frameCount > lastCompositionFrame + 1 &&
            keyboard.bKey.wasPressedThisFrame;
        if (allowSkipExploration && !current && (keyboardSkip || player.Buttons.BPressed))
        { SkipExploration(); return; }
        float remaining = RemainingSeconds;
        timer.text = remaining > 0 ? $"自由探索  {Mathf.CeilToInt(remaining) / 60:00}:{Mathf.CeilToInt(remaining) % 60:00}" : "探索結束，準備出發";
        if (current)
        {
            HideGreetings();
            if (player.Buttons.XPressed || keyboard?.escapeKey.wasPressedThisFrame == true) { CloseChat(); return; }
            if (!current.isActiveAndEnabled || Distance(current) > interactionRadius + .05f) { CloseChat(); return; }
            UpdateReplyPlayback();
            if (layoutVR != player.IsVR) SetKeyboardVisible(player.IsVR || zhuyin.Composing);
            if (keyboardOpen && zhuyin.Predict(input.text, input.InsertionIndex))
            {
                candidatePage = 0;
                RefreshKeyboard();
            }
            chatTime.text = timer.text;
            input.interactable = remaining > 0 && !WaitingForReply;
            send.interactable = input.interactable && !zhuyin.Composing && !string.IsNullOrWhiteSpace(input.text);
            if (keyboardKeys) keyboardKeys.interactable = input.interactable;
            if (player.RightPrimaryPressed && send.interactable) SubmitFromInput(input.text);
            status.text = remaining <= 0 ? "探索時間已結束，等回應後出發。" :
                WaitingForAudio ? (queuedThrough == 0 ? "等待回答中，探索計時已暫停。" : "準備語音中，探索計時已暫停。") :
                WaitingForReply ? (player.IsVR ? "聆聽回答中，按 X 可離開。" : "聆聽回答中，點選「離開」可結束交談。") : keyboardOpen ? keyboardHint :
                zhuyin.Composing ? "點「注音鍵盤」繼續選字。" : "輸入問題後選擇「送出」。";
            return;
        }
        Nearest = null; float best = interactionRadius;
        Chapter2AmbientNPC nearby = null; float nearestDistance = interactionRadius;
        if (remaining > 0)
        {
            foreach (var bubble in greetings)
            {
                var npc = bubble.Npc;
                if (!npc) continue;
                float distance = Distance(npc);
                bool inRange = npc.isActiveAndEnabled && distance <= interactionRadius;
                bool visible = bubble.PlaceAndShow(inRange);
                if (inRange && distance <= nearestDistance) { nearby = npc; nearestDistance = distance; }
                if (visible && distance <= best) { best = distance; Nearest = npc; }
            }
        }
        else HideGreetings();
        if (player.IsVR && !Nearest) Nearest = nearby;
        skipLabel.text = SkipPromptText;
        if (Nearest && (player.RightPrimaryPressed || Chapter2Player.Key(Chapter2Player.KeyControlName.E) || (player.IsVR && player.ActionPressed)))
            TryOpen(Nearest);
    }
    string SkipPromptText => chapter.player.IsVR ? "右手 B 跳過自由探索" : "按 B 跳過自由探索";
    public void SkipExploration()
    {
        if (!allowSkipExploration || !Active || current || skipRequested) return;
        skipRequested = true; deadline = ChapterExitMenu.StoryTime; answerVisibleUntil = 0;
        // Invalidate callbacks and cancel pending replies before the normal coroutine cleanup.
        CloseChat(); HideGreetings();
        if (skipPrompt) skipPrompt.gameObject.SetActive(false);
    }
    void ShowExplorationControls(bool visible)
    {
        if (timer) timer.transform.parent.gameObject.SetActive(visible);
        if (skipPrompt) skipPrompt.gameObject.SetActive(visible && allowSkipExploration);
    }
    void HideGreetings()
    {
        foreach (var bubble in greetings) if (bubble) bubble.PlaceAndShow(false);
        Nearest = null;
    }
    float Distance(Chapter2AmbientNPC npc) => Vector3.Distance(new Vector3(chapter.player.transform.position.x, 0, chapter.player.transform.position.z), new Vector3(npc.transform.position.x, 0, npc.transform.position.z));
    public static string DisplayName(Chapter2AmbientNPC npc)
    {
        return npc.GetComponent<Chapter2Actor>().DisplayName;
    }
    void TrackInputComposition()
    {
        if (imeKeyboard != Keyboard.current)
        {
            if (imeKeyboard != null) imeKeyboard.onIMECompositionChange -= OnCompositionChanged;
            imeKeyboard = Keyboard.current; imeComposing = false;
            if (imeKeyboard != null) imeKeyboard.onIMECompositionChange += OnCompositionChanged;
        }
        if (imeComposing || !string.IsNullOrEmpty(Input.compositionString))
            lastCompositionFrame = Time.frameCount;
    }
    void OnCompositionChanged(IMECompositionString composition)
    {
        imeComposing = composition.Count > 0;
        lastCompositionFrame = Time.frameCount;
    }
    void SubmitFromInput(string question)
    {
        // IME may clear its composition on the same Enter that confirms a character.
        // Use the field's submit event, not end-edit: clicking away must not send.
        if (zhuyin.Composing || imeComposing || !string.IsNullOrEmpty(Input.compositionString) ||
            Time.frameCount <= lastCompositionFrame + 1 || !SubmitQuestion(question))
            StartCoroutine(RefocusQuestionInput());
    }
    IEnumerator RefocusQuestionInput()
    {
        // InputField deactivates after invoking onSubmit; reactivate on the next frame.
        int version = conversationVersion;
        yield return null;
        if (version == conversationVersion && CanEditDraft && !chapter.player.IsVR && !keyboardOpen)
        { input.interactable = true; input.ActivateInputField(); }
    }
    public bool TryOpen(Chapter2AmbientNPC npc)
    {
        if (!Active || RemainingSeconds <= 0 || !npc || Distance(npc) > interactionRadius || System.Array.IndexOf(participants, npc) < 0) return false;
        CloseChat(); conversationVersion++; current = npc;
        if (!histories.ContainsKey(npc)) histories[npc] = new List<Chapter2LocalDialogue.Message>();
        current.ConversationPartner = chapter.player.view.transform;
        chapter.player.canMove = false; chapter.player.canLook = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        var actor = npc.GetComponent<Chapter2Actor>();
        float eyeHeight = actor.Rig && actor.Rig.Head
            ? actor.Rig.Head.position.y - npc.transform.position.y + .07f
            : (actor.isChild ? 1.38f : 2.06f);
        chapter.player.BeginConversationView(npc.transform, eyeHeight);
        title.text = DisplayName(npc); input.ClearDraft(); LastError = null; LastReply = null; pendingQuestion = null;
        chapter.ui.hint.text = "";
        panel.SetActive(true); HideGreetings(); RefreshTranscript();
        timer.transform.parent.gameObject.SetActive(false);
        SetKeyboardVisible(chapter.player.IsVR);
        input.interactable = true;
        send.interactable = false;
        if (!chapter.player.IsVR) input.ActivateInputField();
        return true;
    }
    public bool SubmitQuestion(string question)
    {
        question = question?.Trim();
        if (!CanEditDraft || zhuyin.Composing || string.IsNullOrWhiteSpace(question)) return false;
        if (question.Length > 240) question = question.Substring(0, 240);
        if (keyboardOpen) SetKeyboardVisible(false);
        StopReply();
        LastReply = null; LastError = null; pendingQuestion = question; input.ClearDraft(); RefreshTranscript();
        var speaker = current; int version = conversationVersion;
        var turn = new List<Chapter2LocalDialogue.Message>(histories[speaker]);
        HoldClock(true);
        bool CurrentTurn() => Active && current == speaker && version == conversationVersion;
        client.StartCoroutine(client.Ask(speaker, turn, question, (answer, error) =>
        {
            if (!CurrentTurn()) return;
            if (!string.IsNullOrEmpty(error) || string.IsNullOrWhiteSpace(answer))
            {
                // An interrupted stream must not become the next question's conversation history.
                StopReply();
                LastError = error ?? "這次沒有收到回答，請再試一次。";
                answerVisibleUntil = ChapterExitMenu.StoryTime + 5f;
                RefreshTranscript();
                StartCoroutine(RefocusQuestionInput());
                return;
            }
            pendingHistory = turn;
            EnqueueSentences(answer, true);
        }, partial => { if (CurrentTurn()) EnqueueSentences(partial, false); }));
        return true;
    }

    void HoldClock(bool hold)
    {
        if (hold == WaitingForAudio) return;
        float now = ChapterExitMenu.StoryTime;
        if (hold) waitStarted = now;
        else { deadline += now - waitStarted; waitStarted = -1; }
    }

    // Each callback contains the entire text so far. Never synthesize a fragment twice.
    void EnqueueSentences(string text, bool final)
    {
        text = text.TrimStart();
        for (int i = queuedThrough; i < text.Length; ++i)
        {
            bool end = "。！？!?\n".IndexOf(text[i]) >= 0;
            if (!end && !(final && i == text.Length - 1)) continue;
            var line = text.Substring(queuedThrough, i + 1 - queuedThrough);
            if (string.IsNullOrWhiteSpace(line)) continue;
            sentences.Enqueue(line);
            queuedThrough = i + 1;
            queuedText = text.Substring(0,queuedThrough);
        }
    }

    void UpdateReplyPlayback()
    {
        if (!WaitingForReply || pendingQuestion == null) return;
        var source = chapter.chapterAudio.CharacterOutput;
        if (!replyVoice) replyVoice = source.gameObject.AddComponent<Chapter3SeediqVoice>();
        if (replyVoice.CurrentLine == null && sentences.Count != 0)
            replyVoice.SpeakReply(DisplayName(current), sentences.Dequeue(), source);

        // Prepare at most one sentence ahead. Only the current sentence can own the audio output.
        if (GameLanguageSettings.ChineseVoice && sentences.Count != 0 && (!nextVoice || nextVoice.CurrentLine == null))
        {
            if (!nextVoice) nextVoice = source.gameObject.AddComponent<Chapter3SeediqVoice>();
            nextVoice.SpeakReply(DisplayName(current), sentences.Dequeue(), source, true);
        }

        var actor = current.GetComponent<Chapter2Actor>();
        bool playing = replyVoice.HasAudio && replyVoice.Speaking;
        actor.speaking = playing;
        if (playing)
        {
            HoldClock(false);
            LastReply = queuedText;
            if (speakingClip != source.clip)
            {
                speakingClip = source.clip;
                Chapter1SpeechFaces.For(actor.transform)?.BeginExplorationReply(replyVoice.CurrentLine, source);
            }
            int count = spokenThrough + replyVoice.VisibleReplyCharacters;
            if (count > shownCharacters) { shownCharacters = count; RefreshTranscript(); }
            return;
        }
        if (replyVoice.Busy) { HoldClock(true); return; }
        if (replyVoice.CurrentLine != null)
        {
            if (!speakingClip || !string.IsNullOrEmpty(replyVoice.LastError)) speechFailed = true;
            spokenThrough += replyVoice.CurrentLine.Length;
            shownCharacters = spokenThrough;
            replyVoice.Stop();
            speakingClip = null;
            if (nextVoice && nextVoice.CurrentLine != null)
            {
                (replyVoice,nextVoice) = (nextVoice,replyVoice);
                replyVoice.ReleaseReply();
            }
            RefreshTranscript();
        }
        if (pendingHistory == null || replyVoice.CurrentLine != null || sentences.Count > 0)
        {
            HoldClock(true);
            return;
        }
        LastReply = pendingHistory[pendingHistory.Count - 1].content;
        answerVisibleUntil = ChapterExitMenu.StoryTime + (speechFailed ? Mathf.Clamp(LastReply.Length * .1f + 2f, 5f, 13f) : 1.5f);
        if (speechFailed) LastError = "部分語音無法播放，請閱讀文字回答。";
        StopReply();
        pendingQuestion = null;
        RefreshTranscript();
        StartCoroutine(RefocusQuestionInput());
    }
    void StopReply()
    {
        HoldClock(false);
        if (replyVoice && replyVoice.CurrentLine != null) replyVoice.Stop();
        if (nextVoice && nextVoice.CurrentLine != null) nextVoice.Stop();
        if (current)
        {
            if (pendingHistory != null) histories[current] = pendingHistory;
            current.GetComponent<Chapter2Actor>().speaking = false;
            current.GetComponent<Chapter2SpeechFace>()?.EndTextRemark();
        }
        pendingHistory = null;
        sentences.Clear();
        queuedThrough = spokenThrough = 0;
        queuedText = null;
        speechFailed = false;
        shownCharacters = -1;
        speakingClip = null;
    }
    void RefreshTranscript()
    {
        if (!current) return;
        var text = new StringBuilder();
        var history = histories[current];
        for (int i = 0; i < history.Count; i++)
        {
            var message = history[i];
            text.Append(message.role == "user" ? "你：" : DisplayName(current) + "：");
            text.Append(message.content);
            text.AppendLine(); text.AppendLine();
        }
        if (pendingQuestion != null)
        {
            text.AppendLine("你：" + pendingQuestion);
            if (shownCharacters > 0 && !string.IsNullOrEmpty(queuedText))
            {
                text.Append(DisplayName(current)).Append("：");
                text.Append(queuedText, 0, Mathf.Min(shownCharacters, queuedText.Length)).AppendLine();
            }
            else if (LastError == null) text.AppendLine("……");
        }
        if (LastError != null) text.AppendLine("（" + LastError + "）");
        if (text.Length == 0) text.Append("你可以詢問眼前的環境、生活，或任何想聊的事情。");
        transcript.text = text.ToString(); Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = 0;
    }
    public void CloseChat()
    {
        zhuyin.Clear();
        candidatePage = 0;
        keyboardOpen = false;
        conversationVersion++;
        if (chapter && chapter.player) chapter.player.EndConversationView();
        StopReply();
        if (current) current.ConversationPartner = null;
        current = null; pendingQuestion = null; answerVisibleUntil = 0;
        if (client && client.Busy) client.CancelRequest();
        if (panel) { panel.SetActive(false); input.ClearDraft(); }
        if (timer) timer.transform.parent.gameObject.SetActive(Active);
        if (Active && chapter)
        { chapter.player.canMove = true; chapter.player.canLook = true; chapter.ui.hint.text = ""; }
    }
    public void CancelExploration()
    {
        CloseChat(); Active = false; Nearest = null;
        if (client) client.CancelRequest();
        HideGreetings(); ShowExplorationControls(false);
    }
    void OnDisable()
    {
        if (imeKeyboard != null) imeKeyboard.onIMECompositionChange -= OnCompositionChanged;
        imeKeyboard = null; imeComposing = false;
        CancelExploration();
    }
    Text Label(Transform parent, string words, int size, Vector2 min, Vector2 max, TextAnchor align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text)); var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false);
        r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
        var t = go.GetComponent<Text>(); t.font = chapter.ui.font; t.fontSize = size; t.color = Color.white; t.text = words; t.alignment = align;
        t.supportRichText = false; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; return t;
    }
    RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image)); var r = go.GetComponent<RectTransform>(); r.SetParent(parent, false);
        r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero; go.GetComponent<Image>().color = color; return r;
    }
    Button Button(Transform parent, string name, Vector2 min, Vector2 max, out Text label)
    {
        var r = Box(parent, name, min, max, new Color(.18f, .25f, .2f, 1)); var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = r.GetComponent<Image>();
        label = Label(r, "", 27, new Vector2(.03f, .04f), new Vector2(.97f, .96f), TextAnchor.MiddleCenter); return b;
    }
}
