using UnityEngine;
using UnityEngine.UI;

// Shared colours, type and hit targets for the village practice board and chapter exit.
internal static class VillageUI
{
    internal static readonly Color Pine = new Color(.055f,.135f,.116f,.965f);
    internal static readonly Color Gold = new Color(.96f,.805f,.515f);
    internal static readonly Color Paper = new Color(1,.94f,.8f);
    static Font font;

    internal static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.gameObject.layer = LayerMask.NameToLayer("UI");
        r.SetParent(parent,false);
        r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f;
        r.sizeDelta = new Vector2(width,height);
        r.anchoredPosition = new Vector2(x,y);
        return r;
    }

    internal static Image Fill(RectTransform r, Color color, bool hit=false)
    {
        var image = r.gameObject.AddComponent<Image>();
        image.raycastTarget = hit;
        image.color = color;
        image.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        return image;
    }

    internal static Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color)
    {
        var label = Box(parent,"文字",x,y,w,h).gameObject.AddComponent<Text>();
        if(!font) font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft JhengHei","Microsoft YaHei","Noto Sans CJK TC","Arial"},40);
        label.font=font;
        label.text=text; label.fontSize=size;
        label.resizeTextForBestFit=true; label.resizeTextMinSize=Mathf.Max(14,size-9); label.resizeTextMaxSize=size;
        label.alignment=TextAnchor.MiddleCenter;
        label.color=color; label.raycastTarget=false;
        label.gameObject.AddComponent<GameDialogueOverlayGraphic>();
        return label;
    }

    internal static RectTransform Panel(Transform parent,string name,float x,float y,float w,float h)
    {
        var r=Box(parent,name,x,y,w,h);
        Fill(r,Gold);
        var inside=Box(r,"底色",0,0,w-5,h-5);
        Fill(inside,Pine);
        return r;
    }

    internal static Button Action(Transform parent,string name,string text,float x,float y,float w,float h,
        UnityEngine.Events.UnityAction click,bool primary=false, bool back=false)
    {
        var r=Panel(parent,name,x,y,w,h);
        var image=r.GetChild(0).GetComponent<Image>();
        image.raycastTarget=true;
        image.color=primary ? Gold : Pine;
        var label=Label(r,text,back?23:0,0,w-(back?62:18),h-10,back?34:33,primary?Pine:Paper);
        label.fontStyle=FontStyle.Bold;
        var button=r.gameObject.AddComponent<Button>();
        button.targetGraphic=image;
        button.transition=Selectable.Transition.None;
        button.navigation=new Navigation{ mode=Navigation.Mode.None };
        button.onClick.AddListener(click);
        var style=r.gameObject.AddComponent<VillageButtonFeedback>();
        style.Setup(image,label,primary,back);
        return button;
    }
}
