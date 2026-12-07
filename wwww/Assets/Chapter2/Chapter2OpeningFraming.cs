using System;
using UnityEngine;
using UnityEngine.Video;

public sealed class Chapter2OpeningFraming : ScriptableObject
{
    [Serializable]
    public struct Shot
    {
        public int firstFrame;
        [Tooltip("每一側要去除的片內黑邊，單位為原片像素")]
        public Vector2Int insetPixels;
        [Tooltip("黑底字卡完整置中顯示")]
        public bool showWholeCard;
        [Tooltip("超寬畫面保留靠下方的字幕")]
        public bool keepBottomCaption;
        [Range(0f, 1f), Tooltip("畫面中央的片內字幕寬度，佔原片寬度的比例。VR 會把這整行留在雙眼都能看到的位置。")]
        public float centeredCaptionWidth;
        [Tooltip("VR 字幕鏡頭周圍可使用原片的無字幕畫格。留空時，周圍跟著影片播放。")]
        public Texture2D surroundStill;

        public Rect PictureRect(VideoClip clip)
        {
            var inset = new Vector2((float)insetPixels.x / clip.width, (float)insetPixels.y / clip.height);
            return new Rect(inset, Vector2.one - 2f * inset);
        }

        public Rect SourceRect(VideoClip clip, float displayAspect)
        {
            float pixelAspect = clip.pixelAspectRatioDenominator > 0
                ? (float)clip.pixelAspectRatioNumerator / clip.pixelAspectRatioDenominator : 1f;
            Rect picture = PictureRect(clip);
            Vector2 size = picture.size;
            float pictureAspect = clip.width * pixelAspect * size.x / (clip.height * size.y);
            float ratio = displayAspect / pictureAspect;
            // Solid card edges extend with the texture's clamp mode. Live shots fill the frame.
            size.x *= showWholeCard ? Mathf.Max(1f, ratio) : Mathf.Min(1f, ratio);
            size.y *= showWholeCard ? Mathf.Max(1f, 1f / ratio) : Mathf.Min(1f, 1f / ratio);
            Vector2 origin = (Vector2.one - size) * .5f;
            if (keepBottomCaption) origin.y = picture.yMin;
            return new Rect(origin, size);
        }
    }

    public VideoClip clip;
    [Tooltip("與這支影片配對的原聲，供音訊執行緒連續播放。")]
    public AudioClip soundtrack;
    [SerializeField] Shot[] shots = Array.Empty<Shot>();

    public Shot ShotAt(long frame)
    {
        for (int i = shots.Length - 1; i >= 0; i--)
            if (frame >= shots[i].firstFrame) return shots[i];
        return default;
    }
}
