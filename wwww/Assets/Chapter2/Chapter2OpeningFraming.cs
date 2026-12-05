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
