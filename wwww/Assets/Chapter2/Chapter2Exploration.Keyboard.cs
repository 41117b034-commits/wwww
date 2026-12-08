using UnityEngine;
using UnityEngine.UI;

public sealed partial class Chapter2Exploration
{
    const int CandidatesPerPage = 5;
    static readonly string[] ZhuyinRows = { "ㄅㄉˇˋㄓˊ˙ㄚㄞㄢㄦ", "ㄆㄊㄍㄐㄔㄗㄧㄛㄟㄣ", "ㄇㄋㄎㄑㄕㄘㄨㄜㄠㄤ", "ㄈㄌㄏㄒㄖㄙㄩㄝㄡㄥ" };
    readonly Chapter2Zhuyin zhuyin = new Chapter2Zhuyin();
    readonly Button[] candidateButtons = new Button[CandidatesPerPage];
    readonly Text[] candidateLabels = new Text[CandidatesPerPage];
    Button keyboardToggle, previousPage, nextPage;
    Text toggleLabel, chatTime;
    CanvasGroup keyboardKeys;
    bool keyboardOpen, layoutVR;
    int candidatePage;
    string keyboardHint;
    bool CanEditDraft => Active && current && RemainingSeconds > 0 && !WaitingForReply;

    void SetKeyboardVisible(bool visible)
    {
        if (visible && !keyboardKeys) CreateZhuyinKeyboard();
        keyboardOpen = visible;
        if (keyboardKeys) keyboardKeys.gameObject.SetActive(visible);
        toggleLabel.text = visible ? "收起鍵盤" : "注音鍵盤";
        ApplyChatLayout();
        if (visible) RefreshKeyboard();
    }

