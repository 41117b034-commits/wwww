using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class VillageButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    Image background;
    Text caption;
    Image[] arrow;
    bool primary,hot;
    internal void Setup(Image fill,Text label,bool accent,bool back)
    {
        background=fill;caption=label;primary=accent;
        if(back)
        {
            float start=-((RectTransform)transform).sizeDelta.x*.5f+31;
            arrow=new[]{Stroke(start+16,0,33,5,0),Stroke(start+7,6,20,5,43),Stroke(start+7,-6,20,5,-43),Stroke(start+30,-7,5,18,0)};
            VillageUI.Fill(VillageUI.Box(transform,"飾邊",-((RectTransform)transform).sizeDelta.x*.5f+5,0,7,((RectTransform)transform).sizeDelta.y-4),VillageUI.Gold);
        }
        Paint(false);
    }
    Image Stroke(float x,float y,float w,float h,float angle)
    {
        var r=VillageUI.Box(transform,"返回箭頭",x,y,w,h);
        r.localRotation=Quaternion.Euler(0,0,angle);
        return VillageUI.Fill(r,VillageUI.Paper);
    }
    void Paint(bool down)
    {
        bool bright=hot||primary;
        background.color=down?new Color(.86f,.63f,.35f):hot?new Color(1,.875f,.61f):primary?VillageUI.Gold:VillageUI.Pine;
        caption.color=bright?VillageUI.Pine:VillageUI.Paper;
        if(arrow!=null)foreach(var image in arrow)image.color=caption.color;
    }
    public void OnPointerEnter(PointerEventData e){hot=true;Paint(false);}
    public void OnPointerExit(PointerEventData e){hot=false;Paint(false);}
    public void OnPointerDown(PointerEventData e){Paint(true);}
    public void OnPointerUp(PointerEventData e){Paint(false);}
    void OnDisable(){hot=false;if(background&&caption)Paint(false);}
}
