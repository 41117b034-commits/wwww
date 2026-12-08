using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Unity clears its selection on deselect. A laser or mouse press on a key
// must still edit the exact range the player selected in the question field.
public sealed class Chapter2QuestionInput : InputField
{
    public System.Action Clicked;
    int anchor, focus;
    public int InsertionIndex => Mathf.Clamp(isFocused ? Mathf.Min(selectionAnchorPosition, selectionFocusPosition) :
        Mathf.Min(anchor, focus), 0, text.Length);

    public override void OnPointerClick(PointerEventData data)
    {
        base.OnPointerClick(data);
        if (data.button == PointerEventData.InputButton.Left) Clicked?.Invoke();
    }

    public override void OnDeselect(BaseEventData data)
    {
        if (isFocused) RememberSelection();
        base.OnDeselect(data);
    }

    void RememberSelection()
    {
        anchor = selectionAnchorPosition;
        focus = selectionFocusPosition;
    }

    public void ClearDraft()
    {
        text = "";
        anchor = focus = 0;
        caretPosition = 0;
    }

    public bool Edit(string insertion, bool backspace = false)
    {
        if (!interactable) return false;
        if (isFocused) RememberSelection();
        int start = Mathf.Clamp(Mathf.Min(anchor, focus), 0, text.Length);
        int end = Mathf.Clamp(Mathf.Max(anchor, focus), start, text.Length);
        if (backspace && start == end && start > 0)
        {
            start--;
            if (start > 0 && char.IsLowSurrogate(text[start]) && char.IsHighSurrogate(text[start - 1])) start--;
        }
        if (characterLimit > 0 && text.Length - (end - start) + insertion.Length > characterLimit) return false;
        text = text.Remove(start, end - start).Insert(start, insertion);
        anchor = focus = start + insertion.Length;
        caretPosition = focus;
        return true;
    }
}