    static void Area(Component component, float left, float bottom, float right, float top)
    {
        var rect = (RectTransform)component.transform;
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    void ApplyChatLayout()
    {
        layoutVR = chapter.player.IsVR;
        closeLabel.text = layoutVR ? "左手 X　離開" : "離開";
        sendLabel.text = layoutVR ? "右手 A　送出" : "送出";
        if (keyboardOpen)
        {
            Area(panel.transform, layoutVR ? .13f : .075f, .055f, layoutVR ? .87f : .925f, .925f);
            Area(title, .03f, .92f, .39f, .985f);
            Area(chatTime, .39f, .92f, .64f, .985f);
            Area(keyboardToggle, .65f, .92f, .80f, .985f);
            Area(close, .815f, .92f, .97f, .985f);
            Area(scroll, .03f, .755f, .97f, .907f);
            Area(input, .03f, .659f, .785f, .743f);
            Area(send, .80f, .659f, .97f, .743f);
            Area(status, .035f, .602f, .965f, .656f);
        }
        else
        {
            if (layoutVR) Area(panel.transform, .17f, .22f, .83f, .76f);
            else Area(panel.transform, .10f, .025f, .90f, .46f);
            Area(title, .035f, .87f, .39f, .985f);
            Area(chatTime, .40f, .87f, .68f, .985f);
            Area(keyboardToggle, .71f, .864f, .965f, .985f);
            Area(scroll, .035f, .43f, .965f, .85f);
            Area(input, .035f, .275f, .965f, .41f);
            Area(status, .035f, .163f, .965f, .273f);
            Area(close, .035f, .025f, .48f, .16f);
            Area(send, .52f, .025f, .965f, .16f);
        }
    }

    void CreateZhuyinKeyboard()
    {
        var board = Box(panel.transform, "Zhuyin keyboard", new Vector2(.028f, .023f), new Vector2(.972f, .60f), new Color(.04f, .075f, .062f));
        board.GetComponent<Image>().raycastTarget = false;
        keyboardKeys = board.gameObject.AddComponent<CanvasGroup>();
        previousPage = Key(board, "Previous candidates", "上頁", 0f, .10f, 0, out _);
        previousPage.onClick.AddListener(() => TurnPage(-1));
        nextPage = Key(board, "Next candidates", "下頁", .90f, 1f, 0, out _);
        nextPage.onClick.AddListener(() => TurnPage(1));
        for (int i = 0; i < CandidatesPerPage; i++)
        {
            int slot = i;
            candidateButtons[i] = Key(board, "Candidate " + (i + 1), "", .10f + i * .16f, .10f + (i + 1) * .16f, 0, out candidateLabels[i]);
            candidateButtons[i].onClick.AddListener(() => SelectCandidate(slot));
        }
        var pointer = ChapterVRMenuPointer.For(chapter.ui.canvas);
        for (int row = 0; row < ZhuyinRows.Length; row++)
        {
            string symbols = ZhuyinRows[row];
            for (int i = 0; i < symbols.Length; i++)
            {
                char symbol = symbols[i];
                var key = Key(board, "Zhuyin " + symbol, symbol.ToString(), (float)i / symbols.Length,
                    (float)(i + 1) / symbols.Length, row + 1, out var label);
                if ("ˊˇˋ˙".IndexOf(symbol) >= 0) label.color = new Color(1f, .84f, .52f);
                key.onClick.AddListener(() => TypeSymbol(symbol));
                pointer.RegisterTypingKey(key);
            }
        }
        string[] editing = { "一聲", "空格", "，", "。", "？", "退格" };
        for (int i = 0; i < editing.Length; i++)
        {
            string action = editing[i];
            var key = Key(board, "Edit " + action, action, (float)i / editing.Length, (float)(i + 1) / editing.Length, 5, out _);
            key.onClick.AddListener(() => EditQuestion(action));
            if (action == "一聲") pointer.RegisterTypingKey(key);
        }
    }

    Button Key(Transform board, string name, string glyph, float left, float right, int row, out Text label)
    {
        float bottom = 1f - (row + 1) / 6f;
        var key = Button(board, name, new Vector2(left + .0025f, bottom + .008f), new Vector2(right - .0025f, bottom + 1f / 6f - .008f), out label);
        label.text = glyph;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = label.fontSize = row == 0 ? 28 : 34;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        key.image.color = Color.white;
        var colors = key.colors;
        colors.normalColor = row == 0 ? new Color(.35f, .29f, .17f) : new Color(.16f, .24f, .20f);
        colors.highlightedColor = colors.selectedColor = new Color(.40f, .37f, .22f);
        colors.pressedColor = new Color(.55f, .45f, .25f);
        colors.disabledColor = new Color(.14f, .17f, .15f);
        key.colors = colors;
        key.navigation = new Navigation { mode = Navigation.Mode.None };
        return key;
    }

    void TypeSymbol(char symbol)
    {
        if (!CanEditDraft || !keyboardOpen) return;
        zhuyin.Type(symbol);
        candidatePage = 0;
        RefreshKeyboard();
    }

    void EditQuestion(string action)
    {
        if (!CanEditDraft || !keyboardOpen) return;
        if (action == "一聲") { TypeSymbol('ˉ'); return; }
        if (action == "退格")
        {
            if (zhuyin.Composing) zhuyin.Backspace();
            else input.Edit("", true);
        }
        else if (!zhuyin.Composing && !input.Edit(action == "空格" ? " " : action))
        {
            keyboardHint = "問題最多 240 字。";
            return;
        }
        candidatePage = 0;
        RefreshKeyboard();
    }

    void TurnPage(int direction)
    {
        if (!CanEditDraft) return;
        candidatePage = Mathf.Clamp(candidatePage + direction, 0, Mathf.Max(0, (zhuyin.Candidates.Count - 1) / CandidatesPerPage));
        RefreshKeyboard();
    }

    void SelectCandidate(int slot)
    {
        int index = candidatePage * CandidatesPerPage + slot;
        if (!CanEditDraft || !keyboardOpen || index >= zhuyin.Candidates.Count) return;
        var candidate = zhuyin.Candidates[index];
        if (!input.Edit(candidate.word)) { keyboardHint = "問題最多 240 字，請先縮短問題。"; return; }
        zhuyin.Accept(candidate);
        candidatePage = 0;
        RefreshKeyboard();
    }

    void RefreshKeyboard()
    {
        if (!zhuyin.Composing && zhuyin.Predict(input.text, input.InsertionIndex)) candidatePage = 0;
        if (zhuyin.Composing)
            keyboardHint = zhuyin.Display + (zhuyin.Candidates.Count == 0 ? "　請繼續拼音或退格。" : "　可以繼續拼音，或點選字詞。");
        else if (zhuyin.Candidates.Count > 0)
            keyboardHint = "接下來可能想打的字詞，點選即可接在游標處。";
        else
            keyboardHint = layoutVR ? "用任一手對準按鍵，扣放扳機可連打注音，再選整個詞。聲調可省略。" : "可連打多字注音，再點選整個詞。聲調可省略。";
        int first = candidatePage * CandidatesPerPage;
        previousPage.interactable = first > 0;
        nextPage.interactable = first + CandidatesPerPage < zhuyin.Candidates.Count;
        float firstWidth = first < zhuyin.Candidates.Count && zhuyin.Candidates[first].word.Length > 4 ? .32f : .16f;
        float otherWidth = (.80f - firstWidth) / (CandidatesPerPage - 1);
        float left = .10f;
        for (int i = 0; i < CandidatesPerPage; i++)
        {
            int index = first + i;
            bool present = index < zhuyin.Candidates.Count;
            float right = left + (i == 0 ? firstWidth : otherWidth);
            Area(candidateButtons[i], left + .0025f, 1f - 1f / 6f + .008f, right - .0025f, 1f - .008f);
            candidateLabels[i].text = present ? zhuyin.Candidates[index].word : "";
            candidateButtons[i].gameObject.SetActive(present);
            left = right;
        }
    }
}
